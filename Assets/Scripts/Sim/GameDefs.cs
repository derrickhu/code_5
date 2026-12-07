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
        public readonly float EnemyAiInterval;
        public readonly float EnemyGoldPerSec;
        public readonly int RewardWood;
        public readonly int RewardCoins;
        public readonly int MapVariant; // 0=赤壁双桥, 1=虎牢单关, 2=官渡三路

        public StageDef(int index, string code, string title, string subtitle, float duration,
            int startGold, float aiInterval, float enemyGoldPerSec, int rewardWood, int rewardCoins, int mapVariant)
        {
            Index = index;
            Code = code;
            Title = title;
            Subtitle = subtitle;
            MatchDurationSec = duration;
            StartGold = startGold;
            EnemyAiInterval = aiInterval;
            EnemyGoldPerSec = enemyGoldPerSec;
            RewardWood = rewardWood;
            RewardCoins = rewardCoins;
            MapVariant = mapVariant;
        }
    }

    [Serializable]
    public sealed class PlayerProgress
    {
        public int SchemaVersion = 1;
        public int UnlockedStage = 0; // 0..2
        public int Wood = 120;
        public int Coins = 300;
        public int TerritoryTilesUnlocked = 0;
        public int MatchesWon = 0;
        public int MatchesPlayed = 0;
        public bool TutorialDone = false;
        public bool BgmMuted = false;
        public bool SfxMuted = false;

        // 九州领地六边形加点永久局内光环（直接对齐《占城大师》原版领地系统）
        public float TerritoryAtkMultiplier => 1f + TerritoryTilesUnlocked * 0.06f;
        public float TerritoryHpMultiplier => 1f + TerritoryTilesUnlocked * 0.06f;
        public int TerritoryGoldBonus => TerritoryTilesUnlocked * 4;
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
        public static readonly StageDef[] Stages =
        {
            new StageDef(0, "第一章", "赤壁双桥", "双桥合围 · 经典沙盘", 180f, 130, 8.2f, 7.6f, 95, 220, 0),
            new StageDef(1, "第二章", "虎牢单关", "窄桥连弩 · 破阵争锋", 180f, 145, 5.8f, 11.2f, 135, 320, 1),
            new StageDef(2, "第三章", "官渡三路", "三路奇袭 · 中洲占城", 180f, 160, 4.6f, 13.8f, 180, 450, 2),
        };

        public static readonly Dictionary<UnitKind, UnitDef> Units = new Dictionary<UnitKind, UnitDef>
        {
            // 玩家蜀汉阵营
            { UnitKind.ShuSpear,   new UnitDef(UnitKind.ShuSpear,   Faction.Player, Rarity.Common,    "蜀汉枪兵", "蜀·近战", false, 155f, 22f, 0.85f, 0.72f, 1.55f, 5.2f, 340f, "unit_shu_spear") },
            { UnitKind.ShuArcher,  new UnitDef(UnitKind.ShuArcher,  Faction.Player, Rarity.Rare,      "诸葛连弩", "蜀·远程", true,  118f, 26f, 0.78f, 2.35f, 1.38f, 6.2f, 320f, "unit_shu_archer") },
            { UnitKind.ShuGuanYu,  new UnitDef(UnitKind.ShuGuanYu,  Faction.Player, Rarity.Epic,      "武圣关羽", "蜀·近战", false, 310f, 48f, 0.92f, 0.92f, 1.62f, 8.2f, 440f, "unit_shu_guanyu") },
            { UnitKind.ShuZhaoYun, new UnitDef(UnitKind.ShuZhaoYun, Faction.Player, Rarity.Legendary, "常山赵云", "蜀·近战", false, 410f, 64f, 0.76f, 0.98f, 1.92f, 9.2f, 520f, "unit_shu_zhaoyun") },

            // 敌方曹魏/群雄阵营
            { UnitKind.WeiSword,   new UnitDef(UnitKind.WeiSword,   Faction.Enemy,  Rarity.Common,    "黑铁刀盾", "魏·近战", false, 150f, 20f, 0.90f, 0.72f, 1.48f, 5.6f, 320f, "unit_wei_soldier") },
            { UnitKind.WeiArcher,  new UnitDef(UnitKind.WeiArcher,  Faction.Enemy,  Rarity.Rare,      "赤翎弓手", "魏·远程", true,  110f, 23f, 0.85f, 2.25f, 1.35f, 6.6f, 300f, "unit_wei_archer") },
            { UnitKind.WeiCavalry, new UnitDef(UnitKind.WeiCavalry, Faction.Enemy,  Rarity.Epic,      "虎豹铁骑", "魏·近战", false, 275f, 42f, 0.88f, 0.88f, 1.88f, 8.6f, 400f, "unit_wei_cavalry") },
            { UnitKind.WeiBoss,    new UnitDef(UnitKind.WeiBoss,    Faction.Enemy,  Rarity.Legendary, "敌军虎将", "群·近战", false, 390f, 56f, 0.88f, 0.98f, 1.65f, 10.2f, 500f, "unit_wei_boss") },
        };

        public static readonly StratagemDef[] Stratagems =
        {
            new StratagemDef(StratagemId.DoubleSpawn,     "连营倍兵", "爆兵", "未来 18 秒我方全部兵营出兵速度翻倍！", true),
            new StratagemDef(StratagemId.GoldWindfall,    "借东风饷", "军饷", "立刻空运 +200 枚军饷金币，速建精锐营！", false),
            new StratagemDef(StratagemId.DropGuanYu,      "武圣奇兵", "空降", "前线立刻空降 1 座史诗【关羽营】并出兵！", true),
            new StratagemDef(StratagemId.FireOilStrike,   "火油焚阵", "清场", "天降猛火令场上全部敌兵立损 42% 血量！", false),
            new StratagemDef(StratagemId.IronWalls,       "金汤连城", "固防", "全城石墙与建筑回血 50% 并提伤 25%！", false),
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
