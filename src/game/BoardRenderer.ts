// @size-exempt
// CRITICAL: Patch PixiJS v7 unsafe-eval BEFORE instantiating PIXI.Application (WeChat/CSP safe)
import '../core/pixiUnsafeEvalPatch';
import * as PIXI from 'pixi.js';
import { getDisplayFontStack, getRoundFontStack, loadGameFonts } from '../core/FontLoader';
import { getLoadedTexture, preloadAllArt } from '../core/TexLoader';
import { vibrateLight } from '../core/PlatformApi';
import { DECOR_THEMES } from '../balance/workshop';
import type { GameSim } from '../sim/GameSim';
import { DOCK_SLOT_XS, DOCK_Y, getShelfSlotPosition, HOLD_DISH_POS } from '../sim/spline';
import { COLOR_META } from '../sim/types';
import type { ActiveBlaster, ArenaThemeId, PetColor, SimEvent, SquishyNode } from '../sim/types';
import { GridBoardLayer } from './GridBoardLayer';

export const STAGE_W = 1080;
export const STAGE_H = 1920;

interface Particle {
  gfx: PIXI.Graphics;
  x: number;
  y: number;
  vx: number;
  vy: number;
  life: number;
  maxLife: number;
  size: number;
  kind: 'bubble' | 'sparkle' | 'shard';
}

interface AmbientFlake {
  gfx: PIXI.Graphics;
  x: number;
  y: number;
  vx: number;
  vy: number;
  phase: number;
  size: number;
}

interface FloatingBanner {
  text: PIXI.Text;
  x: number;
  y: number;
  vy: number;
  life: number;
  maxLife: number;
}

interface MergeGhost {
  sprite: PIXI.Sprite;
  fromX: number;
  fromY: number;
  toX: number;
  toY: number;
  elapsed: number;
  duration: number;
}

interface ShockRing {
  gfx: PIXI.Graphics;
  x: number;
  y: number;
  elapsed: number;
  duration: number;
  maxRadius: number;
  color: number;
}

interface NodeVisual {
  root: PIXI.Container;
  shadow: PIXI.Graphics;
  sprite: PIXI.Sprite;
  modifierOverlay: PIXI.Graphics;
  armorHpBg: PIXI.Graphics;
  armorHpText: PIXI.Text;
  specialBadgeBg: PIXI.Graphics;
  specialBadgeText: PIXI.Text;
  glossOverlay: PIXI.Graphics;
  bossAura: PIXI.Graphics | null;
  bossHpBg: PIXI.Graphics | null;
  bossHpFill: PIXI.Graphics | null;
  bossHpText: PIXI.Text | null;
  lastHp: number;
  lastBossColor: PetColor | '';
  lastBossEnraged: boolean;
}

interface SlotVisual {
  root: PIXI.Container;
  pedestal: PIXI.Sprite;
  expandGfx: PIXI.Graphics;
  halo: PIXI.Graphics;
  sprite: PIXI.Sprite;
  evoTagBg: PIXI.Graphics;
  evoTagText: PIXI.Text;
  frostOverlay: PIXI.Sprite;
  frostPillBg: PIXI.Graphics;
  frostText: PIXI.Text;
  badgeBg: PIXI.Graphics;
  ammoText: PIXI.Text;
  lastAmmo: number;
  lastLevel: number;
  lastFrostRem: number;
  lastTight: boolean;
  lastExpandMode: 'none' | 'plus' | 'frost';
}

const ARENA_THEMES: Record<
  ArenaThemeId,
  {
    bgWash: number;
    bgWashAlpha: number;
    arenaFill: number;
    arenaRim: number;
    trackOuter: number;
    trackInner: number;
    dockBg: number;
    dockRim: number;
    ambientHex: number;
  }
> = {
  strawberry_garden: {
    bgWash: 0xffd9e6,
    bgWashAlpha: 0.10,
    arenaFill: 0xf4fff9,
    arenaRim: 0xe698b2,
    trackOuter: 0x7fd4d0,
    trackInner: 0xe6fffd,
    dockBg: 0xfff3e6,
    dockRim: 0xdd9464,
    ambientHex: 0xffb8d2,
  },
  sakura_street: {
    bgWash: 0xffc4db,
    bgWashAlpha: 0.24,
    arenaFill: 0xfff6fa,
    arenaRim: 0xf08ab0,
    trackOuter: 0xf29ec0,
    trackInner: 0xfff0f6,
    dockBg: 0xfff1f5,
    dockRim: 0xe07ca4,
    ambientHex: 0xff9ec2,
  },
  seasalt_beach: {
    bgWash: 0x8ce2ff,
    bgWashAlpha: 0.22,
    arenaFill: 0xf0fbff,
    arenaRim: 0x62bddc,
    trackOuter: 0x6ac8e0,
    trackInner: 0xe8fbff,
    dockBg: 0xf5f9fc,
    dockRim: 0x5aaece,
    ambientHex: 0x9cecff,
  },
  snow_pudding: {
    bgWash: 0xb8d8ff,
    bgWashAlpha: 0.26,
    arenaFill: 0xf4f9ff,
    arenaRim: 0x82b2eb,
    trackOuter: 0x8dbbf0,
    trackInner: 0xf0f6ff,
    dockBg: 0xf4f7ff,
    dockRim: 0x7aa4db,
    ambientHex: 0xffffff,
  },
  aurora_starlight: {
    bgWash: 0xb08eff,
    bgWashAlpha: 0.25,
    arenaFill: 0xf7f2ff,
    arenaRim: 0x9b7be6,
    trackOuter: 0x9f84eb,
    trackInner: 0xf4efff,
    dockBg: 0xf6f0ff,
    dockRim: 0x8d6bd6,
    ambientHex: 0xffe47a,
  },
};

export interface RendererCallbacks {
  onColumnTap: (colIndex: number) => void;
  onGridCannonTap: (cannonId: number) => void;
  onSlotTap: (slotIndex: number) => void;
  onExpandSlotTap: () => void;
  onHoldTap: () => void;
  onPlayfieldPoke: (x: number, y: number) => void;
}

export type BoardMountTarget = HTMLElement | { parent: PIXI.Container };

export class BoardRenderer {
  readonly app: PIXI.Application | null = null;
  readonly world = new PIXI.Container();
  readonly gridLayer: GridBoardLayer;

  private readonly sim: GameSim;
  private readonly callbacks: RendererCallbacks;
  private lastPokeMs = 0;

  private bgTintGfx = new PIXI.Graphics();
  private themeWashGfx = new PIXI.Graphics();
  private arenaFrameGfx = new PIXI.Graphics();
  private ambientLayer = new PIXI.Container();
  private ambientFlakes: AmbientFlake[] = [];
  private renderedThemeId: ArenaThemeId | '' = '';

  private trackGfx = new PIXI.Graphics();
  private trackShimmerGfx = new PIXI.Graphics();
  private dangerPulseGfx = new PIXI.Graphics();
  private tunnelLayer = new PIXI.Container();
  private renderedTrackId = '';

  private kittenWrap = new PIXI.Container();
  private kittenSprite!: PIXI.Sprite;
  private kittenHalo = new PIXI.Graphics();

  // Zone 3: Middle Pure-Graphic Firing Dock Bar (VIP + 4 Main + 2 Expandable `+` Bays)
  private dockBarGfx = new PIXI.Graphics();
  private holdWrap = new PIXI.Container();
  private holdDishGfx = new PIXI.Graphics();
  private holdSprite!: PIXI.Sprite;
  private holdAmmoBg = new PIXI.Graphics();
  private holdAmmoText!: PIXI.Text;
  private holdVipText!: PIXI.Text;

  // Tap-to-Focus Reticle
  private focusReticleGfx = new PIXI.Graphics();
  private focusReticleTag = new PIXI.Container();

  // Concise Evolution Callout & Slot-Jam Alert (perched cleanly above Middle Dock, never covering 2D Grid!)
  private evoCallout = new PIXI.Container();
  private evoCalloutBg = new PIXI.Graphics();
  private evoCalloutTitle!: PIXI.Text;
  private evoCalloutSub!: PIXI.Text;
  private evoCalloutTimer = 0;
  private evoCalloutMax = 2.4;

  private slotJamBanner = new PIXI.Container();
  private slotJamGfx = new PIXI.Graphics();

  private petsLayer = new PIXI.Container();
  private shelfLayer = new PIXI.Container();
  private mergeHintGfx = new PIXI.Graphics();
  private shotsGfx = new PIXI.Graphics();
  private vfxLayer = new PIXI.Container();

  private nodeVisuals = new Map<number, NodeVisual>();
  private slotVisuals: SlotVisual[] = [];

  private particlePool: Particle[] = [];
  private bannerPool: FloatingBanner[] = [];
  private mergeGhosts: MergeGhost[] = [];
  private shockRings: ShockRing[] = [];

  private animTime = 0;
  private shakeTrauma = 0;

  constructor(target: BoardMountTarget, sim: GameSim, callbacks: RendererCallbacks) {
    this.sim = sim;
    this.callbacks = callbacks;
    this.gridLayer = new GridBoardLayer(sim, (cannonId) => this.callbacks.onGridCannonTap(cannonId));

    if ('parent' in target) {
      target.parent.addChild(this.world);
    } else {
      this.app = new PIXI.Application({
        width: STAGE_W,
        height: STAGE_H,
        resolution: Math.min(window.devicePixelRatio || 1, 2),
        autoDensity: false,
        antialias: true,
        backgroundAlpha: 0,
        powerPreference: 'high-performance',
      });

      const view = this.app.view as HTMLCanvasElement;
      view.style.width = '100%';
      view.style.height = '100%';
      view.style.display = 'block';
      view.style.touchAction = 'none';
      target.appendChild(view);

      this.app.stage.addChild(this.world);
    }
  }

  async loadAssets(onProgress?: (p: number) => void): Promise<void> {
    await Promise.all([preloadAllArt(onProgress), loadGameFonts()]);
    this.buildSceneGraph();
  }

  private tex(key: string): PIXI.Texture {
    return getLoadedTexture(key);
  }

  applyDecorTheme(decorId: string): void {
    this.bgTintGfx.clear();
    const theme = DECOR_THEMES.find((d) => d.id === decorId);
    if (!theme || theme.id === 'decor_strawberry') return;
    this.bgTintGfx.beginFill(theme.borderHex, 0.08);
    this.bgTintGfx.drawRect(0, -360, STAGE_W, STAGE_H + 720);
    this.bgTintGfx.endFill();
  }

  resetForLevel(): void {
    this.renderedTrackId = '';
    this.renderedThemeId = '';
    this.gridLayer.resetForLevel();
    this.evoCalloutTimer = 0;
    this.evoCallout.visible = false;
  }

  private buildSceneGraph(): void {
    this.world.removeChildren();

    // 1. Full-bleed 1080x2400 pastel backdrop (zero top/bottom blank bars on 19.5:9 / 20:9 / 21:9!)
    const bg = new PIXI.Sprite(this.tex('bg_cream_tray'));
    bg.position.set(0, -240);
    bg.width = STAGE_W;
    bg.height = 2400;
    bg.eventMode = 'static';
    bg.hitArea = new PIXI.Rectangle(0, -240, STAGE_W, 1020);
    bg.on('pointerdown', (e) => {
      const now = Date.now();
      if (now - this.lastPokeMs < 150) return;
      this.lastPokeMs = now;
      const local = e.getLocalPosition(this.world);
      if (local.y < 780) {
        this.callbacks.onPlayfieldPoke(local.x, local.y);
      }
    });
    this.world.addChild(bg, this.bgTintGfx, this.themeWashGfx, this.arenaFrameGfx, this.ambientLayer);

    // 2. Upper Scenic Track & Danger Pulse
    this.world.addChild(this.trackGfx, this.trackShimmerGfx, this.dangerPulseGfx);

    // 3. Sleeping Kitten Goal inside rainbow soap bubble
    this.kittenWrap.removeChildren();
    const goalPos = this.sim.topology.goal;
    this.kittenWrap.position.set(goalPos.x, goalPos.y);
    this.kittenWrap.addChild(this.kittenHalo);
    this.kittenSprite = new PIXI.Sprite(this.tex('pet_kitten_bubble'));
    this.kittenSprite.anchor.set(0.5);
    this.kittenSprite.scale.set(0.46);
    this.kittenWrap.addChild(this.kittenSprite);
    this.world.addChild(this.kittenWrap);

    // 4. Squishy Pets Layer + Whipped-Cream Tunnels (above pets!) + Focus Reticle
    this.world.addChild(this.petsLayer, this.tunnelLayer);
    this.buildFocusReticle();
    this.world.addChild(this.focusReticleGfx, this.focusReticleTag);

    // 5. Middle Pure-Graphic Firing Dock (VIP + 4 Main + 2 Expandable `+` Bays at y=856!)
    this.world.addChild(this.dockBarGfx, this.mergeHintGfx);
    this.buildHoldDish();
    this.world.addChild(this.holdWrap);
    this.world.addChild(this.shelfLayer);
    this.buildSlotVisuals();

    // 6. Lower Sculpted 2D Arrow-Unblocking Cannon Grid (y=950..1702, 39% screen!)
    this.world.addChild(this.gridLayer.root);

    // 7. Flying Bubbles, VFX, Concise Slot-Jam Pill & Evolution Callout
    this.world.addChild(this.shotsGfx, this.vfxLayer);
    this.buildSlotJamBanner();
    this.world.addChild(this.slotJamBanner);
    this.buildEvoCallout();
    this.world.addChild(this.evoCallout);

    this.initPools();
    this.initAmbientFlakes();
    this.applyArenaTheme();
    this.drawStaticTrack();
  }

  private initAmbientFlakes(): void {
    this.ambientLayer.removeChildren();
    this.ambientFlakes = [];
    for (let i = 0; i < 14; i++) {
      const gfx = new PIXI.Graphics();
      const x = 80 + ((i * 73) % 920);
      const y = 160 + ((i * 117) % 580);
      this.ambientLayer.addChild(gfx);
      this.ambientFlakes.push({
        gfx,
        x,
        y,
        vx: (i % 2 === 0 ? 1 : -1) * (8 + (i % 5) * 4),
        vy: 10 + (i % 4) * 5,
        phase: i * 0.9,
        size: 5 + (i % 4) * 2.5,
      });
    }
  }

  private applyArenaTheme(): void {
    const themeId: ArenaThemeId = this.sim.levelSpec.themeId ?? 'strawberry_garden';
    this.renderedThemeId = themeId;
    const pal = ARENA_THEMES[themeId] ?? ARENA_THEMES.strawberry_garden;

    // 1. Scenic full-bleed color wash
    this.themeWashGfx.clear();
    this.themeWashGfx.beginFill(pal.bgWash, pal.bgWashAlpha);
    this.themeWashGfx.drawRect(0, -360, STAGE_W, STAGE_H + 720);
    this.themeWashGfx.endFill();

    // 2. Sculpted Upper Arena Scenic Frame (y=154..768)
    this.arenaFrameGfx.clear();
    this.arenaFrameGfx.beginFill(0x4a2038, 0.10);
    this.arenaFrameGfx.drawRoundedRect(46, 162, 988, 612, 34);
    this.arenaFrameGfx.endFill();
    this.arenaFrameGfx.lineStyle(5, pal.arenaRim, 0.85);
    this.arenaFrameGfx.beginFill(pal.arenaFill, 0.78);
    this.arenaFrameGfx.drawRoundedRect(46, 154, 988, 612, 34);
    this.arenaFrameGfx.endFill();
    this.arenaFrameGfx.lineStyle(2.5, 0xffffff, 0.90);
    this.arenaFrameGfx.drawRoundedRect(54, 162, 972, 596, 28);

    // 3. Sculpted Middle Firing Dock Counter Bar (y=786..928)
    this.dockBarGfx.clear();
    this.dockBarGfx.beginFill(0x4a2038, 0.16);
    this.dockBarGfx.drawRoundedRect(36, 794, 1008, 140, 32);
    this.dockBarGfx.endFill();
    this.dockBarGfx.lineStyle(4.5, pal.dockRim, 0.96);
    this.dockBarGfx.beginFill(pal.dockBg, 0.97);
    this.dockBarGfx.drawRoundedRect(36, 786, 1008, 140, 32);
    this.dockBarGfx.endFill();
    this.dockBarGfx.lineStyle(2.5, 0xffffff, 0.88);
    this.dockBarGfx.drawRoundedRect(42, 792, 996, 128, 28);

    // Sleek vertical golden divider between Leftmost VIP Bay and 6 Firing Bays
    this.dockBarGfx.lineStyle(3, pal.dockRim, 0.45);
    this.dockBarGfx.moveTo(196, 804);
    this.dockBarGfx.lineTo(196, 908);

    // 4. Refresh themed ambient particles (blossoms / sakura petals / bubbles / snow / stars)
    for (const f of this.ambientFlakes) {
      f.gfx.clear();
      if (themeId === 'aurora_starlight') {
        f.gfx.beginFill(pal.ambientHex, 0.72);
        const r = f.size;
        f.gfx.moveTo(0, -r);
        f.gfx.lineTo(r * 0.35, -r * 0.35);
        f.gfx.lineTo(r, 0);
        f.gfx.lineTo(r * 0.35, r * 0.35);
        f.gfx.lineTo(0, r);
        f.gfx.lineTo(-r * 0.35, r * 0.35);
        f.gfx.lineTo(-r, 0);
        f.gfx.lineTo(-r * 0.35, -r * 0.35);
        f.gfx.closePath();
        f.gfx.endFill();
      } else if (themeId === 'sakura_street') {
        f.gfx.beginFill(pal.ambientHex, 0.58);
        f.gfx.drawEllipse(0, 0, f.size * 1.15, f.size * 0.62);
        f.gfx.endFill();
      } else if (themeId === 'seasalt_beach') {
        f.gfx.lineStyle(2, 0xffffff, 0.8);
        f.gfx.beginFill(pal.ambientHex, 0.35);
        f.gfx.drawCircle(0, 0, f.size);
        f.gfx.endFill();
      } else {
        f.gfx.beginFill(pal.ambientHex, 0.52);
        f.gfx.drawCircle(0, 0, f.size * 0.85);
        f.gfx.endFill();
      }
    }
  }

  private buildSlotJamBanner(): void {
    this.slotJamBanner.removeChildren();
    this.slotJamBanner.visible = false;
    this.slotJamGfx.clear();
    // Ultra-concise pulsing alert pill cleanly above the middle dock (zero verbose prose!)
    const pill = new PIXI.Graphics();
    pill.lineStyle(3.5, 0xffe478, 1);
    pill.beginFill(0xd4194a, 0.96);
    pill.drawRoundedRect(STAGE_W * 0.5 - 230, 734, 460, 48, 24);
    pill.endFill();
    const txt = new PIXI.Text('⚠ 槽位满 · 点炮存 VIP / 用道具', {
      fontFamily: getRoundFontStack(),
      fontSize: 23,
      fontWeight: '900',
      fill: 0xffffff,
      stroke: 0x5c0c20,
      strokeThickness: 4,
    });
    txt.anchor.set(0.5);
    txt.position.set(STAGE_W * 0.5, 758);
    this.slotJamBanner.addChild(this.slotJamGfx, pill, txt);
  }

  private buildHoldDish(): void {
    this.holdWrap.removeChildren();
    this.holdWrap.position.set(HOLD_DISH_POS.x, HOLD_DISH_POS.y);
    this.holdWrap.eventMode = 'static';
    this.holdWrap.cursor = 'pointer';
    this.holdWrap.hitArea = new PIXI.Rectangle(-64, -64, 128, 128);
    this.holdWrap.removeAllListeners();
    this.holdWrap.on('pointerdown', (e) => {
      e.stopPropagation();
      vibrateLight(45);
      this.callbacks.onHoldTap();
    });

    this.holdSprite = new PIXI.Sprite(this.tex('blaster_pink'));
    this.holdSprite.anchor.set(0.5, 0.54);
    this.holdSprite.scale.set(0.36);
    this.holdSprite.visible = false;

    this.holdAmmoText = new PIXI.Text('', {
      fontFamily: getRoundFontStack(),
      fontSize: 24,
      fontWeight: '900',
      fill: 0xffffff,
      stroke: 0x3b1224,
      strokeThickness: 5,
    });
    this.holdAmmoText.anchor.set(0.5);
    this.holdAmmoText.position.set(34, -36);
    this.holdAmmoText.visible = false;

    this.holdVipText = new PIXI.Text('VIP', {
      fontFamily: getRoundFontStack(),
      fontSize: 22,
      fontWeight: '900',
      fill: 0x7a3a00,
      stroke: 0xfff8d6,
      strokeThickness: 4,
    });
    this.holdVipText.anchor.set(0.5);
    this.holdVipText.position.set(0, 44);

    this.holdWrap.addChild(
      this.holdDishGfx,
      this.holdSprite,
      this.holdAmmoBg,
      this.holdAmmoText,
      this.holdVipText,
    );
  }

  private buildFocusReticle(): void {
    this.focusReticleTag.removeChildren();
    const bg = new PIXI.Graphics();
    bg.lineStyle(2.5, 0xfff4c2, 0.98);
    bg.beginFill(0xd92b66, 0.96);
    bg.drawRoundedRect(-36, -13, 72, 26, 13);
    bg.endFill();
    const txt = new PIXI.Text('🎯集火', {
      fontFamily: getRoundFontStack(),
      fontSize: 16,
      fontWeight: '900',
      fill: 0xffffff,
    });
    txt.anchor.set(0.5);
    this.focusReticleTag.addChild(bg, txt);
    this.focusReticleTag.visible = false;
  }

  private buildEvoCallout(): void {
    this.evoCallout.removeChildren();
    this.evoCallout.position.set(STAGE_W * 0.5, 738);
    this.evoCallout.visible = false;
    this.evoCalloutTitle = new PIXI.Text('', {
      fontFamily: getDisplayFontStack(),
      fontSize: 30,
      fontWeight: '400',
      fill: 0xfff8cc,
      stroke: 0x6d1439,
      strokeThickness: 5.5,
      align: 'center',
    });
    this.evoCalloutTitle.anchor.set(0.5);
    this.evoCalloutTitle.position.set(0, -14);

    this.evoCalloutSub = new PIXI.Text('', {
      fontFamily: getRoundFontStack(),
      fontSize: 19,
      fontWeight: '800',
      fill: 0xffffff,
      stroke: 0x5c1836,
      strokeThickness: 3.5,
      align: 'center',
    });
    this.evoCalloutSub.anchor.set(0.5);
    this.evoCalloutSub.position.set(0, 17);

    this.evoCallout.addChild(this.evoCalloutBg, this.evoCalloutTitle, this.evoCalloutSub);
    this.evoCallout.eventMode = 'static';
    this.evoCallout.cursor = 'pointer';
    this.evoCallout.on('pointerdown', (e) => {
      e.stopPropagation();
      this.evoCalloutTimer = 0;
      this.evoCallout.visible = false;
    });
  }

  private showEvoCallout(title: string, sub: string, isLv3: boolean): void {
    this.evoCalloutTitle.text = title;
    this.evoCalloutSub.text = sub;
    const w = Math.min(720, Math.max(420, Math.max(this.evoCalloutTitle.width, this.evoCalloutSub.width) + 74));
    this.evoCalloutBg.clear();
    this.evoCalloutBg.lineStyle(4, 0xffe478, 1);
    this.evoCalloutBg.beginFill(isLv3 ? 0x6f28d9 : 0xc82464, 0.94);
    this.evoCalloutBg.drawRoundedRect(-w * 0.5, -38, w, 76, 38);
    this.evoCalloutBg.endFill();
    this.evoCallout.hitArea = new PIXI.Rectangle(-w * 0.5, -38, w, 76);
    this.evoCalloutMax = 2.6;
    this.evoCalloutTimer = this.evoCalloutMax;
    this.evoCallout.visible = true;
    this.evoCallout.alpha = 1;
    this.evoCallout.scale.set(0.75);
  }

  private drawStaticTrack(): void {
    const topo = this.sim.topology;
    this.renderedTrackId = topo.id;
    const themeId: ArenaThemeId = this.sim.levelSpec.themeId ?? 'strawberry_garden';
    const pal = ARENA_THEMES[themeId] ?? ARENA_THEMES.strawberry_garden;

    const g = this.trackGfx;
    g.clear();
    this.tunnelLayer.removeChildren();

    const samples = this.sim.spline.samples;
    if (samples.length < 2) return;

    // Compact, super crisp upper-arena jelly groove (72 / 54 / 26 width — clean even on Twin Serpent!)
    g.lineStyle({ width: 74, color: pal.trackOuter, alpha: 0.34, cap: PIXI.LINE_CAP.ROUND, join: PIXI.LINE_JOIN.ROUND });
    g.moveTo(samples[0].x, samples[0].y);
    for (let i = 1; i < samples.length; i += 2) g.lineTo(samples[i].x, samples[i].y);

    g.lineStyle({ width: 56, color: 0xffffff, alpha: 0.58, cap: PIXI.LINE_CAP.ROUND, join: PIXI.LINE_JOIN.ROUND });
    g.moveTo(samples[0].x, samples[0].y);
    for (let i = 1; i < samples.length; i += 2) g.lineTo(samples[i].x, samples[i].y);

    g.lineStyle({ width: 26, color: pal.trackInner, alpha: 0.72, cap: PIXI.LINE_CAP.ROUND, join: PIXI.LINE_JOIN.ROUND });
    g.moveTo(samples[0].x, samples[0].y);
    for (let i = 1; i < samples.length; i += 2) g.lineTo(samples[i].x, samples[i].y);

    // Spawn portal medallion
    const start = samples[0];
    g.lineStyle(4.5, 0xff8ab4, 0.90);
    g.beginFill(0xffffff, 0.90);
    g.drawCircle(start.x, start.y, 32);
    g.endFill();
    g.lineStyle(0);
    g.beginFill(0xff7ba9, 0.45);
    g.drawCircle(start.x, start.y, 18);
    g.endFill();

    // Sculpted Whipped-Cream Tunnels / Overpass Bridges (pure graphic arch — zero wordy label clutter!)
    const total = this.sim.spline.totalLength;
    for (const [startRatio, endRatio] of topo.tunnelZones ?? []) {
      const tg = new PIXI.Graphics();
      const d0 = startRatio * total;
      const d1 = endRatio * total;
      const steps = 16;
      const pts: Array<{ x: number; y: number }> = [];
      for (let i = 0; i <= steps; i++) {
        pts.push(this.sim.spline.sampleAt(d0 + ((d1 - d0) * i) / steps));
      }

      tg.lineStyle({ width: 88, color: 0x5c2b44, alpha: 0.18, cap: PIXI.LINE_CAP.ROUND, join: PIXI.LINE_JOIN.ROUND });
      tg.moveTo(pts[0].x, pts[0].y + 6);
      for (let i = 1; i < pts.length; i++) tg.lineTo(pts[i].x, pts[i].y + 6);

      tg.lineStyle({ width: 82, color: 0xd96e94, alpha: 0.94, cap: PIXI.LINE_CAP.ROUND, join: PIXI.LINE_JOIN.ROUND });
      tg.moveTo(pts[0].x, pts[0].y);
      for (let i = 1; i < pts.length; i++) tg.lineTo(pts[i].x, pts[i].y);

      tg.lineStyle({ width: 68, color: 0xfffaf4, alpha: 0.96, cap: PIXI.LINE_CAP.ROUND, join: PIXI.LINE_JOIN.ROUND });
      tg.moveTo(pts[0].x, pts[0].y);
      for (let i = 1; i < pts.length; i++) tg.lineTo(pts[i].x, pts[i].y);

      tg.lineStyle({ width: 18, color: 0xffb3cf, alpha: 0.85, cap: PIXI.LINE_CAP.ROUND, join: PIXI.LINE_JOIN.ROUND });
      tg.moveTo(pts[0].x, pts[0].y - 2);
      for (let i = 1; i < pts.length; i++) tg.lineTo(pts[i].x, pts[i].y - 2);

      for (const endPt of [pts[0], pts[pts.length - 1]]) {
        tg.lineStyle(4, 0xf2b33d, 0.96);
        tg.beginFill(0x7c2d52, 0.20);
        tg.drawCircle(endPt.x, endPt.y, 35);
        tg.endFill();
      }
      this.tunnelLayer.addChild(tg);
    }
  }

  private buildSlotVisuals(): void {
    this.shelfLayer.removeChildren();
    this.slotVisuals = [];

    // Always display all 6 middle-dock bays (`0..3` active free bays, `4..5` Frost or translucent emerald `+` Expandable Bays!)
    for (let i = 0; i < 6; i++) {
      const root = new PIXI.Container();
      root.position.set(DOCK_SLOT_XS[i], DOCK_Y);
      root.eventMode = 'static';
      root.cursor = 'pointer';
      root.hitArea = new PIXI.Rectangle(-62, -64, 124, 128);
      root.on('pointerdown', (e) => {
        e.stopPropagation();
        vibrateLight(45);
        const isLockedOrExpandable = i >= this.sim.maxSlots || this.sim.isSlotLocked(i);
        if (isLockedOrExpandable) {
          this.callbacks.onExpandSlotTap();
        } else {
          this.callbacks.onSlotTap(i);
        }
      });

      const pedestal = new PIXI.Sprite(this.tex('ui_slot_pedestal'));
      pedestal.anchor.set(0.5);
      pedestal.scale.set(0.74);

      const expandGfx = new PIXI.Graphics();
      const halo = new PIXI.Graphics();
      const sprite = new PIXI.Sprite(this.tex('blaster_pink'));
      sprite.anchor.set(0.5, 0.56);
      sprite.visible = false;

      const evoTagBg = new PIXI.Graphics();
      const evoTagText = new PIXI.Text('', {
        fontFamily: getRoundFontStack(),
        fontSize: 17,
        fontWeight: '900',
        fill: 0xffffff,
        stroke: 0x3b1224,
        strokeThickness: 3.5,
      });
      evoTagText.anchor.set(0.5);
      evoTagText.position.set(0, -56);
      evoTagText.visible = false;

      const frostOverlay = new PIXI.Sprite(this.tex('overlay_frost_slot'));
      frostOverlay.anchor.set(0.5);
      frostOverlay.scale.set(0.41);
      frostOverlay.visible = false;

      const frostPillBg = new PIXI.Graphics();
      const frostText = new PIXI.Text('', {
        fontFamily: getRoundFontStack(),
        fontSize: 22,
        fontWeight: '900',
        fill: 0xffffff,
        stroke: 0x0d456b,
        strokeThickness: 4,
      });
      frostText.anchor.set(0.5);
      frostText.position.set(0, 36);
      frostText.visible = false;

      const badgeBg = new PIXI.Graphics();
      const ammoText = new PIXI.Text('', {
        fontFamily: getRoundFontStack(),
        fontSize: 30,
        fontWeight: '900',
        fill: 0xffffff,
        stroke: 0x3b1224,
        strokeThickness: 5.5,
      });
      ammoText.anchor.set(0.5);
      ammoText.position.set(0, 42);

      root.addChild(
        pedestal,
        expandGfx,
        halo,
        sprite,
        evoTagBg,
        evoTagText,
        frostOverlay,
        frostPillBg,
        frostText,
        badgeBg,
        ammoText,
      );
      this.shelfLayer.addChild(root);

      this.slotVisuals.push({
        root,
        pedestal,
        expandGfx,
        halo,
        sprite,
        evoTagBg,
        evoTagText,
        frostOverlay,
        frostPillBg,
        frostText,
        badgeBg,
        ammoText,
        lastAmmo: -1,
        lastLevel: -1,
        lastFrostRem: -1,
        lastTight: false,
        lastExpandMode: 'none',
      });
    }
  }

  private initPools(): void {
    this.particlePool = [];
    for (let i = 0; i < 108; i++) {
      const gfx = new PIXI.Graphics();
      gfx.visible = false;
      this.vfxLayer.addChild(gfx);
      this.particlePool.push({
        gfx,
        x: 0,
        y: 0,
        vx: 0,
        vy: 0,
        life: 0,
        maxLife: 1,
        size: 10,
        kind: 'bubble',
      });
    }

    this.bannerPool = [];
    for (let i = 0; i < 12; i++) {
      const text = new PIXI.Text('', {
        fontFamily: getDisplayFontStack(),
        fontSize: 30,
        fontWeight: '400',
        fill: 0xffffff,
        stroke: 0xc25b84,
        strokeThickness: 6,
        dropShadow: true,
        dropShadowColor: 0x6c2d4a,
        dropShadowAlpha: 0.25,
        dropShadowDistance: 3,
      });
      text.anchor.set(0.5);
      text.visible = false;
      this.vfxLayer.addChild(text);
      this.bannerPool.push({ text, x: 0, y: 0, vy: -64, life: 0, maxLife: 1 });
    }
  }

  handleEvents(events: SimEvent[]): void {
    for (const ev of events) {
      if (ev.type === 'hit') {
        const meta = COLOR_META[ev.color];
        if (ev.killed) {
          this.spawnJellyBurst(ev.x, ev.y, ev.isCrit ? 0xffe27a : meta.hex, ev.isBoss ? 22 : ev.isCrit ? 13 : 9, 'bubble');
          this.spawnShockRing(ev.x, ev.y, ev.isBoss ? 140 : ev.isCrit ? 88 : 66, ev.isCrit ? 0xffd75e : meta.hex);
          if (ev.isBoss) {
            vibrateLight(30);
            this.shakeTrauma = Math.min(1, this.shakeTrauma + 0.65);
            this.spawnBanner(ev.x, ev.y - 32, '👑 +240', 0xfff0a0);
          } else if (ev.isCrit && ev.combo >= 4 && ev.combo % 3 === 0) {
            this.spawnBanner(ev.x, ev.y - 28, `×${ev.combo}`, 0xfff2a0);
          } else if (ev.combo >= 5 && ev.combo % 3 === 0) {
            this.spawnBanner(ev.x, ev.y - 26, `×${ev.combo}`, 0xffffff);
          }
        } else {
          this.spawnJellyBurst(ev.x, ev.y, ev.isCrit ? 0xffe478 : meta.hex, ev.isCrit ? 6 : 4, 'bubble');
        }
      } else if (ev.type === 'grid_slide') {
        this.gridLayer.spawnSlideOut(ev.fromRow, ev.fromCol, ev.dir, ev.length, ev.color, ev.targetSlot, ev.toVip);
        const destX = ev.toVip ? HOLD_DISH_POS.x : (DOCK_SLOT_XS[ev.targetSlot] ?? DOCK_SLOT_XS[0]);
        this.spawnShockRing(destX, DOCK_Y, 72, COLOR_META[ev.color].hex);
      } else if (ev.type === 'grid_blocked') {
        this.gridLayer.flashBlocker(ev.blockerId);
      } else if (ev.type === 'grid_ice_crack') {
        const target = this.sim.gridCannons.find((c) => c.id === ev.cannonId);
        if (target) {
          const sum = this.gridLayer.getGridDebugSummary().cannons.find((x) => x.id === target.id);
          if (sum) {
            this.spawnJellyBurst(sum.x, sum.y, 0x9cecff, ev.shattered ? 16 : 6, 'shard');
            if (ev.shattered) this.spawnShockRing(sum.x, sum.y, 110, 0x9cecff);
          }
        }
      } else if (ev.type === 'grid_mystery_open') {
        const sum = this.gridLayer.getGridDebugSummary().cannons.find((x) => x.id === ev.cannonId);
        if (sum) {
          this.spawnJellyBurst(sum.x, sum.y, COLOR_META[ev.color].hex, 14, 'sparkle');
          this.spawnShockRing(sum.x, sum.y, 95, 0xffe478);
        }
      } else if (ev.type === 'grid_garage_spawn') {
        const sum = this.gridLayer.getGridDebugSummary().cannons.find((x) => x.id === ev.cannonId);
        if (sum) {
          this.spawnShockRing(sum.x, sum.y, 82, 0xffe066);
        }
      } else if (ev.type === 'hold_change') {
        const slotPos = getShelfSlotPosition(Math.max(0, ev.slotIndex), this.sim.maxSlots);
        const from = ev.action === 'return' ? HOLD_DISH_POS : slotPos;
        const to = ev.action === 'return' ? slotPos : HOLD_DISH_POS;
        const ghost = new PIXI.Sprite(this.tex(COLOR_META[ev.color].blasterAsset));
        ghost.anchor.set(0.5, 0.56);
        ghost.scale.set(0.38);
        ghost.position.set(from.x, from.y);
        this.vfxLayer.addChild(ghost);
        this.mergeGhosts.push({
          sprite: ghost,
          fromX: from.x,
          fromY: from.y,
          toX: to.x,
          toY: to.y,
          elapsed: 0,
          duration: 0.20,
        });
        this.spawnShockRing(to.x, to.y, 80, 0xffe08a);
      } else if (ev.type === 'focus_target') {
        this.spawnShockRing(ev.x, ev.y, 88, 0xff5a92);
      } else if (ev.type === 'ice_crack') {
        this.spawnJellyBurst(ev.x, ev.y, 0xd4f7ff, 10, 'shard');
        this.spawnShockRing(ev.x, ev.y, 64, 0xb8f0ff);
      } else if (ev.type === 'rainbow_charge') {
        const slotPos = getShelfSlotPosition(ev.slotIndex, this.sim.maxSlots);
        this.spawnJellyBurst(ev.x, ev.y, 0xffe478, 12, 'sparkle');
        this.spawnShockRing(slotPos.x, slotPos.y, 96, 0xffe478);
        this.spawnBanner(slotPos.x, slotPos.y - 54, `+${ev.bonusAmmo}`, 0xfff4a8);
      } else if (ev.type === 'boss_color_switch') {
        const meta = COLOR_META[ev.newColor];
        this.spawnShockRing(ev.x, ev.y, 115, meta.hex);
      } else if (ev.type === 'boss_enrage') {
        vibrateLight(30);
        this.shakeTrauma = Math.min(1, this.shakeTrauma + 0.55);
        this.spawnShockRing(ev.x, ev.y, 175, 0xff2e63);
        this.spawnJellyBurst(ev.x, ev.y, 0xff5a7a, 18, 'sparkle');
        this.spawnBanner(ev.x, ev.y - 54, '🔥 狂暴加速!', 0xffd166);
      } else if (ev.type === 'key_unlock') {
        vibrateLight(25);
        this.spawnShockRing(ev.fromX, ev.fromY, 100, 0xffd75e);
        this.gridLayer.spawnFlyingKey(ev.fromX, ev.fromY, ev.cannonId);
        if (ev.cannonId) {
          const sum = this.gridLayer.getGridDebugSummary().cannons.find((x) => x.id === ev.cannonId);
          if (sum) {
            this.spawnShockRing(sum.x, sum.y, 140, 0xffd75e);
            this.spawnJellyBurst(sum.x, sum.y, 0xffe478, 20, 'sparkle');
          }
        }
      } else if (ev.type === 'bomb_defuse') {
        vibrateLight(35);
        this.shakeTrauma = Math.min(1, this.shakeTrauma + 0.62);
        this.spawnShockRing(ev.x, ev.y, 210, 0xff9f1c);
        this.spawnShockRing(ev.x, ev.y, 130, 0xffe478);
        this.spawnJellyBurst(ev.x, ev.y, 0xffb703, 24, 'sparkle');
        this.spawnBanner(ev.x, ev.y - 46, ev.splashKills > 0 ? `💥 连爆 +${ev.splashKills}` : '💥 拆弹!', 0xfff3a8);
      } else if (ev.type === 'bomb_explode') {
        vibrateLight(45);
        this.shakeTrauma = Math.min(1, this.shakeTrauma + 0.80);
        this.spawnShockRing(ev.x, ev.y, 240, 0xff2255);
        this.spawnJellyBurst(ev.x, ev.y, 0xff2255, 22, 'shard');
      } else if (ev.type === 'frost_shatter') {
        const slotPos = getShelfSlotPosition(ev.slotIndex, this.sim.maxSlots);
        vibrateLight(25);
        this.shakeTrauma = Math.min(1, this.shakeTrauma + 0.44);
        this.spawnJellyBurst(slotPos.x, slotPos.y, 0xa8ecff, 20, 'shard');
        this.spawnShockRing(slotPos.x, slotPos.y, 165, 0xa8ecff);
      } else if (ev.type === 'chain_rollback') {
        this.spawnShockRing(ev.x, ev.y, ev.sameColorSnap ? 120 : 88, ev.sameColorSnap ? 0xffe478 : 0x6ce8ff);
        this.spawnJellyBurst(ev.x, ev.y, ev.sameColorSnap ? 0xffe478 : 0x8ef0ff, ev.sameColorSnap ? 12 : 8, 'sparkle');
      } else if (ev.type === 'merge') {
        const targetPos = getShelfSlotPosition(ev.targetSlot, this.sim.maxSlots);
        const meta = COLOR_META[ev.color];
        const asset = ev.newLevel === 3 ? meta.crownAsset : meta.blasterAsset;
        for (const cSlot of ev.consumedSlots) {
          const from = getShelfSlotPosition(cSlot, this.sim.maxSlots);
          const ghost = new PIXI.Sprite(this.tex(asset));
          ghost.anchor.set(0.5, 0.56);
          ghost.scale.set(0.45);
          ghost.position.set(from.x, from.y);
          this.vfxLayer.addChild(ghost);
          this.mergeGhosts.push({
            sprite: ghost,
            fromX: from.x,
            fromY: from.y,
            toX: targetPos.x,
            toY: targetPos.y,
            elapsed: 0,
            duration: 0.25,
          });
        }
        vibrateLight(20);
        const isLv3 = ev.newLevel === 3;
        this.shakeTrauma = Math.min(1, this.shakeTrauma + (isLv3 ? 0.85 : 0.60));
        this.spawnShockRing(targetPos.x, targetPos.y, isLv3 ? 220 : 165, isLv3 ? 0xffa6e8 : 0xffdf6b);
        this.spawnShockRing(targetPos.x, targetPos.y, isLv3 ? 148 : 112, meta.hex);
        this.spawnJellyBurst(targetPos.x, targetPos.y, isLv3 ? 0xffe478 : meta.hex, isLv3 ? 28 : 20, 'sparkle');
        if (isLv3) {
          this.showEvoCallout('🌈 独角兽彩虹炮觉醒', `全色通杀 · 2×伤害 · +${ev.bonusAmmo}发`, true);
        } else {
          this.showEvoCallout(
            `♛ 3合1 ${meta.shortColor}皇冠炮`,
            `2×破冰伤害 · +${ev.bonusAmmo}发 · 腾${ev.freedSlots}槽${ev.shatteredFrost ? ' + 破冰!' : ''}`,
            false,
          );
        }
      } else if (ev.type === 'squish_poke') {
        this.spawnJellyBurst(ev.x, ev.y, COLOR_META[ev.color].hex, 6, 'bubble');
      } else if (ev.type === 'booster') {
        if (ev.booster === 'rainbow_clear' || ev.booster === 'rescue_revive') {
          this.shakeTrauma = Math.min(1, this.shakeTrauma + 0.55);
          this.spawnShockRing(STAGE_W * 0.5, 450, 380, 0xffb3e6);
        } else if (ev.booster === 'bonus_slot') {
          this.spawnShockRing(DOCK_SLOT_XS[Math.min(5, this.sim.maxSlots - 1)], DOCK_Y, 150, 0x32d48c);
        } else if (ev.booster === 'vip_airlift') {
          this.spawnShockRing(HOLD_DISH_POS.x, HOLD_DISH_POS.y, 130, 0xffd24d);
        } else if (ev.booster === 'shuffle_queue') {
          this.spawnShockRing(STAGE_W * 0.5, 1320, 320, 0x6ce8ff);
        }
      } else if (ev.type === 'win') {
        const gPos = this.sim.topology.goal;
        for (let k = 0; k < 3; k++) {
          this.spawnJellyBurst(
            gPos.x + (k - 1) * 80,
            gPos.y - 36,
            [0xff8ab4, 0x7bc6ff, 0xffd15c][k],
            14,
            'bubble',
          );
        }
      }
    }
  }

  private spawnJellyBurst(
    x: number,
    y: number,
    color: number,
    count: number,
    defaultKind: 'bubble' | 'sparkle' | 'shard' = 'bubble',
  ): void {
    let spawned = 0;
    for (const p of this.particlePool) {
      if (p.life > 0) continue;
      const ang = (Math.PI * 2 * spawned) / Math.max(1, count) + (Math.random() - 0.5) * 0.6;
      const speed = 120 + Math.random() * 240;
      p.x = x;
      p.y = y;
      p.vx = Math.cos(ang) * speed;
      p.vy = Math.sin(ang) * speed - 58;
      p.maxLife = 0.40 + Math.random() * 0.25;
      p.life = p.maxLife;
      p.size = 6 + Math.random() * 10;
      p.kind = defaultKind === 'shard' ? 'shard' : spawned % 3 === 0 ? 'sparkle' : defaultKind;

      p.gfx.clear();
      if (p.kind === 'bubble') {
        p.gfx.lineStyle(2.5, 0xffffff, 0.9);
        p.gfx.beginFill(color, 0.58);
        p.gfx.drawCircle(0, 0, p.size);
        p.gfx.endFill();
        p.gfx.lineStyle(0);
        p.gfx.beginFill(0xffffff, 0.85);
        p.gfx.drawCircle(-p.size * 0.3, -p.size * 0.3, p.size * 0.28);
        p.gfx.endFill();
      } else if (p.kind === 'shard') {
        p.gfx.lineStyle(2, 0xffffff, 0.95);
        p.gfx.beginFill(color, 0.80);
        const r = p.size * 1.15;
        p.gfx.moveTo(0, -r);
        p.gfx.lineTo(r * 0.65, 0);
        p.gfx.lineTo(0, r);
        p.gfx.lineTo(-r * 0.65, 0);
        p.gfx.closePath();
        p.gfx.endFill();
      } else {
        p.gfx.beginFill(0xfff9d6, 0.95);
        const r = p.size * 1.15;
        const ir = r * 0.32;
        p.gfx.moveTo(0, -r);
        p.gfx.lineTo(ir, -ir);
        p.gfx.lineTo(r, 0);
        p.gfx.lineTo(ir, ir);
        p.gfx.lineTo(0, r);
        p.gfx.lineTo(-ir, ir);
        p.gfx.lineTo(-r, 0);
        p.gfx.lineTo(-ir, -ir);
        p.gfx.closePath();
        p.gfx.endFill();
      }
      p.gfx.position.set(x, y);
      p.gfx.visible = true;
      p.gfx.alpha = 1;
      spawned++;
      if (spawned >= count) break;
    }
  }

  private spawnShockRing(x: number, y: number, maxRadius: number, color: number): void {
    const gfx = new PIXI.Graphics();
    this.vfxLayer.addChild(gfx);
    this.shockRings.push({ gfx, x, y, elapsed: 0, duration: 0.34, maxRadius, color });
  }

  private spawnBanner(x: number, y: number, msg: string, fillHex: number): void {
    for (const active of this.bannerPool) {
      if (active.life > 0 && Math.abs(active.y - y) < 52 && Math.abs(active.x - x) < 280) {
        active.y -= 48;
      }
    }
    const slot = this.bannerPool.find((b) => b.life <= 0) ?? this.bannerPool[0];
    slot.text.text = msg;
    slot.text.style.fill = fillHex;
    slot.x = Math.max(180, Math.min(STAGE_W - 180, x));
    slot.y = Math.max(190, y);
    slot.vy = -64;
    slot.maxLife = 0.95;
    slot.life = slot.maxLife;
    slot.text.position.set(slot.x, slot.y);
    slot.text.scale.set(0.6);
    slot.text.alpha = 1;
    slot.text.visible = true;
  }

  render(dt: number): void {
    const step = Math.min(0.05, Math.max(0.001, dt));
    this.animTime += step;

    const wantTheme = this.sim.levelSpec.themeId ?? 'strawberry_garden';
    if (this.renderedThemeId !== wantTheme) {
      this.applyArenaTheme();
      this.drawStaticTrack();
    } else if (this.renderedTrackId !== this.sim.topology.id) {
      this.drawStaticTrack();
    }

    if (this.shakeTrauma > 0) {
      this.shakeTrauma = Math.max(0, this.shakeTrauma - step * 2.5);
      const mag = this.shakeTrauma * this.shakeTrauma * 11;
      this.world.position.set((Math.random() - 0.5) * 2 * mag, (Math.random() - 0.5) * 2 * mag);
    } else {
      this.world.position.set(0, 0);
    }

    this.renderAmbientFlakes(step);
    this.renderTrackAnimations();
    this.renderKitten();
    this.renderHoldDish();
    this.renderNodes();
    this.renderFocusReticle();
    this.renderShelf();
    this.gridLayer.render(step);
    this.renderShots();
    this.renderVfx(step);
  }

  private renderAmbientFlakes(dt: number): void {
    for (const f of this.ambientFlakes) {
      f.x += (f.vx + Math.sin(this.animTime * 1.8 + f.phase) * 14) * dt;
      f.y += f.vy * dt;
      if (f.y > 756) {
        f.y = 166;
        f.x = 80 + ((f.x + 190) % 920);
      }
      if (f.x < 64) f.x = 1016;
      if (f.x > 1016) f.x = 64;
      f.gfx.position.set(f.x, f.y);
      f.gfx.rotation = Math.sin(this.animTime * 1.6 + f.phase) * 0.5;
    }
  }

  private renderHoldDish(): void {
    const held = this.sim.holdSlot;
    const g = this.holdDishGfx;
    g.clear();
    this.holdAmmoBg.clear();

    let holdTriggersMerge = false;
    if (held && held.level === 1) {
      let cnt = 0;
      for (const s of this.sim.slots) if (s && s.level === 1 && s.color === held.color) cnt++;
      holdTriggersMerge = cnt >= 2;
    }

    const pulse = 0.5 + 0.5 * Math.sin(this.animTime * 6.5);
    const rimHex = holdTriggersMerge ? 0xff4585 : 0xf2a528;

    // Gold VIP Rounded Square Bay (pure graphic — matches Top-Grossing Bus Fever VIP tray!)
    g.beginFill(0x5c2e08, 0.22);
    g.drawRoundedRect(-58, -54, 116, 116, 24);
    g.endFill();

    g.lineStyle(holdTriggersMerge ? 5.5 : 4, rimHex, 1);
    g.beginFill(held ? 0xfff8e2 : 0xfff3d4, 0.98);
    g.drawRoundedRect(-58, -58, 116, 116, 24);
    g.endFill();

    // Inner gleaming gold well
    g.lineStyle(2.5, held ? COLOR_META[held.color].hex : 0xebc26b, 0.82);
    g.beginFill(held ? COLOR_META[held.color].hex : 0xffe9b5, held ? 0.18 : 0.42);
    g.drawRoundedRect(-48, -48, 96, 86, 18);
    g.endFill();

    // Crisp gold VIP pill at bottom rim
    g.lineStyle(2, 0xfff5c0, 0.96);
    g.beginFill(holdTriggersMerge ? 0xe82e74 : 0xe59516, 1);
    g.drawRoundedRect(-36, 30, 72, 26, 13);
    g.endFill();

    if (held) {
      const assetKey =
        held.level === 3
          ? 'blaster_lv3_unicorn'
          : held.level === 2
            ? COLOR_META[held.color].crownAsset
            : COLOR_META[held.color].blasterAsset;
      const tex = this.tex(assetKey);
      if (this.holdSprite.texture !== tex) this.holdSprite.texture = tex;
      this.holdSprite.visible = true;
      this.holdSprite.position.set(0, -10 + Math.sin(this.animTime * 4.2) * 2.5);
      this.holdSprite.scale.set(0.35 + (holdTriggersMerge ? pulse * 0.03 : 0));

      this.holdAmmoBg.lineStyle(2.5, 0xffffff, 0.98);
      this.holdAmmoBg.beginFill(held.level === 3 ? 0x6b21d6 : COLOR_META[held.color].darkHex, 1);
      this.holdAmmoBg.drawRoundedRect(12, -52, 44, 30, 15);
      this.holdAmmoBg.endFill();
      this.holdAmmoText.visible = true;
      this.holdAmmoText.text = `${held.ammo}`;
      this.holdVipText.text = holdTriggersMerge ? '3合1' : 'VIP';
      this.holdVipText.style.fill = 0xffffff;
      this.holdVipText.style.stroke = 0x5c2400;
    } else {
      this.holdSprite.visible = false;
      this.holdAmmoText.visible = false;
      // Subtle vector golden crown watermark inside empty VIP bay
      g.lineStyle(0);
      g.beginFill(0xdfa13c, 0.36);
      g.moveTo(-22, 6);
      g.lineTo(-26, -14);
      g.lineTo(-10, -4);
      g.lineTo(0, -20);
      g.lineTo(10, -4);
      g.lineTo(26, -14);
      g.lineTo(22, 6);
      g.closePath();
      g.endFill();
      this.holdVipText.text = 'VIP';
      this.holdVipText.style.fill = 0xffffff;
      this.holdVipText.style.stroke = 0x6e3600;
    }
  }

  private renderFocusReticle(): void {
    const g = this.focusReticleGfx;
    g.clear();
    if (this.sim.focusTargetId === null || this.sim.phase !== 'playing') {
      this.focusReticleTag.visible = false;
      return;
    }
    const target = this.sim.nodes.find((n) => n.id === this.sim.focusTargetId);
    if (!target || target.hp <= 0 || target.visualDist < -20) {
      this.focusReticleTag.visible = false;
      return;
    }
    const pos = this.sim.spline.sampleAt(Math.max(0, Math.min(this.sim.spline.totalLength, target.visualDist)));
    const r = (target.isBoss ? 60 : 44) + Math.sin(this.animTime * 9) * 4;
    g.lineStyle(4.5, 0xff4582, 0.95);
    g.drawCircle(pos.x, pos.y, r);
    for (let k = 0; k < 4; k++) {
      const a = this.animTime * 2.2 + (k * Math.PI) / 2;
      g.lineStyle(4, 0xfff5b0, 0.98);
      g.moveTo(pos.x + Math.cos(a) * (r - 10), pos.y + Math.sin(a) * (r - 10));
      g.lineTo(pos.x + Math.cos(a) * (r + 10), pos.y + Math.sin(a) * (r + 10));
    }
    this.focusReticleTag.visible = true;
    this.focusReticleTag.position.set(pos.x, pos.y - r - 16);
  }

  private renderTrackAnimations(): void {
    const g = this.trackShimmerGfx;
    g.clear();
    const total = this.sim.spline.totalLength;
    const offset = (this.animTime * 46) % 120;
    for (let d = offset; d < total - 80; d += 120) {
      const s = this.sim.spline.sampleAt(d);
      g.beginFill(0xffffff, 0.48);
      g.drawCircle(s.x, s.y, 4);
      g.endFill();
    }

    const dg = this.dangerPulseGfx;
    dg.clear();
    const goalPos = this.sim.topology.goal;
    if (this.sim.dangerRatio > 0.68 && this.sim.phase === 'playing') {
      const pulse = 0.5 + 0.5 * Math.sin(this.animTime * 8.5);
      const alpha = (this.sim.dangerRatio - 0.68) * 1.4 * (0.35 + 0.45 * pulse);
      dg.lineStyle(7, 0xff5a8a, Math.min(0.85, alpha));
      dg.drawCircle(goalPos.x, goalPos.y, 68 + pulse * 14);
    }
  }

  private renderKitten(): void {
    const goalPos = this.sim.topology.goal;
    const won = this.sim.phase === 'won';
    const bob = won ? Math.abs(Math.sin(this.animTime * 7.5)) * -20 : Math.sin(this.animTime * 2.4) * 5;
    const breathe = 0.46 + Math.sin(this.animTime * 2.4 + 0.6) * 0.015;
    this.kittenWrap.position.set(goalPos.x, goalPos.y + bob);
    this.kittenSprite.scale.set(breathe, breathe * (won ? 1.04 : 0.99));
    this.kittenSprite.rotation = won ? Math.sin(this.animTime * 10) * 0.09 : Math.sin(this.animTime * 1.5) * 0.03;

    this.kittenHalo.clear();
    const r = 64 + Math.sin(this.animTime * 3) * 5;
    this.kittenHalo.beginFill(won ? 0xffc6df : 0xffffff, won ? 0.42 : 0.26);
    this.kittenHalo.drawCircle(0, 0, r);
    this.kittenHalo.endFill();
  }

  private renderNodes(): void {
    const aliveIds = new Set<number>();

    for (let i = this.sim.nodes.length - 1; i >= 0; i--) {
      const node = this.sim.nodes[i];
      if (node.visualDist < -55) continue;
      aliveIds.add(node.id);

      let vis = this.nodeVisuals.get(node.id);
      if (!vis) {
        vis = this.createNodeVisual(node);
        this.nodeVisuals.set(node.id, vis);
        this.petsLayer.addChild(vis.root);
      }

      const clampedDist = Math.max(0, Math.min(this.sim.spline.totalLength, node.visualDist));
      const pos = this.sim.spline.sampleAt(clampedDist);
      const entryScale = node.visualDist < 0 ? Math.max(0.05, 1 + node.visualDist / 55) : 1;

      const idleBreath = Math.sin(this.animTime * 4.4 + node.blinkSeed * 12) * 0.04;
      const springSquish = node.squashAmp * Math.sin(node.squashPhase);
      const baseScale = (node.isBoss ? 0.43 : 0.305) * entryScale;
      const sx = baseScale * (1 + idleBreath + springSquish);
      const sy = baseScale * (1 - idleBreath - springSquish * 0.85);
      const hopY = -Math.abs(Math.sin(this.animTime * 4.4 + node.blinkSeed * 12)) * 4 * entryScale;

      vis.root.position.set(pos.x, pos.y + hopY);
      const inTunnel = this.sim.isNodeInTunnel(node);
      vis.root.alpha = inTunnel ? 0.38 : 1.0;
      vis.sprite.scale.set(sx, sy);
      vis.sprite.rotation = Math.sin(this.animTime * 3.2 + node.blinkSeed * 9) * 0.05;
      vis.sprite.tint = node.hitFlash > 0 ? 0xfff5fa : 0xffffff;
      vis.sprite.alpha = entryScale;

      vis.modifierOverlay.clear();
      vis.armorHpBg.clear();
      vis.specialBadgeBg.clear();
      vis.specialBadgeText.visible = false;

      if (node.modifiers.includes('ice_shell')) {
        const heavy = node.hp >= 3;
        const r = (heavy ? 41 : 38) * entryScale;
        vis.modifierOverlay.lineStyle(heavy ? 5 : 4, heavy ? 0xd0f4ff : 0xffffff, 0.96);
        vis.modifierOverlay.beginFill(heavy ? 0x72c8f5 : 0xbbeeff, heavy ? 0.44 : 0.34);
        vis.modifierOverlay.drawCircle(0, 0, r);
        vis.modifierOverlay.endFill();
        vis.modifierOverlay.lineStyle(0);
        vis.modifierOverlay.beginFill(0xffffff, 0.90);
        vis.modifierOverlay.drawEllipse(-r * 0.36, -r * 0.44, 10 * entryScale, 5 * entryScale);
        vis.modifierOverlay.endFill();

        if (!node.isBoss && node.hp >= 2) {
          vis.armorHpBg.lineStyle(2.5, 0xffffff, 0.98);
          vis.armorHpBg.beginFill(heavy ? 0x10559c : 0x147bb0, 0.98);
          vis.armorHpBg.drawRoundedRect(6, 10, 44, 28, 14);
          vis.armorHpBg.endFill();
          vis.armorHpText.visible = true;
          vis.armorHpText.text = `♥${node.hp}`;
        } else {
          vis.armorHpText.visible = false;
        }
      } else {
        vis.armorHpText.visible = false;
        if (node.modifiers.includes('rainbow_charge')) {
          const ang = this.animTime * 3.2 + node.blinkSeed * 6;
          const ox = Math.cos(ang) * 36 * entryScale;
          const oy = Math.sin(ang) * 36 * entryScale;
          vis.modifierOverlay.lineStyle(2.5, 0xffe478, 0.82);
          vis.modifierOverlay.drawCircle(0, 0, 39 * entryScale);
          vis.modifierOverlay.lineStyle(0);
          vis.modifierOverlay.beginFill(0xfff5a8, 0.98);
          vis.modifierOverlay.drawCircle(ox, oy, 7 * entryScale);
          vis.modifierOverlay.endFill();
        }
      }

      // 💣 Ticking Cream Bomb Pet: crisp pulsing crimson ring + clean countdown
      if (node.bombTimer !== undefined && node.hp > 0) {
        if (vis.root.parent === this.petsLayer && !node.isBoss) {
          this.petsLayer.addChild(vis.root);
        }
        const urgent = node.bombTimer <= 4.0;
        const pulse = 0.5 + 0.5 * Math.sin(this.animTime * (urgent ? 16 : 8));
        vis.modifierOverlay.lineStyle(urgent ? 5.5 : 4, urgent ? 0xff2244 : 0xff7b29, 0.72 + 0.28 * pulse);
        vis.modifierOverlay.drawCircle(0, 0, (40 + pulse * 6) * entryScale);
        // High-contrast crimson bomb pill with crisp vector bomb + golden spark fuse (zero dark emoji mud!)
        const sec = Math.max(1, Math.ceil(node.bombTimer));
        vis.specialBadgeBg.lineStyle(2.5, 0xffe880, 1);
        vis.specialBadgeBg.beginFill(urgent ? 0xe01638 : 0xc42246, 0.98);
        vis.specialBadgeBg.drawRoundedRect(-38, -50, 76, 30, 15);
        vis.specialBadgeBg.endFill();
        // Vector mini bomb orb + bright spark on left
        vis.specialBadgeBg.lineStyle(1.8, 0xffffff, 0.95);
        vis.specialBadgeBg.beginFill(0x281c2e, 1);
        vis.specialBadgeBg.drawCircle(-19, -34, 8.5);
        vis.specialBadgeBg.endFill();
        vis.specialBadgeBg.lineStyle(0);
        vis.specialBadgeBg.beginFill(0xffffff, 0.9);
        vis.specialBadgeBg.drawCircle(-22, -37, 2.5);
        vis.specialBadgeBg.beginFill(0xffe44d, 1);
        vis.specialBadgeBg.drawCircle(-13, -43, 3.8);
        vis.specialBadgeBg.endFill();
        vis.specialBadgeText.visible = true;
        vis.specialBadgeText.position.set(11, -35);
        vis.specialBadgeText.text = `${sec}s`;
        vis.specialBadgeText.scale.set(urgent ? 1 + pulse * 0.12 : 1);
      } else if (node.modifiers.includes('key_carrier') && node.hp > 0) {
        // 🔑 Golden Key Carrier Pet: vector golden key emblem floating overhead (ZERO text!)
        if (vis.root.parent === this.petsLayer && !node.isBoss) {
          this.petsLayer.addChild(vis.root);
        }
        const pulse = 0.5 + 0.5 * Math.sin(this.animTime * 6.5);
        vis.modifierOverlay.lineStyle(4, 0xffd23f, 0.84 + 0.16 * pulse);
        vis.modifierOverlay.drawCircle(0, 0, (39 + pulse * 4) * entryScale);
        const ky = -38 + Math.sin(this.animTime * 5) * 4;
        vis.specialBadgeBg.lineStyle(2.5, 0xfff8cc, 1);
        vis.specialBadgeBg.beginFill(0xd97a00, 0.98);
        vis.specialBadgeBg.drawCircle(0, ky, 18);
        vis.specialBadgeBg.endFill();
        // Vector miniature golden key inside medallion
        vis.specialBadgeBg.lineStyle(2.5, 0x5c2400, 1);
        vis.specialBadgeBg.beginFill(0xffe45e, 1);
        vis.specialBadgeBg.drawCircle(-6, ky, 5.5);
        vis.specialBadgeBg.drawRect(-1, ky - 2, 12, 4);
        vis.specialBadgeBg.drawRect(6, ky + 2, 3, 4);
        vis.specialBadgeBg.endFill();
      }

      vis.glossOverlay.clear();
      if (node.hitFlash > 0) {
        vis.glossOverlay.beginFill(0xffffff, Math.min(0.65, node.hitFlash * 4));
        vis.glossOverlay.drawCircle(0, 0, node.isBoss ? 54 : 36);
        vis.glossOverlay.endFill();
      } else {
        const twinkle = Math.sin(this.animTime * 3.8 + node.blinkSeed * 20);
        if (twinkle > 0.75) {
          const a = (twinkle - 0.75) * 2.5;
          vis.glossOverlay.beginFill(0xffffff, a);
          vis.glossOverlay.drawCircle(-13, -16, 4.5);
          vis.glossOverlay.endFill();
        }
      }

      if (node.isBoss && vis.bossAura && vis.bossHpBg && vis.bossHpFill && vis.bossHpText) {
        if (vis.root.parent === this.petsLayer) {
          this.petsLayer.addChild(vis.root);
        }
        const isSwitch = node.modifiers.includes('color_switch');
        const enraged = Boolean(node.bossEnraged);
        const shieldHex = COLOR_META[node.color].hex;
        vis.bossAura.clear();
        const ar = (enraged ? 64 : 60) + Math.sin(this.animTime * (enraged ? 11 : 5)) * (enraged ? 7 : 4);
        vis.bossAura.lineStyle(enraged ? 7 : isSwitch ? 6 : 5, enraged ? 0xff285a : shieldHex, 0.98);
        vis.bossAura.beginFill(enraged ? 0xff4d6d : shieldHex, enraged ? 0.34 : isSwitch ? 0.28 : 0.20);
        vis.bossAura.drawCircle(0, 0, ar);
        vis.bossAura.endFill();

        if (vis.lastHp !== node.hp || vis.lastBossColor !== node.color || vis.lastBossEnraged !== enraged) {
          vis.lastHp = node.hp;
          vis.lastBossColor = node.color;
          vis.lastBossEnraged = enraged;
          const pct = Math.max(0, node.hp / Math.max(1, node.maxHp));
          vis.bossHpFill.clear();
          vis.bossHpFill.beginFill(enraged ? 0xff2255 : shieldHex, 1);
          vis.bossHpFill.drawRoundedRect(-50, 44, Math.max(8, 100 * pct), 14, 7);
          vis.bossHpFill.endFill();
          vis.bossHpText.text = `${enraged ? '🔥' : ''}${isSwitch ? '🌈' : ''}♥${node.hp}`;
        }
      }
    }

    for (const [id, vis] of this.nodeVisuals.entries()) {
      if (!aliveIds.has(id)) {
        this.petsLayer.removeChild(vis.root);
        vis.root.destroy({ children: true });
        this.nodeVisuals.delete(id);
      }
    }
  }

  private createNodeVisual(node: SquishyNode): NodeVisual {
    const root = new PIXI.Container();
    const shadow = new PIXI.Graphics();
    shadow.beginFill(0x529b9d, 0.20);
    shadow.drawEllipse(0, node.isBoss ? 40 : 28, node.isBoss ? 46 : 31, node.isBoss ? 15 : 11);
    shadow.endFill();

    const assetKey = node.isBoss ? 'pet_boss_jelly' : COLOR_META[node.color].petAsset;
    const sprite = new PIXI.Sprite(this.tex(assetKey));
    sprite.anchor.set(0.5);

    const modifierOverlay = new PIXI.Graphics();
    const armorHpBg = new PIXI.Graphics();
    const armorHpText = new PIXI.Text('', {
      fontFamily: getRoundFontStack(),
      fontSize: 20,
      fontWeight: '900',
      fill: 0xffffff,
      stroke: 0x092f54,
      strokeThickness: 4,
    });
    armorHpText.anchor.set(0.5);
    armorHpText.position.set(28, 24);
    armorHpText.visible = false;

    const specialBadgeBg = new PIXI.Graphics();
    const specialBadgeText = new PIXI.Text('', {
      fontFamily: getRoundFontStack(),
      fontSize: 20,
      fontWeight: '900',
      fill: 0xffffff,
      stroke: 0x4a0c1c,
      strokeThickness: 4,
    });
    specialBadgeText.anchor.set(0.5);
    specialBadgeText.visible = false;
    const glossOverlay = new PIXI.Graphics();

    let bossAura: PIXI.Graphics | null = null;
    let bossHpBg: PIXI.Graphics | null = null;
    let bossHpFill: PIXI.Graphics | null = null;
    let bossHpText: PIXI.Text | null = null;

    if (node.isBoss) {
      bossAura = new PIXI.Graphics();
      bossHpBg = new PIXI.Graphics();
      bossHpBg.beginFill(0xffffff, 0.98);
      bossHpBg.lineStyle(3, 0x6f1e42, 1);
      bossHpBg.drawRoundedRect(-54, 40, 108, 22, 11);
      bossHpBg.endFill();

      bossHpFill = new PIXI.Graphics();
      bossHpText = new PIXI.Text('', {
        fontFamily: getRoundFontStack(),
        fontSize: 22,
        fontWeight: '900',
        fill: 0x5c1836,
        stroke: 0xffffff,
        strokeThickness: 5,
      });
      bossHpText.anchor.set(0.5);
      bossHpText.position.set(0, 76);

      root.addChild(shadow, bossAura, sprite, modifierOverlay, glossOverlay, bossHpBg, bossHpFill, bossHpText, specialBadgeBg, specialBadgeText);
    } else {
      root.addChild(shadow, sprite, modifierOverlay, glossOverlay, armorHpBg, armorHpText, specialBadgeBg, specialBadgeText);
    }

    return {
      root,
      shadow,
      sprite,
      modifierOverlay,
      armorHpBg,
      armorHpText,
      specialBadgeBg,
      specialBadgeText,
      glossOverlay,
      bossAura,
      bossHpBg,
      bossHpFill,
      bossHpText,
      lastHp: -1,
      lastBossColor: '',
      lastBossEnraged: false,
    };
  }

  private renderShelf(): void {
    const maxSlots = this.sim.maxSlots;
    const occupied = this.sim.getOccupiedSlotCount();
    const tight = occupied >= this.sim.getUsableSlotCount() - 1 && this.sim.phase === 'playing';

    const showJam = this.sim.slotJamActive && this.sim.phase === 'playing';
    this.slotJamBanner.visible = showJam;
    if (showJam) {
      const jp = 0.5 + 0.5 * Math.sin(this.animTime * 11);
      this.slotJamGfx.clear();
      this.slotJamGfx.lineStyle(5, 0xff224c, 0.55 + 0.45 * jp);
      this.slotJamGfx.drawRoundedRect(36, 786, 1008, 140, 32);
      this.slotJamBanner.alpha = 0.90 + 0.10 * jp;
    }

    this.mergeHintGfx.clear();
    const lv1ByColor = new Map<PetColor, number[]>();
    for (let i = 0; i < maxSlots; i++) {
      const b = this.sim.slots[i];
      if (b && b.level === 1) {
        const arr = lv1ByColor.get(b.color) ?? [];
        arr.push(i);
        lv1ByColor.set(b.color, arr);
      }
    }
    for (const [color, idxs] of lv1ByColor.entries()) {
      if (idxs.length === 2) {
        const p1 = getShelfSlotPosition(idxs[0], maxSlots);
        const p2 = getShelfSlotPosition(idxs[1], maxSlots);
        const pulse = 0.45 + 0.4 * Math.sin(this.animTime * 7);
        this.mergeHintGfx.lineStyle(4.5, COLOR_META[color].hex, pulse);
        this.mergeHintGfx.moveTo(p1.x, p1.y);
        this.mergeHintGfx.lineTo(p2.x, p2.y);
      }
    }

    for (let i = 0; i < 6; i++) {
      const vis = this.slotVisuals[i];
      vis.root.visible = true;
      vis.root.position.set(DOCK_SLOT_XS[i], DOCK_Y);

      const isExpandPlus = i >= maxSlots;
      const locked = !isExpandPlus && this.sim.isSlotLocked(i);
      const blaster = !isExpandPlus && !locked ? this.sim.slots[i] : null;

      vis.halo.clear();
      vis.badgeBg.clear();
      vis.frostPillBg.clear();

      // Translucent Emerald `+` Expandable Bay (Bus Fever / Pixel Flow iconic pure-graphic slot expansion!)
      if (isExpandPlus) {
        vis.pedestal.visible = false;
        vis.sprite.visible = false;
        vis.ammoText.visible = false;
        vis.evoTagBg.clear();
        vis.evoTagText.visible = false;
        vis.frostOverlay.visible = false;
        vis.frostText.visible = false;
        if (vis.lastExpandMode !== 'plus') {
          vis.lastExpandMode = 'plus';
          const eg = vis.expandGfx;
          eg.clear();
          eg.lineStyle(3.5, 0x28b878, 0.72);
          eg.beginFill(0xd8ffec, 0.56);
          eg.drawRoundedRect(-54, -54, 108, 108, 22);
          eg.endFill();
          // Crisp emerald `+` emblem inside glass circle
          eg.lineStyle(0);
          eg.beginFill(0x16a868, 0.92);
          eg.drawCircle(0, 0, 26);
          eg.endFill();
          eg.beginFill(0xffffff, 0.98);
          eg.drawRoundedRect(-14, -4, 28, 8, 4);
          eg.drawRoundedRect(-4, -14, 8, 28, 4);
          eg.endFill();
        }
        vis.expandGfx.visible = true;
        continue;
      }

      vis.expandGfx.visible = false;
      if (vis.lastExpandMode !== (locked ? 'frost' : 'none')) {
        vis.lastExpandMode = locked ? 'frost' : 'none';
      }

      if (vis.lastTight !== tight) {
        vis.lastTight = tight;
        vis.pedestal.texture = this.tex(tight ? 'ui_slot_pedestal_tight' : 'ui_slot_pedestal');
      }
      vis.pedestal.visible = !locked;
      vis.pedestal.scale.set(0.74);
      vis.pedestal.alpha = blaster ? 0.90 : tight ? 0.92 + 0.08 * Math.sin(this.animTime * 8) : 0.96;

      if (locked) {
        vis.sprite.visible = false;
        vis.ammoText.visible = false;
        vis.evoTagBg.clear();
        vis.evoTagText.visible = false;
        vis.frostOverlay.visible = true;
        const pulse = 0.41 + Math.sin(this.animTime * 3.5) * 0.014;
        vis.frostOverlay.scale.set(pulse);

        const rem = Math.max(1, this.sim.frostMeltGoal - this.sim.poppedCount);
        vis.frostPillBg.beginFill(0x1678b5, 0.98);
        vis.frostPillBg.lineStyle(2.5, 0xd8f8ff, 1);
        vis.frostPillBg.drawRoundedRect(-42, 22, 84, 30, 15);
        vis.frostPillBg.endFill();
        vis.frostText.visible = true;
        if (vis.lastFrostRem !== rem) {
          vis.lastFrostRem = rem;
          vis.frostText.text = `❄${rem}`;
        }
        continue;
      }

      vis.frostOverlay.visible = false;
      vis.frostText.visible = false;

      if (!blaster) {
        vis.sprite.visible = false;
        vis.ammoText.visible = false;
        vis.evoTagBg.clear();
        vis.evoTagText.visible = false;
        continue;
      }

      this.renderActiveBlaster(vis, blaster);
    }
  }

  private renderActiveBlaster(vis: SlotVisual, b: ActiveBlaster): void {
    const meta = COLOR_META[b.color];
    const assetKey =
      b.level === 3
        ? 'blaster_lv3_unicorn'
        : b.level === 2
          ? meta.crownAsset
          : meta.blasterAsset;

    const targetTex = this.tex(assetKey);
    if (vis.sprite.texture !== targetTex) vis.sprite.texture = targetTex;
    vis.sprite.visible = true;

    const baseScale = 0.40 * (b.level === 3 ? 1.12 : b.level === 2 ? 1.07 : 1.0);
    const recoilStretch = b.recoil * 0.14;
    const popOvershoot = b.popIn > 0 ? Math.sin(b.popIn * Math.PI) * 0.25 : 0;
    const idleFloat = Math.sin(this.animTime * 3.8 + b.slotIndex) * 0.022;

    vis.sprite.scale.set(
      baseScale * (1 + recoilStretch + popOvershoot + idleFloat),
      baseScale * (1 - recoilStretch * 0.85 + popOvershoot - idleFloat),
    );
    vis.sprite.y = b.recoil * 8 - 8;
    vis.sprite.rotation = Math.max(-0.52, Math.min(0.52, b.aimAngle * 0.52));

    const colorHex = meta.hex;
    if (b.level === 3) {
      const r = 52 + Math.sin(this.animTime * 7) * 4;
      vis.halo.lineStyle(4, 0xffe478, 0.96);
      vis.halo.beginFill(0xffb8f0, 0.36);
      vis.halo.drawCircle(0, -4, r);
      vis.halo.endFill();
    } else if (b.level === 2) {
      const r = 49 + Math.sin(this.animTime * 5.5) * 3;
      vis.halo.lineStyle(4, 0xffd76a, 0.96);
      vis.halo.beginFill(colorHex, 0.36);
      vis.halo.drawCircle(0, -4, r);
      vis.halo.endFill();
    } else {
      vis.halo.beginFill(colorHex, 0.20);
      vis.halo.drawCircle(0, 6, 38);
      vis.halo.endFill();
    }

    // Crisp oversized ammo countdown pill at bottom of firing bay
    const pillW = b.level === 3 ? 96 : b.level === 2 ? 88 : b.ammo >= 10 ? 74 : 64;
    const pillFill = b.level === 3 ? 0x6b21d6 : meta.darkHex;
    const pillStroke = b.level >= 2 ? 0xffe888 : 0xffffff;
    vis.badgeBg.beginFill(pillFill, 0.98);
    vis.badgeBg.lineStyle(3, pillStroke, 0.98);
    vis.badgeBg.drawRoundedRect(-pillW * 0.5, 24, pillW, 36, 18);
    vis.badgeBg.endFill();

    vis.ammoText.visible = true;
    vis.ammoText.scale.set(1 + b.recoil * 0.20);

    vis.evoTagBg.clear();
    if (b.level >= 2) {
      const isLv3 = b.level === 3;
      const tw = isLv3 ? 84 : 76;
      vis.evoTagBg.lineStyle(2.5, 0xffe985, 0.98);
      vis.evoTagBg.beginFill(isLv3 ? 0x6b21d6 : meta.darkHex, 0.98);
      vis.evoTagBg.drawRoundedRect(-tw * 0.5, -70, tw, 26, 13);
      vis.evoTagBg.endFill();
      vis.evoTagText.visible = true;
      vis.evoTagText.text = isLv3 ? '🌈2×' : `👑2×`;
    } else {
      vis.evoTagText.visible = false;
    }

    if (vis.lastAmmo !== b.ammo || vis.lastLevel !== b.level) {
      vis.lastAmmo = b.ammo;
      vis.lastLevel = b.level;
      vis.ammoText.text = b.level === 3 ? `★${b.ammo}` : b.level === 2 ? `♛${b.ammo}` : `${b.ammo}`;
    }
  }

  private renderShots(): void {
    const g = this.shotsGfx;
    g.clear();
    const rainbowPalette = [0xff8ab4, 0xffd15c, 0x7de2b8, 0x7bc6ff, 0xc292ff];

    for (const shot of this.sim.shots) {
      const t = Math.max(0, Math.min(1, shot.elapsed / shot.duration));
      const ease = 1 - (1 - t) * (1 - t);
      const x = shot.startX + (shot.targetX - shot.startX) * ease;
      const y = shot.startY + (shot.targetY - shot.startY) * ease - Math.sin(t * Math.PI) * 28;

      const color = shot.isRainbow
        ? rainbowPalette[Math.floor((this.animTime * 18 + shot.id) % rainbowPalette.length)]
        : COLOR_META[shot.color].hex;

      const isHeavyShot = shot.level >= 2;
      if (t > 0.1) {
        const pt = Math.max(0, t - 0.14);
        const pe = 1 - (1 - pt) * (1 - pt);
        const tx = shot.startX + (shot.targetX - shot.startX) * pe;
        const ty = shot.startY + (shot.targetY - shot.startY) * pe - Math.sin(pt * Math.PI) * 28;
        g.beginFill(shot.isRainbow ? 0xffe478 : isHeavyShot ? 0xffdf6b : color, isHeavyShot ? 0.56 : 0.38);
        g.drawCircle(tx, ty, shot.isRainbow ? 15 : isHeavyShot ? 13 : 9);
        g.endFill();
      }

      const r = shot.isRainbow ? 24 : isHeavyShot ? 21 : 15;
      g.lineStyle(isHeavyShot ? 4 : 3, isHeavyShot ? 0xfff0a0 : 0xffffff, 0.98);
      g.beginFill(color, isHeavyShot ? 0.88 : 0.76);
      g.drawCircle(x, y, r);
      g.endFill();
      g.lineStyle(0);
      g.beginFill(0xffffff, 0.94);
      g.drawCircle(x - r * 0.32, y - r * 0.34, r * 0.3);
      g.endFill();
    }
  }

  private renderVfx(dt: number): void {
    if (this.evoCalloutTimer > 0) {
      this.evoCalloutTimer = Math.max(0, this.evoCalloutTimer - dt);
      const prog = 1 - this.evoCalloutTimer / Math.max(0.1, this.evoCalloutMax);
      const sc = prog < 0.14 ? 0.75 + (prog / 0.14) * 0.30 : prog < 0.24 ? 1.05 - ((prog - 0.14) / 0.1) * 0.05 : 1.0;
      this.evoCallout.scale.set(sc);
      this.evoCallout.alpha = this.evoCalloutTimer < 0.4 ? this.evoCalloutTimer / 0.4 : 1;
      if (this.evoCalloutTimer <= 0) this.evoCallout.visible = false;
    }

    for (const p of this.particlePool) {
      if (p.life <= 0) continue;
      p.life -= dt;
      if (p.life <= 0) {
        p.gfx.visible = false;
        continue;
      }
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      p.vy += 300 * dt;
      p.vx *= Math.exp(-dt * 2.5);
      const ratio = p.life / p.maxLife;
      p.gfx.position.set(p.x, p.y);
      p.gfx.alpha = ratio;
      p.gfx.scale.set(0.5 + 0.65 * ratio);
      if (p.kind !== 'bubble') p.gfx.rotation += dt * 5;
    }

    for (const b of this.bannerPool) {
      if (b.life <= 0) continue;
      b.life -= dt;
      if (b.life <= 0) {
        b.text.visible = false;
        continue;
      }
      const prog = 1 - b.life / b.maxLife;
      b.y += b.vy * dt * (1 - prog * 0.6);
      b.text.position.set(b.x, b.y);
      const popScale = prog < 0.18 ? 0.6 + (prog / 0.18) * 0.46 : 1.06 - (prog - 0.18) * 0.12;
      b.text.scale.set(popScale);
      b.text.alpha = prog > 0.72 ? Math.max(0, (1 - prog) / 0.28) : 1;
    }

    const aliveGhosts: MergeGhost[] = [];
    for (const mg of this.mergeGhosts) {
      mg.elapsed += dt;
      if (mg.elapsed >= mg.duration) {
        this.vfxLayer.removeChild(mg.sprite);
        mg.sprite.destroy();
        continue;
      }
      const t = mg.elapsed / mg.duration;
      const ease = t * t * (3 - 2 * t);
      const arc = Math.sin(t * Math.PI) * -75;
      mg.sprite.position.set(
        mg.fromX + (mg.toX - mg.fromX) * ease,
        mg.fromY + (mg.toY - mg.fromY) * ease + arc,
      );
      mg.sprite.rotation = t * Math.PI * 1.4;
      mg.sprite.scale.set(0.42 * (1 - t * 0.4));
      mg.sprite.alpha = 1 - t * 0.3;
      aliveGhosts.push(mg);
    }
    this.mergeGhosts = aliveGhosts;

    const aliveRings: ShockRing[] = [];
    for (const sr of this.shockRings) {
      sr.elapsed += dt;
      if (sr.elapsed >= sr.duration) {
        this.vfxLayer.removeChild(sr.gfx);
        sr.gfx.destroy();
        continue;
      }
      const t = sr.elapsed / sr.duration;
      const ease = 1 - Math.pow(1 - t, 3);
      sr.gfx.clear();
      sr.gfx.lineStyle(7 * (1 - t), sr.color, (1 - t) * 0.85);
      sr.gfx.drawCircle(sr.x, sr.y, 16 + sr.maxRadius * ease);
      aliveRings.push(sr);
    }
    this.shockRings = aliveRings;
  }

  destroy(): void {
    this.app?.destroy(true, { children: true, texture: false, baseTexture: false });
  }
}
