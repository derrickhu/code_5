using NUnit.Framework;
using SanGuo.Sim;

namespace SanGuo.Tests
{
    public sealed class FtueFirst15MinutesTests
    {
        [Test]
        public void Ftue_First15Minutes_ZeroSoftLock_And_ZeroLockedRedDotLeak()
        {
            long now = 1_760_000_000L;
            var session = new GameSession(SaveMigrator.CreateFreshProgress(now), 2026);
            session.NowUtcSecProvider = () => now;

            // t = 0s 纯净锁态验收：仅 Campaign 解锁，所有未解锁模块必须严格 0 红点泄漏！
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.Campaign));
            Assert.IsFalse(session.IsFeatureUnlocked(FeatureId.Deck));
            Assert.IsFalse(session.IsFeatureUnlocked(FeatureId.Territory));
            Assert.IsFalse(session.IsFeatureUnlocked(FeatureId.Shop));
            Assert.IsFalse(session.IsFeatureUnlocked(FeatureId.QuestHub));
            Assert.IsFalse(session.IsFeatureUnlocked(FeatureId.Arena));
            Assert.IsFalse(session.IsFeatureUnlocked(FeatureId.ArtifactHall));

            Assert.IsFalse(session.HasFeatureRedDot(FeatureId.Deck), "未解锁牌库严禁泄漏红点！");
            Assert.IsFalse(session.HasFeatureRedDot(FeatureId.Territory), "未解锁领地严禁泄漏红点！");
            Assert.IsFalse(session.HasFeatureRedDot(FeatureId.Shop), "未解锁坊市严禁泄漏红点！");
            Assert.IsFalse(session.HasFeatureRedDot(FeatureId.QuestHub), "未解锁军务严禁泄漏红点！");

            // t = 0:00-2:30：首关战役实机模拟 + 胜利结算
            var sim1 = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(1), session.Progress, 1001);
            for (int k = 0; k < 250 && !sim1.IsFinished; k++) sim1.Step(0.1f);
            session.RecordBattleOutcome(false, 1, won: true, merges: 1, ultCasts: 1);

            // 首胜立刻解锁【牌库】，并保证开完首箱后 100% 足够立刻升级首张主力卡（零软锁！）
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.Deck), "通第1关必须解锁牌库！");
            Assert.IsTrue(session.TryOpenTimedChest(0, false, out var chest1, out _), "初始就绪军匣应立即可开！");
            int powBefore = session.CurrentPower;
            Assert.IsTrue(session.TryUpgradeCard(0, out _), "首战结束后必须能无障碍把枪兵升至 Lv.2！");
            Assert.Greater(session.CurrentPower, powBefore);

            // t = 4:00-7:00：通关第 2 关 → 解锁【九州领地】→ 立即连翻至少 2 格领地！
            now += 180;
            session.RecordBattleOutcome(false, 2, won: true, merges: 2, ultCasts: 1);
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.Territory), "通第2关必须解锁九州领地！");
            Assert.IsTrue(session.TryUnlockNextTerritoryTile(out _, out _), "通第2关后木材必够翻开第1块九州领地！");
            Assert.IsTrue(session.TryUnlockNextTerritoryTile(out _, out _), "通第2关后木材必够连翻第2块九州领地！");

            // t = 7:00-11:00：通关第 3 关 → 解锁【坊市】与【每日军务】→ 领免费破冰礼 + 活跃任务
            now += 180;
            session.RecordBattleOutcome(false, 3, won: true, merges: 2, ultCasts: 1);
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.Shop), "通第3关必须解锁坊市！");
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.QuestHub), "通第3关必须解锁军务！");
            Assert.IsTrue(session.TryBuyShopSlot(0, out _), "坊市第1格每日免费破冰礼必可领！");
            Assert.IsTrue(session.TryClaimDailyQuest(0, out _, out _), "参与对战每日任务必可领！");

            // t = 11:00-15:00：通关第 4、5 关（首城主 Boss 曹仁）→ 解锁【公平演武】与【主公宝物】！
            now += 240;
            session.RecordBattleOutcome(false, 4, won: true, merges: 2, ultCasts: 1);
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.Arena), "通第4关必须解锁演武场！");
            session.RecordBattleOutcome(false, 5, won: true, merges: 3, ultCasts: 2);
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.ArtifactHall), "通第5关必须解锁宝物馆！");

            // 验证战败破壁诊断闭环绝不返回空列表
            var rescues = session.DiagnoseDefeatRescue(6);
            Assert.AreEqual(2, rescues.Count, "战败破壁诊断必须给出 Top-2 提战捷径！");
        }
    }
}
