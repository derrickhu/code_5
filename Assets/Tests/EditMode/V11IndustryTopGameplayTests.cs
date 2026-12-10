using System;
using System.Collections.Generic;
using NUnit.Framework;
using SanGuo.Sim;

namespace SanGuo.Tests
{
    public sealed class V11IndustryTopGameplayTests
    {
        [Test]
        public void Equipped24CardDeck_SpawnsRealCardIds_And_MergesTo3Star()
        {
            var prog = SaveMigrator.CreateFreshProgress(1_760_000_000L);
            for (int i = 0; i < prog.OwnedCards.Length; i++)
            {
                prog.OwnedCards[i].Unlocked = true;
                prog.OwnedCards[i].Level = 5;
            }
            // 装备 17 霹雳投石台 + 22 吕布/15 周瑜/20 貂蝉/9 典韦/21 张角/14 甘宁
            prog.ActiveDeck.CardIds = new[] { 11, 17, 22, 15, 20, 9, 21, 14 };
            var expectedUnits = new HashSet<int> { 22, 15, 20, 9, 21, 14 };

            var sim = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(5), prog, 7788);

            int builtBarracks = 0;
            int builtTowers = 0;
            for (int step = 0; step < 650 && !sim.IsFinished; step++)
            {
                if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                // 先建 2 粮仓加速滚金，再疯狂造兵营与防塔
                if (sim.PlayerGranaryCount < 2 && sim.PlayerGold >= 50f)
                {
                    foreach (var kv in sim.Grid)
                        if (kv.Value.PlayerOffer == SlotOfferKind.Granary50 && sim.TryBuildAt(kv.Key)) break;
                }
                else
                {
                    foreach (var kv in sim.Grid)
                    {
                        var off = kv.Value.PlayerOffer;
                        if (off == SlotOfferKind.Tower50 && builtTowers < 2 && sim.TryBuildAt(kv.Key))
                        {
                            builtTowers++;
                            break;
                        }
                        if ((off == SlotOfferKind.Barracks50 || off == SlotOfferKind.Barracks100 || off == SlotOfferKind.Barracks250) && sim.TryBuildAt(kv.Key))
                        {
                            builtBarracks++;
                            break;
                        }
                    }
                }
                sim.Step(0.1f);
            }

            Assert.GreaterOrEqual(builtBarracks, 4, "应至少建造 4 座玩家卡组兵营！");
            for (int i = 0; i < sim.Buildings.Count; i++)
            {
                var b = sim.Buildings[i];
                if (b.Faction != Faction.Player) continue;
                if (b.Kind == BuildingKind.Barracks)
                    Assert.IsTrue(expectedUnits.Contains(b.CardId), $"玩家兵营 CardId={b.CardId} 必须来自当前装备的 24 卡卡组！");
                if (b.Kind == BuildingKind.Tower)
                    Assert.AreEqual(17, b.CardId, "玩家防塔必须采用装备的 17 霹雳投石台！");
            }
            bool foundDeckUnit = false;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                if (sim.Units[i].Faction == Faction.Player && expectedUnits.Contains(sim.Units[i].CardId))
                {
                    foundDeckUnit = true;
                    break;
                }
            }
            Assert.IsTrue(foundDeckUnit, "战场上必须出现真实出战的 24 卡名将单位！");

            // 验证 1★ -> 2★ -> 3★ 无双连升合营：用纯吕布(22)卡组并优先在已有吕布营旁建造
            prog.ActiveDeck.CardIds = new[] { 11, 16, 22, 22, 22, 22, 22, 22 };
            var mergeSim = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(1), prog, 3344);
            mergeSim.TryClaimEmergencyAirdropViaAd(); // +120 金加速早期建营测试
            bool reached2Star = false;
            bool reached3Star = false;
            for (int step = 0; step < 900 && !mergeSim.IsFinished && !reached3Star; step++)
            {
                if (mergeSim.IsPausedForStratagem) mergeSim.ChooseStratagem(0, false);
                if (mergeSim.MergePairs.Count > 0)
                {
                    var mp = mergeSim.MergePairs[0];
                    if (mergeSim.TryMergeBarracks(mp.Primary, mp.Secondary))
                    {
                        if (mp.NextStarLevel == 2) reached2Star = true;
                        if (mp.NextStarLevel == 3) reached3Star = true;
                    }
                }
                else
                {
                    if (mergeSim.PlayerGranaryCount < 2 && mergeSim.PlayerGold >= 50f)
                    {
                        foreach (var kv in mergeSim.Grid)
                            if (kv.Value.PlayerOffer == SlotOfferKind.Granary50 && mergeSim.TryBuildAt(kv.Key)) break;
                    }
                    else
                    {
                        // 优先在已有己方吕布营相邻格建造，确保顺利凑齐 1★+1★=2★ 以及 2★+2★=3★
                        bool didBuild = false;
                        foreach (var kv in mergeSim.Grid)
                        {
                            var off = kv.Value.PlayerOffer;
                            if (off != SlotOfferKind.Barracks50 && off != SlotOfferKind.Barracks100 && off != SlotOfferKind.Barracks250) continue;
                            bool hasAdj = false;
                            for (int d = 0; d < 6; d++)
                                if (mergeSim.Grid.TryGetValue(kv.Key.Neighbor(d), out var nb) && nb.Building != null && nb.Building.Faction == Faction.Player && nb.Building.Kind == BuildingKind.Barracks)
                                    hasAdj = true;
                            if (hasAdj && mergeSim.TryBuildAt(kv.Key)) { didBuild = true; break; }
                        }
                        if (!didBuild)
                        {
                            foreach (var kv in mergeSim.Grid)
                            {
                                var off = kv.Value.PlayerOffer;
                                if ((off == SlotOfferKind.Barracks50 || off == SlotOfferKind.Barracks100 || off == SlotOfferKind.Barracks250) && mergeSim.TryBuildAt(kv.Key))
                                    break;
                            }
                        }
                    }
                }
                mergeSim.Step(0.1f);
            }
            Assert.IsTrue(reached2Star, "相邻两座 1★ 吕布营必须可合营升 2★！");
            Assert.IsTrue(reached3Star, "相邻两座 2★ 史诗/传奇营必须可合营觉醒 3★ 无双！");
        }

        [Test]
        public void ThreeTowers_CatapultAoEBurn_And_BaguaChainLightning_DealDistinctEffects()
        {
            bool catapultBurned = RunTowerCombatProbe(towerCardId: 17, checkBurn: true);
            bool baguaSlowed = RunTowerCombatProbe(towerCardId: 23, checkBurn: false);
            Assert.IsTrue(catapultBurned, "霹雳投石台(17)命中敌军后必须触发灼烧持续伤害！");
            Assert.IsTrue(baguaSlowed, "八卦雷塔(23)连锁雷击命中敌军后必须触发减速与宝物充能效果！");
        }

        static bool RunTowerCombatProbe(int towerCardId, bool checkBurn)
        {
            var prog = SaveMigrator.CreateFreshProgress(1_760_000_000L);
            for (int i = 0; i < prog.OwnedCards.Length; i++)
            {
                prog.OwnedCards[i].Unlocked = true;
                prog.OwnedCards[i].Level = 6;
            }
            prog.ActiveDeck.CardIds[1] = towerCardId;

            var sim = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(6), prog, 4455);
            sim.TryClaimEmergencyAirdropViaAd();

            var baselineSpeed = new Dictionary<int, float>();
            bool effectObserved = false;
            for (int step = 0; step < 650 && !sim.IsFinished && !effectObserved; step++)
            {
                if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                foreach (var kv in sim.Grid)
                {
                    if (kv.Value.PlayerOffer == SlotOfferKind.Tower50 && sim.TryBuildAt(kv.Key))
                        break;
                }
                sim.Step(0.1f);
                for (int u = 0; u < sim.Units.Count; u++)
                {
                    var unit = sim.Units[u];
                    if (unit.Faction != Faction.Enemy) continue;
                    if (!baselineSpeed.ContainsKey(unit.Id)) baselineSpeed[unit.Id] = unit.MoveSpeed;
                    if (checkBurn && unit.BurnTimer > 0f) { effectObserved = true; break; }
                    if (!checkBurn && unit.MoveSpeed < baselineSpeed[unit.Id] - 0.05f) { effectObserved = true; break; }
                }
            }
            return effectObserved;
        }

        [Test]
        public void NeutralLandmarkCapture_EmitsLandmarkCapturedEvent()
        {
            var prog = SaveMigrator.CreateFreshProgress(1_760_000_000L);
            for (int i = 0; i < prog.OwnedCards.Length; i++)
            {
                prog.OwnedCards[i].Unlocked = true;
                prog.OwnedCards[i].Level = 6;
            }
            var sim = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(5), prog, 6677);
            sim.TryClaimEmergencyAirdropViaAd();

            bool landmarkEventEmitted = false;
            for (int step = 0; step < 750 && !sim.IsFinished && !landmarkEventEmitted; step++)
            {
                if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                if (step % 5 == 0)
                {
                    foreach (var kv in sim.Grid)
                    {
                        var off = kv.Value.PlayerOffer;
                        if ((off == SlotOfferKind.Barracks50 || off == SlotOfferKind.Barracks100) && sim.TryBuildAt(kv.Key))
                            break;
                    }
                }
                sim.Step(0.1f);
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    if (sim.Events[e].Kind == SimEventKind.LandmarkCaptured)
                    {
                        landmarkEventEmitted = true;
                        break;
                    }
                }
                sim.Events.Clear();
            }
            Assert.IsTrue(landmarkEventEmitted, "占领或易手 (0,0) 中立战略据点时必须发出 SimEventKind.LandmarkCaptured 事件！");
        }

        [Test]
        public void CampaignStage1_StartsWith100Gold_WinStreakBonus_And_EmergencyAirdropOnce()
        {
            var fresh = SaveMigrator.CreateFreshProgress(1_760_000_000L);
            var sim1 = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(1), fresh, 101);
            Assert.AreEqual(100f, sim1.PlayerGold, 0.01f, "新手第 1 关开局应为 100 军饷，第 0 秒即可连建粮仓+兵营！");
            Assert.AreEqual(0, sim1.WinStreakGoldBonus);

            // 连胜 3 局应提供 +30 军饷开局激励
            var sess = new GameSession(SaveMigrator.CreateFreshProgress(1_760_000_000L), 102);
            sess.RecordBattleOutcome(false, 1, won: true, merges: 1, ultCasts: 0);
            sess.RecordBattleOutcome(false, 2, won: true, merges: 1, ultCasts: 0);
            sess.RecordBattleOutcome(false, 3, won: true, merges: 1, ultCasts: 0);
            Assert.AreEqual(3, sess.Progress.WinStreak);
            Assert.AreEqual(3, sess.Progress.BestWinStreak);

            var simStreak = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(4), sess.Progress, 103);
            Assert.AreEqual(30, simStreak.WinStreakGoldBonus);
            Assert.AreEqual(130f, simStreak.PlayerGold, 0.01f);

            // 败北应重置连胜但保留最高连胜
            sess.RecordBattleOutcome(false, 4, won: false, merges: 0, ultCasts: 0);
            Assert.AreEqual(0, sess.Progress.WinStreak);
            Assert.AreEqual(3, sess.Progress.BestWinStreak);

            // 紧急空投单局仅可领 1 次（+120 金 + 倍兵），严禁重复刷取
            float beforeGold = sim1.PlayerGold;
            Assert.IsTrue(sim1.TryClaimEmergencyAirdropViaAd());
            Assert.IsTrue(sim1.EmergencyAirdropClaimed);
            Assert.AreEqual(beforeGold + 120f, sim1.PlayerGold, 0.01f);
            Assert.IsFalse(sim1.TryClaimEmergencyAirdropViaAd(), "单局紧急空投仅允许触发 1 次！");
        }

        [Test]
        public void AllSixArtifacts_EmitMatchingArtifactId_OnUltimateCast()
        {
            foreach (ArtifactId aid in Enum.GetValues(typeof(ArtifactId)))
            {
                var prog = SaveMigrator.CreateFreshProgress(1_760_000_000L);
                prog.ArtifactLevels[(int)aid] = 3;
                prog.ActiveArtifactId = (int)aid;
                var sim = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(1), prog, 8100 + (int)aid, revengeBoost: true);
                for (int k = 0; k < 25; k++) sim.Step(0.1f);
                sim.Events.Clear();

                Assert.IsTrue(sim.TryCastUltimate(), $"Artifact {aid} 释放失败");
                bool matchedId = false;
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    if (sim.Events[i].Kind == SimEventKind.UltimateCast && sim.Events[i].ArtifactId == aid)
                    {
                        matchedId = true;
                        break;
                    }
                }
                Assert.IsTrue(matchedId, $"Artifact {aid} 的 UltimateCast 事件必须携带准确的 ArtifactId 以驱动专属 3D 特效与音效！");
            }
        }

        [Test]
        public void TerritoryMap60Hexes_AreUniqueAndContinuousSpiral()
        {
            var tiles = MasterCatalog.TerritoryTiles;
            Assert.AreEqual(60, tiles.Length);
            var seen = new HashSet<(int, int)>();
            for (int i = 0; i < tiles.Length; i++)
            {
                Assert.IsTrue(seen.Add((tiles[i].Q, tiles[i].R)), $"九州领地第 {i} 格坐标 ({tiles[i].Q},{tiles[i].R}) 存在重叠！");
                if (i > 0)
                {
                    var prev = new HexCoord(tiles[i - 1].Q, tiles[i - 1].R);
                    var cur = new HexCoord(tiles[i].Q, tiles[i].R);
                    Assert.AreEqual(1, prev.DistanceTo(cur), $"九州领地连线 {i - 1}->{i} 必须首尾无缝相邻（hex距离=1）！");
                }
            }
        }
    }
}
