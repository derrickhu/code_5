import { getLevelSpec } from '../balance/chapters';
import { computeWorkshopBuffs } from '../balance/workshop';
import { findGridBlocker, getDirDelta, getSpecCells, resolveWaveItemHp } from './gridBuilder';
import { getShelfSlotPosition, getTrackTopology, TrackSpline } from './spline';
import type {
  ActiveBlaster,
  BoosterType,
  BubbleShot,
  GamePhase,
  GridCannon,
  GridGarage,
  LevelRemoteOverride,
  LevelSpec,
  PetColor,
  QueueBlaster,
  SimEvent,
  SquishyNode,
  TrackTopology,
  WorkshopBuffs,
} from './types';

export interface SimConfig {
  baseSlots: number;
  maxBonusSlots: number;
  lv1FireInterval: number;
  lv2FireInterval: number;
  lv3FireInterval: number;
  shotDuration: number;
}

export const DEFAULT_SIM_CONFIG: SimConfig = {
  baseSlots: 4,
  maxBonusSlots: 6,
  // Juicy, readable shot cadence for rich 40s-155s multi-wave puzzle battles
  // Strict 1:1 conservation: Lv.2 Crown & Lv.3 Unicorn reward merges with blistering 2.3x / 3.4x rapid-fire + 2 freed slots!
  lv1FireInterval: 0.64,
  lv2FireInterval: 0.28,
  lv3FireInterval: 0.19,
  shotDuration: 0.18,
};

export interface StartLevelOptions {
  buffs?: WorkshopBuffs;
  consecutiveFails?: number;
  remoteOverride?: LevelRemoteOverride;
}

/**
 * Pure deterministic simulation of 《奶油泡泡屋》 (code_5) Full Edition.
 * Supports all 5 Decision-Pressure Engines:
 * 1) 4/6/9 ammo differentiation & slot occupancy math
 * 2) 3/4-column wave-sectioned queue excavation & Sugar Mystery Box (?)
 * 3) Ribbon Twin-Blasters (+2 bonus ammo each, requires >=2 slots)
 * 4) 2-HP Ice Sugar Shells & Rainbow Charge Pets (+3 ammo refill)
 * 5) Cream Frost-Sealed 5th Slot (unseals on 6 pops or instant shatter on ANY 3-to-1 Merge!)
 * 6) 5th Color Purple Taro Cat & Color-Switching Crystal Boss (every 4 hits)
 * 7) Invisible 2-fail pity blessing & remote hotfix LevelRemoteOverride
 */
export class GameSim {
  spline: TrackSpline;
  topology: TrackTopology = getTrackTopology('classic_s_tray');
  readonly config: SimConfig;

  phase: GamePhase = 'title';
  levelSpec: LevelSpec = getLevelSpec(1);
  buffs: WorkshopBuffs = computeWorkshopBuffs(1, 1);
  elapsed = 0;

  maxSlots = 4;
  /** Index of the frost-sealed slot (4 when active on Frost Boss levels, -1 when melted/none). */
  frostSealedSlot = -1;
  frostMeltGoal = 16;
  pityActive = false;
  effectiveSpeed = 40;

  nodes: SquishyNode[] = [];
  totalNodesInLevel = 0;
  poppedCount = 0;
  /** Exact total HP units in level (=== total bottom cannon ammo on ALL 30 levels; === totalNodesInLevel on all non-boss levels!) */
  totalUnitsInLevel = 0;
  poppedUnits = 0;
  /** Temporary hyper-fire overdrive timer (sec) triggered by popping Rainbow Star pets (strict 1:1 conservation, zero phantom ammo!) */
  overdriveTimer = 0;
  /** Temporary track freeze-slowdown timer (sec) triggered by defusing Ticking Bombs! */
  bombSlowTimer = 0;

  slots: Array<ActiveBlaster | null> = [null, null, null, null];
  /** Leftmost Gold VIP Hold Bay: tap any firing cannon to stash/swap, or VIP Airlift any blocked grid cannon straight in! */
  holdSlot: ActiveBlaster | null = null;
  /** Optional player-selected priority target on the track (Tap-to-Focus). */
  focusTargetId: number | null = null;
  holdMovesThisLevel = 0;
  /** v2.0.0 Primary Mode: 2D Arrow-Unblocking Cannon Grid */
  gridRows = 0;
  gridCols = 0;
  gridCannons: GridCannon[] = [];
  gridGarages: GridGarage[] = [];
  /** Legacy vertical queue columns (retained for fallback / compatibility) */
  columns: QueueBlaster[][] = [[], [], []];
  shots: BubbleShot[] = [];

  score = 0;
  combo = 0;
  comboTimer = 0;
  maxCombo = 0;
  mergesThisLevel = 0;

  bonusSlotUnlocked = false;
  revivesUsed = 0;

  dangerRatio = 0;
  maxDangerRatio = 0;
  lastWinStars = 3;
  slotJamActive = false;
  private slotJamTimer = 0;
  private dangerAlerted = false;
  hitStopTimer = 0;
  private rollbackAccum = 0;
  private rollbackEventCd = 0;

  private nextId = 1;
  private eventQueue: SimEvent[] = [];

  constructor(spline?: TrackSpline, config: Partial<SimConfig> = {}) {
    this.spline = spline ?? new TrackSpline();
    this.config = { ...DEFAULT_SIM_CONFIG, ...config };
  }

  startLevel(levelId: number, opts: StartLevelOptions = {}): void {
    this.startCustomLevel(getLevelSpec(levelId), opts);
  }

  startCustomLevel(spec: LevelSpec, opts: StartLevelOptions = {}): void {
    this.levelSpec = spec;
    this.topology = getTrackTopology(spec.trackId ?? 'classic_s_tray');
    this.spline = new TrackSpline(this.topology.paths[0]);
    const levelId = spec.id;
    this.buffs = opts.buffs ?? computeWorkshopBuffs(1, 1);
    const fails = opts.consecutiveFails ?? 0;
    this.pityActive = fails >= 2 && levelId >= 4 && levelId <= 30;
    this.rollbackAccum = 0;
    this.rollbackEventCd = 0;

    const ov = opts.remoteOverride;
    // Normalize speed against upper-arena track arc length (baseline classic_s_tray = 2120px)
    const trackLenScale = Math.max(0.85, Math.min(1.65, this.spline.totalLength / 2120));
    const speedMul = (ov?.speedMul ?? 1.0) * (this.pityActive ? 0.90 : 1.0) * trackLenScale;
    this.effectiveSpeed = Math.round(this.levelSpec.baseSpeed * speedMul * 10) / 10;

    this.phase = 'playing';
    this.elapsed = 0;
    const frozenCount = ov?.frozenSlots !== undefined ? ov.frozenSlots : this.levelSpec.frozenSlots;
    // Pure-Graphic Middle Dock:
    // - Always opens 4 free active firing slots (0..3) + Gold VIP Hold bay on left!
    // - On Frost Hard/Boss levels, slot 4 appears as a Frosted Crystal bay (shattered FREE on any 3-in-1 merge or Expand Hammer -> 5th slot!).
    // - Slots 4 & 5 otherwise appear as translucent emerald `+` Expandable Bays (expandable 4 -> 5 -> 6!).
    this.maxSlots = frozenCount > 0 ? 5 : this.config.baseSlots;
    this.frostSealedSlot = frozenCount > 0 ? 4 : -1;
    this.bonusSlotUnlocked = false;
    this.revivesUsed = 0;
    this.slots = new Array<ActiveBlaster | null>(this.maxSlots).fill(null);
    this.holdSlot = null;
    this.focusTargetId = null;
    this.holdMovesThisLevel = 0;
    this.shots = [];
    this.score = 0;
    this.combo = 0;
    this.comboTimer = 0;
    this.maxCombo = 0;
    this.mergesThisLevel = 0;
    this.dangerRatio = 0;
    this.maxDangerRatio = 0;
    this.lastWinStars = 3;
    this.slotJamActive = false;
    this.slotJamTimer = 0;
    this.dangerAlerted = false;
    this.hitStopTimer = 0;
    this.overdriveTimer = 0;
    this.bombSlowTimer = 0;
    this.eventQueue = [];

    const baseMelt = levelId >= 8 ? 26 : 20;
    this.frostMeltGoal = this.pityActive ? Math.max(12, baseMelt - 8) : baseMelt;

    if (this.pityActive) {
      this.eventQueue.push({ type: 'pity_blessing', levelId });
    }

    const spacing = this.levelSpec.nodeSpacing;
    // First-Frame Visual Threat Density Contract (game-level-design):
    // Start with a lush, lively snake filling 48%-56% of the track (capped at 1360px / ~18 pets so Act-1 vanguard color stays clean!)
    const startFrac =
      levelId === 1
        ? 0.48
        : this.levelSpec.role === 'boss' || this.levelSpec.role === 'pressure'
          ? 0.56
          : 0.52;
    const leadStart = Math.round(this.spline.totalLength * startFrac);
    this.nodes = this.levelSpec.wave.map((item, idx) => {
      const dist = leadStart - idx * spacing;
      const mods = item.modifiers ? [...item.modifiers] : [];
      const maxHp = resolveWaveItemHp(item);
      const bombT = mods.includes('bomb_timer') ? (item.bombTimer ?? 11) : undefined;
      return {
        id: this.nextId++,
        color: item.color,
        isBoss: Boolean(item.isBoss),
        modifiers: mods,
        hp: maxHp,
        maxHp,
        bossHitsTaken: 0,
        bossEnraged: false,
        bombTimer: bombT,
        bombMaxTimer: bombT,
        dist,
        visualDist: dist,
        hitFlash: 0,
        squashAmp: 0,
        squashPhase: idx * 0.7,
        blinkSeed: ((idx * 17) % 100) / 100,
      };
    });
    this.totalNodesInLevel = this.nodes.length;
    this.totalUnitsInLevel = this.nodes.reduce((sum, n) => sum + n.maxHp, 0);
    this.poppedCount = 0;
    this.poppedUnits = 0;

    // Initialize v2.0.0 2D Arrow-Unblocking Cannon Grid when `spec.gridPuzzle` is provided!
    if (spec.gridPuzzle) {
      this.gridRows = spec.gridPuzzle.rows;
      this.gridCols = spec.gridPuzzle.cols;
      const idBySpecIdx = new Map<number, number>();
      this.gridCannons = spec.gridPuzzle.cannons.map((cs, idx) => {
        const id = this.nextId++;
        idBySpecIdx.set(idx, id);
        return {
          id,
          color: cs.color,
          ammo: cs.ammo,
          row: cs.row,
          col: cs.col,
          dir: cs.dir,
          length: cs.length,
          mysteryHidden: Boolean(cs.mysteryHidden),
          iceCount: cs.iceCount ?? 0,
          linkedId: null,
          padlocked: Boolean(cs.padlocked),
          bumpAnim: 0,
          spawnAnim: 0,
        };
      });
      spec.gridPuzzle.cannons.forEach((cs, idx) => {
        if (cs.linkedSpecIndex !== undefined) {
          const partnerId = idBySpecIdx.get(cs.linkedSpecIndex);
          if (partnerId !== undefined) this.gridCannons[idx].linkedId = partnerId;
        }
      });
      this.gridGarages = (spec.gridPuzzle.garages ?? []).map((gs) => ({
        id: this.nextId++,
        row: gs.row,
        col: gs.col,
        dir: gs.dir,
        queue: gs.queue.map((q) => ({ color: q.color, ammo: q.ammo })),
        pulseAnim: 0,
      }));
      this.columns = [];
    } else {
      this.gridRows = 0;
      this.gridCols = 0;
      this.gridCannons = [];
      this.gridGarages = [];
      this.columns = this.levelSpec.columns.map((colSpec) =>
        colSpec.map((q, depth) => ({
          id: this.nextId++,
          color: q.color,
          ammo: q.ammo ?? 6,
          trait: q.padlocked
            ? 'padlocked'
            : (q.unlockAfterDeploys ?? 0) > 0
              ? 'counter_lock'
              : q.ribbonLinkedNext
                ? 'ribbon_pair'
                : q.mystery
                  ? 'mystery'
                  : 'normal',
          mysteryHidden: depth > 0 && Boolean(q.mystery) && !q.padlocked && !(q.unlockAfterDeploys && q.unlockAfterDeploys > 0),
          ribbonLinkedNext: Boolean(q.ribbonLinkedNext),
          padlocked: Boolean(q.padlocked),
          unlockAfterDeploys: q.unlockAfterDeploys && q.unlockAfterDeploys > 0 ? q.unlockAfterDeploys : 0,
        })),
      );
    }
    this.ensureLocksNeverDeadlock();
  }

  get isGridMode(): boolean {
    return this.gridRows > 0 && this.gridCols > 0;
  }

  getGridBlocker(cannonId: number): number | null {
    const cannon = this.gridCannons.find((c) => c.id === cannonId);
    if (!cannon) return -1;
    return findGridBlocker(cannon, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols);
  }

  canDeployGridCannon(cannonId: number): {
    ok: boolean;
    reason?: 'blocked' | 'ice' | 'padlock' | 'slots_full';
    blockerId?: number | null;
  } {
    if (this.phase !== 'playing') return { ok: false, reason: 'blocked' };
    const cannon = this.gridCannons.find((c) => c.id === cannonId);
    if (!cannon) return { ok: false, reason: 'blocked' };
    if (cannon.padlocked) return { ok: false, reason: 'padlock' };
    if (cannon.iceCount > 0) return { ok: false, reason: 'ice' };

    const free = this.getFreeSlotIndices();

    // Glowing Energy Linked Twin Pair (deploys BOTH together!)
    if (cannon.linkedId !== null) {
      const partner = this.gridCannons.find((c) => c.id === cannon.linkedId);
      if (partner) {
        if (partner.padlocked) return { ok: false, reason: 'padlock' };
        if (partner.iceCount > 0) return { ok: false, reason: 'ice' };
        const bA = findGridBlocker(cannon, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols);
        const bB = findGridBlocker(partner, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols);
        const aClear = bA === null || bA === partner.id;
        const bClear = bB === null || bB === cannon.id;
        const atLeastOneFree = bA === null || bB === null;
        if (!aClear || !bClear || !atLeastOneFree) {
          return { ok: false, reason: 'blocked', blockerId: bA !== null && bA !== partner.id ? bA : bB };
        }
        const canFit =
          free.length >= 2 ||
          (free.length >= 1 && (this.countShelfLv1(cannon.color) >= 2 || this.countShelfLv1(partner.color) >= 2));
        return canFit ? { ok: true } : { ok: false, reason: 'slots_full' };
      }
    }

    const blocker = findGridBlocker(cannon, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols);
    if (blocker !== null) return { ok: false, reason: 'blocked', blockerId: blocker };

    if (free.length >= 1 || this.countShelfLv1(cannon.color) >= 2) {
      return { ok: true };
    }
    return { ok: false, reason: 'slots_full' };
  }

  /**
   * Tap a cannon on the 2D Arrow-Unblocking Grid to slide it out along its arrow into the middle firing dock!
   * When `forceToVip` is true (VIP Airlift booster), ignores ALL blockers/ice/padlocks and airlifts directly into VIP!
   */
  deployGridCannon(cannonId: number, forceToVip = false): boolean {
    if (this.phase !== 'playing') return false;
    const cannon = this.gridCannons.find((c) => c.id === cannonId);
    if (!cannon) return false;

    if (forceToVip) {
      // Break any partner link cleanly before airlifting
      if (cannon.linkedId !== null) {
        const partner = this.gridCannons.find((c) => c.id === cannon.linkedId);
        if (partner) partner.linkedId = null;
        cannon.linkedId = null;
      }
      const vacatedCells = getSpecCells(cannon);
      this.gridCannons = this.gridCannons.filter((c) => c.id !== cannon.id);
      cannon.mysteryHidden = false;
      cannon.iceCount = 0;
      cannon.padlocked = false;

      let targetSlot = -1;
      let toVip = false;
      if (!this.holdSlot) {
        this.holdSlot = {
          id: cannon.id,
          slotIndex: -1,
          color: cannon.color,
          level: 1,
          ammo: cannon.ammo,
          maxAmmo: cannon.ammo,
          fireCooldown: 0.06,
          recoil: 0,
          popIn: 1.0,
          aimAngle: 0,
        };
        toVip = true;
      } else {
        const placed = this.placeOrRescueMerge(
          { id: cannon.id, color: cannon.color, ammo: cannon.ammo, trait: 'normal', mysteryHidden: false, ribbonLinkedNext: false },
          0,
          0,
          false,
        );
        if (!placed) {
          this.gridCannons.push(cannon);
          return false;
        }
        const sIdx = this.slots.findIndex((s) => s?.id === cannon.id);
        targetSlot = sIdx >= 0 ? sIdx : 0;
      }

      this.eventQueue.push({
        type: 'grid_slide',
        cannonId: cannon.id,
        fromRow: cannon.row,
        fromCol: cannon.col,
        dir: cannon.dir,
        length: cannon.length,
        color: cannon.color,
        targetSlot,
        toVip,
      });
      this.afterGridVacated(vacatedCells, true);
      this.tryResolveMerges();
      this.ensureLocksNeverDeadlock();
      this.ensureQueueNeverDry();
      return true;
    }

    const check = this.canDeployGridCannon(cannonId);
    if (!check.ok) {
      cannon.bumpAnim = 1.0;
      if (check.blockerId && check.blockerId > 0) {
        const blk = this.gridCannons.find((c) => c.id === check.blockerId);
        if (blk) blk.bumpAnim = 0.65;
      }
      this.eventQueue.push({
        type: 'grid_blocked',
        cannonId: cannon.id,
        blockerId: check.blockerId ?? null,
        reason: check.reason ?? 'blocked',
      });
      return false;
    }

    const partner = cannon.linkedId !== null ? this.gridCannons.find((c) => c.id === cannon.linkedId) ?? null : null;
    const toDeploy: GridCannon[] = partner ? [cannon, partner] : [cannon];
    const vacatedCells: Array<{ r: number; c: number }> = [];
    for (const item of toDeploy) {
      vacatedCells.push(...getSpecCells(item));
    }
    const deployedIds = new Set(toDeploy.map((x) => x.id));
    this.gridCannons = this.gridCannons.filter((c) => !deployedIds.has(c.id));

    for (const item of toDeploy) {
      item.mysteryHidden = false;
      this.placeOrRescueMerge(
        {
          id: item.id,
          color: item.color,
          ammo: item.ammo,
          trait: partner ? 'ribbon_pair' : 'normal',
          mysteryHidden: false,
          ribbonLinkedNext: false,
        },
        0,
        0,
        Boolean(partner),
      );
      const placedSlot = this.slots.findIndex((s) => s?.id === item.id);
      this.eventQueue.push({
        type: 'grid_slide',
        cannonId: item.id,
        fromRow: item.row,
        fromCol: item.col,
        dir: item.dir,
        length: item.length,
        color: item.color,
        targetSlot: placedSlot >= 0 ? placedSlot : 0,
      });
    }

    this.afterGridVacated(vacatedCells, true);
    this.tryResolveMerges();
    this.ensureLocksNeverDeadlock();
    this.ensureQueueNeverDry();
    return true;
  }

  /** Post-exit board reactions: unwrap adjacent ? mysteries, tick down ❄ ice counts, and spawn from 🚪 garages! */
  private afterGridVacated(vacatedCells: Array<{ r: number; c: number }>, tickIce: boolean): void {
    // 1. Unwrap any ❓ Mystery Cannon orthogonally adjacent to a vacated cell
    for (const c of this.gridCannons) {
      if (!c.mysteryHidden) continue;
      const cells = getSpecCells(c);
      const touches = cells.some((cc) =>
        vacatedCells.some((vc) => Math.abs(cc.r - vc.r) + Math.abs(cc.c - vc.c) === 1),
      );
      if (touches) {
        c.mysteryHidden = false;
        c.spawnAnim = 0.85;
        this.eventQueue.push({ type: 'grid_mystery_open', cannonId: c.id, color: c.color });
      }
    }

    // 2. Tick down ❄ Ice-Count Cannons (3 -> 2 -> 1 -> shatter!)
    if (tickIce) {
      for (const c of this.gridCannons) {
        if (c.iceCount > 0) {
          c.iceCount = Math.max(0, c.iceCount - 1);
          const shattered = c.iceCount === 0;
          if (shattered) c.spawnAnim = 0.9;
          this.eventQueue.push({ type: 'grid_ice_crack', cannonId: c.id, remaining: c.iceCount, shattered });
        }
      }
    }

    // 3. Underground Garage Spawners (Bus Fever L34 style!)
    this.trySpawnGarages();
  }

  private trySpawnGarages(): void {
    if (this.gridGarages.length === 0) return;
    const occupied = new Set<string>();
    for (const g of this.gridGarages) occupied.add(`${g.row},${g.col}`);
    for (const c of this.gridCannons) {
      for (const cell of getSpecCells(c)) occupied.add(`${cell.r},${cell.c}`);
    }

    for (const g of this.gridGarages) {
      if (g.queue.length === 0) continue;
      const { dr, dc } = getDirDelta(g.dir);
      const nr = g.row + dr;
      const nc = g.col + dc;
      if (nr < 0 || nr >= this.gridRows || nc < 0 || nc >= this.gridCols) continue;
      const key = `${nr},${nc}`;
      if (occupied.has(key)) continue;

      const next = g.queue.shift()!;
      const spawned: GridCannon = {
        id: this.nextId++,
        color: next.color,
        ammo: next.ammo,
        row: nr,
        col: nc,
        dir: g.dir,
        length: 1,
        mysteryHidden: false,
        iceCount: 0,
        linkedId: null,
        padlocked: false,
        bumpAnim: 0,
        spawnAnim: 1.0,
      };
      this.gridCannons.push(spawned);
      occupied.add(key);
      g.pulseAnim = 1.0;
      this.eventQueue.push({ type: 'grid_garage_spawn', garageId: g.id, cannonId: spawned.id, color: spawned.color });
    }
  }

  drainEvents(): SimEvent[] {
    if (this.eventQueue.length === 0) return [];
    const out = this.eventQueue;
    this.eventQueue = [];
    return out;
  }

  isSlotLocked(slotIndex: number): boolean {
    return this.frostSealedSlot >= 0 && slotIndex === this.frostSealedSlot;
  }

  getFreeSlotIndices(): number[] {
    const free: number[] = [];
    for (let i = 0; i < this.slots.length; i++) {
      if (!this.isSlotLocked(i) && this.slots[i] === null) free.push(i);
    }
    return free;
  }

  getOccupiedSlotCount(): number {
    let n = 0;
    for (const s of this.slots) if (s) n++;
    return n;
  }

  getUsableSlotCount(): number {
    return this.maxSlots - (this.frostSealedSlot >= 0 ? 1 : 0);
  }

  /** Live intelligence for queue bay badges: how many visible matching targets & total HP are currently on track. */
  getVisibleTargetsForColor(color: PetColor): { count: number; totalHp: number } {
    let count = 0;
    let totalHp = 0;
    for (const node of this.nodes) {
      if (node.dist < -30) continue;
      if (node.color === color) {
        count++;
        totalHp += node.hp;
      }
    }
    return { count, totalHp };
  }

  /**
   * Player Agency Core #1 — Tactical Hold Dish (奶油暂存碟):
   * Tap an occupied shelf slot to stash it aside (freeing that firing slot immediately!),
   * or swap it with the blaster resting in holdSlot.
   */
  stashOrSwapSlot(slotIndex: number): boolean {
    if (this.phase !== 'playing') return false;
    if (slotIndex < 0 || slotIndex >= this.slots.length || this.isSlotLocked(slotIndex)) return false;
    const shelfBlaster = this.slots[slotIndex];
    if (!shelfBlaster) return false;

    const prevHold = this.holdSlot;
    if (!prevHold) {
      this.holdSlot = shelfBlaster;
      this.holdSlot.slotIndex = -1;
      this.slots[slotIndex] = null;
      this.holdMovesThisLevel++;
      this.eventQueue.push({ type: 'hold_change', action: 'stash', slotIndex, color: shelfBlaster.color });
      return true;
    }

    // Swap shelf blaster with hold blaster
    this.holdSlot = shelfBlaster;
    this.holdSlot.slotIndex = -1;
    prevHold.slotIndex = slotIndex;
    prevHold.popIn = 1.0;
    prevHold.fireCooldown = 0.08;
    this.slots[slotIndex] = prevHold;
    this.holdMovesThisLevel++;
    this.eventQueue.push({ type: 'hold_change', action: 'swap', slotIndex, color: prevHold.color });
    this.tryResolveMerges();
    return true;
  }

  /** Tap the filled Hold Dish to return the resting blaster to a free slot (or trigger a 3-to-1 rescue merge!). */
  deployFromHold(): boolean {
    if (this.phase !== 'playing' || !this.holdSlot) return false;
    const held = this.holdSlot;
    const free = this.getFreeSlotIndices();

    if (free.length > 0) {
      const idx = free[0];
      held.slotIndex = idx;
      held.popIn = 1.0;
      held.fireCooldown = 0.08;
      this.slots[idx] = held;
      this.holdSlot = null;
      this.holdMovesThisLevel++;
      this.eventQueue.push({ type: 'hold_change', action: 'return', slotIndex: idx, color: held.color });
      this.tryResolveMerges();
      return true;
    }

    // Full shelf rescue merge from Hold Dish!
    if (held.level === 1 && this.countShelfLv1(held.color) >= 2) {
      const matching = this.slots.filter((s): s is ActiveBlaster => s !== null && s.level === 1 && s.color === held.color);
      const keep = matching[0];
      const consumed = matching[1];
      const bonusAmmo = 0;
      const totalAmmo = keep.ammo + consumed.ammo + held.ammo;
      keep.level = 2;
      keep.ammo = totalAmmo;
      keep.maxAmmo = totalAmmo;
      keep.popIn = 1.38;
      keep.fireCooldown = 0.05;
      this.slots[consumed.slotIndex] = null;
      this.holdSlot = null;
      this.mergesThisLevel++;
      this.holdMovesThisLevel++;
      this.hitStopTimer = Math.max(this.hitStopTimer, 0.14);
      const shatteredFrost = this.frostSealedSlot >= 0;
      this.shatterFrostIfSealed(true);
      this.eventQueue.push({ type: 'hold_change', action: 'return', slotIndex: keep.slotIndex, color: held.color });
      this.eventQueue.push({
        type: 'merge',
        targetSlot: keep.slotIndex,
        consumedSlots: [consumed.slotIndex],
        newLevel: 2,
        color: keep.color,
        freedSlots: 2,
        bonusAmmo,
        damagePerShot: 1,
        shatteredFrost,
      });
      this.tryResolveMerges();
      return true;
    }
    return false;
  }

  canDeployColumn(colIndex: number): boolean {
    if (this.phase !== 'playing') return false;
    const col = this.columns[colIndex];
    if (!col || col.length === 0) return false;
    const front = col[0];
    if (front.padlocked || (front.unlockAfterDeploys ?? 0) > 0) return false;
    const free = this.getFreeSlotIndices();

    // Ribbon Twin-Blaster needs >= 2 open slots (or 1 open + rescue merge on one of the pair)
    if (front.ribbonLinkedNext && col.length >= 2) {
      if (free.length >= 2) return true;
      const partner = col[1];
      const matchFront = this.countShelfLv1(front.color) >= 2;
      const matchPartner = this.countShelfLv1(partner.color) >= 2;
      return (matchFront || matchPartner) && free.length >= 1;
    }

    if (free.length >= 1) return true;
    // Smart player-friendly 3-to-1 rescue tap when shelf is full!
    return this.countShelfLv1(front.color) >= 2;
  }

  private tickOtherColumnLocks(deployedCol: number): void {
    for (let c = 0; c < this.columns.length; c++) {
      if (c === deployedCol) continue;
      const top = this.columns[c]?.[0];
      if (top && (top.unlockAfterDeploys ?? 0) > 0) {
        top.unlockAfterDeploys = Math.max(0, (top.unlockAfterDeploys ?? 0) - 1);
        const unlocked = top.unlockAfterDeploys === 0;
        if (unlocked && top.trait === 'counter_lock') top.trait = top.padlocked ? 'padlocked' : 'normal';
        this.eventQueue.push({
          type: 'col_lock_tick',
          columnIndex: c,
          remaining: top.unlockAfterDeploys,
          unlocked,
        });
      }
    }
    this.ensureLocksNeverDeadlock();
  }

  /** Anti-deadlock guarantee: if NO key_carrier exists on track or ALL remaining cannons are locked, cleanly unlock! */
  private ensureLocksNeverDeadlock(): void {
    const hasKeyCarrier = this.nodes.some((n) => n.hp > 0 && n.modifiers.includes('key_carrier'));
    if (this.isGridMode) {
      if (!hasKeyCarrier) {
        for (const c of this.gridCannons) {
          if (c.padlocked) c.padlocked = false;
        }
      }
      if (this.gridCannons.length > 0) {
        const anyExit = this.gridCannons.some((c) => {
          if (c.padlocked || c.iceCount > 0) return false;
          const blk = findGridBlocker(c, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols);
          if (blk === null) return true;
          if (c.linkedId !== null && blk === c.linkedId) {
            const p = this.gridCannons.find((x) => x.id === c.linkedId);
            return Boolean(p && !p.padlocked && p.iceCount === 0 && findGridBlocker(p, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols) === null);
          }
          return false;
        });
        if (!anyExit) {
          // Safely thaw/unlock the outermost stuck cannon so a mathematical deadlock is 100% impossible!
          const stuck =
            this.gridCannons.find((c) => findGridBlocker(c, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols) === null) ??
            this.gridCannons[0];
          if (stuck) {
            if (stuck.linkedId !== null) {
              const partner = this.gridCannons.find((x) => x.id === stuck.linkedId);
              if (partner) partner.linkedId = null;
              stuck.linkedId = null;
            }
            stuck.padlocked = false;
            stuck.iceCount = 0;
            // If still blocked (e.g. from a rescue drop), orient toward a clear edge
            if (findGridBlocker(stuck, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols) !== null) {
              const testDirs: Array<'up' | 'down' | 'left' | 'right'> =
                stuck.length === 2
                  ? stuck.dir === 'left' || stuck.dir === 'right'
                    ? ['left', 'right']
                    : ['up', 'down']
                  : ['up', 'left', 'right', 'down'];
              for (const d of testDirs) {
                const prev = stuck.dir;
                stuck.dir = d;
                if (findGridBlocker(stuck, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols) === null) break;
                stuck.dir = prev;
              }
            }
          }
        }
      }
      return;
    }

    if (!hasKeyCarrier) {
      for (let c = 0; c < this.columns.length; c++) {
        for (const q of this.columns[c]) {
          if (q.padlocked) {
            q.padlocked = false;
            if (q.trait === 'padlocked') q.trait = (q.unlockAfterDeploys ?? 0) > 0 ? 'counter_lock' : 'normal';
          }
        }
      }
    }
    const nonEmpty = this.columns.filter((col) => col.length > 0);
    if (nonEmpty.length > 0 && nonEmpty.every((col) => col[0].padlocked || (col[0].unlockAfterDeploys ?? 0) > 0)) {
      const firstLockedCol = this.columns.findIndex(
        (col) => col.length > 0 && (col[0].padlocked || (col[0].unlockAfterDeploys ?? 0) > 0),
      );
      if (firstLockedCol >= 0) {
        const front = this.columns[firstLockedCol][0];
        front.padlocked = false;
        front.unlockAfterDeploys = 0;
        front.trait = 'normal';
      }
    }
  }

  private countShelfLv1(color: PetColor): number {
    let n = 0;
    for (const s of this.slots) {
      if (s && s.level === 1 && s.color === color) n++;
    }
    return n;
  }

  private revealTopIfMystery(colIndex: number): void {
    const col = this.columns[colIndex];
    if (col && col[0] && col[0].mysteryHidden) {
      col[0].mysteryHidden = false;
      this.eventQueue.push({ type: 'mystery_reveal', columnIndex: colIndex, color: col[0].color });
    }
  }

  deployFromColumn(colIndex: number): boolean {
    if (!this.canDeployColumn(colIndex)) return false;
    const col = this.columns[colIndex];
    const front = col[0];

    // Special case: Ribbon Twin-Blaster deploys top 2 together simultaneously (strict 1:1 ammo conservation)!
    if (front.ribbonLinkedNext && col.length >= 2) {
      const a = col.shift()!;
      const b = col.shift()!;
      a.ribbonLinkedNext = false;
      b.mysteryHidden = false;
      this.placeOrRescueMerge(a, colIndex, 0, true);
      this.placeOrRescueMerge(b, colIndex, 0, true);
      this.revealTopIfMystery(colIndex);
      this.tickOtherColumnLocks(colIndex);
      this.tryResolveMerges();
      this.ensureQueueNeverDry();
      return true;
    }

    const next = col.shift()!;
    const ok = this.placeOrRescueMerge(next, colIndex, 0, false);
    if (!ok) {
      col.unshift(next);
      return false;
    }
    this.revealTopIfMystery(colIndex);
    this.tickOtherColumnLocks(colIndex);
    this.tryResolveMerges();
    this.ensureQueueNeverDry();
    return true;
  }

  private placeOrRescueMerge(
    item: QueueBlaster,
    colIndex: number,
    bonusAmmo: number,
    ribbonPair: boolean,
  ): boolean {
    const free = this.getFreeSlotIndices();
    const ammo = item.ammo + bonusAmmo;
    if (free.length > 0) {
      const freeIdx = free[0];
      this.slots[freeIdx] = {
        id: item.id,
        slotIndex: freeIdx,
        color: item.color,
        level: 1,
        ammo,
        maxAmmo: ammo,
        fireCooldown: 0.06,
        recoil: 0,
        popIn: 1,
        aimAngle: 0,
      };
      this.eventQueue.push({ type: 'deploy', slotIndex: freeIdx, color: item.color, columnIndex: colIndex, ribbonPair });
      return true;
    }

    // Full shelf 3-to-1 rescue merge!
    const matching = this.slots.filter((s): s is ActiveBlaster => s !== null && s.level === 1 && s.color === item.color);
    if (matching.length >= 2) {
      const keep = matching[0];
      const consumed = matching[1];
      const bonusAmmo = 0;
      const totalAmmo = keep.ammo + consumed.ammo + ammo;
      keep.level = 2;
      keep.ammo = totalAmmo;
      keep.maxAmmo = totalAmmo;
      keep.popIn = 1.38;
      keep.fireCooldown = 0.05;
      this.slots[consumed.slotIndex] = null;
      this.mergesThisLevel++;
      this.hitStopTimer = Math.max(this.hitStopTimer, 0.14);
      const shatteredFrost = this.frostSealedSlot >= 0;
      this.shatterFrostIfSealed(true);
      this.eventQueue.push({ type: 'deploy', slotIndex: keep.slotIndex, color: item.color, columnIndex: colIndex, ribbonPair });
      this.eventQueue.push({
        type: 'merge',
        targetSlot: keep.slotIndex,
        consumedSlots: [consumed.slotIndex],
        newLevel: 2,
        color: keep.color,
        freedSlots: 2,
        bonusAmmo,
        damagePerShot: 1,
        shatteredFrost,
      });
      return true;
    }
    return false;
  }

  private shatterFrostIfSealed(byMerge: boolean): void {
    if (this.frostSealedSlot >= 0) {
      const idx = this.frostSealedSlot;
      this.frostSealedSlot = -1;
      this.eventQueue.push({ type: 'frost_shatter', slotIndex: idx, byMerge });
    }
  }

  tryResolveMerges(): boolean {
    let mergedAny = false;
    let keepChecking = true;

    while (keepChecking) {
      keepChecking = false;

      // 1) 3x same-color Lv.1 -> Lv.2 Crown Twin-Blaster (frees 2 slots + shatters frost!)
      const byColor = new Map<PetColor, ActiveBlaster[]>();
      for (const s of this.slots) {
        if (s && s.level === 1) {
          const arr = byColor.get(s.color) ?? [];
          arr.push(s);
          byColor.set(s.color, arr);
        }
      }
      for (const [color, group] of byColor.entries()) {
        if (group.length >= 3) {
          const [a, b, c] = group;
          const bonusAmmo = 0;
          const totalAmmo = a.ammo + b.ammo + c.ammo;
          a.level = 2;
          a.ammo = totalAmmo;
          a.maxAmmo = totalAmmo;
          a.popIn = 1.42;
          a.fireCooldown = 0.05;
          this.slots[b.slotIndex] = null;
          this.slots[c.slotIndex] = null;
          this.mergesThisLevel++;
          this.score += 150;
          this.hitStopTimer = Math.max(this.hitStopTimer, 0.14);
          const shatteredFrost = this.frostSealedSlot >= 0;
          this.shatterFrostIfSealed(true);
          this.eventQueue.push({
            type: 'merge',
            targetSlot: a.slotIndex,
            consumedSlots: [b.slotIndex, c.slotIndex],
            newLevel: 2,
            color,
            freedSlots: 2,
            bonusAmmo,
            damagePerShot: 1,
            shatteredFrost,
          });
          mergedAny = true;
          keepChecking = true;
          break;
        }
      }
      if (keepChecking) continue;

      // 2) 3x Lv.2 -> Lv.3 Ultimate Rainbow Unicorn Mega Cannon (strict per-color exact shot pool, 3.4x rapid-fire!)
      const lv2s = this.slots.filter((s): s is ActiveBlaster => s !== null && s.level === 2);
      if (lv2s.length >= 3) {
        const [a, b, c] = lv2s;
        const bonusAmmo = 0;
        const colorPool: Partial<Record<PetColor, number>> = {};
        for (const src of [a, b, c]) {
          if (src.colorPool) {
            for (const [ck, cv] of Object.entries(src.colorPool)) {
              const col = ck as PetColor;
              colorPool[col] = (colorPool[col] ?? 0) + (cv ?? 0);
            }
          } else {
            colorPool[src.color] = (colorPool[src.color] ?? 0) + src.ammo;
          }
        }
        const totalAmmo = a.ammo + b.ammo + c.ammo;
        a.level = 3;
        a.ammo = totalAmmo;
        a.maxAmmo = totalAmmo;
        a.colorPool = colorPool;
        a.popIn = 1.55;
        a.fireCooldown = 0.04;
        this.slots[b.slotIndex] = null;
        this.slots[c.slotIndex] = null;
        this.mergesThisLevel++;
        this.score += 420;
        this.hitStopTimer = Math.max(this.hitStopTimer, 0.18);
        const shatteredFrost = this.frostSealedSlot >= 0;
        this.shatterFrostIfSealed(true);
        this.eventQueue.push({
          type: 'merge',
          targetSlot: a.slotIndex,
          consumedSlots: [b.slotIndex, c.slotIndex],
          newLevel: 3,
          color: a.color,
          freedSlots: 2,
          bonusAmmo,
          damagePerShot: 1,
          shatteredFrost,
        });
        mergedAny = true;
        keepChecking = true;
      }
    }

    return mergedAny;
  }

  /**
   * Booster Reconciliation Helper (Strict 1:1 Conservation):
   * Whenever a Booster (`rainbow_clear` / `rescue_revive`) clears `amount` HP of `color` on the upper track,
   * first absorb any orphaned in-flight shots whose targets were removed/over-damaged, then trim the exact
   * remaining `amount` of ammo from the deepest matching garages / cannons / active slots so the bottom board
   * NEVER ends up with stranded surplus ammo or orphaned shots!
   */
  private reconcileAmmoTrim(color: PetColor, amount: number): void {
    let rem = Math.max(0, Math.round(amount));
    if (rem <= 0) return;

    // 0. Absorb any in-flight shots of this color whose target no longer exists or has less HP than pending shots
    const liveHpByNode = new Map<number, number>();
    for (const n of this.nodes) {
      if (n.hp > 0) liveHpByNode.set(n.id, n.hp);
    }
    const keptShots: BubbleShot[] = [];
    for (const sh of this.shots) {
      if (sh.color === color && rem > 0) {
        const availNodeHp = liveHpByNode.get(sh.targetId) ?? 0;
        if (availNodeHp <= 0) {
          rem -= Math.min(rem, sh.damage);
          continue; // drop orphaned shot instead of letting it fizzle
        }
        liveHpByNode.set(sh.targetId, availNodeHp - sh.damage);
      }
      keptShots.push(sh);
    }
    this.shots = keptShots;
    if (rem <= 0) return;

    // 1. Trim from underground garage queues first (deepest unseen reserves)
    for (const g of this.gridGarages) {
      for (let i = g.queue.length - 1; i >= 0 && rem > 0; i--) {
        if (g.queue[i].color !== color) continue;
        const take = Math.min(rem, g.queue[i].ammo);
        g.queue[i].ammo -= take;
        rem -= take;
        if (g.queue[i].ammo <= 0) g.queue.splice(i, 1);
      }
    }

    // 2. Trim from deepest (rear-most) grid cannons of matching color
    for (let i = this.gridCannons.length - 1; i >= 0 && rem > 0; i--) {
      const c = this.gridCannons[i];
      if (c.color !== color) continue;
      const take = Math.min(rem, c.ammo);
      c.ammo -= take;
      rem -= take;
      if (c.ammo <= 0) {
        if (c.linkedId !== null) {
          const p = this.gridCannons.find((x) => x.id === c.linkedId);
          if (p) p.linkedId = null;
        }
        const vacated = getSpecCells(c);
        this.gridCannons.splice(i, 1);
        this.afterGridVacated(vacated, false);
      }
    }

    // 3. Trim from legacy columns (if in non-grid mode)
    for (const col of this.columns) {
      for (let i = col.length - 1; i >= 0 && rem > 0; i--) {
        if (col[i].color !== color) continue;
        const take = Math.min(rem, col[i].ammo);
        col[i].ammo -= take;
        rem -= take;
        if (col[i].ammo <= 0) col.splice(i, 1);
      }
    }

    // 4. Trim from VIP hold slot / active shelf blasters
    const trimBlaster = (b: ActiveBlaster | null): boolean => {
      if (!b || rem <= 0) return false;
      if (b.level === 3 && b.colorPool) {
        const avail = b.colorPool[color] ?? 0;
        if (avail > 0) {
          const take = Math.min(rem, avail, b.ammo);
          b.colorPool[color] = avail - take;
          b.ammo -= take;
          rem -= take;
          return b.ammo <= 0;
        }
        return false;
      }
      if (b.color !== color) return false;
      const take = Math.min(rem, b.ammo);
      b.ammo -= take;
      rem -= take;
      return b.ammo <= 0;
    };

    if (this.holdSlot && trimBlaster(this.holdSlot)) {
      this.holdSlot = null;
    }
    for (let i = this.slots.length - 1; i >= 0 && rem > 0; i--) {
      const b = this.slots[i];
      if (b && trimBlaster(b)) {
        this.slots[i] = null;
        this.eventQueue.push({ type: 'blaster_empty', slotIndex: i, color: b.color });
      }
    }
  }

  applyBooster(booster: BoosterType, targetCannonId?: number): boolean {
    if (booster === 'rescue_revive') {
      if (this.phase !== 'crisis') return false;
      this.phase = 'playing';
      this.revivesUsed++;
      this.dangerAlerted = false;
      this.shatterFrostIfSealed(false);
      let removed = 0;
      const trimmedByColor = new Map<PetColor, number>();
      while (this.nodes.length > 0 && removed < 10) {
        const lead = this.nodes[0];
        const pos = this.spline.sampleAt(Math.max(0, lead.dist));
        if (lead.isBoss && lead.hp > 6) {
          lead.hp -= 6;
          this.poppedUnits += 6;
          trimmedByColor.set(lead.color, (trimmedByColor.get(lead.color) ?? 0) + 6);
          lead.hitFlash = 0.25;
          removed += 4;
        } else {
          const clearedHp = lead.hp;
          this.nodes.shift();
          this.poppedCount++;
          this.poppedUnits += clearedHp;
          trimmedByColor.set(lead.color, (trimmedByColor.get(lead.color) ?? 0) + clearedHp);
          removed++;
          this.eventQueue.push({
            type: 'hit',
            nodeId: lead.id,
            x: pos.x,
            y: pos.y,
            color: lead.color,
            isBoss: lead.isBoss,
            killed: true,
            combo: ++this.combo,
          });
        }
      }
      for (const [col, amt] of trimmedByColor.entries()) {
        this.reconcileAmmoTrim(col, amt);
      }
      for (const n of this.nodes) {
        n.dist -= 360;
        n.visualDist = n.dist;
      }
      // Clear up to 2 non-Lv3 clogged blasters (put back onto grid/garage or columns preserving EXACT ammo!)
      let cleared = 0;
      for (let i = this.slots.length - 1; i >= 0 && cleared < 2; i--) {
        const s = this.slots[i];
        if (s && s.level < 3) {
          if (this.isGridMode) {
            if (this.gridGarages.length > 0) {
              this.gridGarages[0].queue.unshift({ color: s.color, ammo: s.ammo });
            } else {
              // Find any empty grid cell and return cleanly
              const occ = new Set<string>();
              for (const gc of this.gridCannons) for (const cell of getSpecCells(gc)) occ.add(`${cell.r},${cell.c}`);
              for (let r = 0; r < this.gridRows; r++) {
                let placedBack = false;
                for (let c = 0; c < this.gridCols; c++) {
                  if (!occ.has(`${r},${c}`)) {
                    this.gridCannons.push({
                      id: this.nextId++,
                      color: s.color,
                      ammo: s.ammo,
                      row: r,
                      col: c,
                      dir: r === 0 ? 'up' : c === 0 ? 'left' : 'right',
                      length: 1,
                      mysteryHidden: false,
                      iceCount: 0,
                      linkedId: null,
                      padlocked: false,
                      bumpAnim: 0,
                      spawnAnim: 1,
                    });
                    placedBack = true;
                    break;
                  }
                }
                if (placedBack) break;
              }
            }
          } else if (this.columns.length > 0) {
            this.columns[cleared % this.columns.length].unshift({
              id: this.nextId++,
              color: s.color,
              ammo: s.ammo,
              trait: 'normal',
              mysteryHidden: false,
              ribbonLinkedNext: false,
            });
          }
          this.slots[i] = null;
          cleared++;
        }
      }
      this.eventQueue.push({ type: 'booster', booster });
      this.checkWin();
      return true;
    }

    if (this.phase !== 'playing') return false;

    if (booster === 'vip_airlift') {
      if (!this.isGridMode || this.gridCannons.length === 0) return false;
      // Pick explicit target or smart-pick the highest-value matching blocked/locked cannon on the board!
      const frontColors = this.nodes.filter((n) => n.dist >= 40).slice(0, 12).map((n) => n.color);
      let pick = targetCannonId !== undefined ? this.gridCannons.find((c) => c.id === targetCannonId) : undefined;
      if (!pick) {
        const candidates = [...this.gridCannons].sort((a, b) => {
          const aBlocked = findGridBlocker(a, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols) !== null || a.iceCount > 0 || a.padlocked ? 1 : 0;
          const bBlocked = findGridBlocker(b, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols) !== null || b.iceCount > 0 || b.padlocked ? 1 : 0;
          const aMatch = frontColors.includes(a.color) ? 2 : 0;
          const bMatch = frontColors.includes(b.color) ? 2 : 0;
          return bMatch + bBlocked - (aMatch + aBlocked) || b.ammo - a.ammo;
        });
        pick = candidates[0];
      }
      if (!pick) return false;
      const ok = this.deployGridCannon(pick.id, true);
      if (ok) this.eventQueue.push({ type: 'booster', booster });
      return ok;
    }

    if (booster === 'bonus_slot') {
      // If slot 4 is frost-sealed, shatter Frost first (freeing slot 4)!
      if (this.frostSealedSlot >= 0) {
        this.shatterFrostIfSealed(false);
        this.eventQueue.push({ type: 'booster', booster });
        return true;
      }
      if (this.maxSlots >= this.config.maxBonusSlots) return false;
      this.maxSlots = Math.min(this.config.maxBonusSlots, this.maxSlots + 1);
      this.bonusSlotUnlocked = this.maxSlots >= this.config.maxBonusSlots;
      while (this.slots.length < this.maxSlots) this.slots.push(null);
      this.eventQueue.push({ type: 'booster', booster });
      return true;
    }

    if (booster === 'rainbow_clear') {
      let budget = this.isGridMode ? 12 : 6;
      const targets = [...this.nodes].sort((a, b) => b.dist - a.dist);
      const trimmedByColor = new Map<PetColor, number>();
      for (const node of targets) {
        if (budget <= 0) break;
        const pos = this.spline.sampleAt(Math.max(0, node.dist));
        if (node.hp <= budget) {
          const clearedHp = node.hp;
          budget -= clearedHp;
          node.hp = 0;
          this.poppedCount++;
          this.poppedUnits += clearedHp;
          trimmedByColor.set(node.color, (trimmedByColor.get(node.color) ?? 0) + clearedHp);
          this.combo++;
          this.comboTimer = 2.6;
          this.maxCombo = Math.max(this.maxCombo, this.combo);
          this.score += node.isBoss ? 240 : 40;
          this.eventQueue.push({
            type: 'hit',
            nodeId: node.id,
            x: pos.x,
            y: pos.y,
            color: node.color,
            isBoss: node.isBoss,
            killed: true,
            combo: this.combo,
          });
        } else {
          const dealt = budget;
          node.hp -= dealt;
          this.poppedUnits += dealt;
          trimmedByColor.set(node.color, (trimmedByColor.get(node.color) ?? 0) + dealt);
          node.hitFlash = 0.22;
          node.squashAmp = 0.35;
          budget = 0;
          this.eventQueue.push({
            type: 'hit',
            nodeId: node.id,
            x: pos.x,
            y: pos.y,
            color: node.color,
            isBoss: node.isBoss,
            killed: false,
            combo: this.combo,
          });
        }
      }
      this.nodes = this.nodes.filter((n) => n.hp > 0);
      for (const [col, amt] of trimmedByColor.entries()) {
        this.reconcileAmmoTrim(col, amt);
      }
      if (this.poppedCount >= this.frostMeltGoal) this.shatterFrostIfSealed(false);
      for (const n of this.nodes) n.dist -= this.isGridMode ? 160 : 115;
      this.eventQueue.push({ type: 'booster', booster });
      this.checkWin();
      return true;
    }

    if (booster === 'shuffle_queue') {
      const priorityColors: PetColor[] = [];
      const shelfCounts = new Map<PetColor, number>();
      for (const s of this.slots) {
        if (s && s.level === 1) shelfCounts.set(s.color, (shelfCounts.get(s.color) ?? 0) + 1);
      }
      for (const [c, cnt] of shelfCounts.entries()) {
        if (cnt >= 2) priorityColors.push(c);
      }
      const frontNodes = [...this.nodes].sort((a, b) => b.dist - a.dist).slice(0, 12);
      for (const fn of frontNodes) {
        if (!priorityColors.includes(fn.color)) priorityColors.push(fn.color);
      }
      if (priorityColors.length === 0) priorityColors.push(...this.levelSpec.colors);

      if (this.isGridMode) {
        // Smart 2D Grid Recolor Shuffle: swap priority colors onto currently UNBLOCKED perimeter cannons & reveal mysteries!
        const unblocked = this.gridCannons.filter(
          (c) => !c.padlocked && findGridBlocker(c, this.gridCannons, this.gridGarages, this.gridRows, this.gridCols) === null,
        );
        const blocked = this.gridCannons.filter((c) => !unblocked.includes(c));
        for (const u of unblocked) {
          u.iceCount = 0;
          u.mysteryHidden = false;
          u.spawnAnim = 0.85;
        }
        // Pull matching colors from deep blocked cannons up onto unblocked perimeter cannons (preserves exact 1:1 ammo conservation!)
        for (let i = 0; i < unblocked.length; i++) {
          const want = priorityColors[i % priorityColors.length];
          if (unblocked[i].color === want) continue;
          const donor = blocked.find((b) => b.color === want && !b.padlocked);
          if (donor) {
            const tmpC = unblocked[i].color;
            const tmpA = unblocked[i].ammo;
            unblocked[i].color = donor.color;
            unblocked[i].ammo = donor.ammo;
            donor.color = tmpC;
            donor.ammo = tmpA;
          }
        }
        this.ensureLocksNeverDeadlock();
        this.eventQueue.push({ type: 'booster', booster });
        return true;
      }

      const colCount = this.columns.length;
      const pool: QueueBlaster[] = [];
      for (const col of this.columns) {
        for (const item of col) {
          item.ribbonLinkedNext = false;
          item.unlockAfterDeploys = 0;
          if (item.trait === 'counter_lock') item.trait = item.padlocked ? 'padlocked' : 'normal';
          pool.push(item);
        }
      }
      this.columns = Array.from({ length: colCount }, () => []);

      for (let c = 0; c < colCount; c++) {
        const want = priorityColors[c % priorityColors.length];
        let foundIdx = pool.findIndex((item) => item.color === want && !item.padlocked);
        if (foundIdx < 0) foundIdx = pool.findIndex((item) => !item.padlocked);
        if (foundIdx < 0) foundIdx = pool.findIndex((item) => item.color === want);
        const picked =
          foundIdx >= 0
            ? pool.splice(foundIdx, 1)[0]
            : { id: this.nextId++, color: want, ammo: 6, trait: 'normal' as const, mysteryHidden: false, ribbonLinkedNext: false };
        picked.mysteryHidden = false;
        this.columns[c].push(picked);
      }
      let ci = 0;
      for (const item of pool) {
        this.columns[ci].push(item);
        ci = (ci + 1) % colCount;
      }
      this.ensureLocksNeverDeadlock();
      this.eventQueue.push({ type: 'booster', booster });
      return true;
    }

    return false;
  }

  pokeNodeAt(x: number, y: number, radius = 64): boolean {
    if (this.phase !== 'playing') return false;
    let best: SquishyNode | null = null;
    let bestD = radius;
    for (const node of this.nodes) {
      if (node.dist < -20) continue;
      const pos = this.spline.sampleAt(Math.max(0, node.visualDist));
      const d = Math.hypot(pos.x - x, pos.y - y);
      if (d < bestD) {
        bestD = d;
        best = node;
      }
    }
    if (!best) return false;
    best.squashAmp = 0.42;
    best.squashPhase = 0;
    const pos = this.spline.sampleAt(Math.max(0, best.visualDist));
    // Player Agency Core #2 — Tap-to-Focus: tapping a pet/Boss locks all matching cannons onto it!
    this.focusTargetId = best.id;
    this.eventQueue.push({ type: 'squish_poke', nodeId: best.id, x: pos.x, y: pos.y, color: best.color });
    this.eventQueue.push({ type: 'focus_target', nodeId: best.id, x: pos.x, y: pos.y, color: best.color, isBoss: best.isBoss });
    return true;
  }

  tick(rawDt: number): void {
    const dt = Math.min(0.05, Math.max(0, rawDt));
    if (this.phase !== 'playing') return;

    this.elapsed += dt;

    if (this.comboTimer > 0) {
      this.comboTimer = Math.max(0, this.comboTimer - dt);
      if (this.comboTimer === 0) this.combo = 0;
    }
    if (this.overdriveTimer > 0) {
      this.overdriveTimer = Math.max(0, this.overdriveTimer - dt);
    }
    if (this.bombSlowTimer > 0) {
      this.bombSlowTimer = Math.max(0, this.bombSlowTimer - dt);
    }

    if (this.hitStopTimer > 0) {
      this.hitStopTimer = Math.max(0, this.hitStopTimer - dt);
      return;
    }

    this.updateSlotJamState(dt);
    this.updateTickingBombs(dt);
    this.advanceChain(dt);
    this.updateBlasters(dt);
    this.updateShots(dt);
    for (const gc of this.gridCannons) {
      if (gc.bumpAnim > 0) gc.bumpAnim = Math.max(0, gc.bumpAnim - dt * 4.5);
      if (gc.spawnAnim > 0) gc.spawnAnim = Math.max(0, gc.spawnAnim - dt * 3.8);
    }
    for (const gg of this.gridGarages) {
      if (gg.pulseAnim > 0) gg.pulseAnim = Math.max(0, gg.pulseAnim - dt * 3.5);
    }
    this.ensureLocksNeverDeadlock();
    this.ensureQueueNeverDry();

    this.checkWin();
    if (this.phase === 'playing') {
      this.checkDangerAndLoss();
    }
  }

  /** Detect true Slot-Jam deadlock (all usable slots full, 0 active firing, 0 rescue merge) -> trigger 1.95x Surge pressure! */
  private updateSlotJamState(dt: number): void {
    const freeSlots = this.getFreeSlotIndices().length;
    if (freeSlots > 0 || this.shots.length > 0 || this.nodes.length === 0) {
      if (this.slotJamActive) {
        this.slotJamActive = false;
        this.eventQueue.push({ type: 'slot_jam', active: false });
      }
      this.slotJamTimer = 0;
      return;
    }
    let anyCanShoot = false;
    for (const s of this.slots) {
      if (s && this.pickTargetForBlaster(s)) {
        anyCanShoot = true;
        break;
      }
    }
    let anyRescueDeploy = false;
    if (this.isGridMode) {
      for (const gc of this.gridCannons) {
        if (this.canDeployGridCannon(gc.id).ok) {
          anyRescueDeploy = true;
          break;
        }
      }
    } else {
      for (let c = 0; c < this.columns.length; c++) {
        if (this.canDeployColumn(c)) {
          anyRescueDeploy = true;
          break;
        }
      }
    }
    if (anyCanShoot) {
      if (this.slotJamActive) {
        this.slotJamActive = false;
        this.eventQueue.push({ type: 'slot_jam', active: false });
      }
      this.slotJamTimer = 0;
      return;
    }
    // Keep anyRescueDeploy hint available, while still applying jam pressure when ALL slots sit idle with zero shots firing!
    const threshold = anyRescueDeploy ? 0.90 : 0.50;
    this.slotJamTimer += dt;
    if (this.slotJamTimer >= threshold && !this.slotJamActive) {
      this.slotJamActive = true;
      this.eventQueue.push({ type: 'slot_jam', active: true });
    }
  }

  /** Tick down visible Ticking Cream Bomb pets: ignore until 0 -> +165px surge push toward sleeping kitten! */
  private updateTickingBombs(dt: number): void {
    let exploded = false;
    for (const node of this.nodes) {
      if (node.bombTimer === undefined || node.hp <= 0) continue;
      if (node.dist < 65 || this.isNodeInTunnel(node)) continue;
      node.bombTimer -= dt;
      if (node.bombTimer <= 0) {
        node.bombTimer = undefined;
        node.modifiers = node.modifiers.filter((m) => m !== 'bomb_timer');
        const pos = this.spline.sampleAt(Math.max(0, Math.min(this.spline.totalLength, node.visualDist)));
        const pushPx = 165;
        for (const n of this.nodes) {
          n.dist += pushPx;
        }
        this.eventQueue.push({ type: 'bomb_explode', x: pos.x, y: pos.y, pushPx });
        exploded = true;
        break;
      }
    }
    if (exploded) this.checkDangerAndLoss();
  }

  private advanceChain(dt: number): void {
    if (this.nodes.length === 0) return;

    if (this.rollbackEventCd > 0) this.rollbackEventCd = Math.max(0, this.rollbackEventCd - dt);

    const lead = this.nodes[0];
    const ratio = Math.max(0, Math.min(1, lead.dist / this.spline.totalLength));
    // Smart Wave Fast-Feed Surge (Anti-Dead-Air): briskly brings trailing waves into mid-arena without rushing level duration!
    const feedSurge = ratio < 0.26 ? 2.5 : ratio < 0.44 ? 1.65 : 1.0;
    const hasEnragedBoss = this.nodes.some((n) => n.isBoss && n.bossEnraged && n.dist > 40);
    const bossPush = hasEnragedBoss ? 1.38 : this.nodes.some((n) => n.isBoss && n.dist > 40) ? 1.14 : 1.0;
    const jamSurge = this.slotJamActive ? 2.85 : 1.0;
    const bombSlow = this.bombSlowTimer > 0 ? 0.35 : 1.0;
    const pacingFactor = (ratio > 0.82 ? this.buffs.dangerSlowdownFactor : feedSurge) * bossPush * jamSurge * bombSlow;
    const speed = this.effectiveSpeed * pacingFactor;
    const spacing = this.levelSpec.nodeSpacing;

    // True Zuma Rear-Engine + Disconnected Front-Segment Rollback Physics:
    // ONLY the rear-most segment is driven by the spawn-hole engine!
    // Popping ANY mid/rear cream monster opens a gap -> the disconnected front segment STOPS advancing
    // and RETREATS BACKWARD away from the sleeping kitten to close the gap (rewarding tactical rear-sniping!).
    const segments: Array<{ start: number; end: number }> = [];
    let segStart = 0;
    for (let i = 1; i < this.nodes.length; i++) {
      if (this.nodes[i - 1].dist - this.nodes[i].dist > spacing + 2.5) {
        segments.push({ start: segStart, end: i - 1 });
        segStart = i;
      }
    }
    segments.push({ start: segStart, end: this.nodes.length - 1 });

    const prevLeadDist = lead.dist;
    let sameColorSnapTriggered = false;

    if (segments.length === 1) {
      // Intact chain: advance smoothly together
      lead.dist += speed * dt;
      for (let i = 1; i < this.nodes.length; i++) {
        this.nodes[i].dist = this.nodes[i - 1].dist - spacing;
      }
    } else {
      // Multi-segment chain (gap exists from mid/rear kill!):
      // 1) Rear-most segment stays driven by the spawn-hole engine (1.0x push while visible, fast-feed if off-screen)
      const rearSeg = segments[segments.length - 1];
      const rearFront = this.nodes[rearSeg.start];
      const rearStep = rearFront.dist < 0 ? Math.max(speed * 2.4, 120) * dt : speed * dt;
      rearFront.dist += rearStep;
      for (let i = rearSeg.start + 1; i <= rearSeg.end; i++) {
        this.nodes[i].dist = this.nodes[i - 1].dist - spacing;
      }

      // 2) Disconnected front segments STOP advancing and RETREAT BACKWARD toward the rear segment behind the gap!
      //    Front mass inertia keeps normal clusters (<= 10 pets) snappy & dramatic, while preventing 1 accidental
      //    spawn-mouth pop from infinitely stalling a jammed 25-monster Boss wave at the kitten's doorstep.
      for (let s = segments.length - 2; s >= 0; s--) {
        const seg = segments[s];
        const segCount = seg.end - seg.start + 1;
        const nextSegFront = this.nodes[segments[s + 1].start];
        const segBack = this.nodes[seg.end];
        const targetBackDist = nextSegFront.dist + spacing;

        if (nextSegFront.dist >= 110 && segBack.dist > targetBackDist) {
          const massFactor = Math.max(0.45, 1.0 - Math.max(0, segCount - 10) * 0.04);
          const pullbackSpeed = Math.max(96, speed * 2.2) * massFactor;
          const segSpan = spacing * (seg.end - seg.start);
          const minLeadDist = Math.max(spacing * 2.2, nextSegFront.dist + spacing + segSpan);
          const maxPullForSeg = Math.max(0, this.nodes[seg.start].dist - minLeadDist);
          const desiredPull = Math.min(segBack.dist - targetBackDist, pullbackSpeed * dt, maxPullForSeg);

          if (desiredPull > 0) {
            for (let i = seg.start; i <= seg.end; i++) {
              this.nodes[i].dist -= desiredPull;
            }
          }

          const gapNow = this.nodes[seg.end].dist - nextSegFront.dist;
          if (gapNow <= spacing + 2.5) {
            const snapFix = gapNow - spacing;
            if (snapFix > 0) {
              for (let i = seg.start; i <= seg.end; i++) this.nodes[i].dist -= snapFix;
            }
            // Same-color magnetic snap bonus: extra knockback reward when front & rear edges match!
            if (this.nodes[seg.end].color === nextSegFront.color && nextSegFront.dist >= 110) {
              const bonusBack = Math.min(spacing * 0.42, Math.max(0, this.nodes[seg.start].dist - spacing * 2.5));
              if (bonusBack > 8) {
                for (let i = seg.start; i <= seg.end; i++) this.nodes[i].dist -= bonusBack;
                sameColorSnapTriggered = true;
              }
            }
          }
        } else if (nextSegFront.dist < 110 && segBack.dist > targetBackDist) {
          // Gap is still right at the spawn entrance: front segment slows gently (0.55x) while rear feeds onto track
          const creep = speed * 0.55 * dt;
          for (let i = seg.start; i <= seg.end; i++) {
            this.nodes[i].dist += creep;
          }
        }
      }
    }

    const retreated = prevLeadDist - lead.dist;
    if (retreated > 0.5) {
      this.rollbackAccum += retreated;
    } else if (segments.length === 1) {
      this.rollbackAccum = Math.max(0, this.rollbackAccum - dt * 60);
    }

    if ((this.rollbackAccum >= 26 || sameColorSnapTriggered) && this.rollbackEventCd <= 0) {
      const leadPos = this.spline.sampleAt(Math.max(0, lead.visualDist));
      this.eventQueue.push({
        type: 'chain_rollback',
        x: leadPos.x,
        y: leadPos.y,
        pullbackPx: Math.round(Math.max(26, this.rollbackAccum)),
        sameColorSnap: sameColorSnapTriggered,
      });
      this.rollbackAccum = 0;
      this.rollbackEventCd = 0.85;
    }

    for (const node of this.nodes) {
      node.visualDist += (node.dist - node.visualDist) * Math.min(1, dt * 16);
      if (node.hitFlash > 0) node.hitFlash = Math.max(0, node.hitFlash - dt);
      node.squashPhase += dt * 16;
      node.squashAmp *= Math.exp(-dt * 6.5);
    }
  }

  private updateBlasters(dt: number): void {
    for (let i = 0; i < this.slots.length; i++) {
      const b = this.slots[i];
      if (!b) continue;

      if (b.recoil > 0) b.recoil = Math.max(0, b.recoil - dt * 5.2);
      if (b.popIn > 0) b.popIn = Math.max(0, b.popIn - dt * 3.8);
      if (b.fireCooldown > 0) {
        b.fireCooldown = Math.max(0, b.fireCooldown - dt);
        continue;
      }

      const target = this.pickTargetForBlaster(b);
      if (!target) {
        // Reward efficient 3-to-1 Crown evolution / Rainbow Charge: once ZERO targets of this color remain
        // anywhere in the wave (and no color-switch Boss can morph into it), cleanly retire the blaster to free the slot!
        if (b.level < 3) {
          const anyColorLeft = this.nodes.some(
            (n) => n.hp > 0 && (n.color === b.color || (n.isBoss && n.modifiers.includes('color_switch'))),
          );
          const hasInFlight = this.shots.some((s) => s.fromSlot === b.slotIndex);
          if (!anyColorLeft && !hasInFlight && this.nodes.length > 0) {
            this.slots[i] = null;
            this.eventQueue.push({ type: 'blaster_empty', slotIndex: i, color: b.color });
          }
        }
        continue;
      }

      const slotPos = getShelfSlotPosition(b.slotIndex, this.maxSlots);
      const tPos = this.spline.sampleAt(Math.max(0, target.dist));
      b.aimAngle = Math.atan2(tPos.x - slotPos.x, -(tPos.y - slotPos.y));
      b.recoil = 1.0;

      const baseInterval =
        b.level === 3
          ? this.config.lv3FireInterval * this.buffs.lv3FireRateMul
          : b.level === 2
            ? this.config.lv2FireInterval * (this.buffs.lv2FireRateMul ?? 1.0)
            : this.config.lv1FireInterval;
      const overdriveMul = this.overdriveTimer > 0 ? 0.58 : 1.0;
      b.fireCooldown = Math.max(0.08, baseInterval * overdriveMul);
      b.ammo--;
      if (b.level === 3 && b.colorPool) {
        const curPool = b.colorPool[target.color] ?? 0;
        if (curPool > 0) b.colorPool[target.color] = curPool - 1;
      }

      const shotId = this.nextId++;
      // Strict 1:1 Conservation: EVERY shot deals exact 1 damage (1 ammo === 1 bubble/HP)!
      // Lv.2 Crown & Lv.3 Unicorn dominate via 2.3x–3.4x rapid-fire cadence + freeing 2 slots!
      const shotDamage = 1;
      this.shots.push({
        id: shotId,
        color: b.level === 3 ? target.color : b.color,
        level: b.level,
        isRainbow: b.level === 3,
        fromSlot: b.slotIndex,
        targetId: target.id,
        startX: slotPos.x,
        startY: slotPos.y - 46,
        targetX: tPos.x,
        targetY: tPos.y,
        elapsed: 0,
        duration: this.config.shotDuration,
        damage: shotDamage,
      });

      this.eventQueue.push({
        type: 'fire',
        slotIndex: b.slotIndex,
        color: b.color,
        level: b.level,
        shotId,
      });

      if (b.ammo <= 0) {
        this.slots[i] = null;
        this.eventQueue.push({ type: 'blaster_empty', slotIndex: i, color: b.color });
      }
    }
  }

  /** True while a monster is ducking inside a whipped-cream tunnel arch (sheltered from shots, classic Zuma tension!). */
  isNodeInTunnel(node: SquishyNode): boolean {
    const zones = this.topology.tunnelZones;
    if (!zones || zones.length === 0 || this.spline.totalLength <= 0) return false;
    const f = node.dist / this.spline.totalLength;
    for (const [z0, z1] of zones) {
      if (f >= z0 && f <= z1) return true;
    }
    return false;
  }

  private pickTargetForBlaster(b: ActiveBlaster): SquishyNode | null {
    const pendingDmg = new Map<number, number>();
    for (const s of this.shots) {
      pendingDmg.set(s.targetId, (pendingDmg.get(s.targetId) ?? 0) + s.damage);
    }

    const canBlasterHitColor = (blaster: ActiveBlaster, color: PetColor): boolean => {
      if (blaster.level === 3) {
        if (blaster.colorPool) return (blaster.colorPool[color] ?? 0) > 0;
        return true;
      }
      return blaster.color === color;
    };

    // 1. Honor player's active Tap-to-Focus priority lock first!
    if (this.focusTargetId !== null) {
      const focused = this.nodes.find((n) => n.id === this.focusTargetId);
      if (!focused || focused.hp <= 0) {
        this.focusTargetId = null;
      } else if (focused.dist >= 45 && !this.isNodeInTunnel(focused)) {
        const effHp = focused.hp - (pendingDmg.get(focused.id) ?? 0);
        if (effHp > 0 && canBlasterHitColor(b, focused.color)) return focused;
      }
    }

    // 2. Otherwise lock onto the front-most matching threat on the active track (outside cream tunnels!)
    let best: SquishyNode | null = null;
    for (const node of this.nodes) {
      if (node.dist < 45 || this.isNodeInTunnel(node)) continue;
      const effHp = node.hp - (pendingDmg.get(node.id) ?? 0);
      if (effHp <= 0) continue;

      if (!canBlasterHitColor(b, node.color)) continue;
      if (!best || node.dist > best.dist) best = node;
    }
    return best;
  }

  private updateShots(dt: number): void {
    const remaining: BubbleShot[] = [];
    for (const shot of this.shots) {
      shot.elapsed += dt;
      const target = this.nodes.find((n) => n.id === shot.targetId);
      if (target) {
        const pos = this.spline.sampleAt(Math.max(0, target.visualDist));
        shot.targetX = pos.x;
        shot.targetY = pos.y;
      }

      if (shot.elapsed < shot.duration) {
        remaining.push(shot);
        continue;
      }

      if (target && target.hp > 0) {
        const hadIceShell = target.modifiers.includes('ice_shell');
        const dealt = Math.min(target.hp, shot.damage);
        target.hp -= dealt;
        this.poppedUnits += dealt;
        target.hitFlash = 0.16;
        target.squashAmp = 0.38;
        target.squashPhase = 0;

        // Each hit cracks 1 armor layer on multi-HP Ice Sugar Shells (2HP or 3HP Heavy Armor)!
        if (hadIceShell && target.hp === 1) {
          target.modifiers = target.modifiers.filter((m) => m !== 'ice_shell');
          this.eventQueue.push({
            type: 'ice_crack',
            nodeId: target.id,
            x: shot.targetX,
            y: shot.targetY,
            color: target.color,
          });
        } else if (hadIceShell && target.hp >= 2) {
          this.eventQueue.push({
            type: 'ice_crack',
            nodeId: target.id,
            x: shot.targetX,
            y: shot.targetY,
            color: target.color,
          });
        }

        // Boss Half-HP Enrage Surge! (Boosts advance speed 1.34x & immediately shifts shield on Color-Switch Boss!)
        if (target.isBoss && target.hp > 0 && !target.bossEnraged && target.hp <= target.maxHp * 0.5) {
          target.bossEnraged = true;
          this.eventQueue.push({ type: 'boss_enrage', nodeId: target.id, x: shot.targetX, y: shot.targetY });
          if (target.modifiers.includes('color_switch')) {
            const pal = this.levelSpec.colors;
            const curI = Math.max(0, pal.indexOf(target.color));
            target.color = pal[(curI + 1) % pal.length];
            this.eventQueue.push({
              type: 'boss_color_switch',
              nodeId: target.id,
              x: shot.targetX,
              y: shot.targetY,
              newColor: target.color,
            });
          }
        }

        // Color-Switching Boss shifts shield every 4 hits!
        if (target.isBoss && target.modifiers.includes('color_switch') && target.hp > 0) {
          target.bossHitsTaken++;
          if (target.bossHitsTaken % 4 === 0) {
            const pal = this.levelSpec.colors;
            const curI = Math.max(0, pal.indexOf(target.color));
            target.color = pal[(curI + 1) % pal.length];
            this.eventQueue.push({
              type: 'boss_color_switch',
              nodeId: target.id,
              x: shot.targetX,
              y: shot.targetY,
              newColor: target.color,
            });
          }
        }

        const killed = target.hp <= 0;

        if (killed) {
          if (this.focusTargetId === target.id) this.focusTargetId = null;
          const wasRainbowCharge = target.modifiers.includes('rainbow_charge');
          const wasKeyCarrier = target.modifiers.includes('key_carrier');
          const wasBombTimer = target.modifiers.includes('bomb_timer') && (target.bombTimer ?? 0) > 0;

          this.nodes = this.nodes.filter((n) => n.id !== target.id);
          this.poppedCount++;
          this.combo++;
          this.comboTimer = 2.6;
          this.maxCombo = Math.max(this.maxCombo, this.combo);
          this.score += (target.isBoss ? 240 : 30) + Math.min(120, this.combo * 6);

          if (target.isBoss) this.hitStopTimer = Math.max(this.hitStopTimer, 0.06);
          if (this.poppedCount >= this.frostMeltGoal) this.shatterFrostIfSealed(false);

          // 🔑 Key Carrier Pop -> Unlocks the first Padlocked heavy cannon on the 2D Grid (or legacy queue)!
          if (wasKeyCarrier) {
            if (this.isGridMode) {
              const locked = this.gridCannons.find((c) => c.padlocked);
              if (locked) {
                locked.padlocked = false;
                locked.spawnAnim = 1.0;
                this.eventQueue.push({
                  type: 'key_unlock',
                  columnIndex: 0,
                  cannonId: locked.id,
                  fromX: shot.targetX,
                  fromY: shot.targetY,
                  color: locked.color,
                });
              }
            } else {
              let unlockedCol = -1;
              let unlockedColor: PetColor = target.color;
              for (let pass = 0; pass < 2 && unlockedCol < 0; pass++) {
                for (let c = 0; c < this.columns.length; c++) {
                  const col = this.columns[c];
                  const startD = pass === 0 ? 0 : 1;
                  const endD = pass === 0 ? Math.min(1, col.length) : col.length;
                  for (let d = startD; d < endD; d++) {
                    if (col[d].padlocked) {
                      col[d].padlocked = false;
                      col[d].trait = (col[d].unlockAfterDeploys ?? 0) > 0 ? 'counter_lock' : 'normal';
                      unlockedCol = c;
                      unlockedColor = col[d].color;
                      break;
                    }
                  }
                  if (unlockedCol >= 0) break;
                }
              }
              if (unlockedCol >= 0) {
                this.eventQueue.push({
                  type: 'key_unlock',
                  columnIndex: unlockedCol,
                  fromX: shot.targetX,
                  fromY: shot.targetY,
                  color: unlockedColor,
                });
              }
            }
          }

          // 💣 Bomb Defuse Reward (1:1-safe!) -> Massive -220px Zuma Shockwave Pushback + 2.0s Freeze-Slowdown!
          if (wasBombTimer) {
            if (this.nodes.length > 0) {
              const leadNow = this.nodes[0].dist;
              const pushBack = Math.min(220, Math.max(0, leadNow - 110));
              if (pushBack > 0) {
                for (const n of this.nodes) {
                  n.dist -= pushBack;
                }
              }
            }
            this.bombSlowTimer = Math.max(this.bombSlowTimer, 2.0);
            this.score += 120;
            this.hitStopTimer = Math.max(this.hitStopTimer, 0.08);
            this.eventQueue.push({ type: 'bomb_defuse', x: shot.targetX, y: shot.targetY, splashKills: 0 });
          }

          // Rainbow Star Pet (1:1-safe!) -> 3.0s Hyper-Fire Overdrive (1.75x rapid-fire across ALL active blasters!)
          if (wasRainbowCharge) {
            this.overdriveTimer = Math.max(this.overdriveTimer, 3.0);
            let targetSlotIdx = 0;
            for (const s of this.slots) {
              if (s) {
                s.popIn = Math.max(s.popIn, 0.85);
                targetSlotIdx = s.slotIndex;
              }
            }
            this.eventQueue.push({
              type: 'rainbow_charge',
              slotIndex: targetSlotIdx,
              x: shot.targetX,
              y: shot.targetY,
              bonusAmmo: 0,
            });
          }
        } else {
          this.score += 15;
        }

        this.eventQueue.push({
          type: 'hit',
          nodeId: target.id,
          x: shot.targetX,
          y: shot.targetY,
          color: target.color,
          isBoss: target.isBoss,
          killed,
          combo: this.combo,
          damage: dealt,
          isCrit: shot.level >= 2,
        });
      }
    }
    this.shots = remaining;
  }

  private ensureQueueNeverDry(): void {
    if (this.nodes.length === 0) return;
    // Strict 1:1 Conservation Check: account for ALL ammo sources including in-flight shots!
    // On every 1:1-conserved level, diff[c] === 0 on every tick, so NO phantom cannon is EVER conjured.
    const audit = this.getPerColorConservationAudit();
    let deficitColor: PetColor | null = null;
    let deficitAmount = 0;
    for (const c of this.levelSpec.colors) {
      const deficit = audit.trackHp[c] - audit.totalAmmo[c];
      if (deficit > 0) {
        deficitColor = c;
        deficitAmount = deficit;
        break;
      }
    }
    if (!deficitColor || deficitAmount <= 0) return;

    // Anti-deadlock fallback ONLY if a non-standard/custom test level genuinely lacks ammo for a color
    if (this.isGridMode) {
      const occ = new Set<string>();
      for (const g of this.gridGarages) occ.add(`${g.row},${g.col}`);
      for (const gc of this.gridCannons) for (const cell of getSpecCells(gc)) occ.add(`${cell.r},${cell.c}`);
      for (let r = 0; r < this.gridRows; r++) {
        for (let c = 0; c < this.gridCols; c++) {
          if (!occ.has(`${r},${c}`)) {
            this.gridCannons.push({
              id: this.nextId++,
              color: deficitColor,
              ammo: deficitAmount,
              row: r,
              col: c,
              dir: r === 0 ? 'up' : c === 0 ? 'left' : 'right',
              length: 1,
              mysteryHidden: false,
              iceCount: 0,
              linkedId: null,
              padlocked: false,
              bumpAnim: 0,
              spawnAnim: 1.0,
            });
            return;
          }
        }
      }
      return;
    }

    const targetCol = this.columns.findIndex((c) => c.length === 0);
    this.columns[targetCol >= 0 ? targetCol : 0].unshift({
      id: this.nextId++,
      color: deficitColor,
      ammo: deficitAmount,
      trait: 'normal',
      mysteryHidden: false,
      ribbonLinkedNext: false,
    });
  }

  computeStarsEarned(): number {
    if (this.revivesUsed > 0) return this.mergesThisLevel >= 2 ? 2 : 1;
    if (this.maxDangerRatio < 0.85 || this.mergesThisLevel >= 2) return 3;
    return 2;
  }

  private checkWin(): void {
    if (this.nodes.length === 0 && this.shots.length === 0 && this.phase === 'playing') {
      this.phase = 'won';
      this.dangerRatio = 0;
      const earnedStars = this.computeStarsEarned();
      this.lastWinStars = earnedStars;
      this.eventQueue.push({
        type: 'win',
        levelId: this.levelSpec.id,
        starsEarned: earnedStars,
        coinsEarned: this.levelSpec.rewardCoins,
        unlockedCharmId: this.levelSpec.rewardCharmId,
      });
    }
  }

  private checkDangerAndLoss(): void {
    if (this.nodes.length === 0) {
      this.dangerRatio = 0;
      return;
    }
    const leadDist = this.nodes[0].dist;
    this.dangerRatio = Math.max(0, Math.min(1, leadDist / this.spline.totalLength));
    if (this.dangerRatio > this.maxDangerRatio) this.maxDangerRatio = this.dangerRatio;
    if (this.dangerRatio >= 0.78 && !this.dangerAlerted) {
      this.dangerAlerted = true;
      this.eventQueue.push({ type: 'danger', ratio: this.dangerRatio });
    } else if (this.dangerRatio < 0.72) {
      this.dangerAlerted = false;
    }

    if (leadDist >= this.spline.totalLength - 12) {
      this.phase = 'crisis';
      this.eventQueue.push({ type: 'crisis', levelId: this.levelSpec.id });
    }
  }

  debugTriggerInstantMerge(): boolean {
    if (this.phase !== 'playing') return false;
    const color = this.nodes[0]?.color ?? 'pink';
    const picked: number[] = [];
    for (let i = 0; i < this.slots.length && picked.length < 3; i++) {
      if (!this.isSlotLocked(i) && !this.slots[i]) picked.push(i);
    }
    for (let i = 0; i < this.slots.length && picked.length < 3; i++) {
      if (!this.isSlotLocked(i) && !picked.includes(i)) picked.push(i);
    }
    for (const idx of picked.slice(0, 3)) {
      this.slots[idx] = {
        id: this.nextId++,
        slotIndex: idx,
        color,
        level: 1,
        ammo: 6,
        maxAmmo: 6,
        fireCooldown: 0.2,
        recoil: 0,
        popIn: 1,
        aimAngle: 0,
      };
    }
    return this.tryResolveMerges();
  }

  /** Exact per-color conservation snapshot for automated audits & regression tests. */
  getPerColorConservationAudit(): {
    trackHp: Record<PetColor, number>;
    totalAmmo: Record<PetColor, number>;
    diff: Record<PetColor, number>;
    isExact: boolean;
  } {
    const trackHp: Record<PetColor, number> = { pink: 0, blue: 0, gold: 0, mint: 0, purple: 0 };
    const totalAmmo: Record<PetColor, number> = { pink: 0, blue: 0, gold: 0, mint: 0, purple: 0 };
    for (const n of this.nodes) {
      if (n.hp > 0) trackHp[n.color] += n.hp;
    }
    for (const c of this.gridCannons) totalAmmo[c.color] += c.ammo;
    for (const g of this.gridGarages) for (const q of g.queue) totalAmmo[q.color] += q.ammo;
    for (const col of this.columns) for (const q of col) totalAmmo[q.color] += q.ammo;
    const addBlaster = (b: ActiveBlaster | null) => {
      if (!b || b.ammo <= 0) return;
      if (b.level === 3 && b.colorPool) {
        for (const [k, v] of Object.entries(b.colorPool)) {
          totalAmmo[k as PetColor] += v ?? 0;
        }
      } else {
        totalAmmo[b.color] += b.ammo;
      }
    };
    for (const s of this.slots) addBlaster(s);
    addBlaster(this.holdSlot);
    for (const sh of this.shots) totalAmmo[sh.color] += sh.damage;

    const diff: Record<PetColor, number> = {
      pink: totalAmmo.pink - trackHp.pink,
      blue: totalAmmo.blue - trackHp.blue,
      gold: totalAmmo.gold - trackHp.gold,
      mint: totalAmmo.mint - trackHp.mint,
      purple: totalAmmo.purple - trackHp.purple,
    };
    const isExact = Object.values(diff).every((d) => d === 0);
    return { trackHp, totalAmmo, diff, isExact };
  }

  /** GM 专用：瞬间清空剩余萌宠并按 3 星正常结算本关（仅由受门控的 GM 控制台调用） */
  gmInstantWin(): boolean {
    if (this.phase !== 'playing') return false;
    this.poppedCount = this.totalNodesInLevel;
    this.poppedUnits = this.totalUnitsInLevel;
    this.nodes = [];
    this.shots = [];
    this.gridCannons = [];
    for (const g of this.gridGarages) g.queue = [];
    this.slots.fill(null);
    this.holdSlot = null;
    this.dangerRatio = 0;
    this.phase = 'won';
    this.lastWinStars = 3;
    this.eventQueue.push({
      type: 'win',
      levelId: this.levelSpec.id,
      starsEarned: 3,
      coinsEarned: this.levelSpec.rewardCoins,
      unlockedCharmId: this.levelSpec.rewardCharmId,
    });
    return true;
  }
}
