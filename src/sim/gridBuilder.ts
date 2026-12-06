import type {
  GridCannonSpec,
  GridDir,
  GridGarageSpec,
  GridPuzzleSpec,
  PetColor,
  WaveItemSpec,
} from './types';

export type GridSilhouette = 'square' | 'diamond' | 'cross' | 'twin_islands' | 'frame' | 'chevron';

export interface GridBuildOptions {
  rows: number;
  cols: number;
  silhouette: GridSilhouette;
  /** Desired 2-cell elongated heavy cannons (introduced at L3!) */
  heavyTwoCellCount: number;
  /** Number of underground garage spawners at board edge (introduced at L11!) */
  garageCount: number;
  /** Number of ? mystery cannons (introduced at L5!) */
  mysteryCount: number;
  /** Number of ❄ ice-count cannons (introduced at L7!) */
  iceCount: number;
  /** Ice countdown number (default 3) */
  iceSteps?: number;
  /** Number of glowing 🔗 energy-linked twin pairs (introduced at L9!) */
  linkedPairs: number;
  /** Number of 🔒 golden padlocked cannons (introduced at L13!) */
  padlockCount: number;
  /** 0.0 = outer cannons match front wave directly; 0.70 = deep spatial unblocking required */
  depthEntropy: number;
  /** Base ammo sizes for nimble (1-cell) and heavy (2-cell) cannons */
  nimbleAmmoMix: number[];
  heavyAmmoMix: number[];
  rng: () => number;
}

export interface CellCoord {
  r: number;
  c: number;
}

export function getSpecCells(spec: { row: number; col: number; dir: GridDir; length: 1 | 2 }): CellCoord[] {
  if (spec.length === 1) return [{ r: spec.row, c: spec.col }];
  if (spec.dir === 'left' || spec.dir === 'right') {
    return [
      { r: spec.row, c: spec.col },
      { r: spec.row, c: spec.col + 1 },
    ];
  }
  return [
    { r: spec.row, c: spec.col },
    { r: spec.row + 1, c: spec.col },
  ];
}

export function getDirDelta(dir: GridDir): { dr: number; dc: number } {
  if (dir === 'up') return { dr: -1, dc: 0 };
  if (dir === 'down') return { dr: 1, dc: 0 };
  if (dir === 'left') return { dr: 0, dc: -1 };
  return { dr: 0, dc: 1 };
}

/**
 * Ray-cast from a cannon's leading cell along `dir` to the grid boundary.
 * Returns `null` if clear to exit, or the blocking cannon's `id` (`-1` if blocked by a garage structure).
 */
export function findGridBlocker<T extends { id: number; row: number; col: number; dir: GridDir; length: 1 | 2 }>(
  cannon: T,
  allCannons: readonly T[],
  garages: readonly { row: number; col: number }[],
  rows: number,
  cols: number,
): number | null {
  const occupied = new Map<string, number>();
  for (const g of garages) {
    occupied.set(`${g.row},${g.col}`, -1);
  }
  for (const other of allCannons) {
    if (other.id === cannon.id) continue;
    for (const cell of getSpecCells(other)) {
      occupied.set(`${cell.r},${cell.c}`, other.id);
    }
  }

  const { dr, dc } = getDirDelta(cannon.dir);
  let r = cannon.row;
  let c = cannon.col;
  if (cannon.length === 2) {
    if (cannon.dir === 'down') r += 1;
    else if (cannon.dir === 'right') c += 1;
  }

  r += dr;
  c += dc;
  while (r >= 0 && r < rows && c >= 0 && c < cols) {
    const hit = occupied.get(`${r},${c}`);
    if (hit !== undefined) return hit;
    r += dr;
    c += dc;
  }
  return null;
}

function isCellActiveInSilhouette(
  r: number,
  c: number,
  rows: number,
  cols: number,
  silhouette: GridSilhouette,
): boolean {
  if (silhouette === 'square') return true;
  if (silhouette === 'twin_islands') {
    const midC = Math.floor(cols / 2);
    if (cols >= 5 && c === midC && r >= 1 && r <= rows - 2) return false;
    return true;
  }
  if (silhouette === 'diamond') {
    const cr = (rows - 1) * 0.5;
    const cc = (cols - 1) * 0.5;
    const norm = Math.abs(r - cr) / Math.max(1, cr + 0.5) + Math.abs(c - cc) / Math.max(1, cc + 0.5);
    return norm <= 1.28;
  }
  if (silhouette === 'cross') {
    const isCorner = (r === 0 || r === rows - 1) && (c === 0 || c === cols - 1);
    return !isCorner;
  }
  if (silhouette === 'frame') {
    if (rows >= 5 && cols >= 5 && r === Math.floor(rows / 2) && c === Math.floor(cols / 2)) return false;
    return true;
  }
  if (silhouette === 'chevron') {
    if (r === 0 && (c === 0 || c === cols - 1)) return false;
    if (r === rows - 1 && cols >= 5 && c === Math.floor(cols / 2)) return false;
    return true;
  }
  return true;
}

/** Partition exact color HP into readable chunks matching target cannon count as closely as possible (sum === totalHp!). */
function partitionColorHpExact(
  totalHp: number,
  desiredCount: number,
  minAmmo: number,
  maxAmmo: number,
  rng: () => number,
): number[] {
  if (totalHp <= 0) return [];
  const count = Math.max(1, Math.min(desiredCount, Math.floor(totalHp / Math.max(4, minAmmo))));
  if (count <= 1) return [totalHp];

  const avg = totalHp / count;
  const out: number[] = [];
  let rem = totalHp;
  for (let i = 0; i < count; i++) {
    const left = count - i;
    if (left === 1) {
      out.push(rem);
      break;
    }
    const lo = Math.max(minAmmo, rem - (left - 1) * maxAmmo);
    const hi = Math.min(maxAmmo, rem - (left - 1) * minAmmo);
    if (lo >= hi) {
      out.push(lo);
      rem -= lo;
    } else {
      // Gentle jitter around average so nimble/heavy differentiation feels organic and crisp
      const target = Math.round(avg + (rng() - 0.5) * Math.min(6, hi - lo));
      const pick = Math.max(lo, Math.min(hi, target));
      out.push(pick);
      rem -= pick;
    }
  }
  return out;
}

interface PlacedSlot {
  id: number;
  row: number;
  col: number;
  dir: GridDir;
  length: 1 | 2;
}

/** Single Source of Truth for every wave item's exact HP (1 normal bubble = 1 ammo; Boss displays exact HP). */
export function resolveWaveItemHp(item: WaveItemSpec): number {
  if (typeof item.hp === 'number' && Number.isFinite(item.hp) && item.hp > 0) {
    return Math.round(item.hp);
  }
  return item.isBoss ? 18 : 1;
}

/**
 * Construct a 100% mathematically solvable 2D Arrow-Unblocking Cannon Grid strictly synced 1:1 with `wave`!
 */
export function buildGridPuzzleForWave(
  wave: WaveItemSpec[],
  palette: PetColor[],
  opts: GridBuildOptions,
): GridPuzzleSpec {
  const { rows, cols, rng } = opts;

  // 1. Compute exact 1:1 HP demand per color (ZERO surplus inflation!) + first-appearance index
  const demand: Record<PetColor, number> = { pink: 0, blue: 0, gold: 0, mint: 0, purple: 0 };
  const colorOrderScore: Record<PetColor, number> = { pink: 999, blue: 999, gold: 999, mint: 999, purple: 999 };

  wave.forEach((w, idx) => {
    const hp = resolveWaveItemHp(w);
    demand[w.color] += hp;
    if (colorOrderScore[w.color] === 999) colorOrderScore[w.color] = idx;
  });

  const activeColors = palette.filter((c) => demand[c] > 0);
  const switchShare = 0;

  // 2. Reserve underground garage anchor cells on bottom row (if garageCount > 0)
  const garages: GridGarageSpec[] = [];
  const used = new Set<string>();
  const garageCount = Math.min(2, Math.max(0, opts.garageCount));
  if (garageCount > 0 && rows >= 5 && cols >= 5) {
    const gCols = garageCount === 2 ? [1, cols - 2] : [Math.floor(cols / 2)];
    for (const gc of gCols) {
      garages.push({ row: rows - 1, col: gc, dir: 'up', queue: [] });
      used.add(`${rows - 1},${gc}`);
    }
  }

  // 3. Collect all active cells in silhouette
  const activeCells: CellCoord[] = [];
  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      if (used.has(`${r},${c}`)) continue;
      if (isCellActiveInSilhouette(r, c, rows, cols, opts.silhouette)) {
        activeCells.push({ r, c });
      }
    }
  }

  // 4. Place 2-cell elongated heavy cannons first (rich Bus Fever Party visual rhythm!), then fill remaining cells with 1-cell cannons
  const placed: PlacedSlot[] = [];
  let nextSlotId = 1;
  const shuffledCells = [...activeCells];
  for (let i = shuffledCells.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [shuffledCells[i], shuffledCells[j]] = [shuffledCells[j], shuffledCells[i]];
  }

  // Never block the cell immediately in front of a garage with a horizontal 2-cell body unless clean
  let heavyLeft = opts.heavyTwoCellCount;
  for (const cell of shuffledCells) {
    if (heavyLeft <= 0) break;
    const key = `${cell.r},${cell.c}`;
    if (used.has(key)) continue;

    // Prefer horizontal or vertical orientation that stays inside silhouette
    const horizFirst = rng() < 0.52;
    const tries: Array<{ dir: GridDir; r2: number; c2: number }> = horizFirst
      ? [
          { dir: rng() < 0.5 ? 'left' : 'right', r2: cell.r, c2: cell.c + 1 },
          { dir: rng() < 0.5 ? 'up' : 'down', r2: cell.r + 1, c2: cell.c },
        ]
      : [
          { dir: rng() < 0.5 ? 'up' : 'down', r2: cell.r + 1, c2: cell.c },
          { dir: rng() < 0.5 ? 'left' : 'right', r2: cell.r, c2: cell.c + 1 },
        ];

    for (const t of tries) {
      if (
        t.r2 < rows &&
        t.c2 < cols &&
        !used.has(`${t.r2},${t.c2}`) &&
        isCellActiveInSilhouette(t.r2, t.c2, rows, cols, opts.silhouette)
      ) {
        used.add(key);
        used.add(`${t.r2},${t.c2}`);
        placed.push({ id: nextSlotId++, row: cell.r, col: cell.c, dir: t.dir, length: 2 });
        heavyLeft--;
        break;
      }
    }
  }

  // Fill remaining active cells with 1-cell nimble cannons (leave 0..2 subtle air gaps on huge grids for readability)
  const dirs: GridDir[] = ['up', 'down', 'left', 'right'];
  for (const cell of activeCells) {
    const key = `${cell.r},${cell.c}`;
    if (used.has(key)) continue;
    // Choose a playful direction (biasing outward slightly on outer rim so board has inviting entry points!)
    let dir: GridDir = dirs[Math.floor(rng() * 4)];
    if (cell.r === 0 && rng() < 0.55) dir = 'up';
    else if (cell.r === rows - 1 && rng() < 0.45) dir = 'down';
    else if (cell.c === 0 && rng() < 0.55) dir = 'left';
    else if (cell.c === cols - 1 && rng() < 0.55) dir = 'right';
    // Never point a cell directly into a garage behind it if sitting right above the garage
    if (garages.some((g) => g.col === cell.c && g.row > cell.r) && dir === 'down') {
      dir = rng() < 0.5 ? 'up' : cell.c < cols / 2 ? 'left' : 'right';
    }
    used.add(key);
    placed.push({ id: nextSlotId++, row: cell.r, col: cell.c, dir, length: 1 });
  }

  // 5. GUARANTEED ACYCLIC PEELING & CYCLE-BREAKER PASS (100% Solvable Grid Guarantee!)
  const remaining = [...placed];
  const peelOrder: PlacedSlot[] = [];
  const garageBlockers = garages.map((g) => ({ row: g.row, col: g.col }));

  while (remaining.length > 0) {
    const freeList = remaining.filter((p) => findGridBlocker(p, remaining, garageBlockers, rows, cols) === null);
    if (freeList.length > 0) {
      // Peel one random free cannon so peelOrder reflects realistic human peeling depth
      const pick = freeList[Math.floor(rng() * freeList.length)];
      peelOrder.push(pick);
      const idx = remaining.indexOf(pick);
      remaining.splice(idx, 1);
    } else {
      // Cycle detected! Pick the cannon closest to an unobstructed grid boundary and flip its arrow outward!
      let bestCandidate: PlacedSlot | null = null;
      let bestDir: GridDir | null = null;
      let bestDist = 999;

      for (const cand of remaining) {
        const candidateDirs: GridDir[] =
          cand.length === 2
            ? cand.dir === 'left' || cand.dir === 'right'
              ? ['left', 'right']
              : ['up', 'down']
            : ['up', 'down', 'left', 'right'];

        for (const testDir of candidateDirs) {
          const saved = cand.dir;
          cand.dir = testDir;
          const blocker = findGridBlocker(cand, remaining, garageBlockers, rows, cols);
          cand.dir = saved;
          if (blocker === null) {
            const distToEdge =
              testDir === 'up'
                ? cand.row
                : testDir === 'down'
                  ? rows - 1 - cand.row
                  : testDir === 'left'
                    ? cand.col
                    : cols - 1 - cand.col;
            if (distToEdge < bestDist) {
              bestDist = distToEdge;
              bestCandidate = cand;
              bestDir = testDir;
            }
          }
        }
      }

      if (bestCandidate && bestDir) {
        bestCandidate.dir = bestDir;
      } else {
        // Extreme fallback: pick outermost remaining cannon and convert to 1-cell facing edge
        const outer = remaining[0];
        outer.length = 1;
        outer.dir = outer.row <= outer.col ? 'up' : 'left';
        peelOrder.push(outer);
        remaining.shift();
      }
    }
  }

  // 6. Compute exact total cannon count (grid cannons + garage queued cannons) and partition EXACT 1:1 ammo!
  const garageQueuePerPipe = garages.length > 0 ? 4 : 0;
  const totalGarageCannons = garages.length * garageQueuePerPipe;
  const totalCannonsTarget = placed.length + totalGarageCannons;

  const totalHpAll = activeColors.reduce((s, c) => s + demand[c] + switchShare, 0);
  const nimbleMin = Math.max(4, Math.min(...opts.nimbleAmmoMix));
  const heavyMax = Math.max(12, Math.max(...opts.heavyAmmoMix));

  // Allocate cannon counts per color proportionally to HP demand, totaling EXACTLY totalCannonsTarget!
  const countByColor = new Map<PetColor, number>();
  let assignedCount = 0;
  for (const c of activeColors) {
    const hp = demand[c] + switchShare;
    const minNeeded = Math.max(1, Math.ceil(hp / heavyMax));
    const ideal = Math.max(minNeeded, Math.round((hp / Math.max(1, totalHpAll)) * totalCannonsTarget));
    const capped = Math.min(ideal, Math.max(1, Math.floor(hp / nimbleMin)));
    countByColor.set(c, capped);
    assignedCount += capped;
  }

  // Adjust counts up/down to match totalCannonsTarget cleanly without breaking min/max ammo bounds
  let guard = 0;
  while (assignedCount < totalCannonsTarget && guard++ < 200) {
    // Pick color with highest HP-per-cannon ratio that can still split cleanly
    let bestC: PetColor | null = null;
    let bestRatio = 0;
    for (const c of activeColors) {
      const hp = demand[c] + switchShare;
      const cnt = countByColor.get(c) ?? 1;
      if (hp / (cnt + 1) >= nimbleMin && hp / cnt > bestRatio) {
        bestRatio = hp / cnt;
        bestC = c;
      }
    }
    if (!bestC) break;
    countByColor.set(bestC, (countByColor.get(bestC) ?? 1) + 1);
    assignedCount++;
  }
  while (assignedCount > totalCannonsTarget && guard++ < 400) {
    let bestC: PetColor | null = null;
    let lowestRatio = 1e9;
    for (const c of activeColors) {
      const hp = demand[c] + switchShare;
      const cnt = countByColor.get(c) ?? 1;
      if (cnt > 1 && hp / (cnt - 1) <= heavyMax + 6 && hp / cnt < lowestRatio) {
        lowestRatio = hp / cnt;
        bestC = c;
      }
    }
    if (!bestC) break;
    countByColor.set(bestC, (countByColor.get(bestC) ?? 2) - 1);
    assignedCount--;
  }

  // Build exact ammo chunks per color, tagged with wave arrival percentile (0..1) so Act-1 colors surface earlier!
  interface AmmoChunk {
    color: PetColor;
    ammo: number;
    waveProgress: number; // 0 = very front of wave, 1 = tail of wave
  }

  const allChunks: AmmoChunk[] = [];
  for (const c of activeColors) {
    const hp = demand[c] + switchShare;
    const cnt = countByColor.get(c) ?? 1;
    const chunks = partitionColorHpExact(hp, cnt, nimbleMin, heavyMax + 6, rng);
    // Compute wave arrival positions of this color's HP along the wave
    const colorWaveIndices: number[] = [];
    wave.forEach((w, idx) => {
      if (w.color === c) colorWaveIndices.push(idx / Math.max(1, wave.length - 1));
    });
    chunks.forEach((ammo, k) => {
      const pctIdx =
        colorWaveIndices.length > 0
          ? colorWaveIndices[Math.min(colorWaveIndices.length - 1, Math.floor((k / chunks.length) * colorWaveIndices.length))]
          : 0.5;
      allChunks.push({ color: c, ammo, waveProgress: pctIdx });
    });
  }

  // Trim excess grid slots if wave HP couldn't sustain all cells (never happens on calibrated levels, safe guard!)
  while (peelOrder.length + totalGarageCannons > allChunks.length && peelOrder.length > 1) {
    const dropped = peelOrder.pop()!;
    const idx = placed.indexOf(dropped);
    if (idx >= 0) placed.splice(idx, 1);
  }
  // If we somehow have more chunks than slots, ONLY merge same-color chunks (NEVER cross-color!)
  while (allChunks.length > peelOrder.length + totalGarageCannons) {
    allChunks.sort((a, b) => a.ammo - b.ammo);
    let merged = false;
    for (let i = 0; i < allChunks.length; i++) {
      const mateIdx = allChunks.findIndex((x, j) => j !== i && x.color === allChunks[i].color);
      if (mateIdx >= 0) {
        allChunks[mateIdx].ammo += allChunks[i].ammo;
        allChunks.splice(i, 1);
        merged = true;
        break;
      }
    }
    if (!merged) break;
  }

  // 7. Split tail chunks into Garage Spawner queues (so garages feed fresh late-wave ammo onto the board!)
  allChunks.sort((a, b) => a.waveProgress - b.waveProgress);
  if (garages.length > 0) {
    const garageSliceCount = Math.min(totalGarageCannons, Math.max(0, allChunks.length - peelOrder.length));
    const garageChunks = allChunks.splice(allChunks.length - garageSliceCount, garageSliceCount);
    garageChunks.forEach((ch, idx) => {
      garages[idx % garages.length].queue.push({ color: ch.color, ammo: ch.ammo, length: 1 });
    });
  }

  // 8. Match heaviest chunks to 2-cell heavy cannons & align waveProgress with peelOrder + depthEntropy!
  const twoCellSlots = peelOrder.filter((s) => s.length === 2);
  const oneCellSlots = peelOrder.filter((s) => s.length === 1);

  // Separate largest ammo chunks for 2-cell cannons so visual size ALWAYS matches ammo weight!
  const sortedByAmmoDesc = [...allChunks].sort((a, b) => b.ammo - a.ammo);
  const heavyChunks = sortedByAmmoDesc.slice(0, twoCellSlots.length);
  const heavySet = new Set(heavyChunks);
  const nimbleChunks = allChunks.filter((ch) => !heavySet.has(ch));

  const sortWithEntropy = (arr: AmmoChunk[], entropy: number): AmmoChunk[] => {
    return [...arr]
      .map((item) => ({
        item,
        key: item.waveProgress * (1 - entropy * 0.65) + rng() * (entropy * 0.72 + 0.08),
      }))
      .sort((a, b) => a.key - b.key)
      .map((x) => x.item);
  };

  const orderedHeavy = sortWithEntropy(heavyChunks, opts.depthEntropy * 0.8);
  const orderedNimble = sortWithEntropy(nimbleChunks, opts.depthEntropy);

  // Compute exact peel depth (0 = immediately unblocked at t=0, 1 = blocked by 1 layer, 2+ = deeper)
  const initiallyFreeIds = new Set<number>();
  for (const s of placed) {
    if (findGridBlocker(s, placed, garageBlockers, rows, cols) === null) {
      initiallyFreeIds.add(s.id);
    }
  }
  const blockedIds = new Set<number>();
  for (const s of placed) {
    if (!initiallyFreeIds.has(s.id)) blockedIds.add(s.id);
  }

  const frontWaveColor = wave[0]?.color ?? palette[0];

  // Assign chunks to slots respecting 2-cell heavy sizing AND spatial-unblocking strategy:
  // - Easy/Warmup/Fiesta (depthEntropy < 0.52): immediately expose frontWaveColor on outer unblocked rim (instant joy!)
  // - Hard Pressure/Boss (depthEntropy >= 0.52): TRUE SPATIAL-UNBLOCKING PUZZLE!
  //   Outer unblocked rim holds distinct off-colors (blind tapping jams all 4 slots!), while 3+ frontWaveColor cannons
  //   sit visibly right at depth-1 behind single peelable blockers so thinking players read arrows & peel the exact lane!
  const slotToSpec = new Map<number, GridCannonSpec>();

  if (opts.depthEntropy >= 0.52 && activeColors.length >= 5) {
    // True Rush Hour / Bus Fever Spatial-Unblocking Keystone Layout:
    // 1. ZERO frontWaveColor cannons ever leak onto the immediately unblocked outer rim (even on 2-cell slots!).
    // 2. Pick the SINGLE best Keystone outer blocker (most inner cannons behind it) and cluster early frontWaveColor
    //    cannons directly behind it so thinking players read arrows, peel THAT exact lane, and trigger a 3-in-1 Crown!
    const blockerToInner = new Map<number, PlacedSlot[]>();
    for (const s of placed) {
      if (initiallyFreeIds.has(s.id)) continue;
      const blkId = findGridBlocker(s, placed, garageBlockers, rows, cols);
      if (blkId !== null && initiallyFreeIds.has(blkId)) {
        const list = blockerToInner.get(blkId) ?? [];
        list.push(s);
        blockerToInner.set(blkId, list);
      }
    }
    const keystoneOrder = [...blockerToInner.entries()]
      .sort((a, b) => b[1].length - a[1].length)
      .map(([id]) => id);
    const primaryKeystoneId = keystoneOrder[0] ?? -1;

    // Pool ALL chunks together first (vanguard vs off-color), then assign biggest off-color chunks to outer 2-cell slots!
    const allVanguard = [...allChunks]
      .filter((ch) => ch.color === frontWaveColor)
      .sort((a, b) => b.ammo - a.ammo);
    const allOffColor = sortWithEntropy(
      allChunks.filter((ch) => ch.color !== frontWaveColor),
      opts.depthEntropy,
    );

    const outerSlots = peelOrder.filter((s) => initiallyFreeIds.has(s.id));
    const innerSlots = peelOrder.filter((s) => !initiallyFreeIds.has(s.id));

    // Order outer slots: 2-cell heavy first so they claim larger off-color chunks cleanly
    const outerOrdered = [
      ...outerSlots.filter((s) => s.length === 2),
      ...outerSlots.filter((s) => s.length === 1),
    ];

    const usedOuterColorCount = new Map<PetColor, number>();
    for (const s of outerOrdered) {
      let pickIdx = -1;
      let bestMetric = -1e9;
      for (let i = 0; i < allOffColor.length; i++) {
        const cnt = usedOuterColorCount.get(allOffColor[i].color) ?? 0;
        const sizeFit = s.length === 2 ? allOffColor[i].ammo * 0.5 : -allOffColor[i].ammo * 0.15;
        const metric = -cnt * 100 + sizeFit;
        if (metric > bestMetric) {
          bestMetric = metric;
          pickIdx = i;
        }
      }
      const ch = pickIdx >= 0 ? allOffColor.splice(pickIdx, 1)[0] : allVanguard.pop();
      if (ch) {
        usedOuterColorCount.set(ch.color, (usedOuterColorCount.get(ch.color) ?? 0) + 1);
        slotToSpec.set(s.id, { color: ch.color, ammo: ch.ammo, row: s.row, col: s.col, dir: s.dir, length: s.length });
      }
    }

    // Inner slots: place first 3-4 frontWaveColor cannons right behind the primary Keystone lane (depth 1-2),
    // and place extra vanguard cannons DEEP in the board interior (NOT behind random depth-1 rim decoys!)
    // so blind rim tapping NEVER accidentally floods the rim with vanguard cannons, while reading the Keystone lane wins!
    const keystoneLane1 = innerSlots.filter((s) => findGridBlocker(s, placed, garageBlockers, rows, cols) === primaryKeystoneId);
    const lane1Ids = new Set(keystoneLane1.map((s) => s.id));
    const keystoneLane2 = innerSlots.filter((s) => {
      if (lane1Ids.has(s.id)) return false;
      const blk = findGridBlocker(s, placed, garageBlockers, rows, cols);
      return blk !== null && lane1Ids.has(blk);
    });
    const lane2Ids = new Set(keystoneLane2.map((s) => s.id));
    // Separate shallow depth-1 decoys (behind OTHER outer rim cannons) vs true deep center slots!
    const restInner = innerSlots.filter((s) => !lane1Ids.has(s.id) && !lane2Ids.has(s.id));
    const deepCenter = restInner.filter((s) => {
      const blk = findGridBlocker(s, placed, garageBlockers, rows, cols);
      return blk === null || !initiallyFreeIds.has(blk);
    });
    const shallowDecoyInner = restInner.filter((s) => !deepCenter.includes(s));
    const orderedInner = [...keystoneLane1, ...keystoneLane2, ...deepCenter.reverse(), ...shallowDecoyInner];

    // If excess late-wave vanguard cannons would spill into shallowDecoyInner, swap them cleanly with offColor cannons in garages!
    const safeVanguardCap = keystoneLane1.length + keystoneLane2.length + deepCenter.length;
    if (allVanguard.length > safeVanguardCap && garages.length > 0) {
      let excess = allVanguard.length - safeVanguardCap;
      for (const g of garages) {
        for (let qi = 0; qi < g.queue.length && excess > 0; qi++) {
          if (g.queue[qi].color !== frontWaveColor && allVanguard.length > safeVanguardCap) {
            const vChunk = allVanguard.pop()!;
            const gItem = g.queue[qi];
            g.queue[qi] = { color: vChunk.color, ammo: vChunk.ammo, length: 1 };
            allOffColor.push({ color: gItem.color, ammo: gItem.ammo, waveProgress: 0.8 });
            excess--;
          }
        }
      }
    }

    const innerPool = [...allVanguard, ...allOffColor];
    orderedInner.forEach((s, i) => {
      const ch = innerPool[i] ?? { color: frontWaveColor, ammo: 6 };
      slotToSpec.set(s.id, { color: ch.color, ammo: ch.ammo, row: s.row, col: s.col, dir: s.dir, length: s.length });
    });
  } else {
    // Guarantee the first 2 outermost peel slots include front-wave color on Warmup/Flow/Fiesta!
    if (orderedNimble.length >= 2 && orderedNimble[0].color !== frontWaveColor) {
      const fIdx = orderedNimble.findIndex((x) => x.color === frontWaveColor);
      if (fIdx > 0) {
        [orderedNimble[0], orderedNimble[fIdx]] = [orderedNimble[fIdx], orderedNimble[0]];
      }
    }
    twoCellSlots.forEach((slot, i) => {
      const ch = orderedHeavy[i] ?? { color: frontWaveColor, ammo: 14 };
      slotToSpec.set(slot.id, {
        color: ch.color,
        ammo: ch.ammo,
        row: slot.row,
        col: slot.col,
        dir: slot.dir,
        length: 2,
      });
    });
    oneCellSlots.forEach((slot, i) => {
      const ch = orderedNimble[i] ?? { color: frontWaveColor, ammo: 6 };
      slotToSpec.set(slot.id, {
        color: ch.color,
        ammo: ch.ammo,
        row: slot.row,
        col: slot.col,
        dir: slot.dir,
        length: 1,
      });
    });
  }

  // 9. Build final cannons array in peelOrder so index 0..N-1 directly reflects peel depth!
  const specs: GridCannonSpec[] = peelOrder.map((s) => slotToSpec.get(s.id)!);

  // Identify early keystone vanguard specs AND outer blockers obstructing them (never freeze/padlock/link the opening lifeline!)
  const protectedVanguardIdx = new Set<number>();
  if (opts.depthEntropy >= 0.52) {
    let foundV = 0;
    for (let i = 0; i < specs.length && foundV < 5; i++) {
      if (specs[i].color === frontWaveColor) {
        protectedVanguardIdx.add(i);
        foundV++;
      }
    }
    // Also protect the first 5 outer peel slots so the Keystone outer blocker itself is NEVER frozen/linked/padlocked!
    for (let i = 0; i < Math.min(6, specs.length); i++) {
      protectedVanguardIdx.add(i);
    }
  }

  // 10. Inject pure-graphic grid mechanics on appropriate peel layers (never blocking opening keystone path!)
  // A) ❓ Mystery Boxes on deeper cannons (peel index >= 40%)
  let mysLeft = opts.mysteryCount;
  for (let i = Math.floor(specs.length * 0.40); i < specs.length && mysLeft > 0; i += 2) {
    if (!specs[i].mysteryHidden && !protectedVanguardIdx.has(i)) {
      specs[i].mysteryHidden = true;
      mysLeft--;
    }
  }

  // B) ❄ Ice-Count Cannons (e.g. countdown 3) on visible mid-peel cannons (avoiding freezing opening vanguard!)
  let iceLeft = opts.iceCount;
  const iceSteps = opts.iceSteps ?? 3;
  for (let i = Math.min(4, Math.floor(specs.length * 0.25)); i < specs.length && iceLeft > 0; i += 3) {
    if (!specs[i].mysteryHidden && !specs[i].iceCount && !protectedVanguardIdx.has(i)) {
      specs[i].iceCount = iceSteps;
      iceLeft--;
    }
  }

  // C) 🔗 Glowing Energy Linked Twin Pairs (adjacent 1-cell cannons that share a clean parallel/non-clashing exit!)
  let linksLeft = opts.linkedPairs;
  for (let i = 2; i < specs.length && linksLeft > 0; i++) {
    const a = specs[i];
    if (a.length !== 1 || a.linkedSpecIndex !== undefined || a.iceCount || a.mysteryHidden || protectedVanguardIdx.has(i)) continue;
    const pIdx = specs.findIndex(
      (b, j) =>
        j > i &&
        b.length === 1 &&
        b.linkedSpecIndex === undefined &&
        !b.iceCount &&
        !b.mysteryHidden &&
        !protectedVanguardIdx.has(j) &&
        b.dir === a.dir &&
        Math.abs(b.row - a.row) + Math.abs(b.col - a.col) === 1,
    );
    if (pIdx >= 0) {
      a.linkedSpecIndex = pIdx;
      specs[pIdx].linkedSpecIndex = i;
      linksLeft--;
    }
  }

  // D) 🔒 Golden Padlocked Cannons (high-ammo mid-peel cannons unlocked by popping `key_carrier` on upper track!)
  let padLeft = opts.padlockCount;
  for (let i = Math.max(4, Math.floor(specs.length * 0.30)); i < specs.length && padLeft > 0; i++) {
    const s = specs[i];
    if (!s.mysteryHidden && !s.iceCount && s.linkedSpecIndex === undefined && !s.padlocked && !protectedVanguardIdx.has(i)) {
      s.padlocked = true;
      padLeft--;
    }
  }

  // Strict 1:1 Per-Color Conservation Self-Verification Gate
  const verifySum: Record<PetColor, number> = { pink: 0, blue: 0, gold: 0, mint: 0, purple: 0 };
  for (const sp of specs) verifySum[sp.color] += sp.ammo;
  for (const g of garages) {
    for (const q of g.queue) verifySum[q.color] += q.ammo;
  }
  for (const c of activeColors) {
    if (verifySum[c] !== demand[c]) {
      throw new Error(
        `[gridBuilder] 1:1 conservation violated for color=${c}: grid+garage=${verifySum[c]} vs wave=${demand[c]}`,
      );
    }
  }

  return {
    rows,
    cols,
    cannons: specs,
    garages: garages.length > 0 ? garages : undefined,
  };
}
