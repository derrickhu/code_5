using System;
using System.Collections.Generic;

namespace SanGuo.Sim
{
    public sealed class SessionEventBus
    {
        public event Action<int, int> PowerChanged;
        public event Action<FeatureId> FeatureUnlocked;
        public event Action<string, RewardBundle> RewardGranted;
        public event Action<int, bool> StageCleared;
        public event Action<int> DailyResetOccurred;
        public event Action<string> MetaEventEmitted;
        public event Action SessionMutated;

        internal void EmitPowerChanged(int from, int to) => PowerChanged?.Invoke(from, to);
        internal void EmitFeatureUnlocked(FeatureId id) => FeatureUnlocked?.Invoke(id);
        internal void EmitRewardGranted(string tag, RewardBundle b) => RewardGranted?.Invoke(tag, b);
        internal void EmitStageCleared(int stage, bool first) => StageCleared?.Invoke(stage, first);
        internal void EmitDailyReset(int dayKey) => DailyResetOccurred?.Invoke(dayKey);
        internal void EmitMeta(string msg) => MetaEventEmitted?.Invoke(msg);
        internal void EmitMutated() => SessionMutated?.Invoke();
    }

    public static class DailyResetService
    {
        static readonly List<(string Id, Action<PlayerProgress, int> Handler)> _customHandlers = new List<(string, Action<PlayerProgress, int>)>();

        public static void RegisterCustomResetHandler(string id, Action<PlayerProgress, int> handler)
        {
            if (string.IsNullOrEmpty(id) || handler == null) return;
            for (int i = 0; i < _customHandlers.Count; i++)
                if (_customHandlers[i].Id == id) return;
            _customHandlers.Add((id, handler));
        }

        public static void ClearCustomHandlersForTest() => _customHandlers.Clear();

        public static bool EnsureDailyReset(PlayerProgress p, long nowUtcSec, Random rng)
        {
            if (p == null) return false;
            p.EnsureV10Integrity(nowUtcSec);
            int today = EconomyService.GetUtc8DayKey(nowUtcSec);
            if (p.LastResetDayKey == today) return false;

            if (p.LastResetDayKey > 0) p.LoginDays++;
            p.LastResetDayKey = today;

            // 1. 重置每日活跃、每日任务、观影阶梯、频控与演武令恢复
            p.DailyActivePoints = 0;
            p.DailyActiveChestMask = 0;
            p.DailyQuestClaimedMask = 0;
            for (int i = 0; i < p.DailyQuestProgress.Length; i++) p.DailyQuestProgress[i] = 0;

            p.DailyAdWatchCount = 0;
            p.DailyAdMilestoneMask = 0;
            p.DailyDoubleChestCount = 0;
            p.DailyDoubleWoodCount = 0;
            p.DailyShopRefreshCount = 0;
            p.DailyTicketRefillCount = 0;
            p.DailyOffline2xCount = 0;
            p.DailySweepsUsed = 0;
            p.DailyShareRewardClaimed = false;
            p.DailyFriendAssistClaimed = false;

            // 当日倍速特权严格在 UTC+8 零点清零（杜绝永久放水漏水！）
            p.DailySpeedRvCount = 0;
            p.SpeedPrivilegeUntilUtcSec = 0L;
            p.SpeedPrivilegeDayKey = today;

            // 演武令每日补满至 5 枚（若玩家囤有超过 5 枚不扣除）
            if (p.ArenaTickets < PlayerProgress.MaxDailyFreeArenaTickets)
                p.ArenaTickets = PlayerProgress.MaxDailyFreeArenaTickets;

            // 刷新坊市 6 格货架与每日免费破冰礼
            p.ShopFreeIcebreakerClaimed = false;
            p.ShopOffers = EconomyService.BuildDailyShopOffers(p, rng ?? new Random(today));

            for (int i = 0; i < _customHandlers.Count; i++)
                _customHandlers[i].Handler?.Invoke(p, today);

            return true;
        }
    }

    /// <summary>
    /// 《三国占城令》v1.0.0 局外全系统聚合根（纯 C# 确定性核心）：
    /// - 集中式 CommitMutation 原子级联（Stats -> PowerChanged -> Unlocks -> Save -> RedDots -> EventBus）；
    /// - 唯一发奖网关 RewardGrant（纯 IAA 首发 + 未来版号混变零重构接口）；
    /// - 完整支撑 30 天三画像确定性仿真单测、15m FTUE 单测与 Unity 视图层零公式漂移。
    /// </summary>
    public sealed partial class GameSession
    {
        public PlayerProgress Progress { get; private set; }
        public LiveOpsConfigPayload LiveOps { get; set; }
        public readonly SessionEventBus Events = new SessionEventBus();
        public Func<long> NowUtcSecProvider { get; set; } = () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public Action<PlayerProgress> OnSaveRequested { get; set; }

        readonly Random _rng;
        int _commitDepth;
        MutationFlags _pendingFlags;
        int _cachedPower;

        public long NowUtcSec => NowUtcSecProvider != null ? NowUtcSecProvider() : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public int TodayDayKey => EconomyService.GetUtc8DayKey(NowUtcSec);
        public int CurrentPower => _cachedPower;
        public bool SaveDirty { get; private set; }

        public GameSession(PlayerProgress initial = null, int rngSeed = 0, LiveOpsConfigPayload liveOps = null)
        {
            SeasonPassService.EnsureStatContributorRegistered();
            _rng = rngSeed != 0 ? new Random(rngSeed) : new Random(Environment.TickCount ^ 0x5A3C);
            LiveOps = liveOps ?? LiveOpsConfigPayload.CreateSafeDefault();
            Progress = initial != null ? SaveMigrator.MigrateToCurrent(initial, NowUtcSec) : SaveMigrator.CreateFreshProgress(NowUtcSec);
            SeasonPassService.EnsureSeasonSynced(Progress, LiveOps);
            _cachedPower = StatAggregator.EvaluatePower(Progress);
            CheckDailyReset();
        }

        public void ApplyLiveOpsConfig(LiveOpsConfigPayload nextCfg)
        {
            if (nextCfg == null) return;
            LiveOps = nextCfg;
            if (SeasonPassService.EnsureSeasonSynced(Progress, LiveOps))
                CommitMutation(MutationFlags.All);
            else
                CommitMutation(MutationFlags.RedDots);
        }

        public void ReplaceProgress(PlayerProgress next, bool emitReset = false)
        {
            Progress = next != null ? SaveMigrator.MigrateToCurrent(next, NowUtcSec) : SaveMigrator.CreateFreshProgress(NowUtcSec);
            _cachedPower = StatAggregator.EvaluatePower(Progress);
            CheckDailyReset();
            CommitMutation(MutationFlags.All);
            if (emitReset) Events.EmitMeta("save_replaced");
        }

        public bool CheckDailyReset()
        {
            if (DailyResetService.EnsureDailyReset(Progress, NowUtcSec, _rng))
            {
                Events.EmitDailyReset(Progress.LastResetDayKey);
                CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
                return true;
            }
            return false;
        }

        public void CommitMutation(MutationFlags flags)
        {
            _pendingFlags |= flags;
            if (_commitDepth > 0) return;
            _commitDepth++;
            try
            {
                while (_pendingFlags != MutationFlags.None)
                {
                    var cur = _pendingFlags;
                    _pendingFlags = MutationFlags.None;

                    if ((cur & MutationFlags.Stats) != 0)
                    {
                        Progress.SyncLegacySixCardLevels();
                        int nextPower = StatAggregator.EvaluatePower(Progress);
                        if (nextPower != _cachedPower)
                        {
                            int prev = _cachedPower;
                            _cachedPower = nextPower;
                            Events.EmitPowerChanged(prev, nextPower);
                        }
                    }

                    if ((cur & MutationFlags.Unlocks) != 0)
                    {
                        var unlocked = FeatureRegistry.SyncMilestoneUnlocks(Progress);
                        for (int i = 0; i < unlocked.Count; i++)
                            Events.EmitFeatureUnlocked(unlocked[i]);
                    }

                    if ((cur & MutationFlags.Save) != 0)
                    {
                        Progress.LastSaveUtcSec = NowUtcSec;
                        SaveDirty = true;
                        OnSaveRequested?.Invoke(Progress);
                    }

                    if ((cur & MutationFlags.RedDots) != 0)
                    {
                        Events.EmitMutated();
                    }
                }
            }
            finally
            {
                _commitDepth--;
            }
        }

        public void ClearSaveDirty() => SaveDirty = false;

        /// <summary>全游统一发奖网关（纯 IAA 与未来版号混变唯一出口）。</summary>
        public void GrantReward(RewardSource source, RewardBundle b)
        {
            if (b == null || b.IsEmpty) return;
            if (b.Coins > 0) Progress.Coins += b.Coins;
            if (b.Wood > 0) Progress.Wood += b.Wood;
            if (b.Scrolls > 0) Progress.Scrolls += b.Scrolls;
            if (b.Jade > 0) Progress.Jade += b.Jade;
            if (b.ArenaTickets > 0) Progress.ArenaTickets += b.ArenaTickets;
            if (b.CardId >= 0 && b.CardId < Progress.OwnedCards.Length && b.CardFragments > 0)
            {
                var oc = Progress.OwnedCards[b.CardId];
                oc.Unlocked = true;
                oc.Fragments += b.CardFragments;
            }
            if (b.UnlockArtifactId >= 0 && b.UnlockArtifactId < Progress.ArtifactLevels.Length)
            {
                if (Progress.ArtifactLevels[b.UnlockArtifactId] <= 0)
                    Progress.ArtifactLevels[b.UnlockArtifactId] = 1;
                else
                    Progress.Scrolls += 120;
            }
            Events.EmitRewardGranted(source.ToString(), b);
            CommitMutation(MutationFlags.All);
        }

        public void BumpDailyQuest(QuestGoalType goal, int amount = 1)
        {
            if (amount <= 0) return;
            for (int i = 0; i < MasterCatalog.DailyQuests.Length; i++)
            {
                if (MasterCatalog.DailyQuests[i].Goal == goal)
                    Progress.DailyQuestProgress[i] += amount;
            }
        }

        public void RecordAdWatched(string placement)
        {
            CheckDailyReset();
            Progress.DailyAdWatchCount++;
            Progress.TotalAdsWatched++;
            BumpDailyQuest(QuestGoalType.WatchAd, 1);
            CommitMutation(MutationFlags.Quests | MutationFlags.Save | MutationFlags.RedDots);
        }

        public bool IsFeatureUnlocked(FeatureId id) => FeatureRegistry.IsUnlocked(Progress, id, LiveOps);
        public bool HasFeatureRedDot(FeatureId id) => FeatureRegistry.HasRedDot(Progress, id, NowUtcSec, LiveOps);

        public int CountLobbyRedDots()
        {
            int count = 0;
            FeatureId[] tabs = { FeatureId.Shop, FeatureId.Deck, FeatureId.Campaign, FeatureId.Territory, FeatureId.QuestHub };
            for (int i = 0; i < tabs.Length; i++)
                if (HasFeatureRedDot(tabs[i])) count++;
            return count;
        }
    }
}
