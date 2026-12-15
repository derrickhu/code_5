using System;
using System.Text;
using NUnit.Framework;
using SanGuo.Sim;
using UnityEngine;

namespace SanGuo.Tests
{
    /// <summary>
    /// 制作人首版上线确定性 30 天三画像仿真硬门禁（Casual 0广 / Standard 6.8广 / Hardcore 10广）：
    /// 直接驱动真实 GameSession + EconomyService + StatAggregator + DailyResetService 连续模拟 D01..D30，
    /// 严防提前毕业、数值溢出、战力倒退、僵尸门票与广告漏水！
    /// </summary>
    public sealed class LaunchReadinessEconomyTests
    {
        sealed class ArchetypeConfig
        {
            public string Name;
            public int BattlesPerDay;
            public int TargetAdsPerDay;
            public int SweepsPerDay;
            public bool WatchOffline2x;
            public bool WatchWoodDouble;
            public bool WatchSpeedDaily;
            public bool WatchChestSpeedup;
        }

        sealed class DaySnapshot
        {
            public int Day;
            public int Stage;
            public int Territory;
            public int Power;
            public int Coins;
            public int Wood;
            public int Scrolls;
            public int Jade;
            public int AdsTotal;
            public int TicketsSpent;
        }

        [Test]
        public void ThirtyDay_ThreeArchetype_DeterministicEconomyAndRunwayGate()
        {
            var casual = Run30DaySimulation(new ArchetypeConfig
            {
                Name = "Casual_ZeroAd", BattlesPerDay = 3, TargetAdsPerDay = 0, SweepsPerDay = 1,
                WatchOffline2x = false, WatchWoodDouble = false, WatchSpeedDaily = false, WatchChestSpeedup = false
            }, 1001);

            var standard = Run30DaySimulation(new ArchetypeConfig
            {
                Name = "Standard_IAA", BattlesPerDay = 6, TargetAdsPerDay = 7, SweepsPerDay = 2,
                WatchOffline2x = true, WatchWoodDouble = true, WatchSpeedDaily = true, WatchChestSpeedup = true
            }, 2002);

            var hardcore = Run30DaySimulation(new ArchetypeConfig
            {
                Name = "Hardcore_IAA", BattlesPerDay = 9, TargetAdsPerDay = 10, SweepsPerDay = 3,
                WatchOffline2x = true, WatchWoodDouble = true, WatchSpeedDaily = true, WatchChestSpeedup = true
            }, 3003);

            var sb = new StringBuilder();
            sb.AppendLine("=== [确定性仿真] 《三国占城令》v1.0.0 D01→D30 三画像经济与跑道门禁报告 ===");
            sb.AppendLine("| 画像 | Day | 关卡(/60) | 领地(/60) | 战力 | 铜钱 | 木材 | 残卷 | 玉璧 | 累计观影 | 已耗演武令 |");
            void Dump(string n, DaySnapshot[] s)
            {
                int[] pick = { 0, 6, 13, 20, 29 };
                foreach (int i in pick)
                {
                    var d = s[i];
                    sb.AppendLine($"| {n,-13} | D{d.Day:00} | {d.Stage,2}/60 ({d.Stage * 100 / 60,2}%) | {d.Territory,2}/60 ({d.Territory * 100 / 60,2}%) | {d.Power,6:N0} | {d.Coins,6:N0} | {d.Wood,5:N0} | {d.Scrolls,4:N0} | {d.Jade,4:N0} | {d.AdsTotal,3} | {d.TicketsSpent,3} |");
                }
            }
            Dump("Casual_ZeroAd", casual);
            Dump("Standard_IAA", standard);
            Dump("Hardcore_IAA", hardcore);
            Debug.Log(sb.ToString());

            // 1. 数值安全与单调非递减红线（0 < Power < int.MaxValue / 2）
            AssertMonotonicAndSafe("Casual", casual);
            AssertMonotonicAndSafe("Standard", standard);
            AssertMonotonicAndSafe("Hardcore", hardcore);

            // 2. 三画像健康梯度：Hardcore >= Standard >= Casual 且不发生失控指数爆炸
            Assert.GreaterOrEqual(standard[29].Power, casual[29].Power, "Standard D30 战力必须 >= Casual");
            Assert.GreaterOrEqual(hardcore[29].Power, standard[29].Power, "Hardcore D30 战力必须 >= Standard");
            Assert.LessOrEqual(hardcore[29].Power, standard[29].Power * 2.5f, "严防重度玩家战力失控通膨！");

            // 3. 「55 / 80 / 15」内容跑道防提前毕业红线
            Assert.LessOrEqual(standard[6].Stage, 36, "Standard D7 主线不可超过 60% 提前毕业！");
            Assert.LessOrEqual(standard[6].Territory, 38, "Standard D7 领地不可超过 63%！");
            Assert.Less(standard[13].Stage, 56, "Standard D14 主线必须留有第二周后段目标！");
            Assert.Less(hardcore[13].Stage, 60, "Hardcore D14 严禁提前打穿全部 60 关毕业！");
            Assert.GreaterOrEqual(standard[29].Stage, 35, "Standard D30 推进过慢会卡死中后期体验！");

            // 4. 商业化自然吞吐达标（Standard 日均 5.5–8.5 次自然激励，非强制凑数）
            float stdAvgAds = standard[29].AdsTotal / 30f;
            Assert.GreaterOrEqual(stdAvgAds, 5.5f, $"Standard 日均自然观影过低 ({stdAvgAds:F2})");
            Assert.LessOrEqual(stdAvgAds, 9.0f, $"Standard 日均观影过高 ({stdAvgAds:F2})");
            Assert.AreEqual(0, casual[29].AdsTotal, "Casual 零广告画像应严守 0 观影");

            // 5. 零死货币检查：演武令真实被高频消耗，且军衔殿堂高阶铜钱吞吐阀真实消化后期铜钱！
            Assert.GreaterOrEqual(standard[29].TicketsSpent, 60, "演武令必须被真实消费，绝不允许僵尸门票！");
            Assert.Less(hardcore[29].Coins, 1_100_000, "军衔殿堂铜钱吞吐阀应有效消化后期盈余铜钱！");
            Assert.Less(hardcore[29].Wood, 500_000, "木材库存不得失控成死水（王城扩建吞吐阀应消化）！");
        }

        static void AssertMonotonicAndSafe(string name, DaySnapshot[] snaps)
        {
            int prevPow = 0;
            for (int i = 0; i < snaps.Length; i++)
            {
                int p = snaps[i].Power;
                Assert.Greater(p, 0, $"{name} D{i + 1} 战力非法");
                Assert.Less(p, int.MaxValue / 2, $"{name} D{i + 1} 接近 int32 溢出！");
                Assert.GreaterOrEqual(p, prevPow, $"{name} D{i + 1} 发生战力倒退 ({prevPow} -> {p})！");
                prevPow = p;
            }
        }

        static DaySnapshot[] Run30DaySimulation(ArchetypeConfig cfg, int seed)
        {
            long baseUtc = 1_760_000_000L;
            long now = baseUtc;
            var session = new GameSession(SaveMigrator.CreateFreshProgress(baseUtc), seed);
            session.NowUtcSecProvider = () => now;
            var snaps = new DaySnapshot[30];

            for (int day = 1; day <= 30; day++)
            {
                now = baseUtc + (day - 1) * 86400L + 36000L; // 每天上午上线
                session.CheckDailyReset();
                int adsToday = 0;

                // 1. 领离线领地收益箱（含可选 2× 观影）
                bool doOff2x = cfg.WatchOffline2x && adsToday < cfg.TargetAdsPerDay;
                if (session.TryClaimIdleTerritory(doOff2x, out _, out _) && doOff2x) adsToday++;

                // 2. 开启每日倍速特权（第 1 次 20m，重度/标准第 2 次全天）
                if (cfg.WatchSpeedDaily && adsToday < cfg.TargetAdsPerDay)
                {
                    session.ActivateDailySpeedPrivilegeViaAd();
                    adsToday++;
                    if (cfg.TargetAdsPerDay >= 7 && adsToday < cfg.TargetAdsPerDay)
                    {
                        session.ActivateDailySpeedPrivilegeViaAd();
                        adsToday++;
                    }
                }

                // 3. 坊市每日免费礼 + 可选刷新 + 玉璧 10 连抽吞吐阀
                session.TryBuyShopSlot(0, out _);
                for (int s = 1; s < 4; s++) session.TryBuyShopSlot(s, out _);
                if (cfg.TargetAdsPerDay >= 7 && adsToday < cfg.TargetAdsPerDay && session.TryRefreshShopViaAd(out _))
                {
                    adsToday++;
                    session.TryBuyShopSlot(0, out _);
                }
                while (session.Progress.Jade >= EconomyService.GachaTenJadeCost)
                    session.TryGachaPull(false, 10, out _, out _);

                // 4. 当日推关战役 + 公平演武 + 扫荡（按真实战力比决定胜负，严禁假定 100% 连胜！）
                int arenaPlayed = 0;
                for (int b = 0; b < cfg.BattlesPerDay; b++)
                {
                    now += 420; // 每局间隔 7 分钟
                    int nextStage = Math.Min(60, session.Progress.HighestCampaignStage + 1);
                    var stDef = MasterCatalog.GetCampaignStage(nextStage);
                    bool canPushCampaign = session.Progress.HighestCampaignStage < 60
                                        && session.CurrentPower >= stDef.RecommendedPower * 0.78f;

                    if (canPushCampaign && b < 3)
                    {
                        var rew = session.RecordBattleOutcome(false, nextStage, won: true, merges: 2, ultCasts: 2);
                        // 战后双倍木材激励（最高日限 2 次给标准画像）
                        if (cfg.WatchWoodDouble && adsToday < cfg.TargetAdsPerDay && session.Progress.DailyDoubleWoodCount < 2)
                        {
                            if (session.TryClaimVictoryDoubleWoodViaAd(rew.Wood, out _, out _)) adsToday++;
                        }
                    }
                    else
                    {
                        // 演武场（真实扣演武令！）
                        if (session.Progress.ArenaTickets <= 0 && cfg.TargetAdsPerDay >= 6 && adsToday < cfg.TargetAdsPerDay)
                        {
                            if (session.TryRefillArenaTicketsViaAd(out _)) adsToday++;
                        }
                        if (session.TryConsumeArenaTicket(out _))
                        {
                            arenaPlayed++;
                            bool won = (b + day) % 3 != 0; // ~67% 健康胜率
                            var rew = session.RecordBattleOutcome(true, Math.Max(1, session.Progress.HighestCampaignStage), won, merges: 2, ultCasts: 2);
                            if (won && cfg.WatchWoodDouble && adsToday < cfg.TargetAdsPerDay && session.Progress.DailyDoubleWoodCount < 2)
                            {
                                if (session.TryClaimVictoryDoubleWoodViaAd(rew.Wood, out _, out _)) adsToday++;
                            }
                        }
                    }
                }

                // 5. 战役扫荡消耗余下演武令
                for (int sw = 0; sw < cfg.SweepsPerDay && session.Progress.HighestCampaignStage >= 1; sw++)
                    session.TrySweepCampaignStage(session.Progress.HighestCampaignStage, out _, out _);

                // 6. 定时军匣解锁 / 激励加速 / 开启（含双倍）
                now += 3600;
                for (int sl = 0; sl < 4; sl++)
                {
                    var ch = session.Progress.TimedChests[sl];
                    if (ch.IsEmpty) continue;
                    if (!ch.IsCounting) session.TryStartChestUnlock(sl, out _);
                    if (!ch.IsReady(now) && cfg.WatchChestSpeedup && adsToday < cfg.TargetAdsPerDay)
                    {
                        if (session.TrySpeedupChestViaAd(sl, out _)) adsToday++;
                    }
                    if (ch.IsReady(now))
                    {
                        bool dbl = cfg.WatchChestSpeedup && adsToday < cfg.TargetAdsPerDay && session.Progress.DailyDoubleChestCount < 1;
                        if (session.TryOpenTimedChest(sl, dbl, out _, out _) && dbl) adsToday++;
                    }
                }

                // 7. 成长消耗：升卡 / 升符文 / 升宝物 / 拓领地 / 王城扩建吞吐阀
                for (int pass = 0; pass < 4; pass++)
                {
                    for (int cid = 0; cid < MasterCatalog.Cards.Length; cid++)
                    {
                        if (session.CanUpgradeCard(cid)) session.TryUpgradeCard(cid, out _);
                        var oc = session.Progress.GetOwnedCard(cid);
                        if (oc.Unlocked)
                        {
                            for (int r = 0; r < 4; r++)
                                if (oc.Level >= MasterCatalog.Cards[cid].Runes[r].UnlockCardLevel)
                                    session.TryUpgradeRune(cid, r, out _);
                        }
                    }
                    for (int a = 0; a < MasterCatalog.Artifacts.Length; a++)
                        if (session.Progress.ArtifactLevels[a] > 0)
                            session.TryUpgradeArtifact((ArtifactId)a, out _);
                    while (session.TryUnlockNextTerritoryTile(out _, out _)) { }
                    while (session.Progress.TerritoryTilesUnlocked >= 60 && session.TryRoyalExpansion(out _, out _)) { }
                    while (session.Progress.Coins >= EconomyService.MilitaryRankCoinCost(session.Progress.MilitaryRank) + 2500
                           && session.TryPromoteMilitaryRank(out _)) { }
                }

                // 8. 领每日活跃、5 宝箱、观影阶梯箱、7 日目标、成就与奖杯之路
                for (int q = 0; q < MasterCatalog.DailyQuests.Length; q++) session.TryClaimDailyQuest(q, out _, out _);
                for (int ac = 0; ac < MasterCatalog.DailyActiveThresholds.Length; ac++) session.TryClaimDailyActiveChest(ac, out _, out _);
                for (int am = 0; am < MasterCatalog.DailyAdMilestones.Length; am++) session.TryClaimDailyAdMilestone(am, out _, out _);
                for (int sd = 0; sd < MasterCatalog.SevenDayTasks.Length; sd++) session.TryClaimSevenDayTask(sd, out _, out _);
                for (int ach = 0; ach < MasterCatalog.Achievements.Length; ach++) session.TryClaimAchievement(ach, out _, out _);
                for (int tr = 0; tr < MasterCatalog.TrophyMilestones.Length; tr++) session.TryClaimTrophyMilestone(tr, out _, out _);

                snaps[day - 1] = new DaySnapshot
                {
                    Day = day,
                    Stage = session.Progress.HighestCampaignStage,
                    Territory = session.Progress.TerritoryTilesUnlocked,
                    Power = session.CurrentPower,
                    Coins = session.Progress.Coins,
                    Wood = session.Progress.Wood,
                    Scrolls = session.Progress.Scrolls,
                    Jade = session.Progress.Jade,
                    AdsTotal = session.Progress.TotalAdsWatched,
                    TicketsSpent = session.Progress.TotalArenaTicketsSpent,
                };
            }
            return snaps;
        }
    }
}
