using System.Linq;
using NUnit.Framework;
using SanGuo.Sim;

namespace SanGuo.Tests
{
    public sealed class HexSimTests
    {
        [Test]
        public void HexCoord_RoundTripAndDistance_IsExact()
        {
            for (int r = -5; r <= 5; r++)
            {
                for (int q = -3; q <= 3; q++)
                {
                    var c = new HexCoord(q, r);
                    c.ToWorldXZ(out float x, out float z);
                    var back = HexCoord.FromWorldXZ(x, z);
                    Assert.AreEqual(c, back, $"Round-trip failed for {c}");
                    for (int d = 0; d < 6; d++)
                        Assert.AreEqual(1, c.DistanceTo(c.Neighbor(d)));
                }
            }
        }

        [Test]
        public void BattleSim_InitialState_HasWallsFrontiersAndBalancedIslands()
        {
            foreach (var stage in GameDefs.Stages)
            {
                var sim = new BattleSim(stage, new PlayerProgress(), 2026);
                Assert.GreaterOrEqual(sim.PlayerTileCount, 12, $"Stage {stage.Title} too few player tiles");
                Assert.GreaterOrEqual(sim.EnemyTileCount, 12, $"Stage {stage.Title} too few enemy tiles");
                Assert.Greater(sim.Walls.Count, 8, "Connected starting bases must auto-generate perimeter walls");
                int offers = sim.Grid.Values.Count(c => c.PlayerOffer != SlotOfferKind.None);
                Assert.GreaterOrEqual(offers, 4, "Must expose buildable frontier offers around starting castle");
            }
        }

        [Test]
        public void BattleSim_MergeTwoAdjacentSameBarracks_Creates2StarAndFreesHex()
        {
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 101);
            // 起始基地自带两座相邻的 1★ 蜀汉枪兵营
            Assert.GreaterOrEqual(sim.MergePairs.Count, 1, "Opening base should allow testing 2-to-1 merge");
            var pair = sim.MergePairs[0];
            int beforeCount = sim.PlayerBuildingCount;

            bool merged = sim.TryMergeBarracks(pair.Primary, pair.Secondary);
            Assert.IsTrue(merged);
            Assert.AreEqual(beforeCount - 1, sim.PlayerBuildingCount, "Merge must free secondary hex");
            Assert.IsNull(sim.Grid[pair.Secondary].Building, "Secondary hex must become empty");
            Assert.AreEqual(2, sim.Grid[pair.Primary].Building.StarLevel, "Primary barracks must become 2-star");
            Assert.AreEqual(1, sim.MergeCountInMatch);
        }

        [Test]
        public void BattleSim_StratagemTriggersAtTwoMinutes_AndAppliesAllViaAd()
        {
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 202);
            for (int i = 0; i < 650 && !sim.IsPausedForStratagem && !sim.IsFinished; i++)
                sim.Step(0.1f);

            Assert.IsTrue(sim.IsPausedForStratagem,
                $"2:00 stratagem 3-pick must trigger (elapsed={sim.ElapsedTime:F1}, rem={sim.RemainingTime:F1}, fin={sim.IsFinished}, win={sim.Winner}, pBld={sim.PlayerBuildingCount}, eBld={sim.EnemyBuildingCount}, reason={sim.EndReason})");
            Assert.AreEqual(3, sim.PendingStratagems.Count);
            bool applied = sim.ChooseStratagem(0, takeAllViaAd: true);
            Assert.IsTrue(applied);
            Assert.IsFalse(sim.IsPausedForStratagem);
        }

        [Test]
        public void BattleSim_UltimateFire_DealsDamageAndFlipsFrontlineTiles()
        {
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 303, revengeBoost: true);
            Assert.IsTrue(sim.UltimateReady, "Revenge boost starts with full ultimate");
            int tilesBefore = sim.PlayerTileCount;
            bool cast = sim.TryCastUltimate();
            Assert.IsTrue(cast);
            Assert.IsFalse(sim.UltimateReady);
            Assert.Greater(sim.PlayerTileCount, tilesBefore, "Chibi Fire ultimate should flip frontline enemy tiles");
        }

        [Test]
        public void BattleSim_FullHeadlessMatch_TerminatesCleanlyWithoutException()
        {
            var prog = new PlayerProgress();
            var sim = new BattleSim(GameDefs.Stages[0], prog, 404);
            for (int tick = 0; tick < 2000 && !sim.IsFinished; tick++)
            {
                if (sim.IsPausedForStratagem)
                    sim.ChooseStratagem(0, false);
                if (sim.MergePairs.Count > 0)
                    sim.TryMergeBarracks(sim.MergePairs[0].Primary, sim.MergePairs[0].Secondary);
                if (sim.UltimateReady)
                    sim.TryCastUltimate();
                if (tick % 30 == 0)
                {
                    foreach (var cell in sim.Grid.Values)
                    {
                        if (cell.PlayerOffer != SlotOfferKind.None && sim.PlayerGold >= GameDefs.OfferCost(cell.PlayerOffer))
                        {
                            if (sim.TryBuildAt(cell.Coord)) break;
                        }
                    }
                }
                sim.Step(0.1f);
            }
            Assert.IsTrue(sim.IsFinished, "Match must cleanly finish within 180s");
            Assert.AreNotEqual(Faction.None, sim.Winner);
            Assert.Greater(prog.Wood, 120, "Match must reward wood for territory progression");
        }
    }
}
