using System;
using System.Collections.Generic;

namespace SanGuo.Sim
{
    public sealed class FeatureDescriptor
    {
        public readonly FeatureId Id;
        public readonly string Key;
        public readonly string Name;
        public readonly string ShortLockTag; // 严格 <= 5 字，杜绝 HUD 锁标挤爆
        public readonly string UnlockHint;
        public readonly int RequiredStage;   // 0=初始解锁, >=1 需通关该关
        public readonly int TargetTab;       // 0=坊市, 1=牌库, 2=出征, 3=九州, 4=军务
        public readonly Func<PlayerProgress, bool> UnlockCondition;
        public readonly Func<PlayerProgress, long, bool> RedDotEvaluator;

        public FeatureDescriptor(FeatureId id, string key, string name, string lockTag, string hint,
            int reqStage, int targetTab, Func<PlayerProgress, bool> cond, Func<PlayerProgress, long, bool> redDot)
        {
            Id = id; Key = key; Name = name; ShortLockTag = lockTag; UnlockHint = hint;
            RequiredStage = reqStage; TargetTab = targetTab; UnlockCondition = cond; RedDotEvaluator = redDot;
        }
    }

    public sealed class QuestGoalDescriptor
    {
        public readonly QuestGoalType Goal;
        public readonly FeatureId JumpFeature;
        public readonly int JumpTab;
        public readonly int JumpSubTab;
        public readonly Func<PlayerProgress, int> CumulativeReader;

        public QuestGoalDescriptor(QuestGoalType goal, FeatureId jumpFeat, int tab, int subTab, Func<PlayerProgress, int> reader)
        {
            Goal = goal; JumpFeature = jumpFeat; JumpTab = tab; JumpSubTab = subTab; CumulativeReader = reader;
        }
    }

    /// <summary>
    /// 声明式功能解锁与红点单一真源注册表（严格 100% 覆盖全部 FeatureId，锁标 ≤5 字，未解锁 0 红点泄漏）。
    /// </summary>
    public static class FeatureRegistry
    {
        static readonly Dictionary<FeatureId, FeatureDescriptor> _map = Build();

        static Dictionary<FeatureId, FeatureDescriptor> Build()
        {
            var d = new Dictionary<FeatureId, FeatureDescriptor>();
            void Reg(FeatureDescriptor fd) => d[fd.Id] = fd;

            Reg(new FeatureDescriptor(FeatureId.Campaign, "campaign", "九州战役", "首战开启", "进入主战场即可出征", 0, 2,
                _ => true,
                (p, now) => HasAnyReadyChest(p, now)));

            Reg(new FeatureDescriptor(FeatureId.Deck, "deck", "阵容牌库", "1关解锁", "通关第 1 关解锁牌库与强化", 1, 1,
                p => p.HighestCampaignStage >= 1 || p.MatchesWon >= 1,
                (p, _) => HasUpgradeableCard(p)));

            Reg(new FeatureDescriptor(FeatureId.Territory, "territory", "九州领地", "2关解锁", "通关第 2 关解锁 60 格领地开荒", 2, 3,
                p => p.HighestCampaignStage >= 2 || p.TerritoryTilesUnlocked > 0,
                (p, now) => (p.TerritoryTilesUnlocked < 60 && p.Wood >= EconomyService.TerritoryTileWoodCost(p.TerritoryTilesUnlocked))
                         || (now - p.LastIdleClaimUtcSec >= 3600L)));

            Reg(new FeatureDescriptor(FeatureId.Shop, "shop", "军需坊市", "3关解锁", "通关第 3 关解锁坊市与名将抽卡", 3, 0,
                p => p.HighestCampaignStage >= 3,
                (p, _) => !p.ShopFreeIcebreakerClaimed || HasClaimableAdMilestone(p)));

            Reg(new FeatureDescriptor(FeatureId.QuestHub, "quest_hub", "每日军务", "3关解锁", "通关第 3 关解锁每日活跃与7日礼", 3, 4,
                p => p.HighestCampaignStage >= 3,
                (p, _) => HasAnyClaimableQuestOrMilestone(p)));

            Reg(new FeatureDescriptor(FeatureId.Arena, "arena", "公平演武", "4关解锁", "通关第 4 关解锁演武场与天梯", 4, 2,
                p => p.HighestCampaignStage >= 4 || p.Trophies > 1000,
                (p, _) => HasClaimableTrophyMilestone(p)));

            Reg(new FeatureDescriptor(FeatureId.ArtifactHall, "artifact", "主公宝物", "5关解锁", "通关第 5 关解锁 6 件主公宝物", 5, 1,
                p => p.HighestCampaignStage >= 5,
                (p, _) => HasUpgradeableArtifact(p)));

            Reg(new FeatureDescriptor(FeatureId.FriendRoom, "friend_room", "好友约战", "4关解锁", "通关第 4 关解锁 4 位房号好友切磋", 4, 2,
                p => p.HighestCampaignStage >= 4,
                (_, __) => false));

            Reg(new FeatureDescriptor(FeatureId.RoyalExpansion, "royal_expansion", "王城扩建", "满格解锁", "翻开全部 60 格九州领地解锁王城扩建", 60, 3,
                p => p.TerritoryTilesUnlocked >= 60,
                (p, _) => p.TerritoryTilesUnlocked >= 60 && p.Wood >= EconomyService.RoyalExpansionWoodCost(p.RoyalExpansionRank)));

            Reg(new FeatureDescriptor(FeatureId.EndlessConquest, "endless", "无尽群雄", "60关解锁", "通关全部 60 关九州战役解锁无尽榜", 60, 2,
                p => p.HighestCampaignStage >= 60,
                (_, __) => false));

            return d;
        }

        public static bool TryGet(FeatureId id, out FeatureDescriptor desc) => _map.TryGetValue(id, out desc);
        public static FeatureDescriptor Get(FeatureId id) => _map[id];
        public static IEnumerable<FeatureDescriptor> All => _map.Values;

        public static string GetShortLockTag(FeatureId id) => _map.TryGetValue(id, out var d) ? d.ShortLockTag : "未解锁";

        public static bool IsUnlocked(PlayerProgress prog, FeatureId id, LiveOpsConfigPayload liveOps = null)
        {
            if (prog == null) return false;
            if (_map.TryGetValue(id, out var d) && LiveOpsEvaluator.IsFeatureDisabledRemotely(liveOps, d.Key))
                return false;
            return prog.IsFeatureUnlocked(id);
        }

        /// <summary>红点铁律：未解锁功能永远返回 false，绝不发生 FTUE 红点泄漏！</summary>
        public static bool HasRedDot(PlayerProgress prog, FeatureId id, long nowUtcSec, LiveOpsConfigPayload liveOps = null)
        {
            if (!IsUnlocked(prog, id, liveOps)) return false;
            return _map.TryGetValue(id, out var d) && d.RedDotEvaluator != null && d.RedDotEvaluator(prog, nowUtcSec);
        }

        public static List<FeatureId> SyncMilestoneUnlocks(PlayerProgress prog)
        {
            var newly = new List<FeatureId>();
            if (prog == null) return newly;
            foreach (var kv in _map)
            {
                if (!prog.IsFeatureUnlocked(kv.Key) && kv.Value.UnlockCondition(prog))
                {
                    prog.UnlockFeature(kv.Key);
                    newly.Add(kv.Key);
                }
            }
            return newly;
        }

        static bool HasAnyReadyChest(PlayerProgress p, long now)
        {
            if (p.TimedChests == null) return false;
            for (int i = 0; i < p.TimedChests.Length; i++)
                if (p.TimedChests[i] != null && p.TimedChests[i].IsReady(now)) return true;
            return false;
        }

        static bool HasUpgradeableCard(PlayerProgress p)
        {
            if (p.OwnedCards == null) return false;
            for (int i = 0; i < p.OwnedCards.Length; i++)
            {
                var oc = p.OwnedCards[i];
                if (!oc.Unlocked || oc.Level >= 30) continue;
                if (p.Coins >= EconomyService.CardUpgradeCoinCost(oc.Level) && oc.Fragments >= EconomyService.CardUpgradeFragCost(oc.Level))
                    return true;
            }
            return false;
        }

        static bool HasUpgradeableArtifact(PlayerProgress p)
        {
            if (p.ArtifactLevels == null) return false;
            for (int i = 0; i < p.ArtifactLevels.Length; i++)
            {
                int lv = p.ArtifactLevels[i];
                if (lv > 0 && lv < 20 && p.Scrolls >= EconomyService.ArtifactUpgradeScrollCost(lv)) return true;
            }
            return false;
        }

        static bool HasClaimableAdMilestone(PlayerProgress p)
        {
            for (int i = 0; i < MasterCatalog.DailyAdMilestones.Length; i++)
                if (p.DailyAdWatchCount >= MasterCatalog.DailyAdMilestones[i] && (p.DailyAdMilestoneMask & (1 << i)) == 0)
                    return true;
            return false;
        }

        static bool HasClaimableTrophyMilestone(PlayerProgress p)
        {
            for (int i = 0; i < MasterCatalog.TrophyMilestones.Length; i++)
                if (p.Trophies >= MasterCatalog.TrophyMilestones[i].RequiredTrophies && (p.TrophyClaimedMask & (1 << i)) == 0)
                    return true;
            return false;
        }

        static bool HasAnyClaimableQuestOrMilestone(PlayerProgress p)
        {
            for (int i = 0; i < MasterCatalog.DailyQuests.Length; i++)
            {
                if ((p.DailyQuestClaimedMask & (1 << i)) == 0 && p.DailyQuestProgress[i] >= MasterCatalog.DailyQuests[i].Target)
                    return true;
            }
            for (int i = 0; i < MasterCatalog.DailyActiveThresholds.Length; i++)
            {
                if ((p.DailyActiveChestMask & (1 << i)) == 0 && p.DailyActivePoints >= MasterCatalog.DailyActiveThresholds[i])
                    return true;
            }
            for (int i = 0; i < MasterCatalog.SevenDayTasks.Length; i++)
            {
                var t = MasterCatalog.SevenDayTasks[i];
                if (t.UnlockDay <= p.LoginDays && (p.SevenDayClaimedMask & (1 << i)) == 0
                    && QuestGoalRegistry.ReadCumulative(p, t.Goal) >= t.Target)
                    return true;
            }
            for (int i = 0; i < MasterCatalog.Achievements.Length; i++)
            {
                var a = MasterCatalog.Achievements[i];
                if ((p.AchievementClaimedMask & (1 << i)) == 0 && QuestGoalRegistry.ReadCumulative(p, a.Goal) >= a.Target)
                    return true;
            }
            if (SeasonPassService.HasAnyClaimable(p)) return true;
            return false;
        }
    }

    /// <summary>
    /// 声明式任务目标进度读取与「一键前往精准殿堂/子页签」路由单一真源注册表。
    /// </summary>
    public static class QuestGoalRegistry
    {
        static readonly Dictionary<QuestGoalType, QuestGoalDescriptor> _map = Build();

        static Dictionary<QuestGoalType, QuestGoalDescriptor> Build()
        {
            var d = new Dictionary<QuestGoalType, QuestGoalDescriptor>();
            void Reg(QuestGoalDescriptor q) => d[q.Goal] = q;

            Reg(new QuestGoalDescriptor(QuestGoalType.PlayBattle,      FeatureId.Campaign,  2, 0, p => p.TotalBattles));
            Reg(new QuestGoalDescriptor(QuestGoalType.WinBattle,       FeatureId.Campaign,  2, 0, p => p.MatchesWon));
            Reg(new QuestGoalDescriptor(QuestGoalType.MergeBarracks,   FeatureId.Campaign,  2, 0, p => p.TotalMerges));
            Reg(new QuestGoalDescriptor(QuestGoalType.UpgradeCard,     FeatureId.Deck,      1, 0, p => p.TotalCardsUpgraded));
            Reg(new QuestGoalDescriptor(QuestGoalType.UnlockTerritory, FeatureId.Territory, 3, 0, p => p.TerritoryTilesUnlocked));
            Reg(new QuestGoalDescriptor(QuestGoalType.OpenChest,       FeatureId.Campaign,  2, 0, p => p.TotalChestsOpened));
            Reg(new QuestGoalDescriptor(QuestGoalType.CastUltimate,    FeatureId.Campaign,  2, 0, p => p.TotalUltimatesCast));
            Reg(new QuestGoalDescriptor(QuestGoalType.WatchAd,         FeatureId.Shop,      0, 2, p => p.TotalAdsWatched));
            Reg(new QuestGoalDescriptor(QuestGoalType.ClaimShop,       FeatureId.Shop,      0, 0, p => p.GachaPullCount + (p.ShopFreeIcebreakerClaimed ? 1 : 0)));
            Reg(new QuestGoalDescriptor(QuestGoalType.ReachStage,      FeatureId.Campaign,  2, 0, p => p.HighestCampaignStage));
            Reg(new QuestGoalDescriptor(QuestGoalType.ReachTrophy,     FeatureId.Arena,     2, 1, p => p.Trophies));
            Reg(new QuestGoalDescriptor(QuestGoalType.CollectCards,    FeatureId.Deck,      1, 0, p => p.GetUnlockedCardCount()));

            return d;
        }

        public static bool TryGet(QuestGoalType goal, out QuestGoalDescriptor desc) => _map.TryGetValue(goal, out desc);
        public static QuestGoalDescriptor Get(QuestGoalType goal) => _map[goal];
        public static int ReadCumulative(PlayerProgress prog, QuestGoalType goal) =>
            prog != null && _map.TryGetValue(goal, out var d) ? d.CumulativeReader(prog) : 0;
    }
}
