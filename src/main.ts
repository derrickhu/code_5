import './styles/main.css';
import './core/pixiUnsafeEvalPatch';
import * as PIXI from 'pixi.js';
import { SoundManager } from './audio/SoundManager';
import { initShareMenu, RewardedAdService } from './core/AdAndShareService';
import { getDailyChallengeByLevelId } from './balance/dailyChallenges';
import { TACTICAL_BOOSTERS } from './balance/metaSystems';
import { loadGameFonts } from './core/FontLoader';
import { PublishBridge } from './core/PublishBridge';
import { computePortraitViewport } from './core/ViewportLayout';
import { BoardRenderer } from './game/BoardRenderer';
import { LoadingSplashOverlay } from './game/LoadingSplashOverlay';
import { PixiUiOverlay } from './game/PixiUiOverlay';
import { GameSim } from './sim/GameSim';
import { SaveStore } from './sim/SaveStore';
import type { GridMechanicKind } from './game/GridBoardLayer';
import type { BoosterType } from './sim/types';

async function bootstrap(): Promise<void> {
  const bootT0 = performance.now();
  const pixiHost = document.getElementById('pixi-host');
  if (!pixiHost) throw new Error('Missing #pixi-host');

  // Measure actual full-bleed stage CSS box so 9:16, 19.5:9, 20:9, 21:9 ALL fill 100% edge-to-edge (ZERO top/bottom blank bars!)
  const rect = pixiHost.getBoundingClientRect();
  const vp = computePortraitViewport({
    screenW: rect.width || window.innerWidth || 390,
    screenH: rect.height || window.innerHeight || 844,
    dpr: window.devicePixelRatio || 2,
  });

  const app = new PIXI.Application({
    width: vp.logicW,
    height: vp.logicH,
    resolution: Math.min(window.devicePixelRatio || 1, 2),
    autoDensity: false,
    antialias: true,
    backgroundColor: 0xf7e3d4,
    powerPreference: 'high-performance',
  });

  const view = app.view as HTMLCanvasElement;
  view.style.width = '100%';
  view.style.height = '100%';
  view.style.display = 'block';
  view.style.touchAction = 'none';
  pixiHost.appendChild(view);

  app.stage.sortableChildren = true;

  const splash = new LoadingSplashOverlay(vp);
  app.stage.addChild(splash.root);

  const save = new SaveStore();
  const publish = new PublishBridge(save);
  const sound = new SoundManager(save.data.bgmMuted, save.data.sfxMuted);
  const adService = new RewardedAdService(publish, sound);
  const sim = new GameSim();
  sim.startLevel(save.data.currentLevel, {
    buffs: save.getWorkshopBuffs(),
    consecutiveFails: save.getConsecutiveFails(save.data.currentLevel),
  });
  sim.phase = 'title';
  initShareMenu(publish);

  // Battle playfield centered cleanly inside full tall screen (with 1080x2400 full-bleed background!)
  const boardContainer = new PIXI.Container();
  boardContainer.position.set(0, vp.centerOffsetY);
  boardContainer.zIndex = 10;
  boardContainer.visible = false;
  app.stage.addChild(boardContainer);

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
    app.stage,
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

  // Priority-0: decode studio loading cover (~25ms) so full KV + gold bar appear immediately!
  await splash.preloadCover();
  splash.setProgress(0.28, '正在连接甜品屋云端…');
  // Kick off PubSDK login + startup sync in parallel with art loading (never blocks Web cold boot)
  void publish.prewarmAndSync(6000);
  splash.setProgress(0.62, '正在加载甜品屋素材…');
  await Promise.all([board.loadAssets(), loadGameFonts()]);
  board.applyDecorTheme(save.data.equippedDecorId);
  ui.refreshTextures();
  splash.setProgress(1, '欢迎光临奶油捏捏消！');
  splash.dismiss(publish);
  const bootReadyMs = Math.round(performance.now() - bootT0);

  const frameDeltas: number[] = [];
  let totalFrames = 0;

  app.ticker.add(() => {
    const rawMs = app.ticker.deltaMS;
    totalFrames++;
    if (frameDeltas.length < 3600) frameDeltas.push(rawMs);
    else frameDeltas[totalFrames % 3600] = rawMs;

    const dt = Math.min(0.05, Math.max(0.001, rawMs / 1000));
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

  (window as unknown as Record<string, unknown>).__CODE5_QA__ = {
    bootReadyMs,
    viewport: vp,
    sim,
    save,
    publish,
    ui,
    inspectLoading: (ratio = 0.68, status?: string) => splash.setProgressForInspect(ratio, status),
    hideLoadingInspect: () => splash.hideImmediate(),
    getScene: () => ui.getScene(),
    getModal: () => ui.getActiveModalKind(),
    isSpotlightVisible: () => ui.isSpotlightVisible(),
    dismissSpotlight: () => ui.dismissSpotlight(),
    getGridSummary: () => board.gridLayer.getGridDebugSummary(),
    getHomeSummary: () => ui.homeHub.getDebugSummary(),
    getBoosterCenterY: () => ui.getBoosterCenterY(),
    enterBattle: (levelId: number) => ui.enterBattle(levelId),
    enterHome: (tab: any = 'home', opts?: any) => ui.enterHome(tab, true, opts),
    openPause: () => ui.showPauseModal(),
    openSettings: () => ui.showSettingsModal(),
    openDiagnostics: () => ui.showDiagnosticModal(),
    openGm: () => ui.showGmModal(),
    openGmWipeConfirm: () => ui.showGmWipeConfirmModal(),
    openWinPreview: (lv = 1, stars = 3) => ui.showWinModal(lv, stars, 80, 'charm_star_bunny'),
    openCrisisPreview: (lv = 9) => ui.showCrisisModal(lv),
    resetFrameStats: () => {
      frameDeltas.length = 0;
      totalFrames = 0;
    },
    getFrameStats: () => {
      const arr = [...frameDeltas].filter((x) => Number.isFinite(x) && x > 0).sort((a, b) => a - b);
      if (arr.length === 0) return { count: 0, avgFps: 0, p95Ms: 0, p99Ms: 0, maxMs: 0, jank33Pct: 0, jank50Pct: 0 };
      const avgMs = arr.reduce((a, b) => a + b, 0) / arr.length;
      const p95Ms = arr[Math.min(arr.length - 1, Math.floor(arr.length * 0.95))];
      const p99Ms = arr[Math.min(arr.length - 1, Math.floor(arr.length * 0.99))];
      const maxMs = arr[arr.length - 1];
      const jank33 = arr.filter((x) => x > 33.4).length;
      const jank50 = arr.filter((x) => x > 50).length;
      return {
        count: arr.length,
        avgFps: Number((1000 / avgMs).toFixed(1)),
        p95Fps: Number((1000 / Math.max(1, p95Ms)).toFixed(1)),
        avgMs: Number(avgMs.toFixed(2)),
        p95Ms: Number(p95Ms.toFixed(2)),
        p99Ms: Number(p99Ms.toFixed(2)),
        maxMs: Number(maxMs.toFixed(2)),
        jank33Pct: Number(((jank33 / arr.length) * 100).toFixed(2)),
        jank50Pct: Number(((jank50 / arr.length) * 100).toFixed(2)),
      };
    },
    getBattleTelemetry: () => ({
      phase: sim.phase,
      levelId: sim.levelSpec.id,
      role: sim.levelSpec.role,
      themeId: sim.levelSpec.themeId ?? 'strawberry_garden',
      isGridMode: sim.isGridMode,
      gridCannonsCount: sim.gridCannons.length,
      gridGaragesRemaining: sim.gridGarages.reduce((a, g) => a + g.queue.length, 0),
      popped: sim.poppedCount,
      total: sim.totalNodesInLevel,
      poppedUnits: sim.poppedUnits,
      totalUnits: sim.totalUnitsInLevel,
      conservationAudit: sim.getPerColorConservationAudit(),
      remainingNodes: sim.nodes.length,
      elapsed: Number(sim.elapsed.toFixed(2)),
      combo: sim.combo,
      maxCombo: sim.maxCombo,
      merges: sim.mergesThisLevel,
      dangerRatio: Number(sim.dangerRatio.toFixed(3)),
      maxDangerRatio: Number(sim.maxDangerRatio.toFixed(3)),
      frostSealedSlot: sim.frostSealedSlot,
      holdSlotColor: sim.holdSlot?.color ?? null,
      holdMoves: sim.holdMovesThisLevel,
      focusTargetId: sim.focusTargetId,
      leadPos: (() => {
        const n = sim.nodes.find((nd) => nd.dist >= 45) ?? sim.nodes[0];
        if (!n) return null;
        const p = sim.spline.sampleAt(n.dist);
        return { x: Math.round(p.x), y: Math.round(p.y) };
      })(),
      activeSlots: sim.slots.filter((s) => s !== null).length,
      maxSlots: sim.maxSlots,
      columnCount: sim.levelSpec.columnCount,
      leadColor: sim.nodes[0]?.color ?? null,
      visibleColors: Array.from(new Set(sim.nodes.filter((n) => n.dist >= 45).map((n) => n.color))),
      slots: sim.slots.map((s) => (s ? { color: s.color, level: s.level } : null)),
      columns: sim.columns.map((col, idx) => ({
        idx,
        canDeploy: sim.canDeployColumn(idx),
        frontColor: col[0]?.color ?? null,
        next1Color: col[1]?.color ?? null,
        frontAmmo: col[0]?.ammo ?? 0,
        mystery: Boolean(col[0]?.mysteryHidden),
        ribbon: Boolean(col[0]?.ribbonLinkedNext),
        depth: col.length,
      })),
    }),
  };
}

void bootstrap();
