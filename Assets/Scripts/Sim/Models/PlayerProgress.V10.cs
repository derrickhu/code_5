using System;
using System.Collections.Generic;

namespace SanGuo.Sim
{
    /// <summary>
    /// 《三国占城令》v1.0.0 全量持久化存档分部类（SchemaVersion = 4）与幂等迁移/冲突合档引擎。
    /// 保留与 v0.7.0 全部字段 100% 向下兼容，绝不清空老玩家进度。
    /// </summary>
    public sealed partial class PlayerProgress
    {
        public const int CurrentSchemaVersion = 4;

        // ==================== 5 大货币（Coins / Wood 已在主文件声明，此处补齐后 3 货币） ====================
        public int Scrolls = 40;          // 兵法残卷（符文 + 宝物升级）
        public int Jade = 120;            // 玉璧（坊市卡匣/宝物匣/折扣碎片）
        public int ArenaTickets = 5;      // 演武令（演武匹配 & 扫荡真实扣券，零死货币！）
        public const int MaxDailyFreeArenaTickets = 5;

        // ==================== 24 卡牌 + 3 套 8 卡自由编队 + 6 宝物 ====================
        public CardOwnedEntry[] OwnedCards;
        public DeckPresetData[] DeckPresets;
        public int ActiveDeckPreset = 0;
        public int[] ArtifactLevels;      // length 6: 0=未解锁, 1..20
        public int ActiveArtifactId = 0;

        // ==================== 60 关战役 + 无尽 + 60 格领地 + 4 槽真实倒计时军匣 ====================
        public int HighestCampaignStage = 0; // 已通关最高关号 0..60
        public int EndlessFloor = 60;        // 61+ 无尽层
        public int RoyalExpansionRank = 0;   // 60 格满后「王城扩建」木材高阶吞吐阀
        public int MilitaryRank = 0;         // v1.0.7「军衔殿堂」铜钱高阶吞吐阀（0..30，每阶永久 +1.5% 攻血 + 三国官职荣誉！）
        public int WeeklyEndlessScore = 0;   // v1.0.7「无尽九州词条周赛」本周积分
        public string SeasonId = "S1_CHIBI_2026"; // v1.0.8 长线 14 日赛季战令当前赛季 ID
        public int SeasonPassExp = 0;        // 赛季军功经验（100/阶，满 10 阶）
        public int SeasonPassFreeMask = 0;   // bit 0..9 免费军功轨已领掩码
        public bool SeasonPassAdvUnlocked = false; // 观礼激活纯 IAA 进阶赤壁战令
        public int SeasonPassAdvMask = 0;    // bit 0..9 进阶赤壁轨已领掩码
        public List<string> ClaimedRemoteGiftCodes = new List<string>(); // 远程热更密令防重领记录
        public bool DailyShareRewardClaimed = false;        // 每日首次微信群炫耀战报领 +120 玉璧
        public bool DailyFriendAssistClaimed = false;       // 每日好友借将助战激活态
        public bool FriendAssistActiveForNextMatch = false; // 下局开战生效 +10% 友军士气光环
        public long LastIdleClaimUtcSec = 0L;
        public ChestSlotData[] TimedChests;  // 4 槽位真实倒计时军匣

        // ==================== 每日刷新 + 7 日目标 + 16 成就 + 24 奖杯 + 坊市 + 观影阶梯 + 当日倍速 ====================
        public int LastResetDayKey = 0;      // UTC+8 yyyyMMdd
        public int LoginDays = 1;
        public int DailyActivePoints = 0;
        public int DailyActiveChestMask = 0; // bit 0..4 (20/40/60/80/100)
        public int[] DailyQuestProgress;     // length 8
        public int DailyQuestClaimedMask = 0;
        public int SevenDayClaimedMask = 0;  // bit 0..13
        public int AchievementClaimedMask = 0; // bit 0..15
        public int TrophyClaimedMask = 0;    // bit 0..23
        public int GiftCodeMask = 0;         // bit 0..3
        public ShopOfferSlot[] ShopOffers;   // length 6
        public bool ShopFreeIcebreakerClaimed = false;

        // 纯 IAA 零漏水日频控 & 观影阶梯
        public int DailyAdWatchCount = 0;
        public int DailyAdMilestoneMask = 0; // bit 0..3 (1/3/6/9)
        public int DailyDoubleChestCount = 0;
        public int DailyDoubleWoodCount = 0;
        public int DailyShopRefreshCount = 0;
        public int DailyTicketRefillCount = 0;
        public int DailyOffline2xCount = 0;
        public int DailySpeedRvCount = 0;         // 0=未激活, 1=20分钟, >=2=今日全天（UTC+8 0点清零）
        public long SpeedPrivilegeUntilUtcSec = 0L;
        public int SpeedPrivilegeDayKey = 0;
        public int DailySweepsUsed = 0;

        // 累计统计 & 抽卡保底 & FTUE
        public int FtueStep = 0;
        public int UnlockedFeaturesMask = 1; // bit 0 (Campaign) 默认解锁
        public int TotalBattles = 0;
        public int WinStreak = 0;
        public int BestWinStreak = 0;
        public int TotalMerges = 0;
        public int TotalChestsOpened = 0;
        public int TotalCardsUpgraded = 0;
        public int TotalUltimatesCast = 0;
        public int TotalAdsWatched = 0;
        public int GachaPullCount = 0;
        public int GachaEpicPity = 0;
        public int GachaLegendPity = 0;
        public int TotalArenaTicketsSpent = 0;

        // 未来长线扩展包（JsonUtility 友好，自动参与云端冲突合档）
        public List<SaveIntEntry> ExtensionInts = new List<SaveIntEntry>();
        public List<SaveStringEntry> ExtensionStrings = new List<SaveStringEntry>();
        public long CreatedUtcSec = 0L;
        public long LastSaveUtcSec = 0L;

        public void EnsureV10Integrity(long nowUtcSec = 0L)
        {
            EnsureInitialized();
            if (nowUtcSec <= 0L) nowUtcSec = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (CreatedUtcSec <= 0L) CreatedUtcSec = nowUtcSec;
            if (LastIdleClaimUtcSec <= 0L) LastIdleClaimUtcSec = nowUtcSec;

            // 1. 24 卡完整阵列（初始开放 8 张核心卡组成开局蜀汉 8 卡阵容，立即可体验完整循环）
            if (OwnedCards == null || OwnedCards.Length < MasterCatalog.Cards.Length)
            {
                var old = OwnedCards;
                OwnedCards = new CardOwnedEntry[MasterCatalog.Cards.Length];
                for (int i = 0; i < OwnedCards.Length; i++)
                {
                    if (old != null && i < old.Length && old[i] != null)
                        OwnedCards[i] = old[i];
                    else
                        OwnedCards[i] = new CardOwnedEntry { CardId = i, Unlocked = false, Level = 1, Fragments = 0 };
                    OwnedCards[i].CardId = i;
                    OwnedCards[i].EnsureValid();
                }
            }
            else
            {
                for (int i = 0; i < OwnedCards.Length; i++)
                {
                    if (OwnedCards[i] == null) OwnedCards[i] = new CardOwnedEntry { CardId = i };
                    OwnedCards[i].CardId = i;
                    OwnedCards[i].EnsureValid();
                }
            }

            // 保障初始 8 卡必然已解锁（蜀汉枪兵0, 白毦亲卫1, 诸葛连弩2, 张飞3, 关羽4, 赵云5, 屯田粮仓11, 连弩箭塔16）
            int[] starterCards = { 0, 1, 2, 3, 4, 5, 11, 16 };
            for (int i = 0; i < starterCards.Length; i++)
                OwnedCards[starterCards[i]].Unlocked = true;

            // 2. 3 套 8 卡自由编队预设
            if (DeckPresets == null || DeckPresets.Length < 3)
            {
                var oldP = DeckPresets;
                DeckPresets = new[]
                {
                    new DeckPresetData { PresetName = "蜀汉连营", CardIds = new[] { 11, 16, 0, 1, 2, 3, 4, 5 } },
                    new DeckPresetData { PresetName = "魏武铁壁", CardIds = new[] { 11, 16, 6, 7, 8, 9, 10, 0 } },
                    new DeckPresetData { PresetName = "江东焚天", CardIds = new[] { 11, 17, 12, 13, 14, 15, 4, 5 } },
                };
                if (oldP != null)
                    for (int i = 0; i < Math.Min(oldP.Length, 3); i++)
                        if (oldP[i] != null) DeckPresets[i] = oldP[i];
            }
            for (int i = 0; i < DeckPresets.Length; i++) DeckPresets[i].EnsureValid();
            ActiveDeckPreset = Math.Max(0, Math.Min(2, ActiveDeckPreset));

            // 3. 6 件宝物（赤壁火船默认 Lv.1）
            if (ArtifactLevels == null || ArtifactLevels.Length < MasterCatalog.Artifacts.Length)
            {
                var oldA = ArtifactLevels;
                ArtifactLevels = new int[MasterCatalog.Artifacts.Length];
                if (oldA != null)
                    for (int i = 0; i < Math.Min(oldA.Length, ArtifactLevels.Length); i++)
                        ArtifactLevels[i] = Math.Max(0, Math.Min(20, oldA[i]));
            }
            if (ArtifactLevels[0] < 1) ArtifactLevels[0] = 1;
            ActiveArtifactId = Math.Max(0, Math.Min(ArtifactLevels.Length - 1, ActiveArtifactId));
            if (ArtifactLevels[ActiveArtifactId] <= 0) ActiveArtifactId = 0;

            // 4. 4 槽位真实倒计时军匣
            if (TimedChests == null || TimedChests.Length < 4)
            {
                var oldC = TimedChests;
                TimedChests = new ChestSlotData[4];
                for (int i = 0; i < 4; i++)
                    TimedChests[i] = (oldC != null && i < oldC.Length && oldC[i] != null) ? oldC[i] : new ChestSlotData();
                if (oldC == null)
                {
                    // 新号第 1 槽送一个已就绪的新手青铜军匣，强化前 3 分钟开箱爽感
                    TimedChests[0] = new ChestSlotData { Tier = 1, DurationSec = 900, UnlockAtUtcSec = nowUtcSec - 1L };
                }
            }

            // 5. 每日任务进度与坊市 6 槽
            if (DailyQuestProgress == null || DailyQuestProgress.Length < MasterCatalog.DailyQuests.Length)
            {
                var oldQ = DailyQuestProgress;
                DailyQuestProgress = new int[MasterCatalog.DailyQuests.Length];
                if (oldQ != null)
                    for (int i = 0; i < Math.Min(oldQ.Length, DailyQuestProgress.Length); i++)
                        DailyQuestProgress[i] = Math.Max(0, oldQ[i]);
            }
            if (string.IsNullOrEmpty(SeasonId)) SeasonId = "S1_CHIBI_2026";
            if (ClaimedRemoteGiftCodes == null) ClaimedRemoteGiftCodes = new List<string>();
            if (ShopOffers == null || ShopOffers.Length < 6)
                ShopOffers = EconomyService.BuildDailyShopOffers(this, new Random((int)(nowUtcSec % 99991L) + 17));

            if (ExtensionInts == null) ExtensionInts = new List<SaveIntEntry>();
            if (ExtensionStrings == null) ExtensionStrings = new List<SaveStringEntry>();
            if (TerritoryTilesUnlocked < 0) TerritoryTilesUnlocked = 0;
            if (TerritoryTilesUnlocked > 60) TerritoryTilesUnlocked = 60;
            if (ArenaTickets < 0) ArenaTickets = 0;
            if (EndlessFloor < 60) EndlessFloor = 60;
            UnlockedFeaturesMask |= 1; // Campaign 永远解锁
            SyncLegacySixCardLevels();
        }

        public void SyncLegacySixCardLevels()
        {
            if (OwnedCards == null || OwnedCards.Length < 17) return;
            if (CardLevels == null || CardLevels.Length < 6) CardLevels = new[] { 1, 1, 1, 1, 1, 1 };
            CardLevels[0] = Math.Min(10, OwnedCards[0].Level);
            CardLevels[1] = Math.Min(10, OwnedCards[2].Level);
            CardLevels[2] = Math.Min(10, OwnedCards[4].Level);
            CardLevels[3] = Math.Min(10, OwnedCards[5].Level);
            CardLevels[4] = Math.Min(10, OwnedCards[11].Level);
            CardLevels[5] = Math.Min(10, OwnedCards[16].Level);
        }

        public DeckPresetData ActiveDeck
        {
            get
            {
                EnsureV10Integrity();
                return DeckPresets[Math.Max(0, Math.Min(2, ActiveDeckPreset))];
            }
        }

        public CardOwnedEntry GetOwnedCard(int cardId)
        {
            EnsureV10Integrity();
            if (cardId < 0 || cardId >= OwnedCards.Length) return OwnedCards[0];
            return OwnedCards[cardId];
        }

        public int GetUnlockedCardCount()
        {
            EnsureV10Integrity();
            int c = 0;
            for (int i = 0; i < OwnedCards.Length; i++)
                if (OwnedCards[i].Unlocked) c++;
            return c;
        }

        public bool IsFeatureUnlocked(FeatureId id) => (UnlockedFeaturesMask & (1 << (int)id)) != 0;
        public void UnlockFeature(FeatureId id) => UnlockedFeaturesMask |= (1 << (int)id);

        public int GetExtensionInt(string key, int defaultValue = 0)
        {
            if (ExtensionInts == null || string.IsNullOrEmpty(key)) return defaultValue;
            for (int i = 0; i < ExtensionInts.Count; i++)
                if (ExtensionInts[i].Key == key) return ExtensionInts[i].Value;
            return defaultValue;
        }

        public void SetExtensionInt(string key, int value, bool monotonicMax = false)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (ExtensionInts == null) ExtensionInts = new List<SaveIntEntry>();
            for (int i = 0; i < ExtensionInts.Count; i++)
            {
                if (ExtensionInts[i].Key == key)
                {
                    ExtensionInts[i].Value = monotonicMax ? Math.Max(ExtensionInts[i].Value, value) : value;
                    ExtensionInts[i].MonotonicMax = monotonicMax || ExtensionInts[i].MonotonicMax;
                    return;
                }
            }
            ExtensionInts.Add(new SaveIntEntry { Key = key, Value = value, MonotonicMax = monotonicMax });
        }

        public bool IsSpeedPrivilegeActive(long nowUtcSec, int todayDayKey)
        {
            if (SpeedPrivilegeDayKey != todayDayKey) return false;
            if (DailySpeedRvCount >= 2) return true; // 当日看满 2 次 = 今日全天，UTC+8 0 点自动重置！
            return DailySpeedRvCount == 1 && SpeedPrivilegeUntilUtcSec > nowUtcSec;
        }
    }

    /// <summary>
    /// 幂等版本迁移（v1/v2/v3 → v4）与分布式云端冲突单调合档器。
    /// </summary>
    public static class SaveMigrator
    {
        public static PlayerProgress CreateFreshProgress(long nowUtcSec = 0L)
        {
            if (nowUtcSec <= 0L) nowUtcSec = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var p = new PlayerProgress
            {
                SchemaVersion = PlayerProgress.CurrentSchemaVersion,
                NickName = "蜀汉主公",
                Trophies = 1000,
                UnlockedStage = 2,
                Coins = 240,
                Wood = 100,
                Scrolls = 40,
                Jade = 120,
                ArenaTickets = PlayerProgress.MaxDailyFreeArenaTickets,
                TerritoryTilesUnlocked = 0,
                HighestCampaignStage = 0,
                LoginDays = 1,
                LastResetDayKey = EconomyService.GetUtc8DayKey(nowUtcSec),
                CreatedUtcSec = nowUtcSec,
                LastSaveUtcSec = nowUtcSec,
                LastIdleClaimUtcSec = nowUtcSec,
            };
            p.EnsureV10Integrity(nowUtcSec);
            // 新手初始送 6 张主力碎片，首战结束立刻能体验升级爽感！
            p.OwnedCards[0].Fragments = 4;
            p.OwnedCards[2].Fragments = 4;
            p.OwnedCards[4].Fragments = 4;
            p.OwnedCards[11].Fragments = 4;
            return p;
        }

        public static PlayerProgress MigrateToCurrent(PlayerProgress p, long nowUtcSec = 0L)
        {
            if (p == null) return null;
            if (nowUtcSec <= 0L) nowUtcSec = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            bool upgradingFromV3 = p.SchemaVersion < 4;
            int[] legacyCardsSnapshot = null;
            int[] legacyChestsSnapshot = null;
            if (upgradingFromV3)
            {
                if (p.CardLevels != null) legacyCardsSnapshot = (int[])p.CardLevels.Clone();
                if (p.ChestSlots != null) legacyChestsSnapshot = (int[])p.ChestSlots.Clone();
            }

            p.EnsureV10Integrity(nowUtcSec);

            if (upgradingFromV3)
            {
                // 将旧版 v0.4–v0.7 的 6 卡等级无损迁移到 24 卡体系
                int[] mapIds = { 0, 2, 4, 5, 11, 16 };
                if (legacyCardsSnapshot != null)
                {
                    for (int i = 0; i < Math.Min(legacyCardsSnapshot.Length, mapIds.Length); i++)
                    {
                        var oc = p.OwnedCards[mapIds[i]];
                        oc.Unlocked = true;
                        oc.Level = Math.Max(oc.Level, Math.Max(1, legacyCardsSnapshot[i]));
                    }
                }
                // 迁移旧版 3 槽军匣
                if (legacyChestsSnapshot != null)
                {
                    for (int i = 0; i < Math.Min(legacyChestsSnapshot.Length, 3); i++)
                    {
                        if (legacyChestsSnapshot[i] > 0)
                        {
                            int dur = EconomyService.ChestDurationSec(legacyChestsSnapshot[i]);
                            p.TimedChests[i] = new ChestSlotData { Tier = legacyChestsSnapshot[i], DurationSec = dur, UnlockAtUtcSec = 0L };
                        }
                    }
                }
                if (p.ArenaTickets <= 0) p.ArenaTickets = PlayerProgress.MaxDailyFreeArenaTickets;
                if (p.LastResetDayKey <= 0) p.LastResetDayKey = EconomyService.GetUtc8DayKey(nowUtcSec);
                if (p.LoginDays <= 0) p.LoginDays = 1;
                p.SchemaVersion = PlayerProgress.CurrentSchemaVersion;
            }

            FeatureRegistry.SyncMilestoneUnlocks(p);
            p.SyncLegacySixCardLevels();
            p.LastSaveUtcSec = nowUtcSec;
            return p;
        }

        /// <summary>云端 409 STALE_UPDATE 冲突安全单调合并：绝不丢失更高等级、领地、活跃倒计时、新手完成态与单调扩展项。</summary>
        public static PlayerProgress MergeConflict(PlayerProgress local, PlayerProgress cloud)
        {
            if (local == null) return MigrateToCurrent(cloud);
            if (cloud == null) return MigrateToCurrent(local);
            local.EnsureV10Integrity();
            cloud.EnsureV10Integrity();

            bool localAhead = local.HighestCampaignStage > cloud.HighestCampaignStage
                           || (local.HighestCampaignStage == cloud.HighestCampaignStage && local.Power >= cloud.Power);
            var dst = localAhead ? local : cloud;
            var oth = localAhead ? cloud : local;

            dst.HighestCampaignStage = Math.Max(dst.HighestCampaignStage, oth.HighestCampaignStage);
            dst.EndlessFloor = Math.Max(dst.EndlessFloor, oth.EndlessFloor);
            dst.TerritoryTilesUnlocked = Math.Max(dst.TerritoryTilesUnlocked, oth.TerritoryTilesUnlocked);
            dst.RoyalExpansionRank = Math.Max(dst.RoyalExpansionRank, oth.RoyalExpansionRank);
            dst.MilitaryRank = Math.Max(dst.MilitaryRank, oth.MilitaryRank);
            dst.WeeklyEndlessScore = Math.Max(dst.WeeklyEndlessScore, oth.WeeklyEndlessScore);
            if (string.Equals(dst.SeasonId, oth.SeasonId, StringComparison.Ordinal))
            {
                dst.SeasonPassExp = Math.Max(dst.SeasonPassExp, oth.SeasonPassExp);
                dst.SeasonPassFreeMask |= oth.SeasonPassFreeMask;
                dst.SeasonPassAdvUnlocked = dst.SeasonPassAdvUnlocked || oth.SeasonPassAdvUnlocked;
                dst.SeasonPassAdvMask |= oth.SeasonPassAdvMask;
            }
            if (oth.ClaimedRemoteGiftCodes != null)
            {
                if (dst.ClaimedRemoteGiftCodes == null) dst.ClaimedRemoteGiftCodes = new List<string>();
                for (int i = 0; i < oth.ClaimedRemoteGiftCodes.Count; i++)
                    if (!dst.ClaimedRemoteGiftCodes.Contains(oth.ClaimedRemoteGiftCodes[i]))
                        dst.ClaimedRemoteGiftCodes.Add(oth.ClaimedRemoteGiftCodes[i]);
            }
            dst.Trophies = Math.Max(dst.Trophies, oth.Trophies);
            dst.MatchesWon = Math.Max(dst.MatchesWon, oth.MatchesWon);
            dst.MatchesPlayed = Math.Max(dst.MatchesPlayed, oth.MatchesPlayed);
            dst.TotalBattles = Math.Max(dst.TotalBattles, oth.TotalBattles);
            dst.WinStreak = Math.Max(dst.WinStreak, oth.WinStreak);
            dst.BestWinStreak = Math.Max(dst.BestWinStreak, oth.BestWinStreak);
            dst.TotalMerges = Math.Max(dst.TotalMerges, oth.TotalMerges);
            dst.TotalChestsOpened = Math.Max(dst.TotalChestsOpened, oth.TotalChestsOpened);
            dst.TotalCardsUpgraded = Math.Max(dst.TotalCardsUpgraded, oth.TotalCardsUpgraded);
            dst.TotalUltimatesCast = Math.Max(dst.TotalUltimatesCast, oth.TotalUltimatesCast);
            dst.TotalAdsWatched = Math.Max(dst.TotalAdsWatched, oth.TotalAdsWatched);
            dst.LoginDays = Math.Max(dst.LoginDays, oth.LoginDays);
            dst.TutorialDone = dst.TutorialDone || oth.TutorialDone;
            dst.FtueStep = Math.Max(dst.FtueStep, oth.FtueStep);
            dst.UnlockedFeaturesMask |= oth.UnlockedFeaturesMask;
            dst.SevenDayClaimedMask |= oth.SevenDayClaimedMask;
            dst.AchievementClaimedMask |= oth.AchievementClaimedMask;
            dst.TrophyClaimedMask |= oth.TrophyClaimedMask;
            dst.GiftCodeMask |= oth.GiftCodeMask;

            // 卡牌等级、解锁态与符文等级严格取大
            for (int i = 0; i < Math.Min(dst.OwnedCards.Length, oth.OwnedCards.Length); i++)
            {
                var a = dst.OwnedCards[i];
                var b = oth.OwnedCards[i];
                a.Unlocked = a.Unlocked || b.Unlocked;
                a.Level = Math.Max(a.Level, b.Level);
                a.Fragments = Math.Max(a.Fragments, b.Fragments);
                for (int r = 0; r < 4; r++)
                    a.RuneLevels[r] = Math.Max(a.RuneLevels[r], b.RuneLevels[r]);
            }

            // 宝物等级严格取大
            for (int i = 0; i < Math.Min(dst.ArtifactLevels.Length, oth.ArtifactLevels.Length); i++)
                dst.ArtifactLevels[i] = Math.Max(dst.ArtifactLevels[i], oth.ArtifactLevels[i]);

            // 4 槽军匣活跃倒计时保护（同槽双端均倒计时取更早完工时间防加速丢失！）
            for (int i = 0; i < 4; i++)
            {
                var a = dst.TimedChests[i];
                var b = oth.TimedChests[i];
                if (a.IsEmpty && !b.IsEmpty)
                {
                    dst.TimedChests[i] = b;
                }
                else if (a.Tier == b.Tier && a.Tier > 0)
                {
                    if (a.UnlockAtUtcSec <= 0L && b.UnlockAtUtcSec > 0L)
                        a.UnlockAtUtcSec = b.UnlockAtUtcSec;
                    else if (a.UnlockAtUtcSec > 0L && b.UnlockAtUtcSec > 0L)
                        a.UnlockAtUtcSec = Math.Min(a.UnlockAtUtcSec, b.UnlockAtUtcSec);
                }
            }

            // MonotonicMax 扩展项自动取大
            if (oth.ExtensionInts != null)
            {
                for (int i = 0; i < oth.ExtensionInts.Count; i++)
                {
                    var e = oth.ExtensionInts[i];
                    if (e.MonotonicMax) dst.SetExtensionInt(e.Key, e.Value, true);
                }
            }

            return MigrateToCurrent(dst);
        }
    }
}
