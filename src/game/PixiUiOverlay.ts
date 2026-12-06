// @size-exempt
/**
 * 《奶油泡泡屋》v1.1 全屏满画幅场景编排器 + 4× 9-Slice 纯策略战场 HUD & 商用弹窗体系
 * - 全屏自适应 ViewportMetrics（9:16 / 19.5:9 / 20:9 / 21:9 零上下留白）
 * - 全部弹窗使用双层草莓焦糖瓷框(ui_panel_modal) + 折耳燕尾缎带(ui_banner_rose/gold) + 八角陶瓷关闭键(ui_btn_close)
 * - 战斗顶栏与底栏 3 大战术道具分别动态锚定至 safeTop 与 logicH - safeBottom
 */
import * as PIXI from 'pixi.js';
import { FiveTapTrigger } from '@gp/publish-sdk';
import type { SoundManager } from '../audio/SoundManager';
import { DIY_CHARMS, getLevelSpec, TOTAL_CAMPAIGN_LEVELS } from '../balance/chapters';
import { getDailyChallengeByLevelId } from '../balance/dailyChallenges';
import { BATTLE_DOCK_BOOSTERS, getBoosterUnlockLevel, ROLE_META, TACTICAL_BOOSTERS, type TacticalBoosterKey } from '../balance/metaSystems';
import type { RewardedAdService } from '../core/AdAndShareService';
import type { RewardedAdPlacement } from '../core/CloudConfig';
import { vibrateLight } from '../core/PlatformApi';
import type { PublishBridge } from '../core/PublishBridge';
import type { ViewportMetrics } from '../core/ViewportLayout';
import type { GameSim } from '../sim/GameSim';
import type { SaveStore } from '../sim/SaveStore';
import { COLOR_META, type BoosterType, type PetColor } from '../sim/types';
import { HomeHubView, type HomeTabId, type MapSubTab, type WelfareSubTab } from './HomeHubView';
import {
  createCloseButton,
  createGlazedBar,
  createHudPill,
  createIconSprite,
  createInsetWell,
  createJellyButton,
  createModalPanel,
  createNineSlice,
  createPastryCard,
  createRibbonBanner,
  createWidgetBadge,
  drawStarsRow,
  drawVectorStar,
  fitSpriteToBox,
  makeText,
  wireTactileTap,
} from './UiPrimitives';

export type AppScene = 'home' | 'battle';

export interface PixiUiActions {
  onEnterBattle: (levelId: number) => void;
  onReturnHome: () => void;
  onTriggerBooster: (booster: BoosterType, targetCannonId?: number) => boolean;
  onToggleVipAirlift: () => boolean;
  isVipAirliftActive: () => boolean;
  onThemeChanged: () => void;
}

interface BoosterSlotUi {
  key: TacticalBoosterKey;
  root: PIXI.Container;
  skinHolder: PIXI.Container;
  iconNest: PIXI.Graphics;
  icon: PIXI.Sprite;
  lockGfx: PIXI.Graphics;
  nameText: PIXI.Text;
  badgeBg: PIXI.Graphics;
  adBadgeIcon: PIXI.Sprite;
  badgeText: PIXI.Text;
  lastStateKey: string;
}

export class PixiUiOverlay {
  readonly root = new PIXI.Container();
  readonly homeHub: HomeHubView;

  private readonly sim: GameSim;
  private readonly save: SaveStore;
  private readonly sound: SoundManager;
  private readonly publish: PublishBridge;
  private readonly adService: RewardedAdService;
  private readonly actions: PixiUiActions;
  private readonly vp: ViewportMetrics;
  private readonly rightSafeX: number;
  private readonly boosterY: number;

  private scene: AppScene = 'home';
  private paused = false;
  private gmTargetLevel = 1;
  private activeSimAdPlacement: RewardedAdPlacement | null = null;

  // Battle HUD Layer (STRICTLY minimal zero-prose top bar & 3 milestone boosters!)
  private battleHudLayer = new PIXI.Container();
  private battleTopHolder = new PIXI.Container();
  private hudLevelText!: PIXI.Text;
  private hudProgText!: PIXI.Text;
  private hudProgBarHost = new PIXI.Container();
  private hudProgBarW = 460;
  private hudProgTrackX = 224;
  private hudProgTrackY = 80;
  private lastHudKey = '';

  // One-Time Mechanic Spotlight Overlay (Show Once, Never Nag!)
  private spotlightLayer = new PIXI.Container();
  private spotlightActive = false;

  private comboContainer = new PIXI.Container();
  private comboText!: PIXI.Text;
  private lastCombo = -1;
  private comboPulse = 0;

  // Bottom 3 Tactical Combat Boosters
  private boosterLayer = new PIXI.Container();
  private boosterSlots: BoosterSlotUi[] = [];

  // Modals + Smooth Curtain Transition + Toast
  private modalLayer = new PIXI.Container();
  private modalDismissable = true;
  private activeModalKind: string | null = null;
  private homeNeedsRebuild = false;
  private lastRenderedGmAllowed = false;
  private adTimer = 0;
  private adCountdownText: PIXI.Text | null = null;
  private adRewardCallback: (() => void) | null = null;

  private transitionCurtain = new PIXI.Graphics();
  private transitionAlpha = 0;

  private toastContainer = new PIXI.Container();
  private toastBg = new PIXI.Graphics();
  private toastText!: PIXI.Text;
  private toastTimer = 0;

  private readonly diagFiveTap: FiveTapTrigger;

  constructor(
    stage: PIXI.Container,
    sim: GameSim,
    save: SaveStore,
    sound: SoundManager,
    publish: PublishBridge,
    adService: RewardedAdService,
    actions: PixiUiActions,
    vp: ViewportMetrics,
  ) {
    this.sim = sim;
    this.save = save;
    this.sound = sound;
    this.publish = publish;
    this.adService = adService;
    this.actions = actions;
    this.vp = vp;
    this.gmTargetLevel = save.data.currentLevel || 1;
    this.rightSafeX = Math.max(760, Math.min(vp.logicW - 20, vp.capsuleAvoidRightX));
    // Anchor battle boosters cleanly near bottom safe area clear of the 2D Grid (y <= 1712)!
    this.boosterY = Math.max(vp.centerOffsetY + 1738, vp.logicH - vp.safeBottom - 134);

    this.diagFiveTap = new FiveTapTrigger(5, 3000);
    stage.addChild(this.root);

    // 1. Out-of-Game Full-Bleed 5-Tab Commercial Home Hub
    this.homeHub = new HomeHubView(this.save, this.sound, this.vp, {
      onPlayLevel: (levelId) => this.enterBattle(levelId),
      onOpenSettings: () => this.showSettingsModal(),
      onOpenDiagnostics: () => this.showDiagnosticModal(),
      onOpenGm: () => this.showGmModal(),
      isGmAllowed: () => this.publish.isGmAllowed(),
      onWatchRewardedAd: (placement, title, desc, onReward) =>
        this.requestRewardedAd(placement, title, desc, onReward),
      onShowToast: (msg) => this.showToast(msg),
      onThemeChanged: () => this.actions.onThemeChanged(),
    });
    this.root.addChild(this.homeHub.root);

    // 2. Minimal Zero-Prose In-Game Battle HUD + One-Time Spotlight Layer
    this.battleHudLayer.addChild(this.battleTopHolder, this.boosterLayer);
    this.buildBattleHud();
    this.buildBattleBoosters();
    this.buildTipAndCombo();
    this.battleHudLayer.visible = false;
    this.root.addChild(this.battleHudLayer);

    this.spotlightLayer.visible = false;
    this.root.addChild(this.spotlightLayer);

    // 3. Modals + Full-Screen Curtain Transition + Toast
    this.modalLayer.visible = false;
    this.root.addChild(this.modalLayer);

    this.transitionCurtain.beginFill(0xfff5ec, 1);
    this.transitionCurtain.drawRect(0, 0, vp.logicW, vp.logicH);
    this.transitionCurtain.endFill();
    this.transitionCurtain.alpha = 0;
    this.transitionCurtain.visible = false;
    this.root.addChild(this.transitionCurtain);

    this.buildToast();
    this.root.addChild(this.toastContainer);

    // Dynamically refresh Home/GM badge & open Settings/Pause modals when async GameManage or UnionID refresh arrives
    this.publish.onStateChange(() => {
      const gmNow = this.publish.isGmAllowed();
      if (this.scene === 'home' && !this.modalLayer.visible) {
        this.homeNeedsRebuild = false;
        this.homeHub.rebuildAll();
      } else {
        this.homeNeedsRebuild = true;
        if (this.modalLayer.visible && gmNow !== this.lastRenderedGmAllowed) {
          if (this.activeModalKind === 'settings') this.showSettingsModal();
          else if (this.activeModalKind === 'pause') this.showPauseModal();
        }
      }
    });

    this.enterHome('home', true);
  }

  getScene(): AppScene {
    return this.scene;
  }

  isPaused(): boolean {
    return this.paused || this.modalLayer.visible || this.spotlightActive;
  }

  isSpotlightVisible(): boolean {
    return this.spotlightActive;
  }

  dismissSpotlight(): void {
    this.spotlightActive = false;
    this.spotlightLayer.visible = false;
    this.spotlightLayer.removeChildren();
  }

  getActiveModalKind(): string | null {
    return this.modalLayer.visible ? this.activeModalKind : null;
  }

  getBoosterCenterY(): number {
    return this.boosterY + 62;
  }

  refreshTextures(): void {
    this.homeHub.refreshTextures();
    this.buildBattleHud();
    for (const bs of this.boosterSlots) {
      const meta = TACTICAL_BOOSTERS.find((m) => m.key === bs.key)!;
      fitSpriteToBox(bs.icon, meta.iconAsset, 66);
      bs.lastStateKey = '';
    }
    this.lastHudKey = '';
  }

  // ==================== SCENE TRANSITIONS ====================
  enterHome(tab: HomeTabId = 'home', instant = false, opts?: { welfareSub?: WelfareSubTab; mapSub?: MapSubTab }): void {
    this.scene = 'home';
    this.paused = false;
    this.toastTimer = 0;
    this.toastContainer.visible = false;
    this.dismissSpotlight();
    this.closeModal();
    this.battleHudLayer.visible = false;
    this.homeHub.show();
    this.homeHub.setTab(tab, opts);
    this.actions.onReturnHome();
    if (!instant) this.triggerTransitionFlash();
  }

  enterBattle(levelId: number): void {
    this.scene = 'battle';
    this.paused = false;
    this.toastTimer = 0;
    this.toastContainer.visible = false;
    this.dismissSpotlight();
    this.closeModal();
    this.homeHub.hide();
    this.battleHudLayer.visible = true;
    this.lastHudKey = '';
    this.lastCombo = -1;
    this.comboContainer.visible = false;
    for (const bs of this.boosterSlots) bs.lastStateKey = '';
    this.actions.onEnterBattle(levelId);
    this.triggerTransitionFlash();
  }

  private triggerTransitionFlash(): void {
    this.transitionAlpha = 0.7;
    this.transitionCurtain.alpha = this.transitionAlpha;
    this.transitionCurtain.visible = true;
  }

  // ==================== MINIMAL ZERO-PROSE TOP BATTLE BAR ([||] [↺] [第 X 关 + Progress]) ====================
  private buildBattleHud(): void {
    this.battleTopHolder.removeChildren();
    const topY = this.vp.safeTop;
    const rightX = this.rightSafeX;

    // 1. Left Sculpted Ceramic Pause Medallion (`||`)
    const pauseBtn = new PIXI.Container();
    pauseBtn.position.set(60, topY + 46);
    pauseBtn.addChild(createWidgetBadge(-40, -40, 80, 80));
    const bars = new PIXI.Graphics();
    bars.beginFill(0x8c2e54, 1);
    bars.drawRoundedRect(-12, -15, 8.5, 28, 4);
    bars.drawRoundedRect(3.5, -15, 8.5, 28, 4);
    bars.endFill();
    pauseBtn.addChild(bars);
    wireTactileTap(
      pauseBtn,
      () => {
        this.sound.play('tap', 1.0);
        this.showPauseModal();
      },
      { hitRect: new PIXI.Rectangle(-44, -44, 88, 88) },
    );
    this.battleTopHolder.addChild(pauseBtn);

    // 2. Sculpted Ceramic Instant Restart Medallion (`↺`, Bus Fever Party / Pixel Flow signature!)
    const restartBtn = new PIXI.Container();
    restartBtn.position.set(150, topY + 46);
    restartBtn.addChild(createWidgetBadge(-40, -40, 80, 80));
    const rg = new PIXI.Graphics();
    rg.lineStyle(5.5, 0x8c2e54, 1);
    rg.arc(0, 0, 15, -Math.PI * 0.72, Math.PI * 0.85, false);
    // Crisp vector arrowhead on the circular restart arc
    rg.lineStyle(0);
    rg.beginFill(0x8c2e54, 1);
    rg.moveTo(-17, -14);
    rg.lineTo(-4, -18);
    rg.lineTo(-10, -4);
    rg.closePath();
    rg.endFill();
    restartBtn.addChild(rg);
    wireTactileTap(
      restartBtn,
      () => {
        this.sound.play('tap', 1.05);
        this.enterBattle(this.sim.levelSpec.id);
      },
      { hitRect: new PIXI.Rectangle(-44, -44, 88, 88) },
    );
    this.battleTopHolder.addChild(restartBtn);

    // 3. Sleek Center Stage Pill (`第 X 关` + `popped / total` + thin 3-star progress bar, ZERO WeChat capsule collision!)
    const midX = 204;
    const midW = Math.max(460, rightX - midX - 10);
    this.hudProgBarW = midW - 44;
    this.hudProgTrackX = midX + 22;
    this.hudProgTrackY = topY + 54;

    this.battleTopHolder.addChild(createPastryCard('cream', midX, topY + 4, midW, 88));

    this.hudLevelText = makeText('第 1 关', 28, 0x5c243a, true);
    this.hudLevelText.position.set(midX + 24, topY + 14);
    this.battleTopHolder.addChild(this.hudLevelText);

    this.hudProgText = makeText('0 / 72', 24, 0xb53c6c, true);
    this.hudProgText.anchor.set(1, 0);
    this.hudProgText.position.set(midX + midW - 24, topY + 16);
    this.battleTopHolder.addChild(this.hudProgText);

    this.hudProgBarHost.removeChildren();
    this.battleTopHolder.addChild(this.hudProgBarHost);
  }

  // ==================== BOTTOM 3 MILESTONE-LOCKED TACTICAL BOOSTERS (ZERO WORDY SUBTITLES!) ====================
  private buildBattleBoosters(): void {
    this.boosterLayer.removeChildren();
    this.boosterSlots = [];

    const y = this.boosterY;
    const w = 310;
    const h = 112;
    const xs = [40, 385, 730];

    BATTLE_DOCK_BOOSTERS.forEach((meta, idx) => {
      const root = new PIXI.Container();
      root.position.set(xs[idx] + w * 0.5, y + h * 0.5);

      const skinHolder = new PIXI.Container();
      root.addChild(skinHolder);

      const iconNest = new PIXI.Graphics();
      root.addChild(iconNest);

      const icon = createIconSprite(meta.iconAsset, 62, -w * 0.5 + 56, -2);
      root.addChild(icon);

      const lockGfx = new PIXI.Graphics();
      root.addChild(lockGfx);

      const nameText = makeText(meta.name, 28, 0x5c243a, true);
      nameText.anchor.set(0, 0.5);
      nameText.position.set(-w * 0.5 + 104, -2);
      root.addChild(nameText);

      // Corner circular medallion (top-right): pure numeral count OR cinema-clapper Video Ad icon (ZERO wordy subtitles!)
      const badgeBg = new PIXI.Graphics();
      root.addChild(badgeBg);

      const adBadgeIcon = createIconSprite('icon_ad_video_white', 32, w * 0.5 - 14, -h * 0.5 + 10);
      adBadgeIcon.visible = false;
      root.addChild(adBadgeIcon);

      const badgeText = makeText('2', 24, 0xffffff, true, { stroke: 0x0b5236, strokeThickness: 4 });
      badgeText.anchor.set(0.5);
      badgeText.position.set(w * 0.5 - 14, -h * 0.5 + 10);
      root.addChild(badgeText);

      wireTactileTap(root, () => this.handleBattleBoosterTap(meta.key), {
        hitRect: new PIXI.Rectangle(-w * 0.5, -h * 0.5, w, h),
      });

      this.boosterLayer.addChild(root);
      this.boosterSlots.push({
        key: meta.key,
        root,
        skinHolder,
        iconNest,
        icon,
        lockGfx,
        nameText,
        badgeBg,
        adBadgeIcon,
        badgeText,
        lastStateKey: '',
      });
    });
  }

  /** Called when the player taps a translucent emerald `+` bay OR Frosted Crystal bay on the Middle Firing Dock! */
  handleExpandSlotTap(): void {
    if (this.sim.phase !== 'playing' || this.isPaused()) return;
    const hasFrost = this.sim.frostSealedSlot >= 0;
    if (!hasFrost && this.sim.maxSlots >= 6) {
      this.showToast('全部 6 个发射位已开启');
      return;
    }

    const invCount = this.save.getBoosterCount('bonus_slot');
    if (invCount > 0) {
      if (this.actions.onTriggerBooster('bonus_slot')) {
        this.save.consumeBoosterInventoryOnly('bonus_slot');
        this.showToast(hasFrost ? '冰霜封槽已震碎！' : `开启第 ${this.sim.maxSlots} 发射位！`);
      }
      return;
    }

    this.requestRewardedAd(
      'booster_free',
      hasFrost ? '免费震碎冰霜封槽' : `免费开启第 ${this.sim.maxSlots + 1} 发射位`,
      hasFrost ? '看完短视频立即震碎冰封，多出 1 个发射位！' : '看完短视频本局永久增加 1 个发射位！',
      () => {
        if (this.actions.onTriggerBooster('bonus_slot')) {
          this.showToast(hasFrost ? '冰霜封槽已震碎！' : `第 ${this.sim.maxSlots} 发射位已开启！`);
        }
      },
    );
  }

  private handleBattleBoosterTap(key: TacticalBoosterKey): void {
    if (this.sim.phase !== 'playing' || this.isPaused()) return;
    const meta = TACTICAL_BOOSTERS.find((m) => m.key === key)!;
    const unlockLv = getBoosterUnlockLevel(key);
    const highestLv = Math.max(this.save.data.unlockedLevel, this.sim.levelSpec.id);

    if (highestLv < unlockLv) {
      this.sound.play('alarm', 1.12, 0.35);
      this.showToast(`通关至第 ${unlockLv} 关解锁【${meta.name}】`);
      return;
    }

    // VIP Airlift: enters tactile grid targeting mode (player taps ANY blocked/iced/locked cannon on the 2D grid!)
    if (key === 'vip_airlift') {
      if (this.actions.isVipAirliftActive()) {
        // Second tap cancels targeting mode cleanly
        this.actions.onToggleVipAirlift();
        return;
      }
      const invCount = this.save.getBoosterCount('vip_airlift');
      if (invCount > 0) {
        this.actions.onToggleVipAirlift();
        return;
      }
      this.requestRewardedAd(
        'booster_free',
        '免费获得【VIP 空降】',
        '看完短视频即可直接选 1 台被挡住的泡泡机空降入 VIP 位！',
        () => {
          this.save.addBooster('vip_airlift', 1);
          this.actions.onToggleVipAirlift();
        },
      );
      return;
    }

    const invCount = this.save.getBoosterCount(key);
    if (invCount > 0) {
      if (this.actions.onTriggerBooster(key)) {
        this.save.consumeBoosterInventoryOnly(key);
        this.showToast(`已发动【${meta.name}】`);
      }
      return;
    }

    this.requestRewardedAd(
      'booster_free',
      `免费发动【${meta.name}】`,
      `看完短视频即可立即使用${meta.name}`,
      () => {
        if (this.actions.onTriggerBooster(key)) {
          this.showToast(`【${meta.name}】发动成功！`);
        }
      },
    );
  }

  private buildTipAndCombo(): void {
    // ZERO 35-char top strategy text banners! Only crisp animated Combo Fever badge during 4+ combos.
    const comboY = this.vp.safeTop + 124;
    this.comboContainer.position.set(this.vp.logicW * 0.5, comboY);
    this.comboContainer.visible = false;
    this.comboContainer.addChild(createNineSlice('ui_btn_rose', -124, -26, 248, 52, 30, 20, 30, 24));
    this.comboText = makeText('连消 ×5 🔥', 25, 0xffffff, true, { stroke: 0x7d1c43, strokeThickness: 4.5 });
    this.comboText.anchor.set(0.5);
    this.comboText.position.set(0, -3);
    this.comboContainer.addChild(this.comboText);
    this.battleHudLayer.addChild(this.comboContainer);
  }

  /** Kept as intentional zero-prose no-op (top strategy prose banner permanently removed in v2.0.0!). */
  showLevelTip(_msg: string, _durationSec = 0): void {
    // Intentionally empty: replaced by pure-graphic mechanics + one-time Spotlight Onboarding!
  }

  /**
   * One-Time Mechanic Spotlight Onboarding (Show Once, Never Nag!):
   * Highlights the exact newly introduced grid tile with a golden spotlight ring + 1-line <=12 char callout!
   */
  showMechanicSpotlight(guideKey: string, stageX: number, stageY: number, radius: number, callout: string): boolean {
    if (this.save.hasSeenGuide(guideKey)) return false;
    this.spotlightLayer.removeChildren();
    this.spotlightActive = true;
    this.spotlightLayer.visible = true;

    const sx = stageX;
    const sy = stageY + this.vp.centerOffsetY;
    const r = Math.max(62, Math.min(132, radius));

    // Darkened translucent backdrop with clean spotlight hole around the exact target tile!
    const maskBg = new PIXI.Graphics();
    maskBg.beginFill(0x180a22, 0.58);
    maskBg.drawRect(0, 0, this.vp.logicW, this.vp.logicH);
    maskBg.beginHole();
    maskBg.drawCircle(sx, sy, r);
    maskBg.endHole();
    maskBg.endFill();

    // Luminous golden spotlight ring
    maskBg.lineStyle(6, 0xffe46b, 1);
    maskBg.drawCircle(sx, sy, r + 4);
    maskBg.lineStyle(3, 0xffffff, 0.9);
    maskBg.drawCircle(sx, sy, r - 2);

    // Compact 1-line callout pill cleanly above the spotlight (zero collision with golden spotlight ring!)
    const placeAbove = sy - r - 84 > this.vp.safeTop + 110;
    const calloutY = placeAbove ? sy - r - 64 : sy + r + 64;
    const calloutX = Math.max(290, Math.min(this.vp.logicW - 290, sx));
    const txt = makeText(callout, 28, 0xffffff, true, { stroke: 0x5c1836, strokeThickness: 5 });
    txt.anchor.set(0.5);
    const pillW = Math.min(640, Math.max(360, txt.width + 72));

    const pill = new PIXI.Graphics();
    pill.lineStyle(4, 0xffe680, 1);
    pill.beginFill(0xd92b6b, 0.98);
    pill.drawRoundedRect(calloutX - pillW * 0.5, calloutY - 34, pillW, 68, 34);
    pill.endFill();
    txt.position.set(calloutX, calloutY - 2);

    const dismissHint = makeText('轻点任意处继续', 22, 0xfff4cc, true, { stroke: 0x2b1024, strokeThickness: 4.5 });
    dismissHint.anchor.set(0.5);
    const hintY = placeAbove ? Math.min(this.vp.logicH - this.vp.safeBottom - 165, sy + r + 38) : calloutY + 58;
    dismissHint.position.set(this.vp.logicW * 0.5, hintY);

    this.spotlightLayer.addChild(maskBg, pill, txt, dismissHint);
    this.spotlightLayer.eventMode = 'static';
    this.spotlightLayer.hitArea = new PIXI.Rectangle(0, 0, this.vp.logicW, this.vp.logicH);
    this.spotlightLayer.removeAllListeners();
    this.spotlightLayer.on('pointerdown', (e) => {
      e.stopPropagation();
      this.sound.play('tap', 1.08);
      this.save.markGuideSeen(guideKey);
      this.dismissSpotlight();
    });
    return true;
  }

  // ==================== SCULPTED 9-SLICE COMMERCIAL MODALS ====================
  private openModal(kind: string, dismissable: boolean): PIXI.Container {
    this.modalLayer.removeChildren();
    this.modalLayer.visible = true;
    this.modalDismissable = dismissable;
    this.activeModalKind = kind;

    const backdrop = new PIXI.Graphics();
    backdrop.beginFill(0x281320, 0.56);
    backdrop.drawRect(0, 0, this.vp.logicW, this.vp.logicH);
    backdrop.endFill();
    backdrop.eventMode = 'static';
    backdrop.hitArea = new PIXI.Rectangle(0, 0, this.vp.logicW, this.vp.logicH);
    backdrop.on('pointerup', (e: PIXI.FederatedPointerEvent) => {
      e.stopPropagation();
      if (this.modalDismissable) {
        this.sound.play('tap', 0.92);
        this.closeModal();
      }
    });
    this.modalLayer.addChild(backdrop);

    const host = new PIXI.Container();
    this.modalLayer.addChild(host);
    return host;
  }

  closeModal(): void {
    this.modalLayer.visible = false;
    this.modalLayer.removeChildren();
    this.activeModalKind = null;
    this.paused = false;
    this.adTimer = 0;
    this.adCountdownText = null;
    this.adRewardCallback = null;
    if (this.activeSimAdPlacement) {
      const p = this.activeSimAdPlacement;
      this.activeSimAdPlacement = null;
      this.adService.releaseSimLock(p);
    }
    if (this.homeNeedsRebuild && this.scene === 'home') {
      this.homeNeedsRebuild = false;
      this.homeHub.rebuildAll();
    }
  }

  /**
   * First-time Interactive Pause-and-Spotlight Guide for 3-in-1 Evolution (Lv.2 Crown / Lv.3 Unicorn).
   * Pauses battle simulation cleanly and STAYS visible until the player actively taps to continue!
   */
  showMergeGuideModal(
    newLevel: 2 | 3,
    color: PetColor,
    bonusAmmo: number,
    freedSlots: number,
    shatteredFrost: boolean,
  ): void {
    const cMeta = COLOR_META[color];
    const guideKey = newLevel === 3 ? 'battle_merge_lv3' : 'battle_merge_lv2';
    this.paused = true;
    const openedAt = Date.now();
    const host = this.openModal('merge_guide', false);

    // Clicking backdrop dismisses ONLY after 600ms anti-misclick guard so frantic battle taps never close it accidentally!
    const dismiss = () => {
      this.save.markGuideSeen(guideKey);
      this.sound.play('tap', 1.12);
      this.closeModal();
    };
    const scrimHit = new PIXI.Graphics();
    scrimHit.beginFill(0x000000, 0.001);
    scrimHit.drawRect(0, 0, this.vp.logicW, this.vp.logicH);
    scrimHit.endFill();
    scrimHit.eventMode = 'static';
    scrimHit.hitArea = new PIXI.Rectangle(0, 0, this.vp.logicW, this.vp.logicH);
    scrimHit.on('pointerdown', (e) => {
      e.stopPropagation();
      if (Date.now() - openedAt >= 600) dismiss();
    });
    host.addChild(scrimHit);

    const isLv3 = newLevel === 3;
    const panelW = 896;
    const panelH = 856;
    const px = Math.round((this.vp.logicW - panelW) * 0.5);
    // Anchor slightly upward so the glowing evolved blaster on the tray remains visible below!
    const py = Math.round(Math.max(this.vp.safeTop + 88, Math.min(this.vp.logicH - panelH - 260, (this.vp.logicH - panelH) * 0.36)));

    const panel = new PIXI.Container();
    panel.position.set(px, py);
    panel.eventMode = 'static';
    panel.hitArea = new PIXI.Rectangle(0, 0, panelW, panelH);
    panel.on('pointerdown', (e) => e.stopPropagation());
    panel.addChild(createModalPanel(0, 0, panelW, panelH));
    panel.addChild(
      createRibbonBanner(
        isLv3 ? 'gold' : 'rose',
        panelW * 0.5,
        8,
        660,
        122,
        isLv3 ? '终极 3合1 · 全色独角兽!' : `3合1 · ${cMeta.shortColor}皇冠炮!`,
        38,
      ),
    );

    // Evolved Color-Consistent Blaster Art Showcase
    panel.addChild(createInsetWell(66, 98, 174, 174));
    panel.addChild(createIconSprite(isLv3 ? 'blaster_lv3_unicorn' : cMeta.crownAsset, 146, 153, 184));

    const leadHeadline = makeText(
      isLv3 ? '3 台皇冠炮自动融合成全色彩虹炮！' : `3 台【${cMeta.shortColor}色】合体 → 专打${cMeta.label}的皇冠炮！`,
      29,
      isLv3 ? 0x6f28d9 : cMeta.darkHex,
      true,
      { wordWrapWidth: 560, lineHeight: 40 },
    );
    leadHeadline.position.set(264, 118);
    const leadSub = makeText(
      '游戏已为你自动暂停，看清效果后再点下方继续开火～',
      22,
      0x8a566b,
      true,
      { wordWrapWidth: 560 },
    );
    leadSub.position.set(264, 210);
    panel.addChild(leadHeadline, leadSub);

    // 3 Ultra-Scannable Visual Benefit Cards (100% aligned with strict 1:1 ammo conservation!)
    const benefits: Array<{ badge: string; title: string; desc: string; accent: number }> = isLv3
      ? [
          {
            badge: '🌈 三色融炮',
            title: '3 台皇冠炮融合为超级独角兽',
            desc: '保留全部 1:1 弹药池，自动对准场上对应颜色极速扫射',
            accent: 0x7b33e0,
          },
          {
            badge: '⚡ 3.4× 射速',
            title: '超级彩虹连射 · 火力全开',
            desc: '射速狂飙至 3.4 倍，瞬间压退整条奶油长龙化解危机',
            accent: 0xd93874,
          },
          {
            badge: `✨ 腾 ${freedSlots} 槽`,
            title: `立腾 ${freedSlots} 个宝贵发射位`,
            desc: '满槽危急时的绝地翻盘王牌，彻底释放棋盘疏通空间',
            accent: 0x168f64,
          },
        ]
      : [
          {
            badge: '⚡ 2.3× 射速',
            title: '皇冠机枪极速连射 · 清屏飙升',
            desc: '射速跃升至 2.3 倍，高速点射瞬间打出断链回撤效果',
            accent: 0xd93874,
          },
          {
            badge: `✨ 腾 ${freedSlots} 空槽`,
            title: `3 合 1 立腾 ${freedSlots} 个托盘空位`,
            desc: '托盘快满时凑 3 合 1 瞬间解围，满槽也能直接合体救急',
            accent: 0x168f64,
          },
          {
            badge: '🎯 1:1 聚合',
            title: shatteredFrost ? '完整保留全弹药 + 瞬间震碎糖霜封槽！' : '三炮弹药 1:1 无损融合不浪费',
            desc: '3 台同色炮全部弹数完美汇总，颗颗对齐上方对应奶油泡泡',
            accent: 0xc26e06,
          },
        ];

    benefits.forEach((b, idx) => {
      const cy = 304 + idx * 128;
      panel.addChild(createPastryCard('cream', 64, cy, panelW - 128, 112));
      const pill = new PIXI.Graphics();
      pill.beginFill(b.accent, 0.14);
      pill.drawRoundedRect(86, cy + 28, 152, 54, 27);
      pill.endFill();
      const bTxt = makeText(b.badge, 23, b.accent, true);
      bTxt.anchor.set(0.5);
      bTxt.position.set(162, cy + 55);
      panel.addChild(pill, bTxt);

      const t1 = makeText(b.title, 27, 0x5c243a, true);
      t1.position.set(258, cy + 20);
      const t2 = makeText(b.desc, 22, 0x825064, true, { wordWrapWidth: panelW - 336 });
      t2.position.set(258, cy + 62);
      panel.addChild(t1, t2);
    });

    const okBtn = createJellyButton({
      x: Math.round((panelW - 460) * 0.5),
      y: panelH - 138,
      w: 460,
      h: 102,
      label: '我知道了，继续开火！',
      tone: 'primary',
      fontSize: 33,
      onTap: dismiss,
    });
    panel.addChild(okBtn.container);
    host.addChild(panel);
  }

  showWinModal(
    levelId: number,
    starsEarned: number,
    coinsEarned: number,
    newlyUnlockedCharmId?: string,
    dailyRewardNote?: string,
  ): void {
    const dailyCh = getDailyChallengeByLevelId(levelId);
    const host = this.openModal('victory', false);
    const panelW = 876;
    const panelH = newlyUnlockedCharmId || dailyRewardNote ? 1050 : 880;
    const px = (this.vp.logicW - panelW) * 0.5;
    const py = (this.vp.logicH - panelH) * 0.5;

    host.addChild(createModalPanel(px, py, panelW, panelH));
    const ribbonTitle = dailyCh ? `试炼通关 · ${dailyCh.title}` : `第 ${levelId} 关 · 甜蜜通关!`;
    host.addChild(createRibbonBanner('gold', this.vp.logicW * 0.5, py + 4, 660, 124, ribbonTitle, dailyCh ? 34 : 38));

    drawStarsRow(host, starsEarned, this.vp.logicW * 0.5, py + 148, 108, 18);

    const starComment =
      starsEarned === 3 ? '完美三星！丝滑控盘大师 ✨' : starsEarned === 2 ? '精彩二星！再快一点拿三星～' : '极限翻盘！强化工坊更轻松～';
    const subTxt = makeText(starComment, 27, 0xb53c6c, true);
    subTxt.anchor.set(0.5);
    subTxt.position.set(this.vp.logicW * 0.5, py + 230);
    host.addChild(subTxt);

    const statY = py + 272;
    host.addChild(createInsetWell(px + 64, statY, panelW - 128, 192));

    const stats = [
      { label: '通关耗时', val: `${Math.max(1, Math.round(this.sim.elapsed))} 秒` },
      { label: '最高连消', val: `×${this.sim.maxCombo}` },
      { label: '三合一进化', val: `${this.sim.mergesThisLevel} 次` },
      { label: '基础奖励', val: `+${coinsEarned} 币` },
    ];
    stats.forEach((s, i) => {
      const col = i % 2;
      const row = Math.floor(i / 2);
      const sx = px + 98 + col * 370;
      const sy = statY + 32 + row * 80;
      const l = makeText(s.label, 23, 0x8d546a, true);
      l.position.set(sx, sy);
      const v = makeText(s.val, 29, i === 3 ? 0xb86408 : 0x5c243a, true);
      v.position.set(sx + 136, sy - 4);
      host.addChild(l, v);
    });

    let cursorY = statY + 220;
    if (dailyRewardNote) {
      host.addChild(createPastryCard('gold', px + 64, cursorY, panelW - 128, 146));
      host.addChild(createIconSprite(dailyCh?.iconAsset ?? 'icon_challenge_trophy', 106, px + 142, cursorY + 73));
      const dt1 = makeText('🏆 今日特训专属奖励到账！', 28, 0x803e00, true);
      dt1.position.set(px + 216, cursorY + 34);
      const dt2 = makeText(dailyRewardNote, 24, 0x1c8a60, true);
      dt2.position.set(px + 216, cursorY + 82);
      host.addChild(dt1, dt2);
      cursorY += 172;
    } else if (newlyUnlockedCharmId) {
      const charm = DIY_CHARMS.find((c) => c.id === newlyUnlockedCharmId);
      if (charm) {
        host.addChild(createPastryCard('gold', px + 64, cursorY, panelW - 128, 150));
        host.addChild(createIconSprite(charm.asset, 114, px + 144, cursorY + 74));
        const ct = makeText(`🎉 解锁镇店藏品：${charm.name}`, 28, 0x803e00, true);
        ct.position.set(px + 220, cursorY + 36);
        const cd = makeText('已摆上甜品屋主柜台，回主屋随时可以捏一捏！', 22, 0x9c6222, true);
        cd.position.set(px + 220, cursorY + 84);
        host.addChild(ct, cd);
        cursorY += 176;
      }
    }

    const bonusCoins = Math.round(coinsEarned * 1.3);
    const doubleBtn = createJellyButton({
      x: px + 64,
      y: cursorY,
      w: panelW - 128,
      h: 118,
      label: `看视频领双倍 (+${coinsEarned + bonusCoins} 奶油币)`,
      subLabel: '额外暴击 +130% 奶油币 · 加速工坊升级',
      tone: 'ad_gold',
      fontSize: 29,
      onTap: () => {
        this.requestRewardedAd(
          'victory_double',
          '过关奖励翻倍 ×2.3',
          `观看短视频即可额外获得 +${bonusCoins} 奶油币！`,
          () => {
            this.save.grantBonusCoins(bonusCoins);
            this.sound.play('rainbow');
            this.showToast(`双倍暴击到账！额外获得 +${bonusCoins} 奶油币！`);
            if (dailyCh) this.enterHome('map', false, { mapSub: 'levels' });
            else this.enterBattle(Math.min(TOTAL_CAMPAIGN_LEVELS, levelId + 1));
          },
        );
      },
    });
    host.addChild(doubleBtn.container);

    const nextLv = Math.min(TOTAL_CAMPAIGN_LEVELS, levelId + 1);
    const nextBtn = createJellyButton({
      x: px + 64,
      y: cursorY + 134,
      w: 470,
      h: 120,
      label: dailyCh ? '返回挑战大厅' : `下一关 · 第 ${nextLv} 关`,
      tone: 'primary',
      fontSize: 34,
      onTap: () => {
        this.sound.play('tap', 1.12);
        if (dailyCh) this.enterHome('map', false, { mapSub: 'levels' });
        else this.enterBattle(nextLv);
      },
    });

    const homeBtn = createJellyButton({
      x: px + 554,
      y: cursorY + 134,
      w: 258,
      h: 120,
      label: dailyCh ? '再练一次' : '返回主屋',
      tone: 'cream',
      fontSize: 30,
      onTap: () => {
        this.sound.play('tap', 1.0);
        if (dailyCh) this.enterBattle(levelId);
        else this.enterHome('home');
      },
    });
    host.addChild(nextBtn.container, homeBtn.container);
  }

  showCrisisModal(levelId: number): void {
    const host = this.openModal('crisis', false);
    const panelW = 856;
    const panelH = 760;
    const px = (this.vp.logicW - panelW) * 0.5;
    const py = (this.vp.logicH - panelH) * 0.5;

    host.addChild(createModalPanel(px, py, panelW, panelH));
    host.addChild(createRibbonBanner('rose', this.vp.logicW * 0.5, py + 4, 620, 120, '差一点点过关啦!', 38));

    host.addChild(createIconSprite('pet_kitten_bubble', 154, this.vp.logicW * 0.5, py + 154));

    const totalUnits = this.sim.totalUnitsInLevel || this.sim.totalNodesInLevel;
    const desc = makeText(
      `第 ${levelId} 关已消除 ${this.sim.poppedUnits}/${totalUnits} 颗奶油泡\n免费救援可立刻清退 38% 赛道并腾空 2 个托盘！`,
      25,
      0x7c465c,
      true,
      { align: 'center', lineHeight: 38 },
    );
    desc.anchor.set(0.5);
    desc.position.set(this.vp.logicW * 0.5, py + 286);
    host.addChild(desc);

    const reviveBtn = createJellyButton({
      x: px + 68,
      y: py + 372,
      w: panelW - 136,
      h: 132,
      label: '看视频极速救援继续打',
      subLabel: '清退赛道 + 震碎糖霜 + 腾空托盘',
      tone: 'ad_emerald',
      fontSize: 32,
      onTap: () => {
        this.requestRewardedAd(
          'crisis_revive',
          '奶油紧急救援',
          '观看短视频即可立即复活并大步击退萌宠队列！',
          () => {
            this.closeModal();
            this.actions.onTriggerBooster('rescue_revive');
            this.showToast('救援成功！冲鸭～');
          },
        );
      },
    });

    const retryBtn = createJellyButton({
      x: px + 68,
      y: py + 536,
      w: 348,
      h: 114,
      label: '重新挑战',
      tone: 'sky',
      fontSize: 30,
      onTap: () => {
        this.sound.play('tap', 1.04);
        this.enterBattle(levelId);
      },
    });

    const wsBtn = createJellyButton({
      x: px + 440,
      y: py + 536,
      w: 348,
      h: 114,
      label: '去工坊强化',
      tone: 'gold',
      fontSize: 30,
      onTap: () => {
        this.sound.play('tap', 1.05);
        this.enterHome('workshop');
      },
    });
    host.addChild(reviveBtn.container, retryBtn.container, wsBtn.container);
  }

  showPauseModal(): void {
    this.paused = true;
    const gmAllowed = this.publish.isGmAllowed();
    this.lastRenderedGmAllowed = gmAllowed;
    const host = this.openModal('pause', true);
    const panelW = 780;
    const panelH = gmAllowed ? 864 : 740;
    const px = (this.vp.logicW - panelW) * 0.5;
    const py = (this.vp.logicH - panelH) * 0.5;

    host.addChild(createModalPanel(px, py, panelW, panelH));
    host.addChild(createRibbonBanner('rose', this.vp.logicW * 0.5, py + 4, 580, 118, `暂停 · 第 ${this.sim.levelSpec.id} 关`, 36));
    host.addChild(createCloseButton(px + panelW - 14, py + 14, 92, () => {
      this.sound.play('tap', 1.0);
      this.closeModal();
    }));

    const bgmBtn = createJellyButton({
      x: px + 68,
      y: py + 132,
      w: 310,
      h: 102,
      label: this.save.data.bgmMuted ? '🎵 音乐：关' : '🎵 音乐：开',
      tone: this.save.data.bgmMuted ? 'soft' : 'mint',
      fontSize: 27,
      onTap: () => {
        const muted = this.save.toggleBgm();
        this.sound.setBgmMuted(muted);
        this.showPauseModal();
      },
    });

    const sfxBtn = createJellyButton({
      x: px + 402,
      y: py + 132,
      w: 310,
      h: 102,
      label: this.save.data.sfxMuted ? '🔊 音效：关' : '🔊 音效：开',
      tone: this.save.data.sfxMuted ? 'soft' : 'sky',
      fontSize: 27,
      onTap: () => {
        const muted = this.save.toggleSfx();
        this.sound.setSfxMuted(muted);
        this.showPauseModal();
      },
    });

    const resumeBtn = createJellyButton({
      x: px + 68,
      y: py + 272,
      w: panelW - 136,
      h: 118,
      label: '继续挑战',
      tone: 'primary',
      fontSize: 34,
      onTap: () => {
        this.sound.play('tap', 1.08);
        this.closeModal();
      },
    });

    const restartBtn = createJellyButton({
      x: px + 68,
      y: py + 416,
      w: panelW - 136,
      h: 110,
      label: '重新开始本关',
      tone: 'gold',
      fontSize: 30,
      onTap: () => {
        this.sound.play('tap', 1.02);
        this.enterBattle(this.sim.levelSpec.id);
      },
    });

    const homeBtn = createJellyButton({
      x: px + 68,
      y: py + 552,
      w: panelW - 136,
      h: 110,
      label: '返回甜品屋主城',
      tone: 'cream',
      fontSize: 29,
      onTap: () => {
        this.sound.play('tap', 1.0);
        this.enterHome('home');
      },
    });

    host.addChild(bgmBtn.container, sfxBtn.container, resumeBtn.container, restartBtn.container, homeBtn.container);

    if (gmAllowed) {
      const gmBtn = createJellyButton({
        x: px + 68,
        y: py + 690,
        w: panelW - 136,
        h: 102,
        label: '🛠 GM 调试台（跳关 / 秒胜 / 清档）',
        tone: 'purple',
        fontSize: 27,
        onTap: () => {
          if (!this.publish.isGmAllowed()) return;
          this.sound.play('tap', 1.12);
          this.showGmModal();
        },
      });
      host.addChild(gmBtn.container);
    }
  }

  showSettingsModal(): void {
    const gmAllowed = this.publish.isGmAllowed();
    this.lastRenderedGmAllowed = gmAllowed;
    const host = this.openModal('settings', true);
    const panelW = 820;
    const panelH = gmAllowed ? 920 : 800;
    const px = (this.vp.logicW - panelW) * 0.5;
    const py = (this.vp.logicH - panelH) * 0.5;

    host.addChild(createModalPanel(px, py, panelW, panelH));
    host.addChild(createRibbonBanner('rose', this.vp.logicW * 0.5, py + 4, 540, 118, '甜品屋设置', 38));
    host.addChild(createCloseButton(px + panelW - 14, py + 14, 92, () => {
      this.sound.play('tap', 1.0);
      this.closeModal();
    }));

    const bgmBtn = createJellyButton({
      x: px + 68,
      y: py + 124,
      w: 328,
      h: 100,
      label: this.save.data.bgmMuted ? '🎵 背景音乐：关' : '🎵 背景音乐：开',
      tone: this.save.data.bgmMuted ? 'soft' : 'mint',
      fontSize: 26,
      onTap: () => {
        const m = this.save.toggleBgm();
        this.sound.setBgmMuted(m);
        this.showSettingsModal();
      },
    });

    const sfxBtn = createJellyButton({
      x: px + 424,
      y: py + 124,
      w: 328,
      h: 100,
      label: this.save.data.sfxMuted ? '🔊 捏捏音效：关' : '🔊 捏捏音效：开',
      tone: this.save.data.sfxMuted ? 'soft' : 'sky',
      fontSize: 26,
      onTap: () => {
        const m = this.save.toggleSfx();
        this.sound.setSfxMuted(m);
        this.showSettingsModal();
      },
    });

    // Cloud Save Status + Manual Sync Now Button (Base Kit #6 Mandatory)
    host.addChild(createInsetWell(px + 68, py + 248, panelW - 136, 116));
    const cloudTitle = makeText('☁️ 存档状态', 24, 0x8d546a, true);
    cloudTitle.position.set(px + 98, py + 266);
    const cloudStatusTxt = makeText(this.publish.getCloudStatusText(), 26, 0x1a7f58, true);
    cloudStatusTxt.position.set(px + 98, py + 304);
    host.addChild(cloudTitle, cloudStatusTxt);

    const syncBtn = createJellyButton({
      x: px + panelW - 278,
      y: py + 269,
      w: 186,
      h: 76,
      label: '立即同步',
      tone: 'sky',
      fontSize: 24,
      onTap: () => {
        this.sound.play('tap', 1.08);
        cloudStatusTxt.text = '云端同步中…';
        void this.publish.syncNow().then((res) => {
          this.showToast(res.message);
          if (this.activeModalKind === 'settings') {
            this.showSettingsModal();
          }
        });
      },
    });
    host.addChild(syncBtn.container);

    // Neutral Player ID + One-Click Copy (Base Kit #6 Mandatory)
    const neutralId = this.publish.getNeutralPlayerId();
    host.addChild(createInsetWell(px + 68, py + 384, panelW - 136, 116));
    const idSub = makeText('玩家 ID（客服查询用）', 22, 0x8d546a, true);
    idSub.position.set(px + 98, py + 402);
    const idLbl = makeText(neutralId, 28, 0x622a40, true);
    idLbl.position.set(px + 98, py + 436);
    host.addChild(idSub, idLbl);

    const copyBtn = createJellyButton({
      x: px + panelW - 262,
      y: py + 404,
      w: 170,
      h: 76,
      label: '复制 ID',
      tone: 'cream',
      fontSize: 24,
      onTap: () => {
        this.publish.copyText(neutralId);
        this.sound.play('tap', 1.1);
        this.showToast(`已复制玩家 ID：${neutralId}`);
      },
    });
    host.addChild(copyBtn.container);

    // Dynamic Version Footer bound to FiveTapTrigger (Base Kit #6 Mandatory — ZERO GM words for regular players!)
    const verHit = new PIXI.Container();
    verHit.position.set(this.vp.logicW * 0.5, py + 542);
    const verTxt = makeText(this.publish.getVersionFooter(), 23, 0x8f5d72, true);
    verTxt.anchor.set(0.5);
    verHit.addChild(verTxt);
    wireTactileTap(
      verHit,
      () => {
        if (this.diagFiveTap.recordTap()) {
          this.sound.play('tap', 1.15);
          this.showDiagnosticModal();
        }
      },
      { hitRect: new PIXI.Rectangle(-320, -32, 640, 64), vibrate: false },
    );
    host.addChild(verHit);

    if (gmAllowed) {
      const gmEntryBtn = createJellyButton({
        x: px + 68,
        y: py + 586,
        w: panelW - 136,
        h: 102,
        label: '🛠 开发者调试台 (GM · 跳关 / 清档)',
        tone: 'purple',
        fontSize: 27,
        onTap: () => {
          if (!this.publish.isGmAllowed()) return;
          this.sound.play('tap', 1.12);
          this.showGmModal();
        },
      });
      host.addChild(gmEntryBtn.container);
    }

    const closeBtn = createJellyButton({
      x: px + 226,
      y: gmAllowed ? py + 720 : py + 602,
      w: 368,
      h: 102,
      label: '完成返回',
      tone: 'primary',
      fontSize: 30,
      onTap: () => {
        this.sound.play('tap', 1.0);
        this.closeModal();
      },
    });
    host.addChild(bgmBtn.container, sfxBtn.container, closeBtn.container);
  }

  showDiagnosticModal(): void {
    const host = this.openModal('diagnostics', true);
    const panelW = 836;
    const panelH = 900;
    const px = (this.vp.logicW - panelW) * 0.5;
    const py = (this.vp.logicH - panelH) * 0.5;

    host.addChild(createModalPanel(px, py, panelW, panelH));
    host.addChild(createRibbonBanner('gold', this.vp.logicW * 0.5, py + 4, 520, 114, '账号诊断信息', 34));
    host.addChild(createCloseButton(px + panelW - 14, py + 14, 92, () => this.closeModal()));

    let snap = this.publish.getDiagnosticSnapshot();
    this.lastRenderedGmAllowed = snap.gmAllowed;
    let liveClaimCode = '';
    const renderBodyText = (claimStatus: string) => {
      const lines = [
        `客户端版本：${snap.version.diagnosticSummary}`,
        `玩家短码：${snap.playerCode}  ·  平台：${snap.platform}`,
        `OpenID：${snap.openId}`,
        `UnionID：${snap.unionId}`,
        `权限状态：${snap.gmSource}`,
        `存档状态：${snap.cloudStatus}`,
        `一次性认领码：${claimStatus}`,
      ];
      if (snap.lastNetworkHint) {
        lines.push(`⚠ ${snap.lastNetworkHint}`);
      }
      return lines.join('\n');
    };

    host.addChild(createInsetWell(px + 54, py + 106, panelW - 108, 496));
    const body = makeText(renderBodyText('申请中…'), 21, 0x5c3648, true, {
      lineHeight: 36,
      wordWrapWidth: panelW - 152,
    });
    body.position.set(px + 78, py + 122);
    host.addChild(body);

    const hintTxt = makeText(
      snap.domainBlocked
        ? '提示：请先点右上角「…→打开调试」临时放行，或于微信后台配置 request 合法域名'
        : '提示：一次性认领码 5 分钟内有效，用于客服与后台核验账号状态',
      19,
      snap.domainBlocked ? 0xc2274b : 0x9b687c,
      true,
    );
    hintTxt.anchor.set(0.5);
    hintTxt.position.set(this.vp.logicW * 0.5, py + 576);
    host.addChild(hintTxt);

    // Async fetch 5-minute 6-digit claim code via unified GameManageClient
    void this.publish.requestClaimCode().then((reply) => {
      if (this.activeModalKind !== 'diagnostics' || body.destroyed) return;
      snap = this.publish.getDiagnosticSnapshot();
      if (reply.ok && reply.claimCode) {
        liveClaimCode = reply.claimCode;
        body.text = renderBodyText(`${reply.claimCode}（${Math.ceil((reply.expiresInSec || 300) / 60)} 分钟有效）`);
      } else {
        body.text = renderBodyText(`暂未获取（${reply.error || '离线模式'}）`);
      }
    });

    const copyCodeBtn = createJellyButton({
      x: px + 54,
      y: py + 618,
      w: 350,
      h: 96,
      label: '复制认领码',
      tone: 'gold',
      fontSize: 27,
      onTap: () => {
        const text = liveClaimCode || snap.playerCode;
        this.publish.copyText(text);
        this.sound.play('tap', 1.1);
        this.showToast(liveClaimCode ? `已复制一次性认领码：${liveClaimCode}` : `已复制玩家短码：${snap.playerCode}`);
      },
    });

    const refreshBtn = createJellyButton({
      x: px + panelW - 404,
      y: py + 618,
      w: 350,
      h: 96,
      label: '刷新 UnionID/权限',
      tone: 'sky',
      fontSize: 25,
      onTap: () => {
        this.sound.play('tap', 1.08);
        this.showToast('正在强刷 UnionID 与远程权限…');
        void this.publish.refreshGameManage(true).then(() => {
          if (this.activeModalKind === 'diagnostics') {
            this.showDiagnosticModal();
          }
          if (this.publish.isGmAllowed()) {
            this.homeNeedsRebuild = false;
            this.homeHub.rebuildAll();
          }
        });
      },
    });
    host.addChild(copyCodeBtn.container, refreshBtn.container);

    if (this.publish.isGmAllowed()) {
      const gmBtn = createJellyButton({
        x: px + 54,
        y: py + 738,
        w: 350,
        h: 98,
        label: '进入调试台',
        tone: 'primary',
        fontSize: 28,
        onTap: () => {
          if (!this.publish.isGmAllowed()) return;
          this.sound.play('tap', 1.12);
          this.showGmModal();
        },
      });
      const okBtn = createJellyButton({
        x: px + panelW - 404,
        y: py + 738,
        w: 350,
        h: 98,
        label: '知道了',
        tone: 'cream',
        fontSize: 28,
        onTap: () => this.closeModal(),
      });
      host.addChild(gmBtn.container, okBtn.container);
    } else {
      const okBtn = createJellyButton({
        x: px + 238,
        y: py + 738,
        w: 360,
        h: 98,
        label: '知道了',
        tone: 'primary',
        fontSize: 28,
        onTap: () => this.closeModal(),
      });
      host.addChild(okBtn.container);
    }
  }

  // ==================== GM DEBUG PANEL (4-LAYER LOCK + MANDATORY ONE-CLICK SAVE WIPE) ====================
  showGmModal(): void {
    if (!this.publish.isGmAllowed()) return;
    const host = this.openModal('gm', true);
    const panelW = 876;
    const panelH = 1236;
    const px = (this.vp.logicW - panelW) * 0.5;
    const py = Math.max(this.vp.safeTop + 14, (this.vp.logicH - panelH) * 0.5);

    this.gmTargetLevel = Math.max(1, Math.min(TOTAL_CAMPAIGN_LEVELS, this.gmTargetLevel || this.save.data.currentLevel || 1));

    host.addChild(createModalPanel(px, py, panelW, panelH));
    host.addChild(createRibbonBanner('rose', this.vp.logicW * 0.5, py + 4, 580, 114, 'GM 调试控制台', 36));
    host.addChild(createCloseButton(px + panelW - 14, py + 14, 92, () => this.closeModal()));

    const snap = this.publish.getDiagnosticSnapshot();
    host.addChild(createInsetWell(px + 58, py + 108, panelW - 116, 82));
    const statusLine = makeText(
      `${snap.gmSource}  ·  已解锁 L${this.save.data.unlockedLevel}/${TOTAL_CAMPAIGN_LEVELS}  ·  💰${this.save.data.coins}`,
      21,
      0x5c243a,
      true,
      { align: 'center' },
    );
    statusLine.anchor.set(0.5);
    statusLine.position.set(this.vp.logicW * 0.5, py + 149);
    host.addChild(statusLine);

    // 1. MANDATORY STUDIO STANDARD: One-Click Save Wipe (Local Dual-Slot + Cloud Override)
    const wipeBtn = createJellyButton({
      x: px + 58,
      y: py + 206,
      w: panelW - 116,
      h: 104,
      label: '↺ 一键清档（清空本地双槽 + 同步覆写云端）',
      subLabel: 'GM 标准必备 · 重置至第 1 关全新新手档案',
      tone: 'primary',
      fontSize: 27,
      onTap: () => {
        if (!this.publish.isGmAllowed()) return;
        this.sound.play('tap', 1.05);
        this.showGmWipeConfirmModal();
      },
    });
    host.addChild(wipeBtn.container);

    // 2. 30-Level Difficulty Curve Direct Inspector
    const jumpCardY = py + 328;
    host.addChild(createPastryCard('cream', px + 58, jumpCardY, panelW - 116, 412));
    const jumpHeader = makeText('🎯 30 关难度体系直达验收', 26, 0x5c243a, true);
    jumpHeader.position.set(px + 86, jumpCardY + 20);
    host.addChild(jumpHeader);

    const targetSpec = getLevelSpec(this.gmTargetLevel);
    const roleMeta = ROLE_META[targetSpec.role];
    const stepY = jumpCardY + 66;
    const stepBtns: Array<{ label: string; delta: number; x: number }> = [
      { label: '-5', delta: -5, x: px + 84 },
      { label: '-1', delta: -1, x: px + 186 },
      { label: '+1', delta: 1, x: px + 592 },
      { label: '+5', delta: 5, x: px + 694 },
    ];
    for (const sb of stepBtns) {
      const b = createJellyButton({
        x: sb.x,
        y: stepY,
        w: 92,
        h: 72,
        label: sb.label,
        tone: 'cream',
        fontSize: 26,
        onTap: () => {
          this.sound.play('tap', 1.04);
          this.gmTargetLevel = Math.max(1, Math.min(TOTAL_CAMPAIGN_LEVELS, this.gmTargetLevel + sb.delta));
          this.showGmModal();
        },
      });
      host.addChild(b.container);
    }

    host.addChild(createInsetWell(px + 288, stepY, 294, 72));
    const targetTxt = makeText(`第 ${this.gmTargetLevel} 关 · ${roleMeta.shortLabel}`, 25, roleMeta.textHex, true);
    targetTxt.anchor.set(0.5);
    targetTxt.position.set(px + 435, stepY + 36);
    host.addChild(targetTxt);

    const launchBtn = createJellyButton({
      x: px + 84,
      y: jumpCardY + 154,
      w: panelW - 168,
      h: 82,
      label: `跳至第 ${this.gmTargetLevel} 关并立即进战斗试玩`,
      tone: 'mint',
      fontSize: 27,
      onTap: () => {
        if (!this.publish.isGmAllowed()) return;
        this.sound.play('tap', 1.15);
        const lv = this.save.gmJumpToLevel(this.gmTargetLevel);
        this.enterBattle(lv);
        this.showToast(`GM 已跳转至第 ${lv} 关`);
      },
    });
    host.addChild(launchBtn.container);

    // 8 Milestone Difficulty Quick-Jump Pills (L1/L3/L5/L9/L15/L20/L29/L30)
    const milestones: Array<{ lv: number; label: string }> = [
      { lv: 1, label: 'L1 新手' },
      { lv: 3, label: 'L3 冰壳王' },
      { lv: 5, label: 'L5 草莓王' },
      { lv: 9, label: 'L9 双Boss' },
      { lv: 15, label: 'L15 中章王' },
      { lv: 20, label: 'L20 糖霜链' },
      { lv: 29, label: 'L29 终极难' },
      { lv: 30, label: 'L30 终章' },
    ];
    milestones.forEach((m, idx) => {
      const col = idx % 4;
      const row = Math.floor(idx / 4);
      const bx = px + 84 + col * 180;
      const by = jumpCardY + 252 + row * 74;
      const btn = createJellyButton({
        x: bx,
        y: by,
        w: 168,
        h: 64,
        label: m.label,
        tone: m.lv === 5 || m.lv === 9 || m.lv === 29 ? 'gold' : 'sky',
        fontSize: 21,
        onTap: () => {
          if (!this.publish.isGmAllowed()) return;
          this.sound.play('tap', 1.12);
          this.gmTargetLevel = m.lv;
          const lv = this.save.gmJumpToLevel(m.lv);
          this.enterBattle(lv);
          this.showToast(`GM 已直达 ${m.label}`);
        },
      });
      host.addChild(btn.container);
    });

    // 3. Economy / Battle / Collection Debug Grid (2x3)
    const gridY = py + 762;
    const gridActions: Array<{
      label: string;
      tone: 'sky' | 'gold' | 'mint' | 'purple' | 'cream';
      onTap: () => void;
    }> = [
      {
        label: '🔓 解锁全 30 关',
        tone: 'sky',
        onTap: () => {
          if (!this.publish.isGmAllowed()) return;
          this.save.gmUnlockAllLevels();
          this.sound.play('clear');
          this.homeHub.rebuildAll();
          this.showToast('已解锁全部 30 关，可去地图任意挑选！');
          this.showGmModal();
        },
      },
      {
        label: '⚡ 当前关秒胜',
        tone: 'gold',
        onTap: () => {
          if (!this.publish.isGmAllowed()) return;
          if (this.scene === 'battle' && this.sim.phase === 'playing') {
            this.closeModal();
            this.sim.gmInstantWin();
            this.showToast('GM 秒胜触发！');
          } else {
            const cur = this.save.data.currentLevel;
            const spec = getLevelSpec(cur);
            this.save.recordLevelWin(cur, 3, spec.rewardCoins, 20, 3, spec.rewardCharmId);
            this.gmTargetLevel = this.save.data.currentLevel;
            this.homeHub.rebuildAll();
            this.sound.play('clear');
            this.showToast(`GM 已 3★ 跳过第 ${cur} 关！`);
            this.showGmModal();
          }
        },
      },
      {
        label: '💰 +5000 奶油币',
        tone: 'gold',
        onTap: () => {
          if (!this.publish.isGmAllowed()) return;
          this.save.gmGrantResources(5000, 0);
          this.sound.play('tap', 1.15);
          this.homeHub.rebuildAll();
          this.showToast('GM 发放 +5000 奶油币！');
          this.showGmModal();
        },
      },
      {
        label: '🎒 3 大道具各 +10',
        tone: 'mint',
        onTap: () => {
          if (!this.publish.isGmAllowed()) return;
          this.save.gmGrantResources(0, 10);
          this.sound.play('tap', 1.15);
          this.showToast('GM 发放洗牌/彩虹/增位各 +10！');
          this.showGmModal();
        },
      },
      {
        label: '🛠 工坊升至满级',
        tone: 'purple',
        onTap: () => {
          if (!this.publish.isGmAllowed()) return;
          this.save.gmMaxWorkshop();
          this.sound.play('rainbow');
          this.homeHub.rebuildAll();
          this.showToast('工坊能量与猫窝已升至满级！');
          this.showGmModal();
        },
      },
      {
        label: '🎁 解锁全镇店藏品',
        tone: 'cream',
        onTap: () => {
          if (!this.publish.isGmAllowed()) return;
          this.save.gmUnlockAllCharms();
          this.sound.play('meow');
          this.homeHub.rebuildAll();
          this.showToast('已解锁全部 4 个镇店捏捏藏品！');
          this.showGmModal();
        },
      },
    ];

    gridActions.forEach((act, idx) => {
      const col = idx % 2;
      const row = Math.floor(idx / 2);
      const bx = px + 58 + col * 388;
      const by = gridY + row * 106;
      const b = createJellyButton({
        x: bx,
        y: by,
        w: 372,
        h: 92,
        label: act.label,
        tone: act.tone,
        fontSize: 25,
        onTap: act.onTap,
      });
      host.addChild(b.container);
    });

    const closeBtn = createJellyButton({
      x: px + 258,
      y: py + 1102,
      w: 360,
      h: 92,
      label: '关闭调试台',
      tone: 'cream',
      fontSize: 28,
      onTap: () => {
        this.sound.play('tap', 1.0);
        this.closeModal();
      },
    });
    host.addChild(closeBtn.container);
  }

  showGmWipeConfirmModal(): void {
    if (!this.publish.isGmAllowed()) return;
    const host = this.openModal('gm_wipe_confirm', true);
    const panelW = 796;
    const panelH = 588;
    const px = (this.vp.logicW - panelW) * 0.5;
    const py = (this.vp.logicH - panelH) * 0.5;

    host.addChild(createModalPanel(px, py, panelW, panelH));
    host.addChild(createRibbonBanner('rose', this.vp.logicW * 0.5, py + 4, 520, 114, '确认一键清档？', 36));
    host.addChild(createCloseButton(px + panelW - 14, py + 14, 92, () => this.showGmModal()));

    host.addChild(createInsetWell(px + 64, py + 124, panelW - 128, 256));
    const warn = makeText(
      '将彻底清空本地主备双槽存档，\n并同步覆写云端存档为第 1 关全新新手档！\n\n关卡进度、奶油币、工坊等级与藏品\n都会全部重置，操作无法撤销。',
      25,
      0x7c203e,
      true,
      { align: 'center', lineHeight: 40 },
    );
    warn.anchor.set(0.5);
    warn.position.set(this.vp.logicW * 0.5, py + 252);
    host.addChild(warn);

    const cancelBtn = createJellyButton({
      x: px + 64,
      y: py + 422,
      w: 306,
      h: 104,
      label: '取消返回',
      tone: 'cream',
      fontSize: 28,
      onTap: () => {
        this.sound.play('tap', 0.96);
        this.showGmModal();
      },
    });

    const confirmBtn = createJellyButton({
      x: px + 392,
      y: py + 422,
      w: 340,
      h: 104,
      label: '确认清档重置',
      tone: 'primary',
      fontSize: 29,
      onTap: () => {
        if (!this.publish.isGmAllowed()) return;
        this.sound.play('frost_shatter');
        void this.publish.gmWipeSave().then((res) => {
          this.gmTargetLevel = 1;
          this.sim.startLevel(1, { buffs: this.save.getWorkshopBuffs(), consecutiveFails: 0 });
          this.sim.phase = 'title';
          this.enterHome('home', true);
          this.showToast(res.message, 3.2);
        });
      },
    });
    host.addChild(cancelBtn.container, confirmBtn.container);
  }

  requestRewardedAd(
    placement: RewardedAdPlacement,
    title: string,
    desc: string,
    onReward: () => void,
  ): void {
    this.adService.showRewarded({
      placement,
      title,
      desc,
      onReward,
      onCancelOrFail: (msg) => {
        if (msg) this.showToast(msg);
      },
      onFallbackSimModal: (t, d, onComplete) => {
        this.activeSimAdPlacement = placement;
        this.showRewardedAdModal(t, d, () => {
          this.activeSimAdPlacement = null;
          onComplete();
        });
      },
    });
  }

  showRewardedAdModal(title: string, desc: string, onReward: () => void): void {
    const host = this.openModal('rewarded_ad', false);
    const panelW = 796;
    const panelH = 560;
    const px = (this.vp.logicW - panelW) * 0.5;
    const py = (this.vp.logicH - panelH) * 0.5;

    host.addChild(createModalPanel(px, py, panelW, panelH));
    host.addChild(createRibbonBanner('gold', this.vp.logicW * 0.5, py + 4, 580, 118, title, 33));

    const d = makeText(desc, 25, 0x6b3a50, true, { align: 'center', wordWrapWidth: 650, lineHeight: 38 });
    d.anchor.set(0.5);
    d.position.set(this.vp.logicW * 0.5, py + 186);

    host.addChild(createInsetWell(px + 72, py + 266, panelW - 144, 102));
    const cdText = makeText('体验版激励视频模拟播放中：2 秒后发放奖励…', 25, 0xc82b68, true);
    cdText.anchor.set(0.5);
    cdText.position.set(this.vp.logicW * 0.5, py + 317);
    this.adCountdownText = cdText;
    this.adTimer = 1.5;
    this.adRewardCallback = onReward;

    const cancelBtn = createJellyButton({
      x: px + 224,
      y: py + 408,
      w: 348,
      h: 98,
      label: '暂不观看',
      tone: 'cream',
      fontSize: 28,
      onTap: () => {
        this.sound.play('tap', 0.92);
        this.closeModal();
      },
    });
    host.addChild(d, cdText, cancelBtn.container);
  }

  // ==================== TOAST ====================
  private buildToast(): void {
    this.toastContainer.position.set(this.vp.logicW * 0.5, this.vp.logicH - this.vp.safeBottom - 220);
    this.toastContainer.visible = false;
    this.toastText = makeText('', 25, 0xffffff, true, { align: 'center' });
    this.toastText.anchor.set(0.5);
    this.toastContainer.addChild(this.toastBg, this.toastText);
  }

  showToast(msg: string, durationSec = 2.4): void {
    this.toastText.text = msg;
    const padW = Math.min(this.vp.logicW - 88, Math.max(360, this.toastText.width + 72));
    this.toastBg.clear();
    this.toastBg.beginFill(0x4b1d33, 0.92);
    this.toastBg.lineStyle(3, 0xf2c47c, 0.9);
    this.toastBg.drawRoundedRect(-padW * 0.5, -34, padW, 68, 34);
    this.toastBg.endFill();
    this.toastTimer = durationSec;
    this.toastContainer.visible = true;
    this.toastContainer.alpha = 1;
  }

  // ==================== PER-FRAME UPDATE ====================
  update(dt: number): void {
    if (this.transitionAlpha > 0) {
      this.transitionAlpha = Math.max(0, this.transitionAlpha - dt * 3.4);
      this.transitionCurtain.alpha = this.transitionAlpha;
      if (this.transitionAlpha === 0) this.transitionCurtain.visible = false;
    }

    if (this.toastTimer > 0) {
      this.toastTimer -= dt;
      if (this.toastTimer < 0.35) this.toastContainer.alpha = Math.max(0, this.toastTimer / 0.35);
      if (this.toastTimer <= 0) this.toastContainer.visible = false;
    }

    if (this.adTimer > 0 && this.adRewardCallback) {
      this.adTimer -= dt;
      if (this.adCountdownText) {
        this.adCountdownText.text = `体验版激励视频播放中：${Math.max(1, Math.ceil(this.adTimer))} 秒后领奖…`;
      }
      if (this.adTimer <= 0) {
        const cb = this.adRewardCallback;
        this.activeSimAdPlacement = null;
        this.closeModal();
        vibrateLight();
        cb();
      }
    }

    if (this.scene === 'home') {
      this.homeHub.update(dt);
      return;
    }

    // Dirty-flagged Minimal Top Battle HUD updates (100% aligned with exact bottom cannon ammo sum!)
    const lv = this.sim.levelSpec;
    const totalUnits = this.sim.totalUnitsInLevel || this.sim.totalNodesInLevel;
    const curUnits = Math.min(totalUnits, this.sim.poppedUnits);
    const hudKey = `${lv.id}:${curUnits}/${totalUnits}`;
    if (hudKey !== this.lastHudKey) {
      this.lastHudKey = hudKey;
      const isDailyTrial = lv.id >= 100;
      this.hudLevelText.text = isDailyTrial ? `每日试炼` : `第 ${lv.id} 关`;
      this.hudProgText.text = `${curUnits} / ${totalUnits}`;

      const ratio = totalUnits > 0 ? Math.min(1, curUnits / totalUnits) : 0;
      this.hudProgBarHost.removeChildren();
      this.hudProgBarHost.addChild(createGlazedBar(this.hudProgTrackX, this.hudProgTrackY, this.hudProgBarW, 24, ratio, 'rose'));
      for (const frac of [0.35, 0.7, 0.96]) {
        const sg = new PIXI.Graphics();
        drawVectorStar(sg, this.hudProgTrackX + this.hudProgBarW * frac, this.hudProgTrackY + 12, 8.5, 4.2, 0xffe073, 0xb86c08);
        this.hudProgBarHost.addChild(sg);
      }
    }

    if (this.sim.combo !== this.lastCombo) {
      this.lastCombo = this.sim.combo;
      if (this.sim.combo >= 4) {
        this.comboContainer.visible = true;
        this.comboText.text = `连消 ×${this.sim.combo} 🔥`;
        this.comboPulse = 1;
      } else {
        this.comboContainer.visible = false;
      }
    }
    if (this.comboPulse > 0) {
      this.comboPulse = Math.max(0, this.comboPulse - dt * 5);
      this.comboContainer.scale.set(1 + Math.sin(this.comboPulse * Math.PI) * 0.14);
    }

    // Dirty-flagged Bottom 3 Milestone-Locked Tactical Combat Boosters (ZERO wordy subtitles!)
    const highestLv = Math.max(this.save.data.unlockedLevel, lv.id);
    const vipActive = this.actions.isVipAirliftActive();

    for (const bs of this.boosterSlots) {
      const meta = TACTICAL_BOOSTERS.find((m) => m.key === bs.key)!;
      const unlockLv = getBoosterUnlockLevel(bs.key);
      const locked = highestLv < unlockLv;
      const count = this.save.getBoosterCount(bs.key);
      const isAd = !locked && count <= 0;
      const isVipSelected = bs.key === 'vip_airlift' && vipActive;
      const stateKey = `${locked}:${count}:${isVipSelected}`;
      if (stateKey === bs.lastStateKey) continue;
      bs.lastStateKey = stateKey;

      const w = 310;
      const h = 112;
      bs.skinHolder.removeChildren();
      const padTex = locked
        ? 'ui_booster_pad_stock'
        : isVipSelected
          ? 'ui_booster_pad_urgent'
          : isAd
            ? 'ui_booster_pad_ad'
            : 'ui_booster_pad_stock';
      const pad = createNineSlice(padTex, -w * 0.5, -h * 0.5, w, h, 38, 34, 38, 42);
      if (locked) pad.alpha = 0.62;
      bs.skinHolder.addChild(pad);

      // Luminous porcelain nest cradling icon (or crisp vector padlock when milestone-locked!)
      bs.iconNest.clear();
      bs.lockGfx.clear();
      const nestX = -w * 0.5 + 56;
      const nestY = -2;
      bs.iconNest.lineStyle(2.5, isAd ? 0xd0ffe6 : isVipSelected ? 0xfff0b8 : 0xe8c4b0, locked ? 0.6 : 0.94);
      bs.iconNest.beginFill(
        isAd ? 0x0a6c46 : isVipSelected ? 0xb32652 : locked ? 0xeae0e4 : 0xfff8f0,
        isAd || isVipSelected ? 0.42 : 0.96,
      );
      bs.iconNest.drawCircle(nestX, nestY, 36);
      bs.iconNest.endFill();

      if (locked) {
        bs.icon.visible = false;
        // Crisp vector padlock inside nest
        const lg = bs.lockGfx;
        lg.lineStyle(4.5, 0x8f7a85, 1);
        lg.arc(nestX, nestY - 6, 10, Math.PI, 0);
        lg.lineStyle(2.5, 0x73606a, 1);
        lg.beginFill(0xb8a6b0, 1);
        lg.drawRoundedRect(nestX - 14, nestY - 4, 28, 22, 6);
        lg.endFill();

        bs.nameText.text = `第${unlockLv}关`;
        bs.nameText.style.fill = 0x8d7b85;
        bs.nameText.style.strokeThickness = 0;
        bs.badgeBg.clear();
        bs.adBadgeIcon.visible = false;
        bs.badgeText.visible = false;
        continue;
      }

      bs.icon.visible = true;
      bs.icon.alpha = 1;
      bs.nameText.text = isVipSelected ? '点棋盘炮' : meta.name;
      const darkPad = isAd || isVipSelected;
      bs.nameText.style.fill = darkPad ? 0xffffff : 0x5c243a;
      bs.nameText.style.stroke = darkPad ? (isVipSelected ? 0x6b1030 : 0x064f2c) : 0x000000;
      bs.nameText.style.strokeThickness = darkPad ? 4 : 0;

      // Corner circular medallion (top-right): pure numeral count OR cinema-clapper AD badge!
      bs.badgeBg.clear();
      const bx = w * 0.5 - 16;
      const by = -h * 0.5 + 12;
      if (isAd) {
        bs.badgeBg.beginFill(0x3a1222, 0.24);
        bs.badgeBg.drawCircle(bx, by + 3, 25);
        bs.badgeBg.endFill();
        bs.badgeBg.lineStyle(3.5, 0xffffff, 1);
        bs.badgeBg.beginFill(0xf59f0b, 1);
        bs.badgeBg.drawCircle(bx, by, 24);
        bs.badgeBg.endFill();
        fitSpriteToBox(bs.adBadgeIcon, 'icon_ad_video_white', 32);
        bs.adBadgeIcon.visible = true;
        bs.adBadgeIcon.position.set(bx, by);
        bs.badgeText.visible = false;
      } else {
        bs.badgeBg.beginFill(0x28121e, 0.22);
        bs.badgeBg.drawCircle(bx, by + 3, 24);
        bs.badgeBg.endFill();
        bs.badgeBg.lineStyle(3.5, 0xffffff, 1);
        bs.badgeBg.beginFill(isVipSelected ? 0xffa617 : 0x18a86e, 1);
        bs.badgeBg.drawCircle(bx, by, 23);
        bs.badgeBg.endFill();
        bs.adBadgeIcon.visible = false;
        bs.badgeText.visible = true;
        bs.badgeText.text = `${count}`;
        bs.badgeText.position.set(bx, by);
      }
    }
  }
}
