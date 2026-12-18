using System;
using NUnit.Framework;
using SanGuo.Sim;

namespace SanGuo.Tests
{
    public sealed class LiveOpsAndArchitectureTests
    {
        static readonly long FixedMidDec2026Utc = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.FromHours(8)).ToUnixTimeSeconds();

        [Test]
        public void LiveOpsEvaluator_ValidatesIsoTimeWindows_UnknownTypes_AndKillSwitch()
        {
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();
            cfg.events = new[]
            {
                new LiveOpsEventDef
                {
                    id = "active_wood",
                    type = "double_wood_festival",
                    minClientVersion = "1.0.0",
                    startAt = "2026-12-01T00:00:00+08:00",
                    endAt = "2027-01-31T23:59:59+08:00",
                    bonusCoinPct = 10,
                    bonusWoodPct = 20,
                    active = true
                },
                new LiveOpsEventDef
                {
                    id = "future_unknown_type",
                    type = "season9_quantum_raid",
                    minClientVersion = "1.0.0",
                    startAt = "2026-12-01T00:00:00+08:00",
                    endAt = "2027-01-31T23:59:59+08:00",
                    bonusWoodPct = 90,
                    active = true
                },
                new LiveOpsEventDef
                {
                    id = "bare_time_invalid",
                    type = "festival_gift",
                    minClientVersion = "1.0.0",
                    startAt = "2026-12-01T00:00:00", // 缺少显式时区必须拦截
                    endAt = "2027-01-31T23:59:59",
                    bonusWoodPct = 50,
                    active = true
                }
            };

            Assert.IsTrue(LiveOpsEvaluator.IsEventActive(cfg.events[0], FixedMidDec2026Utc, "1.0.8"));
            Assert.IsFalse(LiveOpsEvaluator.IsEventActive(cfg.events[1], FixedMidDec2026Utc, "1.0.8"), "未知活动类型必须静默忽略");
            Assert.IsFalse(LiveOpsEvaluator.IsEventActive(cfg.events[2], FixedMidDec2026Utc, "1.0.8"), "无显式时区 ISO 时间必须拒绝");
            Assert.AreEqual(1.20f, LiveOpsEvaluator.GetEffectiveWoodScale(cfg, FixedMidDec2026Utc, "1.0.8"), 0.001f);

            // killSwitch 1 分钟熔断
            cfg.killSwitch = true;
            Assert.AreEqual(1.0f, LiveOpsEvaluator.GetEffectiveWoodScale(cfg, FixedMidDec2026Utc, "1.0.8"), 0.001f);
            Assert.IsNull(LiveOpsEvaluator.GetPrimaryActiveEvent(cfg, FixedMidDec2026Utc, "1.0.8"));
        }

        [Test]
        public void LiveOpsEvaluator_DeterministicAbBucketing_AndRemoteGiftCode_Work()
        {
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();
            cfg.experiments = new[]
            {
                new LiveOpsExperimentDef
                {
                    id = "exp_chest_pace",
                    enabled = true,
                    salt = "s1",
                    buckets = new[]
                    {
                        new LiveOpsExperimentBucket { name = "control", weight = 50 },
                        new LiveOpsExperimentBucket { name = "fast", weight = 50 }
                    }
                }
            };

            string b1 = LiveOpsEvaluator.AssignExperimentBucket(cfg, "wx:user_alpha_001", "exp_chest_pace");
            string b2 = LiveOpsEvaluator.AssignExperimentBucket(cfg, "wx:user_alpha_001", "exp_chest_pace");
            Assert.AreEqual(b1, b2, "同一用户分桶必须确定性一致");

            int fastCount = 0;
            for (int i = 0; i < 400; i++)
                if (LiveOpsEvaluator.AssignExperimentBucket(cfg, $"wx:u_{i}", "exp_chest_pace") == "fast")
                    fastCount++;
            Assert.Greater(fastCount, 150, "50/50 分桶分布应均衡");
            Assert.Less(fastCount, 250, "50/50 分桶分布应均衡");

            // 远程热更密令兑换 & 防重复领取
            var sess = new GameSession(SaveMigrator.CreateFreshProgress(FixedMidDec2026Utc), 77, cfg);
            sess.NowUtcSecProvider = () => FixedMidDec2026Utc;
            int jadeBefore = sess.Progress.Jade;
            Assert.IsTrue(sess.TryRedeemGiftCode("S1CHIBI", out string msg1), msg1);
            Assert.AreEqual(jadeBefore + 180, sess.Progress.Jade);
            Assert.IsFalse(sess.TryRedeemGiftCode("S1CHIBI", out _), "远程密令不可重复领取");
        }

        [Test]
        public void SeasonPass_14DayIaaLoop_StatContributor_AndSeasonRollover_Work()
        {
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();
            var sess = new GameSession(SaveMigrator.CreateFreshProgress(FixedMidDec2026Utc), 88, cfg);
            sess.NowUtcSecProvider = () => FixedMidDec2026Utc;
            int powerAtTier0 = sess.CurrentPower;

            // 模拟对局与军务积累军功至 3 阶
            sess.GrantSeasonExp(300);
            sess.CommitMutation(MutationFlags.All);
            Assert.AreEqual(3, SeasonPassService.EvaluateReachedTier(sess.Progress.SeasonPassExp, cfg));
            Assert.Greater(sess.CurrentPower, powerAtTier0, "SeasonPassStatContributor 应通过 IStatContributor 自动生效战力增益");

            // 免费轨可直接领，进阶轨须先观礼激活（100% 纯 IAA）
            Assert.IsTrue(sess.TryClaimSeasonPassTier(1, false, out var fRew, out _));
            Assert.Greater(fRew.Coins, 0);
            Assert.IsFalse(sess.TryClaimSeasonPassTier(1, true, out _, out _), "未激活进阶轨不可领进阶奖励");

            Assert.IsTrue(sess.TryUnlockSeasonPassAdvanceViaAd(out _));
            Assert.IsTrue(sess.TryClaimSeasonPassTier(3, true, out var aRew, out _));
            Assert.AreEqual(15, aRew.CardId, "3阶进阶礼应发放周瑜碎片");

            // 云端切换 S2 赛季后客户端自动无损切季清零战令进度，不影响核心卡牌/关卡资产
            int ownedBeforeRollover = sess.Progress.OwnedCards[15].Fragments;
            var s2Cfg = LiveOpsConfigPayload.CreateSafeDefault();
            s2Cfg.season.seasonId = "S2_GUANDU_2027";
            s2Cfg.season.title = "S2 · 官渡鏖战";
            sess.ApplyLiveOpsConfig(s2Cfg);
            Assert.AreEqual("S2_GUANDU_2027", sess.Progress.SeasonId);
            Assert.AreEqual(0, sess.Progress.SeasonPassExp);
            Assert.IsFalse(sess.Progress.SeasonPassAdvUnlocked);
            Assert.AreEqual(ownedBeforeRollover, sess.Progress.OwnedCards[15].Fragments, "跨季绝不可清空已有武将碎片");
        }

        [Test]
        public void ContentCatalogOverlay_ClampsRemoteOverridesSafely()
        {
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();
            cfg.balanceOverrides.cardOverrides = new[]
            {
                new LiveOpsCardOverride { cardId = 4, atkMult = 1.15f, hpMult = 9.99f, spawnIntervalMult = 0.10f }
            };
            ContentCatalogOverlay.ResolveCardMultipliers(cfg, 4, out float atk, out float hp, out float sp);
            Assert.AreEqual(1.15f, atk, 0.001f);
            Assert.AreEqual(1.50f, hp, 0.001f, "远程血量覆写必须受 1.5x 安全上界保护");
            Assert.AreEqual(0.75f, sp, 0.001f, "远程产兵间隔必须受 0.75x 安全下界保护");
        }
    }
}
