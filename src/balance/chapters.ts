// @size-exempt
/**
 * 《奶油捏捏消》v2.0.0 商业级 6 大主题章节 × 30 关 + 31+ 无尽赛季配置（2D 箭向疏通棋盘引擎）
 * 对标国际 Top-Grossing 精品（Bus Fever Party × Dragon Out × Pixel Flow）：
 * - 5 大主题甜点场景：草莓花园(Ch.1) → 樱花街角(Ch.2) → 海盐沙滩(Ch.3) → 雪顶布丁(Ch.4) → 极光星空(Ch.5-6)
 * - 7 大纯图形棋盘机制阶梯解锁（每 2 关一个惊喜，零文字堆砌）：
 *   L1: 4×4 14炮三合一 + 炸弹回撤(40s) -> L3: 2格箭向重炮 -> L4: 第5色香芋 + VIP空降解锁
 *   L5: ❓问号盲盒 + 狂暴大王 -> L7: ❄冰冻计数(3→2→1) + 颜色重排解锁 -> L9: 🔗能量连体双炮 + 双王
 *   L10: 百怪狂欢 + 彩虹清屏解锁 -> L11: 🚪地下车库出炮管道(↑4) -> L13: 🔑钥匙怪+🔒金锁重炮
 * - 严格 1:1 分色弹药守恒（全非变色关总弹量 === 轨道怪物总血量），经 4 档 2D 棋盘 Bot 校准！
 */
import { buildGridPuzzleForWave, type GridSilhouette } from '../sim/gridBuilder';
import type {
  ArenaThemeId,
  DiyCharmSpec,
  GridPuzzleSpec,
  LevelRole,
  LevelSpec,
  NodeModifier,
  PetColor,
  TrackLayoutId,
  WaveItemSpec,
} from '../sim/types';

export const DIY_CHARMS: readonly DiyCharmSpec[] = [
  {
    id: 'charm_macaron_cat',
    name: '草莓珍珠马卡龙猫',
    subtitle: '第 1 关手作藏品',
    asset: 'charm_macaron_cat',
    unlockLevel: 1,
    flavor: '手挤奶油霜裹着微闪草莓果冻猫，捏一下发出柔软噗叽声～',
  },
  {
    id: 'charm_star_bunny',
    name: '星光云朵奶霜兔',
    subtitle: '第 5 关章节典藏',
    asset: 'charm_star_bunny',
    unlockLevel: 5,
    flavor: '抱着柠檬小星星的苏打海盐兔，在云朵奶油上摇摇晃晃地打盹。',
  },
  {
    id: 'charm_pudding_duck',
    name: '焦糖布丁小黄鸭',
    subtitle: '第 10 关章节典藏',
    asset: 'charm_pudding_duck',
    unlockLevel: 10,
    flavor: 'Duang~ Duang~ 的蜂蜜布丁杯里住着金闪闪的糖果小鸭。',
  },
  {
    id: 'charm_unicorn_crown',
    name: '极光皇冠独角兽猫',
    subtitle: '第 15 关章节典藏',
    asset: 'charm_unicorn_crown',
    unlockLevel: 15,
    flavor: '幻彩极光滴胶搭配珍珠音乐盒底座，是奶油捏捏消镇店之宝！',
  },
] as const;

export interface ChapterMeta {
  id: number;
  name: string;
  themeId: ArenaThemeId;
  tagline: string;
  colors: PetColor[];
  columnCount: 3 | 4;
  nimbleAmmoMix: number[];
  heavyAmmoMix: number[];
  iceShellRatio: number;
  heavyArmorRatio: number;
  rainbowChargeRatio: number;
  frozenSlotsOnPressure: number;
  bossColorSwitch: boolean;
}

export const CHAPTERS: readonly ChapterMeta[] = [
  {
    id: 1,
    name: '草莓甜点花园',
    themeId: 'strawberry_garden',
    tagline: '箭向疏通 × 双格重炮 × 盲盒初体验',
    colors: ['pink', 'blue', 'gold', 'mint', 'purple'],
    columnCount: 4,
    nimbleAmmoMix: [5, 7, 9],
    heavyAmmoMix: [10, 14],
    iceShellRatio: 0.22,
    heavyArmorRatio: 0,
    rainbowChargeRatio: 0.05,
    frozenSlotsOnPressure: 1,
    bossColorSwitch: false,
  },
  {
    id: 2,
    name: '樱花和果子街',
    themeId: 'sakura_street',
    tagline: '冰冻计数 × 能量连体 × 双变色大王',
    colors: ['pink', 'blue', 'gold', 'mint', 'purple'],
    columnCount: 4,
    nimbleAmmoMix: [5, 7, 10],
    heavyAmmoMix: [12, 16],
    iceShellRatio: 0.24,
    heavyArmorRatio: 0.06,
    rainbowChargeRatio: 0.06,
    frozenSlotsOnPressure: 1,
    bossColorSwitch: true,
  },
  {
    id: 3,
    name: '海盐蓝莓沙滩',
    themeId: 'seasalt_beach',
    tagline: '地下出炮管道 × 钥匙金锁 × 重甲狂潮',
    colors: ['pink', 'blue', 'gold', 'mint', 'purple'],
    columnCount: 4,
    nimbleAmmoMix: [6, 8, 11],
    heavyAmmoMix: [13, 18],
    iceShellRatio: 0.26,
    heavyArmorRatio: 0.10,
    rainbowChargeRatio: 0.07,
    frozenSlotsOnPressure: 1,
    bossColorSwitch: true,
  },
  {
    id: 4,
    name: '雪顶焦糖布丁坊',
    themeId: 'snow_pudding',
    tagline: '双地下车库 × 7×6 大棋盘 × 极限控槽',
    colors: ['pink', 'blue', 'gold', 'mint', 'purple'],
    columnCount: 4,
    nimbleAmmoMix: [6, 9, 12],
    heavyAmmoMix: [14, 19],
    iceShellRatio: 0.28,
    heavyArmorRatio: 0.13,
    rainbowChargeRatio: 0.07,
    frozenSlotsOnPressure: 1,
    bossColorSwitch: true,
  },
  {
    id: 5,
    name: '极光水晶梦境',
    themeId: 'aurora_starlight',
    tagline: '7×7 大师棋盘 × 全机关交织 × 高能狂欢',
    colors: ['pink', 'blue', 'gold', 'mint', 'purple'],
    columnCount: 4,
    nimbleAmmoMix: [7, 10, 13],
    heavyAmmoMix: [15, 20],
    iceShellRatio: 0.30,
    heavyArmorRatio: 0.15,
    rainbowChargeRatio: 0.08,
    frozenSlotsOnPressure: 1,
    bossColorSwitch: true,
  },
  {
    id: 6,
    name: '星空皇家音乐盒',
    themeId: 'aurora_starlight',
    tagline: '巅峰 7×7 满配试炼 × 终极皇冠交响',
    colors: ['pink', 'blue', 'gold', 'mint', 'purple'],
    columnCount: 4,
    nimbleAmmoMix: [7, 10, 14],
    heavyAmmoMix: [16, 22],
    iceShellRatio: 0.32,
    heavyArmorRatio: 0.17,
    rainbowChargeRatio: 0.08,
    frozenSlotsOnPressure: 1,
    bossColorSwitch: true,
  },
] as const;

/** Deterministic Mulberry32 PRNG — guarantees identical puzzles across devices & Vitest runs. */
export function createSeededRng(seed: number): () => number {
  let a = seed >>> 0;
  return () => {
    a |= 0;
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function buildWaveFromRuns(
  runs: Array<[PetColor, number]>,
  opts: {
    bosses?: Array<{ afterIndex: number; color: PetColor; hp: number; colorSwitch?: boolean }>;
    bombs?: Array<{ index: number; timer?: number }>;
    keyIndices?: number[];
    iceShellRatio?: number;
    heavyArmorRatio?: number;
    rainbowRatio?: number;
    rng?: () => number;
  } = {},
): WaveItemSpec[] {
  const list: WaveItemSpec[] = [];
  const rng = opts.rng ?? (() => 0.99);
  const iceR = opts.iceShellRatio ?? 0;
  const heavyR = opts.heavyArmorRatio ?? 0;
  const rainR = opts.rainbowRatio ?? 0;
  for (const [color, count] of runs) {
    for (let i = 0; i < count; i++) {
      const modifiers: NodeModifier[] = [];
      let hp = 1;
      if (heavyR > 0 && list.length >= 6 && rng() < heavyR) {
        modifiers.push('ice_shell');
        hp = 3;
      } else if (iceR > 0 && list.length >= 4 && rng() < iceR) {
        modifiers.push('ice_shell');
        hp = 2;
      } else if (rainR > 0 && list.length >= 3 && rng() < rainR) {
        modifiers.push('rainbow_charge');
      }
      list.push({ color, hp, modifiers: modifiers.length > 0 ? modifiers : undefined });
    }
  }
  const sorted = [...(opts.bosses ?? [])].sort((a, b) => b.afterIndex - a.afterIndex);
  for (const b of sorted) {
    const idx = Math.max(0, Math.min(list.length, b.afterIndex));
    list.splice(idx, 0, {
      color: b.color,
      isBoss: true,
      hp: b.hp,
      modifiers: b.colorSwitch ? ['color_switch'] : undefined,
    });
  }
  for (const bm of opts.bombs ?? []) {
    const idx = Math.max(3, Math.min(list.length - 1, bm.index));
    const item = list[idx];
    if (item && !item.isBoss) {
      item.modifiers = [...(item.modifiers ?? []).filter((m) => m !== 'bomb_timer'), 'bomb_timer'];
      item.bombTimer = bm.timer ?? 11;
    }
  }
  for (const ki of opts.keyIndices ?? []) {
    const idx = Math.max(2, Math.min(list.length - 1, ki));
    const item = list[idx];
    if (item && !item.isBoss && !item.modifiers?.includes('bomb_timer')) {
      item.modifiers = [...(item.modifiers ?? []).filter((m) => m !== 'key_carrier'), 'key_carrier'];
    }
  }
  return list;
}

const ROLE_LABELS: Record<LevelRole, string> = {
  warmup: '热身甜点',
  flow: '策略进阶',
  pressure: '紧槽博弈',
  boss: '皇冠 Boss',
  fiesta: '彩虹狂欢',
};

function generateSeededLevel(levelId: number): LevelSpec {
  const chIdx = Math.min(CHAPTERS.length - 1, Math.floor((levelId - 1) / 5));
  const chapter = CHAPTERS[chIdx];
  const chNum = Math.floor((levelId - 1) / 5) + 1;
  const posInCh = (levelId - 1) % 5;
  const roles: LevelRole[] = ['warmup', 'flow', 'pressure', 'boss', 'fiesta'];
  const role = roles[posInCh];
  const rng = createSeededRng(20261206 + levelId * 9137);

  // ==================== L1–L10 HAND-CRAFTED GOLDEN HOOK & 7-MECHANIC ESCALATION ====================
  if (levelId === 1) {
    // L1: Lush 72-pet / 86-HP vibrant opener + hand-crafted 4x4 14-cannon Grid!
    // Exact 1:1 parity: Pink=36 (6x6), Blue=30 (5x6), Gold=20 (7+7+6) => Total 86 === 86!
    // Row 0 has 3 outward Pink cannons -> First 3 taps trigger an instant 3-in-1 Pink Crown Merge!
    const wave: WaveItemSpec[] = [
      ...buildWaveFromRuns([['pink', 6]]),
      { color: 'pink', hp: 2, modifiers: ['ice_shell'] },
      { color: 'pink', hp: 2, modifiers: ['ice_shell'] },
      { color: 'pink', hp: 2, modifiers: ['ice_shell'] },
      { color: 'blue', hp: 1, modifiers: ['bomb_timer'], bombTimer: 16 },
      ...buildWaveFromRuns([['blue', 6], ['gold', 6], ['pink', 6]]),
      { color: 'pink', hp: 2, modifiers: ['ice_shell'] },
      { color: 'pink', hp: 2, modifiers: ['ice_shell'] },
      { color: 'blue', hp: 2, modifiers: ['ice_shell'] },
      { color: 'blue', hp: 2, modifiers: ['ice_shell'] },
      ...buildWaveFromRuns([['blue', 6], ['gold', 7], ['pink', 5]]),
      { color: 'pink', hp: 2, modifiers: ['ice_shell'] },
      { color: 'pink', hp: 2, modifiers: ['ice_shell'] },
      { color: 'pink', hp: 2, modifiers: ['ice_shell'] },
      { color: 'blue', hp: 2, modifiers: ['ice_shell'] },
      { color: 'blue', hp: 2, modifiers: ['ice_shell'] },
      { color: 'blue', hp: 2, modifiers: ['ice_shell'] },
      { color: 'blue', hp: 2, modifiers: ['ice_shell'] },
      ...buildWaveFromRuns([['pink', 3], ['blue', 5], ['gold', 7]]),
    ];

    const gridPuzzle: GridPuzzleSpec = {
      rows: 4,
      cols: 4,
      cannons: [
        // Row 0 — 3 outward Pink cannons for instant 3-in-1 Pink Crown joy!
        { color: 'pink', ammo: 6, row: 0, col: 0, dir: 'up', length: 1 },
        { color: 'pink', ammo: 6, row: 0, col: 1, dir: 'up', length: 1 },
        { color: 'pink', ammo: 6, row: 0, col: 2, dir: 'up', length: 1 },
        { color: 'blue', ammo: 6, row: 0, col: 3, dir: 'right', length: 1 },
        // Row 1 — introduces vertical arrow unblocking behind Row 0
        { color: 'blue', ammo: 6, row: 1, col: 0, dir: 'left', length: 1 },
        { color: 'gold', ammo: 7, row: 1, col: 1, dir: 'up', length: 1 },
        { color: 'pink', ammo: 6, row: 1, col: 2, dir: 'up', length: 1 },
        { color: 'gold', ammo: 7, row: 1, col: 3, dir: 'right', length: 1 },
        // Row 2 — 2-layer peeling satisfaction
        { color: 'blue', ammo: 6, row: 2, col: 0, dir: 'left', length: 1 },
        { color: 'pink', ammo: 6, row: 2, col: 1, dir: 'up', length: 1 },
        { color: 'blue', ammo: 6, row: 2, col: 2, dir: 'up', length: 1 },
        { color: 'pink', ammo: 6, row: 2, col: 3, dir: 'right', length: 1 },
        // Row 3 — sleek shield silhouette base
        { color: 'gold', ammo: 6, row: 3, col: 1, dir: 'up', length: 1 },
        { color: 'blue', ammo: 6, row: 3, col: 2, dir: 'down', length: 1 },
      ],
    };

    return {
      id: 1,
      chapter: 1,
      chapterName: chapter.name,
      role: 'warmup',
      trackId: 'classic_s_tray',
      themeId: 'strawberry_garden',
      title: '第 1 关 · 箭向初启与皇冠合体',
      subtitle: '沿箭头滑出 3 台粉炮合体皇冠，横扫草莓花园！',
      colors: ['pink', 'blue', 'gold'],
      columnCount: 3,
      baseSpeed: 36,
      nodeSpacing: 52,
      frozenSlots: 0,
      bossColorSwitch: false,
      wave,
      columns: [],
      gridPuzzle,
      rewardCharmId: 'charm_macaron_cat',
      rewardStars: 20,
      rewardCoins: 60,
      tip: '',
    };
  }

  if (levelId === 2) {
    // L2: 4×5 16-cannon Cross Grid, 4th Color (Mint), Tight Spiral, ~100 pets / ~120 HP (~55-68s)
    const wave = buildWaveFromRuns(
      [
        ['pink', 18], ['blue', 16], ['gold', 14], ['mint', 14],
        ['pink', 10], ['blue', 10], ['gold', 9], ['mint', 9],
      ],
      {
        iceShellRatio: 0.16,
        rainbowRatio: 0.06,
        bombs: [{ index: 26, timer: 13 }],
        rng,
      },
    );
    const gridPuzzle = buildGridPuzzleForWave(wave, ['pink', 'blue', 'gold', 'mint'], {
      rows: 4,
      cols: 5,
      silhouette: 'cross',
      heavyTwoCellCount: 0,
      garageCount: 0,
      mysteryCount: 0,
      iceCount: 0,
      linkedPairs: 0,
      padlockCount: 0,
      depthEntropy: 0.24,
      nimbleAmmoMix: [5, 7, 9],
      heavyAmmoMix: [10, 12],
      rng,
    });
    return {
      id: 2,
      chapter: 1,
      chapterName: chapter.name,
      role: 'flow',
      trackId: 'tight_spiral',
      themeId: 'strawberry_garden',
      title: '第 2 关 · 马卡龙漩涡四色阵',
      subtitle: '4×5 箭向十字盘 + 第4色薄荷，按箭头层层疏通！',
      colors: ['pink', 'blue', 'gold', 'mint'],
      columnCount: 4,
      baseSpeed: 48,
      nodeSpacing: 51,
      frozenSlots: 0,
      bossColorSwitch: false,
      wave,
      columns: [],
      gridPuzzle,
      rewardStars: 25,
      rewardCoins: 90,
      tip: '',
    };
  }

  if (levelId === 3) {
    // L3: Introduces 2-CELL ELONGATED HEAVY CANNONS on 5×5 Diamond Grid + Heart Loop + 2 Bombs! (~124 pets / ~154 HP)
    const wave = buildWaveFromRuns(
      [
        ['blue', 24], ['pink', 16], ['gold', 16], ['mint', 16],
        ['blue', 14], ['pink', 14], ['gold', 12], ['mint', 12],
      ],
      {
        iceShellRatio: 0.22,
        rainbowRatio: 0.07,
        bombs: [
          { index: 20, timer: 11 },
          { index: 62, timer: 11 },
        ],
        rng,
      },
    );
    const gridPuzzle = buildGridPuzzleForWave(wave, ['pink', 'blue', 'gold', 'mint'], {
      rows: 5,
      cols: 5,
      silhouette: 'diamond',
      heavyTwoCellCount: 3,
      garageCount: 0,
      mysteryCount: 0,
      iceCount: 0,
      linkedPairs: 0,
      padlockCount: 0,
      depthEntropy: 0.36,
      nimbleAmmoMix: [5, 7, 9],
      heavyAmmoMix: [11, 15],
      rng,
    });
    return {
      id: 3,
      chapter: 1,
      chapterName: chapter.name,
      role: 'flow',
      trackId: 'heart_loop',
      themeId: 'strawberry_garden',
      title: '第 3 关 · 双格重炮与爱心隧道',
      subtitle: '2格重炮首次登场！先拨开挡路小炮，释放巨量连发！',
      colors: ['pink', 'blue', 'gold', 'mint'],
      columnCount: 4,
      baseSpeed: 54,
      nodeSpacing: 51,
      frozenSlots: 0,
      bossColorSwitch: false,
      wave,
      columns: [],
      gridPuzzle,
      rewardStars: 30,
      rewardCoins: 115,
      tip: '',
    };
  }

  if (levelId === 4) {
    // L4: FIRST TRUE HARD STRATEGY WALL! 5th Color (Purple) + Frost 5th Slot + VIP Airlift Booster Unlocks! (~144 pets / ~182 HP)
    const wave = buildWaveFromRuns(
      [
        ['pink', 68], ['blue', 12], ['gold', 12], ['mint', 10], ['purple', 12],
        ['pink', 10], ['blue', 10], ['gold', 10], ['purple', 10],
      ],
      {
        iceShellRatio: 0.24,
        rainbowRatio: 0.08,
        bombs: [
          { index: 22, timer: 10 },
          { index: 76, timer: 10 },
        ],
        rng,
      },
    );
    const gridPuzzle = buildGridPuzzleForWave(wave, ['pink', 'blue', 'gold', 'mint', 'purple'], {
      rows: 5,
      cols: 5,
      silhouette: 'twin_islands',
      heavyTwoCellCount: 3,
      garageCount: 0,
      mysteryCount: 0,
      iceCount: 0,
      linkedPairs: 0,
      padlockCount: 0,
      depthEntropy: 0.58,
      nimbleAmmoMix: [5, 8, 10],
      heavyAmmoMix: [12, 16],
      rng,
    });
    return {
      id: 4,
      chapter: 1,
      chapterName: chapter.name,
      role: 'pressure',
      trackId: 'twin_serpent',
      themeId: 'strawberry_garden',
      title: '第 4 关 · 五色双岛紧槽试炼',
      subtitle: '第5色香芋 + 冰封位 + VIP空降解锁！精准疏通破卡槽！',
      colors: ['pink', 'blue', 'gold', 'mint', 'purple'],
      columnCount: 4,
      baseSpeed: 82,
      nodeSpacing: 50,
      frozenSlots: 1,
      bossColorSwitch: false,
      wave,
      columns: [],
      gridPuzzle,
      rewardStars: 35,
      rewardCoins: 140,
      tip: '',
    };
  }

  if (levelId === 5) {
    // L5: CHAPTER 1 CLIMAX — Introduces ❓ MYSTERY CANNONS + 32 HP Enraging Boss on 6×5 Chevron Grid! (~164 pets / ~228 HP)
    const wave = buildWaveFromRuns(
      [
        ['pink', 64], ['mint', 14], ['blue', 14], ['gold', 14], ['purple', 14],
        ['pink', 12], ['blue', 14], ['gold', 12], ['mint', 12],
      ],
      {
        bosses: [{ afterIndex: 36, color: 'pink', hp: 34 }],
        iceShellRatio: 0.22,
        rainbowRatio: 0.08,
        bombs: [
          { index: 20, timer: 10 },
          { index: 84, timer: 10 },
        ],
        rng,
      },
    );
    const gridPuzzle = buildGridPuzzleForWave(wave, ['pink', 'blue', 'gold', 'mint', 'purple'], {
      rows: 6,
      cols: 5,
      silhouette: 'chevron',
      heavyTwoCellCount: 4,
      garageCount: 0,
      mysteryCount: 4,
      iceCount: 0,
      linkedPairs: 0,
      padlockCount: 0,
      depthEntropy: 0.60,
      nimbleAmmoMix: [5, 8, 11],
      heavyAmmoMix: [13, 17],
      rng,
    });
    return {
      id: 5,
      chapter: 1,
      chapterName: chapter.name,
      role: 'boss',
      trackId: 'figure_eight',
      themeId: 'strawberry_garden',
      title: '第 5 关 · 糖桥狂暴大王与问号盲盒',
      subtitle: '第1章大王决战！移开旁炮揭晓❓盲盒，斩杀34血狂暴王！',
      colors: ['pink', 'blue', 'gold', 'mint', 'purple'],
      columnCount: 4,
      baseSpeed: 82,
      nodeSpacing: 50,
      frozenSlots: 1,
      bossColorSwitch: false,
      wave,
      columns: [],
      gridPuzzle,
      rewardCharmId: 'charm_star_bunny',
      rewardStars: 45,
      rewardCoins: 185,
      tip: '',
    };
  }

  if (levelId === 6) {
    // L6: Chapter 2 SAKURA STREET Opener! Joyful wide Star Fiesta track + 6×5 Frame Grid (~158 pets / ~196 HP)
    const wave = buildWaveFromRuns(
      [
        ['pink', 24], ['blue', 20], ['gold', 18], ['mint', 18],
        ['pink', 20], ['blue', 20], ['gold', 18], ['mint', 18],
      ],
      {
        iceShellRatio: 0.16,
        rainbowRatio: 0.12,
        bombs: [
          { index: 26, timer: 12 },
          { index: 88, timer: 12 },
        ],
        rng,
      },
    );
    const gridPuzzle = buildGridPuzzleForWave(wave, ['pink', 'blue', 'gold', 'mint'], {
      rows: 6,
      cols: 5,
      silhouette: 'frame',
      heavyTwoCellCount: 3,
      garageCount: 0,
      mysteryCount: 3,
      iceCount: 0,
      linkedPairs: 0,
      padlockCount: 0,
      depthEntropy: 0.34,
      nimbleAmmoMix: [5, 8, 10],
      heavyAmmoMix: [12, 16],
      rng,
    });
    return {
      id: 6,
      chapter: 2,
      chapterName: CHAPTERS[1].name,
      role: 'warmup',
      trackId: 'star_fiesta',
      themeId: 'sakura_street',
      title: '第 6 关 · 樱花街角畅爽回旋',
      subtitle: '步入樱花和果子街！双爆破 + 问号盲盒畅爽解压！',
      colors: ['pink', 'blue', 'gold', 'mint'],
      columnCount: 4,
      baseSpeed: 54,
      nodeSpacing: 50,
      frozenSlots: 0,
      bossColorSwitch: false,
      wave,
      columns: [],
      gridPuzzle,
      rewardStars: 40,
      rewardCoins: 145,
      tip: '',
    };
  }

  if (levelId === 7) {
    // L7: Introduces ❄ ICE-COUNT CANNONS (3→2→1) + Color Shuffle Booster Unlocks! (~176 pets / ~230 HP)
    const wave = buildWaveFromRuns(
      [
        ['blue', 30], ['mint', 20], ['gold', 20], ['pink', 20],
        ['blue', 24], ['mint', 20], ['pink', 22], ['gold', 20],
      ],
      {
        iceShellRatio: 0.24,
        heavyArmorRatio: 0.05,
        rainbowRatio: 0.08,
        bombs: [
          { index: 24, timer: 11 },
          { index: 92, timer: 11 },
        ],
        rng,
      },
    );
    const gridPuzzle = buildGridPuzzleForWave(wave, ['pink', 'blue', 'gold', 'mint'], {
      rows: 6,
      cols: 5,
      silhouette: 'cross',
      heavyTwoCellCount: 4,
      garageCount: 0,
      mysteryCount: 3,
      iceCount: 3,
      iceSteps: 3,
      linkedPairs: 0,
      padlockCount: 0,
      depthEntropy: 0.44,
      nimbleAmmoMix: [6, 8, 11],
      heavyAmmoMix: [13, 17],
      rng,
    });
    return {
      id: 7,
      chapter: 2,
      chapterName: CHAPTERS[1].name,
      role: 'flow',
      trackId: 'heart_loop',
      themeId: 'sakura_street',
      title: '第 7 关 · 冰冻倒计与重排破局',
      subtitle: '❄冰冻计数方块登场！每出3炮自动碎冰，解锁颜色重排！',
      colors: ['pink', 'blue', 'gold', 'mint'],
      columnCount: 4,
      baseSpeed: 58,
      nodeSpacing: 50,
      frozenSlots: 0,
      bossColorSwitch: false,
      wave,
      columns: [],
      gridPuzzle,
      rewardStars: 45,
      rewardCoins: 155,
      tip: '',
    };
  }

  if (levelId === 8) {
    // L8: Hard Pressure 6×6 Twin Islands + 32HP Purple Boss + Ice-Count + Mystery + Frost (~194 pets / ~262 HP)
    const wave = buildWaveFromRuns(
      [
        ['purple', 92], ['pink', 14], ['blue', 14], ['gold', 14], ['mint', 14],
        ['purple', 16], ['pink', 16], ['blue', 14], ['gold', 14],
      ],
      {
        bosses: [{ afterIndex: 42, color: 'purple', hp: 34 }],
        iceShellRatio: 0.24,
        heavyArmorRatio: 0.06,
        rainbowRatio: 0.08,
        bombs: [
          { index: 24, timer: 10 },
          { index: 96, timer: 10 },
          { index: 146, timer: 10 },
        ],
        rng,
      },
    );
    const gridPuzzle = buildGridPuzzleForWave(wave, ['pink', 'blue', 'gold', 'mint', 'purple'], {
      rows: 6,
      cols: 6,
      silhouette: 'twin_islands',
      heavyTwoCellCount: 4,
      garageCount: 0,
      mysteryCount: 4,
      iceCount: 4,
      iceSteps: 3,
      linkedPairs: 0,
      padlockCount: 0,
      depthEntropy: 0.64,
      nimbleAmmoMix: [6, 8, 11],
      heavyAmmoMix: [13, 18],
      rng,
    });
    return {
      id: 8,
      chapter: 2,
      chapterName: CHAPTERS[1].name,
      role: 'pressure',
      trackId: 'twin_serpent',
      themeId: 'sakura_street',
      title: '第 8 关 · 樱花急弯五色高压',
      subtitle: '6×6 双岛大盘 + 冰冻计数 + 34血香芋王三连雷！',
      colors: ['pink', 'blue', 'gold', 'mint', 'purple'],
      columnCount: 4,
      baseSpeed: 92,
      nodeSpacing: 50,
      frozenSlots: 1,
      bossColorSwitch: false,
      wave,
      columns: [],
      gridPuzzle,
      rewardStars: 50,
      rewardCoins: 175,
      tip: '',
    };
  }

  if (levelId === 9) {
    // L9: Introduces 🔗 GLOWING ENERGY LINKED TWINS + Ch.2 Flagship Dual Boss (26 + 30 Color-Switch)! (~204 pets / ~292 HP)
    const wave = buildWaveFromRuns(
      [
        ['pink', 68], ['blue', 18], ['purple', 18], ['gold', 16], ['mint', 16],
        ['pink', 16], ['blue', 20], ['purple', 18], ['gold', 16],
      ],
      {
        bosses: [
          { afterIndex: 38, color: 'pink', hp: 28 },
          { afterIndex: 126, color: 'purple', hp: 32, colorSwitch: true },
        ],
        iceShellRatio: 0.22,
        heavyArmorRatio: 0.06,
        rainbowRatio: 0.09,
        bombs: [
          { index: 22, timer: 10 },
          { index: 96, timer: 10 },
        ],
        rng,
      },
    );
    const gridPuzzle = buildGridPuzzleForWave(wave, ['pink', 'blue', 'gold', 'mint', 'purple'], {
      rows: 6,
      cols: 6,
      silhouette: 'chevron',
      heavyTwoCellCount: 4,
      garageCount: 0,
      mysteryCount: 4,
      iceCount: 3,
      iceSteps: 3,
      linkedPairs: 2,
      padlockCount: 0,
      depthEntropy: 0.64,
      nimbleAmmoMix: [6, 9, 12],
      heavyAmmoMix: [14, 18],
      rng,
    });
    return {
      id: 9,
      chapter: 2,
      chapterName: CHAPTERS[1].name,
      role: 'boss',
      trackId: 'figure_eight',
      themeId: 'sakura_street',
      title: '第 9 关 · 能量连体与双变色王',
      subtitle: '🔗能量连体双炮登场！同步双出凑3合1，斩杀樱花双王！',
      colors: ['pink', 'blue', 'gold', 'mint', 'purple'],
      columnCount: 4,
      baseSpeed: 82,
      nodeSpacing: 50,
      frozenSlots: 1,
      bossColorSwitch: true,
      wave,
      columns: [],
      gridPuzzle,
      rewardStars: 55,
      rewardCoins: 215,
      tip: '',
    };
  }

  if (levelId === 10) {
    // L10: FIESTA CELEBRATION + Rainbow Clear Booster Unlocks + Pudding Duck Charm! (~218 pets / ~266 HP)
    const wave = buildWaveFromRuns(
      [
        ['pink', 8], ['gold', 8], ['blue', 8], ['mint', 8],
        ['pink', 8], ['gold', 8], ['blue', 8], ['mint', 8],
        ['pink', 8], ['gold', 8], ['blue', 8], ['mint', 8],
        ['pink', 8], ['gold', 8], ['blue', 8], ['mint', 8],
        ['pink', 8], ['gold', 8], ['blue', 8], ['mint', 8],
        ['pink', 10], ['gold', 10], ['blue', 10], ['mint', 10],
      ],
      {
        iceShellRatio: 0.14,
        rainbowRatio: 0.16,
        bombs: [
          { index: 26, timer: 12 },
          { index: 90, timer: 12 },
          { index: 155, timer: 12 },
        ],
        rng,
      },
    );
    const gridPuzzle = buildGridPuzzleForWave(wave, ['pink', 'blue', 'gold', 'mint'], {
      rows: 6,
      cols: 6,
      silhouette: 'diamond',
      heavyTwoCellCount: 4,
      garageCount: 0,
      mysteryCount: 0,
      iceCount: 0,
      linkedPairs: 0,
      padlockCount: 0,
      depthEntropy: 0.10,
      nimbleAmmoMix: [7, 9, 12],
      heavyAmmoMix: [14, 18],
      rng,
    });
    return {
      id: 10,
      chapter: 2,
      chapterName: CHAPTERS[1].name,
      role: 'fiesta',
      trackId: 'star_fiesta',
      themeId: 'sakura_street',
      title: '第 10 关 · 樱花百怪彩虹狂欢',
      subtitle: '200只绚丽彩虹奶油怪 + 三连爆破 + 彩虹清屏解锁，领布丁鸭！',
      colors: ['pink', 'blue', 'gold', 'mint'],
      columnCount: 4,
      baseSpeed: 38,
      nodeSpacing: 49,
      frozenSlots: 0,
      bossColorSwitch: false,
      wave,
      columns: [],
      gridPuzzle,
      rewardCharmId: 'charm_pudding_duck',
      rewardStars: 60,
      rewardCoins: 245,
      tip: '',
    };
  }

  // ==================== L11–L30+ SCALING 2D-GRID CAMPAIGN (6×6 → 7×6 → 7×7, ALL 7 MECHANICS!) ====================
  // L11 introduces 🚪 Underground Garages (`↑4`); L13 introduces 🔑 Track Key + 🔒 Padlocked Cannon!
  const chapterTracks: TrackLayoutId[] = ['tight_spiral', 'heart_loop', 'twin_serpent', 'figure_eight', 'star_fiesta'];
  const silhouettes: GridSilhouette[] = ['frame', 'cross', 'twin_islands', 'chevron', 'diamond'];
  const trackId = chapterTracks[posInCh];
  const silhouette = silhouettes[(levelId + chNum) % silhouettes.length];
  const palette = role === 'fiesta' ? chapter.colors.slice(0, 4) : [...chapter.colors];
  const effectiveCh = Math.min(7, chNum);

  // Rich 205..345 pet waves (~260..445 HP) for deeply satisfying 105-155s sessions!
  const baseNodes = 205 + (effectiveCh - 3) * 28;
  const roleNodeMul: Record<LevelRole, number> = { warmup: 0.94, flow: 1.0, pressure: 1.06, boss: 1.12, fiesta: 1.10 };
  const waveLen = Math.round(baseNodes * roleNodeMul[role]);

  const baseSpd = 56 + (effectiveCh - 3) * 2.5;
  const roleSpdAdd: Record<LevelRole, number> = { warmup: 0, flow: 6, pressure: 36, boss: 27, fiesta: -20 };
  const speed = Math.min(94, Math.round((baseSpd + roleSpdAdd[role]) * 10) / 10);

  const roleEntropy: Record<LevelRole, number> = { warmup: 0.34, flow: 0.44, pressure: 0.64, boss: 0.68, fiesta: 0.10 };
  const depthEntropy = Math.min(0.72, Math.round((roleEntropy[role] + Math.max(0, effectiveCh - 3) * 0.02) * 100) / 100);

  const iceRatio = role === 'fiesta' ? 0.10 : role === 'warmup' ? chapter.iceShellRatio * 0.72 : chapter.iceShellRatio * 0.90;
  const heavyRatio = role === 'fiesta' ? 0.02 : role === 'warmup' ? chapter.heavyArmorRatio * 0.55 : chapter.heavyArmorRatio * 0.80;
  const frozenSlots =
    role === 'fiesta'
      ? 0
      : role === 'boss' || role === 'pressure' || (role === 'flow' && effectiveCh >= 4)
        ? chapter.frozenSlotsOnPressure
        : 0;
  const bossColorSwitch = chapter.bossColorSwitch && role === 'boss';

  // Color-phased wave: Single-Color Act-1 Vanguard covers FULL visible track + buffer on Pressure/Boss (true Pigeonhole Slot-Jam!)
  const wave: WaveItemSpec[] = [];
  const vanguardColor = palette[levelId % palette.length];
  const restPal = palette.filter((c) => c !== vanguardColor);
  const act1Pal =
    role === 'pressure' || role === 'boss'
      ? [vanguardColor]
      : role === 'flow'
        ? [vanguardColor, restPal[0]]
        : role === 'fiesta'
          ? palette
          : palette.slice(0, 3);
  const act2Pal = role === 'pressure' || role === 'boss' ? restPal.slice(0, 3) : palette;

  let rem = waveLen;
  let idx = 0;
  let fiColorIdx = 0;
  const act1Cutoff = role === 'pressure' ? 96 : role === 'boss' ? 88 : role === 'flow' ? 40 : 34;
  const usedColors = new Set<PetColor>();

  while (rem > 0) {
    const activePal = idx < act1Cutoff ? act1Pal : idx < waveLen * 0.72 ? act2Pal : palette;
    const minRun = role === 'fiesta' ? 4 : 7;
    const maxRun = role === 'fiesta' ? 5 : 11;
    const run = Math.min(rem, minRun + Math.floor(rng() * (maxRun - minRun + 1)));
    let color: PetColor;
    if (role === 'fiesta') {
      color = activePal[(fiColorIdx++) % activePal.length];
    } else {
      const missingInActive = activePal.find((c) => !usedColors.has(c));
      if (idx >= act1Cutoff && missingInActive && rem <= (palette.length - usedColors.size + 1) * maxRun) {
        color = missingInActive;
      } else {
        color = activePal[Math.floor(rng() * activePal.length)];
      }
    }
    usedColors.add(color);
    for (let k = 0; k < run; k++) {
      const modifiers: NodeModifier[] = [];
      let hp = 1;
      if (rng() < heavyRatio && idx >= 8) {
        modifiers.push('ice_shell');
        hp = 3;
      } else if (rng() < iceRatio && idx >= 5) {
        modifiers.push('ice_shell');
        hp = 2;
      } else if (rng() < chapter.rainbowChargeRatio) {
        modifiers.push('rainbow_charge');
      }
      wave.push({ color, hp, modifiers: modifiers.length > 0 ? modifiers : undefined });
      idx++;
      rem--;
    }
  }

  const bossCount = role === 'boss' ? 2 : role === 'pressure' ? 1 : 0;
  const bossHp = role === 'boss' ? 24 + effectiveCh * 3 : 20 + effectiveCh * 3;
  for (let b = 0; b < bossCount; b++) {
    const posI = Math.min(wave.length, Math.max(12, Math.floor(wave.length * (0.28 + 0.34 * b))));
    const bc = (b === 0 ? act1Pal : act2Pal)[Math.floor(rng() * (b === 0 ? act1Pal : act2Pal).length)];
    const mods: NodeModifier[] = bossColorSwitch && b === bossCount - 1 ? ['color_switch'] : [];
    wave.splice(posI, 0, { color: bc, isBoss: true, hp: bossHp, modifiers: mods.length > 0 ? mods : undefined });
  }

  // Inject 💣 Ticking Cream Bombs
  const bombCount = role === 'boss' || role === 'pressure' ? 3 : 2;
  const bombTimerSec = role === 'boss' || role === 'pressure' ? Math.max(9.0, 11.0 - (effectiveCh - 3) * 0.35) : 11.5;
  for (let bm = 0; bm < bombCount; bm++) {
    const bIdx = Math.min(wave.length - 6, Math.max(12, Math.floor(wave.length * (0.14 + 0.28 * bm))));
    if (wave[bIdx] && !wave[bIdx].isBoss) {
      wave[bIdx].modifiers = [...(wave[bIdx].modifiers ?? []).filter((m) => m !== 'bomb_timer'), 'bomb_timer'];
      wave[bIdx].bombTimer = Number(bombTimerSec.toFixed(1));
    }
  }

  // 2D Grid Dimensions & 7-Mechanic Rollout (L11+ Underground Garages, L13+ Key-Padlocks!)
  const rows = effectiveCh >= 5 ? 7 : effectiveCh >= 4 ? 7 : 6;
  const cols = effectiveCh >= 5 ? 7 : 6;
  const heavyTwoCellCount = Math.min(7, 4 + Math.floor((effectiveCh - 2) / 1.5));
  const garageCount = role === 'fiesta' ? 0 : effectiveCh >= 4 ? 2 : 1;
  const mysteryCount = role === 'fiesta' ? 0 : Math.min(7, 3 + (effectiveCh - 2));
  const iceCount = role === 'fiesta' ? 0 : Math.min(6, 3 + Math.floor((effectiveCh - 2) / 1.5));
  const linkedPairs = role === 'fiesta' ? 0 : role === 'boss' || role === 'pressure' ? 3 : 2;
  const padlockCount = levelId < 13 || role === 'fiesta' ? 0 : role === 'boss' && effectiveCh >= 5 ? 2 : 1;

  if (padlockCount > 0) {
    const keySpots = [12, 46, 88].slice(0, padlockCount + 1);
    for (const ki of keySpots) {
      const target = wave[Math.min(wave.length - 5, ki)];
      if (target && !target.isBoss && !target.modifiers?.includes('bomb_timer')) {
        target.modifiers = [...(target.modifiers ?? []).filter((m) => m !== 'key_carrier'), 'key_carrier'];
      }
    }
  }

  const gridPuzzle = buildGridPuzzleForWave(wave, palette, {
    rows,
    cols,
    silhouette,
    heavyTwoCellCount,
    garageCount,
    mysteryCount,
    iceCount,
    iceSteps: effectiveCh >= 5 ? 4 : 3,
    linkedPairs,
    padlockCount,
    depthEntropy,
    nimbleAmmoMix: role === 'fiesta' ? [8, 11, 14] : chapter.nimbleAmmoMix,
    heavyAmmoMix: role === 'fiesta' ? [15, 20] : chapter.heavyAmmoMix,
    rng,
  });

  const rewardCharmId = levelId === 15 ? 'charm_unicorn_crown' : undefined;
  const rewardCoins = 110 + effectiveCh * 26 + ({ warmup: 0, flow: 20, pressure: 45, boss: 80, fiesta: 95 }[role]);
  const rewardStars = 35 + effectiveCh * 6 + ({ warmup: 0, flow: 5, pressure: 12, boss: 25, fiesta: 35 }[role]);

  return {
    id: levelId,
    chapter: chNum,
    chapterName: chapter.name,
    role,
    trackId,
    themeId: chapter.themeId,
    title: `第 ${levelId} 关 · ${chapter.name}（${ROLE_LABELS[role]}）`,
    subtitle: chapter.tagline,
    colors: palette,
    columnCount: chapter.columnCount,
    baseSpeed: speed,
    nodeSpacing: 49,
    frozenSlots,
    bossColorSwitch,
    wave,
    columns: [],
    gridPuzzle,
    rewardCharmId,
    rewardStars,
    rewardCoins,
    tip: '',
  };
}

export const TOTAL_CAMPAIGN_LEVELS = 30;

export const LEVELS: readonly LevelSpec[] = Array.from({ length: TOTAL_CAMPAIGN_LEVELS }, (_, i) =>
  generateSeededLevel(i + 1),
);

/** Long-term Extensibility Slot: seamlessly supports L1-30 campaign + infinite L31+ seeded master loop! */
export function getLevelSpec(levelId: number): LevelSpec {
  const safeId = Math.max(1, Math.floor(levelId));
  if (safeId <= LEVELS.length) return LEVELS[safeId - 1];
  return generateSeededLevel(safeId);
}
