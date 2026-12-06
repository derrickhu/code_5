/**
 * 《奶油捏捏消》(code_5) 微信 / 抖音小游戏无 DOM 入口（v1.4.0 全屏满画幅 + 4× 9-Slice + 专业启动封面）
 */
import './core/pixiUnsafeEvalPatch';
import * as PIXI from 'pixi.js';
import { SoundManager } from './audio/SoundManager';
import { initShareMenu, RewardedAdService } from './core/AdAndShareService';
import { getDailyChallengeByLevelId } from './balance/dailyChallenges';
import { TACTICAL_BOOSTERS } from './balance/metaSystems';
import { loadGameFonts } from './core/FontLoader';
import { diagLog, getNativeApi, isDevtoolsEnv, isIosDevice } from './core/PlatformApi';
import { PublishBridge } from './core/PublishBridge';
import { computePortraitViewport } from './core/ViewportLayout';
import { BoardRenderer } from './game/BoardRenderer';
import { LoadingSplashOverlay } from './game/LoadingSplashOverlay';
import { PixiUiOverlay } from './game/PixiUiOverlay';
import { GameSim } from './sim/GameSim';
import { SaveStore } from './sim/SaveStore';
import type { GridMechanicKind } from './game/GridBoardLayer';
import type { BoosterType } from './sim/types';

declare const GameGlobal: any;

let booted = false;

function readWeChatViewport() {
  const api = getNativeApi();
  let sw = 390;
  let sh = 844;
  let dpr = 2;
  let statusBarPx = 44;
  let capBottomPx = 0;
  let capLeftPx = 0;
  let bottomInsetPx = 0;

  try {
    const sys = api?.getSystemInfoSync?.();
    if (sys) {
      sw = sys.screenWidth || sw;
      sh = sys.screenHeight || sh;
      dpr = Math.min(2, sys.pixelRatio || 2);
      if (typeof sys.statusBarHeight === 'number' && sys.statusBarHeight > 0) {
        statusBarPx = sys.statusBarHeight;
      }
      if (sys.safeArea && typeof sys.safeArea.bottom === 'number' && sh > 0) {
        bottomInsetPx = Math.max(0, sh - sys.safeArea.bottom);
      } else if (typeof sys.safeAreaInsets?.bottom === 'number') {
        bottomInsetPx = Math.max(0, sys.safeAreaInsets.bottom);
      }
      const cap = api?.getMenuButtonBoundingClientRect?.();
      if (cap && typeof cap.height === 'number' && cap.height > 0) {
        capBottomPx = cap.bottom && cap.bottom > 0 ? cap.bottom : (cap.top || 0) + cap.height;
        if (typeof cap.left === 'number' && cap.left > 0) capLeftPx = cap.left;
      } else if (statusBarPx > 0) {
        capBottomPx = statusBarPx + 38;
        capLeftPx = sw - 100;
      }
    }
  } catch (e) {
    console.warn('[wxMain] sysInfo err:', e);
  }

  return computePortraitViewport({
    screenW: sw,
    screenH: sh,
    dpr,
    statusBarPx,
    capBottomPx,
    capLeftPx,
    bottomInsetPx,
  });
}

async function bootWeChat(): Promise<void> {
  if (booted) return;
  booted = true;
  diagLog('boot-start');

  const canvas = (typeof GameGlobal !== 'undefined' && GameGlobal.canvas) || null;
  if (!canvas) {
    diagLog('no-canvas');
    return;
  }

  const vp = readWeChatViewport();
  canvas.width = vp.realW;
  canvas.height = vp.realH;
  diagLog(`vp=${vp.logicW}x${vp.logicH} real=${vp.realW}x${vp.realH} scale=${vp.scale.toFixed(3)}`);

  const rendererOpts: any = {
    view: canvas,
    width: vp.realW,
    height: vp.realH,
    resolution: 1,
    autoDensity: false,
    antialias: false,
    preserveDrawingBuffer: false,
    backgroundColor: 0xf7e3d4,
    preferWebGLVersion: 1,
  };

  let app: PIXI.Application | null = null;
  let renderer: PIXI.IRenderer | null = null;
  let stage: PIXI.Container;
  let ticker: PIXI.Ticker;

  try {
    app = new PIXI.Application(rendererOpts);
  } catch (e) {
    diagLog('app-init-err:' + e);
  }

  if (app && app.stage && app.renderer && app.ticker) {
    stage = app.stage;
    renderer = app.renderer;
    ticker = app.ticker;
  } else {
    renderer = (app && app.renderer) || null;
    if (!renderer) {
      try {
        renderer = new PIXI.Renderer(rendererOpts);
      } catch (e2) {
        diagLog('renderer-err:' + e2);
        return;
      }
    }
    stage = new PIXI.Container();
    ticker = new PIXI.Ticker();
    ticker.add(() => { renderer!.render(stage); });
    ticker.start();
  }

  try {
    const evtSys = (renderer as any).events;
    if (evtSys && evtSys.domElement) {
      const dom = evtSys.domElement;
      const sys = getNativeApi()?.getSystemInfoSync?.();
      const sw = sys?.screenWidth || 390;
      const sh = sys?.screenHeight || 844;
      evtSys.mapPositionToPoint = (point: any, x: number, y: number) => {
        let rect: any = null;
        try { rect = dom.getBoundingClientRect(); } catch { rect = null; }
        if (!rect || !rect.width || !rect.height) {
          rect = { left: 0, top: 0, width: sw, height: sh };
        }
        const resMul = 1.0 / (evtSys.resolution || 1);
        point.x = ((x - (rect.left || 0)) * (dom.width / rect.width)) * resMul;
        point.y = ((y - (rect.top || 0)) * (dom.height / rect.height)) * resMul;
      };
    }
  } catch { /* */ }

  const outerBg = new PIXI.Graphics();
  outerBg.beginFill(0x231820, 1);
  outerBg.drawRect(0, 0, vp.realW, vp.realH);
  outerBg.endFill();
  stage.addChild(outerBg);

  const gameRoot = new PIXI.Container();
  gameRoot.position.set(vp.offsetX, vp.offsetY);
  gameRoot.scale.set(vp.scale, vp.scale);
  gameRoot.sortableChildren = true;
  stage.addChild(gameRoot);

  const splash = new LoadingSplashOverlay(vp);
  gameRoot.addChild(splash.root);
  renderer.render(stage);
  try { if (typeof GameGlobal !== 'undefined') GameGlobal.__gameRendered = true; } catch { /* */ }
  diagLog('first-paint-ok');
  // Priority-0: 极速解码统一 1080x1920 专业启动封面与流光进度条套件（~30ms）
  await splash.preloadCover();
  renderer.render(stage);

  const save = new SaveStore();
  const publish = new PublishBridge(save);
  const sound = new SoundManager(save.data.bgmMuted, save.data.sfxMuted);
  const adService = new RewardedAdService(publish, sound);
  initShareMenu(publish);

  // Start PubSDK login + startup cloud sync + remote GM fetch immediately alongside art decode
  const syncPromise = publish.prewarmAndSync(6000);

  const sim = new GameSim();
  sim.startLevel(save.data.currentLevel, {
    buffs: save.getWorkshopBuffs(),
    consecutiveFails: save.getConsecutiveFails(save.data.currentLevel),
  });
  sim.phase = 'title';

  const boardContainer = new PIXI.Container();
  boardContainer.position.set(0, vp.centerOffsetY);
  boardContainer.zIndex = 10;
  boardContainer.visible = false;
  gameRoot.addChild(boardContainer);

  let ui!: PixiUiOverlay;

  const board = new BoardRenderer({ parent: boardContainer }, sim, {
    onColumnTap: (colIndex) => {
      if (ui.getScene() !== 'battle' || ui.isPaused()) return;
      sound.unlock();
      if (sim.deployFromColumn(colIndex)) {
        sound.play('tap', 0.96 + colIndex * 0.04);
      } else {
        sound.play('alarm', 1.15, 0.45);
      }
    },
    onGridCannonTap: (cannonId) => {
      if (ui.getScene() !== 'battle' || ui.isPaused()) return;
      sound.unlock();
      if (board.gridLayer.isVipAirliftMode()) {
        if (sim.applyBooster('vip_airlift', cannonId)) {
          save.consumeBoosterInventoryOnly('vip_airlift');
          board.gridLayer.setVipAirliftMode(false);
          sound.play('merge');
          publish.analytics.track('booster_use', { booster: 'vip_airlift', level: sim.levelSpec.id });
        } else {
          sound.play('alarm', 1.15, 0.4);
          ui.showToast('VIP 位与发射位均已满');
        }
        return;
      }
      const check = sim.canDeployGridCannon(cannonId);
      if (sim.deployGridCannon(cannonId)) {
        sound.play('tap', 0.96 + (cannonId % 5) * 0.04);
      } else {
        sound.play('alarm', 1.18, 0.38);
        if (check.reason === 'padlock') ui.showToast('先击破轨道🔑钥匙怪开锁');
        else if (check.reason === 'ice') ui.showToast('滑出其他炮即可碎冰解封');
        else if (check.reason === 'slots_full') ui.showToast('发射位满 · 点炮存 VIP 位');
      }
    },
    onSlotTap: (slotIndex) => {
      if (ui.getScene() !== 'battle' || ui.isPaused()) return;
      sound.unlock();
      if (sim.stashOrSwapSlot(slotIndex)) {
        sound.play('tap', 1.18);
      }
    },
    onExpandSlotTap: () => {
      if (ui.getScene() !== 'battle' || ui.isPaused()) return;
      sound.unlock();
      ui.handleExpandSlotTap();
    },
    onHoldTap: () => {
      if (ui.getScene() !== 'battle' || ui.isPaused()) return;
      sound.unlock();
      if (!sim.holdSlot) {
        ui.showToast('点发射位泡泡机存入 VIP');
        return;
      }
      if (sim.deployFromHold()) {
        sound.play('tap', 1.24);
      } else {
        sound.play('alarm', 1.1, 0.4);
        ui.showToast('点发射位炮台可与 VIP 互换');
      }
    },
    onPlayfieldPoke: (x, y) => {
      if (ui.getScene() !== 'battle' || ui.isPaused()) return;
      sound.unlock();
      if (sim.pokeNodeAt(x, y)) sound.playSquishPoke();
    },
  });

  const triggerMechanicSpotlightIfNew = () => {
    const entries: Array<{ kind: GridMechanicKind; key: string; callout: string }> = [
      { kind: 'heavy', key: 'guide_grid_heavy', callout: '双格重炮 · 先清箭头前小炮' },
      { kind: 'mystery', key: 'guide_grid_mystery', callout: '问号盲盒 · 移开旁炮即揭晓' },
      { kind: 'ice', key: 'guide_grid_ice', callout: '冰冻炮 · 滑出3炮自动碎冰' },
      { kind: 'link', key: 'guide_grid_link', callout: '能量连体 · 留2槽同步双出' },
      { kind: 'garage', key: 'guide_grid_garage', callout: '地下管道 · 移开前炮吐新炮' },
      { kind: 'padlock', key: 'guide_grid_padlock', callout: '金锁重炮 · 击破轨道🔑开锁' },
    ];
    for (const item of entries) {
      if (save.hasSeenGuide(item.key)) continue;
      const target = board.gridLayer.getMechanicSpotlightTarget(item.kind);
      if (target) {
        setTimeout(() => {
          if (ui.getScene() === 'battle' && sim.phase === 'playing' && !ui.getActiveModalKind()) {
            ui.showMechanicSpotlight(item.key, target.x, target.y, target.r, item.callout);
          }
        }, 280);
        return;
      }
    }
  };

  const startLevelFlow = (levelId: number) => {
    boardContainer.visible = true;
    board.resetForLevel();
    board.applyDecorTheme(save.data.equippedDecorId);
    const dailyCh = getDailyChallengeByLevelId(levelId);
    if (dailyCh) {
      sim.startCustomLevel(dailyCh.buildLevelSpec(), {
        buffs: save.getWorkshopBuffs(),
        consecutiveFails: 0,
      });
    } else {
      sim.startLevel(levelId, {
        buffs: save.getWorkshopBuffs(),
        consecutiveFails: save.getConsecutiveFails(levelId),
      });
      save.data.currentLevel = levelId;
      save.save();
    }
    publish.analytics.trackLevelStart(levelId, { role: sim.levelSpec.role });
    triggerMechanicSpotlightIfNew();
  };

  ui = new PixiUiOverlay(
    gameRoot,
    sim,
    save,
    sound,
    publish,
    adService,
    {
      onEnterBattle: (levelId) => startLevelFlow(levelId),
      onReturnHome: () => {
        board.gridLayer.setVipAirliftMode(false);
        boardContainer.visible = false;
        sim.phase = 'title';
      },
      onTriggerBooster: (booster: BoosterType, targetCannonId?: number) => {
        const ok = sim.applyBooster(booster, targetCannonId);
        if (ok) {
          sound.play(booster === 'rainbow_clear' || booster === 'rescue_revive' ? 'rainbow' : 'merge');
          publish.analytics.track('booster_use', { booster, level: sim.levelSpec.id });
        }
        return ok;
      },
      onToggleVipAirlift: () => {
        const next = !board.gridLayer.isVipAirliftMode();
        board.gridLayer.setVipAirliftMode(next);
        sound.play('tap', next ? 1.18 : 0.92);
        return next;
      },
      isVipAirliftActive: () => board.gridLayer.isVipAirliftMode(),
      onThemeChanged: () => {
        board.applyDecorTheme(save.data.equippedDecorId);
      },
    },
    vp,
  );
  ui.root.zIndex = 30;

  splash.setProgress(0.38, '正在加载界面与场景资源…');
  const loadLocalSubpkg = (name: string) =>
    new Promise<void>((resolve) => {
      const api = getNativeApi() as any;
      if (!api || typeof api.loadSubpackage !== 'function') {
        resolve();
        return;
      }
      let done = false;
      const finish = () => {
        if (done) return;
        done = true;
        resolve();
      };
      const timer = setTimeout(finish, 4000);
      try {
        api.loadSubpackage({
          name,
          success: () => {
            clearTimeout(timer);
            diagLog(`subpkg-${name}-ok`);
            finish();
          },
          fail: (err: unknown) => {
            clearTimeout(timer);
            diagLog(`subpkg-${name}-warn:` + JSON.stringify(err || {}));
            finish();
          },
        });
      } catch {
        clearTimeout(timer);
        finish();
      }
    });
  await Promise.all([loadLocalSubpkg('art_ui'), loadLocalSubpkg('art_stage')]);
  await loadGameFonts();
  splash.setProgress(0.62, '正在加载甜品屋素材…');
  renderer.render(stage);
  await board.loadAssets();
  splash.setProgress(0.88, '正在同步云端账号与存档…');
  renderer.render(stage);
  await Promise.race([syncPromise, new Promise<void>((r) => setTimeout(r, 2500))]);
  board.applyDecorTheme(save.data.equippedDecorId);
  ui.refreshTextures();
  splash.setProgress(1, '欢迎光临奶油捏捏消！');
  renderer.render(stage);
  splash.dismiss(publish);
  diagLog('art-loaded');

  ticker.add(() => {
    const dt = Math.min(0.05, Math.max(0.001, ticker.deltaMS / 1000));
    const inBattle = ui.getScene() === 'battle';

    if (inBattle && !ui.isPaused() && sim.phase === 'playing') {
      sim.tick(dt);
    }

    const events = sim.drainEvents();
    if (events.length > 0) {
      board.handleEvents(events);
      for (const ev of events) {
        if (ev.type === 'hit') {
          if (ev.killed) {
            sound.playPop(ev.combo);
            if (ev.isBoss) sound.play('meow', 1.05, 0.9);
          } else {
            sound.play('pop', 0.86, 0.55);
          }
        } else if (ev.type === 'ice_crack' || ev.type === 'grid_ice_crack') {
          sound.play('ice_crack');
        } else if (ev.type === 'frost_shatter') {
          sound.play('frost_shatter');
        } else if (ev.type === 'mystery_reveal' || ev.type === 'grid_mystery_open' || (ev.type === 'deploy' && ev.ribbonPair)) {
          sound.play('ribbon_untie');
        } else if (ev.type === 'grid_garage_spawn') {
          sound.play('tap', 1.28, 0.55);
        } else if (ev.type === 'key_unlock') {
          sound.play('clear', 1.32, 0.75);
        } else if (ev.type === 'bomb_defuse') {
          sound.play('rainbow', 1.05, 0.8);
        } else if (ev.type === 'bomb_explode' || ev.type === 'boss_enrage') {
          sound.play('alarm', 0.95, 0.65);
        } else if (ev.type === 'rainbow_charge') {
          sound.play('clear', 1.25, 0.65);
        } else if (ev.type === 'boss_color_switch') {
          sound.play('alarm', 1.2, 0.5);
        } else if (ev.type === 'chain_rollback') {
          sound.play('clear', ev.sameColorSnap ? 1.38 : 1.22, 0.55);
        } else if (ev.type === 'merge') {
          sound.play(ev.newLevel === 3 ? 'rainbow' : 'merge');
          const guideKey = ev.newLevel === 3 ? 'battle_merge_lv3' : 'battle_merge_lv2';
          if ((ev.newLevel === 2 || ev.newLevel === 3) && !save.hasSeenGuide(guideKey)) {
            const newLv = ev.newLevel;
            const col = ev.color;
            const bonus = ev.bonusAmmo;
            const freed = ev.freedSlots;
            const frost = ev.shatteredFrost;
            setTimeout(() => {
              if (ui.getScene() === 'battle' && sim.phase === 'playing' && !ui.getActiveModalKind()) {
                ui.showMergeGuideModal(newLv, col, bonus, freed, frost);
              }
            }, 240);
          }
        } else if (ev.type === 'danger') {
          sound.play('alarm', 1.0, 0.5);
        } else if (ev.type === 'win') {
          sound.play('clear');
          setTimeout(() => sound.play('meow', 1.05, 0.85), 260);
          publish.analytics.trackLevelClear(ev.levelId, Math.round(sim.elapsed * 1000), {
            stars: ev.starsEarned,
            merges: sim.mergesThisLevel,
          });
          const dailyCh = getDailyChallengeByLevelId(ev.levelId);
          if (dailyCh) {
            const res = save.recordDailyChallengeWin(
              dailyCh.id,
              dailyCh.rewardCoins,
              dailyCh.rewardBooster,
              dailyCh.rewardBoosterCount,
              sim.poppedCount,
              sim.mergesThisLevel,
            );
            const bMeta = TACTICAL_BOOSTERS.find((b) => b.key === dailyCh.rewardBooster);
            const note = res.firstClearToday
              ? `获得 +${res.coinsGranted} 奶油币 + ${bMeta?.name ?? '道具'} ×${res.boosterGranted}`
              : '今日首通已领取 · 本次自由练习 +25 奶油币';
            setTimeout(() => {
              ui.showWinModal(ev.levelId, ev.starsEarned, res.coinsGranted, undefined, note);
            }, 420);
          } else {
            const newlyUnlocked = save.recordLevelWin(
              ev.levelId,
              ev.starsEarned,
              ev.coinsEarned,
              sim.poppedCount,
              sim.mergesThisLevel,
              ev.unlockedCharmId,
            );
            setTimeout(() => {
              ui.showWinModal(ev.levelId, ev.starsEarned, ev.coinsEarned, newlyUnlocked ? ev.unlockedCharmId : undefined);
            }, 420);
          }
        } else if (ev.type === 'crisis') {
          save.recordLevelFail(ev.levelId);
          publish.analytics.trackLevelFail(ev.levelId, 'crisis', Math.round(sim.elapsed * 1000));
          sound.play('alarm', 0.92, 0.72);
          ui.showCrisisModal(ev.levelId);
        }
      }
    }

    if (inBattle) board.render(dt);
    ui.update(dt);
    splash.update(dt);
  });

  if (isDevtoolsEnv()) {
    try {
      (globalThis as any).__WX_QA__ = {
        vp,
        sim,
        save,
        publish,
        ui,
        enterBattle: (id: number) => ui.enterBattle(id),
        enterHome: (tab: any = 'home', opts?: any) => ui.enterHome(tab, true, opts),
        openWinPreview: () => ui.showWinModal(1, 3, 80, 'charm_star_bunny'),
        openPause: () => ui.showPauseModal(),
        openGm: () => ui.showGmModal(),
      };
    } catch { /* */ }
  }

  renderer.render(stage);
  if (isIosDevice() && !isDevtoolsEnv()) {
    setTimeout(() => { try { renderer!.render(stage); } catch { /* */ } }, 60);
    setTimeout(() => { try { renderer!.render(stage); } catch { /* */ } }, 180);
  }
  diagLog('boot-ok');
}

const kick = () => {
  if (!booted) {
    void bootWeChat().catch((e) => {
      diagLog('boot-catch:' + e);
      console.error('[wxMain] boot failed:', e);
    });
  }
};

try {
  if (typeof GameGlobal !== 'undefined') GameGlobal.__code5KickBoot = kick;
} catch { /* */ }

setTimeout(kick, 0);
setTimeout(kick, 250);
const _hostApi = getNativeApi();
_hostApi?.nextTick?.(kick);
_hostApi?.onShow?.(kick);
