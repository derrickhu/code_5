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

    public enum RelicId
    {
        RedCliffFireShips = 0, // 赤壁火船（全屏烈焰伤害 + 翻 3 格）
        QingNangWood = 1,      // 青囊回春木（全军与建筑回血 55% + 10 秒产兵翻倍）
        EightTrigrams = 2,     // 诸葛八卦阵（全敌兵损血 45% + 前线空降武圣关羽营）
    }

    public sealed class RelicDef
    {
        public readonly RelicId Id;
        public readonly string Name;
        public readonly string Tag;
        public readonly Rarity Rarity;
        public readonly string IconKey;
        public readonly string ActiveDesc;
        public readonly string AuraDesc;
        public readonly float AtkBonusPerLv;
        public readonly float HpBonusPerLv;

        public RelicDef(RelicId id, string name, string tag, Rarity rarity, string iconKey,
            string activeDesc, string auraDesc, float atkPerLv, float hpPerLv)
        {
            Id = id; Name = name; Tag = tag; Rarity = rarity; IconKey = iconKey;
            ActiveDesc = activeDesc; AuraDesc = auraDesc;
            AtkBonusPerLv = atkPerLv; HpBonusPerLv = hpPerLv;
        }
    }

    public sealed class DailyQuestDef
    {
        public readonly int Id;
        public readonly string Title;
        public readonly int Target;
        public readonly int ActivePoints;
        public readonly int RewardCoins;
        public readonly int RewardRunes;
        public readonly int RewardGems;

        public DailyQuestDef(int id, string title, int target, int pts, int coins, int runes, int gems)
        {
            Id = id; Title = title; Target = target; ActivePoints = pts;
            RewardCoins = coins; RewardRunes = runes; RewardGems = gems;
        }
    }

    public sealed class TrophyMilestoneDef
    {
        public readonly int Idx;
        public readonly int RequiredTrophies;
        public readonly string Title;
        public readonly int Coins;
        public readonly int Wood;
        public readonly int Runes;
        public readonly int Gems;

        public TrophyMilestoneDef(int idx, int req, string title, int coins, int wood, int runes, int gems)
        {
            Idx = idx; RequiredTrophies = req; Title = title;
            Coins = coins; Wood = wood; Runes = runes; Gems = gems;
        }
    }

    public sealed class ShopOfferDef
    {
        public readonly int Idx;
        public readonly string Title;
        public readonly string Desc;
        public readonly string IconKey;
        public readonly int CostCurrency; // 0=免费/观礼, 1=金币, 2=玉璧
        public readonly int CostAmount;
        public readonly int GiveCoins;
        public readonly int GiveWood;
        public readonly int GiveRunes;
        public readonly int GiveGems;

        public ShopOfferDef(int idx, string title, string desc, string iconKey,
            int costCur, int costAmt, int coins, int wood, int runes, int gems)
        {
            Idx = idx; Title = title; Desc = desc; IconKey = iconKey;
            CostCurrency = costCur; CostAmount = costAmt;
            GiveCoins = coins; GiveWood = wood; GiveRunes = runes; GiveGems = gems;
        }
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
    public sealed class PlayerProgress
    {
        public int SchemaVersion = 4;
        public string NickName = "蜀汉主公";
        public int Trophies = 1000;
        public int UnlockedStage = 2; // 联机体验版默认 3 张特色沙盘均可匹配/选图体验
        // v0.8.0 完整 4 货币闭环体系（对标《占城大师》金币 / 木材 / 蓝符文石 / 紫钻！）
        public int Wood = 180;
        public int Coins = 420;
        public int Runes = 60;      // 兵法残卷（升级卡牌符文技能 & 主公宝物）
        public int JadeGems = 120;  // 玉璧（抽名将卡匣 & 军需商店特惠）
        public int TerritoryTilesUnlocked = 0;
        public int MatchesWon = 0;
        public int MatchesPlayed = 0;
        public bool TutorialDone = false;
        public bool BgmMuted = false;
        public bool SfxMuted = false;
        public bool HapticEnabled = true;

        // v0.8.0 牌库 6 核心卡等级（Lv.1..10）与每卡兵法符文槽等级（Lv.0..5）
        public int[] CardLevels = { 1, 1, 1, 1, 1, 1 };
        public int[] CardRuneLevels = { 0, 0, 0, 0, 0, 0 };
        // v0.8.0 主公 3 件可装配神器宝物（等级 Lv.1..10，0=赤壁火船 1=青囊回春木 2=诸葛八卦阵）
        public int EquippedRelic = 0;
        public int[] RelicLevels = { 1, 1, 1 };
        // v0.8.0 标准 4 槽位战利品军匣（0=空槽, 1=青铜军匣, 2=白银玉匣, 3=鎏金虎符匣）
        public int[] ChestSlots = { 3, 1, 0, 0 };
        // v0.8.0 每日军务 5 项进度 & 领奖标记 + 5 档活跃宝箱（20/40/60/80/100）
        public int DailyActivePoints = 0;
        public int[] QuestProgress = { 0, 0, 0, 0, 0 };
        public bool[] QuestClaimed = { false, false, false, false, false };
        public bool[] ActiveChestClaimed = { false, false, false, false, false };
        // v0.8.0 奖杯之路 6 节点领取标记 + 军需商店今日限购标记 + 九州领地挂机产出累计
        public bool[] TrophyMilestonesClaimed = { false, false, false, false, false, false };
        public bool[] ShopBoughtToday = { false, false, false, false, false, false };
        public int IdleTerritoryClaimableWood = 45;
        public int IdleTerritoryClaimableCoins = 90;

        public void EnsureInitialized()
        {
            CardLevels = EnsureIntArray(CardLevels, 6, 1);
            CardRuneLevels = EnsureIntArray(CardRuneLevels, 6, 0);
            RelicLevels = EnsureIntArray(RelicLevels, 3, 1);
            if (ChestSlots == null || ChestSlots.Length < 4)
            {
                var old = ChestSlots;
                ChestSlots = new[] { 3, 1, 0, 0 };
                if (old != null)
                    for (int i = 0; i < Math.Min(old.Length, 4); i++)
                        ChestSlots[i] = Math.Max(0, old[i]);
            }
            QuestProgress = EnsureIntArray(QuestProgress, 5, 0);
            QuestClaimed = EnsureBoolArray(QuestClaimed, 5);
            ActiveChestClaimed = EnsureBoolArray(ActiveChestClaimed, 5);
            TrophyMilestonesClaimed = EnsureBoolArray(TrophyMilestonesClaimed, 6);
            ShopBoughtToday = EnsureBoolArray(ShopBoughtToday, 6);
            EquippedRelic = Math.Max(0, Math.Min(2, EquippedRelic));
        }

        static int[] EnsureIntArray(int[] arr, int len, int defVal)
        {
            if (arr != null && arr.Length >= len) return arr;
            var res = new int[len];
            for (int i = 0; i < len; i++) res[i] = (arr != null && i < arr.Length) ? arr[i] : defVal;
            return res;
        }

        static bool[] EnsureBoolArray(bool[] arr, int len)
        {
            if (arr != null && arr.Length >= len) return arr;
            var res = new bool[len];
            if (arr != null) for (int i = 0; i < Math.Min(arr.Length, len); i++) res[i] = arr[i];
            return res;
        }

        public int GetCardRuneLevel(int cardIdx)
        {
            EnsureInitialized();
            if (cardIdx < 0 || cardIdx >= CardRuneLevels.Length) return 0;
            return Math.Max(0, Math.Min(5, CardRuneLevels[cardIdx]));
        }

        public int GetCardRuneUpgradeCost(int cardIdx) => 20 + GetCardRuneLevel(cardIdx) * 18;

        public bool CanUpgradeCardRune(int cardIdx) => GetCardRuneLevel(cardIdx) < 5 && Runes >= GetCardRuneUpgradeCost(cardIdx);

        public bool TryUpgradeCardRune(int cardIdx)
        {
            EnsureInitialized();
            if (!CanUpgradeCardRune(cardIdx)) return false;
            Runes -= GetCardRuneUpgradeCost(cardIdx);
            CardRuneLevels[cardIdx] = Math.Min(5, CardRuneLevels[cardIdx] + 1);
            AddQuestProgress(3, 1);
            return true;
        }

        public int GetRelicLevel(int idx)
        {
            EnsureInitialized();
            if (idx < 0 || idx >= RelicLevels.Length) return 1;
            return Math.Max(1, Math.Min(10, RelicLevels[idx]));
        }

        public int GetRelicUpgradeCost(int idx) => 25 + (GetRelicLevel(idx) - 1) * 20;

        public bool CanUpgradeRelic(int idx) => GetRelicLevel(idx) < 10 && Runes >= GetRelicUpgradeCost(idx);

        public bool TryUpgradeRelic(int idx)
        {
            EnsureInitialized();
            if (!CanUpgradeRelic(idx)) return false;
            Runes -= GetRelicUpgradeCost(idx);
            RelicLevels[idx] = Math.Min(10, RelicLevels[idx] + 1);
            return true;
        }

        public RelicId ActiveRelicId => (RelicId)Math.Max(0, Math.Min(2, EquippedRelic));

        public float RelicAtkAura
        {
            get
            {
                EnsureInitialized();
                float bonus = 0f;
                for (int i = 0; i < GameDefs.Relics.Length; i++)
                    bonus += GetRelicLevel(i) * GameDefs.Relics[i].AtkBonusPerLv;
                return 1f + bonus;
            }
        }

        public float RelicHpAura
        {
            get
            {
                EnsureInitialized();
                float bonus = 0f;
                for (int i = 0; i < GameDefs.Relics.Length; i++)
                    bonus += GetRelicLevel(i) * GameDefs.Relics[i].HpBonusPerLv;
                return 1f + bonus;
            }
        }

        public void AddQuestProgress(int questIdx, int delta)
        {
            EnsureInitialized();
            if (questIdx < 0 || questIdx >= QuestProgress.Length || delta <= 0) return;
            QuestProgress[questIdx] += delta;
        }

        public bool CanClaimQuest(int questIdx)
        {
            EnsureInitialized();
            if (questIdx < 0 || questIdx >= GameDefs.DailyQuests.Length) return false;
            return !QuestClaimed[questIdx] && QuestProgress[questIdx] >= GameDefs.DailyQuests[questIdx].Target;
        }

        public bool TryClaimQuest(int questIdx)
        {
            if (!CanClaimQuest(questIdx)) return false;
            var q = GameDefs.DailyQuests[questIdx];
            QuestClaimed[questIdx] = true;
            DailyActivePoints = Math.Min(100, DailyActivePoints + q.ActivePoints);
            Coins += q.RewardCoins;
            Runes += q.RewardRunes;
            JadeGems += q.RewardGems;
            return true;
        }

        public bool CanClaimActiveChest(int tierIdx)
        {
            EnsureInitialized();
            if (tierIdx < 0 || tierIdx >= 5) return false;
            int req = (tierIdx + 1) * 20;
            return !ActiveChestClaimed[tierIdx] && DailyActivePoints >= req;
        }

        public bool TryClaimActiveChest(int tierIdx, out int c, out int r, out int g)
        {
            c = r = g = 0;
            if (!CanClaimActiveChest(tierIdx)) return false;
            ActiveChestClaimed[tierIdx] = true;
            c = 80 + tierIdx * 45;
            r = 15 + tierIdx * 10;
            g = 20 + tierIdx * 15;
            Coins += c; Runes += r; JadeGems += g;
            return true;
        }

        public bool HasAnyClaimableQuestOrChest()
        {
            EnsureInitialized();
            for (int i = 0; i < GameDefs.DailyQuests.Length; i++) if (CanClaimQuest(i)) return true;
            for (int i = 0; i < 5; i++) if (CanClaimActiveChest(i)) return true;
            return false;
        }

        public bool CanClaimTrophyMilestone(int idx)
        {
            EnsureInitialized();
            if (idx < 0 || idx >= GameDefs.TrophyMilestones.Length) return false;
            return !TrophyMilestonesClaimed[idx] && Trophies >= GameDefs.TrophyMilestones[idx].RequiredTrophies;
        }

        public bool TryClaimTrophyMilestone(int idx)
        {
            if (!CanClaimTrophyMilestone(idx)) return false;
            var m = GameDefs.TrophyMilestones[idx];
            TrophyMilestonesClaimed[idx] = true;
            Coins += m.Coins; Wood += m.Wood; Runes += m.Runes; JadeGems += m.Gems;
            return true;
        }

        public bool HasAnyClaimableTrophyMilestone()
        {
            EnsureInitialized();
            for (int i = 0; i < GameDefs.TrophyMilestones.Length; i++)
                if (CanClaimTrophyMilestone(i)) return true;
            return false;
        }

        public bool TryBuyShopOffer(int idx, out string msg)
        {
            EnsureInitialized();
            msg = "";
            if (idx < 0 || idx >= GameDefs.ShopOffers.Length) return false;
            var o = GameDefs.ShopOffers[idx];
            if (ShopBoughtToday[idx] && o.CostCurrency != 2) { msg = "今日已领取/售罄，明日刷新！"; return false; }
            if (o.CostCurrency == 1 && Coins < o.CostAmount) { msg = "金币不足！"; return false; }
            if (o.CostCurrency == 2 && JadeGems < o.CostAmount) { msg = "玉璧不足，完成每日军务与奖杯之路可免费获取！"; return false; }
            if (o.CostCurrency == 1) Coins -= o.CostAmount;
            else if (o.CostCurrency == 2) JadeGems -= o.CostAmount;
            if (o.CostCurrency != 2) ShopBoughtToday[idx] = true;
            Coins += o.GiveCoins; Wood += o.GiveWood; Runes += o.GiveRunes; JadeGems += o.GiveGems;
            msg = $"购买【{o.Title}】成功！";
            return true;
        }

        public bool TryClaimIdleTerritory(bool doubled, out int woodGain, out int coinGain)
        {
            EnsureInitialized();
            woodGain = IdleTerritoryClaimableWood * (doubled ? 2 : 1);
            coinGain = IdleTerritoryClaimableCoins * (doubled ? 2 : 1);
            if (woodGain <= 0 && coinGain <= 0) return false;
            Wood += woodGain;
            Coins += coinGain;
            IdleTerritoryClaimableWood = 0;
            IdleTerritoryClaimableCoins = 0;
            return true;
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
            AddQuestProgress(3, 1);
            return true;
        }

        public float GetUnitLevelMult(UnitKind kind)
        {
            int idx = kind == UnitKind.ShuSpear ? 0
                    : kind == UnitKind.ShuArcher ? 1
                    : kind == UnitKind.ShuGuanYu ? 2
                    : kind == UnitKind.ShuZhaoYun ? 3 : -1;
            if (idx < 0) return 1f;
            // 卡牌等级 + 兵法符文槽（每级额外 +4% 实战属性！）
            return 1f + (GetCardLevel(idx) - 1) * 0.05f + GetCardRuneLevel(idx) * 0.04f;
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
            if (tier >= 3)      { coinsGain = 260; woodGain = 120; Runes += 28; chestName = "鎏金虎符匣"; }
            else if (tier == 2) { coinsGain = 175; woodGain = 85;  Runes += 18; chestName = "白银玉匣"; }
            else                { coinsGain = 120; woodGain = 55;  Runes += 12; chestName = "青铜军匣"; }
            Coins += coinsGain;
            Wood += woodGain;
            return true;
        }

        public string RankName => GameDefs.RankNameFor(Trophies);
        public int Power
        {
            get
            {
                EnsureInitialized();
                int cardBonus = 0;
                for (int i = 0; i < CardLevels.Length; i++)
                    cardBonus += Math.Max(0, CardLevels[i] - 1) * 65 + Math.Max(0, CardRuneLevels[i]) * 40;
                int relicBonus = 0;
                for (int i = 0; i < RelicLevels.Length; i++)
                    relicBonus += Math.Max(0, RelicLevels[i] - 1) * 55;
                return 1200 + TerritoryTilesUnlocked * 45 + MatchesWon * 35 + cardBonus + relicBonus;
            }
        }

        // 九州领地六边形 + 主公宝物永久局内光环
        public float TerritoryAtkMultiplier => (1f + TerritoryTilesUnlocked * 0.035f) * RelicAtkAura;
        public float TerritoryHpMultiplier => (1f + TerritoryTilesUnlocked * 0.035f) * RelicHpAura;
        public int TerritoryGoldBonus => TerritoryTilesUnlocked * 2;
        public int NextTerritoryWoodCost => 80 + TerritoryTilesUnlocked * 45;

        public bool TryUnlockTerritoryTile()
        {
            int cost = NextTerritoryWoodCost;
            if (Wood < cost || TerritoryTilesUnlocked >= 24) return false;
            Wood -= cost;
            TerritoryTilesUnlocked++;
            IdleTerritoryClaimableWood += 12;
            IdleTerritoryClaimableCoins += 24;
            AddQuestProgress(4, 1);
            return true;
        }
    }

    public static class GameDefs
    {
        // v0.8.0 爽快公平金币成长曲线（告别等待发呆，同时保持策略决策重量感）：
        // 基础被动 2.2 金/秒 + 每座粮仓 5.0 秒产出 12 金（+2.4 金/秒），开局 100 金可直接连造 2 座建筑，
        // 起始 4.6 金/秒（~10.8s 一座），2 仓 7.0/秒（~7.1s），3 仓 9.4/秒（~5.3s）！
        public const float BasePassiveGoldPerSec = 2.2f;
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
            // v0.8.0 真正公平、有成就感的梯度难度曲线（绝无 +39% 敌军属性作弊，彻底根治「总是打不过」痛点！）：
            // - 竞技场一·中原逐鹿：0.94 对等友好（前两局新手保护自动 0.85），AI 决策 5.2s，普通玩家轻松爽赢建立信心！
            // - 竞技场二·长坂双丘：1.02 公平对抗，AI 决策 4.1s，需要合理造粮仓与 2★ 合营！
            // - 竞技场三·赤壁浅滩：1.10 进阶硬仗，AI 决策 3.25s，检验运营与大招时机！
            new StageDef(0, "竞技场一", "中原逐鹿", "广袤平川 · 新手公平战", 180f, 100, 5.20f, 0.94f, 95, 220, 0),
            new StageDef(1, "竞技场二", "长坂双丘", "宽谷绞杀 · 公平对决", 180f, 100, 4.10f, 1.02f, 135, 320, 1),
            new StageDef(2, "竞技场三", "赤壁浅滩", "东湾合围 · 强敌试炼", 180f, 100, 3.25f, 1.10f, 180, 450, 2),
        };

        public static readonly RelicDef[] Relics =
        {
            new RelicDef(RelicId.RedCliffFireShips, "赤壁火船", "爆发·清场", Rarity.Epic, "icon_fireship",
                "五艘烈焰火船横扫前线，重创全敌并强翻 3 格领地！", "全局光环：全军攻击 +3%/级", 0.03f, 0.01f),
            new RelicDef(RelicId.QingNangWood, "青囊回春木", "续航·爆兵", Rarity.Rare, "icon_wood",
                "全城建筑与士兵回复 55% 血量，未来 10 秒产兵速度翻倍！", "全局光环：全军血量 +3%/级", 0.01f, 0.03f),
            new RelicDef(RelicId.EightTrigrams, "诸葛八卦阵", "神迹·奇兵", Rarity.Legendary, "icon_territory",
                "八卦神雷震损全部敌军 45% 血量，并在前线空降 1 座史诗关羽营！", "全局光环：全军攻血 +2%/级", 0.02f, 0.02f),
        };

        public static readonly DailyQuestDef[] DailyQuests =
        {
            new DailyQuestDef(0, "参与 1 场联机占城对战", 1, 20, 120, 15, 20),
            new DailyQuestDef(1, "单局或累计建造 8 座沙盘建筑", 8, 20, 140, 15, 20),
            new DailyQuestDef(2, "触发 1 次【合营 2★】兵营升星", 1, 20, 160, 20, 25),
            new DailyQuestDef(3, "在牌库升级 1 次武将或兵法符文", 1, 20, 140, 20, 25),
            new DailyQuestDef(4, "在九州领地拓土 1 格六边形疆域", 1, 20, 180, 25, 30),
        };

        public static readonly TrophyMilestoneDef[] TrophyMilestones =
        {
            new TrophyMilestoneDef(0, 1000, "初出茅庐", 180,  80, 25, 40),
            new TrophyMilestoneDef(1, 1050, "崭露头角", 260, 110, 35, 50),
            new TrophyMilestoneDef(2, 1120, "黄金都督", 380, 150, 50, 80),
            new TrophyMilestoneDef(3, 1250, "连战连捷", 480, 190, 65, 100),
            new TrophyMilestoneDef(4, 1400, "铂金大将", 650, 260, 90, 140),
            new TrophyMilestoneDef(5, 1700, "钻石都护", 980, 380, 130, 220),
        };

        public static readonly ShopOfferDef[] ShopOffers =
        {
            new ShopOfferDef(0, "每日免费军饷", "每日签到福利，免费领金币与残卷", "icon_coin", 0, 0, 160, 40, 20, 15),
            new ShopOfferDef(1, "兵法残卷礼袋", "金币超值兑换残卷，强符文升宝物", "icon_guide", 1, 120, 0, 0, 45, 0),
            new ShopOfferDef(2, "筑城良木补给", "金币直购海量木材，加速九州开荒", "icon_wood", 1, 150, 0, 160, 0, 0),
            new ShopOfferDef(3, "观礼军需大包", "观礼免费领全套资源，零氪必拿", "icon_chest_gold", 0, 0, 260, 90, 35, 30),
            new ShopOfferDef(4, "虎符名将卡匣", "玉璧开鎏金虎符匣，暴海量金与卷", "icon_chest_gold", 2, 60, 360, 120, 65, 0),
            new ShopOfferDef(5, "秘宝玉璧特惠", "玉璧购高阶残卷良木，战力飙升", "icon_trophy", 2, 100, 520, 240, 110, 0),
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
            new StratagemDef(StratagemId.InstantUltimate, "宝物满怒", "大招", "主公宝物大招立刻满怒，随时点击释放！", true),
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
