/**
 * 《奶油捏捏消》独立玩法模式：每日主题特训挑战（Tab 4「挑战」专属，完全独立于主线 L1-L30！）
 * v2.0.0 全面升级为 2D 箭向疏通棋盘试炼，严格遵守 1:1 分色弹药守恒，每日首通领奶油币 + 战术道具。
 */
import type { TacticalBoosterKey } from './metaSystems';
import { buildGridPuzzleForWave } from '../sim/gridBuilder';
import type { LevelSpec, PetColor, WaveItemSpec } from '../sim/types';
import { createSeededRng } from './chapters';

export interface DailyChallengeSpec {
  id: string;
  levelId: number; // 101, 102, 103 (strictly outside mainline 1..30)
  title: string;
  badge: string;
  ruleSummary: string;
  starsLabel: string;
  iconAsset: string;
  accentHex: number;
  rewardCoins: number;
  rewardBooster: TacticalBoosterKey;
  rewardBoosterCount: number;
  buildLevelSpec: () => LevelSpec;
}

function buildSpeedRollbackSpec(): LevelSpec {
  const colors: PetColor[] = ['pink', 'blue', 'gold', 'mint'];
  const clusters: Array<{ c: PetColor; n: number; ice?: boolean }> = [
    { c: 'pink', n: 10 },
    { c: 'blue', n: 10 },
    { c: 'gold', n: 9, ice: true },
    { c: 'mint', n: 10 },
    { c: 'pink', n: 9 },
    { c: 'blue', n: 9, ice: true },
    { c: 'gold', n: 9 },
    { c: 'mint', n: 10 },
    { c: 'pink', n: 8 },
    { c: 'blue', n: 8 },
  ];
  const wave: WaveItemSpec[] = [];
  for (const cl of clusters) {
    for (let i = 0; i < cl.n; i++) {
      const isIce = Boolean(cl.ice && i % 2 === 0);
      wave.push({
        color: cl.c,
        hp: isIce ? 2 : 1,
        modifiers: isIce ? ['ice_shell'] : i === cl.n - 1 ? ['rainbow_charge'] : [],
      });
    }
  }
  wave[16].modifiers = ['bomb_timer'];
  wave[16].bombTimer = 11;
  wave[48].modifiers = ['bomb_timer'];
  wave[48].bombTimer = 11;

  const gridPuzzle = buildGridPuzzleForWave(wave, colors, {
    rows: 5,
    cols: 5,
    silhouette: 'diamond',
    heavyTwoCellCount: 3,
    garageCount: 0,
    mysteryCount: 2,
    iceCount: 0,
    linkedPairs: 0,
    padlockCount: 0,
    depthEntropy: 0.34,
    nimbleAmmoMix: [5, 7, 9],
    heavyAmmoMix: [10, 14],
    rng: createSeededRng(10107),
  });

  return {
    id: 101,
    chapter: 0,
    chapterName: '每日挑战',
    role: 'flow',
    trackId: 'tight_spiral',
    themeId: 'sakura_street',
    title: '极速回撤试炼',
    subtitle: '2D箭向棋盘 + 点怪集火触发断链回撤！',
    colors,
    columnCount: 4,
    baseSpeed: 54,
    nodeSpacing: 50,
    frozenSlots: 0,
    bossColorSwitch: false,
    wave,
    columns: [],
    gridPuzzle,
    rewardStars: 3,
    rewardCoins: 140,
    tip: '',
  };
}

function buildFrostBreakSpec(): LevelSpec {
  const colors: PetColor[] = ['pink', 'blue', 'gold', 'mint', 'purple'];
  const wave: WaveItemSpec[] = [];
  const seq: Array<{ c: PetColor; n: number; ice: boolean }> = [
    { c: 'pink', n: 12, ice: true },
    { c: 'blue', n: 10, ice: true },
    { c: 'gold', n: 10, ice: true },
    { c: 'mint', n: 10, ice: false },
    { c: 'purple', n: 10, ice: true },
    { c: 'pink', n: 10, ice: false },
    { c: 'blue', n: 10, ice: true },
    { c: 'gold', n: 10, ice: false },
    { c: 'mint', n: 10, ice: true },
    { c: 'purple', n: 10, ice: false },
  ];
  for (const seg of seq) {
    for (let i = 0; i < seg.n; i++) {
      const ice = seg.ice && i % 2 === 0;
      wave.push({
        color: seg.c,
        hp: ice ? 2 : 1,
        modifiers: ice ? ['ice_shell'] : i === 0 ? ['rainbow_charge'] : [],
      });
    }
  }
  wave[22].modifiers = ['bomb_timer'];
  wave[22].bombTimer = 10;

  const gridPuzzle = buildGridPuzzleForWave(wave, colors, {
    rows: 6,
    cols: 5,
    silhouette: 'twin_islands',
    heavyTwoCellCount: 4,
    garageCount: 1,
    mysteryCount: 3,
    iceCount: 4,
    iceSteps: 3,
    linkedPairs: 1,
    padlockCount: 0,
    depthEntropy: 0.48,
    nimbleAmmoMix: [5, 7, 10],
    heavyAmmoMix: [12, 16],
    rng: createSeededRng(10219),
  });

  return {
    id: 102,
    chapter: 0,
    chapterName: '每日挑战',
    role: 'pressure',
    trackId: 'heart_loop',
    themeId: 'snow_pudding',
    title: '冰霜破阵试炼',
    subtitle: '冰冻计数方块 + 地下管道，凑 3合1 瞬碎冰锁！',
    colors,
    columnCount: 4,
    baseSpeed: 56,
    nodeSpacing: 50,
    frozenSlots: 1,
    bossColorSwitch: false,
    wave,
    columns: [],
    gridPuzzle,
    rewardStars: 3,
    rewardCoins: 200,
    tip: '',
  };
}

function buildTwinBossTrialSpec(): LevelSpec {
  const colors: PetColor[] = ['pink', 'blue', 'gold', 'mint', 'purple'];
  const wave: WaveItemSpec[] = [];
  const prefix: Array<{ c: PetColor; n: number }> = [
    { c: 'pink', n: 14 },
    { c: 'blue', n: 12 },
    { c: 'gold', n: 12 },
  ];
  for (const p of prefix) {
    for (let i = 0; i < p.n; i++) {
      wave.push({ color: p.c, hp: i % 3 === 0 ? 2 : 1, modifiers: i % 3 === 0 ? ['ice_shell'] : [] });
    }
  }
  wave.push({ color: 'purple', isBoss: true, hp: 24, modifiers: ['color_switch'] });
  const mid: Array<{ c: PetColor; n: number }> = [
    { c: 'mint', n: 12 },
    { c: 'purple', n: 12 },
    { c: 'pink', n: 12 },
  ];
  for (const m of mid) {
    for (let i = 0; i < m.n; i++) {
      wave.push({ color: m.c, hp: i % 3 === 1 ? 2 : 1, modifiers: i % 3 === 1 ? ['ice_shell'] : i === 5 ? ['rainbow_charge'] : [] });
    }
  }
  wave.push({ color: 'gold', isBoss: true, hp: 28, modifiers: ['color_switch'] });
  for (const c of ['blue', 'mint', 'purple', 'pink'] as PetColor[]) {
    for (let i = 0; i < 8; i++) wave.push({ color: c, hp: 1, modifiers: [] });
  }
  wave[8].modifiers = ['key_carrier'];
  wave[28].modifiers = ['key_carrier'];
  wave[18].modifiers = ['bomb_timer'];
  wave[18].bombTimer = 10;

  const gridPuzzle = buildGridPuzzleForWave(wave, colors, {
    rows: 6,
    cols: 6,
    silhouette: 'chevron',
    heavyTwoCellCount: 4,
    garageCount: 2,
    mysteryCount: 4,
    iceCount: 3,
    iceSteps: 3,
    linkedPairs: 2,
    padlockCount: 1,
    depthEntropy: 0.54,
    nimbleAmmoMix: [6, 8, 12],
    heavyAmmoMix: [14, 18],
    rng: createSeededRng(10331),
  });

  return {
    id: 103,
    chapter: 0,
    chapterName: '每日挑战',
    role: 'boss',
    trackId: 'figure_eight',
    themeId: 'aurora_starlight',
    title: '双王荣耀特训',
    subtitle: '全机制 6×6 棋盘 + 双变色大王，赢取彩虹清屏！',
    colors,
    columnCount: 4,
    baseSpeed: 54,
    nodeSpacing: 50,
    frozenSlots: 1,
    bossColorSwitch: true,
    wave,
    columns: [],
    gridPuzzle,
    rewardStars: 3,
    rewardCoins: 280,
    tip: '',
  };
}

export const DAILY_CHALLENGES: readonly DailyChallengeSpec[] = [
  {
    id: 'dc_speed_rush',
    levelId: 101,
    title: '极速回撤试炼',
    badge: '特色 · 回撤',
    ruleSummary: '5×5 箭向棋盘 · 点怪集火触发回撤',
    starsLabel: '★☆☆ 轻策略',
    iconAsset: 'icon_booster_shuffle',
    accentHex: 0x1c9970,
    rewardCoins: 140,
    rewardBooster: 'vip_airlift',
    rewardBoosterCount: 1,
    buildLevelSpec: buildSpeedRollbackSpec,
  },
  {
    id: 'dc_frost_break',
    levelId: 102,
    title: '冰霜破阵试炼',
    badge: '特色 · 破冰',
    ruleSummary: '冰冻计数 + 地下车库 · 3合1破冰',
    starsLabel: '★★☆ 进阶',
    iconAsset: 'icon_booster_hammer',
    accentHex: 0xd93874,
    rewardCoins: 200,
    rewardBooster: 'shuffle_queue',
    rewardBoosterCount: 1,
    buildLevelSpec: buildFrostBreakSpec,
  },
  {
    id: 'dc_twin_boss',
    levelId: 103,
    title: '双王荣耀特训',
    badge: '特色 · 双王',
    ruleSummary: '6×6 全机制棋盘 · 赢彩虹清屏',
    starsLabel: '★★★ 巅峰',
    iconAsset: 'icon_challenge_trophy',
    accentHex: 0x8b44e0,
    rewardCoins: 280,
    rewardBooster: 'rainbow_clear',
    rewardBoosterCount: 1,
    buildLevelSpec: buildTwinBossTrialSpec,
  },
] as const;

export function getDailyChallengeByLevelId(levelId: number): DailyChallengeSpec | undefined {
  return DAILY_CHALLENGES.find((c) => c.levelId === levelId);
}
