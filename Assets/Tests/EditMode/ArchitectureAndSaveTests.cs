using System;
using NUnit.Framework;
using SanGuo.Sim;

namespace SanGuo.Tests
{
    public sealed class ArchitectureAndSaveTests
    {
        sealed class MockSeasonStatContributor : IStatContributor
        {
            public string Id => "mock_season_relic_test";
            public void Contribute(PlayerProgress prog, ref StatBuildContext ctx, PowerBreakdown breakdown)
            {
                ctx.GlobalAtkMult += 0.10f;
                ctx.CustomPower += 777;
            }
        }

        [TearDown]
        public void TearDown()
        {
            StatAggregator.ClearCustomContributorsForTest();
            DailyResetService.ClearCustomHandlersForTest();
        }

        [Test]
        public void FeatureAndQuestRegistries_Cover100PercentOfEnums_AndShortLockTags()
        {
            foreach (FeatureId f in Enum.GetValues(typeof(FeatureId)))
            {
                Assert.IsTrue(FeatureRegistry.TryGet(f, out var desc), $"FeatureId.{f} 漏注册！");
                Assert.IsFalse(string.IsNullOrWhiteSpace(desc.Key));
                Assert.IsFalse(string.IsNullOrWhiteSpace(desc.Name));
                Assert.LessOrEqual(desc.ShortLockTag.Length, 5, $"FeatureId.{f} 锁标超过5字: {desc.ShortLockTag}");
            }

            foreach (QuestGoalType g in Enum.GetValues(typeof(QuestGoalType)))
            {
                Assert.IsTrue(QuestGoalRegistry.TryGet(g, out var qd), $"QuestGoalType.{g} 漏注册！");
                Assert.IsNotNull(qd.CumulativeReader);
            }
        }

        [Test]
        public void StatAggregator_PluggableContributor_IntegratesWithZeroCodeChanges()
        {
            var prog = SaveMigrator.CreateFreshProgress(1_760_000_000L);
            int before = StatAggregator.EvaluatePower(prog);
            StatAggregator.RegisterCustomContributor(new MockSeasonStatContributor());
            var bd = StatAggregator.EvaluatePowerBreakdown(prog);
            Assert.AreEqual(777, bd.CustomPower);
            Assert.AreEqual(before + 777, bd.TotalPower);
        }

        [Test]
        public void SaveMigrator_V3ToV4_IsIdempotent_AndMergeConflictPreservesActiveTimers()
        {
            var legacy = new PlayerProgress
            {
                SchemaVersion = 3,
                Coins = 500,
                Wood = 200,
                TerritoryTilesUnlocked = 6,
                CardLevels = new[] { 4, 3, 2, 2, 5, 3 },
                ChestSlots = new[] { 2, 3, 0 },
            };
            var m1 = SaveMigrator.MigrateToCurrent(legacy, 1_760_000_000L);
            Assert.AreEqual(PlayerProgress.CurrentSchemaVersion, m1.SchemaVersion);
            Assert.AreEqual(4, m1.OwnedCards[0].Level);
            Assert.AreEqual(5, m1.OwnedCards[11].Level);
            Assert.AreEqual(2, m1.TimedChests[0].Tier);
            Assert.AreEqual(3, m1.TimedChests[1].Tier);

            // 幂等再迁一次不变
            int pow1 = StatAggregator.EvaluatePower(m1);
            var m2 = SaveMigrator.MigrateToCurrent(m1, 1_760_000_100L);
            Assert.AreEqual(pow1, StatAggregator.EvaluatePower(m2));

            // 冲突合并保护活跃军匣倒计时与单调扩展值
            var cloud = SaveMigrator.CreateFreshProgress(1_760_000_000L);
            cloud.HighestCampaignStage = 12;
            cloud.TerritoryTilesUnlocked = 15;
            cloud.TimedChests[0] = new ChestSlotData { Tier = 2, DurationSec = 1800, UnlockAtUtcSec = 1_760_001_500L };
            cloud.SetExtensionInt("season_score", 980, true);

            m2.TimedChests[0] = new ChestSlotData { Tier = 2, DurationSec = 1800, UnlockAtUtcSec = 1_760_000_900L }; // 本地刚加速过！
            m2.SetExtensionInt("season_score", 420, true);

            var merged = SaveMigrator.MergeConflict(m2, cloud);
            Assert.AreEqual(12, merged.HighestCampaignStage);
            Assert.AreEqual(15, merged.TerritoryTilesUnlocked);
            Assert.AreEqual(1_760_000_900L, merged.TimedChests[0].UnlockAtUtcSec, "活跃加速倒计时绝不可被旧云档回滚！");
            Assert.AreEqual(980, merged.GetExtensionInt("season_score"));
        }

        [Test]
        public void DailySpeedPrivilege_ZeroPermanentLeak_ResetsAtUtc8Midnight()
        {
            long day1 = 1_760_000_000L; // UTC+8 某日
            long now = day1;
            var session = new GameSession(SaveMigrator.CreateFreshProgress(day1), 101);
            session.NowUtcSecProvider = () => now;

            Assert.IsFalse(session.Progress.IsSpeedPrivilegeActive(now, session.TodayDayKey));

            // 第 1 次看广告 = 20 分钟（1200s）
            session.ActivateDailySpeedPrivilegeViaAd();
            Assert.IsTrue(session.Progress.IsSpeedPrivilegeActive(now + 600L, session.TodayDayKey));
            Assert.IsFalse(session.Progress.IsSpeedPrivilegeActive(now + 1300L, session.TodayDayKey), "首次 RV 应在 20 分钟后精准到期！");

            // 第 2 次看广告 = 今日全天
            session.ActivateDailySpeedPrivilegeViaAd();
            Assert.IsTrue(session.Progress.IsSpeedPrivilegeActive(now + 18000L, session.TodayDayKey));

            // 次日 UTC+8 0 点过后必须清零（零永久漏水！）
            now = day1 + 86400L;
            session.CheckDailyReset();
            Assert.IsFalse(session.Progress.IsSpeedPrivilegeActive(now, session.TodayDayKey), "跨天后倍速特权必须归零，严禁永久漏水！");
            Assert.AreEqual(0, session.Progress.DailySpeedRvCount);
        }

        [Test]
        public void FairArenaCompression_NeverAllowsWhaleStomp()
        {
            Assert.AreEqual(1.0f, StatAggregator.FairArenaStatMultiplier(2000, 2000), 0.0001f);
            float midAdv = StatAggregator.FairArenaStatMultiplier(5000, 2000);
            Assert.Greater(midAdv, 1.12f);
            Assert.Less(midAdv, 1.22f);
            float hugeGap = StatAggregator.FairArenaStatMultiplier(20000, 4000);
            Assert.LessOrEqual(hugeGap, 1.2501f, "跨 16000 战力仍必须硬封顶 +25% 杜绝虐泉！");
        }
    }
}
