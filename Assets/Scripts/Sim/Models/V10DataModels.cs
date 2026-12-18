using System;
using System.Collections.Generic;

namespace SanGuo.Sim
{
    public enum CampKind { Neutral = 0, Shu = 1, Wei = 2, Wu = 3, Qun = 4 }
    public enum UnitClassKind { Melee = 0, Ranged = 1, Economy = 2, Defense = 3 }
    public enum CurrencyKind { Coins = 0, Wood = 1, Scrolls = 2, Jade = 3, ArenaTicket = 4 }

    public enum ArtifactId
    {
        ChibiFireship = 0,
        QingnangWood = 1,
        QimenTeleport = 2,
        CharmScheme = 3,
        ZhugeThunderDrum = 4,
        ImperialSeal = 5,
    }

    public enum LandmarkKind
    {
        None = 0,
        LotusPond = 1,       // 第1章 中原逐鹿：装饰莲池，纯正面平川
        WarDrum = 2,         // 第2章 长坂双丘：占领全军攻速 +15%
        EastWindAltar = 3,   // 第3章 赤壁东风：占领每15s刮烈焰灼烧敌前排
        WuchaoGranary = 4,   // 第4章 官渡粮道：占领额外 +4 金/秒
        HulaoBeacon = 5,     // 第5章 虎牢雄关：占领全军移速+20%与破城+25%
        SevenStarLamp = 6,   // 第6章 五丈星原：占领宝物充能速率 +40%
    }

    public enum BossMechanicKind
    {
        None = 0,
        ShieldWall = 1,        // 曹仁：周期为敌建筑与前排套高额护盾（怕蜀汉暴击破盾/霹雳台）
        CavalryRush = 2,       // 夏侯渊：周期召唤双倍轻骑突袭（怕曹魏铁壁反伤+连弩塔）
        IronArmor = 3,         // 许褚：物理直伤减免45%，怕持续灼烧真伤（怕东吴火谋）
        GoldFlood = 4,         // 袁绍：粮仓产金+25%狂拍高费营（怕甘宁越墙劫粮+群雄兵海）
        UnstoppableCleave = 5, // 吕布：周期360°霸体狂扫（怕貂蝉魅惑+八卦雷塔控场）
        FrostDrain = 6,        // 司马懿：周期减速前排并削减怒气（怕赵云免死突阵+诸葛雷鼓）
    }

    public enum RuneEffectKind
    {
        HpPct = 0,
        AtkPct = 1,
        MoveSpdPct = 2,
        BuildingHpPct = 3,
        SiegeBonusPct = 4,
        ShieldOnSpawnPct = 5,
        GoldOnHitChance = 6,
        BurnTrueDmg = 7,
        ReflectDmgPct = 8,
        LifestealPct = 9,
        RageGainPct = 10,
        ExtraSpawnChance = 11,
        CritChancePct = 12,
        ArmorPiercePct = 13,
        GranaryDoubleChance = 14,
        RangeBonus = 15,
    }

    public enum FeatureId
    {
        Campaign = 0,
        Deck = 1,
        Territory = 2,
        Shop = 3,
        QuestHub = 4,
        Arena = 5,
        ArtifactHall = 6,
        FriendRoom = 7,
        RoyalExpansion = 8,
        EndlessConquest = 9,
    }

    public enum QuestGoalType
    {
        PlayBattle = 0,
        WinBattle = 1,
        MergeBarracks = 2,
        UpgradeCard = 3,
        UnlockTerritory = 4,
        OpenChest = 5,
        CastUltimate = 6,
        WatchAd = 7,
        ClaimShop = 8,
        ReachStage = 9,
        ReachTrophy = 10,
        CollectCards = 11,
    }

    public enum RewardSource
    {
        CampaignVictory = 0,
        CampaignSweep = 1,
        ArenaVictory = 2,
        TimedChest = 3,
        ShopPurchase = 4,
        GachaPull = 5,
        DailyQuest = 6,
        DailyActiveChest = 7,
        SevenDayGoal = 8,
        Achievement = 9,
        TrophyRoad = 10,
        IdleTerritory = 11,
        RoyalExpansion = 12,
        DailyAdMilestone = 13,
        GiftCode = 14,
        RewardedAdBonus = 15,
        FutureIapReserved = 16,
        SeasonPass = 17,
    }

    public enum TerritoryTileKind
    {
        GoldVein = 0,      // 金矿脉：粮仓产金 & 挂机铜钱
        RunePavilion = 1,  // 兵法亭：全军攻击光环
        Watchtower = 2,    // 烽火台：全军生命与建筑血量光环
        MysteryVault = 3,  // 奇遇锦匣：翻开即爆玉璧+碎片一次性惊喜 + 全属性微光环
    }

    [Flags]
    public enum MutationFlags
    {
        None = 0,
        Stats = 1 << 0,
        Unlocks = 1 << 1,
        Quests = 1 << 2,
        Save = 1 << 3,
        RedDots = 1 << 4,
        All = Stats | Unlocks | Quests | Save | RedDots,
    }

    public sealed class RuneDef
    {
        public readonly int UnlockCardLevel;
        public readonly string Name;
        public readonly string Desc;
        public readonly RuneEffectKind Effect;
        public readonly float BaseVal;
        public readonly float PerLevel;

        public RuneDef(int unlockLv, string name, string desc, RuneEffectKind eff, float baseVal, float perLv)
        {
            UnlockCardLevel = unlockLv;
            Name = name;
            Desc = desc;
            Effect = eff;
            BaseVal = baseVal;
            PerLevel = perLv;
        }

        public float ValueAt(int runeLv) => runeLv <= 0 ? 0f : BaseVal + (runeLv - 1) * PerLevel;
    }

    public sealed class CardDefV10
    {
        public readonly int Id;
        public readonly string Name;
        public readonly CampKind Camp;
        public readonly UnitClassKind UnitClass;
        public readonly Rarity Rarity;
        public readonly string RoleTag;
        public readonly string SpriteKey;
        public readonly UnitKind VisualUnitKind;
        public readonly bool IsGranary;
        public readonly bool IsTower;
        public readonly float BaseUnitHp;
        public readonly float BaseAtk;
        public readonly float AtkCd;
        public readonly float Range;
        public readonly float MoveSpeed;
        public readonly float SpawnInterval;
        public readonly float BuildingHp;
        public readonly int SpawnCount;
        public readonly string SpecialTag;
        public readonly string Desc;
        public readonly RuneDef[] Runes;

        public CardDefV10(
            int id, string name, CampKind camp, UnitClassKind uClass, Rarity rarity, string roleTag,
            string spriteKey, UnitKind visualUnitKind, bool isGranary, bool isTower,
            float unitHp, float atk, float atkCd, float range, float moveSpd, float spawnInt, float bldHp,
            int spawnCount, string specialTag, string desc, RuneDef[] runes)
        {
            Id = id;
            Name = name;
            Camp = camp;
            UnitClass = uClass;
            Rarity = rarity;
            RoleTag = roleTag;
            SpriteKey = spriteKey;
            VisualUnitKind = visualUnitKind;
            IsGranary = isGranary;
            IsTower = isTower;
            BaseUnitHp = unitHp;
            BaseAtk = atk;
            AtkCd = atkCd;
            Range = range;
            MoveSpeed = moveSpd;
            SpawnInterval = spawnInt;
            BuildingHp = bldHp;
            SpawnCount = spawnCount;
            SpecialTag = specialTag;
            Desc = desc;
            Runes = runes ?? Array.Empty<RuneDef>();
        }
    }

    public sealed class ArtifactDef
    {
        public readonly ArtifactId Id;
        public readonly string Name;
        public readonly Rarity Rarity;
        public readonly string UnlockHint;
        public readonly string IconKey;
        public readonly string ActiveTitle;
        public readonly string ActiveDesc;
        public readonly string AuraLabel;
        public readonly float AuraPerLevelPct;

        public ArtifactDef(ArtifactId id, string name, Rarity rarity, string unlockHint, string iconKey,
            string activeTitle, string activeDesc, string auraLabel, float auraPerLevelPct)
        {
            Id = id;
            Name = name;
            Rarity = rarity;
            UnlockHint = unlockHint;
            IconKey = iconKey;
            ActiveTitle = activeTitle;
            ActiveDesc = activeDesc;
            AuraLabel = auraLabel;
            AuraPerLevelPct = auraPerLevelPct;
        }
    }

    public sealed class StratagemDefV10
    {
        public readonly int Id;
        public readonly StratagemId LegacyId;
        public readonly string Title;
        public readonly string Tag;
        public readonly string Desc;
        public readonly Rarity Tier; // Common=青, Epic=紫, Legendary=金

        public StratagemDefV10(int id, StratagemId legacyId, string title, string tag, string desc, Rarity tier)
        {
            Id = id;
            LegacyId = legacyId;
            Title = title;
            Tag = tag;
            Desc = desc;
            Tier = tier;
        }
    }

    public sealed class CampaignStageDef
    {
        public readonly int StageNumber; // 1..60 (61+ endless)
        public readonly int ChapterIndex; // 0..5
        public readonly string ChapterName;
        public readonly string Title;
        public readonly string Subtitle;
        public readonly int MapVariant; // 0..5
        public readonly LandmarkKind Landmark;
        public readonly BossMechanicKind BossMechanic;
        public readonly string BossName;
        public readonly string BossHint;
        public readonly CampKind RecommendedCamp;
        public readonly ArtifactId RecommendedArtifact;
        public readonly float EnemyStatMult;
        public readonly float AiDecisionInterval;
        public readonly int RecommendedPower;

        public CampaignStageDef(
            int stageNum, int chapterIdx, string chapterName, string title, string subtitle,
            int mapVariant, LandmarkKind landmark, BossMechanicKind bossMech, string bossName, string bossHint,
            CampKind recCamp, ArtifactId recArt, float enemyMult, float aiInterval, int recPower)
        {
            StageNumber = stageNum;
            ChapterIndex = chapterIdx;
            ChapterName = chapterName;
            Title = title;
            Subtitle = subtitle;
            MapVariant = mapVariant;
            Landmark = landmark;
            BossMechanic = bossMech;
            BossName = bossName;
            BossHint = bossHint;
            RecommendedCamp = recCamp;
            RecommendedArtifact = recArt;
            EnemyStatMult = enemyMult;
            AiDecisionInterval = aiInterval;
            RecommendedPower = recPower;
        }

        public bool IsBossStage => BossMechanic != BossMechanicKind.None;
    }

    public sealed class TerritoryTileDef
    {
        public readonly int Index; // 0..59
        public readonly int Q;
        public readonly int R;
        public readonly TerritoryTileKind Kind;
        public readonly string Name;
        public readonly string AuraDesc;
        public readonly int RegionIndex; // 0..5 (6大州域头衔)

        public TerritoryTileDef(int index, int q, int r, TerritoryTileKind kind, string name, string auraDesc, int regionIdx)
        {
            Index = index;
            Q = q;
            R = r;
            Kind = kind;
            Name = name;
            AuraDesc = auraDesc;
            RegionIndex = regionIdx;
        }
    }

    public sealed class DailyQuestDef
    {
        public readonly int Index;
        public readonly QuestGoalType Goal;
        public readonly string Title;
        public readonly int Target;
        public readonly int ActivePoints;
        public readonly int BaseCoins;
        public readonly int BaseWood;
        public readonly int Scrolls;

        public DailyQuestDef(int idx, QuestGoalType goal, string title, int target, int activePts, int coins, int wood, int scrolls)
        {
            Index = idx; Goal = goal; Title = title; Target = target; ActivePoints = activePts;
            BaseCoins = coins; BaseWood = wood; Scrolls = scrolls;
        }
    }

    public sealed class SevenDayTaskDef
    {
        public readonly int Index; // 0..13
        public readonly int UnlockDay; // 1..7
        public readonly QuestGoalType Goal;
        public readonly string Title;
        public readonly int Target;
        public readonly int JadeReward;
        public readonly int CoinsReward;
        public readonly int WoodReward;
        public readonly int BonusCardId;     // >=0 送指定武将整卡/碎片
        public readonly int BonusCardFrags;
        public readonly int BonusArtifactId; // >=0 解锁指定宝物

        public SevenDayTaskDef(int idx, int day, QuestGoalType goal, string title, int target,
            int jade, int coins, int wood, int bonusCardId = -1, int bonusFrags = 0, int bonusArtId = -1)
        {
            Index = idx; UnlockDay = day; Goal = goal; Title = title; Target = target;
            JadeReward = jade; CoinsReward = coins; WoodReward = wood;
            BonusCardId = bonusCardId; BonusCardFrags = bonusFrags; BonusArtifactId = bonusArtId;
        }
    }

    public sealed class AchievementDef
    {
        public readonly int Index; // 0..15
        public readonly QuestGoalType Goal;
        public readonly string Title;
        public readonly int Target;
        public readonly int JadeReward;
        public readonly int ScrollsReward;

        public AchievementDef(int idx, QuestGoalType goal, string title, int target, int jade, int scrolls)
        {
            Index = idx; Goal = goal; Title = title; Target = target; JadeReward = jade; ScrollsReward = scrolls;
        }
    }

    public sealed class TrophyMilestoneDef
    {
        public readonly int Index; // 0..23
        public readonly int RequiredTrophies;
        public readonly string Title;
        public readonly int Coins;
        public readonly int Wood;
        public readonly int Scrolls;
        public readonly int Jade;
        public readonly int UnlockCardId; // >=0 必得该卡碎片
        public readonly int UnlockCardFrags;

        public TrophyMilestoneDef(int idx, int req, string title, int coins, int wood, int scrolls, int jade, int cardId = -1, int frags = 0)
        {
            Index = idx; RequiredTrophies = req; Title = title;
            Coins = coins; Wood = wood; Scrolls = scrolls; Jade = jade;
            UnlockCardId = cardId; UnlockCardFrags = frags;
        }
    }

    public sealed class RewardBundle
    {
        public int Coins;
        public int Wood;
        public int Scrolls;
        public int Jade;
        public int ArenaTickets;
        public int CardId = -1;
        public int CardFragments;
        public int UnlockArtifactId = -1;
        public string Summary = "";

        public bool IsEmpty => Coins <= 0 && Wood <= 0 && Scrolls <= 0 && Jade <= 0 && ArenaTickets <= 0 && CardFragments <= 0 && UnlockArtifactId < 0;
    }

    public sealed class GachaPullItem
    {
        public int CardId = -1;
        public int ArtifactId = -1;
        public int Fragments;
        public Rarity Rarity;
        public bool IsNewUnlock;
        public bool FakeOutReversal; // 紫光假翻变金光反转演出！
        public string DisplayName = "";
    }

    public sealed class DefeatRescueSuggestion
    {
        public string Title = "";
        public string SubDesc = "";
        public string ActionLabel = "";
        public FeatureId TargetFeature;
        public int TargetEntityId;
        public int EstimatedPowerGain;
    }

    public struct SynergyState
    {
        public int ShuCount;
        public int WeiCount;
        public int WuCount;
        public int QunCount;
        public int MeleeCount;
        public int RangedCount;

        public int ShuTier => ShuCount >= 6 ? 3 : (ShuCount >= 4 ? 2 : (ShuCount >= 2 ? 1 : 0));
        public int WeiTier => WeiCount >= 6 ? 3 : (WeiCount >= 4 ? 2 : (WeiCount >= 2 ? 1 : 0));
        public int WuTier  => WuCount  >= 6 ? 3 : (WuCount  >= 4 ? 2 : (WuCount  >= 2 ? 1 : 0));
        public int QunTier => QunCount >= 6 ? 3 : (QunCount >= 4 ? 2 : (QunCount >= 2 ? 1 : 0));
        public int MeleeTier  => MeleeCount  >= 5 ? 2 : (MeleeCount  >= 3 ? 1 : 0);
        public int RangedTier => RangedCount >= 5 ? 2 : (RangedCount >= 3 ? 1 : 0);

        public float SpawnSpeedMult => 1f + (ShuTier == 3 ? 0.14f : ShuTier == 2 ? 0.09f : ShuTier == 1 ? 0.04f : 0f);
        public float WallAndBldMult => 1f + (WeiTier == 3 ? 0.28f : WeiTier == 2 ? 0.18f : WeiTier == 1 ? 0.09f : 0f);
        public float BurnBonusPct   => WuTier == 3 ? 0.30f : (WuTier == 2 ? 0.18f : (WuTier == 1 ? 0.08f : 0f));
        public float ExtraUnitProb  => QunTier == 3 ? 0.36f : (QunTier == 2 ? 0.22f : (QunTier == 1 ? 0.10f : 0f));
        public float MeleeSpeedMult => 1f + (MeleeTier == 2 ? 0.10f : MeleeTier == 1 ? 0.05f : 0f);
        public float MeleeSiegeMult => 1f + (MeleeTier == 2 ? 0.18f : MeleeTier == 1 ? 0.09f : 0f);
        public float RangedRangeAdd => RangedTier == 2 ? 0.55f : (RangedTier == 1 ? 0.28f : 0f);
        public float RangedAtkSpdMult => 1f + (RangedTier == 2 ? 0.16f : RangedTier == 1 ? 0.08f : 0f);
    }

    public sealed class PowerBreakdown
    {
        public int BasePower;
        public int CardPower;
        public int RunePower;
        public int TerritoryPower;
        public int ArtifactPower;
        public int RoyalPower;
        public int SynergyPower;
        public int CustomPower;
        public int TotalPower => BasePower + CardPower + RunePower + TerritoryPower + ArtifactPower + RoyalPower + SynergyPower + CustomPower;
    }

    // ==================== 序列化存档子结构（JsonUtility 100% 友好） ====================

    [Serializable]
    public sealed class CardOwnedEntry
    {
        public int CardId;
        public bool Unlocked;
        public int Level = 1;
        public int Fragments;
        public int[] RuneLevels = { 0, 0, 0, 0 };

        public void EnsureValid()
        {
            if (Level < 1) Level = 1;
            if (Level > 30) Level = 30;
            if (Fragments < 0) Fragments = 0;
            if (RuneLevels == null || RuneLevels.Length < 4)
            {
                var old = RuneLevels;
                RuneLevels = new int[4];
                if (old != null)
                    for (int i = 0; i < Math.Min(old.Length, 4); i++)
                        RuneLevels[i] = Math.Max(0, Math.Min(10, old[i]));
            }
        }
    }

    [Serializable]
    public sealed class DeckPresetData
    {
        public string PresetName = "蜀汉连营";
        // 8 张卡：[0]=粮仓, [1]=防御塔, [2..7]=6张武将兵营
        public int[] CardIds = { 11, 16, 0, 2, 4, 5, 1, 3 };

        public void EnsureValid()
        {
            if (CardIds == null || CardIds.Length < 8)
                CardIds = new[] { 11, 16, 0, 2, 4, 5, 1, 3 };
        }
    }

    [Serializable]
    public sealed class ChestSlotData
    {
        public int Tier;             // 0=空, 1=青铜(15m), 2=白银(30m), 3=鎏金(60m), 4=传奇(120m)
        public long UnlockAtUtcSec;  // 0=未开始倒计时；>0 表示到期时间戳
        public int DurationSec;

        public bool IsEmpty => Tier <= 0;
        public bool IsCounting => Tier > 0 && UnlockAtUtcSec > 0L;
        public bool IsReady(long nowUtcSec) => Tier > 0 && UnlockAtUtcSec > 0L && nowUtcSec >= UnlockAtUtcSec;
        public long RemainingSec(long nowUtcSec)
        {
            if (!IsCounting) return DurationSec;
            long rem = Math.Max(0L, UnlockAtUtcSec - nowUtcSec);
            long cap = DurationSec > 0 ? DurationSec : 7200L;
            return Math.Min(rem, cap);
        }
    }

    [Serializable]
    public sealed class ShopOfferSlot
    {
        public int SlotIndex;
        public int CardId;
        public int Fragments;
        public int PriceCoins;
        public int PriceJade;
        public bool IsFreeIcebreaker;
        public bool Purchased;
        public int DiscountPct;
    }

    [Serializable]
    public sealed class SaveIntEntry
    {
        public string Key = "";
        public int Value;
        public bool MonotonicMax;
    }

    [Serializable]
    public sealed class SaveStringEntry
    {
        public string Key = "";
        public string Value = "";
    }
}
