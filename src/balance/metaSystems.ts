// @size-exempt
/**
 * 《奶油泡泡屋》v1.0 局外商业化与成长元数据（纯 IAA、零内购）
 * 包含：7 日甜蜜签到、每日任务、幸运泡泡扭蛋、局内 3 大战术道具定价、
 * 6 大机制策略图鉴、关卡难度/障碍标签解析、店主段位体系。
 */
import type { LevelRole, LevelSpec } from '../sim/types';
import { resolveWaveItemHp } from '../sim/gridBuilder';

export type TacticalBoosterKey = 'vip_airlift' | 'shuffle_queue' | 'rainbow_clear' | 'bonus_slot';

export interface TacticalBoosterMeta {
  key: TacticalBoosterKey;
  name: string;
  shortName: string;
  desc: string;
  coinCost: number;
  iconAsset: string;
  accentHex: number;
  unlockLevel: number;
}

export const TACTICAL_BOOSTERS: readonly TacticalBoosterMeta[] = [
  {
    key: 'vip_airlift',
    name: 'VIP 空降',
    shortName: '空降',
    desc: '无视阻挡与冰锁，直接把任意棋盘泡泡机空降入 VIP 位',
    coinCost: 50,
    iconAsset: 'icon_booster_hammer',
    accentHex: 0xf49b28,
    unlockLevel: 4,
  },
  {
    key: 'shuffle_queue',
    name: '颜色重排',
    shortName: '重排',
    desc: '立即重排外围可出动泡泡机配色，精准对准前排奶油怪',
    coinCost: 45,
    iconAsset: 'icon_booster_shuffle',
    accentHex: 0x3ba8e6,
    unlockLevel: 7,
  },
  {
    key: 'rainbow_clear',
    name: '彩虹清屏',
    shortName: '彩虹消',
    desc: '释放极光彩虹冲击波，直消前排重甲与大王并猛烈回撤',
    coinCost: 65,
    iconAsset: 'icon_booster_rainbow',
    accentHex: 0x9b64e8,
    unlockLevel: 10,
  },
  {
    key: 'bonus_slot',
    name: '破冰增位',
    shortName: '增位/破冰',
    desc: '优先震碎糖霜封槽，否则永久开启额外发射位（最多6位）',
    coinCost: 55,
    iconAsset: 'icon_booster_hammer',
    accentHex: 0x1fb37a,
    unlockLevel: 1,
  },
] as const;

/** The 3 bottom battle booster dock buttons (milestone-unlocked at L4 / L7 / L10, zero prose!). */
export const BATTLE_DOCK_BOOSTERS: readonly TacticalBoosterMeta[] = [
  TACTICAL_BOOSTERS[0],
  TACTICAL_BOOSTERS[1],
  TACTICAL_BOOSTERS[2],
] as const;

export function getBoosterUnlockLevel(key: TacticalBoosterKey): number {
  return TACTICAL_BOOSTERS.find((b) => b.key === key)?.unlockLevel ?? 1;
}

export interface SevenDayReward {
  day: number;
  title: string;
  coins: number;
  booster?: TacticalBoosterKey;
  boosterCount?: number;
  highlight?: boolean;
}

export const SEVEN_DAY_REWARDS: readonly SevenDayReward[] = [
  { day: 1, title: '开业见面礼', coins: 120, booster: 'shuffle_queue', boosterCount: 1 },
  { day: 2, title: '草莓下午茶', coins: 160, booster: 'rainbow_clear', boosterCount: 1 },
  { day: 3, title: '薄荷破冰包', coins: 220, booster: 'bonus_slot', boosterCount: 1 },
  { day: 4, title: '焦糖补给盒', coins: 280, booster: 'shuffle_queue', boosterCount: 2 },
  { day: 5, title: '彩虹星光礼', coins: 350, booster: 'rainbow_clear', boosterCount: 2 },
  { day: 6, title: '香芋魔法袋', coins: 420, booster: 'bonus_slot', boosterCount: 2 },
  { day: 7, title: '皇家满签礼', coins: 680, booster: 'rainbow_clear', boosterCount: 3, highlight: true },
] as const;

export type DailyQuestMetric = 'pops' | 'merges' | 'wins' | 'workshop';

export interface DailyQuestSpec {
  id: string;
  title: string;
  desc: string;
  metric: DailyQuestMetric;
  target: number;
  rewardCoins: number;
  rewardBooster?: TacticalBoosterKey;
  rewardBoosterCount?: number;
}

export const DAILY_QUESTS: readonly DailyQuestSpec[] = [
  {
    id: 'q_pop_25',
    title: 'Q 弹消消热身',
    desc: '今日累计消除 25 颗软糖萌宠',
    metric: 'pops',
    target: 25,
    rewardCoins: 80,
    rewardBooster: 'shuffle_queue',
    rewardBoosterCount: 1,
  },
  {
    id: 'q_merge_2',
    title: '合体魔术师',
    desc: '今日触发 2 次三合一进化泡泡机',
    metric: 'merges',
    target: 2,
    rewardCoins: 110,
    rewardBooster: 'rainbow_clear',
    rewardBoosterCount: 1,
  },
  {
    id: 'q_win_1',
    title: '甜蜜首胜',
    desc: '成功通关任意 1 个关卡',
    metric: 'wins',
    target: 1,
    rewardCoins: 120,
  },
  {
    id: 'q_win_3',
    title: '连胜大师',
    desc: '今日累计通关 3 个关卡',
    metric: 'wins',
    target: 3,
    rewardCoins: 240,
    rewardBooster: 'bonus_slot',
    rewardBoosterCount: 1,
  },
  {
    id: 'q_workshop_1',
    title: '工坊精进',
    desc: '在泡泡工坊完成 1 次升级强化',
    metric: 'workshop',
    target: 1,
    rewardCoins: 100,
  },
] as const;

export interface GachaRewardSlot {
  id: string;
  label: string;
  weight: number;
  coins?: number;
  booster?: TacticalBoosterKey;
  boosterCount?: number;
  iconAsset: string;
  accentHex: number;
}

export const GACHA_POOL: readonly GachaRewardSlot[] = [
  { id: 'g_coin_80', label: '80 奶油币', weight: 28, coins: 80, iconAsset: 'icon_coin', accentHex: 0xf4a63a },
  { id: 'g_shuffle', label: '洗牌重排 ×1', weight: 18, booster: 'shuffle_queue', boosterCount: 1, iconAsset: 'icon_booster_shuffle', accentHex: 0x3ba8e6 },
  { id: 'g_coin_150', label: '150 奶油币', weight: 20, coins: 150, iconAsset: 'icon_coin', accentHex: 0xf08c2b },
  { id: 'g_rainbow', label: '彩虹定消 ×1', weight: 14, booster: 'rainbow_clear', boosterCount: 1, iconAsset: 'icon_booster_rainbow', accentHex: 0x9b64e8 },
  { id: 'g_hammer', label: '破冰增位 ×1', weight: 12, booster: 'bonus_slot', boosterCount: 1, iconAsset: 'icon_booster_hammer', accentHex: 0xf46d9a },
  { id: 'g_jackpot', label: '280 金币大奖!', weight: 8, coins: 280, iconAsset: 'icon_star', accentHex: 0xe66598 },
] as const;

export const MAX_DAILY_GACHA_ADS = 5;

export function rollGachaReward(rng: () => number = Math.random): GachaRewardSlot {
  const total = GACHA_POOL.reduce((s, x) => s + x.weight, 0);
  let r = rng() * total;
  for (const slot of GACHA_POOL) {
    r -= slot.weight;
    if (r <= 0) return slot;
  }
  return GACHA_POOL[0];
}

export interface ObstacleCodexEntry {
  id: string;
  name: string;
  unlockLevel: number;
  iconAsset: string;
  badgeColor: number;
  rule: string;
  counterplay: string;
}

export const OBSTACLE_CODEX: readonly ObstacleCodexEntry[] = [
  {
    id: 'codex_heavy',
    name: '2格箭向重炮',
    unlockLevel: 3,
    iconAsset: 'blaster_pink',
    badgeColor: 0xe64a84,
    rule: '占满 2 格的巨型双管重炮装弹翻倍，须先移开箭头前方挡路小炮才能滑出！',
    counterplay: '看清大箭头出口，先拨开外围小炮，再让重炮霸气出击横扫整排！',
  },
  {
    id: 'codex_mystery',
    name: '糖霜问号盲盒',
    unlockLevel: 5,
    iconAsset: 'blaster_mystery_box',
    badgeColor: 0x8b44e0,
    rule: '紫色丝带包裹着未知配色的泡泡机，出炮前先看清周围腾空路线。',
    counterplay: '移开紧贴它的任意相邻泡泡机，丝带立刻揭开露出真身！',
  },
  {
    id: 'codex_ice_count',
    name: '冰冻计数方块',
    unlockLevel: 7,
    iconAsset: 'overlay_frost_slot',
    badgeColor: 0x2088c4,
    rule: '被厚冰封印的泡泡机标有倒计时数字（3→2→1），期间无法直接滑出。',
    counterplay: '每滑出任意 1 台其他泡泡机数字 -1，归零瞬间碎冰破封！',
  },
  {
    id: 'codex_energy_link',
    name: '能量连体双炮',
    unlockLevel: 9,
    iconAsset: 'blaster_blue',
    badgeColor: 0x2692e6,
    rule: '两台泡泡机由高能光束连为一体，点击任意一台会同步双出！',
    counterplay: '预留 2 个空槽（或用 VIP 暂存腾格），一举双出加速凑 3 合 1 皇冠！',
  },
  {
    id: 'codex_garage',
    name: '地下出炮管道',
    unlockLevel: 11,
    iconAsset: 'blaster_mint',
    badgeColor: 0x1c9970,
    rule: '棋盘底部的管道口藏有多台援军泡泡机，数字代表剩余储备数。',
    counterplay: '移开管道正前方的泡泡机，管道会自动吐出新援军填补空位！',
  },
  {
    id: 'codex_key_padlock',
    name: '钥匙怪 & 金锁重炮',
    unlockLevel: 13,
    iconAsset: 'blaster_gold',
    badgeColor: 0xd97a00,
    rule: '棋盘关键重炮被金锁链锁死，需先消灭上方轨道里头顶🔑钥匙的奶油怪！',
    counterplay: '点击轨道上的 🔑钥匙怪 集火击破，金钥匙会划弧飞来瞬间开锁！',
  },
] as const;

export interface RoleVisualMeta {
  label: string;
  shortLabel: string;
  bgHex: number;
  textHex: number;
}

export const ROLE_META: Record<LevelRole, RoleVisualMeta> = {
  warmup: { label: '轻松解压', shortLabel: '轻松', bgHex: 0xe0f8ef, textHex: 0x1c8c62 },
  flow: { label: '策略进阶', shortLabel: '策略', bgHex: 0xe6f3ff, textHex: 0x2675be },
  pressure: { label: '困难挑战 🔥', shortLabel: '困难🔥', bgHex: 0xffe6eb, textHex: 0xc93560 },
  boss: { label: '章节 Boss 👑', shortLabel: 'Boss👑', bgHex: 0xf4e4ff, textHex: 0x7b33bf },
  fiesta: { label: '狂欢福利 🎉', shortLabel: '狂欢🎉', bgHex: 0xfff3d4, textHex: 0xb87000 },
};

export interface LevelIntelSummary {
  difficultyLabel: string;
  difficultyBgHex: number;
  difficultyTextHex: number;
  mechanicTags: string[];
  recommendedWorkshopLv: number;
  totalTargets: number;
  totalHp: number;
  ammoMax: number;
  colorCount: number;
}

export function getLevelIntelSummary(spec: LevelSpec): LevelIntelSummary {
  const roleMeta = ROLE_META[spec.role];
  const tags: string[] = [];
  if (spec.colors.length >= 5) tags.push('5色香芋');
  else tags.push(`${spec.colors.length}色`);

  if (spec.frozenSlots > 0) tags.push('糖霜封槽');
  if (spec.bossColorSwitch) tags.push('变色双王');
  else if (spec.wave.some((w) => w.isBoss)) tags.push('皇冠Boss');
  if (spec.wave.some((w) => (w.hp ?? 1) >= 3 && !w.isBoss)) tags.push('3血重甲');
  else if (spec.wave.some((w) => w.modifiers?.includes('ice_shell'))) tags.push('冰糖护甲');
  if (spec.gridPuzzle) {
    if (spec.gridPuzzle.garages && spec.gridPuzzle.garages.length > 0) tags.push('地下车库');
    if (spec.gridPuzzle.cannons.some((c) => c.padlocked)) tags.push('金锁钥匙');
    if (spec.gridPuzzle.cannons.some((c) => c.linkedSpecIndex !== undefined)) tags.push('能量连体');
    if (spec.gridPuzzle.cannons.some((c) => (c.iceCount ?? 0) > 0)) tags.push('冰冻计数');
    if (spec.gridPuzzle.cannons.some((c) => c.mysteryHidden)) tags.push('问号盲盒');
    if (spec.gridPuzzle.cannons.some((c) => c.length === 2)) tags.push('双格重炮');
    tags.push(`${spec.gridPuzzle.rows}×${spec.gridPuzzle.cols}棋盘`);
  } else {
    if (spec.columns.some((c) => c.some((q) => q.ribbonLinkedNext))) tags.push('双连丝带');
    if (spec.columns.some((c) => c.some((q) => q.mystery))) tags.push('盲盒?');
    if (spec.columnCount === 4) tags.push('4列掘进');
  }

  const totalHp = spec.wave.reduce((acc, w) => acc + resolveWaveItemHp(w), 0);
  let ammoMax = 6;
  if (spec.gridPuzzle) {
    for (const c of spec.gridPuzzle.cannons) ammoMax = Math.max(ammoMax, c.ammo);
    for (const g of spec.gridPuzzle.garages ?? []) {
      for (const q of g.queue) ammoMax = Math.max(ammoMax, q.ammo);
    }
  } else {
    for (const col of spec.columns) {
      for (const q of col) ammoMax = Math.max(ammoMax, q.ammo ?? 6);
    }
  }

  const recommendedWorkshopLv = Math.max(1, Math.min(15, Math.floor((spec.id - 1) / 2.0) + 1));
  return {
    difficultyLabel: roleMeta.label,
    difficultyBgHex: roleMeta.bgHex,
    difficultyTextHex: roleMeta.textHex,
    mechanicTags: tags.slice(0, 3),
    recommendedWorkshopLv,
    totalTargets: spec.wave.length,
    totalHp,
    ammoMax,
    colorCount: spec.colors.length,
  };
}

export interface ShopkeeperRank {
  level: number;
  title: string;
  nextStars: number;
}

export function getShopkeeperRank(totalStars: number, unlockedLevel: number): ShopkeeperRank {
  const score = totalStars + (unlockedLevel - 1) * 2;
  if (score >= 100) return { level: 6, title: '皇家独角兽店主', nextStars: 150 };
  if (score >= 70) return { level: 5, title: '极光甜点大师', nextStars: 100 };
  if (score >= 45) return { level: 4, title: '马卡龙名匠', nextStars: 70 };
  if (score >= 24) return { level: 3, title: '泡芙魔术师', nextStars: 45 };
  if (score >= 10) return { level: 2, title: '奶油主理人', nextStars: 24 };
  return { level: 1, title: '见习甜品师', nextStars: 10 };
}

export function getLocalDateKey(nowMs = Date.now()): string {
  const d = new Date(nowMs);
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}
