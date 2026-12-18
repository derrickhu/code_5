using System;

namespace SanGuo.Sim
{
    public sealed class SeasonPassTierDef
    {
        public readonly int Tier; // 1..10
        public readonly int RequiredExp;
        public readonly string FreeDesc;
        public readonly string AdvDesc;
        public readonly RewardBundle FreeReward;
        public readonly RewardBundle AdvReward;

        public SeasonPassTierDef(int tier, int reqExp, string freeDesc, RewardBundle freeReward, string advDesc, RewardBundle advReward)
        {
            Tier = tier;
            RequiredExp = reqExp;
            FreeDesc = freeDesc;
            FreeReward = freeReward;
            AdvDesc = advDesc;
            AdvReward = advReward;
        }
    }

    /// <summary>
    /// 《三国占城令》长线运营核心：14 日循环纯 IAA 赛季演武战令（S1 赤壁烽火起）+ 可插拔战力贡献器 + 远程数值热覆写层。
    /// - 100% 遵循纯 IAA 合规：进阶轨通过单次激励观礼激活，零违规内购；
    /// - 赛季切换仅改 CloudBase liveops.season.seasonId，客户端自动无损切季并刷新 10 档奖励；
    /// - 赛季战令荣誉光环通过 IStatContributor 注入 StatAggregator，践行零耦合可扩展工程架构。
    /// </summary>
    public static class SeasonPassService
    {
        public const int MaxTiers = 10;
        public const int DefaultExpPerTier = 100;

        static readonly SeasonPassStatContributor SharedContributor = new SeasonPassStatContributor();

        public static readonly SeasonPassTierDef[] Tiers = BuildTiers();

        public static void EnsureStatContributorRegistered()
        {
            StatAggregator.RegisterCustomContributor(SharedContributor);
        }

        public static int GetExpPerTier(LiveOpsConfigPayload cfg)
        {
            int v = cfg != null && cfg.season != null ? cfg.season.expPerTier : DefaultExpPerTier;
            return Math.Max(40, Math.Min(500, v));
        }

        public static string GetActiveSeasonId(LiveOpsConfigPayload cfg)
        {
            string sid = cfg != null && cfg.season != null ? cfg.season.seasonId : "";
            return string.IsNullOrEmpty(sid) ? "S1_CHIBI_2026" : sid;
        }

        public static string GetActiveSeasonTitle(LiveOpsConfigPayload cfg)
        {
            string title = cfg != null && cfg.season != null ? cfg.season.title : "";
            return string.IsNullOrEmpty(title) ? "S1 · 赤壁烽火" : title;
        }

        public static int EvaluateReachedTier(int exp, LiveOpsConfigPayload cfg = null)
        {
            int per = GetExpPerTier(cfg);
            if (exp <= 0) return 0;
            return Math.Min(MaxTiers, exp / per);
        }

        public static bool HasAnyClaimable(PlayerProgress p, LiveOpsConfigPayload cfg = null)
        {
            if (p == null) return false;
            int reached = EvaluateReachedTier(p.SeasonPassExp, cfg);
            for (int t = 1; t <= reached; t++)
            {
                int bit = 1 << (t - 1);
                if ((p.SeasonPassFreeMask & bit) == 0) return true;
                if (p.SeasonPassAdvUnlocked && (p.SeasonPassAdvMask & bit) == 0) return true;
            }
            return false;
        }

        public static bool EnsureSeasonSynced(PlayerProgress p, LiveOpsConfigPayload cfg)
        {
            if (p == null) return false;
            string activeId = GetActiveSeasonId(cfg);
            if (string.IsNullOrEmpty(p.SeasonId))
            {
                p.SeasonId = activeId;
                return false;
            }
            if (!string.Equals(p.SeasonId, activeId, StringComparison.Ordinal))
            {
                p.SeasonId = activeId;
                p.SeasonPassExp = 0;
                p.SeasonPassFreeMask = 0;
                p.SeasonPassAdvUnlocked = false;
                p.SeasonPassAdvMask = 0;
                return true;
            }
            return false;
        }

        static SeasonPassTierDef[] BuildTiers()
        {
            return new[]
            {
                new SeasonPassTierDef(1, 100, "铜钱×500", new RewardBundle { Coins = 500, Summary = "战令1阶免费礼" },
                    "玉璧×60 · 残卷×20", new RewardBundle { Jade = 60, Scrolls = 20, Summary = "战令1阶赤壁进阶礼" }),
                new SeasonPassTierDef(2, 200, "木材×280", new RewardBundle { Wood = 280, Summary = "战令2阶免费礼" },
                    "铜钱×900 · 演武令×2", new RewardBundle { Coins = 900, ArenaTickets = 2, Summary = "战令2阶赤壁进阶礼" }),
                new SeasonPassTierDef(3, 300, "残卷×35", new RewardBundle { Scrolls = 35, Summary = "战令3阶免费礼" },
                    "周瑜碎片×6 · 玉璧×80", new RewardBundle { CardId = 15, CardFragments = 6, Jade = 80, Summary = "战令3阶赤壁进阶礼" }),
                new SeasonPassTierDef(4, 400, "玉璧×70", new RewardBundle { Jade = 70, Summary = "战令4阶免费礼" },
                    "木材×520 · 残卷×40", new RewardBundle { Wood = 520, Scrolls = 40, Summary = "战令4阶赤壁进阶礼" }),
                new SeasonPassTierDef(5, 500, "关羽碎片×6", new RewardBundle { CardId = 4, CardFragments = 6, Summary = "战令5阶免费礼" },
                    "玉璧×120 · 周瑜碎片×10", new RewardBundle { Jade = 120, CardId = 15, CardFragments = 10, Summary = "战令5阶赤壁进阶礼" }),
                new SeasonPassTierDef(6, 600, "铜钱×1200", new RewardBundle { Coins = 1200, Summary = "战令6阶免费礼" },
                    "残卷×65 · 演武令×3", new RewardBundle { Scrolls = 65, ArenaTickets = 3, Summary = "战令6阶赤壁进阶礼" }),
                new SeasonPassTierDef(7, 700, "木材×650", new RewardBundle { Wood = 650, Summary = "战令7阶免费礼" },
                    "赵云碎片×8 · 玉璧×140", new RewardBundle { CardId = 5, CardFragments = 8, Jade = 140, Summary = "战令7阶赤壁进阶礼" }),
                new SeasonPassTierDef(8, 800, "残卷×75", new RewardBundle { Scrolls = 75, Summary = "战令8阶免费礼" },
                    "铜钱×2200 · 木材×850", new RewardBundle { Coins = 2200, Wood = 850, Summary = "战令8阶赤壁进阶礼" }),
                new SeasonPassTierDef(9, 900, "玉璧×120", new RewardBundle { Jade = 120, Summary = "战令9阶免费礼" },
                    "司马懿碎片×10 · 残卷×90", new RewardBundle { CardId = 10, CardFragments = 10, Scrolls = 90, Summary = "战令9阶赤壁进阶礼" }),
                new SeasonPassTierDef(10, 1000, "周瑜碎片×12 · 玉璧×180", new RewardBundle { CardId = 15, CardFragments = 12, Jade = 180, Summary = "战令满阶免费大奖" },
                    "吕布碎片×16 · 玉璧×320", new RewardBundle { CardId = 23, CardFragments = 16, Jade = 320, Summary = "战令满阶赤壁至尊礼" }),
            };
        }
    }

    /// <summary>模块化可扩展战力贡献器示例：将赛季战令勋章无缝注入 StatAggregator（每阶 +0.5% 全局攻血，最高 +5%）。</summary>
    public sealed class SeasonPassStatContributor : IStatContributor
    {
        public string Id => "season_pass_honor";

        public void Contribute(PlayerProgress prog, ref StatBuildContext ctx, PowerBreakdown breakdown)
        {
            if (prog == null || prog.SeasonPassExp <= 0) return;
            int tier = SeasonPassService.EvaluateReachedTier(prog.SeasonPassExp);
            if (tier <= 0) return;
            float pct = tier * 0.005f;
            ctx.GlobalAtkMult += pct;
            ctx.GlobalHpMult += pct;
            ctx.CustomPower += tier * 35;
        }
    }

    /// <summary>
    /// 数据驱动内容覆写层：允许 CloudBase LiveOps 在不发新客户端包的情况下，
    /// 60 秒内安全热调单卡攻血/出兵间隔与终局破城系数（严格边界 Clamp 防止手误崩盘）。
    /// </summary>
    public static class ContentCatalogOverlay
    {
        public static void ResolveCardMultipliers(LiveOpsConfigPayload cfg, int cardId, out float atkMult, out float hpMult, out float spawnMult)
        {
            atkMult = 1f;
            hpMult = 1f;
            spawnMult = 1f;
            if (cfg == null || cfg.killSwitch || cfg.balanceOverrides == null || cfg.balanceOverrides.cardOverrides == null)
                return;
            var arr = cfg.balanceOverrides.cardOverrides;
            for (int i = 0; i < arr.Length; i++)
            {
                var o = arr[i];
                if (o != null && o.cardId == cardId)
                {
                    atkMult = LiveOpsEvaluator.ClampRange(o.atkMult, 0.7f, 1.5f, 1f);
                    hpMult = LiveOpsEvaluator.ClampRange(o.hpMult, 0.7f, 1.5f, 1f);
                    spawnMult = LiveOpsEvaluator.ClampRange(o.spawnIntervalMult, 0.75f, 1.4f, 1f);
                    return;
                }
            }
        }

        public static float ResolveFeverSiegeMultiplier(LiveOpsConfigPayload cfg)
        {
            if (cfg == null || cfg.killSwitch || cfg.balanceOverrides == null) return 1.9f;
            return LiveOpsEvaluator.ClampRange(cfg.balanceOverrides.feverSiegeMult, 1.2f, 2.5f, 1.9f);
        }
    }
}
