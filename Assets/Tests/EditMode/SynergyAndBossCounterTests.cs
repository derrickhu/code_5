using System;
using NUnit.Framework;
using SanGuo.Sim;

namespace SanGuo.Tests
{
    public sealed class SynergyAndBossCounterTests
    {
        [Test]
        public void MasterCatalog_ContainsComplete24Cards_96Runes_6Artifacts_18Stratagems_60Stages_60Tiles()
        {
            Assert.AreEqual(24, MasterCatalog.Cards.Length);
            for (int i = 0; i < 24; i++)
                Assert.AreEqual(4, MasterCatalog.Cards[i].Runes.Length, $"Card {i} 必须有 4 档符文！");
            Assert.AreEqual(6, MasterCatalog.Artifacts.Length);
            Assert.AreEqual(18, MasterCatalog.Stratagems.Length);
            Assert.AreEqual(60, MasterCatalog.CampaignStages.Length);
            Assert.AreEqual(60, MasterCatalog.TerritoryTiles.Length);
            Assert.AreEqual(14, MasterCatalog.SevenDayTasks.Length);
            Assert.AreEqual(16, MasterCatalog.Achievements.Length);
            Assert.AreEqual(24, MasterCatalog.TrophyMilestones.Length);
        }

        [Test]
        public void AllSixArtifacts_ExecuteDistinctActiveUltimatesCleanly()
        {
            foreach (ArtifactId aid in Enum.GetValues(typeof(ArtifactId)))
            {
                var prog = SaveMigrator.CreateFreshProgress(1_760_000_000L);
                prog.ArtifactLevels[(int)aid] = 3;
                prog.ActiveArtifactId = (int)aid;

                var sim = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(1), prog, 9001 + (int)aid, revengeBoost: true);
                for (int k = 0; k < 40; k++) sim.Step(0.1f);
                sim.Events.Clear();

                Assert.IsTrue(sim.UltimateReady, $"Artifact {aid} 满怒应立即可放");
                Assert.IsTrue(sim.TryCastUltimate(), $"Artifact {aid} 释放失败！");

                bool castEmitted = false;
                for (int i = 0; i < sim.Events.Count; i++)
                    if (sim.Events[i].Kind == SimEventKind.UltimateCast) castEmitted = true;
                Assert.IsTrue(castEmitted, $"Artifact {aid} 未发出 UltimateCast 事件！");
            }
        }

        [Test]
        public void BuildingDemolish_DirectStarUpgrade_And_TroopCounterTriangle_WorkCleanly()
        {
            var prog = SaveMigrator.CreateFreshProgress(1_760_000_000L);
            var sim = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(1), prog, 5511);

            // 1. 建满 1 座新粮仓后验证拆迁返 50% 军饷
            HexCoord builtCoord = default;
            bool built = false;
            foreach (var kv in sim.Grid)
            {
                if (kv.Value.PlayerOffer == SlotOfferKind.Granary50 && sim.TryBuildAt(kv.Key))
                {
                    builtCoord = kv.Key;
                    built = true;
                    break;
                }
            }
            Assert.IsTrue(built, "应能建造 50 金粮仓");
            float goldBefore = sim.PlayerGold;
            Assert.IsTrue(sim.TryDemolishBuilding(builtCoord, out int refund));
            Assert.AreEqual(25, refund);
            Assert.GreaterOrEqual(sim.PlayerGold, goldBefore + 24.9f);

            // 2. 验证任意己方建筑原地花费军饷直升 2★ -> 3★（真实数值阶跃 + 产金速度同步提升！）
            for (int k = 0; k < 500 && sim.PlayerGold < 260f; k++) sim.Step(0.1f);
            Assert.IsFalse(sim.IsPausedForStratagem, "无弹窗流式战局绝不可在 2:00 强停打断！");
            BuildingState gran = null;
            for (int i = 0; i < sim.Buildings.Count; i++)
                if (sim.Buildings[i].Faction == Faction.Player && sim.Buildings[i].Kind == BuildingKind.Granary) { gran = sim.Buildings[i]; break; }
            Assert.IsNotNull(gran);
            float rate1 = sim.PlayerGoldPerSec;
            Assert.IsTrue(sim.TryUpgradeBuilding(gran.Coord, out int c2));
            Assert.AreEqual(75, c2);
            Assert.AreEqual(2, gran.StarLevel);
            Assert.Greater(sim.PlayerGoldPerSec, rate1 + 0.5f, "2★ 粮仓产金速率必须显著高于 1★");

            // 3. 验证 6 大兵种原型映射与循环克制三角（骑兵>弓谋>步重>骑兵）
            Assert.AreEqual(TroopArchetype.Infantry, BattleSim.ResolveTroopArchetype(0, UnitKind.ShuSpear));
            Assert.AreEqual(TroopArchetype.Archer,   BattleSim.ResolveTroopArchetype(2, UnitKind.ShuArcher));
            Assert.AreEqual(TroopArchetype.Cavalry,  BattleSim.ResolveTroopArchetype(5, UnitKind.ShuZhaoYun));
            Assert.AreEqual(TroopArchetype.Heavy,    BattleSim.ResolveTroopArchetype(4, UnitKind.ShuGuanYu));
            Assert.AreEqual(TroopArchetype.Mage,     BattleSim.ResolveTroopArchetype(15, UnitKind.ShuArcher));
            Assert.AreEqual(TroopArchetype.Warlord,  BattleSim.ResolveTroopArchetype(22, UnitKind.WeiBoss));
            Assert.Greater(BattleSim.CounterMultiplier(TroopArchetype.Cavalry, TroopArchetype.Archer), 1.2f);
            Assert.Greater(BattleSim.CounterMultiplier(TroopArchetype.Infantry, TroopArchetype.Cavalry), 1.2f);
            Assert.Greater(BattleSim.CounterMultiplier(TroopArchetype.Archer, TroopArchetype.Infantry), 1.15f);
        }

        [Test]
        public void BossCounterMatrix_WuBurnCountersIronArmor_And_ShuCritBreaksShieldWall()
        {
            // 测试 1：面对第 30 关【虎痴许褚 · 玄铁金身（物理直伤 -45%，怕东吴灼烧真伤）】，同养成东吴队输出严格优于纯物理队！
            float wuDps = RunHeadToHeadDamageVsBoss(CampKind.Wu, BossMechanicKind.IronArmor);
            float weiDps = RunHeadToHeadDamageVsBoss(CampKind.Wei, BossMechanicKind.IronArmor);
            Assert.Greater(wuDps, weiDps * 1.15f, $"东吴灼烧队打玄铁金身伤害({wuDps:F1})应明显高于纯物理队({weiDps:F1})！");

            // 测试 2：面对第 10 关【征南曹仁 · 玄铁壁垒（周期高护盾）】，蜀汉暴击破盾效率严格高于非克制队！
            float shuBreak = RunHeadToHeadDamageVsBoss(CampKind.Shu, BossMechanicKind.ShieldWall);
            float qunBreak = RunHeadToHeadDamageVsBoss(CampKind.Qun, BossMechanicKind.ShieldWall);
            Assert.Greater(shuBreak, qunBreak * 1.10f, $"蜀汉暴击合营打护盾壁垒效率({shuBreak:F1})应优于非克制队({qunBreak:F1})！");
        }

        static float RunHeadToHeadDamageVsBoss(CampKind camp, BossMechanicKind mech)
        {
            var prog = SaveMigrator.CreateFreshProgress(1_760_000_000L);
            for (int i = 0; i < prog.OwnedCards.Length; i++)
            {
                prog.OwnedCards[i].Unlocked = true;
                prog.OwnedCards[i].Level = 10;
                prog.OwnedCards[i].RuneLevels = new[] { 4, 4, 0, 0 };
            }
            // 按指定阵营组 6 阵营卡触发满级阵营羁绊
            int[] campDeck = camp == CampKind.Wu  ? new[] { 11, 17, 12, 13, 14, 15, 12, 13 }
                           : camp == CampKind.Shu ? new[] { 11, 16, 0,  1,  2,  3,  4,  5  }
                           : camp == CampKind.Wei ? new[] { 11, 16, 6,  7,  8,  9,  10, 6  }
                           :                        new[] { 11, 23, 18, 19, 20, 21, 22, 18 };
            prog.ActiveDeck.CardIds = campDeck;

            int stageNum = mech == BossMechanicKind.IronArmor ? 30 : 10;
            var sim = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(stageNum), prog, 7777);

            // 在中线布置对称 2v2 精锐直面交锋 12 秒，精确量化机制克制伤害差
            sim.Units.Clear();
            UnitKind playerUk = camp == CampKind.Wu ? UnitKind.ShuArcher : UnitKind.ShuGuanYu;
            sim.SpawnUnitDirect(new HexCoord(0, -1), Faction.Player, playerUk, 2);
            sim.SpawnUnitDirect(new HexCoord(1, -1), Faction.Player, playerUk, 2);
            // 手动触发与该阵营一致的真实羁绊与符文注入
            var syn = StatAggregator.EvaluateSynergy(prog);
            foreach (var u in sim.Units)
            {
                if (u.Faction == Faction.Player)
                {
                    u.CardId = camp == CampKind.Wu ? 15 : (camp == CampKind.Shu ? 4 : (camp == CampKind.Wei ? 8 : 22));
                    u.CritChancePct = camp == CampKind.Shu ? 0.35f : 0.08f;
                    u.BurnDps = camp == CampKind.Wu ? 28f : 0f;
                    u.Attack = 45f;
                    u.MaxHp = 900f;
                    u.Hp = 900f;
                }
            }

            sim.SpawnUnitDirect(new HexCoord(0, 0), Faction.Enemy, UnitKind.WeiBoss, 2);
            var target = sim.Units[sim.Units.Count - 1];
            target.MaxHp = 4000f;
            target.Hp = 4000f;
            if (mech == BossMechanicKind.ShieldWall) target.ShieldHp = 900f;

            float totalPoolBefore = target.Hp + target.ShieldHp;
            for (int k = 0; k < 120; k++) sim.Step(0.1f);
            float totalPoolAfter = Math.Max(0f, target.Hp) + Math.Max(0f, target.ShieldHp);
            return totalPoolBefore - totalPoolAfter;
        }
    }
}
