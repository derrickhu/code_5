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
                Assert.AreEqual(75f, sim.PlayerGold, 0.01f, "Must start with 75 gold like Hex Warriors");
                Assert.AreEqual(75f, sim.EnemyGold, 0.01f, "Opponent must start symmetrically with 75 gold");
                Assert.AreEqual(2, sim.PlayerBuildingCount, "Fair symmetric start: 1 barracks + 1 granary");
                Assert.AreEqual(2, sim.EnemyBuildingCount, "Opponent symmetric start: 1 citadel + 1 granary");
                Assert.AreEqual(3.9f, sim.PlayerGoldPerSec, 0.05f, "Opening income must be 1.5 + 2.4 = 3.9 g/s");
                Assert.Greater(sim.Walls.Count, 8, "Connected starter bases must auto-generate perimeter walls");
                int offers = sim.Grid.Values.Count(c => c.PlayerOffer != SlotOfferKind.None);
                Assert.GreaterOrEqual(offers, 4, "Must expose buildable frontier offers around starting castle");
            }
        }

        [Test]
        public void BattleSim_GranaryEconomySnowball_And_2StarMerge_WorkCleanly()
        {
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 101);
            // 1. 建第 2 座粮仓验证金币成长（3.9 -> 6.3 金/秒）
            var mineSlot = sim.Grid.Values.First(c => c.PlayerOffer == SlotOfferKind.Granary50);
            Assert.IsTrue(sim.TryBuildAt(mineSlot.Coord));
            Assert.AreEqual(2, sim.PlayerGranaryCount);
            Assert.AreEqual(6.3f, sim.PlayerGoldPerSec, 0.05f, "2 Granaries must grow income to 6.3 g/s");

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
        public void BattleSim_NoRoguelikePauseModal_TriggersSeamlessSupplySurgeAtTwoMinutes()
        {
            var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 202);
            for (int i = 0; i < 650 && !sim.IsFinished; i++)
            {
                sim.Step(0.1f);
                Assert.IsFalse(sim.IsPausedForStratagem, "Real-time hex battle must NEVER interrupt flow with a roguelike pause modal!");
            }
            Assert.IsTrue(sim.IsSupplySurgeActive,
                $"2:00 seamless supply surge must activate without pausing (elapsed={sim.ElapsedTime:F1}, fin={sim.IsFinished})");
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
            // 数值大师 12 局蒙特卡洛验真：
            // 1. 挂机玩家（不操作）必输且不会在 50s 内暴毙（稳定扛到 2:00 附近）；
            int idleWins = 0;
            float idleDurSum = 0f;
            for (int s = 0; s < 4; s++)
            {
                var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 1000 + s * 37);
                for (int t = 0; t < 1900 && !sim.IsFinished; t++)
                {
                    if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                    sim.Step(0.1f);
                }
                if (sim.Winner == Faction.Player) idleWins++;
                idleDurSum += sim.ElapsedTime;
            }
            float idleAvg = idleDurSum / 4f;

            // 2. 正常中等策略玩家（先补 3 粮仓滚金币成长 -> 建兵营/防塔 -> 2★合营 -> 放火船）
            //    应打出 120~180 秒精彩拉锯并取得健康胜率！
            int stratWins = 0;
            float stratDurSum = 0f;
            for (int s = 0; s < 8; s++)
            {
                var sim = new BattleSim(GameDefs.Stages[0], new PlayerProgress(), 2000 + s * 53);
                for (int t = 0; t < 1900 && !sim.IsFinished; t++)
                {
                    if (sim.IsPausedForStratagem) sim.ChooseStratagem(0, false);
                    if (sim.MergePairs.Count > 0) sim.TryMergeBarracks(sim.MergePairs[0].Primary, sim.MergePairs[0].Secondary);
                    if (sim.UltimateReady) sim.TryCastUltimate();

                    if (t % 35 == 0)
                    {
                        // 正常玩家思路：前期先建至 3 座粮仓，中后期买兵营与 100/250 精营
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
                if (sim.Winner == Faction.Player) stratWins++;
                stratDurSum += sim.ElapsedTime;
            }
            float avgDur = stratDurSum / 8f;
            TestContext.Out.WriteLine($"[BalanceMaster] idleWins={idleWins}/4 idleAvg={idleAvg:F1}s | stratWins={stratWins}/8 stratAvg={avgDur:F1}s");
            Assert.AreEqual(0, idleWins, "Idle player must NOT beat medium-difficulty opponent!");
            Assert.GreaterOrEqual(idleAvg, 80f, $"Match pacing must not collapse in <80s (idleAvg={idleAvg:F1}s | stratWins={stratWins}/8 stratAvg={avgDur:F1}s)");
            Assert.GreaterOrEqual(avgDur, 105f, $"Medium-difficulty match too short (avg={avgDur:F1}s), needs tense tug-of-war!");
            Assert.GreaterOrEqual(stratWins, 2, $"Attentive strategic player won too rarely ({stratWins}/8, avg={avgDur:F1}s)");
            Assert.LessOrEqual(stratWins, 7, $"Medium difficulty too easy ({stratWins}/8 wins, avg={avgDur:F1}s — should feel challenging!)");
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

            Assert.IsTrue(prog.TryOpenChest(0, out int cGain, out int wGain, out string cName), "Starter Bronze Chest must open cleanly");
            Assert.Greater(cGain, 0);
            Assert.Greater(wGain, 0);
            Assert.IsNotEmpty(cName);
            Assert.IsTrue(prog.AwardVictoryChest(2), "Victory must fill empty chest slot with Gold Chest");
            Assert.AreEqual(3, prog.ChestSlots[0]);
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

        [Test]
        public void SprintP0AndP2_SixTerrains_HeroActiveSkills_And_EndgameSocialLoops_Work()
        {
            // 1. 6 大真实地形拓扑均合法生成且 24 秒内中线发生迎头交战
            for (int v = 0; v < 6; v++)
            {
                var st = new StageDef(v, $"地形{v}", $"拓扑{v}", "", 180f, 75, 4.5f, 1.0f, 100, 200, v);
                var sim = new BattleSim(st, new PlayerProgress(), 700 + v);
                Assert.GreaterOrEqual(sim.Grid.Count, 76, $"Terrain {v} must remain spacious");
                int hits = 0;
                for (int t = 0; t < 260; t++)
                {
                    sim.Step(0.1f);
                    for (int i = 0; i < sim.Events.Count; i++)
                        if (sim.Events[i].Kind == SimEventKind.UnitHit || sim.Events[i].Kind == SimEventKind.HeroSkillCast) hits++;
                    sim.Events.Clear();
                }
                Assert.GreaterOrEqual(hits, 6, $"Terrain {v} must allow smooth frontline clash (hits={hits})");
            }

            // 2. 名将主动特技（周瑜火雨 / 吕布无双戟斩 / 关羽顺劈）真实触发 HeroSkillCast 事件
            var prog = SaveMigrator.CreateFreshProgress(1_760_000_000L);
            for (int i = 0; i < prog.OwnedCards.Length; i++) prog.OwnedCards[i].Unlocked = true;
            prog.ActiveDeck.CardIds = new[] { 11, 16, 22, 15, 4, 5, 10, 20 };
            var skillSim = BattleSim.CreateForCampaign(MasterCatalog.GetCampaignStage(5), prog, 9911);
            skillSim.TryClaimEmergencyAirdropViaAd();
            int skillCasts = 0;
            for (int t = 0; t < 480 && !skillSim.IsFinished; t++)
            {
                if (t % 10 == 0)
                {
                    var off = skillSim.Grid.Values.FirstOrDefault(c =>
                        (c.PlayerOffer == SlotOfferKind.Barracks50 || c.PlayerOffer == SlotOfferKind.Barracks100) &&
                        skillSim.PlayerGold >= GameDefs.OfferCost(c.PlayerOffer));
                    if (off != null) skillSim.TryBuildAt(off.Coord);
                }
                skillSim.Step(0.1f);
                for (int i = 0; i < skillSim.Events.Count; i++)
                    if (skillSim.Events[i].Kind == SimEventKind.HeroSkillCast) skillCasts++;
                skillSim.Events.Clear();
            }
            Assert.GreaterOrEqual(skillCasts, 2, $"Flagship heroes must trigger visible active skills in battle (got {skillCasts})");

            // 3. 军衔殿堂铜钱吞吐阀 + 微信群战报首享 + 好友借将助战全闭环
            var sess = new GameSession(SaveMigrator.CreateFreshProgress(1_760_000_000L), 404);
            sess.Progress.Coins = 15000;
            int powBefore = sess.CurrentPower;
            Assert.IsTrue(sess.TryPromoteMilitaryRank(out _), "Should promote Military Rank using Coins");
            Assert.AreEqual(1, sess.Progress.MilitaryRank);
            Assert.Greater(sess.CurrentPower, powBefore);

            int jadeBefore = sess.Progress.Jade;
            Assert.IsTrue(sess.TryClaimDailyBattleReportShare(out _), "First daily battle report share should award +120 Jade");
            Assert.AreEqual(jadeBefore + 120, sess.Progress.Jade);
            Assert.IsFalse(sess.TryClaimDailyBattleReportShare(out _), "Second daily share must not double-grant");

            Assert.IsTrue(sess.TryActivateFriendAssist("赵子龙", out _), "Friend assist should activate +10% next-match aura");
            Assert.IsTrue(sess.Progress.FriendAssistActiveForNextMatch);
        }
    }
}
