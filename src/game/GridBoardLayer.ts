// @size-exempt
/**
 * 《奶油捏捏消》v2.0.0 顶级 2D 箭向疏通棋盘渲染器（对标 Bus Fever Party × Pixel Flow × Royal Match）
 * - 3D 糖霜树脂方块（1格轻炮 / 2格重炮 + 3D 底唇 + 高光月牙 + 矢量粗箭头 + 超大高对比弹数）
 * - 5 大纯图形零文字机关：❓丝带盲盒 / ❄结晶倒计冰块(3→2→1) / 🔗双核能量连杆 / 🚪地下出炮管道(↑4) / 🔒矢量金锁链+飞跃金钥匙
 * - 流畅滑出轨动画、受阻回弹动画、挡路者白闪反馈、VIP 空降金光选框、L1 矢量小白手零文字指路！
 */
import * as PIXI from 'pixi.js';
import { getRoundFontStack } from '../core/FontLoader';
import { getLoadedTexture } from '../core/TexLoader';
import { vibrateLight } from '../core/PlatformApi';
import type { GameSim } from '../sim/GameSim';
import { getDirDelta, getSpecCells } from '../sim/gridBuilder';
import {
  DOCK_SLOT_XS,
  DOCK_Y,
  getGridCellCenter,
  getGridMetrics,
  GRID_BOARD_RECT,
  HOLD_DISH_POS,
  type GridMetrics,
} from '../sim/spline';
import { COLOR_META } from '../sim/types';
import type { ArenaThemeId, GridCannon, GridDir, GridGarage, PetColor } from '../sim/types';

export type GridMechanicKind = 'heavy' | 'mystery' | 'ice' | 'link' | 'garage' | 'padlock';

interface CannonCardVisual {
  id: number;
  root: PIXI.Container;
  bodyGfx: PIXI.Graphics;
  sprite: PIXI.Sprite;
  arrowGfx: PIXI.Graphics;
  ammoText: PIXI.Text;
  overlayGfx: PIXI.Graphics;
  overlayNumText: PIXI.Text;
  lastKey: string;
}

interface GarageVisual {
  id: number;
  root: PIXI.Container;
  gfx: PIXI.Graphics;
  countText: PIXI.Text;
  lastCount: number;
}

interface SlidingCannonFx {
  root: PIXI.Container;
  fromX: number;
  fromY: number;
  midX: number;
  midY: number;
  toX: number;
  toY: number;
  elapsed: number;
  duration: number;
}

interface FlyingKeyFx {
  gfx: PIXI.Graphics;
  fromX: number;
  fromY: number;
  toX: number;
  toY: number;
  elapsed: number;
  duration: number;
}

const THEME_TRAY_STYLES: Record<
  ArenaThemeId,
  { outerRim: number; trayFill: number; cellA: number; cellB: number; accent: number }
> = {
  strawberry_garden: {
    outerRim: 0xe698b2,
    trayFill: 0xfff6f0,
    cellA: 0xfcebe2,
    cellB: 0xf7e1d5,
    accent: 0xff6e9c,
  },
  sakura_street: {
    outerRim: 0xf08eb2,
    trayFill: 0xfff4f8,
    cellA: 0xfde4ee,
    cellB: 0xf9d8e6,
    accent: 0xf25c92,
  },
  seasalt_beach: {
    outerRim: 0x67bed9,
    trayFill: 0xf2fbff,
    cellA: 0xe1f4fc,
    cellB: 0xd4edf8,
    accent: 0x2698c9,
  },
  snow_pudding: {
    outerRim: 0x85b4e8,
    trayFill: 0xf4f8ff,
    cellA: 0xe5effd,
    cellB: 0xd8e6fa,
    accent: 0x4585db,
  },
  aurora_starlight: {
    outerRim: 0x9c7ce8,
    trayFill: 0xf6f2ff,
    cellA: 0xebe3fc,
    cellB: 0xe0d5f9,
    accent: 0x8152e0,
  },
};

export class GridBoardLayer {
  readonly root = new PIXI.Container();
  private readonly sim: GameSim;
  private readonly onCannonTap: (cannonId: number) => void;

  private trayBg = new PIXI.Graphics();
  private vipGlowGfx = new PIXI.Graphics();
  private vipBanner = new PIXI.Container();
  private garagesLayer = new PIXI.Container();
  private cannonsLayer = new PIXI.Container();
  private linkLayer = new PIXI.Graphics();
  private slideLayer = new PIXI.Container();
  private fingerWrap = new PIXI.Container();
  private fingerGfx = new PIXI.Graphics();

  private cannonVisuals = new Map<number, CannonCardVisual>();
  private garageVisuals = new Map<number, GarageVisual>();
  private slidingFx: SlidingCannonFx[] = [];
  private flyingKeys: FlyingKeyFx[] = [];
  private blockerFlashMap = new Map<number, number>();

  private lastTrayKey = '';
  private lastTapMs = 0;
  private animTime = 0;
  private vipAirliftMode = false;
  private l1TapsDone = 0;

  constructor(sim: GameSim, onCannonTap: (cannonId: number) => void) {
    this.sim = sim;
    this.onCannonTap = onCannonTap;

    this.root.addChild(
      this.trayBg,
      this.garagesLayer,
      this.cannonsLayer,
      this.linkLayer,
      this.vipGlowGfx,
      this.vipBanner,
      this.slideLayer,
      this.fingerWrap,
    );

    this.buildVipBanner();
    this.buildFingerPointer();
  }

  setVipAirliftMode(active: boolean): void {
    this.vipAirliftMode = active;
    this.vipBanner.visible = active;
  }

  isVipAirliftMode(): boolean {
    return this.vipAirliftMode;
  }

  resetForLevel(): void {
    this.l1TapsDone = 0;
    this.vipAirliftMode = false;
    this.vipBanner.visible = false;
    this.lastTrayKey = '';
    this.blockerFlashMap.clear();
    for (const fx of this.slidingFx) {
      this.slideLayer.removeChild(fx.root);
      fx.root.destroy({ children: true });
    }
    this.slidingFx = [];
    for (const fk of this.flyingKeys) {
      this.slideLayer.removeChild(fk.gfx);
      fk.gfx.destroy();
    }
    this.flyingKeys = [];
  }

  private buildVipBanner(): void {
    this.vipBanner.visible = false;
    this.vipBanner.position.set(540, GRID_BOARD_RECT.y + 10);
    const bg = new PIXI.Graphics();
    bg.lineStyle(3.5, 0xfff5b0, 1);
    bg.beginFill(0xd97a00, 0.96);
    bg.drawRoundedRect(-236, -24, 472, 48, 24);
    bg.endFill();
    const txt = new PIXI.Text('点选任意棋盘炮 · 直接空降 VIP', {
      fontFamily: getRoundFontStack(),
      fontSize: 24,
      fontWeight: '900',
      fill: 0xffffff,
      stroke: 0x5c2600,
      strokeThickness: 4,
    });
    txt.anchor.set(0.5);
    this.vipBanner.addChild(bg, txt);
  }

  private buildFingerPointer(): void {
    this.fingerWrap.visible = false;
    this.fingerWrap.eventMode = 'none';
    const g = this.fingerGfx;
    g.clear();
    // Crisp cartoon white gloved pointer hand (Bus Fever L1 style — zero text modal!)
    g.beginFill(0x2a1020, 0.28);
    g.drawEllipse(12, 34, 24, 14);
    g.endFill();
    // Palm + pointing index finger
    g.lineStyle(5, 0x4d1f38, 1);
    g.beginFill(0xffffff, 1);
    g.drawRoundedRect(-12, -28, 20, 44, 10); // index finger pointing up-left
    g.drawRoundedRect(-18, 4, 44, 34, 16); // palm
    g.endFill();
    // Cute pastel cuff
    g.lineStyle(4, 0x4d1f38, 1);
    g.beginFill(0xff7ba9, 1);
    g.drawRoundedRect(-14, 32, 36, 14, 7);
    g.endFill();
    this.fingerWrap.addChild(g);
  }

  /** Trigger smooth slide-out animation from grid cell along arrow direction up into Middle Firing Dock! */
  spawnSlideOut(
    fromRow: number,
    fromCol: number,
    dir: GridDir,
    length: 1 | 2,
    color: PetColor,
    targetSlot: number,
    toVip?: boolean,
  ): void {
    if (!this.sim.isGridMode) return;
    if (this.sim.levelSpec.id === 1) this.l1TapsDone++;

    const m = getGridMetrics(this.sim.gridRows, this.sim.gridCols);
    const { cx, cy, bw, bh } = this.getCannonBox(fromRow, fromCol, dir, length, m);
    const { dr, dc } = getDirDelta(dir);

    // Slide cleanly toward board exit edge first, then curve gracefully up into the dock slot!
    const exitDist = m.cellSize * 1.15;
    const midX = cx + dc * exitDist;
    const midY = cy + dr * exitDist;
    const toX = toVip ? HOLD_DISH_POS.x : (DOCK_SLOT_XS[Math.max(0, Math.min(5, targetSlot))] ?? DOCK_SLOT_XS[0]);
    const toY = DOCK_Y;

    const root = new PIXI.Container();
    root.position.set(cx, cy);
    const body = new PIXI.Graphics();
    const meta = COLOR_META[color];
    const hw = bw * 0.5;
    const hh = bh * 0.5;
    body.lineStyle(4, 0xffffff, 0.98);
    body.beginFill(meta.hex, 0.96);
    body.drawRoundedRect(-hw, -hh, bw, bh, 20);
    body.endFill();
    const sp = new PIXI.Sprite(getLoadedTexture(meta.blasterAsset));
    sp.anchor.set(0.5);
    const spFit = Math.min(bw, bh) * 0.72;
    const nat = Math.max(1, sp.texture.width, sp.texture.height);
    sp.scale.set(spFit / nat);
    root.addChild(body, sp);

    this.slideLayer.addChild(root);
    this.slidingFx.push({
      root,
      fromX: cx,
      fromY: cy,
      midX,
      midY,
      toX,
      toY,
      elapsed: 0,
      duration: 0.30,
    });
  }

  /** Flash blocking cannon white when a blocked cannon bumps into it. */
  flashBlocker(blockerId: number | null): void {
    if (blockerId && blockerId > 0) {
      this.blockerFlashMap.set(blockerId, 0.42);
    }
  }

  /** Dramatic glowing golden key arc flying from killed key_carrier monster straight onto the padlocked cannon! */
  spawnFlyingKey(fromX: number, fromY: number, cannonId?: number): void {
    if (!this.sim.isGridMode) return;
    const m = getGridMetrics(this.sim.gridRows, this.sim.gridCols);
    const target = cannonId ? this.sim.gridCannons.find((c) => c.id === cannonId) : this.sim.gridCannons[0];
    const to = target
      ? this.getCannonBox(target.row, target.col, target.dir, target.length, m)
      : { cx: 540, cy: 1320 };

    const gfx = new PIXI.Graphics();
    // Crisp gleaming golden vector key (zero missing-glyph boxes!)
    gfx.lineStyle(5, 0x6b3200, 1);
    gfx.beginFill(0xffe04d, 1);
    gfx.drawCircle(-16, 0, 15);
    gfx.drawRoundedRect(-4, -5, 34, 10, 4);
    gfx.drawRect(14, 4, 7, 11);
    gfx.drawRect(24, 4, 7, 9);
    gfx.endFill();
    gfx.lineStyle(0);
    gfx.beginFill(0xfff8cc, 1);
    gfx.drawCircle(-16, 0, 6);
    gfx.endFill();
    gfx.position.set(fromX, fromY);

    this.slideLayer.addChild(gfx);
    this.flyingKeys.push({
      gfx,
      fromX,
      fromY,
      toX: to.cx,
      toY: to.cy,
      elapsed: 0,
      duration: 0.56,
    });
  }

  /** Locate the exact stage position of a newly introduced mechanic for One-Time Spotlight Onboarding! */
  getMechanicSpotlightTarget(kind: GridMechanicKind): { x: number; y: number; r: number } | null {
    if (!this.sim.isGridMode) return null;
    const m = getGridMetrics(this.sim.gridRows, this.sim.gridCols);
    if (kind === 'garage') {
      const g = this.sim.gridGarages[0];
      if (!g) return null;
      const p = getGridCellCenter(g.row, g.col, m);
      return { x: p.x, y: p.y, r: Math.round(m.cellSize * 0.72) };
    }
    let found: GridCannon | undefined;
    if (kind === 'heavy') found = this.sim.gridCannons.find((c) => c.length === 2);
    else if (kind === 'mystery') found = this.sim.gridCannons.find((c) => c.mysteryHidden);
    else if (kind === 'ice') found = this.sim.gridCannons.find((c) => c.iceCount > 0);
    else if (kind === 'link') found = this.sim.gridCannons.find((c) => c.linkedId !== null);
    else if (kind === 'padlock') found = this.sim.gridCannons.find((c) => c.padlocked);
    if (!found) return null;
    const box = this.getCannonBox(found.row, found.col, found.dir, found.length, m);
    return { x: box.cx, y: box.cy, r: Math.round(Math.max(box.bw, box.bh) * 0.62) };
  }

  /** Expose exact board telemetry + tap positions for Playwright automated real-tap verification! */
  getGridDebugSummary(): {
    rows: number;
    cols: number;
    cannons: Array<{
      id: number;
      row: number;
      col: number;
      dir: GridDir;
      length: 1 | 2;
      color: PetColor;
      ammo: number;
      mystery: boolean;
      iceCount: number;
      linked: boolean;
      padlocked: boolean;
      canDeploy: boolean;
      x: number;
      y: number;
    }>;
    garages: Array<{ id: number; row: number; col: number; remaining: number; x: number; y: number }>;
  } {
    if (!this.sim.isGridMode) return { rows: 0, cols: 0, cannons: [], garages: [] };
    const m = getGridMetrics(this.sim.gridRows, this.sim.gridCols);
    return {
      rows: this.sim.gridRows,
      cols: this.sim.gridCols,
      cannons: this.sim.gridCannons.map((c) => {
        const box = this.getCannonBox(c.row, c.col, c.dir, c.length, m);
        return {
          id: c.id,
          row: c.row,
          col: c.col,
          dir: c.dir,
          length: c.length,
          color: c.color,
          ammo: c.ammo,
          mystery: c.mysteryHidden,
          iceCount: c.iceCount,
          linked: c.linkedId !== null,
          padlocked: c.padlocked,
          canDeploy: this.sim.canDeployGridCannon(c.id).ok,
          x: Math.round(box.cx),
          y: Math.round(box.cy),
        };
      }),
      garages: this.sim.gridGarages.map((g) => {
        const p = getGridCellCenter(g.row, g.col, m);
        return { id: g.id, row: g.row, col: g.col, remaining: g.queue.length, x: Math.round(p.x), y: Math.round(p.y) };
      }),
    };
  }

  private getCannonBox(
    row: number,
    col: number,
    dir: GridDir,
    length: 1 | 2,
    m: GridMetrics,
  ): { cx: number; cy: number; bw: number; bh: number } {
    const pad = Math.max(8, Math.round(m.cellSize * 0.08));
    if (length === 1) {
      const c = getGridCellCenter(row, col, m);
      const s = m.cellSize - pad;
      return { cx: c.x, cy: c.y, bw: s, bh: s };
    }
    const isHoriz = dir === 'left' || dir === 'right';
    const c1 = getGridCellCenter(row, col, m);
    const c2 = isHoriz ? getGridCellCenter(row, col + 1, m) : getGridCellCenter(row + 1, col, m);
    const bw = isHoriz ? m.cellSize * 2 - pad : m.cellSize - pad;
    const bh = isHoriz ? m.cellSize - pad : m.cellSize * 2 - pad;
    return { cx: (c1.x + c2.x) * 0.5, cy: (c1.y + c2.y) * 0.5, bw, bh };
  }

  private drawTrayBackdrop(m: GridMetrics): void {
    const themeId = this.sim.levelSpec.themeId ?? 'strawberry_garden';
    const key = `${themeId}:${m.rows}x${m.cols}:${this.sim.levelSpec.id}`;
    if (key === this.lastTrayKey) return;
    this.lastTrayKey = key;

    const palette = THEME_TRAY_STYLES[themeId] ?? THEME_TRAY_STYLES.strawberry_garden;
    const g = this.trayBg;
    g.clear();

    const bx = GRID_BOARD_RECT.x - 6;
    const by = GRID_BOARD_RECT.y - 4;
    const bw = GRID_BOARD_RECT.w + 12;
    const bh = GRID_BOARD_RECT.h + 10;

    // Soft cast outer shadow
    g.beginFill(0x4f2038, 0.14);
    g.drawRoundedRect(bx, by + 10, bw, bh, 36);
    g.endFill();

    // Sculpted pastel porcelain tray frame
    g.lineStyle(5, palette.outerRim, 0.96);
    g.beginFill(palette.trayFill, 0.95);
    g.drawRoundedRect(bx, by, bw, bh, 34);
    g.endFill();

    // Crisp inner cream bezel
    g.lineStyle(3, 0xffffff, 0.9);
    g.drawRoundedRect(bx + 7, by + 7, bw - 14, bh - 14, 28);

    // Soft tactile recessed cell checkerboard inside grid bounds
    const pad = Math.max(4, Math.round(m.cellSize * 0.045));
    const rad = Math.max(12, Math.round(m.cellSize * 0.16));
    g.lineStyle(0);
    for (let r = 0; r < m.rows; r++) {
      for (let c = 0; c < m.cols; c++) {
        const cx = m.originX + c * m.cellSize + pad;
        const cy = m.originY + r * m.cellSize + pad;
        const s = m.cellSize - pad * 2;
        g.beginFill((r + c) % 2 === 0 ? palette.cellA : palette.cellB, 0.9);
        g.drawRoundedRect(cx, cy, s, s, rad);
        g.endFill();
      }
    }
  }

  render(dt: number): void {
    this.animTime += dt;
    if (!this.sim.isGridMode) {
      this.root.visible = false;
      return;
    }
    this.root.visible = true;

    const m = getGridMetrics(this.sim.gridRows, this.sim.gridCols);
    this.drawTrayBackdrop(m);

    // Decay blocker highlight flashes
    for (const [id, t] of this.blockerFlashMap.entries()) {
      const next = t - dt;
      if (next <= 0) this.blockerFlashMap.delete(id);
      else this.blockerFlashMap.set(id, next);
    }

    // VIP Airlift golden glow frame when active
    this.vipGlowGfx.clear();
    if (this.vipAirliftMode) {
      const pulse = 0.55 + 0.45 * Math.sin(this.animTime * 8);
      this.vipGlowGfx.lineStyle(8, 0xffc83d, 0.65 + 0.35 * pulse);
      this.vipGlowGfx.drawRoundedRect(
        GRID_BOARD_RECT.x - 6,
        GRID_BOARD_RECT.y - 4,
        GRID_BOARD_RECT.w + 12,
        GRID_BOARD_RECT.h + 10,
        34,
      );
      this.vipBanner.y = GRID_BOARD_RECT.y + 8 + Math.sin(this.animTime * 6) * 3;
    }

    this.renderGarages(m);
    this.renderCannons(m);
    this.renderEnergyLinks(m);
    this.renderFingerHint(m);
    this.renderTransientFx(dt);
  }

  private renderGarages(m: GridMetrics): void {
    const aliveIds = new Set<number>();
    for (const g of this.sim.gridGarages) {
      aliveIds.add(g.id);
      let vis = this.garageVisuals.get(g.id);
      if (!vis) {
        const root = new PIXI.Container();
        const gfx = new PIXI.Graphics();
        const countText = new PIXI.Text('', {
          fontFamily: getRoundFontStack(),
          fontSize: Math.max(24, Math.round(m.cellSize * 0.34)),
          fontWeight: '900',
          fill: 0xfff8d6,
          stroke: 0x3b1847,
          strokeThickness: 5,
        });
        countText.anchor.set(0.5);
        root.addChild(gfx, countText);
        this.garagesLayer.addChild(root);
        vis = { id: g.id, root, gfx, countText, lastCount: -1 };
        this.garageVisuals.set(g.id, vis);
      }

      const center = getGridCellCenter(g.row, g.col, m);
      const scalePop = 1 + g.pulseAnim * 0.14;
      vis.root.position.set(center.x, center.y);
      vis.root.scale.set(scalePop);

      const s = m.cellSize - 10;
      const hs = s * 0.5;
      const rad = Math.max(14, Math.round(s * 0.2));
      const empty = g.queue.length === 0;

      vis.gfx.clear();
      // 3D Chute housing (Bus Fever L34 sculpted underground garage!)
      vis.gfx.beginFill(0x2d143b, 0.28);
      vis.gfx.drawRoundedRect(-hs, -hs + 6, s, s, rad);
      vis.gfx.endFill();

      vis.gfx.lineStyle(4, empty ? 0x9b8da6 : 0xffd268, 0.96);
      vis.gfx.beginFill(empty ? 0x6f627a : 0x5c2e78, 1);
      vis.gfx.drawRoundedRect(-hs, -hs, s, s, rad);
      vis.gfx.endFill();

      // Dark inner tunnel mouth
      vis.gfx.lineStyle(2.5, empty ? 0x897a94 : 0xa364d4, 0.9);
      vis.gfx.beginFill(0x281038, 0.95);
      vis.gfx.drawRoundedRect(-hs + 10, -hs + 10, s - 20, s - 20, Math.max(8, rad - 6));
      vis.gfx.endFill();

      // Animated upward chevrons above count when stocked
      if (!empty) {
        const bob = Math.sin(this.animTime * 6 + g.id) * 3;
        vis.gfx.lineStyle(0);
        vis.gfx.beginFill(0xffe066, 0.96);
        vis.gfx.moveTo(0, -hs + 16 + bob);
        vis.gfx.lineTo(13, -hs + 30 + bob);
        vis.gfx.lineTo(-13, -hs + 30 + bob);
        vis.gfx.closePath();
        vis.gfx.endFill();
      }

      vis.countText.position.set(0, empty ? 0 : 12);
      if (vis.lastCount !== g.queue.length) {
        vis.lastCount = g.queue.length;
        vis.countText.text = empty ? '✓' : `${g.queue.length}`;
      }
    }

    for (const [id, vis] of this.garageVisuals.entries()) {
      if (!aliveIds.has(id)) {
        this.garagesLayer.removeChild(vis.root);
        vis.root.destroy({ children: true });
        this.garageVisuals.delete(id);
      }
    }
  }

  private renderCannons(m: GridMetrics): void {
    const aliveIds = new Set<number>();

    // Count Lv.1 blasters on middle dock so cannons completing a 3-in-1 get a joyous pink-gold pulse!
    const lv1Counts = new Map<PetColor, number>();
    for (const s of this.sim.slots) {
      if (s && s.level === 1) lv1Counts.set(s.color, (lv1Counts.get(s.color) ?? 0) + 1);
    }

    for (const cannon of this.sim.gridCannons) {
      aliveIds.add(cannon.id);
      let vis = this.cannonVisuals.get(cannon.id);
      if (!vis) {
        vis = this.createCannonVisual(cannon);
        this.cannonVisuals.set(cannon.id, vis);
        this.cannonsLayer.addChild(vis.root);
      }

      const box = this.getCannonBox(cannon.row, cannon.col, cannon.dir, cannon.length, m);
      const { dr, dc } = getDirDelta(cannon.dir);

      // Spring bump-rebound along arrow direction when tapped while blocked!
      const bumpOffset = cannon.bumpAnim > 0 ? Math.sin(cannon.bumpAnim * Math.PI * 3) * 14 * cannon.bumpAnim : 0;
      const spawnScale = cannon.spawnAnim > 0 ? 1 + Math.sin(cannon.spawnAnim * Math.PI) * 0.24 : 1;

      const check = this.sim.canDeployGridCannon(cannon.id);
      const isFree = check.ok || this.vipAirliftMode;
      const isMergeReady = !cannon.mysteryHidden && check.ok && (lv1Counts.get(cannon.color) ?? 0) >= 2;
      const flashVal = this.blockerFlashMap.get(cannon.id) ?? 0;

      vis.root.position.set(box.cx + dc * bumpOffset, box.cy + dr * bumpOffset);
      const breathe = isMergeReady ? 1 + Math.sin(this.animTime * 8) * 0.035 : 1;
      vis.root.scale.set(spawnScale * breathe);
      vis.root.hitArea = new PIXI.Rectangle(-box.bw * 0.5 - 4, -box.bh * 0.5 - 4, box.bw + 8, box.bh + 8);

      const stateKey = [
        cannon.color,
        cannon.ammo,
        cannon.dir,
        cannon.length,
        cannon.mysteryHidden ? 1 : 0,
        cannon.iceCount,
        cannon.padlocked ? 1 : 0,
        isFree ? 1 : 0,
        isMergeReady ? 1 : 0,
        flashVal > 0 ? Math.round(flashVal * 10) : 0,
        Math.round(box.bw),
        Math.round(box.bh),
      ].join(':');

      if (vis.lastKey !== stateKey) {
        vis.lastKey = stateKey;
        this.redrawCannonVisual(vis, cannon, box.bw, box.bh, m.cellSize, isFree, isMergeReady, flashVal);
      }
    }

    for (const [id, vis] of this.cannonVisuals.entries()) {
      if (!aliveIds.has(id)) {
        this.cannonsLayer.removeChild(vis.root);
        vis.root.destroy({ children: true });
        this.cannonVisuals.delete(id);
      }
    }
  }

  private createCannonVisual(cannon: GridCannon): CannonCardVisual {
    const root = new PIXI.Container();
    root.eventMode = 'static';
    root.cursor = 'pointer';
    root.on('pointerdown', (e) => {
      e.stopPropagation();
      const now = Date.now();
      if (now - this.lastTapMs < 90) return;
      this.lastTapMs = now;
      vibrateLight(50);
      this.onCannonTap(cannon.id);
    });

    const bodyGfx = new PIXI.Graphics();
    const sprite = new PIXI.Sprite();
    sprite.anchor.set(0.5);
    const arrowGfx = new PIXI.Graphics();

    const ammoText = new PIXI.Text('', {
      fontFamily: getRoundFontStack(),
      fontSize: 30,
      fontWeight: '900',
      fill: 0xffffff,
      stroke: 0x3b1224,
      strokeThickness: 6,
    });
    ammoText.anchor.set(0.5);

    const overlayGfx = new PIXI.Graphics();
    const overlayNumText = new PIXI.Text('', {
      fontFamily: getRoundFontStack(),
      fontSize: 40,
      fontWeight: '900',
      fill: 0xffffff,
      stroke: 0x0d3b66,
      strokeThickness: 7,
    });
    overlayNumText.anchor.set(0.5);

    root.addChild(bodyGfx, sprite, arrowGfx, ammoText, overlayGfx, overlayNumText);
    return {
      id: cannon.id,
      root,
      bodyGfx,
      sprite,
      arrowGfx,
      ammoText,
      overlayGfx,
      overlayNumText,
      lastKey: '',
    };
  }

  private redrawCannonVisual(
    vis: CannonCardVisual,
    cannon: GridCannon,
    bw: number,
    bh: number,
    cellSize: number,
    isFree: boolean,
    isMergeReady: boolean,
    flashVal: number,
  ): void {
    const hw = bw * 0.5;
    const hh = bh * 0.5;
    const rad = Math.max(16, Math.round(Math.min(bw, bh) * 0.24));
    const lipH = Math.max(6, Math.round(cellSize * 0.08));
    const meta = COLOR_META[cannon.color];

    const bodyHex = cannon.mysteryHidden ? 0x8f5ce6 : meta.hex;
    const darkHex = cannon.mysteryHidden ? 0x5628a8 : meta.darkHex;

    const g = vis.bodyGfx;
    g.clear();

    // 1. Soft drop shadow underneath 3D block
    g.beginFill(0x401a30, isFree ? 0.26 : 0.16);
    g.drawRoundedRect(-hw, -hh + lipH + 4, bw, bh - 2, rad);
    g.endFill();

    // 2. Sculpted 3D darker bottom bezel lip
    g.beginFill(darkHex, 1);
    g.drawRoundedRect(-hw, -hh + lipH, bw, bh - lipH + 2, rad);
    g.endFill();

    // 3. Plump candy-resin glossy top face
    const rimColor = flashVal > 0 ? 0xffffff : isMergeReady ? 0xffe875 : isFree ? 0xffffff : 0xf4dce8;
    const rimW = flashVal > 0 ? 6 : isMergeReady ? 5 : isFree ? 3.5 : 2.2;
    g.lineStyle(rimW, rimColor, isFree || flashVal > 0 ? 0.98 : 0.65);
    g.beginFill(bodyHex, 1);
    g.drawRoundedRect(-hw, -hh, bw, bh - lipH, rad);
    g.endFill();

    // 4. Glossy top specular glaze crescent (makes blocks look like edible macaron resin toys!)
    g.lineStyle(0);
    g.beginFill(0xffffff, 0.34);
    g.drawRoundedRect(-hw + 8, -hh + 6, bw - 16, Math.max(14, (bh - lipH) * 0.28), Math.max(8, rad - 6));
    g.endFill();

    // 5. Mystery Gift Ribbon Cross OR Cute Cannon Sprite
    const ag = vis.arrowGfx;
    ag.clear();
    const og = vis.overlayGfx;
    og.clear();

    const isHoriz2 = cannon.length === 2 && (cannon.dir === 'left' || cannon.dir === 'right');
    const isVert2 = cannon.length === 2 && (cannon.dir === 'up' || cannon.dir === 'down');

    if (cannon.mysteryHidden) {
      vis.sprite.visible = false;
      vis.ammoText.visible = false;
      // Crisscross satin lilac-gold ribbons
      g.beginFill(0xffe07d, 0.86);
      g.drawRect(-6, -hh + 3, 12, bh - lipH - 6);
      g.drawRect(-hw + 3, -6 - lipH * 0.5, bw - 6, 12);
      g.endFill();
      // Crisp directional arrow tucked cleanly near exit edge + '?' offset opposite so they NEVER collide even on 7x7!
      this.drawDirectionalArrow(ag, cannon.dir, bw, bh - lipH, cellSize, isHoriz2, isVert2, true);
      const { dr, dc } = getDirDelta(cannon.dir);
      vis.overlayNumText.visible = true;
      vis.overlayNumText.text = '?';
      vis.overlayNumText.style.fontSize = Math.max(28, Math.round(cellSize * (cannon.length === 2 ? 0.42 : 0.36)));
      vis.overlayNumText.style.stroke = 0x451a80;
      vis.overlayNumText.position.set(
        cannon.length === 1 ? -dc * cellSize * 0.14 : 0,
        (cannon.length === 1 ? -dr * cellSize * 0.14 : 0) - lipH * 0.45,
      );
    } else {
      // Cute blaster sprite nestled cleanly inside the 3D resin block!
      const tex = getLoadedTexture(meta.blasterAsset);
      if (vis.sprite.texture !== tex) vis.sprite.texture = tex;
      vis.sprite.visible = true;
      const fitDim = Math.min(bw, bh - lipH) * (cannon.length === 2 ? 0.64 : 0.56);
      const nat = Math.max(1, tex.width, tex.height);
      vis.sprite.scale.set(fitDim / nat);

      if (isHoriz2) {
        const spX = cannon.dir === 'right' ? -bw * 0.24 : bw * 0.24;
        vis.sprite.position.set(spX, -lipH * 0.5);
      } else if (isVert2) {
        const spY = cannon.dir === 'down' ? -bh * 0.22 : bh * 0.16;
        vis.sprite.position.set(0, spY);
      } else {
        // 1-cell block: tuck sprite slightly opposite the directional arrow so arrow & ammo shine clearly!
        const { dr, dc } = getDirDelta(cannon.dir);
        vis.sprite.position.set(-dc * cellSize * 0.14, -dr * cellSize * 0.12 - lipH * 0.35);
      }

      // Huge unmistakable white vector directional arrow!
      this.drawDirectionalArrow(ag, cannon.dir, bw, bh - lipH, cellSize, isHoriz2, isVert2, false);

      // Oversized high-contrast ammo numeral badge
      const fontSize = Math.max(22, Math.round(cellSize * (cannon.length === 2 ? 0.34 : 0.30)));
      vis.ammoText.visible = true;
      vis.ammoText.text = `${cannon.ammo}`;
      vis.ammoText.style.fontSize = fontSize;
      vis.ammoText.style.stroke = darkHex;
      vis.ammoText.style.strokeThickness = Math.max(4.5, Math.round(fontSize * 0.22));
      if (isHoriz2) {
        vis.ammoText.position.set(0, -lipH * 0.5);
      } else if (isVert2) {
        vis.ammoText.position.set(0, -lipH * 0.3);
      } else {
        // Bottom-right corner of 1-cell block (or top-right if arrow is down)
        const ax = cannon.dir === 'right' ? -hw + cellSize * 0.26 : hw - cellSize * 0.24;
        const ay = cannon.dir === 'down' ? -hh + cellSize * 0.24 : hh - lipH - cellSize * 0.22;
        vis.ammoText.position.set(ax, ay);
      }

      vis.overlayNumText.visible = false;
    }

    // 6. ❄ Ice-Count Crystal Cube Overlay (`3 -> 2 -> 1`) — hide underlying ammo numeral while frozen for zero double-number clutter!
    if (cannon.iceCount > 0) {
      vis.ammoText.visible = false;
      og.lineStyle(4, 0xd8f8ff, 0.98);
      og.beginFill(0x88dcff, 0.64);
      og.drawRoundedRect(-hw - 1, -hh - 1, bw + 2, bh - lipH + 2, rad);
      og.endFill();
      // Diagonal crystalline facet streaks
      og.lineStyle(3, 0xffffff, 0.68);
      og.moveTo(-hw + 12, -hh + 24);
      og.lineTo(-hw + 34, -hh + 8);
      og.moveTo(hw - 36, hh - lipH - 8);
      og.lineTo(hw - 12, hh - lipH - 28);
      // Giant bold ice-countdown medallion dead-center
      const cr = Math.max(20, Math.round(cellSize * 0.25));
      og.lineStyle(3.5, 0xffffff, 1);
      og.beginFill(0x1378bf, 0.96);
      og.drawCircle(0, -lipH * 0.4, cr);
      og.endFill();

      vis.overlayNumText.visible = true;
      vis.overlayNumText.text = `${cannon.iceCount}`;
      vis.overlayNumText.style.fontSize = Math.max(26, Math.round(cellSize * 0.34));
      vis.overlayNumText.style.stroke = 0x09355c;
      vis.overlayNumText.position.set(0, -lipH * 0.4);
    } else if (cannon.padlocked) {
      // 7. 🔒 Crossed Golden Chains + Crisp Vector Golden Padlock — hide ammo numeral behind lock for pristine silhouette!
      vis.ammoText.visible = false;
      og.lineStyle(8, 0x6e3100, 0.95);
      og.moveTo(-hw + 10, -hh + 10);
      og.lineTo(hw - 10, hh - lipH - 10);
      og.moveTo(hw - 10, -hh + 10);
      og.lineTo(-hw + 10, hh - lipH - 10);
      og.lineStyle(4.5, 0xffe26a, 1);
      og.moveTo(-hw + 10, -hh + 10);
      og.lineTo(hw - 10, hh - lipH - 10);
      og.moveTo(hw - 10, -hh + 10);
      og.lineTo(-hw + 10, hh - lipH - 10);

      // Vector golden padlock centered on block
      const py = -lipH * 0.35;
      // Shackle arch
      og.lineStyle(6, 0x6e3100, 1);
      og.arc(0, py - 10, 13, Math.PI, 0);
      og.lineStyle(3.5, 0xfff099, 1);
      og.arc(0, py - 10, 13, Math.PI, 0);
      // Lock body
      og.lineStyle(3.5, 0x6e3100, 1);
      og.beginFill(0xffca2c, 1);
      og.drawRoundedRect(-18, py - 8, 36, 30, 8);
      og.endFill();
      // Keyhole
      og.lineStyle(0);
      og.beginFill(0x5c2400, 1);
      og.drawCircle(0, py + 4, 4.5);
      og.drawRect(-2.5, py + 5, 5, 9);
      og.endFill();
    }

    // 8. Blocker flash ring when another cannon bumps into us!
    if (flashVal > 0) {
      og.lineStyle(6, 0xffffff, Math.min(1, flashVal * 2.5));
      og.drawRoundedRect(-hw - 3, -hh - 3, bw + 6, bh - lipH + 6, rad + 2);
    }
  }

  private drawDirectionalArrow(
    g: PIXI.Graphics,
    dir: GridDir,
    bw: number,
    faceH: number,
    cellSize: number,
    isHoriz2: boolean,
    isVert2: boolean,
    compactCorner: boolean,
  ): void {
    const s = Math.max(11, Math.round(cellSize * (compactCorner ? 0.13 : 0.185)));
    let ax = 0;
    let ay = -faceH * 0.04;
    if (isHoriz2) {
      ax = dir === 'right' ? bw * 0.30 : -bw * 0.30;
    } else if (isVert2) {
      ay = dir === 'down' ? faceH * 0.26 : -faceH * 0.28;
    } else {
      const { dr, dc } = getDirDelta(dir);
      ax = dc * cellSize * (compactCorner ? 0.31 : 0.21);
      ay = dr * cellSize * (compactCorner ? 0.29 : 0.19) - 2;
    }

    const angle = dir === 'right' ? 0 : dir === 'down' ? Math.PI * 0.5 : dir === 'left' ? Math.PI : -Math.PI * 0.5;
    const cos = Math.cos(angle);
    const sin = Math.sin(angle);
    const pt = (lx: number, ly: number) => ({ x: ax + lx * cos - ly * sin, y: ay + lx * sin + ly * cos });

    // Chunky high-contrast vector arrow with dark outline for instant readability!
    const poly = [
      pt(s * 1.05, 0),
      pt(-s * 0.12, -s * 0.92),
      pt(-s * 0.12, -s * 0.38),
      pt(-s * 0.98, -s * 0.38),
      pt(-s * 0.98, s * 0.38),
      pt(-s * 0.12, s * 0.38),
      pt(-s * 0.12, s * 0.92),
    ];

    g.lineStyle(3.5, 0x3b1224, 0.72);
    g.beginFill(0xffffff, 0.98);
    g.moveTo(poly[0].x, poly[0].y);
    for (let i = 1; i < poly.length; i++) g.lineTo(poly[i].x, poly[i].y);
    g.closePath();
    g.endFill();
  }

  /** Render glowing Pixel-Flow style Energy Link Rods bridging linked twin cannons! */
  private renderEnergyLinks(m: GridMetrics): void {
    const g = this.linkLayer;
    g.clear();
    const drawnPairs = new Set<string>();
    const pulse = 0.5 + 0.5 * Math.sin(this.animTime * 7);

    for (const c of this.sim.gridCannons) {
      if (c.linkedId === null) continue;
      const partner = this.sim.gridCannons.find((x) => x.id === c.linkedId);
      if (!partner) continue;
      const key = c.id < partner.id ? `${c.id}:${partner.id}` : `${partner.id}:${c.id}`;
      if (drawnPairs.has(key)) continue;
      drawnPairs.add(key);

      const bA = this.getCannonBox(c.row, c.col, c.dir, c.length, m);
      const bB = this.getCannonBox(partner.row, partner.col, partner.dir, partner.length, m);

      // Outer luminous cyan-violet plasma aura
      g.lineStyle({ width: 18 + pulse * 4, color: 0x3df2ff, alpha: 0.42, cap: PIXI.LINE_CAP.ROUND });
      g.moveTo(bA.cx, bA.cy);
      g.lineTo(bB.cx, bB.cy);

      // Solid metallic-gold core rod
      g.lineStyle({ width: 10, color: 0xffe46b, alpha: 0.98, cap: PIXI.LINE_CAP.ROUND });
      g.moveTo(bA.cx, bA.cy);
      g.lineTo(bB.cx, bB.cy);

      // Pure white electric filament center
      g.lineStyle({ width: 4, color: 0xffffff, alpha: 0.98, cap: PIXI.LINE_CAP.ROUND });
      g.moveTo(bA.cx, bA.cy);
      g.lineTo(bB.cx, bB.cy);

      // Glowing terminal sockets at each twin center
      g.lineStyle(3, 0x107699, 0.95);
      g.beginFill(0xfff6b8, 1);
      g.drawCircle(bA.cx, bA.cy, 10 + pulse * 2);
      g.drawCircle(bB.cx, bB.cy, 10 + pulse * 2);
      g.endFill();
    }
  }

  /** L1 zero-modal animated cartoon white finger guiding first 3 taps into a 3-in-1 Pink Crown Merge! */
  private renderFingerHint(m: GridMetrics): void {
    if (
      this.sim.phase !== 'playing' ||
      this.sim.levelSpec.id !== 1 ||
      this.l1TapsDone >= 3
    ) {
      this.fingerWrap.visible = false;
      return;
    }
    const target = this.sim.gridCannons.find(
      (c) => c.row === 0 && c.color === 'pink' && this.sim.canDeployGridCannon(c.id).ok,
    );
    if (!target) {
      this.fingerWrap.visible = false;
      return;
    }
    const box = this.getCannonBox(target.row, target.col, target.dir, target.length, m);
    const bob = Math.sin(this.animTime * 7.5) * 10;
    const tapScale = 1 - Math.max(0, Math.sin(this.animTime * 7.5)) * 0.1;
    this.fingerWrap.visible = true;
    this.fingerWrap.position.set(box.cx + 32, box.cy + 52 + bob);
    this.fingerWrap.scale.set(tapScale);
  }

  private renderTransientFx(dt: number): void {
    const aliveSlides: SlidingCannonFx[] = [];
    for (const fx of this.slidingFx) {
      fx.elapsed += dt;
      if (fx.elapsed >= fx.duration) {
        this.slideLayer.removeChild(fx.root);
        fx.root.destroy({ children: true });
        continue;
      }
      const t = fx.elapsed / fx.duration;
      // Smooth 2-stage Quadratic Bezier: shoot out along arrow -> arc cleanly into dock slot!
      const u = 1 - t;
      const x = u * u * fx.fromX + 2 * u * t * fx.midX + t * t * fx.toX;
      const y = u * u * fx.fromY + 2 * u * t * fx.midY + t * t * fx.toY;
      fx.root.position.set(x, y);
      fx.root.scale.set(1 - t * 0.32);
      fx.root.alpha = 1 - Math.max(0, (t - 0.72) / 0.28);
      aliveSlides.push(fx);
    }
    this.slidingFx = aliveSlides;

    const aliveKeys: FlyingKeyFx[] = [];
    for (const fk of this.flyingKeys) {
      fk.elapsed += dt;
      if (fk.elapsed >= fk.duration) {
        this.slideLayer.removeChild(fk.gfx);
        fk.gfx.destroy();
        continue;
      }
      const t = fk.elapsed / fk.duration;
      const ease = t * t * (3 - 2 * t);
      const arc = Math.sin(t * Math.PI) * -140;
      fk.gfx.position.set(
        fk.fromX + (fk.toX - fk.fromX) * ease,
        fk.fromY + (fk.toY - fk.fromY) * ease + arc,
      );
      fk.gfx.rotation = Math.sin(t * Math.PI * 3) * 0.35 + t * Math.PI * 2;
      const sc = 1.2 + Math.sin(t * Math.PI) * 0.45;
      fk.gfx.scale.set(sc);
      aliveKeys.push(fk);
    }
    this.flyingKeys = aliveKeys;
  }

  /** Helper: detect whether a point in stage coords hits any GridCannon (for tests/QA). */
  getFirstUnblockedCenter(): { id: number; x: number; y: number } | null {
    if (!this.sim.isGridMode) return null;
    const m = getGridMetrics(this.sim.gridRows, this.sim.gridCols);
    const free = this.sim.gridCannons.find((c) => this.sim.canDeployGridCannon(c.id).ok);
    if (!free) return null;
    const box = this.getCannonBox(free.row, free.col, free.dir, free.length, m);
    return { id: free.id, x: box.cx, y: box.cy };
  }

  /** Exposed helper for checking cell occupancy. */
  getOccupiedCellCount(): number {
    let n = this.sim.gridGarages.length;
    for (const c of this.sim.gridCannons) n += getSpecCells(c).length;
    return n;
  }
}
