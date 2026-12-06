import type { SplineSample, TrackLayoutId, TrackTopology, Vec2 } from './types';

/**
 * 6 Compact, Lush Upper-Arena Patisserie Track Topologies (x: 130..950, y: 196..706).
 * Perfectly proportioned for the Golden 3-Zone Battle Screen:
 * - Zone 1 Top Bar: y = 26..116
 * - Zone 2 Upper Battle Arena: y = 132..776 (this spline region!)
 * - Zone 3 Middle Pure-Graphic Firing Dock (VIP + 4 Main + 2 Expandable +): y = 788..928 (center y = 856)
 * - Zone 4 Lower 2D Arrow-Unblocking Cannon Grid: y = 950..1702
 * - Zone 5 Bottom 3-Booster Dock: y = 1738..1870
 */
export const CREAM_TRAY_WAYPOINTS: readonly Vec2[] = [
  { x: 152, y: 222 },
  { x: 470, y: 214 },
  { x: 842, y: 224 },
  { x: 926, y: 298 },
  { x: 874, y: 382 },
  { x: 540, y: 404 },
  { x: 204, y: 422 },
  { x: 146, y: 506 },
  { x: 210, y: 598 },
  { x: 528, y: 626 },
  { x: 830, y: 652 },
  { x: 882, y: 694 },
] as const;

export const TIGHT_SPIRAL_WAYPOINTS: readonly Vec2[] = [
  { x: 162, y: 226 },
  { x: 540, y: 212 },
  { x: 904, y: 234 },
  { x: 920, y: 454 },
  { x: 882, y: 668 },
  { x: 540, y: 696 },
  { x: 194, y: 662 },
  { x: 160, y: 454 },
  { x: 248, y: 326 },
  { x: 540, y: 318 },
  { x: 778, y: 356 },
  { x: 760, y: 552 },
  { x: 540, y: 576 },
  { x: 354, y: 492 },
  { x: 432, y: 422 },
  { x: 546, y: 446 },
] as const;

export const HEART_LOOP_WAYPOINTS: readonly Vec2[] = [
  { x: 536, y: 306 },
  { x: 386, y: 214 },
  { x: 202, y: 256 },
  { x: 168, y: 420 },
  { x: 326, y: 594 },
  { x: 540, y: 694 },
  { x: 746, y: 590 },
  { x: 906, y: 416 },
  { x: 874, y: 250 },
  { x: 692, y: 216 },
  { x: 562, y: 354 },
  { x: 642, y: 514 },
  { x: 868, y: 682 },
] as const;

export const TWIN_SERPENT_WAYPOINTS: readonly Vec2[] = [
  { x: 158, y: 216 },
  { x: 882, y: 222 },
  { x: 916, y: 316 },
  { x: 204, y: 344 },
  { x: 166, y: 444 },
  { x: 884, y: 472 },
  { x: 912, y: 570 },
  { x: 226, y: 604 },
  { x: 294, y: 688 },
  { x: 872, y: 692 },
] as const;

export const FIGURE_EIGHT_WAYPOINTS: readonly Vec2[] = [
  { x: 184, y: 286 },
  { x: 396, y: 212 },
  { x: 794, y: 224 },
  { x: 904, y: 328 },
  { x: 726, y: 424 },
  { x: 536, y: 454 },
  { x: 286, y: 512 },
  { x: 218, y: 626 },
  { x: 456, y: 692 },
  { x: 734, y: 632 },
  { x: 836, y: 504 },
  { x: 626, y: 432 },
  { x: 688, y: 566 },
  { x: 876, y: 688 },
] as const;

export const STAR_FIESTA_WAYPOINTS: readonly Vec2[] = [
  { x: 164, y: 238 },
  { x: 540, y: 212 },
  { x: 908, y: 250 },
  { x: 896, y: 414 },
  { x: 540, y: 374 },
  { x: 196, y: 418 },
  { x: 210, y: 586 },
  { x: 548, y: 548 },
  { x: 884, y: 598 },
  { x: 868, y: 692 },
] as const;

export const KITTEN_GOAL_POS: Vec2 = { x: 882, y: 694 };

/** Middle Pure-Graphic Firing Dock — Leftmost Gold VIP Hold Bay (zero prose!). */
export const HOLD_DISH_POS: Vec2 = { x: 122, y: 856 };

/** Middle Firing Dock Y & Horizontal Slot Centers (Slots 0..3 = Free Main Bays; Slots 4..5 = Expandable + Bays!). */
export const DOCK_Y = 856;
export const DOCK_SLOT_XS: readonly number[] = [274, 406, 538, 670, 802, 934] as const;

/** Lower 2D Arrow-Unblocking Cannon Grid Tray Bounds inside 1080x1920 stage. */
export const GRID_BOARD_RECT = {
  x: 52,
  y: 950,
  w: 976,
  h: 752,
} as const;

export interface GridMetrics {
  rows: number;
  cols: number;
  cellSize: number;
  originX: number;
  originY: number;
  boardW: number;
  boardH: number;
}

export function getGridMetrics(rows: number, cols: number): GridMetrics {
  const padX = 38;
  const padY = 36;
  const maxW = GRID_BOARD_RECT.w - padX * 2;
  const maxH = GRID_BOARD_RECT.h - padY * 2;
  const cellSize = Math.floor(Math.min(162, maxW / Math.max(1, cols), maxH / Math.max(1, rows)));
  const boardW = cellSize * cols;
  const boardH = cellSize * rows;
  const originX = Math.round(GRID_BOARD_RECT.x + (GRID_BOARD_RECT.w - boardW) * 0.5);
  const originY = Math.round(GRID_BOARD_RECT.y + (GRID_BOARD_RECT.h - boardH) * 0.5);
  return { rows, cols, cellSize, originX, originY, boardW, boardH };
}

export function getGridCellCenter(row: number, col: number, metrics: GridMetrics): Vec2 {
  return {
    x: metrics.originX + (col + 0.5) * metrics.cellSize,
    y: metrics.originY + (row + 0.5) * metrics.cellSize,
  };
}

export const TRACK_TOPOLOGIES: Record<TrackLayoutId, TrackTopology> = {
  classic_s_tray: {
    id: 'classic_s_tray',
    name: '经典奶油S弯',
    paths: [CREAM_TRAY_WAYPOINTS],
    goal: { x: 882, y: 694 },
  },
  tight_spiral: {
    id: 'tight_spiral',
    name: '马卡龙漩涡螺旋',
    paths: [TIGHT_SPIRAL_WAYPOINTS],
    goal: { x: 546, y: 446 },
  },
  heart_loop: {
    id: 'heart_loop',
    name: '草莓爱心隧道',
    paths: [HEART_LOOP_WAYPOINTS],
    goal: { x: 868, y: 682 },
    tunnelZones: [[0.34, 0.45]],
  },
  twin_serpent: {
    id: 'twin_serpent',
    name: '三折闪电道',
    paths: [TWIN_SERPENT_WAYPOINTS],
    goal: { x: 872, y: 692 },
  },
  figure_eight: {
    id: 'figure_eight',
    name: '焦糖8字立交桥',
    paths: [FIGURE_EIGHT_WAYPOINTS],
    goal: { x: 876, y: 688 },
    tunnelZones: [[0.36, 0.46]],
  },
  star_fiesta: {
    id: 'star_fiesta',
    name: '彩虹宽弧狂欢道',
    paths: [STAR_FIESTA_WAYPOINTS],
    goal: { x: 868, y: 692 },
  },
};

export function getTrackTopology(id: TrackLayoutId = 'classic_s_tray'): TrackTopology {
  return TRACK_TOPOLOGIES[id] ?? TRACK_TOPOLOGIES.classic_s_tray;
}

export const DEFAULT_TOPOLOGY: TrackTopology = TRACK_TOPOLOGIES.classic_s_tray;

/**
 * Dense arc-length parameterized Catmull-Rom spline.
 * Pure math, zero rendering dependencies.
 */
export class TrackSpline {
  readonly samples: SplineSample[] = [];
  readonly totalLength: number;

  constructor(waypoints: readonly Vec2[] = CREAM_TRAY_WAYPOINTS, stepsPerSeg = 28) {
    const pts = waypoints.length >= 2 ? waypoints : [{ x: 0, y: 0 }, { x: 100, y: 0 }];
    const raw: Vec2[] = [];

    for (let i = 0; i < pts.length - 1; i++) {
      const p0 = pts[Math.max(0, i - 1)];
      const p1 = pts[i];
      const p2 = pts[i + 1];
      const p3 = pts[Math.min(pts.length - 1, i + 2)];

      for (let s = 0; s < stepsPerSeg; s++) {
        const t = s / stepsPerSeg;
        raw.push(catmullRom(p0, p1, p2, p3, t));
      }
    }
    raw.push(pts[pts.length - 1]);

    let acc = 0;
    for (let i = 0; i < raw.length; i++) {
      const cur = raw[i];
      if (i > 0) {
        const prev = raw[i - 1];
        acc += Math.hypot(cur.x - prev.x, cur.y - prev.y);
      }
      const next = raw[Math.min(raw.length - 1, i + 1)];
      const prev = raw[Math.max(0, i - 1)];
      const angle = Math.atan2(next.y - prev.y, next.x - prev.x);
      this.samples.push({ x: cur.x, y: cur.y, angle, dist: acc });
    }
    this.totalLength = acc;
  }

  sampleAt(dist: number): SplineSample {
    const list = this.samples;
    if (dist <= 0) return list[0];
    if (dist >= this.totalLength) return list[list.length - 1];

    let lo = 0;
    let hi = list.length - 1;
    while (lo + 1 < hi) {
      const mid = (lo + hi) >> 1;
      if (list[mid].dist <= dist) lo = mid;
      else hi = mid;
    }

    const a = list[lo];
    const b = list[hi];
    const span = b.dist - a.dist;
    const t = span > 1e-6 ? (dist - a.dist) / span : 0;
    return {
      x: a.x + (b.x - a.x) * t,
      y: a.y + (b.y - a.y) * t,
      angle: lerpAngle(a.angle, b.angle, t),
      dist,
    };
  }
}

function catmullRom(p0: Vec2, p1: Vec2, p2: Vec2, p3: Vec2, t: number): Vec2 {
  const t2 = t * t;
  const t3 = t2 * t;
  return {
    x:
      0.5 *
      (2 * p1.x +
        (-p0.x + p2.x) * t +
        (2 * p0.x - 5 * p1.x + 4 * p2.x - p3.x) * t2 +
        (-p0.x + 3 * p1.x - 3 * p2.x + p3.x) * t3),
    y:
      0.5 *
      (2 * p1.y +
        (-p0.y + p2.y) * t +
        (2 * p0.y - 5 * p1.y + 4 * p2.y - p3.y) * t2 +
        (-p0.y + 3 * p1.y - 3 * p2.y + p3.y) * t3),
  };
}

function lerpAngle(a: number, b: number, t: number): number {
  let diff = b - a;
  while (diff > Math.PI) diff -= Math.PI * 2;
  while (diff < -Math.PI) diff += Math.PI * 2;
  return a + diff * t;
}

/** Middle Firing Dock slot centers in 1080x1920 stage coordinates (Slots 0..5 right of VIP bay). */
export function getShelfSlotPosition(slotIndex: number, _maxSlots = 6): Vec2 {
  const idx = Math.max(0, Math.min(DOCK_SLOT_XS.length - 1, slotIndex));
  return { x: DOCK_SLOT_XS[idx], y: DOCK_Y };
}

/** Legacy column helper retained for compatibility with existing daily-challenge tests & VFX fallback. */
export function getQueuePosition(col: number, depth: number, columnCount: 3 | 4 = 3): Vec2 {
  const colCenters = columnCount === 4 ? [196, 425, 655, 884] : [245, 540, 835];
  const rowY = [1120, 1240, 1360];
  return {
    x: colCenters[Math.max(0, Math.min(colCenters.length - 1, col))],
    y: rowY[Math.max(0, Math.min(2, depth))],
  };
}
