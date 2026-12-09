using System;
using System.Collections.Generic;

namespace SanGuo.Sim
{
    public enum Faction { None = 0, Player = 1, Enemy = 2 }
    public enum TileKind { Water = 0, Land = 1, Bridge = 2 }
    public enum Rarity { Common = 0, Rare = 1, Epic = 2, Legendary = 3 }

    public enum SlotOfferKind
    {
        None = 0,
        Mystery25 = 1,
        Granary50 = 2,
        Tower50 = 3,
        Barracks50 = 4,
        Barracks100 = 5,
        Barracks250 = 6,
    }

    public enum BuildingKind
    {
        None = 0,
        Granary = 1,
        Tower = 2,
        Barracks = 3,
        Citadel = 4,
    }

    public enum UnitKind
    {
        ShuSpear = 0,
        ShuArcher = 1,
        ShuGuanYu = 2,
        ShuZhaoYun = 3,
        WeiSword = 4,
        WeiArcher = 5,
        WeiCavalry = 6,
        WeiBoss = 7,
    }

    public enum StratagemId
    {
        DoubleSpawn = 0,
        GoldWindfall = 1,
        DropGuanYu = 2,
        FireOilStrike = 3,
        IronWalls = 4,
        InstantUltimate = 5,
    }

    /// <summary>联机 PvP 确定性帧指令（同时用于双人实时房间同步与云端 Ghost 镜像回放）。</summary>
    [Serializable]
    public sealed class PvpNetAction
    {
        public int seq;
        public int tick;
        public string kind = ""; // "build" | "merge" | "stratagem" | "ultimate"
        public int q;
        public int r;
        public int q2;
        public int r2;
        public int idx;
    }

    [Serializable]
    public sealed class PvpOpponentInfo
    {
        public string uid = "ladder_caoren";
        public string nickName = "征南曹仁";
        public int trophies = 1020;
        public string rankName = "白银校尉";
        public int power = 1480;
        public bool isLivePeer;
        public bool isGhost;
    }

    public sealed class UnitDef
    {
        public readonly UnitKind Kind;
        public readonly Faction Faction;
        public readonly Rarity Rarity;
        public readonly string Name;
        public readonly string FactionTag;
        public readonly bool IsRanged;
        public readonly float MaxHp;
        public readonly float Attack;
        public readonly float AttackCooldown;
        public readonly float AttackRange;
        public readonly float MoveSpeed;
        public readonly float SpawnInterval;
        public readonly float BuildingHp;
        public readonly string SpriteKey;

        public UnitDef(UnitKind kind, Faction faction, Rarity rarity, string name, string factionTag,
            bool isRanged, float maxHp, float attack, float atkCd, float range, float speed,
            float spawnInterval, float bldHp, string spriteKey)
        {
            Kind = kind;
            Faction = faction;
            Rarity = rarity;
            Name = name;
            FactionTag = factionTag;
            IsRanged = isRanged;
            MaxHp = maxHp;
            Attack = attack;
            AttackCooldown = atkCd;
            AttackRange = range;
            MoveSpeed = speed;
            SpawnInterval = spawnInterval;
            BuildingHp = bldHp;
            SpriteKey = spriteKey;
        }
    }

    public sealed class StratagemDef
    {
        public readonly StratagemId Id;
        public readonly string Title;
        public readonly string Tag;
        public readonly string Desc;
        public readonly bool IsGolden;

        public StratagemDef(StratagemId id, string title, string tag, string desc, bool isGolden)
        {
            Id = id;
            Title = title;
            Tag = tag;
            Desc = desc;
            IsGolden = isGolden;
        }
    }

    public sealed class StageDef
    {
        public readonly int Index;
        public readonly string Code;
        public readonly string Title;
        public readonly string Subtitle;
        public readonly float MatchDurationSec;
        public readonly int StartGold;
        public readonly float EnemyDecisionInterval;
        public readonly float EnemyStatMult;
        public readonly int RewardWood;
        public readonly int RewardCoins;
        public readonly int MapVariant; // 0=赤壁双桥, 1=虎牢单关, 2=官渡三路

        public StageDef(int index, string code, string title, string subtitle, float duration,
            int startGold, float aiInterval, float enemyStatMult, int rewardWood, int rewardCoins, int mapVariant)
        {
            Index = index;
            Code = code;
            Title = title;
            Subtitle = subtitle;
            MatchDurationSec = duration;
            StartGold = startGold;
            EnemyDecisionInterval = aiInterval;
            EnemyStatMult = enemyStatMult;
            RewardWood = rewardWood;
            RewardCoins = rewardCoins;
            MapVariant = mapVariant;
        }
    }

    public sealed class DeckCardDef
    {
        public readonly int Idx;
        public readonly string Name;
        public readonly string RoleTag;
        public readonly Rarity Rarity;
        public readonly string SpriteKey;
        public readonly UnitKind UnitKind;
        public readonly bool IsGranary;
        public readonly bool IsTower;
        public readonly string Desc;

        public DeckCardDef(int idx, string name, string roleTag, Rarity rarity, string spriteKey,
            UnitKind unitKind, bool isGranary, bool isTower, string desc)
        {
            Idx = idx;
            Name = name;
            RoleTag = roleTag;
            Rarity = rarity;
            SpriteKey = spriteKey;
            UnitKind = unitKind;
            IsGranary = isGranary;
            IsTower = isTower;
            Desc = desc;
        }
    }

    [Serializable]
    public sealed partial class PlayerProgress
    {
        public int SchemaVersion = 4;
        public string NickName = "蜀汉主公";
        public int Trophies = 1000;
        public int UnlockedStage = 2; // 联机体验版默认 3 张特色沙盘均可匹配/选图体验
        public int Wood = 160;
        public int Coins = 360;
        public int TerritoryTilesUnlocked = 0;
        public int MatchesWon = 0;
        public int MatchesPlayed = 0;
        public bool TutorialDone = false;
        public bool BgmMuted = false;
        public bool SfxMuted = false;
        public bool HapticEnabled = true;

        // v0.4.0 牌库 6 核心卡等级（0:枪兵 1:连弩 2:关羽 3:赵云 4:粮仓 5:连弩塔，Lv.1..10）
        public int[] CardLevels = { 1, 1, 1, 1, 1, 1 };
        // v0.4.0 3 槽战利品军匣（0=空槽, 1=青铜军匣, 2=白银玉匣, 3=鎏金虎符匣）
        public int[] ChestSlots = { 1, 0, 0 };

        public void EnsureInitialized()
        {
            if (CardLevels == null || CardLevels.Length < 6)
            {
                var old = CardLevels;
                CardLevels = new[] { 1, 1, 1, 1, 1, 1 };
                if (old != null)
                    for (int i = 0; i < Math.Min(old.Length, 6); i++)
                        CardLevels[i] = Math.Max(1, old[i]);
            }
            if (ChestSlots == null || ChestSlots.Length < 3)
            {
                var old = ChestSlots;
                ChestSlots = new[] { 1, 0, 0 };
                if (old != null)
                    for (int i = 0; i < Math.Min(old.Length, 3); i++)
                        ChestSlots[i] = Math.Max(0, old[i]);
            }
        }

        public int GetCardLevel(int cardIdx)
        {
            EnsureInitialized();
            if (cardIdx < 0 || cardIdx >= CardLevels.Length) return 1;
            return Math.Max(1, Math.Min(10, CardLevels[cardIdx]));
        }

        public int GetCardUpgradeCost(int cardIdx)
        {
            int lv = GetCardLevel(cardIdx);
            return 80 + (lv - 1) * 90;
        }

        public bool CanUpgradeCard(int cardIdx)
        {
            int lv = GetCardLevel(cardIdx);
            return lv < 10 && Coins >= GetCardUpgradeCost(cardIdx);
        }

        public bool CanUpgradeAnyCard()
        {
            EnsureInitialized();
            for (int i = 0; i < 6; i++)
                if (CanUpgradeCard(i)) return true;
            return false;
        }

        public bool TryUpgradeCard(int cardIdx)
        {
            EnsureInitialized();
            if (!CanUpgradeCard(cardIdx)) return false;
            Coins -= GetCardUpgradeCost(cardIdx);
            CardLevels[cardIdx] = Math.Min(10, CardLevels[cardIdx] + 1);
            // 同步至 v10 24卡体系确保 StatAggregator 战力单源一致
            if (OwnedCards != null && OwnedCards.Length >= 17)
            {
                int[] mapIds = { 0, 2, 4, 5, 11, 16 };
                if (cardIdx >= 0 && cardIdx < mapIds.Length)
                {
                    var oc = OwnedCards[mapIds[cardIdx]];
                    oc.Unlocked = true;
                    oc.Level = Math.Max(oc.Level, CardLevels[cardIdx]);
                }
            }
            return true;
        }

        public float GetUnitLevelMult(UnitKind kind)
        {
            int idx = kind == UnitKind.ShuSpear ? 0
                    : kind == UnitKind.ShuArcher ? 1
                    : kind == UnitKind.ShuGuanYu ? 2
                    : kind == UnitKind.ShuZhaoYun ? 3 : -1;
            if (idx < 0) return 1f;
            return 1f + (GetCardLevel(idx) - 1) * 0.05f;
        }

        public int GetGranaryBonusPayout() => (GetCardLevel(4) - 1) / 2 + TerritoryTilesUnlocked / 3;
        public float GetTowerLevelMult() => 1f + (GetCardLevel(5) - 1) * 0.06f;

        public bool AwardVictoryChest(int stageIdx)
        {
            EnsureInitialized();
            for (int i = 0; i < ChestSlots.Length; i++)
            {
                if (ChestSlots[i] == 0)
                {
                    ChestSlots[i] = stageIdx >= 2 ? 3 : (stageIdx == 1 ? 2 : 1);
                    return true;
                }
            }
            return false;
        }

        public bool TryOpenChest(int slotIdx, out int coinsGain, out int woodGain, out string chestName)
        {
            EnsureInitialized();
            coinsGain = 0; woodGain = 0; chestName = "";
            if (slotIdx < 0 || slotIdx >= ChestSlots.Length) return false;
            int tier = ChestSlots[slotIdx];
            if (tier <= 0) return false;
            ChestSlots[slotIdx] = 0;
            if (tier >= 3)      { coinsGain = 260; woodGain = 120; chestName = "鎏金虎符匣"; }
            else if (tier == 2) { coinsGain = 175; woodGain = 85;  chestName = "白银玉匣"; }
            else                { coinsGain = 120; woodGain = 55;  chestName = "青铜军匣"; }
            Coins += coinsGain;
            Wood += woodGain;
            return true;
        }

        public string RankName => MasterCatalog.RankNameForV10(Trophies);
        public int Power => StatAggregator.EvaluatePower(this);

        // 九州领地六边形加点永久局内微幅光环（走 StatAggregator 唯一真源）
        public float TerritoryAtkMultiplier => StatAggregator.GetTerritoryAtkMult(this);
        public float TerritoryHpMultiplier => StatAggregator.GetTerritoryHpMult(this);
        public int TerritoryGoldBonus => StatAggregator.GetTerritoryGoldBonus(this);
        public int NextTerritoryWoodCost => EconomyService.TerritoryTileWoodCost(TerritoryTilesUnlocked);

        public bool TryUnlockTerritoryTile()
        {
            int cost = NextTerritoryWoodCost;
            if (Wood < cost || TerritoryTilesUnlocked >= 60) return false;
            Wood -= cost;
            TerritoryTilesUnlocked++;
            return true;
        }
    }

    public static class GameDefs
    {
        // 1:1 复刻《占城大师》金币成长曲线常量（视频逐帧实测标定）：
        // 基础被动 1.5 金/秒 + 每座粮仓 5.0 秒产出 12 金（+2.4 金/秒），
        // 令玩家从开局 3.9/秒 滚雪球至中后期 16+/秒，前期 10~13s/点击充满决策重量感！
        public const float BasePassiveGoldPerSec = 1.5f;
        public const float GranaryCycleSec = 5.0f;
        public const int GranaryBasePayout = 12;

        public static string RankNameFor(int trophies)
        {
            if (trophies >= 2200) return "无双王者";
            if (trophies >= 1700) return "钻石都护";
            if (trophies >= 1350) return "铂金大将";
            if (trophies >= 1120) return "黄金都督";
            if (trophies >= 980)  return "白银校尉";
            return "青铜军侯";
        }

        public static readonly StageDef[] Stages =
        {
            // v0.7.0 公平竞技数值（无 2:00 偷加倍兵，对称大招翻 3 格 + Arena1 1.18 令中等策略玩家胜率稳居 4~7/8 精彩拉锯！）
            new StageDef(0, "竞技场一", "中原逐鹿", "广袤平川 · 正面会战", 180f, 75, 3.60f, 1.21f, 95, 220, 0),
            new StageDef(1, "竞技场二", "长坂双丘", "宽谷绞杀 · 阵地突围", 180f, 75, 3.40f, 1.23f, 135, 320, 1),
            new StageDef(2, "竞技场三", "赤壁浅滩", "东湾合围 · 决胜中洲", 180f, 75, 3.25f, 1.25f, 180, 450, 2),
        };

        // 1:1 对标《占城大师》紧凑出兵节奏（骨弓手4s/哥布林7s → 我方 5.8~10.8s 澎湃军团对冲，前期到后期全场 15~45 士兵密集交锋！）
        public static readonly Dictionary<UnitKind, UnitDef> Units = new Dictionary<UnitKind, UnitDef>
        {
            // 玩家蜀汉阵营
            { UnitKind.ShuSpear,   new UnitDef(UnitKind.ShuSpear,   Faction.Player, Rarity.Common,    "蜀汉枪兵", "蜀·近战", false, 215f, 16f, 1.15f, 0.85f, 1.16f,  5.8f, 1480f, "unit_shu_spear") },
            { UnitKind.ShuArcher,  new UnitDef(UnitKind.ShuArcher,  Faction.Player, Rarity.Rare,      "诸葛连弩", "蜀·远程", true,  162f, 20f, 1.05f, 2.75f, 1.10f,  6.6f, 1360f, "unit_shu_archer") },
            { UnitKind.ShuGuanYu,  new UnitDef(UnitKind.ShuGuanYu,  Faction.Player, Rarity.Epic,      "武圣关羽", "蜀·近战", false, 470f, 38f, 1.18f, 1.02f, 1.26f,  9.2f, 1920f, "unit_shu_guanyu") },
            { UnitKind.ShuZhaoYun, new UnitDef(UnitKind.ShuZhaoYun, Faction.Player, Rarity.Legendary, "常山赵云", "蜀·近战", false, 610f, 52f, 1.02f, 1.08f, 1.40f, 10.8f, 2320f, "unit_shu_zhaoyun") },

            // 敌方曹魏/群雄阵营（公平对称 PvP 数值，绝无偏心碾压）
            { UnitKind.WeiSword,   new UnitDef(UnitKind.WeiSword,   Faction.Enemy,  Rarity.Common,    "黑铁刀盾", "魏·近战", false, 215f, 16f, 1.15f, 0.85f, 1.16f,  5.8f, 1480f, "unit_wei_soldier") },
            { UnitKind.WeiArcher,  new UnitDef(UnitKind.WeiArcher,  Faction.Enemy,  Rarity.Rare,      "赤翎弓手", "魏·远程", true,  162f, 20f, 1.05f, 2.75f, 1.10f,  6.6f, 1360f, "unit_wei_archer") },
            { UnitKind.WeiCavalry, new UnitDef(UnitKind.WeiCavalry, Faction.Enemy,  Rarity.Epic,      "虎豹铁骑", "魏·近战", false, 465f, 38f, 1.14f, 0.98f, 1.36f,  9.0f, 1920f, "unit_wei_cavalry") },
            { UnitKind.WeiBoss,    new UnitDef(UnitKind.WeiBoss,    Faction.Enemy,  Rarity.Legendary, "敌军虎将", "群·近战", false, 605f, 52f, 1.05f, 1.08f, 1.30f, 10.6f, 2320f, "unit_wei_boss") },
        };

        public static readonly StratagemDef[] Stratagems =
        {
            new StratagemDef(StratagemId.DoubleSpawn,     "连营倍兵", "爆兵", "未来 16 秒我方全部兵营出兵速度翻倍！", true),
            new StratagemDef(StratagemId.GoldWindfall,    "借东风饷", "军饷", "立刻空运 +120 枚军饷金币，加速扩建！", false),
            new StratagemDef(StratagemId.DropGuanYu,      "武圣奇兵", "空降", "前线立刻空降 1 座史诗【关羽营】并出兵！", true),
            new StratagemDef(StratagemId.FireOilStrike,   "火油焚阵", "清场", "天降猛火令场上全部敌兵立损 38% 血量！", false),
            new StratagemDef(StratagemId.IronWalls,       "金汤连城", "固防", "全城石墙与建筑回血 45% 并提伤 18%！", false),
            new StratagemDef(StratagemId.InstantUltimate, "火船满怒", "大招", "主公大招【赤壁火船】立刻满怒即刻可放！", true),
        };

        public static readonly DeckCardDef[] DeckCards =
        {
            new DeckCardDef(0, "蜀汉枪兵", "普通·前排", Rarity.Common,    "Art/Units/unit_shu_spear",      UnitKind.ShuSpear,   false, false, "结阵稳推的中坚步卒，相邻双营可触发【合营 2★】战力飙升！"),
            new DeckCardDef(1, "诸葛连弩", "稀有·远程", Rarity.Rare,      "Art/Units/unit_shu_archer",     UnitKind.ShuArcher,  false, false, "高射程远程破阵弩手，躲在枪兵与城墙后持续倾泻火力。"),
            new DeckCardDef(2, "武圣关羽", "史诗·猛将", Rarity.Epic,      "Art/Units/unit_shu_guanyu",     UnitKind.ShuGuanYu,  false, false, "青龙偃月刀横扫前线，超高血量与破城重斩的核心中流砥柱！"),
            new DeckCardDef(3, "常山赵云", "传奇·无双", Rarity.Legendary, "Art/Units/unit_shu_zhaoyun",    UnitKind.ShuZhaoYun, false, false, "疾速突阵的无双银枪猛将，中后期传奇降临后的翻盘杀器！"),
            new DeckCardDef(4, "屯田粮仓", "经济·军饷", Rarity.Common,    "Art/Buildings/bld_granary",     UnitKind.ShuSpear,   true,  false, "每 5 秒稳定产出军饷金币，保护在后排石墙内滚起经济雪球。"),
            new DeckCardDef(5, "连弩箭塔", "防御·固守", Rarity.Rare,      "Art/Buildings/bld_tower_pagoda",UnitKind.ShuArcher,  false, true,  "自动点射 3.85 格内逼近的敌兵，守住前线要道与粮仓阵地。"),
        };

        public static string RarityName(Rarity r)
        {
            switch (r)
            {
                case Rarity.Legendary: return "传奇";
                case Rarity.Epic:      return "史诗";
                case Rarity.Rare:      return "稀有";
                default:               return "普通";
            }
        }

        public static int OfferCost(SlotOfferKind offer)
        {
            switch (offer)
            {
                case SlotOfferKind.Mystery25:   return 25;
                case SlotOfferKind.Granary50:   return 50;
                case SlotOfferKind.Tower50:     return 50;
                case SlotOfferKind.Barracks50:  return 50;
                case SlotOfferKind.Barracks100: return 100;
                case SlotOfferKind.Barracks250: return 250;
                default: return 0;
            }
        }

        public static string OfferLabel(SlotOfferKind offer)
        {
            switch (offer)
            {
                case SlotOfferKind.Mystery25:   return "盲盒";
                case SlotOfferKind.Granary50:   return "粮仓";
                case SlotOfferKind.Tower50:     return "连弩";
                case SlotOfferKind.Barracks50:  return "兵营";
                case SlotOfferKind.Barracks100: return "精营";
                case SlotOfferKind.Barracks250: return "神营";
                default: return "";
            }
        }
    }
}
