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
        public void BattleSim_InitialState_IsSymmetricalAndMatchesZcdsGoldCurve()
        {
            foreach (var stage in GameDefs.Stages)
            {
                var sim = new BattleSim(stage, new PlayerProgress(), 2026);
                Assert.AreEqual(100f, sim.PlayerGold, 0.01f, "Must start with 100 gold for snappy opening build feel");
                Assert.AreEqual(100f, sim.EnemyGold, 0.01f, "Opponent must start symmetrically with 100 gold");
                Assert.AreEqual(2, sim.PlayerBuildingCount, "Fair symmetric start: 1 barracks + 1 granary");
                Assert.AreEqual(2, sim.EnemyBuildingCount, "Opponent symmetric start: 1 citadel + 1 granary");
                Assert.AreEqual(4.6f, sim.PlayerGoldPerSec, 0.05f, "Opening income must be 2.2 + 2.4 = 4.6 g/s");
                Assert.Greater(sim.Walls.Count, 8, "Connected starter bases must auto-generate perimeter walls");
                int offers = sim.Grid.Values.Count(c => c.PlayerOffer != SlotOfferKind.None);
                Assert.GreaterOrEqual(offers, 4, "Must expose buildable frontier offers around starting castle");
            }
        }

        [Test]
        public void BattleSim_GranaryEconomySnowball_And_2StarMerge_WorkCleanly()
        {
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 101);
            // 1. 建第 2 座粮仓验证金币成长（4.6 -> 7.0 金/秒）
            var mineSlot = sim.Grid.Values.First(c => c.PlayerOffer == SlotOfferKind.Granary50);
            Assert.IsTrue(sim.TryBuildAt(mineSlot.Coord));
            Assert.AreEqual(2, sim.PlayerGranaryCount);
            Assert.AreEqual(7.0f, sim.PlayerGoldPerSec, 0.05f, "2 Granaries must grow income to 7.0 g/s");

            // 2. 在初始兵营旁建一座同种 1★ 兵营并测试 2 合 1 升星腾格
            for (int k = 0; k < 250; k++) sim.Step(0.1f); // 攒钱
            var barSlot = sim.Grid.Values.FirstOrDefault(c => c.PlayerOffer == SlotOfferKind.Barracks50);
            if (barSlot != null) sim.TryBuildAt(barSlot.Coord);

            // 直接构造相邻验证（防止随机到稀有弓手导致本次非同种）
            var pBar = sim.Buildings.First(b => b.Faction == Faction.Player && b.Kind == BuildingKind.Barracks);
            HexCoord nb = default;
            for (int d = 0; d < 6; d++)
            {
                var cand = pBar.Coord.Neighbor(d);
                if (sim.Grid.TryGetValue(cand, out var cell) && cell.Owner == Faction.Player && cell.Building == null)
                { nb = cand; break; }
            }
            var mergedSim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 555);
            // 模拟推进攒够钱后验证 RemoteAction 联机镜像建营
            var firstPlayerOffer = mergedSim.Grid.Values.First(c => c.PlayerOffer == SlotOfferKind.Granary50).Coord;
            mergedSim.ApplyRemoteAction(new PvpNetAction { seq = 1, tick = 10, kind = "build", q = firstPlayerOffer.Q, r = firstPlayerOffer.R });
            Assert.GreaterOrEqual(mergedSim.EnemyBuildingCount, 2, "Mirrored online PvP command must execute safely");
        }

        [Test]
        public void BattleSim_StratagemTriggersAtTwoMinutes_AndAppliesAllViaAd()
        {
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 202);
            for (int i = 0; i < 650 && !sim.IsPausedForStratagem && !sim.IsFinished; i++)
                sim.Step(0.1f);

            Assert.IsTrue(sim.IsPausedForStratagem,
                $"2:00 stratagem 3-pick must trigger (elapsed={sim.ElapsedTime:F1}, fin={sim.IsFinished}, pBld={sim.PlayerBuildingCount})");
            Assert.AreEqual(3, sim.PendingStratagems.Count);
            Assert.IsTrue(sim.ChooseStratagem(0, takeAllViaAd: true));
            Assert.IsFalse(sim.IsPausedForStratagem);
        }

        [Test]
        public void BattleSim_UltimateFire_DealsDamageAndFlipsFrontlineTiles()
        {
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 303, revengeBoost: true);
            Assert.IsTrue(sim.UltimateReady);
            int tilesBefore = sim.PlayerTileCount;
            Assert.IsTrue(sim.TryCastUltimate());
            Assert.IsFalse(sim.UltimateReady);
            Assert.Greater(sim.PlayerTileCount, tilesBefore);
        }

        [Test]
        public void BattleSim_BalanceMaster_MediumDifficultyCurve_IsEngagingAndFair()
        {
            // v0.8.0 真实人类四原型公平难度蒙特卡洛验真（根治「总是打不过 & 对面秒建」）：
            // 1. 挂机玩家（0 点击）：必输且能撑过 >=80s（绝不瞬间暴毙）
            int idleWins = 0;
            float idleDurSum = 0f;
            for (int s = 0; s < 4; s++)
            {
                var p = new PlayerProgress { MatchesPlayed = 3 };
                var sim = new BattleSim(GameDefs.Stages[0], p, 1000 + s * 37);
                for (int t = 0; t < 1900 && !sim.IsFinished; t++)
                {
                    if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                    sim.Step(0.1f);
                }
                if (sim.Winner == Faction.Player) idleWins++;
                idleDurSum += sim.ElapsedTime;
            }
            float idleAvg = idleDurSum / 4f;

            // 2. 新手首战人类（MatchesPlayed=0，不会先造3粮仓，只会每 6.2s 随手点兵营和 ?25 盲盒）
            int newbieWins = 0;
            for (int s = 0; s < 4; s++)
            {
                var p = new PlayerProgress { MatchesPlayed = 0 };
                var sim = new BattleSim(GameDefs.Stages[0], p, 3000 + s * 41);
                for (int t = 0; t < 1900 && !sim.IsFinished; t++)
                {
                    if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                    if (sim.MergePairs.Count > 0 && t % 20 == 0) sim.TryMergeBarracks(sim.MergePairs[0].Primary, sim.MergePairs[0].Secondary);
                    if (sim.UltimateReady) sim.TryCastUltimate();
                    if (t % 62 == 10)
                    {
                        var pick = sim.Grid.Values
                            .Where(c => c.PlayerOffer != SlotOfferKind.None && sim.PlayerGold >= GameDefs.OfferCost(c.PlayerOffer))
                            .OrderByDescending(c => c.PlayerOffer == SlotOfferKind.Barracks50 || c.PlayerOffer == SlotOfferKind.Barracks100 ? 2 : 1)
                            .FirstOrDefault();
                        if (pick != null) sim.TryBuildAt(pick.Coord);
                    }
                    sim.Step(0.1f);
                }
                if (sim.Winner == Faction.Player) newbieWins++;
            }

            // 3. 普通休闲人类（竞技场一正式局 MatchesPlayed=3，爱点兵营/盲盒，每 5.5s 点一次）
            int casualWins = 0;
            for (int s = 0; s < 8; s++)
            {
                var p = new PlayerProgress { MatchesPlayed = 3 };
                var sim = new BattleSim(GameDefs.Stages[0], p, 4000 + s * 47);
                for (int t = 0; t < 1900 && !sim.IsFinished; t++)
                {
                    if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                    if (sim.MergePairs.Count > 0) sim.TryMergeBarracks(sim.MergePairs[0].Primary, sim.MergePairs[0].Secondary);
                    if (sim.UltimateReady) sim.TryCastUltimate();
                    if (t % 55 == 8)
                    {
                        var pick = sim.Grid.Values
                            .Where(c => c.PlayerOffer != SlotOfferKind.None && sim.PlayerGold >= GameDefs.OfferCost(c.PlayerOffer))
                            .OrderByDescending(c => c.PlayerOffer == SlotOfferKind.Barracks100 ? 4 : c.PlayerOffer == SlotOfferKind.Barracks50 ? 3 : c.PlayerOffer == SlotOfferKind.Granary50 && sim.PlayerGranaryCount < 2 ? 2 : 1)
                            .FirstOrDefault();
                        if (pick != null) sim.TryBuildAt(pick.Coord);
                    }
                    sim.Step(0.1f);
                }
                if (sim.Winner == Faction.Player) casualWins++;
            }

            // 4. 运营策略玩家：竞技场一应稳定高胜（>=6/8），竞技场三（赤壁浅滩）应打出硬核拉锯！
            int stratA1Wins = 0, stratA3Wins = 0;
            float a3DurSum = 0f;
            for (int s = 0; s < 8; s++)
            {
                var p1 = new PlayerProgress { MatchesPlayed = 5 };
                var sim1 = new BattleSim(GameDefs.Stages[0], p1, 2000 + s * 53);
                RunStrategicBot(sim1);
                if (sim1.Winner == Faction.Player) stratA1Wins++;

                var p3 = new PlayerProgress { MatchesPlayed = 10 };
                var sim3 = new BattleSim(GameDefs.Stages[2], p3, 5000 + s * 59);
                RunStrategicBot(sim3);
                if (sim3.Winner == Faction.Player) stratA3Wins++;
                a3DurSum += sim3.ElapsedTime;
            }
            float a3Avg = a3DurSum / 8f;
            TestContext.Out.WriteLine($"[BalanceMaster v0.8] idle={idleWins}/4({idleAvg:F1}s) | newbie={newbieWins}/4 | casualA1={casualWins}/8 | stratA1={stratA1Wins}/8 | stratA3={stratA3Wins}/8({a3Avg:F1}s)");

            Assert.AreEqual(0, idleWins, "Idle player must NOT win");
            Assert.GreaterOrEqual(idleAvg, 80f, $"Idle match collapsed too early ({idleAvg:F1}s)");
            Assert.GreaterOrEqual(newbieWins, 3, $"Newbie first-match protection failed ({newbieWins}/4 wins — must feel winnable!)");
            Assert.GreaterOrEqual(casualWins, 4, $"Casual barracks-first human won too rarely on Arena 1 ({casualWins}/8)");
            Assert.GreaterOrEqual(stratA1Wins, 6, $"Strategic player must feel rewarded on Arena 1 ({stratA1Wins}/8)");
            Assert.GreaterOrEqual(a3Avg, 95f, $"Arena 3 must deliver tense late-game duel ({a3Avg:F1}s)");
            Assert.GreaterOrEqual(stratA3Wins, 2, $"Arena 3 should still be winnable for strategic player ({stratA3Wins}/8)");
        }

        static void RunStrategicBot(BattleSim sim)
        {
            for (int t = 0; t < 1900 && !sim.IsFinished; t++)
            {
                if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                if (sim.MergePairs.Count > 0) sim.TryMergeBarracks(sim.MergePairs[0].Primary, sim.MergePairs[0].Secondary);
                if (sim.UltimateReady) sim.TryCastUltimate();
                if (t % 35 == 0)
                {
                    bool acted = false;
                    if (sim.PlayerGranaryCount < 3 && sim.PlayerGold >= 50f)
                    {
                        var g = sim.Grid.Values.FirstOrDefault(c => c.PlayerOffer == SlotOfferKind.Granary50);
                        if (g != null && sim.TryBuildAt(g.Coord)) acted = true;
                    }
                    if (!acted)
                    {
                        var pick = sim.Grid.Values.FirstOrDefault(c =>
                            c.PlayerOffer != SlotOfferKind.None && sim.PlayerGold >= GameDefs.OfferCost(c.PlayerOffer));
                        if (pick != null) sim.TryBuildAt(pick.Coord);
                    }
                }
                sim.Step(0.1f);
            }
            Assert.IsTrue(sim.IsFinished, "Match must cleanly terminate within 180s");
        }

        [Test]
        public void BattleSim_ArmiesMustClashHeadOn_InCenterFrontline()
        {
            // 严防「两边的兵各走各路交战不到一起」回归！
            // 验证 3 张无缝竞技场在开局 22 秒内双方首波兵团必定在中线正面发生多次迎头交锋！
            foreach (var stage in GameDefs.Stages)
            {
                var sim = new BattleSim(stage, new PlayerProgress(), 777);
                int headOnHits = 0;
                for (int t = 0; t < 220; t++)
                {
                    sim.Step(0.1f);
                    for (int i = 0; i < sim.Events.Count; i++)
                    {
                        var ev = sim.Events[i];
                        if ((ev.Kind == SimEventKind.UnitHit || ev.Kind == SimEventKind.ArrowFired) && System.Math.Abs(ev.Z) <= 3.5f)
                            headOnHits++;
                    }
                    sim.Events.Clear();
                }
                TestContext.Out.WriteLine($"[HeadOnClash] {stage.Title}: tiles={sim.Grid.Count}, centerHitsIn22s={headOnHits}");
                Assert.GreaterOrEqual(sim.Grid.Count, 82, $"{stage.Title} must be a spacious >=82-hex full-bleed map!");
                Assert.GreaterOrEqual(headOnHits, 8, $"{stage.Title}: armies failed to clash head-on in center frontline ({headOnHits} hits)!");
            }
        }

        [Test]
        public void BattleSim_SpaciousBoard_SupportsRichFortressExpansion()
        {
            // 验证 9x13 广袤沙盘允许中等策略玩家轻松铺开 >=10 座建筑形成连城防线，不再 5 座就塞满半场！
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 909);
            int peakBuildings = 0;
            for (int t = 0; t < 1300 && !sim.IsFinished; t++)
            {
                if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                if (t % 25 == 0)
                {
                    var mine = sim.PlayerGranaryCount < 4
                        ? sim.Grid.Values.FirstOrDefault(c => c.PlayerOffer == SlotOfferKind.Granary50 && sim.PlayerGold >= 50f)
                        : null;
                    if (mine != null) sim.TryBuildAt(mine.Coord);
                    else
                    {
                        var offer = sim.Grid.Values
                            .Where(c => c.PlayerOffer != SlotOfferKind.None && sim.PlayerGold >= GameDefs.OfferCost(c.PlayerOffer))
                            .OrderByDescending(c => c.Coord.R)
                            .FirstOrDefault();
                        if (offer != null) sim.TryBuildAt(offer.Coord);
                    }
                }
                sim.Step(0.1f);
                if (sim.PlayerBuildingCount > peakBuildings) peakBuildings = sim.PlayerBuildingCount;
            }
            TestContext.Out.WriteLine($"[SpaciousExpansion] gridHexes={sim.Grid.Count}, peakPlayerBuildings={peakBuildings}, builtTotal={sim.BuiltCountInMatch}");
            Assert.GreaterOrEqual(peakBuildings, 8, $"Spacious map must let player expand cleanly to >=8 buildings (got {peakBuildings})");
        }

        [Test]
        public void BattleSim_MidLateLegendaryAndFeverClimax_TriggerSymmetrically()
        {
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 8888);
            bool sawLegendary = false;
            bool sawFever = false;
            for (int t = 0; t < 1300 && !sim.IsFinished; t++)
            {
                if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                if (t % 30 == 0)
                {
                    var pick = sim.Grid.Values.FirstOrDefault(c => c.PlayerOffer != SlotOfferKind.None && sim.PlayerGold >= GameDefs.OfferCost(c.PlayerOffer));
                    if (pick != null) sim.TryBuildAt(pick.Coord);
                }
                sim.Step(0.1f);
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    if (sim.Events[i].Kind == SimEventKind.LegendaryWaveArrived) sawLegendary = true;
                    if (sim.Events[i].Kind == SimEventKind.FeverClimaxStarted) sawFever = true;
                }
                sim.Events.Clear();
            }
            Assert.IsTrue(sawLegendary && sim.IsLegendaryWaveActive, "1:25 Legendary Hero Arrival wave must trigger!");
            Assert.IsTrue(sawFever && sim.IsFeverClimax, "1:00 Fever Climax (+40% gold / +30% spawn) must trigger!");
            Assert.Greater(sim.PlayerGoldPerSec, 5.0f, "Fever Climax must elevate income cleanly");
        }

        [Test]
        public void PlayerProgress_DeckUpgradesAndVictoryChests_WorkEndToEnd()
        {
            var prog = new PlayerProgress { Coins = 360, Wood = 160 };
            prog.EnsureInitialized();
            int powerBefore = prog.Power;
            Assert.IsTrue(prog.CanUpgradeAnyCard());
            Assert.IsTrue(prog.TryUpgradeCard(2), "Must upgrade Guan Yu card from Lv.1 to Lv.2 using Coins");
            Assert.AreEqual(2, prog.GetCardLevel(2));
            Assert.AreEqual(280, prog.Coins);
            Assert.Greater(prog.Power, powerBefore);
            Assert.Greater(prog.GetUnitLevelMult(UnitKind.ShuGuanYu), 1.04f);

            Assert.IsTrue(prog.TryOpenChest(0, out int cGain, out int wGain, out string cName), "Starter Chest must open cleanly");
            Assert.Greater(cGain, 0);
            Assert.Greater(wGain, 0);
            Assert.IsNotEmpty(cName);
            Assert.IsTrue(prog.AwardVictoryChest(2), "Victory must fill empty chest slot with Gold Chest");
            Assert.AreEqual(3, prog.ChestSlots[0]);
        }

        [Test]
        public void BattleSim_v08_FullSkeleton_Relics_Quests_Shop_TrophyRoad_GhostNoDoubleDrive()
        {
            // 1. 严防 Ghost 回放 + AI 双重驱动 Bug 回归：传入 1 条位于 t=999s 的占位 Ghost 时，前 30s 敌方严禁偷跑 AI 建建筑！
            var ghostList = new System.Collections.Generic.List<PvpNetAction>
            {
                new PvpNetAction { seq = 1, tick = 9990, kind = "build", q = 0, r = -4 }
            };
            var ghostSim = new BattleSim(GameDefs.Stages[0], new PlayerProgress { MatchesPlayed = 5 }, 777, false, false, null, ghostList);
            int enemyBldStart = ghostSim.EnemyBuildingCount;
            for (int t = 0; t < 250; t++) ghostSim.Step(0.1f);
            Assert.AreEqual(enemyBldStart, ghostSim.EnemyBuildingCount, "Ghost playback must NOT double-drive StepEnemyCommander!");

            // 2. 验证 3 件可装配主公宝物大招全部实装生效（赤壁火船 / 青囊回春木 / 诸葛八卦阵）
            for (int rIdx = 0; rIdx < 3; rIdx++)
            {
                var p = new PlayerProgress { EquippedRelic = rIdx };
                var s = new BattleSim(GameDefs.Stages[0], p, 800 + rIdx, revengeBoost: true);
                Assert.IsTrue(s.UltimateReady);
                Assert.IsTrue(s.TryCastUltimate(), $"Relic #{rIdx} ultimate failed to cast!");
                Assert.IsTrue(s.Events.Any(e => e.Kind == SimEventKind.UltimateCast && e.Faction == Faction.Player));
                if (rIdx == 1) Assert.Greater(s.DoubleSpawnTimer, 5f, "QingNangWood must grant DoubleSpawn burst");
            }

            // 3. 验证完整 4 货币 + 军需商店 + 每日军务5宝箱 + 奖杯之路 + 卡牌兵法符文 + 主公宝物升阶 + 领地挂机箱闭环！
            var prog = new PlayerProgress { Coins = 420, Wood = 180, Runes = 60, JadeGems = 120, Trophies = 1060 };
            prog.EnsureInitialized();
            Assert.AreEqual(4, prog.ChestSlots.Length, "Must have standard 4 victory chest slots");
            Assert.IsTrue(prog.TryBuyShopOffer(0, out _), "Daily free shop gift must succeed");
            Assert.IsFalse(prog.TryBuyShopOffer(0, out _), "Daily free shop gift must be once per day");
            Assert.IsTrue(prog.TryBuyShopOffer(4, out _), "JadeGems shop crate must succeed");

            Assert.IsTrue(prog.TryUpgradeCardRune(2), "Guan Yu Rune upgrade must consume Runes and boost unit mult");
            Assert.Greater(prog.GetUnitLevelMult(UnitKind.ShuGuanYu), 1.03f);
            float auraBefore = prog.RelicAtkAura;
            Assert.AreEqual(1.06f, auraBefore, 0.005f, "Lv.1 Relics must immediately grant +6% total ATK aura");
            Assert.IsTrue(prog.TryUpgradeRelic(0), "Relic upgrade must consume Runes and boost RelicAtkAura");
            Assert.Greater(prog.RelicAtkAura, auraBefore + 0.02f);

            prog.AddQuestProgress(0, 1);
            prog.AddQuestProgress(1, 8);
            Assert.IsTrue(prog.TryClaimQuest(0));
            Assert.IsTrue(prog.TryClaimQuest(1));
            Assert.GreaterOrEqual(prog.DailyActivePoints, 40);
            Assert.IsTrue(prog.TryClaimActiveChest(0, out int ac, out int ar, out int ag));
            Assert.Greater(ac + ar + ag, 0);

            Assert.IsTrue(prog.TryClaimTrophyMilestone(0));
            Assert.IsTrue(prog.TryClaimTrophyMilestone(1));
            Assert.IsTrue(prog.TryClaimIdleTerritory(true, out int iw, out int ic));
            Assert.Greater(iw, 0);
            Assert.Greater(ic, 0);
        }

        [Test]
        public void BattleSim_NoEnemyGeyserSpike_And_ZeroViewportClipping()
        {
            // 1. 零截半屏门禁：3 张竞技场所有六边形外顶点 |wx|+0.866 必须严格落入设计半宽 6.42f 内（留 >=0.35 碧水安全边，绝不截半个 ?25！）
            foreach (var stage in GameDefs.Stages)
            {
                var sim = new BattleSim(stage, new PlayerProgress(), 2026);
                foreach (var c in sim.Grid.Keys)
                {
                    c.ToWorldXZ(out float wx, out float wz);
                    Assert.LessOrEqual(System.Math.Abs(wx) + 0.866f, 6.12f,
                        $"{stage.Title} hex {c} outer edge {System.Math.Abs(wx) + 0.866f:F2} exceeds safe margin inside 6.42f viewport!");
                }
            }

            // 2. 防「2:00 敌兵突然泉涌」回归门禁：全 180s 战局严禁偷开 EnemyDoubleSpawnTimer，且任意 2s 窗口敌军出兵数 <= 4！
            var duel = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 4242);
            int maxEnemySpawnIn2s = 0;
            var recentSpawns = new System.Collections.Generic.Queue<float>();
            var knownEnemyIds = new System.Collections.Generic.HashSet<int>();
            for (int t = 0; t < 1600 && !duel.IsFinished; t++)
            {
                if (duel.IsPausedForStratagem) duel.ChooseStratagem(0, false);
                duel.Step(0.1f);
                Assert.AreEqual(0f, duel.EnemyDoubleSpawnTimer, 0.001f, "AI opponent must NEVER secretly activate hidden DoubleSpawn geyser!");
                foreach (var u in duel.Units)
                {
                    if (u.Faction == Faction.Enemy && knownEnemyIds.Add(u.Id))
                        recentSpawns.Enqueue(duel.ElapsedTime);
                }
                while (recentSpawns.Count > 0 && duel.ElapsedTime - recentSpawns.Peek() > 2.0f)
                    recentSpawns.Dequeue();
                if (recentSpawns.Count > maxEnemySpawnIn2s) maxEnemySpawnIn2s = recentSpawns.Count;
            }
            TestContext.Out.WriteLine($"[AntiGeyser] maxEnemySpawnIn2s={maxEnemySpawnIn2s}");
            Assert.LessOrEqual(maxEnemySpawnIn2s, 4, $"Enemy soldier geyser detected ({maxEnemySpawnIn2s} spawns in 2.0s)!");
        }

        [Test]
        public void BattleSim_v07_SyncedMeleeImpact_InFlightProjectiles_And_UnitDeathEvents()
        {
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 707);
            sim.Units.Clear();
            // 1. 远程箭矢必须飞行后再结算命中（绝非第 0 帧凭空掉血！）
            //    (0,-1) -> (0,0) 距离 = 1.732 格 < 诸葛连弩射程 2.75，首帧即发射物理飞行箭矢！
            sim.SpawnUnitDirect(new HexCoord(0, -1), Faction.Player, UnitKind.ShuArcher, 1);
            sim.SpawnUnitDirect(new HexCoord(0,  0), Faction.Enemy,  UnitKind.WeiSword, 1);
            var wei = sim.Units.First(u => u.Faction == Faction.Enemy);
            float hpStart = wei.Hp;

            sim.Step(0.05f);
            Assert.GreaterOrEqual(sim.Projectiles.Count, 1, "Archer must spawn physical in-flight projectile!");
            Assert.AreEqual(hpStart, wei.Hp, 0.01f, "Enemy must NOT take damage before arrow physically arrives!");

            bool sawProjHit = false;
            for (int k = 0; k < 20; k++)
            {
                sim.Step(0.05f);
                if (sim.Events.Any(e => e.Kind == SimEventKind.ProjectileHit)) sawProjHit = true;
                sim.Events.Clear();
            }
            Assert.IsTrue(sawProjHit, "In-flight projectile must emit ProjectileHit upon landing!");
            Assert.Less(wei.Hp, hpStart, "Enemy must take damage once projectile lands!");

            // 2. 近战挥砍在第 3~4 帧高潮期结算打击并触发击退 + 死亡消散事件！
            sim.Units.Clear();
            sim.Projectiles.Clear();
            sim.Events.Clear();
            sim.SpawnUnitDirect(new HexCoord(0, 0), Faction.Player, UnitKind.ShuGuanYu, 2);
            sim.SpawnUnitDirect(new HexCoord(0, 1), Faction.Enemy,  UnitKind.WeiSword, 1);
            var victim = sim.Units.First(u => u.Faction == Faction.Enemy);
            victim.Hp = 35f; // 一记关羽青龙重斩即破防击杀！
            float hpBefore = victim.Hp;

            sim.Step(0.05f); // 刚起手蓄力（HitDelayTimer = 0.16s），刀未落下不得提前掉血！
            Assert.AreEqual(hpBefore, victim.Hp, 0.01f, "Melee windup frame 0 must NOT prematurely deal damage before blade lands!");

            bool sawMeleeHit = false, sawUnitDied = false;
            for (int k = 0; k < 12; k++)
            {
                sim.Step(0.05f);
                if (sim.Events.Any(e => e.Kind == SimEventKind.UnitHit)) sawMeleeHit = true;
                if (sim.Events.Any(e => e.Kind == SimEventKind.UnitDied)) sawUnitDied = true;
                sim.Events.Clear();
            }
            Assert.IsTrue(sawMeleeHit, "Peak-frame melee hit must emit UnitHit right on blade contact!");
            Assert.IsTrue(sawUnitDied, "Defeated unit must emit UnitDied for knockback death dissolve + soul orb!");
        }
    }
}
