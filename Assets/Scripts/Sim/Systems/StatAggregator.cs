using System;
using System.Collections.Generic;

namespace SanGuo.Sim
{
    public struct StatBuildContext
    {
        public float GlobalAtkMult;
        public float GlobalHpMult;
        public float GlobalBuildingHpMult;
        public float GlobalMoveSpdMult;
        public float GlobalRageGainMult;
        public int TerritoryGoldBonus;
        public int GranaryExtraPayout;
        public int CustomPower;
    }

    public interface IStatContributor
    {
        string Id { get; }
        void Contribute(PlayerProgress prog, ref StatBuildContext ctx, PowerBreakdown breakdown);
    }

    /// <summary>
    /// 《三国占城令》唯一属性与战力真源（Zero-GC 可插拔 IStatContributor 管线）：
    /// - UI 6 维卡详预览、大厅战力、BattleSim 实际数值全部读取同一静态函数，100% 零公式漂移；
    /// - 支持 RegisterCustomContributor 1 行代码接入第 N 套新养成系统；
    /// - 内置公平演武场双曲正切战力封印公式（彻底根治《占城大师》1.5 万打 4 千虐泉痛点）。
    /// </summary>
    public static class StatAggregator
    {
        static readonly List<IStatContributor> _customContributors = new List<IStatContributor>();

        public static void RegisterCustomContributor(IStatContributor contributor)
        {
            if (contributor == null) return;
            for (int i = 0; i < _customContributors.Count; i++)
                if (_customContributors[i].Id == contributor.Id) return;
            _customContributors.Add(contributor);
        }

        public static void ClearCustomContributorsForTest() => _customContributors.Clear();

        public static SynergyState EvaluateSynergy(PlayerProgress prog)
        {
            var s = new SynergyState();
            if (prog == null) return s;
            var deck = prog.ActiveDeck;
            if (deck == null || deck.CardIds == null) return s;
            for (int i = 0; i < deck.CardIds.Length; i++)
            {
                var def = MasterCatalog.GetCard(deck.CardIds[i]);
                switch (def.Camp)
                {
                    case CampKind.Shu: s.ShuCount++; break;
                    case CampKind.Wei: s.WeiCount++; break;
                    case CampKind.Wu:  s.WuCount++;  break;
                    case CampKind.Qun: s.QunCount++; break;
                }
                if (def.UnitClass == UnitClassKind.Melee) s.MeleeCount++;
                else if (def.UnitClass == UnitClassKind.Ranged) s.RangedCount++;
            }
            return s;
        }

        public static StatBuildContext BuildContext(PlayerProgress prog, out PowerBreakdown breakdown)
        {
            breakdown = new PowerBreakdown { BasePower = 1200 };
            var ctx = new StatBuildContext
            {
                GlobalAtkMult = 1f,
                GlobalHpMult = 1f,
                GlobalBuildingHpMult = 1f,
                GlobalMoveSpdMult = 1f,
                GlobalRageGainMult = 1f,
                TerritoryGoldBonus = 0,
                GranaryExtraPayout = 0,
            };
            if (prog == null) return ctx;
            prog.EnsureV10Integrity();

            // 1. 卡牌与符文贡献
            for (int i = 0; i < prog.OwnedCards.Length; i++)
            {
                var oc = prog.OwnedCards[i];
                if (!oc.Unlocked) continue;
                var def = MasterCatalog.GetCard(i);
                int rarityBonus = def.Rarity == Rarity.Legendary ? 140 : def.Rarity == Rarity.Epic ? 80 : def.Rarity == Rarity.Rare ? 40 : 15;
                breakdown.CardPower += rarityBonus + Math.Max(0, oc.Level - 1) * 75;
                for (int r = 0; r < 4; r++)
                    breakdown.RunePower += oc.RuneLevels[r] * 35;
            }

            // 2. 60 格九州领地光环贡献
            int tiles = Math.Max(0, Math.Min(60, prog.TerritoryTilesUnlocked));
            float atkAdd = 0f, hpAdd = 0f;
            int goldVeins = 0;
            for (int i = 0; i < tiles; i++)
            {
                var t = MasterCatalog.TerritoryTiles[i];
                switch (t.Kind)
                {
                    case TerritoryTileKind.GoldVein:
                        goldVeins++;
                        atkAdd += 0.005f;
                        hpAdd += 0.005f;
                        break;
                    case TerritoryTileKind.RunePavilion:
                        atkAdd += 0.018f;
                        break;
                    case TerritoryTileKind.Watchtower:
                        hpAdd += 0.018f;
                        ctx.GlobalBuildingHpMult += 0.012f;
                        break;
                    case TerritoryTileKind.MysteryVault:
                        atkAdd += 0.015f;
                        hpAdd += 0.015f;
                        break;
                }
            }
            ctx.GlobalAtkMult += atkAdd;
            ctx.GlobalHpMult += hpAdd;
            ctx.TerritoryGoldBonus = goldVeins * 2;
            ctx.GranaryExtraPayout = (prog.GetOwnedCard(11).Level - 1) / 2 + goldVeins / 2;
            breakdown.TerritoryPower = tiles * 65;

            // 3. 6 件宝物全局光环（全部已解锁宝物全局叠加！）
            for (int i = 0; i < prog.ArtifactLevels.Length; i++)
            {
                int lv = prog.ArtifactLevels[i];
                if (lv <= 0) continue;
                var art = MasterCatalog.Artifacts[i];
                float bonus = lv * art.AuraPerLevelPct * 0.01f;
                switch (art.Id)
                {
                    case ArtifactId.ChibiFireship:    ctx.GlobalAtkMult += bonus; break;
                    case ArtifactId.QingnangWood:     ctx.GlobalHpMult += bonus; break;
                    case ArtifactId.QimenTeleport:    ctx.GlobalMoveSpdMult += bonus; break;
                    case ArtifactId.CharmScheme:      ctx.GlobalRageGainMult += bonus; break;
                    case ArtifactId.ZhugeThunderDrum: ctx.GlobalBuildingHpMult += bonus; break;
                    case ArtifactId.ImperialSeal:     ctx.GlobalAtkMult += bonus; ctx.GlobalHpMult += bonus; break;
                }
                breakdown.ArtifactPower += 180 + Math.Max(0, lv - 1) * 120;
            }

            // 4. 王城扩建（木材吞吐阀）+ 军衔殿堂（铜钱高阶吞吐阀）全局光环
            if (prog.RoyalExpansionRank > 0)
            {
                float royalPct = Math.Min(0.60f, prog.RoyalExpansionRank * 0.02f);
                ctx.GlobalAtkMult += royalPct;
                ctx.GlobalHpMult += royalPct;
                breakdown.RoyalPower += prog.RoyalExpansionRank * 160;
            }
            if (prog.MilitaryRank > 0)
            {
                int mr = Math.Min(30, prog.MilitaryRank);
                float rankPct = mr * 0.015f;
                ctx.GlobalAtkMult += rankPct;
                ctx.GlobalHpMult += rankPct;
                breakdown.RoyalPower += mr * 220;
            }

            // 5. 阵营×职业羁绊战力评分
            var syn = EvaluateSynergy(prog);
            int synTiers = syn.ShuTier + syn.WeiTier + syn.WuTier + syn.QunTier + syn.MeleeTier + syn.RangedTier;
            breakdown.SynergyPower = synTiers * 150;

            // 6. 可插拔自定义贡献者
            for (int i = 0; i < _customContributors.Count; i++)
                _customContributors[i].Contribute(prog, ref ctx, breakdown);
            breakdown.CustomPower = ctx.CustomPower;

            return ctx;
        }

        public static PowerBreakdown EvaluatePowerBreakdown(PlayerProgress prog)
        {
            BuildContext(prog, out var b);
            return b;
        }

        public static int EvaluatePower(PlayerProgress prog) => EvaluatePowerBreakdown(prog).TotalPower;

        public static float GetTerritoryAtkMult(PlayerProgress prog)
        {
            var ctx = BuildContext(prog, out _);
            return ctx.GlobalAtkMult;
        }

        public static float GetTerritoryHpMult(PlayerProgress prog)
        {
            var ctx = BuildContext(prog, out _);
            return ctx.GlobalHpMult;
        }

        public static int GetTerritoryGoldBonus(PlayerProgress prog)
        {
            var ctx = BuildContext(prog, out _);
            return ctx.TerritoryGoldBonus;
        }

        public static float CardLevelStatMult(int cardLevel) => 1f + Math.Max(0, Math.Min(30, cardLevel) - 1) * 0.045f;

        /// <summary>获取单卡某符文效果实时总加成（唯一真源，UI 与 BattleSim 共用）。</summary>
        public static float GetCardRuneValue(PlayerProgress prog, int cardId, RuneEffectKind effect)
        {
            if (prog == null) return 0f;
            var def = MasterCatalog.GetCard(cardId);
            var oc = prog.GetOwnedCard(cardId);
            float total = 0f;
            for (int i = 0; i < def.Runes.Length && i < 4; i++)
            {
                if (def.Runes[i].Effect == effect && oc.Level >= def.Runes[i].UnlockCardLevel && oc.RuneLevels[i] > 0)
                    total += def.Runes[i].ValueAt(oc.RuneLevels[i]);
            }
            return total;
        }

        /// <summary>计算单卡实时 6 维（含预览升级增量，保证 UI 展示 100% 真实无漂移）。</summary>
        public static void EvaluateCardSixDim(
            PlayerProgress prog, int cardId, int levelOffset,
            out float bldHp, out float spawnSec, out float atk, out float unitHp, out float moveSpd, out float range)
        {
            var def = MasterCatalog.GetCard(cardId);
            var oc = prog.GetOwnedCard(cardId);
            int lv = Math.Max(1, Math.Min(30, oc.Level + levelOffset));
            float lvMult = CardLevelStatMult(lv);
            var ctx = BuildContext(prog, out _);

            float rHp = GetCardRuneValue(prog, cardId, RuneEffectKind.HpPct);
            float rAtk = GetCardRuneValue(prog, cardId, RuneEffectKind.AtkPct);
            float rBld = GetCardRuneValue(prog, cardId, RuneEffectKind.BuildingHpPct);
            float rSpd = GetCardRuneValue(prog, cardId, RuneEffectKind.MoveSpdPct);
            float rRng = GetCardRuneValue(prog, cardId, RuneEffectKind.RangeBonus);

            bldHp = def.BuildingHp * lvMult * (ctx.GlobalBuildingHpMult + rBld);
            spawnSec = def.SpawnInterval;
            atk = def.BaseAtk * lvMult * (ctx.GlobalAtkMult + rAtk);
            unitHp = def.BaseUnitHp * lvMult * (ctx.GlobalHpMult + rHp);
            moveSpd = def.MoveSpeed * (ctx.GlobalMoveSpdMult + rSpd);
            range = def.Range + rRng;
        }

        /// <summary>
        /// 公平镜像演武场战力封印压缩公式：
        /// RealStatMult = 1 + 0.25 * tanh((selfPower - oppPower) / 3500)
        /// 既保证养成有清晰正反馈（+3.5% ~ +25%），又彻底消灭 1.5 万战力碾压 4 千战力虐泉痛点！
        /// </summary>
        public static float FairArenaStatMultiplier(int selfPower, int oppPower)
        {
            double diff = selfPower - oppPower;
            double adv = 0.25 * Math.Tanh(diff / 3500.0);
            return (float)(1.0 + adv);
        }
    }
}
