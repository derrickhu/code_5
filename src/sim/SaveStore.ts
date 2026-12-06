import { DualSlotStorage } from '@gp/publish-sdk';
import type { PublishStorageAdapter } from '@gp/publish-sdk';
import { DIY_CHARMS, TOTAL_CAMPAIGN_LEVELS } from '../balance/chapters';
import {
  DAILY_QUESTS,
  getLocalDateKey,
  MAX_DAILY_GACHA_ADS,
  rollGachaReward,
  SEVEN_DAY_REWARDS,
  TACTICAL_BOOSTERS,
  type DailyQuestMetric,
  type GachaRewardSlot,
  type TacticalBoosterKey,
} from '../balance/metaSystems';
import {
  computeOfflineJarCoins,
  computeWorkshopBuffs,
  DECOR_THEMES,
  getBlasterChargeUpgradeCost,
  getKittenNestUpgradeCost,
  MAX_WORKSHOP_LV,
} from '../balance/workshop';
import { SAVE_BACKUP_KEY, SAVE_PRIMARY_KEY } from '../core/CloudConfig';
import { createHostStorageAdapter } from '../core/PlatformApi';
import type { SaveData, WorkshopBuffs } from './types';

const PRIMARY_KEY = SAVE_PRIMARY_KEY;
const BACKUP_KEY = SAVE_BACKUP_KEY;
export const CURRENT_SCHEMA_VERSION = 3;

function makeShortCode(): string {
  const chars = '23456789ABCDEFGHJKLMNPQRSTUVWXYZ';
  let out = 'CB';
  for (let i = 0; i < 6; i++) out += chars[Math.floor(Math.random() * chars.length)];
  return out;
}

export function createDefaultSave(nowMs = Date.now()): SaveData {
  const today = getLocalDateKey(nowMs);
  return {
    schemaVersion: CURRENT_SCHEMA_VERSION,
    version: 3,
    updatedAt: nowMs,
    unlockedLevel: 1,
    currentLevel: 1,
    stars: 0,
    levelStars: {},
    coins: 180, // Starter coins so player can try their first Workshop upgrade or Booster smoothly
    blasterChargeLv: 1,
    kittenNestLv: 1,
    boosters: {
      vip_airlift: 2,
      shuffle_queue: 2,
      rainbow_clear: 1,
      bonus_slot: 1,
    },
    checkInDay: 0,
    lastCheckInDate: '',
    dailyQuestDate: today,
    dailyProgress: { pops: 0, merges: 0, wins: 0, workshop: 0 },
    dailyClaimedIds: [],
    dailyGachaDate: today,
    dailyGachaFreeUsed: false,
    dailyGachaAdCount: 0,
    dailyChallengeDate: today,
    dailyChallengeClearedIds: [],
    unlockedCharms: ['charm_macaron_cat'], // Starter showcase charm on the Home Sweet Shop counter!
    ownedDecorIds: ['decor_strawberry'],
    equippedDecorId: 'decor_strawberry',
    // Seed 90 min ago so first-time testers can immediately see & claim the Offline Cream Jar!
    lastOfflineClaimAt: nowMs - 90 * 60 * 1000,
    consecutiveFailsByLevel: {},
    bgmMuted: false,
    sfxMuted: false,
    totalPopped: 0,
    totalMerges: 0,
    playerShortCode: makeShortCode(),
    seenGuides: {},
    ext: {},
  };
}

/** Lossless v1/v2 -> v3 schema migration (Long-term Extensibility Slot #1). */
export function migrateSaveData(raw: Partial<SaveData>, nowMs = Date.now()): SaveData {
  const def = createDefaultSave(nowMs);
  const rawBoosters = (raw.boosters ?? {}) as Partial<SaveData['boosters']>;
  const rawDaily = (raw.dailyProgress ?? {}) as Partial<SaveData['dailyProgress']>;
  const unlockedCharms =
    Array.isArray(raw.unlockedCharms) && raw.unlockedCharms.length > 0
      ? raw.unlockedCharms
      : ['charm_macaron_cat'];

  return {
    ...def,
    ...raw,
    schemaVersion: CURRENT_SCHEMA_VERSION,
    version: 3,
    updatedAt:
      typeof raw.updatedAt === 'number' && Number.isFinite(raw.updatedAt) && raw.updatedAt > 0
        ? raw.updatedAt
        : nowMs,
    coins: typeof raw.coins === 'number' && Number.isFinite(raw.coins) ? Math.max(0, raw.coins) : def.coins,
    levelStars: raw.levelStars && typeof raw.levelStars === 'object' ? { ...raw.levelStars } : {},
    blasterChargeLv: Math.max(1, Math.min(MAX_WORKSHOP_LV, raw.blasterChargeLv ?? 1)),
    kittenNestLv: Math.max(1, Math.min(MAX_WORKSHOP_LV, raw.kittenNestLv ?? 1)),
    boosters: {
      vip_airlift: Math.max(0, Number(rawBoosters.vip_airlift ?? def.boosters.vip_airlift)),
      shuffle_queue: Math.max(0, Number(rawBoosters.shuffle_queue ?? def.boosters.shuffle_queue)),
      rainbow_clear: Math.max(0, Number(rawBoosters.rainbow_clear ?? def.boosters.rainbow_clear)),
      bonus_slot: Math.max(0, Number(rawBoosters.bonus_slot ?? def.boosters.bonus_slot)),
    },
    checkInDay: Math.max(0, Math.min(7, Number(raw.checkInDay ?? 0))),
    lastCheckInDate: typeof raw.lastCheckInDate === 'string' ? raw.lastCheckInDate : '',
    dailyQuestDate: typeof raw.dailyQuestDate === 'string' ? raw.dailyQuestDate : def.dailyQuestDate,
    dailyProgress: {
      pops: Math.max(0, Number(rawDaily.pops ?? 0)),
      merges: Math.max(0, Number(rawDaily.merges ?? 0)),
      wins: Math.max(0, Number(rawDaily.wins ?? 0)),
      workshop: Math.max(0, Number(rawDaily.workshop ?? 0)),
    },
    dailyClaimedIds: Array.isArray(raw.dailyClaimedIds) ? raw.dailyClaimedIds : [],
    dailyGachaDate: typeof raw.dailyGachaDate === 'string' ? raw.dailyGachaDate : def.dailyGachaDate,
    dailyGachaFreeUsed: Boolean(raw.dailyGachaFreeUsed),
    dailyGachaAdCount: Math.max(0, Number(raw.dailyGachaAdCount ?? 0)),
    dailyChallengeDate: typeof raw.dailyChallengeDate === 'string' ? raw.dailyChallengeDate : def.dailyChallengeDate,
    dailyChallengeClearedIds: Array.isArray(raw.dailyChallengeClearedIds) ? raw.dailyChallengeClearedIds : [],
    unlockedCharms,
    ownedDecorIds:
      Array.isArray(raw.ownedDecorIds) && raw.ownedDecorIds.length > 0 ? raw.ownedDecorIds : ['decor_strawberry'],
    equippedDecorId: raw.equippedDecorId || 'decor_strawberry',
    lastOfflineClaimAt: typeof raw.lastOfflineClaimAt === 'number' ? raw.lastOfflineClaimAt : def.lastOfflineClaimAt,
    consecutiveFailsByLevel:
      raw.consecutiveFailsByLevel && typeof raw.consecutiveFailsByLevel === 'object'
        ? raw.consecutiveFailsByLevel
        : {},
    playerShortCode: raw.playerShortCode || def.playerShortCode,
    seenGuides:
      raw.seenGuides && typeof raw.seenGuides === 'object' ? { ...raw.seenGuides } : {},
    ext: raw.ext && typeof raw.ext === 'object' ? raw.ext : {},
  };
}

export class SaveStore {
  private readonly adapter: PublishStorageAdapter;
  private readonly dirtyListeners = new Set<() => void>();
  private readonly changeListeners = new Set<() => void>();
  data: SaveData;

  constructor(adapter?: PublishStorageAdapter) {
    this.adapter = adapter ?? createHostStorageAdapter();
    this.data = this.load();
    this.rolloverDailyIfNeeded();
  }

  onDirty(listener: () => void): () => void {
    this.dirtyListeners.add(listener);
    return () => this.dirtyListeners.delete(listener);
  }

  onChange(listener: () => void): () => void {
    this.changeListeners.add(listener);
    return () => this.changeListeners.delete(listener);
  }

  private emitDirty(): void {
    for (const cb of this.dirtyListeners) {
      try { cb(); } catch { /* isolate */ }
    }
    this.emitChange();
  }

  private emitChange(): void {
    for (const cb of this.changeListeners) {
      try { cb(); } catch { /* isolate */ }
    }
  }

  private load(): SaveData {
    const raw = DualSlotStorage.readWithBackupFallback(this.adapter, PRIMARY_KEY, BACKUP_KEY);
    if (!raw) {
      const fresh = createDefaultSave();
      this.persist(fresh);
      return fresh;
    }
    try {
      const parsed = JSON.parse(raw) as Partial<SaveData>;
      const migrated = migrateSaveData(parsed);
      if (parsed.schemaVersion !== CURRENT_SCHEMA_VERSION || !parsed.updatedAt) {
        this.persist(migrated);
      }
      return migrated;
    } catch {
      return createDefaultSave();
    }
  }

  save(): void {
    this.data.updatedAt = Math.max(Date.now(), (this.data.updatedAt || 0) + 1);
    this.persist(this.data);
    this.emitDirty();
  }

  /**
   * 标配清档核心（本地主备双槽物理清空 + 重建第 1 关全新初始档）。
   * 必须由受门控的 PublishBridge.gmWipeSave() 调用，并同步触发云端覆写。
   */
  wipeToFresh(nowMs = Date.now()): SaveData {
    const keepBgm = this.data.bgmMuted;
    const keepSfx = this.data.sfxMuted;
    DualSlotStorage.removeBoth(this.adapter, PRIMARY_KEY, BACKUP_KEY);
    const fresh = createDefaultSave(nowMs);
    fresh.bgmMuted = keepBgm;
    fresh.sfxMuted = keepSfx;
    fresh.updatedAt = nowMs;
    this.data = fresh;
    this.persist(this.data);
    this.emitChange();
    return this.data;
  }

  /** 下行导入云端权威存档（保留本机静音开关，写回双槽且不反向标脏）。 */
  importCloudSnapshot(raw: Partial<SaveData>, remoteUpdatedAt?: number): SaveData {
    const keepBgm = this.data.bgmMuted;
    const keepSfx = this.data.sfxMuted;
    const migrated = migrateSaveData(raw, remoteUpdatedAt || Date.now());
    migrated.bgmMuted = keepBgm;
    migrated.sfxMuted = keepSfx;
    if (remoteUpdatedAt && remoteUpdatedAt > 0) {
      migrated.updatedAt = remoteUpdatedAt;
    }
    this.data = migrated;
    this.persist(this.data);
    this.emitChange();
    return this.data;
  }

  exportCloudPayload(): SaveData {
    return JSON.parse(JSON.stringify(this.data)) as SaveData;
  }

  /** GM 专用纯数据操作（必须经 PublishBridge.isGmAllowed() 校验后才可调用） */
  gmJumpToLevel(levelId: number): number {
    const clamped = Math.max(1, Math.min(TOTAL_CAMPAIGN_LEVELS, Math.round(levelId)));
    this.data.unlockedLevel = Math.max(this.data.unlockedLevel, clamped);
    this.data.currentLevel = clamped;
    this.save();
    return clamped;
  }

  gmUnlockAllLevels(): void {
    this.data.unlockedLevel = TOTAL_CAMPAIGN_LEVELS;
    this.save();
  }

  gmGrantResources(coins: number, boostersEach: number): void {
    if (coins > 0) this.data.coins += coins;
    if (boostersEach > 0) {
      this.data.boosters.vip_airlift += boostersEach;
      this.data.boosters.shuffle_queue += boostersEach;
      this.data.boosters.rainbow_clear += boostersEach;
      this.data.boosters.bonus_slot += boostersEach;
    }
    this.save();
  }

  gmMaxWorkshop(): void {
    this.data.blasterChargeLv = MAX_WORKSHOP_LV;
    this.data.kittenNestLv = MAX_WORKSHOP_LV;
    this.save();
  }

  gmUnlockAllCharms(): void {
    for (const c of DIY_CHARMS) {
      if (!this.data.unlockedCharms.includes(c.id)) {
        this.data.unlockedCharms.push(c.id);
      }
    }
    this.save();
  }

  private persist(payload: SaveData): void {
    DualSlotStorage.writeWithBackupRotation(this.adapter, PRIMARY_KEY, BACKUP_KEY, JSON.stringify(payload));
  }

  rolloverDailyIfNeeded(nowMs = Date.now()): void {
    const today = getLocalDateKey(nowMs);
    let dirty = false;
    if (this.data.dailyQuestDate !== today) {
      this.data.dailyQuestDate = today;
      this.data.dailyProgress = { pops: 0, merges: 0, wins: 0, workshop: 0 };
      this.data.dailyClaimedIds = [];
      dirty = true;
    }
    if (this.data.dailyGachaDate !== today) {
      this.data.dailyGachaDate = today;
      this.data.dailyGachaFreeUsed = false;
      this.data.dailyGachaAdCount = 0;
      dirty = true;
    }
    if (this.data.dailyChallengeDate !== today) {
      this.data.dailyChallengeDate = today;
      this.data.dailyChallengeClearedIds = [];
      dirty = true;
    }
    if (dirty) this.save();
  }

  getWorkshopBuffs(): WorkshopBuffs {
    return computeWorkshopBuffs(this.data.blasterChargeLv, this.data.kittenNestLv);
  }

  getConsecutiveFails(levelId: number): number {
    return this.data.consecutiveFailsByLevel[String(levelId)] ?? 0;
  }

  getLevelStars(levelId: number): number {
    return Math.max(0, Math.min(3, this.data.levelStars[String(levelId)] ?? 0));
  }

  getTotalCampaignStars(): number {
    let sum = 0;
    for (let i = 1; i <= TOTAL_CAMPAIGN_LEVELS; i++) {
      sum += this.getLevelStars(i);
    }
    return Math.max(sum, this.data.stars);
  }

  getChapterStars(chapterIndex1Based: number): { earned: number; max: number } {
    const start = (chapterIndex1Based - 1) * 5 + 1;
    let earned = 0;
    for (let lv = start; lv < start + 5; lv++) {
      earned += this.getLevelStars(lv);
    }
    return { earned, max: 15 };
  }

  recordLevelFail(levelId: number): void {
    const k = String(levelId);
    this.data.consecutiveFailsByLevel[k] = (this.data.consecutiveFailsByLevel[k] ?? 0) + 1;
    this.save();
  }

  /** Select an unlocked mainline campaign level directly from the Home screen stage plaque! */
  selectMainlineLevel(levelId: number): number {
    const clamped = Math.max(1, Math.min(this.data.unlockedLevel, Math.round(levelId)));
    if (this.data.currentLevel !== clamped) {
      this.data.currentLevel = clamped;
      this.save();
    }
    return clamped;
  }

  /** Daily Special Challenge Trials (independent from mainline campaign L1..L30) */
  isDailyChallengeCleared(challengeId: string, nowMs = Date.now()): boolean {
    this.rolloverDailyIfNeeded(nowMs);
    return this.data.dailyChallengeClearedIds.includes(challengeId);
  }

  getDailyChallengeClearedCount(nowMs = Date.now()): number {
    this.rolloverDailyIfNeeded(nowMs);
    return this.data.dailyChallengeClearedIds.length;
  }

  recordDailyChallengeWin(
    challengeId: string,
    rewardCoins: number,
    rewardBooster: TacticalBoosterKey,
    rewardBoosterCount: number,
    popped: number,
    merges: number,
    nowMs = Date.now(),
  ): { firstClearToday: boolean; coinsGranted: number; boosterGranted: number } {
    this.rolloverDailyIfNeeded(nowMs);
    const firstClearToday = !this.data.dailyChallengeClearedIds.includes(challengeId);
    let coinsGranted = 0;
    let boosterGranted = 0;
    if (firstClearToday) {
      this.data.dailyChallengeClearedIds.push(challengeId);
      coinsGranted = rewardCoins;
      boosterGranted = rewardBoosterCount;
      this.data.coins += coinsGranted;
      this.data.boosters[rewardBooster] = (this.data.boosters[rewardBooster] ?? 0) + boosterGranted;
    } else {
      // Practice replay still gives a small sweet coin bonus
      coinsGranted = 25;
      this.data.coins += coinsGranted;
    }
    this.data.totalPopped += popped;
    this.data.totalMerges += merges;
    this.data.dailyProgress.pops += popped;
    this.data.dailyProgress.merges += merges;
    this.data.dailyProgress.wins += 1;
    this.save();
    return { firstClearToday, coinsGranted, boosterGranted };
  }

  recordLevelWin(
    levelId: number,
    starsEarned: number,
    coinsEarned: number,
    popped: number,
    merges: number,
    charmId?: string,
  ): boolean {
    this.rolloverDailyIfNeeded();
    let newlyUnlockedCharm = false;
    const clampedStars = Math.max(1, Math.min(3, starsEarned));
    const prevStars = this.getLevelStars(levelId);
    if (clampedStars > prevStars) {
      this.data.levelStars[String(levelId)] = clampedStars;
      this.data.stars += clampedStars - prevStars;
    }
    this.data.coins += coinsEarned;
    this.data.totalPopped += popped;
    this.data.totalMerges += merges;
    this.data.dailyProgress.pops += popped;
    this.data.dailyProgress.merges += merges;
    this.data.dailyProgress.wins += 1;
    this.data.consecutiveFailsByLevel[String(levelId)] = 0;
    this.data.unlockedLevel = Math.max(this.data.unlockedLevel, Math.min(TOTAL_CAMPAIGN_LEVELS, levelId + 1));
    this.data.currentLevel = Math.min(TOTAL_CAMPAIGN_LEVELS, levelId + 1);
    if (charmId && !this.data.unlockedCharms.includes(charmId)) {
      this.data.unlockedCharms.push(charmId);
      newlyUnlockedCharm = true;
    }
    this.save();
    return newlyUnlockedCharm;
  }

  /** Workshop upgrades */
  upgradeBlasterCharge(): boolean {
    this.rolloverDailyIfNeeded();
    if (this.data.blasterChargeLv >= MAX_WORKSHOP_LV) return false;
    const cost = getBlasterChargeUpgradeCost(this.data.blasterChargeLv);
    if (this.data.coins < cost) return false;
    this.data.coins -= cost;
    this.data.blasterChargeLv++;
    this.data.dailyProgress.workshop += 1;
    this.save();
    return true;
  }

  upgradeKittenNest(): boolean {
    this.rolloverDailyIfNeeded();
    if (this.data.kittenNestLv >= MAX_WORKSHOP_LV) return false;
    const cost = getKittenNestUpgradeCost(this.data.kittenNestLv);
    if (this.data.coins < cost) return false;
    this.data.coins -= cost;
    this.data.kittenNestLv++;
    this.data.dailyProgress.workshop += 1;
    this.save();
    return true;
  }

  canAffordAnyWorkshopUpgrade(): boolean {
    const c1 = getBlasterChargeUpgradeCost(this.data.blasterChargeLv);
    const c2 = getKittenNestUpgradeCost(this.data.kittenNestLv);
    return (c1 > 0 && this.data.coins >= c1) || (c2 > 0 && this.data.coins >= c2);
  }

  /** Tactical Boosters */
  getBoosterCount(key: TacticalBoosterKey): number {
    return this.data.boosters[key] ?? 0;
  }

  addBooster(key: TacticalBoosterKey, count: number): void {
    if (count <= 0) return;
    this.data.boosters[key] = (this.data.boosters[key] ?? 0) + count;
    this.save();
  }

  consumeBoosterInventoryOnly(key: TacticalBoosterKey): boolean {
    if ((this.data.boosters[key] ?? 0) > 0) {
      this.data.boosters[key]--;
      this.save();
      return true;
    }
    return false;
  }

  consumeBoosterOrCoins(key: TacticalBoosterKey): 'inventory' | 'coins' | 'need_ad' {
    if ((this.data.boosters[key] ?? 0) > 0) {
      this.data.boosters[key]--;
      this.save();
      return 'inventory';
    }
    const meta = TACTICAL_BOOSTERS.find((b) => b.key === key);
    if (meta && this.data.coins >= meta.coinCost) {
      this.data.coins -= meta.coinCost;
      this.save();
      return 'coins';
    }
    return 'need_ad';
  }

  /** Progressive feature disclosure (gradually unlock meta tabs after early wins). */
  getTabUnlockLevel(tab: 'shelf' | 'workshop' | 'home' | 'map' | 'welfare'): number {
    switch (tab) {
      case 'home':
        return 1;
      case 'workshop':
      case 'shelf':
        return 2; // Unlocked after clearing Level 1
      case 'welfare':
        return 3; // Unlocked after clearing Level 2
      case 'map':
        return 4; // Unlocked after clearing Level 3
    }
  }

  isTabUnlocked(tab: 'shelf' | 'workshop' | 'home' | 'map' | 'welfare'): boolean {
    return this.data.unlockedLevel >= this.getTabUnlockLevel(tab);
  }

  hasSeenGuide(guideId: string): boolean {
    return Boolean(this.data.seenGuides[guideId]);
  }

  markGuideSeen(guideId: string): void {
    if (this.data.seenGuides[guideId]) return;
    this.data.seenGuides[guideId] = true;
    this.save();
  }

  /** Returns the highest-priority newly unlocked meta tab awaiting a Home pointer bubble. */
  getPendingHomeGuideTab(): 'workshop' | 'welfare' | 'map' | 'shelf' | null {
    const order: Array<'workshop' | 'welfare' | 'map' | 'shelf'> = ['workshop', 'welfare', 'map', 'shelf'];
    for (const tab of order) {
      if (this.isTabUnlocked(tab) && !this.hasSeenGuide(`welcome_${tab}`) && !this.hasSeenGuide(`home_hint_${tab}`)) {
        return tab;
      }
    }
    return null;
  }

  /** 7-Day Sign-In */
  canClaimCheckIn(nowMs = Date.now()): boolean {
    const today = getLocalDateKey(nowMs);
    if (this.data.lastCheckInDate === today) return false;
    return true;
  }

  getNextCheckInDay(): number {
    return (this.data.checkInDay % 7) + 1;
  }

  claimCheckIn(multiplier = 1, nowMs = Date.now()): { day: number; coins: number; booster?: TacticalBoosterKey; boosterCount: number } | null {
    if (!this.canClaimCheckIn(nowMs)) return null;
    const day = this.getNextCheckInDay();
    const spec = SEVEN_DAY_REWARDS[day - 1];
    const coins = Math.round(spec.coins * multiplier);
    const boosterCount = spec.booster ? Math.round((spec.boosterCount ?? 1) * multiplier) : 0;
    this.data.coins += coins;
    if (spec.booster && boosterCount > 0) {
      this.data.boosters[spec.booster] = (this.data.boosters[spec.booster] ?? 0) + boosterCount;
    }
    this.data.checkInDay = day;
    this.data.lastCheckInDate = getLocalDateKey(nowMs);
    this.save();
    return { day, coins, booster: spec.booster, boosterCount };
  }

  /** Daily Quests */
  getDailyMetricValue(metric: DailyQuestMetric): number {
    this.rolloverDailyIfNeeded();
    return this.data.dailyProgress[metric] ?? 0;
  }

  isDailyQuestClaimed(questId: string): boolean {
    this.rolloverDailyIfNeeded();
    return this.data.dailyClaimedIds.includes(questId);
  }

  getClaimableDailyQuestCount(): number {
    this.rolloverDailyIfNeeded();
    let n = 0;
    for (const q of DAILY_QUESTS) {
      if (!this.data.dailyClaimedIds.includes(q.id) && this.data.dailyProgress[q.metric] >= q.target) {
        n++;
      }
    }
    return n;
  }

  claimDailyQuest(questId: string): { coins: number; booster?: TacticalBoosterKey; boosterCount: number } | null {
    this.rolloverDailyIfNeeded();
    const spec = DAILY_QUESTS.find((q) => q.id === questId);
    if (!spec) return null;
    if (this.data.dailyClaimedIds.includes(questId)) return null;
    if (this.data.dailyProgress[spec.metric] < spec.target) return null;
    this.data.dailyClaimedIds.push(questId);
    this.data.coins += spec.rewardCoins;
    const bCnt = spec.rewardBooster ? (spec.rewardBoosterCount ?? 1) : 0;
    if (spec.rewardBooster && bCnt > 0) {
      this.data.boosters[spec.rewardBooster] = (this.data.boosters[spec.rewardBooster] ?? 0) + bCnt;
    }
    this.save();
    return { coins: spec.rewardCoins, booster: spec.rewardBooster, boosterCount: bCnt };
  }

  /** Lucky Bubble Gacha */
  canFreeGacha(nowMs = Date.now()): boolean {
    this.rolloverDailyIfNeeded(nowMs);
    return !this.data.dailyGachaFreeUsed;
  }

  getRemainingAdGacha(nowMs = Date.now()): number {
    this.rolloverDailyIfNeeded(nowMs);
    return Math.max(0, MAX_DAILY_GACHA_ADS - this.data.dailyGachaAdCount);
  }

  spinGacha(useAd: boolean, nowMs = Date.now()): GachaRewardSlot | null {
    this.rolloverDailyIfNeeded(nowMs);
    if (!useAd) {
      if (this.data.dailyGachaFreeUsed) return null;
      this.data.dailyGachaFreeUsed = true;
    } else {
      if (this.data.dailyGachaAdCount >= MAX_DAILY_GACHA_ADS) return null;
      this.data.dailyGachaAdCount++;
    }
    const reward = rollGachaReward();
    if (reward.coins) this.data.coins += reward.coins;
    if (reward.booster && reward.boosterCount) {
      this.data.boosters[reward.booster] = (this.data.boosters[reward.booster] ?? 0) + reward.boosterCount;
    }
    this.save();
    return reward;
  }

  hasAnyWelfareRedDot(nowMs = Date.now()): boolean {
    return this.canClaimCheckIn(nowMs) || this.getClaimableDailyQuestCount() > 0 || this.canFreeGacha(nowMs);
  }

  /** Showcase Decor */
  buyOrEquipDecor(decorId: string): 'equipped' | 'bought' | 'insufficient' | 'invalid' {
    const spec = DECOR_THEMES.find((d) => d.id === decorId);
    if (!spec) return 'invalid';
    if (this.data.ownedDecorIds.includes(decorId)) {
      this.data.equippedDecorId = decorId;
      this.save();
      return 'equipped';
    }
    if (this.data.coins < spec.costCoins) return 'insufficient';
    this.data.coins -= spec.costCoins;
    this.data.ownedDecorIds.push(decorId);
    this.data.equippedDecorId = decorId;
    this.save();
    return 'bought';
  }

  claimOfflineJar(multiplier = 1, nowMs = Date.now()): number {
    const { coins } = computeOfflineJarCoins(this.data.lastOfflineClaimAt, nowMs, this.data.kittenNestLv);
    const grant = Math.max(0, Math.round(coins * multiplier));
    if (grant <= 0) return 0;
    this.data.coins += grant;
    this.data.lastOfflineClaimAt = nowMs;
    this.save();
    return grant;
  }

  grantBonusCoins(amount: number): void {
    if (amount <= 0) return;
    this.data.coins += amount;
    this.save();
  }

  toggleBgm(): boolean {
    this.data.bgmMuted = !this.data.bgmMuted;
    this.save();
    return this.data.bgmMuted;
  }

  toggleSfx(): boolean {
    this.data.sfxMuted = !this.data.sfxMuted;
    this.save();
    return this.data.sfxMuted;
  }
}
