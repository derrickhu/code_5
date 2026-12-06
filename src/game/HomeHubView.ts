// @size-exempt
/**
 * 《奶油捏捏消》v1.5 零冗字体验优先 · 渐进解锁 · 气泡迎新局外主城大厅
 * - 主体画面极简清爽（无大段说明文、无开始按钮播放三角误导、无程序员调试快捷条）
 * - 按闯关节奏渐进解锁外围系统（L1专注开局 -> 过L1解锁工坊/橱窗 -> 过L2解锁福利 -> 过L3解锁冒险）
 * - 首次进入任意系统自动弹出软萌奶油猫迎新气泡，详情按需点击「?」或图鉴卡片查看
 */
import * as PIXI from 'pixi.js';
import { FiveTapTrigger, formatVersionFooter } from '@gp/publish-sdk';
import type { SoundManager } from '../audio/SoundManager';
import { CHAPTERS, DIY_CHARMS, getLevelSpec, LEVELS, TOTAL_CAMPAIGN_LEVELS } from '../balance/chapters';
import { DAILY_CHALLENGES } from '../balance/dailyChallenges';
import {
  DAILY_QUESTS,
  GACHA_POOL,
  OBSTACLE_CODEX,
  ROLE_META,
  SEVEN_DAY_REWARDS,
  TACTICAL_BOOSTERS,
} from '../balance/metaSystems';
import {
  computeOfflineJarCoins,
  computeWorkshopBuffs,
  DECOR_THEMES,
  getBlasterChargeUpgradeCost,
  getKittenNestUpgradeCost,
  getOfflineJarCapacity,
  MAX_WORKSHOP_LV,
} from '../balance/workshop';
import { getLoadedTexture, isTextureLoaded } from '../core/TexLoader';
import { APP_BUILD_VERSION, type RewardedAdPlacement } from '../core/CloudConfig';
import type { ViewportMetrics } from '../core/ViewportLayout';
import type { SaveStore } from '../sim/SaveStore';
import {
  createCloseButton,
  createDockBar,
  createGlazedBar,
  createHudPill,
  createIconSprite,
  createInsetWell,
  createJellyButton,
  createModalPanel,
  createPastryCard,
  createRedDot,
  createRibbonBanner,
  createWidgetBadge,
  drawStarsRow,
  makeText,
  wireTactileTap,
} from './UiPrimitives';

export type HomeTabId = 'shelf' | 'workshop' | 'home' | 'map' | 'welfare';
export type WelfareSubTab = 'checkin' | 'quests' | 'gacha';
export type MapSubTab = 'levels' | 'codex';

export interface HomeHubCallbacks {
  onPlayLevel: (levelId: number) => void;
  onOpenSettings: () => void;
  onOpenDiagnostics: () => void;
  onOpenGm: () => void;
  isGmAllowed: () => boolean;
  onWatchRewardedAd: (
    placement: RewardedAdPlacement,
    title: string,
    desc: string,
    onReward: () => void,
  ) => void;
  onShowToast: (msg: string) => void;
  onThemeChanged: () => void;
}

interface AmbientBubble {
  gfx: PIXI.Graphics;
  x: number;
  y: number;
  vy: number;
  swayAmp: number;
  swayFreq: number;
  phase: number;
}

interface CounterCharmAnim {
  container: PIXI.Container;
  sprite: PIXI.Sprite;
  baseY: number;
  baseScale: number;
  amp: number;
  phase: number;
  unlocked: boolean;
}

const DOCK_CORE_H = 182;
const DOCK_CENTERS = [110, 320, 540, 760, 970] as const;

const SYSTEM_WELCOME_COPY: Record<
  Exclude<HomeTabId, 'home'>,
  { title: string; body: string; homeHint: string; name: string }
> = {
  workshop: {
    name: '工坊',
    title: '欢迎来到泡泡工坊！',
    body: '用闯关赚的奶油币升级炮台火力和离线奶油罐，闯关更轻松～',
    homeHint: '赚到奶油币啦！点下方【工坊】升级炮台试试～',
  },
  shelf: {
    name: '橱窗',
    title: '欢迎来到甜品橱窗！',
    body: '收集的捏捏摆件都能戳着玩，还能给甜品屋换上新主题哦～',
    homeHint: '【橱窗】也开放啦，来戳戳可爱的捏捏摆件吧～',
  },
  welfare: {
    name: '福利',
    title: '欢迎来到福利中心！',
    body: '每日签到、甜蜜任务和免费扭蛋都能领奶油币与战术道具～',
    homeHint: '【福利】解锁啦！每日签到和免费扭蛋等你来领～',
  },
  map: {
    name: '挑战',
    title: '欢迎来到每日挑战！',
    body: '每天 3 场特色主题试炼，赢专属奶油币和战术道具；切到【图鉴】可查破阵妙招～',
    homeHint: '【挑战】开放啦！特色主题试炼赢专属道具，快来试试～',
  },
};

export class HomeHubView {
  readonly root = new PIXI.Container();

  private readonly save: SaveStore;
  private readonly sound: SoundManager;
  private readonly vp: ViewportMetrics;
  private readonly cb: HomeHubCallbacks;
  private readonly rightSafeX: number;
  private readonly dockTopY: number;

  private activeTab: HomeTabId = 'home';
  private activeChapter = 1;
  private activeMapSub: MapSubTab = 'levels';
  private activeWelfareSub: WelfareSubTab = 'checkin';

  private bgLayer = new PIXI.Container();
  private bgSprite = new PIXI.Sprite();
  private themeTintGfx = new PIXI.Graphics();
  private bubbleLayer = new PIXI.Container();
  private ambientBubbles: AmbientBubble[] = [];

  private contentLayer = new PIXI.Container();
  private topBarLayer = new PIXI.Container();
  private navLayer = new PIXI.Container();
  /** Contextual Mascot Speech Bubbles & On-Demand Popovers (`?` / Codex card tips). */
  private guideLayer = new PIXI.Container();

  private counterAnims: CounterCharmAnim[] = [];
  private homeLogoSprite: PIXI.Sprite | null = null;
  private homeLogoBaseY = 0;
  private heroPlayBtnContainer: PIXI.Container | null = null;
  private guideBubbleBox: PIXI.Container | null = null;
  private guideBubbleBaseY = 0;
  private activeGuideId: string | null = null;
  private dockPulseRing: PIXI.Graphics | null = null;
  private gachaMachineSprite: PIXI.Sprite | null = null;
  private gachaShakeTimer = 0;
  private animTime = 0;
  private pokeCount = 0;
  private floatingTexts: Array<{ text: PIXI.Text; vy: number; life: number; maxLife: number }> = [];
  private readonly versionFiveTap: FiveTapTrigger;

  constructor(save: SaveStore, sound: SoundManager, vp: ViewportMetrics, cb: HomeHubCallbacks) {
    this.save = save;
    this.sound = sound;
    this.vp = vp;
    this.cb = cb;
    this.rightSafeX = Math.max(760, Math.min(vp.logicW - 20, vp.capsuleAvoidRightX));
    this.dockTopY = vp.logicH - vp.safeBottom - DOCK_CORE_H;
    this.activeChapter = Math.max(1, Math.min(6, Math.ceil(this.save.data.currentLevel / 5)));

    this.versionFiveTap = new FiveTapTrigger(5, 3000);

    this.root.addChild(
      this.bgLayer,
      this.bubbleLayer,
      this.contentLayer,
      this.topBarLayer,
      this.navLayer,
      this.guideLayer,
    );
    this.buildBackground();
    this.rebuildAll();
  }

  getActiveTab(): HomeTabId {
    return this.activeTab;
  }

  hasActiveGuide(): boolean {
    return this.activeGuideId !== null;
  }

  dismissGuide(): void {
    const wasHomeHint = this.activeGuideId?.startsWith('home_hint_') ?? false;
    if (this.activeGuideId) {
      if (this.activeGuideId.startsWith('welcome_') || wasHomeHint) {
        this.save.markGuideSeen(this.activeGuideId);
      }
      this.activeGuideId = null;
    }
    this.guideBubbleBox = null;
    this.guideLayer.removeChildren();
    if (wasHomeHint && this.activeTab === 'home') {
      this.rebuildAll();
    }
  }

  setTab(tab: HomeTabId, opts?: { welfareSub?: WelfareSubTab; mapSub?: MapSubTab; chapter?: number; force?: boolean }): void {
    if (!opts?.force && !this.save.isTabUnlocked(tab)) {
      const reqLv = this.save.getTabUnlockLevel(tab);
      const tabName = tab === 'home' ? '甜品屋' : SYSTEM_WELCOME_COPY[tab].name;
      this.sound.play('alarm', 1.05, 0.25);
      this.cb.onShowToast(`通关第 ${Math.max(1, reqLv - 1)} 关即可解锁【${tabName}】哦～`);
      return;
    }
    // Entering a newly unlocked tab satisfies its Home pointer hint cleanly
    if (tab !== 'home') {
      this.save.markGuideSeen(`home_hint_${tab}`);
    }
    this.activeTab = tab;
    if (opts?.welfareSub) this.activeWelfareSub = opts.welfareSub;
    if (opts?.mapSub) this.activeMapSub = opts.mapSub;
    if (opts?.chapter) this.activeChapter = Math.max(1, Math.min(6, opts.chapter));
    this.rebuildAll();
  }

  show(): void {
    this.root.visible = true;
    // If save was wiped or regressed to L1, always return cleanly to Home tab
    if (!this.save.isTabUnlocked(this.activeTab)) {
      this.activeTab = 'home';
    }
    this.activeChapter = Math.max(1, Math.min(6, Math.ceil(this.save.data.currentLevel / 5)));
    this.rebuildAll();
  }

  hide(): void {
    this.root.visible = false;
  }

  refreshTextures(): void {
    this.fitCoverHomeBg();
    this.rebuildAll();
  }

  private fitCoverHomeBg(): void {
    if (!isTextureLoaded('bg_home_shop')) return;
    const tex = getLoadedTexture('bg_home_shop');
    this.bgSprite.texture = tex;
    // Edge-to-edge COVER scaling across full logicW x logicH (ZERO top/bottom letterbox on ANY aspect ratio!)
    const scale = Math.max(this.vp.logicW / tex.width, this.vp.logicH / tex.height);
    this.bgSprite.anchor.set(0.5);
    this.bgSprite.scale.set(scale);
    this.bgSprite.position.set(this.vp.logicW * 0.5, this.vp.logicH * 0.5);
    this.bgSprite.visible = true;
  }

  /** Map a normalized Y fraction (0..1) of the 1080x1920 painted bg_home_shop.jpg to exact screen Y. */
  private mapBgFracToY(fracY: number): number {
    const scale = Math.max(this.vp.logicW / 1080, this.vp.logicH / 1920);
    return this.vp.logicH * 0.5 + (fracY - 0.5) * 1920 * scale;
  }

  rebuildAll(): void {
    this.applyThemeTint();
    this.buildTopResourceBar();
    this.buildBottomNavBar();
    this.buildActiveTabContent();
  }

  private buildBackground(): void {
    const fallback = new PIXI.Graphics();
    fallback.beginFill(0xf7e3d4, 1);
    fallback.drawRect(0, 0, this.vp.logicW, this.vp.logicH);
    fallback.endFill();
    this.bgLayer.addChild(fallback);

    this.bgSprite.visible = false;
    this.bgLayer.addChild(this.bgSprite);
    this.bgLayer.addChild(this.themeTintGfx);

    const palette = [0xffffff, 0xffd6e8, 0xfff0b8, 0xd8f5ec];
    for (let i = 0; i < 12; i++) {
      const r = 12 + (i % 4) * 8;
      const g = new PIXI.Graphics();
      g.lineStyle(2, 0xffffff, 0.48);
      g.beginFill(palette[i % palette.length], 0.14);
      g.drawCircle(0, 0, r);
      g.endFill();
      g.beginFill(0xffffff, 0.55);
      g.drawCircle(-r * 0.32, -r * 0.32, Math.max(2.5, r * 0.2));
      g.endFill();

      const bx = 64 + ((i * 197) % (this.vp.logicW - 128));
      const by = 180 + ((i * 251) % Math.max(400, this.vp.logicH - 420));
      g.position.set(bx, by);
      this.bubbleLayer.addChild(g);
      this.ambientBubbles.push({
        gfx: g,
        x: bx,
        y: by,
        vy: 13 + (i % 5) * 5,
        swayAmp: 10 + (i % 3) * 7,
        swayFreq: 0.7 + (i % 4) * 0.22,
        phase: i * 1.13,
      });
    }
  }

  private applyThemeTint(): void {
    this.themeTintGfx.clear();
    const theme = DECOR_THEMES.find((d) => d.id === this.save.data.equippedDecorId) ?? DECOR_THEMES[0];
    if (theme.id !== 'decor_strawberry') {
      this.themeTintGfx.beginFill(theme.borderHex, 0.12);
      this.themeTintGfx.drawRect(0, 0, this.vp.logicW, this.vp.logicH);
      this.themeTintGfx.endFill();
    }
    if (this.activeTab !== 'home') {
      this.themeTintGfx.beginFill(0xfaede2, 0.76);
      this.themeTintGfx.drawRect(0, 0, this.vp.logicW, this.vp.logicH);
      this.themeTintGfx.endFill();
    }
  }

  // ==================== REUSABLE MASCOT SPEECH BUBBLE & ON-DEMAND POPOVER ====================
  private showMascotSpeechBubble(opts: {
    guideId: string;
    title: string;
    body: string;
    cy: number;
    pointerX?: number;
    blocking?: boolean;
  }): void {
    this.guideLayer.removeChildren();
    this.activeGuideId = opts.guideId;

    if (opts.blocking) {
      const scrim = new PIXI.Graphics();
      scrim.beginFill(0x4a1d32, 0.22);
      scrim.drawRect(0, 0, this.vp.logicW, this.vp.logicH);
      scrim.endFill();
      scrim.eventMode = 'static';
      scrim.on('pointerdown', () => {
        this.sound.play('tap', 1.06);
        this.dismissGuide();
      });
      this.guideLayer.addChild(scrim);
    }

    const bw = 836;
    const bh = 166;
    const bx = Math.round((this.vp.logicW - bw) * 0.5);
    const box = new PIXI.Container();
    box.position.set(this.vp.logicW * 0.5, opts.cy);

    // Warm drop shadow + sculpted pastel porcelain speech bubble body
    const g = new PIXI.Graphics();
    g.beginFill(0x4d1b30, 0.22);
    g.drawRoundedRect(-bw * 0.5, -bh * 0.5 + 8, bw, bh, 34);
    g.endFill();

    g.lineStyle(4, 0xe86c9a, 0.98);
    g.beginFill(0xfffcf7, 0.99);
    g.drawRoundedRect(-bw * 0.5, -bh * 0.5, bw, bh, 34);
    g.endFill();

    // Inner delicate champagne hairline
    g.lineStyle(1.8, 0xf2cfa8, 0.7);
    g.drawRoundedRect(-bw * 0.5 + 8, -bh * 0.5 + 8, bw - 16, bh - 16, 26);

    // Optional downward pointer tail aiming straight at a newly unlocked bottom dock tab!
    if (opts.pointerX !== undefined) {
      const localPx = Math.max(-bw * 0.5 + 72, Math.min(bw * 0.5 - 72, opts.pointerX - (bx + bw * 0.5)));
      g.lineStyle(0);
      g.beginFill(0xe86c9a, 0.98);
      g.moveTo(localPx - 20, bh * 0.5 - 2);
      g.lineTo(localPx + 20, bh * 0.5 - 2);
      g.lineTo(localPx, bh * 0.5 + 24);
      g.closePath();
      g.endFill();

      g.beginFill(0xfffcf7, 1);
      g.moveTo(localPx - 15, bh * 0.5 - 5);
      g.lineTo(localPx + 15, bh * 0.5 - 5);
      g.lineTo(localPx, bh * 0.5 + 17);
      g.closePath();
      g.endFill();
    }
    box.addChild(g);

    // Cute strawberry squishy cat mascot medallion on left
    const avatarRing = new PIXI.Graphics();
    avatarRing.lineStyle(3.5, 0xf29eb9, 0.95);
    avatarRing.beginFill(0xffeef5, 1);
    avatarRing.drawCircle(-bw * 0.5 + 84, 0, 56);
    avatarRing.endFill();
    box.addChild(avatarRing);
    box.addChild(createIconSprite('pet_pink_cat', 94, -bw * 0.5 + 84, -2));

    const titleTxt = makeText(opts.title, 27, 0xc82b68, true);
    titleTxt.position.set(-bw * 0.5 + 160, -bh * 0.5 + 24);
    box.addChild(titleTxt);

    const bodyTxt = makeText(opts.body, 23, 0x5c2c40, true, {
      wordWrapWidth: bw - 210,
      lineHeight: 32,
    });
    bodyTxt.position.set(-bw * 0.5 + 160, -bh * 0.5 + 64);
    box.addChild(bodyTxt);

    // Subtle tap-to-dismiss pill at top-right
    const okBg = new PIXI.Graphics();
    okBg.beginFill(0xffe7f1, 1);
    okBg.drawRoundedRect(bw * 0.5 - 118, -bh * 0.5 + 20, 94, 34, 17);
    okBg.endFill();
    const okTxt = makeText('知道了', 19, 0xc82b68, true);
    okTxt.anchor.set(0.5);
    okTxt.position.set(bw * 0.5 - 71, -bh * 0.5 + 37);
    box.addChild(okBg, okTxt);

    wireTactileTap(
      box,
      () => {
        this.sound.play('tap', 1.06);
        this.dismissGuide();
      },
      { hitRect: new PIXI.Rectangle(-bw * 0.5, -bh * 0.5, bw, bh) },
    );

    this.guideBubbleBox = box;
    this.guideBubbleBaseY = opts.cy;
    this.guideLayer.addChild(box);
  }

  /** On-demand clean info card popover (used by Workshop `?` button & Codex card taps). */
  private showOnDemandPopover(opts: {
    iconAsset: string;
    title: string;
    badge?: string;
    lines: Array<{ text: string; color?: number }>;
  }): void {
    this.guideLayer.removeChildren();
    this.activeGuideId = 'popover';
    this.guideBubbleBox = null;

    const scrim = new PIXI.Graphics();
    scrim.beginFill(0x3a1226, 0.48);
    scrim.drawRect(0, 0, this.vp.logicW, this.vp.logicH);
    scrim.endFill();
    scrim.eventMode = 'static';
    scrim.on('pointerdown', () => {
      this.sound.play('tap', 1.04);
      this.dismissGuide();
    });
    this.guideLayer.addChild(scrim);

    const pw = 840;
    const textNodes: PIXI.Text[] = [];
    let totalTextH = 0;
    for (const line of opts.lines) {
      const txt = makeText(line.text, 25, line.color ?? 0x623045, true, {
        wordWrapWidth: pw - 136,
        lineHeight: 36,
      });
      textNodes.push(txt);
      totalTextH += Math.max(40, txt.height) + 18;
    }

    const ph = Math.max(480, 240 + totalTextH + 144);
    const px = Math.round((this.vp.logicW - pw) * 0.5);
    const py = Math.round((this.vp.logicH - ph) * 0.46);

    const card = new PIXI.Container();
    card.addChild(createModalPanel(px, py, pw, ph));

    // Big crisp icon medallion
    card.addChild(createInsetWell(px + 68, py + 62, 146, 146));
    card.addChild(createIconSprite(opts.iconAsset, 114, px + 141, py + 135));

    const t = makeText(opts.title, 34, 0x5c243a, true);
    t.position.set(px + 242, py + 76);
    card.addChild(t);

    if (opts.badge) {
      const pill = new PIXI.Graphics();
      pill.beginFill(0xffe7f1, 1);
      pill.drawRoundedRect(px + 242, py + 130, 176, 38, 19);
      pill.endFill();
      const bt = makeText(opts.badge, 21, 0xc82b68, true);
      bt.anchor.set(0.5);
      bt.position.set(px + 330, py + 149);
      card.addChild(pill, bt);
    }

    let ly = py + 236;
    for (const txt of textNodes) {
      txt.position.set(px + 68, ly);
      card.addChild(txt);
      ly += Math.max(40, txt.height) + 18;
    }

    const okBtn = createJellyButton({
      x: px + Math.round((pw - 300) * 0.5),
      y: py + ph - 118,
      w: 300,
      h: 78,
      label: '我知道啦',
      tone: 'primary',
      fontSize: 28,
      onTap: () => {
        this.sound.play('tap', 1.06);
        this.dismissGuide();
      },
    });
    card.addChild(okBtn.container);
    this.guideLayer.addChild(card);
  }

  // ==================== TOP RESOURCE BAR (STREAMLINED 3-PILL FOCUS!) ====================
  private buildTopResourceBar(): void {
    this.topBarLayer.removeChildren();
    const totalStars = this.save.getTotalCampaignStars();
    const curSpec = getLevelSpec(this.save.data.currentLevel);

    const topY = this.vp.safeTop;
    const maxRight = this.rightSafeX;
    const compact = maxRight < 920;

    // 1. Clean Level Progress Pill
    const chW = compact ? 256 : 296;
    const chBtn = new PIXI.Container();
    chBtn.position.set(22, topY);
    chBtn.addChild(createHudPill(0, 0, chW, 84));
    chBtn.addChild(createIconSprite('icon_map_scroll', 44, 44, 41));

    const chTitle = makeText(`第 ${curSpec.chapter} 章`, 19, 0x5c243a, true);
    chTitle.position.set(76, 18);
    const chSub = makeText(`第 ${curSpec.id} / ${TOTAL_CAMPAIGN_LEVELS} 关`, 18, 0xb8366b, true);
    chSub.position.set(76, 44);
    chBtn.addChild(chTitle, chSub);
    wireTactileTap(
      chBtn,
      () => {
        this.sound.play('tap', 1.04);
        this.showMainlineLevelPicker();
      },
      { hitRect: new PIXI.Rectangle(0, 0, chW, 84) },
    );
    this.topBarLayer.addChild(chBtn);

    // 2. Cream Coins Pill
    const coinX = 22 + chW + 12;
    const coinW = compact ? 200 : 228;
    const coinBtn = new PIXI.Container();
    coinBtn.position.set(coinX, topY + 2);
    coinBtn.addChild(createHudPill(0, 0, coinW, 80));
    coinBtn.addChild(createIconSprite('icon_coin', 54, 38, 37));
    const coinVal = makeText(`${this.save.data.coins}`, 28, 0x7a4006, true);
    coinVal.anchor.set(0, 0.5);
    coinVal.position.set(70, 38);
    coinBtn.addChild(coinVal);

    if (this.save.isTabUnlocked('welfare')) {
      const plusBadge = new PIXI.Graphics();
      plusBadge.lineStyle(2.5, 0x0b5e38, 0.9);
      plusBadge.beginFill(0x1fc47a, 1);
      plusBadge.drawCircle(coinW - 30, 38, 18);
      plusBadge.endFill();
      const plusTxt = makeText('+', 26, 0xffffff, true);
      plusTxt.anchor.set(0.5);
      plusTxt.position.set(coinW - 30, 37);
      coinBtn.addChild(plusBadge, plusTxt);
    }
    wireTactileTap(
      coinBtn,
      () => {
        this.sound.play('tap', 1.08);
        this.setTab('welfare', { welfareSub: 'gacha' });
      },
      { hitRect: new PIXI.Rectangle(0, 0, coinW, 80) },
    );
    this.topBarLayer.addChild(coinBtn);

    // 3. Stars Pill
    const starX = coinX + coinW + 12;
    const starW = compact ? 156 : 184;
    const starBtn = new PIXI.Container();
    starBtn.position.set(starX, topY + 2);
    starBtn.addChild(createHudPill(0, 0, starW, 80));
    starBtn.addChild(createIconSprite('icon_star', 50, 38, 37));
    const starVal = makeText(`${totalStars}/${TOTAL_CAMPAIGN_LEVELS * 3}`, 25, 0x6b328f, true);
    starVal.anchor.set(0, 0.5);
    starVal.position.set(68, 38);
    starBtn.addChild(starVal);
    wireTactileTap(
      starBtn,
      () => {
        this.sound.play('tap', 1.05);
        this.showMainlineLevelPicker();
      },
      { hitRect: new PIXI.Rectangle(0, 0, starW, 80) },
    );
    this.topBarLayer.addChild(starBtn);

    // 4. Crisp Hand-Painted Settings Ceramic Medallion (strictly left of WeChat capsule!)
    const gearX = Math.max(starX + starW + 10, maxRight - 92);
    if (gearX + 88 <= this.vp.logicW - 8) {
      const gearBtn = new PIXI.Container();
      gearBtn.position.set(gearX + 44, topY + 42);
      gearBtn.addChild(createWidgetBadge(-46, -46, 92, 92));
      gearBtn.addChild(createIconSprite('icon_settings_gear', 68, 0, -1));
      wireTactileTap(
        gearBtn,
        () => {
          this.sound.play('tap', 1.02);
          this.cb.onOpenSettings();
        },
        { hitRect: new PIXI.Rectangle(-48, -48, 96, 96) },
      );
      this.topBarLayer.addChild(gearBtn);
    }

    // 5. Dual-Track GM Floating Badge (4-Layer Lock: NEVER rendered unless isGmAllowed() is true!)
    if (this.cb.isGmAllowed()) {
      const gmBtn = new PIXI.Container();
      gmBtn.position.set(26, topY + 98);
      const gmBg = new PIXI.Graphics();
      gmBg.lineStyle(3, 0xffd78c, 0.95);
      gmBg.beginFill(0xb81d4e, 0.94);
      gmBg.drawRoundedRect(0, 0, 128, 56, 28);
      gmBg.endFill();
      const gmTxt = makeText('🛠 GM', 23, 0xffffff, true, { stroke: 0x5c0c26, strokeThickness: 4 });
      gmTxt.anchor.set(0.5);
      gmTxt.position.set(64, 28);
      gmBtn.addChild(gmBg, gmTxt);
      wireTactileTap(
        gmBtn,
        () => {
          if (!this.cb.isGmAllowed()) return;
          this.sound.play('tap', 1.12);
          this.cb.onOpenGm();
        },
        { hitRect: new PIXI.Rectangle(0, 0, 128, 56) },
      );
      this.topBarLayer.addChild(gmBtn);
    }
  }

  // ==================== FULL-BLEED PATISSERIE BOTTOM 5-TAB COUNTER DOCK (PROGRESSIVE UNLOCK!) ====================
  private buildBottomNavBar(): void {
    this.navLayer.removeChildren();
    this.dockPulseRing = null;

    const dockY = this.dockTopY;
    const totalDockH = this.vp.logicH - dockY + 8;
    this.navLayer.addChild(createDockBar(0, dockY - 12, this.vp.logicW, totalDockH + 12));

    const pendingGuideTab = this.activeTab === 'home' ? this.save.getPendingHomeGuideTab() : null;

    const tabs: Array<{
      id: HomeTabId;
      label: string;
      icon: string;
      isHero?: boolean;
      redDot?: boolean;
    }> = [
      { id: 'shelf', label: '橱窗', icon: 'charm_macaron_cat' },
      { id: 'workshop', label: '工坊', icon: 'icon_workshop_badge', redDot: this.save.canAffordAnyWorkshopUpgrade() },
      { id: 'home', label: '甜品屋', icon: 'icon_home_house', isHero: true },
      { id: 'map', label: '挑战', icon: 'icon_challenge_trophy', redDot: this.save.isTabUnlocked('map') && this.save.getDailyChallengeClearedCount() < DAILY_CHALLENGES.length },
      { id: 'welfare', label: '福利', icon: 'icon_welfare_bag', redDot: this.save.hasAnyWelfareRedDot() },
    ];

    tabs.forEach((tab, idx) => {
      const cx = DOCK_CENTERS[idx];
      const active = this.activeTab === tab.id;
      const unlocked = this.save.isTabUnlocked(tab.id);
      const isGuideTarget = pendingGuideTab === tab.id;
      const item = new PIXI.Container();
      item.position.set(cx, dockY + (tab.isHero ? 56 : 96));

      if (tab.isHero) {
        const crest = createIconSprite('ui_hero_crest', active ? 196 : 180, 0, -10);
        if (!active) crest.alpha = 0.94;
        item.addChild(crest);

        const icon = createIconSprite(tab.icon, active ? 116 : 104, 0, -14);
        item.addChild(icon);

        const lbl = makeText(tab.label, 28, active ? 0xc82b68 : 0x733f52, true, {
          stroke: 0xfffaf4,
          strokeThickness: 5,
        });
        lbl.anchor.set(0.5);
        lbl.position.set(0, 88);
        item.addChild(lbl);
      } else {
        // Chunky, prominent sculpted button tile for EVERY bottom tab (bold, tactile, unmistakably clickable!)
        const tileW = 186;
        const tileH = active ? 142 : 128;
        const tileY = active ? -76 : -64;
        item.addChild(createPastryCard(active ? 'active' : 'cream', -tileW * 0.5, tileY, tileW, tileH));

        if (isGuideTarget) {
          const ring = new PIXI.Graphics();
          ring.lineStyle(6, 0xffa824, 0.98);
          ring.beginFill(0xfff1a8, 0.30);
          ring.drawRoundedRect(-tileW * 0.5 - 5, tileY - 5, tileW + 10, tileH + 10, 30);
          ring.endFill();
          item.addChild(ring);
          this.dockPulseRing = ring;
        }

        const icon = createIconSprite(tab.icon, active ? 102 : 90, 0, active ? -24 : -18);
        if (!unlocked) {
          icon.alpha = 0.44;
          icon.tint = 0xc9b8c0;
        }
        item.addChild(icon);

        const lbl = makeText(tab.label, 26, !unlocked ? 0x99808a : active ? 0xc82b68 : 0x6b384a, true, {
          stroke: 0xfffcf8,
          strokeThickness: 4,
        });
        lbl.anchor.set(0.5);
        lbl.position.set(0, active ? 38 : 38);
        item.addChild(lbl);

        if (!unlocked) {
          const req = this.save.getTabUnlockLevel(tab.id);
          const lockBg = new PIXI.Graphics();
          lockBg.lineStyle(2.5, 0xffffff, 0.98);
          lockBg.beginFill(0xb88498, 0.96);
          lockBg.drawRoundedRect(14, -64, 66, 30, 15);
          lockBg.endFill();
          const lockTxt = makeText(`L${req}`, 19, 0xffffff, true);
          lockTxt.anchor.set(0.5);
          lockTxt.position.set(47, -49);
          item.addChild(lockBg, lockTxt);
        } else if (tab.redDot || isGuideTarget) {
          item.addChild(createRedDot(64, -56));
        }
      }

      wireTactileTap(
        item,
        () => {
          this.sound.play('tap', tab.isHero ? 1.12 : 1.0);
          if (this.activeTab !== tab.id) this.setTab(tab.id);
        },
        { hitRect: new PIXI.Rectangle(-94, -88, 188, 172) },
      );
      this.navLayer.addChild(item);
    });
  }

  // ==================== TAB ROUTER ====================
  private buildActiveTabContent(): void {
    this.contentLayer.removeChildren();
    this.guideLayer.removeChildren();
    this.activeGuideId = null;
    this.guideBubbleBox = null;
    this.counterAnims = [];
    this.homeLogoSprite = null;
    this.heroPlayBtnContainer = null;
    this.gachaMachineSprite = null;
    this.floatingTexts = [];

    if (this.activeTab === 'home') this.buildHomeTab();
    else if (this.activeTab === 'shelf') this.buildShelfTab();
    else if (this.activeTab === 'workshop') this.buildWorkshopTab();
    else if (this.activeTab === 'map') this.buildMapTab();
    else if (this.activeTab === 'welfare') this.buildWelfareTab();
  }

  /** Compute clean top-anchored vertical origin Y for sub-tab layouts inside dynamic viewport! */
  private getSubTabOriginY(blockHeight: number): number {
    const minTop = this.vp.safeTop + 106;
    const maxBot = this.dockTopY - 24;
    const avail = maxBot - minTop;
    if (avail <= blockHeight) return minTop;
    return Math.round(minTop + Math.min(72, (avail - blockHeight) * 0.14));
  }

  // ==================== TAB 3: ULTRA-CLEAN EXPERIENCE-FIRST HOME ====================
  private buildHomeTab(): void {
    const spec = getLevelSpec(this.save.data.currentLevel);
    const jar = computeOfflineJarCoins(this.save.data.lastOfflineClaimAt, Date.now(), this.save.data.kittenNestLv);

    const topAreaY = this.vp.safeTop + 102;

    // Top Hand-Painted 3D Strawberry-Cream Brand Logo (NO flat programmatic banner!)
    const logoCenterY = topAreaY + 100;
    if (isTextureLoaded('logo_naiyou')) {
      const logoTex = getLoadedTexture('logo_naiyou');
      const logoSp = new PIXI.Sprite(logoTex);
      logoSp.anchor.set(0.5);
      const targetW = 636;
      const scale = targetW / Math.max(1, logoTex.width);
      logoSp.scale.set(scale);
      logoSp.position.set(this.vp.logicW * 0.5, logoCenterY);
      this.contentLayer.addChild(logoSp);
      this.homeLogoSprite = logoSp;
      this.homeLogoBaseY = logoCenterY;
    } else {
      const titleBanner = createRibbonBanner('rose', this.vp.logicW * 0.5, topAreaY + 58, 620, 124, '奶油捏捏消', 48);
      this.contentLayer.addChild(titleBanner);
    }

    // Progressive Side Activity Widgets: Crisp 288px HD 3D Icons + Hand-Painted Swallowtail Ribbons (ZERO cheap drawn capsules!)
    const railY = logoCenterY + 112;
    const buildActivityWidget = (
      x: number,
      y: number,
      iconAsset: string,
      badgeLabel: string,
      ribbonTone: 'rose' | 'gold',
      showDot: boolean,
      onTap: () => void,
    ) => {
      const box = new PIXI.Container();
      box.position.set(x + 72, y + 72);
      box.addChild(createWidgetBadge(-66, -68, 132, 132));
      // Large, razor-sharp 288px hand-painted 3D icon popping proudly above the sculpted saucer!
      box.addChild(createIconSprite(iconAsset, 102, 0, -14));

      // Hand-painted brushed-gold swallowtail nameplate ribbon overlapping bottom rim (ZERO flat drawRoundedRect pills!)
      const ribbonKey = ribbonTone === 'gold' ? 'ui_home_widget_ribbon_gold' : 'ui_home_widget_ribbon_rose';
      if (isTextureLoaded(ribbonKey)) {
        const rib = new PIXI.Sprite(getLoadedTexture(ribbonKey));
        rib.anchor.set(0.5);
        rib.width = 148;
        rib.height = 58;
        rib.position.set(0, 48);
        box.addChild(rib);
      }

      const lbl = makeText(badgeLabel, 20, 0xffffff, true, {
        align: 'center',
        stroke: ribbonTone === 'gold' ? 0x6b3204 : 0x681436,
        strokeThickness: 4,
        dropShadow: true,
        dropShadowColor: ribbonTone === 'gold' ? '#4a2000' : '#4a0b24',
      });
      lbl.anchor.set(0.5);
      lbl.position.set(0, 44);
      box.addChild(lbl);

      if (showDot) box.addChild(createRedDot(52, -52));

      wireTactileTap(box, onTap, { hitRect: new PIXI.Rectangle(-74, -72, 148, 150) });
      this.contentLayer.addChild(box);
    };

    const welfareUnlocked = this.save.isTabUnlocked('welfare');
    const workshopUnlocked = this.save.isTabUnlocked('workshop');

    if (welfareUnlocked) {
      buildActivityWidget(
        22,
        railY,
        'icon_checkin',
        this.save.canClaimCheckIn() ? '7日签到' : '已签 ✓',
        this.save.canClaimCheckIn() ? 'rose' : 'gold',
        this.save.canClaimCheckIn(),
        () => {
          this.sound.play('tap', 1.08);
          this.setTab('welfare', { welfareSub: 'checkin' });
        },
      );
    }

    if (workshopUnlocked) {
      buildActivityWidget(
        22,
        welfareUnlocked ? railY + 168 : railY,
        'icon_cream_jar',
        jar.coins >= 10 ? `+${jar.coins}币` : '奶油罐',
        'gold',
        jar.coins >= 20,
        () => {
          this.sound.play('tap', 1.06);
          this.setTab('workshop');
        },
      );
    }

    if (welfareUnlocked) {
      const claimableQuests = this.save.getClaimableDailyQuestCount();
      buildActivityWidget(
        this.vp.logicW - 166,
        railY,
        'icon_quest',
        claimableQuests > 0 ? `可领×${claimableQuests}` : '任务',
        claimableQuests > 0 ? 'gold' : 'rose',
        claimableQuests > 0,
        () => {
          this.sound.play('tap', 1.08);
          this.setTab('welfare', { welfareSub: 'quests' });
        },
      );

      const freeGacha = this.save.canFreeGacha();
      buildActivityWidget(
        this.vp.logicW - 166,
        railY + 168,
        'icon_gacha',
        freeGacha ? '免费抽!' : '扭蛋',
        freeGacha ? 'rose' : 'gold',
        freeGacha,
        () => {
          this.sound.play('tap', 1.1);
          this.setTab('welfare', { welfareSub: 'gacha' });
        },
      );
    }

    // Bottom Hero Anchor: Bespoke Hand-Painted Porcelain Stage Plaque + Sculpted Strawberry-Cream Hero Play CTA
    const pendingGuideTab = this.save.getPendingHomeGuideTab();
    const isBoss = spec.role === 'boss';
    const playW = 548;
    const playH = 199;
    // Leave clean air above the bold taller dock hero crest (and generous cushion if a welcome unlock bubble hovers above dock!)
    const playCenterY = this.dockTopY - (pendingGuideTab ? 332 : 182);
    const plaqueW = isBoss ? 514 : 444;
    const plaqueH = Math.round(plaqueW / 3.329);
    const crestCenterY = playCenterY - playH * 0.5 - plaqueH * 0.5 + 14;

    // Living Marble Counter — unlocked squishy charms + 1 golden next-unlock spotlight
    const idealCounterY = this.mapBgFracToY(0.55);
    const counterY = Math.min(crestCenterY - plaqueH * 0.5 - 122, Math.max(railY + 188, idealCounterY));
    const unlockedCharms = DIY_CHARMS.filter((c) => this.save.data.unlockedCharms.includes(c.id));
    const nextLockedCharm = DIY_CHARMS.find((c) => !this.save.data.unlockedCharms.includes(c.id));

    const showcaseList: Array<{ charm: (typeof DIY_CHARMS)[number]; unlocked: boolean }> = unlockedCharms.map((c) => ({
      charm: c,
      unlocked: true,
    }));
    if (nextLockedCharm) {
      showcaseList.push({ charm: nextLockedCharm, unlocked: false });
    }

    const shortNames: Record<string, string> = {
      charm_macaron_cat: '马卡龙猫',
      charm_star_bunny: '星光奶兔',
      charm_pudding_duck: '布丁小鸭',
      charm_unicorn_crown: '独角兽猫',
    };

    const count = showcaseList.length;
    const spacing = count === 2 ? 320 : count === 3 ? 260 : 224;
    const startX = this.vp.logicW * 0.5 - ((count - 1) * spacing) * 0.5;

    showcaseList.forEach(({ charm, unlocked }, idx) => {
      const px = startX + idx * spacing;
      const py = counterY + (count >= 3 && (idx === 0 || idx === count - 1) ? 10 : -8);

      const slot = new PIXI.Container();
      slot.position.set(px, py);

      const shadow = new PIXI.Graphics();
      shadow.beginFill(0x6e3a28, unlocked ? 0.24 : 0.18);
      shadow.drawEllipse(0, 72, 82, 24);
      shadow.endFill();
      slot.addChild(shadow);

      const doily = new PIXI.Graphics();
      doily.lineStyle(3.5, unlocked ? 0xe8bc76 : 0xf2b949, 0.95);
      doily.beginFill(unlocked ? 0xfffaf2 : 0xfff4d6, 0.92);
      doily.drawEllipse(0, 64, 72, 20);
      doily.endFill();
      slot.addChild(doily);

      const sp = createIconSprite(charm.asset, unlocked ? 174 : 154, 0, -10);
      if (!unlocked) {
        sp.tint = 0xf0d6b8;
        sp.alpha = 0.72;
      }
      slot.addChild(sp);

      const tagBg = new PIXI.Graphics();
      tagBg.lineStyle(2.5, unlocked ? 0xd98f46 : 0xd47e14, 0.96);
      tagBg.beginFill(unlocked ? 0xfffaf2 : 0xffe49c, 0.98);
      tagBg.drawRoundedRect(-88, 72, 176, 36, 18);
      tagBg.endFill();
      slot.addChild(tagBg);

      const tagTxt = makeText(
        unlocked ? `${shortNames[charm.id] ?? charm.name.slice(0, 4)} · 捏我` : `🎁 第${charm.unlockLevel}关解锁`,
        18,
        unlocked ? 0x7a2e4c : 0x7a3d02,
        true,
      );
      tagTxt.anchor.set(0.5);
      tagTxt.position.set(0, 90);
      slot.addChild(tagTxt);

      const baseScale = sp.scale.x || 1;
      const animState: CounterCharmAnim = {
        container: slot,
        sprite: sp,
        baseY: -10,
        baseScale,
        amp: 0,
        phase: idx * 1.6,
        unlocked,
      };
      this.counterAnims.push(animState);

      wireTactileTap(
        slot,
        () => {
          if (!unlocked) {
            this.sound.play('tap', 1.02);
            this.cb.onShowToast(`通关第 ${charm.unlockLevel} 关即可解锁【${charm.name}】～`);
            return;
          }
          animState.amp = 0.28;
          this.sound.playSquishPoke();
          this.pokeCount++;
          if (this.pokeCount % 5 === 0) {
            this.save.grantBonusCoins(8);
            this.buildTopResourceBar();
            this.spawnFloatingText(px, py - 92, '+8 彩蛋币!', 0xc26e00);
          } else {
            const words = ['噗叽~', 'Duang!', '软乎乎~', '好Q弹!'];
            this.spawnFloatingText(px, py - 88, words[this.pokeCount % words.length], 0xd83b79);
          }
        },
        { hitRect: new PIXI.Rectangle(-84, -92, 168, 198) },
      );

      this.contentLayer.addChild(slot);
    });

    // Bespoke Hand-Painted Porcelain Stage Plaque + Left/Right Mainline Switch Arrows (Mainline Selection belongs HERE on Home!)
    const plaqueBox = new PIXI.Container();
    plaqueBox.position.set(this.vp.logicW * 0.5, crestCenterY);
    if (isTextureLoaded('ui_home_stage_plaque')) {
      const sp = new PIXI.Sprite(getLoadedTexture('ui_home_stage_plaque'));
      sp.anchor.set(0.5);
      sp.width = plaqueW;
      sp.height = plaqueH;
      plaqueBox.addChild(sp);
    } else {
      plaqueBox.addChild(createHudPill(-plaqueW * 0.5, -37, plaqueW, 74));
    }

    const lvLabel = isBoss ? `👑 第 ${spec.id} 关·大王` : `第 ${spec.id} 关`;
    const lvNumTxt = makeText(lvLabel, isBoss ? 31 : 34, isBoss ? 0xb82760 : 0x5c1a36, true, {
      display: true,
      stroke: 0xfffcf5,
      strokeThickness: 4,
    });
    lvNumTxt.anchor.set(0, 0.5);
    lvNumTxt.position.set(-plaqueW * 0.5 + (isBoss ? 64 : 78), -2);
    plaqueBox.addChild(lvNumTxt);

    drawStarsRow(
      plaqueBox,
      this.save.getLevelStars(spec.id),
      plaqueW * 0.5 - (isBoss ? 112 : 122),
      -2,
      32,
      4,
    );
    // Tap the stage plaque directly to open the compact mainline chapter/level picker!
    if (this.save.data.unlockedLevel >= 2) {
      wireTactileTap(
        plaqueBox,
        () => {
          this.sound.play('tap', 1.06);
          this.showMainlineLevelPicker();
        },
        { hitRect: new PIXI.Rectangle(-plaqueW * 0.46, -plaqueH * 0.42, plaqueW * 0.92, plaqueH * 0.84) },
      );
    }
    this.contentLayer.addChild(plaqueBox);

    // Sculpted Brushed-Gold Left / Right Mainline Selector Arrows (appear naturally once L2+ unlocked!)
    if (this.save.data.unlockedLevel >= 2) {
      const canPrev = spec.id > 1;
      const canNext = spec.id < this.save.data.unlockedLevel;
      const arrowOffset = plaqueW * 0.5 + 54;

      const makeArrowBtn = (dir: -1 | 1, enabled: boolean) => {
        const btn = new PIXI.Container();
        btn.position.set(this.vp.logicW * 0.5 + dir * arrowOffset, crestCenterY);
        const key = dir < 0 ? 'ui_arrow_left' : 'ui_arrow_right';
        if (isTextureLoaded(key)) {
          const sp = new PIXI.Sprite(getLoadedTexture(key));
          sp.anchor.set(0.5);
          sp.width = 78;
          sp.height = 78;
          btn.addChild(sp);
        } else {
          btn.addChild(createWidgetBadge(-38, -38, 76, 76));
          const t = makeText(dir < 0 ? '◀' : '▶', 30, 0xc82b68, true);
          t.anchor.set(0.5);
          btn.addChild(t);
        }
        btn.alpha = enabled ? 1 : 0.36;
        wireTactileTap(
          btn,
          () => {
            if (!enabled) return;
            this.sound.play('tap', dir > 0 ? 1.12 : 0.96);
            this.save.selectMainlineLevel(spec.id + dir);
            this.rebuildAll();
          },
          { hitRect: new PIXI.Rectangle(-44, -44, 88, 88) },
        );
        this.contentLayer.addChild(btn);
      };

      makeArrowBtn(-1, canPrev);
      makeArrowBtn(1, canNext);
    }

    // Bespoke Hand-Painted Strawberry-Jelly & Gold-Scallop Hero Play Button (ZERO play/ad icon, ZERO subtitle prose!)
    const isReplayMode = spec.id < this.save.data.unlockedLevel && this.save.getLevelStars(spec.id) > 0;
    const playCtaLabel = isReplayMode ? `重玩第 ${spec.id} 关` : `开始第 ${spec.id} 关`;
    const heroPlay = new PIXI.Container();
    heroPlay.position.set(this.vp.logicW * 0.5, playCenterY);
    if (isTextureLoaded('ui_home_play_btn')) {
      const btnSp = new PIXI.Sprite(getLoadedTexture('ui_home_play_btn'));
      btnSp.anchor.set(0.5);
      btnSp.width = playW;
      btnSp.height = playH;
      heroPlay.addChild(btnSp);

      const ctaTxt = makeText(playCtaLabel, 46, 0xffffff, true, {
        display: true,
        align: 'center',
        gradient: ['#ffffff', '#fff0be'],
        stroke: 0x6b1436,
        strokeThickness: 7,
        dropShadow: true,
        dropShadowColor: '#4a0b24',
        letterSpacing: 2,
      });
      ctaTxt.anchor.set(0.5);
      ctaTxt.position.set(0, -6);
      heroPlay.addChild(ctaTxt);

      wireTactileTap(
        heroPlay,
        () => {
          this.sound.unlock();
          this.sound.play('tap', 1.15);
          this.cb.onPlayLevel(spec.id);
        },
        { hitRect: new PIXI.Rectangle(-playW * 0.48, -playH * 0.44, playW * 0.96, playH * 0.88) },
      );
      this.heroPlayBtnContainer = heroPlay;
      this.contentLayer.addChild(heroPlay);
    } else {
      const playBtn = createJellyButton({
        x: Math.round((this.vp.logicW - 520) * 0.5),
        y: Math.round(playCenterY - 62),
        w: 520,
        h: 124,
        label: playCtaLabel,
        tone: 'primary',
        fontSize: 42,
        onTap: () => {
          this.sound.unlock();
          this.sound.play('tap', 1.15);
          this.cb.onPlayLevel(spec.id);
        },
      });
      this.heroPlayBtnContainer = playBtn.container;
      this.contentLayer.addChild(playBtn.container);
    }

    // Subtle unobtrusive bottom-right version tag (5-tap diagnostic entry, ZERO prose clutter!)
    const footerHit = new PIXI.Container();
    footerHit.position.set(this.vp.logicW - 32, this.dockTopY - 26);
    const verText = makeText(formatVersionFooter('', APP_BUILD_VERSION).trim(), 18, 0xfff5ec, true, {
      align: 'right',
      stroke: 0x5c243a,
      strokeThickness: 3,
    });
    verText.anchor.set(1, 0.5);
    verText.alpha = 0.78;
    footerHit.addChild(verText);
    wireTactileTap(
      footerHit,
      () => {
        if (this.versionFiveTap.recordTap()) {
          this.sound.play('tap', 1.15);
          this.cb.onOpenDiagnostics();
        }
      },
      { hitRect: new PIXI.Rectangle(-180, -24, 184, 48), vibrate: false },
    );
    this.contentLayer.addChild(footerHit);

    // Contextual Mascot Pointer Bubble when a brand-new meta system just unlocked (e.g., beat L1 -> Workshop!)
    if (pendingGuideTab) {
      const tabIndexMap: Record<Exclude<HomeTabId, 'home'>, number> = {
        shelf: 0,
        workshop: 1,
        map: 3,
        welfare: 4,
      };
      const copy = SYSTEM_WELCOME_COPY[pendingGuideTab];
      this.showMascotSpeechBubble({
        guideId: `home_hint_${pendingGuideTab}`,
        title: `新解锁 · ${copy.name}`,
        body: copy.homeHint,
        cy: this.dockTopY - 108,
        pointerX: DOCK_CENTERS[tabIndexMap[pendingGuideTab]],
        blocking: false,
      });
    }
  }

  // ==================== TAB 1: CLEAN VISUAL SHOWCASE CABINET & THEMES ====================
  private buildShelfTab(): void {
    const oy = this.getSubTabOriginY(1340);

    this.contentLayer.addChild(createRibbonBanner('rose', this.vp.logicW * 0.5, oy + 42, 540, 108, '甜品橱窗', 38));

    const cw = 472;
    const ch = 196;
    const startY = oy + 124;
    DIY_CHARMS.forEach((charm, idx) => {
      const col = idx % 2;
      const row = Math.floor(idx / 2);
      const x = 54 + col * (cw + 28);
      const y = startY + row * (ch + 18);
      const unlocked = this.save.data.unlockedCharms.includes(charm.id);

      const card = new PIXI.Container();
      card.position.set(x, y);
      card.addChild(createPastryCard(unlocked ? 'active' : 'cream', 0, 0, cw, ch));

      const sp = createIconSprite(charm.asset, 136, 94, ch * 0.5 - 2);
      if (!unlocked) {
        sp.tint = 0x8e7c85;
        sp.alpha = 0.45;
      }
      card.addChild(sp);

      const name = makeText(charm.name, 26, unlocked ? 0x5c243a : 0x85737c, true);
      name.position.set(174, 48);
      card.addChild(name);

      const pill = new PIXI.Graphics();
      pill.beginFill(unlocked ? 0xe6f8f0 : 0xf5ebe2, 1);
      pill.drawRoundedRect(174, 98, 196, 40, 20);
      pill.endFill();
      const tag = makeText(unlocked ? '捏一捏 ✦' : `第 ${charm.unlockLevel} 关解锁`, 21, unlocked ? 0x168a60 : 0xa36426, true);
      tag.anchor.set(0.5);
      tag.position.set(174 + 98, 118);
      card.addChild(pill, tag);

      const baseScale = sp.scale.x || 1;
      const animState: CounterCharmAnim = { container: card, sprite: sp, baseY: ch * 0.5 - 2, baseScale, amp: 0, phase: idx * 1.2, unlocked };
      this.counterAnims.push(animState);

      wireTactileTap(
        card,
        () => {
          if (!unlocked) {
            this.cb.onShowToast(`通关第 ${charm.unlockLevel} 关即可解锁【${charm.name}】`);
            return;
          }
          animState.amp = 0.25;
          this.sound.playSquishPoke();
          this.pokeCount++;
          if (this.pokeCount % 5 === 0) {
            this.save.grantBonusCoins(8);
            this.buildTopResourceBar();
            this.spawnFloatingText(x + 94, y + 36, '+8 彩蛋币!', 0xc26e00);
          } else {
            this.spawnFloatingText(x + 94, y + 36, '噗叽~', 0xd83b79);
          }
        },
        { hitRect: new PIXI.Rectangle(0, 0, cw, ch) },
      );

      this.contentLayer.addChild(card);
    });

    const themeHeaderY = startY + 448;
    const themeTitle = makeText('小店主题', 30, 0x5c243a, true);
    themeTitle.position.set(56, themeHeaderY);
    this.contentLayer.addChild(themeTitle);

    const tw = 306;
    const th = 328;
    DECOR_THEMES.forEach((theme, idx) => {
      const col = idx % 3;
      const row = Math.floor(idx / 3);
      const x = 54 + col * (tw + 27);
      const y = themeHeaderY + 52 + row * (th + 20);
      const owned = this.save.data.ownedDecorIds.includes(theme.id);
      const equipped = this.save.data.equippedDecorId === theme.id;

      const card = new PIXI.Container();
      card.position.set(x, y);
      card.addChild(createPastryCard(equipped ? 'active' : 'cream', 0, 0, tw, th));

      const sw = new PIXI.Graphics();
      sw.lineStyle(3.5, 0xffffff, 1);
      sw.beginFill(theme.borderHex, 1);
      sw.drawRoundedRect(26, 26, tw - 52, 114, 22);
      sw.endFill();
      sw.beginFill(0xffffff, 0.35);
      sw.drawCircle(tw * 0.5 - 32, 70, 22);
      sw.drawCircle(tw * 0.5 + 36, 94, 15);
      sw.endFill();
      card.addChild(sw);

      const nm = makeText(theme.name, 25, 0x5c243a, true, { align: 'center' });
      nm.anchor.set(0.5);
      nm.position.set(tw * 0.5, 174);
      card.addChild(nm);

      const btn = createJellyButton({
        x: 26,
        y: 218,
        w: tw - 52,
        h: 76,
        label: equipped ? '使用中 ✓' : owned ? '换装' : `${theme.costCoins}`,
        tone: equipped ? 'mint' : owned ? 'sky' : this.save.data.coins >= theme.costCoins ? 'gold' : 'soft',
        fontSize: 25,
        iconAsset: equipped || owned ? undefined : 'icon_coin',
        iconSize: 34,
        onTap: () => {
          const res = this.save.buyOrEquipDecor(theme.id);
          if (res === 'insufficient') {
            this.sound.play('alarm', 1.1, 0.4);
            this.cb.onShowToast(`还差 ${theme.costCoins - this.save.data.coins} 奶油币`);
            return;
          }
          this.sound.play('merge');
          this.cb.onThemeChanged();
          this.cb.onShowToast(res === 'bought' ? `已换装【${theme.name}】` : `已切换【${theme.name}】`);
          this.rebuildAll();
        },
      });
      card.addChild(btn.container);
      this.contentLayer.addChild(card);
    });

    if (!this.save.hasSeenGuide('welcome_shelf')) {
      this.showMascotSpeechBubble({
        guideId: 'welcome_shelf',
        title: SYSTEM_WELCOME_COPY.shelf.title,
        body: SYSTEM_WELCOME_COPY.shelf.body,
        cy: oy + 224,
        blocking: true,
      });
    }
  }

  // ==================== TAB 2: CLEAN ZERO-PROSE WORKSHOP + ON-DEMAND `?` INFO ====================
  private buildWorkshopTab(): void {
    const buffs = this.save.getWorkshopBuffs();
    const jar = computeOfflineJarCoins(this.save.data.lastOfflineClaimAt, Date.now(), this.save.data.kittenNestLv);
    const jarCap = getOfflineJarCapacity(this.save.data.kittenNestLv);
    const oy = this.getSubTabOriginY(1240);

    this.contentLayer.addChild(createRibbonBanner('gold', this.vp.logicW * 0.5, oy + 44, 540, 108, '泡泡工坊', 38));

    // Sleek on-demand `?` info medallion next to header (all detailed buff breakdowns live inside `?`, ZERO clutter on main screen!)
    const curSpeedPct = Math.round((1 - buffs.lv3FireRateMul) * 100);
    const curLuckyPct = Math.round(buffs.openingLuckyChance * 100);
    const curSlowPct = Math.round((1 - buffs.dangerSlowdownFactor) * 100);

    const helpBtn = new PIXI.Container();
    helpBtn.position.set(this.vp.logicW - 96, oy + 42);
    helpBtn.addChild(createWidgetBadge(-34, -34, 68, 68));
    const qTxt = makeText('?', 34, 0xb85e04, true);
    qTxt.anchor.set(0.5);
    qTxt.position.set(0, -1);
    helpBtn.addChild(qTxt);
    wireTactileTap(
      helpBtn,
      () => {
        this.sound.play('tap', 1.08);
        this.showOnDemandPopover({
          iconAsset: 'icon_workshop_badge',
          title: '当前工坊总加成',
          badge: `全 30 关生效`,
          lines: [
            { text: `• 三合一皇冠机赠弹：+${buffs.lv2MergeBonusAmmo} 发`, color: 0xc82b68 },
            { text: `• 独角兽射速提升：+${curSpeedPct}%`, color: 0x7338c8 },
            { text: `• 危急末段自动缓速：${curSlowPct}%`, color: 0x1a825b },
            { text: `• 开局幸运顺色率：${curLuckyPct}%`, color: 0xb85e04 },
          ],
        });
      },
      { hitRect: new PIXI.Rectangle(-38, -38, 76, 76) },
    );
    this.contentLayer.addChild(helpBtn);

    // 1. Clean Offline Cream Jar Card
    const jarY = oy + 128;
    this.contentLayer.addChild(createPastryCard('gold', 52, jarY, this.vp.logicW - 104, 296));
    this.contentLayer.addChild(createIconSprite('icon_cream_jar', 156, 158, jarY + 148));

    const jarTitle = makeText('离线奶油罐', 32, 0x753c06, true);
    jarTitle.position.set(264, jarY + 34);
    const jarCount = makeText(`${jar.coins} / ${jarCap}`, 30, 0xc26e00, true);
    jarCount.anchor.set(1, 0);
    jarCount.position.set(this.vp.logicW - 88, jarY + 36);
    this.contentLayer.addChild(jarTitle, jarCount);

    this.contentLayer.addChild(createGlazedBar(264, jarY + 96, 704, 34, jar.fillRatio, 'gold'));

    const claimNormal = createJellyButton({
      x: 264,
      y: jarY + 162,
      w: 314,
      h: 92,
      label: jar.coins > 0 ? `领取 +${jar.coins}` : '蓄能中',
      tone: jar.coins > 0 ? 'cream' : 'soft',
      fontSize: 27,
      onTap: () => {
        if (jar.coins <= 0) {
          this.cb.onShowToast('奶油罐正在蓄能，闯完一关就能领啦～');
          return;
        }
        const got = this.save.claimOfflineJar(1);
        this.sound.play('merge');
        this.cb.onShowToast(`已领取 +${got} 奶油币`);
        this.rebuildAll();
      },
    });

    const claimDouble = createJellyButton({
      x: 598,
      y: jarY + 162,
      w: 370,
      h: 92,
      label: jar.coins > 0 ? `双倍 +${jar.coins * 2}` : '暂无可领',
      tone: jar.coins > 0 ? 'ad_gold' : 'soft',
      fontSize: 28,
      onTap: () => {
        if (jar.coins <= 0) return;
        this.cb.onWatchRewardedAd(
          'offline_double',
          '离线奶油罐双倍',
          `看视频立即双倍领取 +${jar.coins * 2} 奶油币`,
          () => {
            const got = this.save.claimOfflineJar(2);
            this.sound.play('rainbow');
            this.cb.onShowToast(`双倍到账 +${got} 奶油币！`);
            this.rebuildAll();
          },
        );
      },
    });
    this.contentLayer.addChild(claimNormal.container, claimDouble.container);

    // 2. Clean Dual-Track Upgrade Cards (1 crisp stat line + plump coin button, ZERO prose essays!)
    const nextB = computeWorkshopBuffs(Math.min(MAX_WORKSHOP_LV, this.save.data.blasterChargeLv + 1), this.save.data.kittenNestLv);
    const nextN = computeWorkshopBuffs(this.save.data.blasterChargeLv, Math.min(MAX_WORKSHOP_LV, this.save.data.kittenNestLv + 1));
    const costB = getBlasterChargeUpgradeCost(this.save.data.blasterChargeLv);
    const costN = getKittenNestUpgradeCost(this.save.data.kittenNestLv);

    const buildTrackCard = (opts: {
      y: number;
      icon: string;
      title: string;
      lv: number;
      metricLine: string;
      cost: number;
      barTheme: 'rose' | 'mint';
      accent: number;
      onUpgrade: () => void;
    }) => {
      this.contentLayer.addChild(createPastryCard('cream', 52, opts.y, this.vp.logicW - 104, 344));
      this.contentLayer.addChild(createIconSprite(opts.icon, 148, 152, opts.y + 150));

      const title = makeText(opts.title, 33, 0x5c243a, true);
      title.position.set(256, opts.y + 34);
      this.contentLayer.addChild(title);

      const lvPill = new PIXI.Graphics();
      lvPill.beginFill(opts.accent, 0.14);
      lvPill.drawRoundedRect(this.vp.logicW - 228, opts.y + 30, 140, 44, 22);
      lvPill.endFill();
      this.contentLayer.addChild(lvPill);

      const lvTxt = makeText(`Lv.${opts.lv}/${MAX_WORKSHOP_LV}`, 24, opts.accent, true);
      lvTxt.anchor.set(0.5);
      lvTxt.position.set(this.vp.logicW - 158, opts.y + 52);
      this.contentLayer.addChild(lvTxt);

      this.contentLayer.addChild(createGlazedBar(256, opts.y + 98, 712, 28, opts.lv / MAX_WORKSHOP_LV, opts.barTheme));

      const stat = makeText(opts.metricLine, 25, 0x1e845f, true);
      stat.position.set(256, opts.y + 146);
      this.contentLayer.addChild(stat);

      const maxed = opts.lv >= MAX_WORKSHOP_LV;
      const canAfford = !maxed && this.save.data.coins >= opts.cost;
      const btn = createJellyButton({
        x: 256,
        y: opts.y + 210,
        w: 480,
        h: 94,
        label: maxed ? '已满级 👑' : `升级 · ${opts.cost}`,
        tone: maxed ? 'mint' : canAfford ? 'primary' : 'soft',
        fontSize: 30,
        iconAsset: maxed ? undefined : 'icon_coin',
        iconSize: 42,
        onTap: opts.onUpgrade,
      });
      this.contentLayer.addChild(btn.container);
    };

    const nextSpeedPct = Math.round((1 - nextB.lv3FireRateMul) * 100);
    const ammoChanged = nextB.lv2MergeBonusAmmo > buffs.lv2MergeBonusAmmo;
    buildTrackCard({
      y: jarY + 324,
      icon: 'icon_workshop_badge',
      title: '泡泡火力',
      lv: this.save.data.blasterChargeLv,
      metricLine: ammoChanged
        ? `合体赠弹 +${buffs.lv2MergeBonusAmmo} → +${nextB.lv2MergeBonusAmmo}   ·   射速 +${nextSpeedPct}%`
        : `合体赠弹 +${buffs.lv2MergeBonusAmmo}   ·   射速 +${curSpeedPct}% → +${nextSpeedPct}%`,
      cost: costB,
      barTheme: 'rose',
      accent: 0xc82b68,
      onUpgrade: () => {
        if (this.save.upgradeBlasterCharge()) {
          this.sound.play('merge');
          this.cb.onShowToast(`泡泡火力升至 Lv.${this.save.data.blasterChargeLv}！`);
          this.rebuildAll();
        } else {
          this.sound.play('alarm', 1.1, 0.4);
          this.cb.onShowToast('奶油币不足，去闯关赚币吧～');
        }
      },
    });

    const nextSlowPct = Math.round((1 - nextN.dangerSlowdownFactor) * 100);
    const nextCap = getOfflineJarCapacity(Math.min(MAX_WORKSHOP_LV, this.save.data.kittenNestLv + 1));
    buildTrackCard({
      y: jarY + 696,
      icon: 'pet_kitten_bubble',
      title: '奶油甜品屋',
      lv: this.save.data.kittenNestLv,
      metricLine: `危急缓速 ${curSlowPct}% → ${nextSlowPct}%   ·   罐容 ${jarCap} → ${nextCap}`,
      cost: costN,
      barTheme: 'mint',
      accent: 0x1d8a62,
      onUpgrade: () => {
        if (this.save.upgradeKittenNest()) {
          this.sound.play('merge');
          this.cb.onShowToast(`奶油甜品屋升至 Lv.${this.save.data.kittenNestLv}！`);
          this.rebuildAll();
        } else {
          this.sound.play('alarm', 1.1, 0.4);
          this.cb.onShowToast('奶油币不足，去闯关赚币吧～');
        }
      },
    });

    if (!this.save.hasSeenGuide('welcome_workshop')) {
      this.showMascotSpeechBubble({
        guideId: 'welcome_workshop',
        title: SYSTEM_WELCOME_COPY.workshop.title,
        body: SYSTEM_WELCOME_COPY.workshop.body,
        cy: oy + 224,
        blocking: true,
      });
    }
  }

  // ==================== HOME MAINLINE QUICK LEVEL PICKER POPOVER ====================
  private showMainlineLevelPicker(chapterOverride?: number): void {
    this.guideLayer.removeChildren();
    this.guideBubbleBox = null;
    this.activeGuideId = 'home_level_picker';
    if (chapterOverride !== undefined) {
      this.activeChapter = Math.max(1, Math.min(6, chapterOverride));
    } else {
      this.activeChapter = Math.max(1, Math.min(6, Math.ceil(this.save.data.currentLevel / 5)));
    }

    const scrim = new PIXI.Graphics();
    scrim.beginFill(0x2d0e20, 0.52);
    scrim.drawRect(0, 0, this.vp.logicW, this.vp.logicH);
    scrim.endFill();
    scrim.eventMode = 'static';
    scrim.hitArea = new PIXI.Rectangle(0, 0, this.vp.logicW, this.vp.logicH);
    scrim.on('pointerdown', (e) => {
      e.stopPropagation();
      this.sound.play('tap', 0.94);
      this.dismissGuide();
    });
    this.guideLayer.addChild(scrim);

    const pw = 964;
    const ph = 1140;
    const px = Math.round((this.vp.logicW - pw) * 0.5);
    const py = Math.round(Math.max(this.vp.safeTop + 70, (this.vp.logicH - ph) * 0.5 - 20));

    const panel = new PIXI.Container();
    panel.position.set(px, py);
    panel.eventMode = 'static';
    panel.hitArea = new PIXI.Rectangle(0, 0, pw, ph);
    panel.on('pointerdown', (e) => e.stopPropagation());
    panel.addChild(createModalPanel(0, 0, pw, ph));
    panel.addChild(createRibbonBanner('rose', pw * 0.5, 42, 480, 102, '选择主线关卡', 38));
    panel.addChild(createCloseButton(pw - 52, 44, 72, () => {
      this.sound.play('tap', 0.96);
      this.dismissGuide();
    }));

    // 6-Chapter Compact Selector
    const chW = 282;
    const chH = 74;
    CHAPTERS.forEach((ch, idx) => {
      const col = idx % 3;
      const row = Math.floor(idx / 3);
      const cx = 42 + col * (chW + 17);
      const cy = 116 + row * (chH + 12);
      const active = this.activeChapter === ch.id;
      const st = this.save.getChapterStars(ch.id);

      const chip = new PIXI.Container();
      chip.position.set(cx, cy);
      chip.addChild(createPastryCard(active ? 'active' : 'cream', 0, 0, chW, chH));
      const t1 = makeText(`第 ${ch.id} 章`, 23, active ? 0xc22862 : 0x5c243a, true);
      t1.position.set(22, 12);
      const t2 = makeText(`★ ${st.earned}/${st.max}`, 20, active ? 0x993e60 : 0x8f6b7a, true);
      t2.position.set(22, 42);
      chip.addChild(t1, t2);
      wireTactileTap(
        chip,
        () => {
          this.sound.play('tap', 1.05);
          this.showMainlineLevelPicker(ch.id);
        },
        { hitRect: new PIXI.Rectangle(0, 0, chW, chH) },
      );
      panel.addChild(chip);
    });

    // 5 Mainline Levels of Selected Chapter
    const startIdx = (this.activeChapter - 1) * 5;
    const chLevels = LEVELS.slice(startIdx, startIdx + 5);
    chLevels.forEach((lv, i) => {
      const ly = 304 + i * 154;
      const unlocked = lv.id <= this.save.data.unlockedLevel;
      const isSelected = lv.id === this.save.data.currentLevel;
      const stars = this.save.getLevelStars(lv.id);
      const isBoss = lv.role === 'boss';
      const roleMeta = ROLE_META[lv.role];

      panel.addChild(createPastryCard(isSelected ? 'active' : 'cream', 42, ly, pw - 84, 138));
      const med = new PIXI.Graphics();
      med.beginFill(roleMeta.bgHex, 1);
      med.lineStyle(3, roleMeta.textHex, 0.35);
      med.drawRoundedRect(64, ly + 22, 86, 94, 22);
      med.endFill();
      panel.addChild(med);

      const lvNum = makeText(isBoss ? '👑' : `${lv.id}`, isBoss ? 36 : 34, roleMeta.textHex, true);
      lvNum.anchor.set(0.5);
      lvNum.position.set(107, ly + 69);
      panel.addChild(lvNum);

      const title = makeText(isBoss ? `第 ${lv.id} 关 · 甜点大王` : `第 ${lv.id} 关`, 28, unlocked ? 0x5c243a : 0x9c8690, true);
      title.position.set(172, ly + 28);
      panel.addChild(title);

      drawStarsRow(panel, stars, 250, ly + 94, 30, 5);

      const pickBtn = createJellyButton({
        x: pw - 246,
        y: ly + 31,
        w: 176,
        h: 76,
        label: !unlocked ? '未解锁' : isSelected ? '已选中' : '选这关',
        tone: !unlocked ? 'disabled' : isSelected ? 'primary' : 'mint',
        fontSize: 25,
        onTap: () => {
          if (!unlocked) return;
          this.sound.play('tap', 1.1);
          this.save.selectMainlineLevel(lv.id);
          this.dismissGuide();
          this.rebuildAll();
        },
      });
      panel.addChild(pickBtn.container);
    });

    this.guideLayer.addChild(panel);
  }

  // ==================== TAB 4: INDEPENDENT DAILY SPECIAL CHALLENGES & 2x3 OBSTACLE CODEX ====================
  private buildMapTab(): void {
    const oy = this.getSubTabOriginY(1340);

    // Segmented Sub-Tab Switch (Independent Daily Trials vs Obstacle Codex — ZERO mainline campaign replay!)
    this.contentLayer.addChild(createInsetWell(130, oy, 820, 92));
    const makeSegBtn = (x: number, label: string, active: boolean, onTap: () => void) => {
      const btn = createJellyButton({
        x,
        y: oy + 9,
        w: 394,
        h: 74,
        label,
        tone: active ? 'primary' : 'cream',
        fontSize: 28,
        onTap,
      });
      this.contentLayer.addChild(btn.container);
    };

    makeSegBtn(142, '每日试炼', this.activeMapSub === 'levels', () => {
      this.sound.play('tap', 1.04);
      this.activeMapSub = 'levels';
      this.buildActiveTabContent();
    });
    makeSegBtn(544, '障碍图鉴', this.activeMapSub === 'codex', () => {
      this.sound.play('tap', 1.04);
      this.activeMapSub = 'codex';
      this.buildActiveTabContent();
    });

    if (this.activeMapSub === 'codex') {
      this.buildObstacleCodexSubTab(oy + 116);
      return;
    }

    // Daily Progress Strip
    const clearedCnt = this.save.getDailyChallengeClearedCount();
    const headY = oy + 116;
    this.contentLayer.addChild(createPastryCard('gold', 52, headY, this.vp.logicW - 104, 118));
    this.contentLayer.addChild(createIconSprite('icon_challenge_trophy', 84, 118, headY + 59));
    const hdTitle = makeText('今日主题特训', 32, 0x623102, true);
    hdTitle.position.set(180, headY + 22);
    const hdSub = makeText('特色规则独立玩法 · 每日首通赢专属道具', 22, 0x995a1e, true);
    hdSub.position.set(180, headY + 66);
    this.contentLayer.addChild(hdTitle, hdSub);

    const progPill = new PIXI.Graphics();
    progPill.beginFill(clearedCnt >= DAILY_CHALLENGES.length ? 0x1ea875 : 0xe83d78, 1);
    progPill.drawRoundedRect(this.vp.logicW - 224, headY + 33, 140, 52, 26);
    progPill.endFill();
    const progTxt = makeText(`${clearedCnt} / ${DAILY_CHALLENGES.length}`, 28, 0xffffff, true);
    progTxt.anchor.set(0.5);
    progTxt.position.set(this.vp.logicW - 154, headY + 59);
    this.contentLayer.addChild(progPill, progTxt);

    // 3 Distinct Playable Daily Challenge Cards
    const cardY0 = headY + 144;
    const boosterNames: Record<string, string> = {
      vip_airlift: 'VIP 空降',
      shuffle_queue: '颜色重排',
      rainbow_clear: '彩虹清屏',
      bonus_slot: '破冰增位',
    };
    DAILY_CHALLENGES.forEach((ch, idx) => {
      const y = cardY0 + idx * 324;
      const cleared = this.save.isDailyChallengeCleared(ch.id);

      this.contentLayer.addChild(createPastryCard(cleared ? 'cream' : 'active', 52, y, this.vp.logicW - 104, 296));

      // Crisp Illustrated Badge Icon on Recessed Tray
      this.contentLayer.addChild(createInsetWell(82, y + 36, 174, 174));
      this.contentLayer.addChild(createIconSprite(ch.iconAsset, 134, 169, y + 123));

      // Difficulty Tag directly under icon
      const diffTxt = makeText(ch.starsLabel, 21, ch.accentHex, true, { align: 'center' });
      diffTxt.anchor.set(0.5);
      diffTxt.position.set(169, y + 244);
      this.contentLayer.addChild(diffTxt);

      // Special Mode Badge + Title + 1-Line Rule
      const tagBg = new PIXI.Graphics();
      tagBg.beginFill(ch.accentHex, 0.14);
      tagBg.drawRoundedRect(284, y + 32, 164, 38, 19);
      tagBg.endFill();
      const tagTxt = makeText(ch.badge, 20, ch.accentHex, true);
      tagTxt.anchor.set(0.5);
      tagTxt.position.set(366, y + 51);
      this.contentLayer.addChild(tagBg, tagTxt);

      const titleTxt = makeText(ch.title, 34, 0x5c243a, true);
      titleTxt.position.set(284, y + 82);
      const ruleTxt = makeText(ch.ruleSummary, 24, 0x7d4c60, true);
      ruleTxt.position.set(284, y + 132);
      this.contentLayer.addChild(titleTxt, ruleTxt);

      // Reward Chips Row
      this.contentLayer.addChild(createIconSprite('icon_coin', 36, 304, y + 226));
      const rewTxt = makeText(
        cleared
          ? '今日首通已领 ✓   (练习 +25币)'
          : `+${ch.rewardCoins}币   ·   +${ch.rewardBoosterCount} ${boosterNames[ch.rewardBooster] ?? '道具'}`,
        23,
        cleared ? 0x1c8f64 : 0xb86410,
        true,
      );
      rewTxt.anchor.set(0, 0.5);
      rewTxt.position.set(330, y + 226);
      this.contentLayer.addChild(rewTxt);

      // Play Challenge CTA
      const goBtn = createJellyButton({
        x: this.vp.logicW - 284,
        y: y + 178,
        w: 204,
        h: 88,
        label: cleared ? '自由练习' : '开始挑战',
        tone: cleared ? 'mint' : 'primary',
        fontSize: 28,
        onTap: () => {
          this.sound.unlock();
          this.sound.play('tap', 1.12);
          this.cb.onPlayLevel(ch.levelId);
        },
      });
      this.contentLayer.addChild(goBtn.container);
    });

    if (!this.save.hasSeenGuide('welcome_map')) {
      this.showMascotSpeechBubble({
        guideId: 'welcome_map',
        title: SYSTEM_WELCOME_COPY.map.title,
        body: SYSTEM_WELCOME_COPY.map.body,
        cy: oy + 224,
        blocking: true,
      });
    }
  }

  /** Illustrated 2×3 Visual Obstacle Codex Grid (ZERO essay paragraphs; tap any card for 1-line tip popover!) */
  private buildObstacleCodexSubTab(startY: number): void {
    const cw = 472;
    const ch = 356;
    OBSTACLE_CODEX.forEach((entry, idx) => {
      const col = idx % 2;
      const row = Math.floor(idx / 2);
      const x = 54 + col * (cw + 28);
      const y = startY + row * (ch + 24);

      const card = new PIXI.Container();
      card.position.set(x, y);
      card.addChild(createPastryCard('cream', 0, 0, cw, ch));

      // Unlock badge pill at top-right
      const badgeBg = new PIXI.Graphics();
      badgeBg.beginFill(entry.badgeColor, 0.14);
      badgeBg.drawRoundedRect(cw - 134, 22, 110, 34, 17);
      badgeBg.endFill();
      const badgeTxt = makeText(`第${entry.unlockLevel}关`, 19, entry.badgeColor, true);
      badgeTxt.anchor.set(0.5);
      badgeTxt.position.set(cw - 79, 39);
      card.addChild(badgeBg, badgeTxt);

      // Generous illustrated art showcase
      card.addChild(createInsetWell(Math.round((cw - 172) * 0.5), 42, 172, 172));
      card.addChild(createIconSprite(entry.iconAsset, 134, cw * 0.5, 128));

      const shortCodexName: Record<string, string> = {
        codex_bomb: '定时炸弹',
        codex_key: '钥匙锁炮',
        codex_tunnel: '隧道与冰壳',
        codex_latch: '门闩与盲盒',
        codex_frost: '冰封与卡槽',
        codex_boss: '狂暴变色王',
      };
      const cleanName = shortCodexName[entry.id] ?? entry.name;
      const name = makeText(cleanName, 30, 0x5c243a, true, { align: 'center' });
      name.anchor.set(0.5);
      name.position.set(cw * 0.5, 248);
      card.addChild(name);

      const hintPill = new PIXI.Graphics();
      hintPill.beginFill(0xfff0f6, 1);
      hintPill.drawRoundedRect(Math.round((cw - 176) * 0.5), 282, 176, 40, 20);
      hintPill.endFill();
      const hintTxt = makeText('点看小妙招', 20, 0xc82b68, true);
      hintTxt.anchor.set(0.5);
      hintTxt.position.set(cw * 0.5, 302);
      card.addChild(hintPill, hintTxt);

      wireTactileTap(
        card,
        () => {
          this.sound.play('tap', 1.08);
          this.showOnDemandPopover({
            iconAsset: entry.iconAsset,
            title: cleanName,
            badge: `第 ${entry.unlockLevel} 关起登场`,
            lines: [
              { text: entry.rule, color: 0x6b3a4e },
              { text: `💡 妙招：${entry.counterplay}`, color: 0x1a825b },
            ],
          });
        },
        { hitRect: new PIXI.Rectangle(0, 0, cw, ch) },
      );

      this.contentLayer.addChild(card);
    });
  }

  // ==================== TAB 5: CLEAN WELFARE CENTER ====================
  private buildWelfareTab(): void {
    const oy = this.getSubTabOriginY(1380);

    this.contentLayer.addChild(createInsetWell(50, oy, this.vp.logicW - 100, 92));

    const tabs: Array<{ id: WelfareSubTab; label: string; dot: boolean }> = [
      { id: 'checkin', label: '7日签到', dot: this.save.canClaimCheckIn() },
      { id: 'quests', label: '每日任务', dot: this.save.getClaimableDailyQuestCount() > 0 },
      { id: 'gacha', label: '幸运扭蛋', dot: this.save.canFreeGacha() },
    ];

    tabs.forEach((t, idx) => {
      const x = 64 + idx * 320;
      const b = createJellyButton({
        x,
        y: oy + 9,
        w: 310,
        h: 74,
        label: t.label,
        tone: this.activeWelfareSub === t.id ? 'primary' : 'cream',
        fontSize: 26,
        onTap: () => {
          this.sound.play('tap', 1.05);
          this.activeWelfareSub = t.id;
          this.buildActiveTabContent();
        },
      });
      this.contentLayer.addChild(b.container);
      if (t.dot) this.contentLayer.addChild(createRedDot(x + 294, oy + 16));
    });

    const bodyY = oy + 116;
    if (this.activeWelfareSub === 'checkin') this.buildCheckInSubTab(bodyY);
    else if (this.activeWelfareSub === 'quests') this.buildDailyQuestsSubTab(bodyY);
    else this.buildGachaSubTab(bodyY);

    if (!this.save.hasSeenGuide('welcome_welfare')) {
      this.showMascotSpeechBubble({
        guideId: 'welcome_welfare',
        title: SYSTEM_WELCOME_COPY.welfare.title,
        body: SYSTEM_WELCOME_COPY.welfare.body,
        cy: oy + 224,
        blocking: true,
      });
    }
  }

  private buildCheckInSubTab(startY: number): void {
    const canClaim = this.save.canClaimCheckIn();
    const nextDay = this.save.getNextCheckInDay();

    const cw = 306;
    const ch = 296;
    for (let i = 0; i < 6; i++) {
      const r = SEVEN_DAY_REWARDS[i];
      const col = i % 3;
      const row = Math.floor(i / 3);
      const x = 54 + col * (cw + 27);
      const y = startY + row * (ch + 20);
      const claimed = r.day <= this.save.data.checkInDay && (!canClaim || r.day < nextDay);
      const isToday = canClaim && r.day === nextDay;

      this.contentLayer.addChild(createPastryCard(isToday ? 'active' : 'cream', x, y, cw, ch));

      const dayTxt = makeText(`第 ${r.day} 天`, 25, isToday ? 0xc82b68 : 0x754356, true);
      dayTxt.anchor.set(0.5);
      dayTxt.position.set(x + cw * 0.5, y + 34);
      this.contentLayer.addChild(dayTxt);

      const bMeta = TACTICAL_BOOSTERS.find((b) => b.key === r.booster);
      this.contentLayer.addChild(createIconSprite(bMeta ? bMeta.iconAsset : 'icon_coin', 108, x + cw * 0.5, y + 122));

      const rew = makeText(`${r.coins}币 + ${bMeta ? bMeta.shortName : ''}×${r.boosterCount ?? 1}`, 21, 0x622a40, true);
      rew.anchor.set(0.5);
      rew.position.set(x + cw * 0.5, y + 206);
      this.contentLayer.addChild(rew);

      const st = makeText(claimed ? '已领 ✓' : isToday ? '今日可领' : '待解锁', 22, claimed ? 0x1e8a62 : isToday ? 0xc82b68 : 0x99808c, true);
      st.anchor.set(0.5);
      st.position.set(x + cw * 0.5, y + 252);
      this.contentLayer.addChild(st);
    }

    const d7 = SEVEN_DAY_REWARDS[6];
    const d7Y = startY + 644;
    this.contentLayer.addChild(createPastryCard('gold', 54, d7Y, this.vp.logicW - 108, 210));
    this.contentLayer.addChild(createIconSprite('icon_checkin', 144, 168, d7Y + 104));
    const d7Title = makeText(`第 7 天 · 超级大礼 👑`, 34, 0x803e00, true);
    d7Title.position.set(276, d7Y + 46);
    const d7Desc = makeText(`${d7.coins} 奶油币  +  彩虹消 ×${d7.boosterCount}`, 28, 0xa8560c, true);
    d7Desc.position.set(276, d7Y + 110);
    this.contentLayer.addChild(d7Title, d7Desc);

    const btnY = d7Y + 244;
    const normalBtn = createJellyButton({
      x: 54,
      y: btnY,
      w: 444,
      h: 116,
      label: canClaim ? `领取第 ${nextDay} 天` : '今日已签 ✓',
      tone: canClaim ? 'cream' : 'soft',
      fontSize: 30,
      onTap: () => {
        const res = this.save.claimCheckIn(1);
        if (!res) return;
        this.sound.play('merge');
        this.cb.onShowToast(`第 ${res.day} 天签到 +${res.coins} 币！`);
        this.rebuildAll();
      },
    });

    const doubleBtn = createJellyButton({
      x: 526,
      y: btnY,
      w: 500,
      h: 116,
      label: canClaim ? '双倍领取 ×2' : '明日再来',
      tone: canClaim ? 'ad_emerald' : 'soft',
      fontSize: 30,
      onTap: () => {
        if (!canClaim) return;
        this.cb.onWatchRewardedAd(
          'checkin_double',
          '7日签到双倍',
          `看视频双倍领取第 ${nextDay} 天奖励`,
          () => {
            const res = this.save.claimCheckIn(2);
            if (!res) return;
            this.sound.play('rainbow');
            this.cb.onShowToast(`双倍签到 +${res.coins} 币！`);
            this.rebuildAll();
          },
        );
      },
    });
    this.contentLayer.addChild(normalBtn.container, doubleBtn.container);
  }

  private buildDailyQuestsSubTab(startY: number): void {
    DAILY_QUESTS.forEach((q, idx) => {
      const y = startY + idx * 236;
      const cur = Math.min(q.target, this.save.getDailyMetricValue(q.metric));
      const done = cur >= q.target;
      const claimed = this.save.isDailyQuestClaimed(q.id);
      const bMeta = TACTICAL_BOOSTERS.find((b) => b.key === q.rewardBooster);

      this.contentLayer.addChild(createPastryCard(done && !claimed ? 'active' : 'cream', 52, y, this.vp.logicW - 104, 212));
      this.contentLayer.addChild(createIconSprite(bMeta ? bMeta.iconAsset : 'icon_coin', 106, 138, y + 106));

      const qt = makeText(q.title, 30, 0x5c243a, true);
      qt.position.set(220, y + 32);
      this.contentLayer.addChild(qt);

      this.contentLayer.addChild(createGlazedBar(220, y + 88, 456, 30, cur / q.target, done ? 'mint' : 'rose'));
      const progTxt = makeText(`${cur} / ${q.target}`, 22, 0x6b3248, true);
      progTxt.position.set(692, y + 90);
      this.contentLayer.addChild(progTxt);

      const rewTxt = makeText(
        `+${q.rewardCoins} 币${bMeta ? `  +  ${bMeta.shortName}×${q.rewardBoosterCount ?? 1}` : ''}`,
        23,
        0xb36010,
        true,
      );
      rewTxt.position.set(220, y + 142);
      this.contentLayer.addChild(rewTxt);

      const actionBtn = createJellyButton({
        x: this.vp.logicW - 252,
        y: y + 60,
        w: 176,
        h: 90,
        label: claimed ? '已领' : done ? '领取' : '前往',
        tone: claimed ? 'disabled' : done ? 'primary' : 'sky',
        fontSize: 28,
        onTap: () => {
          if (claimed) return;
          if (!done) {
            this.sound.play('tap', 1.05);
            if (q.metric === 'workshop' && this.save.isTabUnlocked('workshop')) this.setTab('workshop');
            else this.setTab('home');
            return;
          }
          const res = this.save.claimDailyQuest(q.id);
          if (res) {
            this.sound.play('merge');
            this.cb.onShowToast(`任务奖励 +${res.coins} 币！`);
            this.rebuildAll();
          }
        },
      });
      this.contentLayer.addChild(actionBtn.container);
    });
  }

  private buildGachaSubTab(startY: number): void {
    const canFree = this.save.canFreeGacha();
    const remAds = this.save.getRemainingAdGacha();

    this.contentLayer.addChild(createPastryCard('cream', 52, startY, this.vp.logicW - 104, 1140));

    const glow = new PIXI.Graphics();
    glow.beginFill(0xffe6f2, 0.85);
    glow.drawCircle(this.vp.logicW * 0.5, startY + 236, 174);
    glow.endFill();
    glow.lineStyle(5, 0xe8b96a, 0.9);
    glow.beginFill(0xfffaf4, 1);
    glow.drawCircle(this.vp.logicW * 0.5, startY + 236, 142);
    glow.endFill();
    this.contentLayer.addChild(glow);

    const gachaSp = createIconSprite('icon_gacha', 244, this.vp.logicW * 0.5, startY + 234);
    this.gachaMachineSprite = gachaSp;
    this.contentLayer.addChild(gachaSp);

    const pw = 296;
    const ph = 176;
    GACHA_POOL.forEach((slot, idx) => {
      const col = idx % 3;
      const row = Math.floor(idx / 3);
      const x = 86 + col * (pw + 18);
      const y = startY + 454 + row * (ph + 18);
      this.contentLayer.addChild(createPastryCard(slot.id === 'g_jackpot' ? 'gold' : 'cream', x, y, pw, ph));
      this.contentLayer.addChild(createIconSprite(slot.iconAsset, 82, x + pw * 0.5, y + 64));

      const lbl = makeText(slot.label, 23, 0x5c243a, true);
      lbl.anchor.set(0.5);
      lbl.position.set(x + pw * 0.5, y + 134);
      this.contentLayer.addChild(lbl);
    });

    const spinBtn = createJellyButton({
      x: 190,
      y: startY + 876,
      w: this.vp.logicW - 380,
      h: 126,
      label: canFree ? '免费扭一次！' : remAds > 0 ? `看视频再扭 (${remAds}次)` : '今日已抽完',
      tone: canFree ? 'primary' : remAds > 0 ? 'ad_purple' : 'soft',
      iconAsset: canFree ? 'icon_gacha' : undefined,
      fontSize: 32,
      onTap: () => {
        const doSpin = (useAd: boolean) => {
          const reward = this.save.spinGacha(useAd);
          if (!reward) return;
          this.gachaShakeTimer = 0.55;
          this.sound.play('rainbow');
          this.spawnFloatingText(this.vp.logicW * 0.5, startY + 136, `🎉 ${reward.label}！`, 0xc82b68);
          this.cb.onShowToast(`获得 ${reward.label}！`);
          this.rebuildAll();
        };
        if (canFree) doSpin(false);
        else if (remAds > 0) {
          this.cb.onWatchRewardedAd(
            'gacha_spin',
            '幸运扭蛋',
            '看视频免费再扭一次',
            () => doSpin(true),
          );
        }
      },
    });
    this.contentLayer.addChild(spinBtn.container);
  }

  private spawnFloatingText(x: number, y: number, text: string, color: number): void {
    const t = makeText(text, 30, color, true, { stroke: 0xffffff, strokeThickness: 6 });
    t.anchor.set(0.5);
    t.position.set(x, y);
    this.contentLayer.addChild(t);
    this.floatingTexts.push({ text: t, vy: -86, life: 1.05, maxLife: 1.05 });
  }

  update(dt: number): void {
    if (!this.root.visible) return;
    this.animTime += dt;

    for (const b of this.ambientBubbles) {
      b.y -= b.vy * dt;
      if (b.y < 100) b.y = this.vp.logicH - 180;
      b.gfx.x = b.x + Math.sin(this.animTime * b.swayFreq + b.phase) * b.swayAmp;
      b.gfx.y = b.y;
    }

    for (const c of this.counterAnims) {
      if (c.unlocked) {
        c.sprite.y = c.baseY + Math.sin(this.animTime * 2.4 + c.phase) * 5;
      }
      if (c.amp > 0.002) {
        c.phase += dt * 20;
        const s = Math.sin(c.phase) * c.amp;
        c.sprite.scale.set(c.baseScale * (1 + s), c.baseScale * (1 - s * 0.85));
        c.amp *= Math.pow(0.06, dt);
      } else {
        c.sprite.scale.set(c.baseScale, c.baseScale);
      }
    }

    if (this.homeLogoSprite) {
      this.homeLogoSprite.y = this.homeLogoBaseY + Math.sin(this.animTime * 2.1) * 4;
    }

    if (this.heroPlayBtnContainer) {
      const pulse = 1 + Math.sin(this.animTime * 3.1) * 0.016;
      this.heroPlayBtnContainer.scale.set(pulse);
    }

    if (this.guideBubbleBox) {
      this.guideBubbleBox.y = this.guideBubbleBaseY + Math.sin(this.animTime * 4.2) * 5;
    }

    if (this.dockPulseRing) {
      this.dockPulseRing.alpha = 0.65 + 0.35 * Math.sin(this.animTime * 6);
    }

    if (this.gachaMachineSprite && this.gachaShakeTimer > 0) {
      this.gachaShakeTimer = Math.max(0, this.gachaShakeTimer - dt);
      this.gachaMachineSprite.rotation = Math.sin(this.gachaShakeTimer * 44) * 0.14;
      if (this.gachaShakeTimer === 0) this.gachaMachineSprite.rotation = 0;
    }

    for (let i = this.floatingTexts.length - 1; i >= 0; i--) {
      const f = this.floatingTexts[i];
      f.life -= dt;
      f.text.y += f.vy * dt;
      f.text.alpha = Math.max(0, Math.min(1, f.life / 0.35));
      if (f.life <= 0) {
        f.text.destroy();
        this.floatingTexts.splice(i, 1);
      }
    }
  }

  getDebugSummary() {
    return {
      visible: this.root.visible,
      activeTab: this.activeTab,
      activeChapter: this.activeChapter,
      activeMapSub: this.activeMapSub,
      activeWelfareSub: this.activeWelfareSub,
      activeGuideId: this.activeGuideId,
      unlockedTabs: (['shelf', 'workshop', 'home', 'map', 'welfare'] as HomeTabId[]).filter((t) =>
        this.save.isTabUnlocked(t),
      ),
      logicW: this.vp.logicW,
      logicH: this.vp.logicH,
      safeTop: this.vp.safeTop,
      safeBottom: this.vp.safeBottom,
      dockTopY: this.dockTopY,
      workshopHelpPos: { x: this.vp.logicW - 96, y: this.getSubTabOriginY(1240) + 42 },
      codexFirstCardPos: { x: 290, y: this.getSubTabOriginY(1340) + 116 + 178 },
      coins: this.save.data.coins,
      totalStars: this.save.getTotalCampaignStars(),
      unlockedCharms: this.save.data.unlockedCharms.length,
    };
  }
}
