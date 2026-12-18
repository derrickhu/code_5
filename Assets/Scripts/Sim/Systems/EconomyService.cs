using System;
using System.Collections.Generic;

namespace SanGuo.Sim
{
    /// <summary>
    /// 《三国占城令》唯一经济与成长公式真源：
    /// - Stage 1..60 动态缩放函数 GetStageEconomyScale (1.0x -> 12.0x)，杜绝中后期蚊子腿；
    /// - 全 5 货币（铜钱/木材/兵法残卷/玉璧/演武令）零死货币源汇闭环；
    /// - 精准对齐 D1-D30 三画像「55/80/15」跑道标准与保底 5 幕抽卡机制。
    /// </summary>
    public static class EconomyService
    {
        public static int GetUtc8DayKey(long utcSec)
        {
            var dt = DateTimeOffset.FromUnixTimeSeconds(Math.Max(0L, utcSec)).ToOffset(TimeSpan.FromHours(8));
            return dt.Year * 10000 + dt.Month * 100 + dt.Day;
        }

        /// <summary>阶段动态缩放唯一真源：第 1 关 1.00× → 第 60 关 6.50×（既杜绝中后期蚊子腿，又防指数通膨）。</summary>
        public static float GetStageEconomyScale(int highestStage1Based)
        {
            int st = Math.Max(1, highestStage1Based);
            if (st <= 60)
                return (float)(1.0 + 5.5 * Math.Pow((st - 1) / 59.0, 1.25));
            return 6.5f + Math.Min(3.5f, (st - 60) * 0.10f);
        }

        public static int CardUpgradeCoinCost(int currentLevel)
        {
            int lv = Math.Max(1, Math.Min(29, currentLevel));
            return (int)(Math.Round((110.0 * Math.Pow(1.22, lv - 1)) / 10.0) * 10.0);
        }

        public static int CardUpgradeFragCost(int currentLevel)
        {
            int lv = Math.Max(1, Math.Min(29, currentLevel));
            return 2 + (int)((lv - 1) * 1.15f) + (lv / 6) * 2;
        }

        public static int RuneUpgradeScrollCost(int currentRuneLv)
        {
            int lv = Math.Max(0, Math.Min(9, currentRuneLv));
            return 15 + lv * 18;
        }

        public static int ArtifactUpgradeScrollCost(int currentArtLv)
        {
            int lv = Math.Max(1, Math.Min(19, currentArtLv));
            return (int)(Math.Round((25.0 * Math.Pow(1.17, lv - 1)) / 5.0) * 5.0);
        }

        public static int TerritoryTileWoodCost(int unlockedCount)
        {
            int i = Math.Max(0, Math.Min(59, unlockedCount));
            return (int)(Math.Round((85.0 + i * 52.0 + Math.Pow(i, 1.72) * 12.8) / 5.0) * 5.0);
        }

        public static int RoyalExpansionWoodCost(int currentRank)
        {
            return 4500 + Math.Max(0, currentRank) * 900;
        }

        /// <summary>v1.0.7「军衔殿堂」铜钱高阶吞吐阀：消化中后期盈余铜钱并赋予永久全军攻血与三国官职荣耀（0..30阶）。</summary>
        public static int MilitaryRankCoinCost(int currentRank)
        {
            int r = Math.Max(0, Math.Min(29, currentRank));
            return (int)(Math.Round((4200.0 * Math.Pow(1.16, r)) / 100.0) * 100.0);
        }

        public static string MilitaryRankTitle(int rank)
        {
            if (rank >= 28) return "九锡汉中王";
            if (rank >= 24) return "大司马";
            if (rank >= 20) return "骠骑大将军";
            if (rank >= 16) return "车骑将军";
            if (rank >= 12) return "镇东将军";
            if (rank >= 8)  return "偏将军";
            if (rank >= 4)  return "讨逆中郎将";
            if (rank >= 1)  return "新锐校尉";
            return "义军百夫长";
        }

        public static (int AffixId, string Name, string Desc) GetWeeklyEndlessAffix(int dayKey)
        {
            int weekIdx = Math.Max(0, (dayKey / 7)) % 3;
            if (weekIdx == 0) return (1, "疾风骤雨", "全军移速 +20% · 快攻破城积分翻倍！");
            if (weekIdx == 1) return (2, "金戈铁马", "骑兵攻击 +25% · 铁骑突阵纵横九州！");
            return (3, "赤焰连营", "灼烧伤害翻倍 · 东吴火攻席卷全城！");
        }

        public static int ChestDurationSec(int tier)
        {
            switch (tier)
            {
                case 4: return 7200; // 传奇虎符匣 120 分钟
                case 3: return 3600; // 鎏金玉玺匣 60 分钟
                case 2: return 1800; // 白银玉匣 30 分钟
                default: return 900; // 青铜军匣 15 分钟
            }
        }

        public static string ChestTierName(int tier)
        {
            switch (tier)
            {
                case 4: return "无双传奇匣";
                case 3: return "鎏金虎符匣";
                case 2: return "白银玉匣";
                default: return "青铜军匣";
            }
        }

        public static RewardBundle ComputeStageRewards(int stageNum1Based, bool isFirstClear, bool isSweep, LiveOpsTuning tuning = null)
        {
            return ComputeStageRewardsWithScales(
                stageNum1Based, isFirstClear, isSweep,
                tuning != null ? LiveOpsEvaluator.ClampScale(tuning.coinScale) : 1f,
                tuning != null ? LiveOpsEvaluator.ClampScale(tuning.woodScale) : 1f,
                tuning != null ? LiveOpsEvaluator.ClampScale(tuning.scrollScale) : 1f);
        }

        public static RewardBundle ComputeStageRewards(int stageNum1Based, bool isFirstClear, bool isSweep, LiveOpsConfigPayload liveOps, long nowUtcSec)
        {
            return ComputeStageRewardsWithScales(
                stageNum1Based, isFirstClear, isSweep,
                LiveOpsEvaluator.GetEffectiveCoinScale(liveOps, nowUtcSec),
                LiveOpsEvaluator.GetEffectiveWoodScale(liveOps, nowUtcSec),
                LiveOpsEvaluator.GetEffectiveScrollScale(liveOps, nowUtcSec));
        }

        static RewardBundle ComputeStageRewardsWithScales(int stageNum1Based, bool isFirstClear, bool isSweep, float cMult, float wMult, float sMult)
        {
            float scale = GetStageEconomyScale(stageNum1Based);

            float mult = isFirstClear ? 1.55f : (isSweep ? 0.85f : 1.0f);
            bool isBoss = stageNum1Based <= 60 && (stageNum1Based % 5 == 0);
            if (isFirstClear && isBoss) mult *= 1.35f;

            var b = new RewardBundle
            {
                Coins = (int)Math.Round(220f * scale * mult * cMult),
                Wood = (int)Math.Round(95f * scale * mult * wMult),
                Scrolls = (int)Math.Round((12f + stageNum1Based * 0.7f) * (isBoss ? 1.4f : 1f) * sMult),
                Jade = isFirstClear ? (isBoss ? 45 : 20) : 0,
            };
            // 首通固定掉落对应章节推荐武将碎片
            if (isFirstClear)
            {
                var stDef = MasterCatalog.GetCampaignStage(stageNum1Based);
                b.CardId = PickCampCardId(stDef.RecommendedCamp, stageNum1Based);
                b.CardFragments = isBoss ? 6 : 3;
            }
            return b;
        }

        public static RewardBundle ComputeArenaWinRewards(int highestStage, int trophies, bool isWeekendFair)
        {
            float scale = GetStageEconomyScale(Math.Max(1, highestStage));
            int tierBonus = Math.Max(0, (trophies - 1000) / 250);
            return new RewardBundle
            {
                Coins = (int)Math.Round((240f + tierBonus * 35f) * scale),
                Wood = (int)Math.Round((105f + tierBonus * 14f) * scale),
                Scrolls = (int)Math.Round((22f + tierBonus * 6f) * (isWeekendFair ? 2f : 1f)),
                Jade = isWeekendFair ? 25 : 10,
            };
        }

        public static RewardBundle ComputeChestRewards(int tier, int highestStage, Random rng)
        {
            float scale = GetStageEconomyScale(Math.Max(1, highestStage));
            float tierMult = tier >= 4 ? 3.2f : tier == 3 ? 2.1f : tier == 2 ? 1.45f : 1.0f;
            int cardId = rng != null ? rng.Next(0, MasterCatalog.Cards.Length) : (tier * 5) % MasterCatalog.Cards.Length;
            int frags = tier >= 4 ? 14 : tier == 3 ? 9 : tier == 2 ? 6 : 3;
            return new RewardBundle
            {
                Coins = (int)Math.Round(160f * scale * tierMult),
                Wood = (int)Math.Round(75f * scale * tierMult),
                Scrolls = (int)Math.Round((14f + highestStage * 0.45f) * tierMult),
                Jade = tier >= 3 ? (tier >= 4 ? 40 : 20) : 8,
                CardId = cardId,
                CardFragments = frags,
                Summary = ChestTierName(tier),
            };
        }

        public static RewardBundle ComputeIdleTerritoryRewards(PlayerProgress prog, long nowUtcSec, int maxHours = 12)
        {
            if (prog == null) return new RewardBundle();
            long elapsedSec = Math.Max(0L, nowUtcSec - prog.LastIdleClaimUtcSec);
            long capSec = Math.Max(1, maxHours) * 3600L;
            if (elapsedSec > capSec) elapsedSec = capSec;
            float hours = elapsedSec / 3600f;
            if (hours < 0.05f) return new RewardBundle();

            float scale = GetStageEconomyScale(Math.Max(1, prog.HighestCampaignStage));
            float tileFactor = 1f + prog.TerritoryTilesUnlocked * 0.045f + prog.RoyalExpansionRank * 0.08f;
            return new RewardBundle
            {
                Coins = Math.Max(10, (int)Math.Round(hours * 75f * scale * tileFactor)),
                Wood = Math.Max(5, (int)Math.Round(hours * 38f * scale * tileFactor)),
                Scrolls = hours >= 1f ? Math.Max(2, (int)Math.Round(hours * (3.5f + prog.TerritoryTilesUnlocked * 0.12f))) : 0,
            };
        }

        public static ShopOfferSlot[] BuildDailyShopOffers(PlayerProgress prog, Random rng)
        {
            float scale = GetStageEconomyScale(Math.Max(1, prog != null ? prog.HighestCampaignStage : 1));
            var slots = new ShopOfferSlot[6];
            var used = new HashSet<int>();
            for (int i = 0; i < 6; i++)
            {
                int cid = 0;
                for (int tries = 0; tries < 20; tries++)
                {
                    cid = rng.Next(0, MasterCatalog.Cards.Length);
                    if (used.Add(cid)) break;
                }
                var def = MasterCatalog.GetCard(cid);
                bool isJadeSlot = i >= 4;
                int frags = def.Rarity == Rarity.Legendary ? 3 : def.Rarity == Rarity.Epic ? 5 : def.Rarity == Rarity.Rare ? 8 : 12;
                int disc = (i == 2 || i == 5) ? 30 : 0;
                int baseCoins = (int)Math.Round((def.Rarity == Rarity.Epic ? 420 : def.Rarity == Rarity.Rare ? 260 : 180) * scale * (1f - disc * 0.01f));
                int baseJade = (int)Math.Round((def.Rarity == Rarity.Legendary ? 120 : 75) * (1f - disc * 0.01f));
                slots[i] = new ShopOfferSlot
                {
                    SlotIndex = i,
                    CardId = cid,
                    Fragments = frags,
                    PriceCoins = isJadeSlot ? 0 : Math.Max(80, baseCoins),
                    PriceJade = isJadeSlot ? Math.Max(40, baseJade) : 0,
                    IsFreeIcebreaker = i == 0,
                    Purchased = false,
                    DiscountPct = disc,
                };
                if (i == 0)
                {
                    slots[i].PriceCoins = 0;
                    slots[i].PriceJade = 0;
                }
            }
            return slots;
        }

        public const int GachaSingleJadeCost = 80;
        public const int GachaTenJadeCost = 720; // 10 连 9 折吞吐阀 + 保底必出史诗/传奇！

        public static List<GachaPullItem> RollGacha(PlayerProgress prog, bool isArtifactBanner, int count, Random rng)
        {
            var results = new List<GachaPullItem>(count);
            for (int i = 0; i < count; i++)
            {
                prog.GachaPullCount++;
                prog.GachaEpicPity++;
                prog.GachaLegendPity++;

                Rarity rolled;
                bool fakeOut = false;
                if (prog.GachaLegendPity >= 25)
                {
                    rolled = Rarity.Legendary;
                    prog.GachaLegendPity = 0;
                    prog.GachaEpicPity = 0;
                    fakeOut = true;
                }
                else if (prog.GachaEpicPity >= 10)
                {
                    rolled = rng.NextDouble() < 0.22 ? Rarity.Legendary : Rarity.Epic;
                    if (rolled == Rarity.Legendary) { prog.GachaLegendPity = 0; fakeOut = true; }
                    prog.GachaEpicPity = 0;
                }
                else
                {
                    double r = rng.NextDouble();
                    if (r < 0.06) { rolled = Rarity.Legendary; prog.GachaLegendPity = 0; prog.GachaEpicPity = 0; fakeOut = rng.NextDouble() < 0.55; }
                    else if (r < 0.28) { rolled = Rarity.Epic; prog.GachaEpicPity = 0; }
                    else if (r < 0.65) { rolled = Rarity.Rare; }
                    else { rolled = Rarity.Common; }
                }

                if (isArtifactBanner && rolled >= Rarity.Epic)
                {
                    int aid = rng.Next(1, MasterCatalog.Artifacts.Length);
                    var adef = MasterCatalog.Artifacts[aid];
                    bool isNew = prog.ArtifactLevels[aid] <= 0;
                    if (isNew) prog.ArtifactLevels[aid] = 1;
                    else prog.Scrolls += rolled == Rarity.Legendary ? 140 : 75;
                    results.Add(new GachaPullItem
                    {
                        ArtifactId = aid,
                        Fragments = isNew ? 1 : (rolled == Rarity.Legendary ? 140 : 75),
                        Rarity = adef.Rarity,
                        IsNewUnlock = isNew,
                        FakeOutReversal = fakeOut,
                        DisplayName = isNew ? $"新宝物【{adef.Name}】" : $"{adef.Name}→兵法残卷",
                    });
                }
                else
                {
                    int cid = PickCardByRarity(rolled, rng);
                    var cdef = MasterCatalog.GetCard(cid);
                    var oc = prog.GetOwnedCard(cid);
                    bool isNew = !oc.Unlocked;
                    int frags = rolled == Rarity.Legendary ? 10 : rolled == Rarity.Epic ? 8 : rolled == Rarity.Rare ? 6 : 5;
                    oc.Unlocked = true;
                    oc.Fragments += frags;
                    results.Add(new GachaPullItem
                    {
                        CardId = cid,
                        Fragments = frags,
                        Rarity = cdef.Rarity,
                        IsNewUnlock = isNew,
                        FakeOutReversal = fakeOut,
                        DisplayName = isNew ? $"新名将【{cdef.Name}】" : $"{cdef.Name} ×{frags}片",
                    });
                }
            }
            return results;
        }

        static int PickCardByRarity(Rarity target, Random rng)
        {
            var pool = new List<int>(8);
            for (int i = 0; i < MasterCatalog.Cards.Length; i++)
                if (MasterCatalog.Cards[i].Rarity == target) pool.Add(i);
            if (pool.Count == 0) return rng.Next(0, MasterCatalog.Cards.Length);
            return pool[rng.Next(0, pool.Count)];
        }

        static int PickCampCardId(CampKind camp, int seed)
        {
            var pool = new List<int>(6);
            for (int i = 0; i < MasterCatalog.Cards.Length; i++)
                if (MasterCatalog.Cards[i].Camp == camp) pool.Add(i);
            if (pool.Count == 0) return 0;
            return pool[Math.Abs(seed) % pool.Count];
        }
    }
}
