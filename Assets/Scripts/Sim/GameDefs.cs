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

    [Serializable]
    public sealed class PlayerProgress
    {
        public int SchemaVersion = 2;
        public string NickName = "蜀汉主公";
        public int Trophies = 1000;
        public int UnlockedStage = 2; // 联机体验版默认 3 张特色沙盘均可匹配/选图体验
        public int Wood = 120;
        public int Coins = 300;
        public int TerritoryTilesUnlocked = 0;
        public int MatchesWon = 0;
        public int MatchesPlayed = 0;
        public bool TutorialDone = false;
        public bool BgmMuted = false;
        public bool SfxMuted = false;

        public string RankName => GameDefs.RankNameFor(Trophies);
        public int Power => 1200 + TerritoryTilesUnlocked * 45 + MatchesWon * 35;

        // 九州领地六边形加点永久局内微幅光环（严守公平竞技上限，不破坏金币成长节奏）
        public float TerritoryAtkMultiplier => 1f + TerritoryTilesUnlocked * 0.035f;
        public float TerritoryHpMultiplier => 1f + TerritoryTilesUnlocked * 0.035f;
        public int TerritoryGoldBonus => TerritoryTilesUnlocked * 2;
        public int NextTerritoryWoodCost => 80 + TerritoryTilesUnlocked * 45;

        public bool TryUnlockTerritoryTile()
        {
            int cost = NextTerritoryWoodCost;
            if (Wood < cost || TerritoryTilesUnlocked >= 24) return false;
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
            new StageDef(0, "竞技场一", "中原逐鹿", "广袤平川 · 正面会战", 180f, 75, 6.4f, 1.05f, 95, 220, 0),
            new StageDef(1, "竞技场二", "长坂双丘", "宽谷绞杀 · 阵地突围", 180f, 75, 5.8f, 1.08f, 135, 320, 1),
            new StageDef(2, "竞技场三", "赤壁浅滩", "东湾合围 · 决胜中洲", 180f, 75, 5.2f, 1.12f, 180, 450, 2),
        };

        // 1:1 对标《占城大师》官方卡牌血攻比 + 9×13 广袤正面战场步速标定（10~13s 首波中线硬碰硬交锋，单局 130~180s 拉锯！）
        public static readonly Dictionary<UnitKind, UnitDef> Units = new Dictionary<UnitKind, UnitDef>
        {
            // 玩家蜀汉阵营
            { UnitKind.ShuSpear,   new UnitDef(UnitKind.ShuSpear,   Faction.Player, Rarity.Common,    "蜀汉枪兵", "蜀·近战", false, 235f, 17f, 1.18f, 0.85f, 1.12f,  9.2f, 1280f, "unit_shu_spear") },
            { UnitKind.ShuArcher,  new UnitDef(UnitKind.ShuArcher,  Faction.Player, Rarity.Rare,      "诸葛连弩", "蜀·远程", true,  178f, 21f, 1.08f, 2.75f, 1.05f, 10.8f, 1180f, "unit_shu_archer") },
            { UnitKind.ShuGuanYu,  new UnitDef(UnitKind.ShuGuanYu,  Faction.Player, Rarity.Epic,      "武圣关羽", "蜀·近战", false, 500f, 40f, 1.20f, 1.02f, 1.24f, 13.8f, 1650f, "unit_shu_guanyu") },
            { UnitKind.ShuZhaoYun, new UnitDef(UnitKind.ShuZhaoYun, Faction.Player, Rarity.Legendary, "常山赵云", "蜀·近战", false, 650f, 54f, 1.05f, 1.08f, 1.38f, 16.0f, 2000f, "unit_shu_zhaoyun") },

            // 敌方曹魏/群雄阵营（公平对称 PvP 数值，绝无偏心碾压）
            { UnitKind.WeiSword,   new UnitDef(UnitKind.WeiSword,   Faction.Enemy,  Rarity.Common,    "黑铁刀盾", "魏·近战", false, 235f, 17f, 1.18f, 0.85f, 1.12f,  9.2f, 1280f, "unit_wei_soldier") },
            { UnitKind.WeiArcher,  new UnitDef(UnitKind.WeiArcher,  Faction.Enemy,  Rarity.Rare,      "赤翎弓手", "魏·远程", true,  178f, 21f, 1.08f, 2.75f, 1.05f, 10.8f, 1180f, "unit_wei_archer") },
            { UnitKind.WeiCavalry, new UnitDef(UnitKind.WeiCavalry, Faction.Enemy,  Rarity.Epic,      "虎豹铁骑", "魏·近战", false, 495f, 40f, 1.15f, 0.98f, 1.35f, 13.6f, 1650f, "unit_wei_cavalry") },
            { UnitKind.WeiBoss,    new UnitDef(UnitKind.WeiBoss,    Faction.Enemy,  Rarity.Legendary, "敌军虎将", "群·近战", false, 645f, 54f, 1.08f, 1.08f, 1.28f, 15.8f, 2000f, "unit_wei_boss") },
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
