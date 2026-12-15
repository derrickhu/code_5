using System;
using System.Collections.Generic;

namespace SanGuo.Sim
{
    /// <summary>
    /// 《三国占城令》v1.0.0 战斗核心扩展分部类：
    /// 1. 24 卡 + 4 阵营×2 职业羁绊 + 96 真实符文属性（零假文案）；
    /// 2. 6 件主公宝物差异化主动大招（赤壁火船/青囊灵木/奇门遁甲/连环美人计/诸葛雷鼓/传国玉玺）；
    /// 3. 18 张军师肉鸽锦囊 + 广告刷新必出双金策；
    /// 4. 3★ 无双霸主合营 + 拆迁返 50% 军饷 + 盲盒防非酋保底；
    /// 5. 6 大中立战略据点 + 6 大城主 Boss 机制（3×3 真实克制计算）+ 演武场双曲正切公平封印。
    /// </summary>
    public enum TroopArchetype
    {
        Infantry = 0, // 步兵枪盾营（克骑兵 +25%）
        Archer   = 1, // 神射连弩营（克步兵/重甲 +20%）
        Cavalry  = 2, // 战马铁骑厩（克弓箭/谋士 +25%）
        Heavy    = 3, // 虎将武圣殿（高血破城重斩）
        Mage     = 4, // 奇门谋士坛（克步兵/重甲 +20% + 灼烧/窃怒）
        Warlord  = 5, // 无双霸主殿（全能传奇主帅）
    }

    public sealed partial class BattleSim
    {
        public CampaignStageDef CampaignStage { get; private set; }
        public bool IsFairArenaMode { get; private set; }
        public bool IsWeekendFairMode { get; private set; }
        public float FairArenaMult { get; private set; } = 1f;
        public SynergyState PlayerSynergy { get; private set; }
        public LandmarkKind ActiveLandmark { get; private set; } = LandmarkKind.None;
        public HexCoord LandmarkCoord { get; private set; } = new HexCoord(0, 0);
        public Faction LandmarkOwner { get; private set; } = Faction.None;
        public BossMechanicKind ActiveBossMechanic { get; private set; } = BossMechanicKind.None;
        public int UltimateCastCountInMatch { get; private set; }
        public float QingnangHealTimer { get; private set; }
        public float ThunderDrumTimer { get; private set; }
        public float HighBarracksDiscountTimer { get; private set; }
        public float DoubleGranaryTimer { get; private set; }
        public float TowerDoubleSpeedTimer { get; private set; }
        public float MoveHasteTimer { get; private set; }
        public float PlayerSiegeBonus { get; private set; }
        public bool EmergencyAirdropOffered { get; private set; }
        public bool EmergencyAirdropClaimed { get; private set; }
        public int WinStreakGoldBonus { get; private set; }
        public int ActiveWeeklyAffix { get; private set; } // 0=无, 1=疾风骤雨(移速+20%), 2=金戈铁马(骑兵+25%攻), 3=赤焰连营(灼烧翻倍)
        public bool HasFriendAssistBoost { get; private set; }
        public readonly List<StratagemDefV10> PendingStratagemsV10 = new List<StratagemDefV10>(3);

        int _playerMysteryEmptyStreak;
        bool _stage1FirstMysteryAwarded;
        float _counterPopThrottle;
        float _nextUltimatePowerMult = 1f;
        float _landmarkTickTimer;
        float _bossTickTimer;
        float _healTickTimer;
        float _burnTickTimer;
        float _landmarkGoldAccum;

        public static BattleSim CreateForCampaign(CampaignStageDef camp, PlayerProgress progress, int seed, bool revengeBoost = false)
        {
            var c = camp ?? MasterCatalog.GetCampaignStage(1);
            var stageDef = new StageDef(
                Math.Max(0, c.StageNumber - 1),
                $"第{c.StageNumber}关",
                c.Title,
                c.Subtitle,
                180f, 100,
                c.AiDecisionInterval,
                c.EnemyStatMult,
                (int)Math.Round(95f * EconomyService.GetStageEconomyScale(c.StageNumber)),
                (int)Math.Round(220f * EconomyService.GetStageEconomyScale(c.StageNumber)),
                Math.Max(0, c.ChapterIndex) % 6);
            var opp = new PvpOpponentInfo
            {
                uid = $"campaign_{c.StageNumber}",
                nickName = string.IsNullOrEmpty(c.BossName) ? $"{c.ChapterName}守将" : c.BossName,
                trophies = 950 + c.StageNumber * 30,
                rankName = c.ChapterName,
                power = c.RecommendedPower,
            };
            var sim = new BattleSim(stageDef, progress, seed, revengeBoost, false, opp, null);
            sim.CampaignStage = c;
            sim.ActiveLandmark = c.Landmark;
            sim.ActiveBossMechanic = c.BossMechanic;
            sim.IsFairArenaMode = false;
            if (c.StageNumber > 60) sim.ActiveWeeklyAffix = 1 + ((c.StageNumber - 61) % 3);
            if (progress != null && progress.FriendAssistActiveForNextMatch)
            {
                sim.HasFriendAssistBoost = true;
                sim.PlayerDmgBuff *= 1.10f;
            }
            if (c.StageNumber <= 2) sim._enemyAiTimer = 9.5f;
            if (progress != null && progress.WinStreak >= 2)
            {
                sim.WinStreakGoldBonus = Math.Min(3, progress.WinStreak) * 10;
                sim.PlayerGold += sim.WinStreakGoldBonus;
            }
            return sim;
        }

        public static BattleSim CreateForFairArena(
            int mapVariant, PlayerProgress progress, PvpOpponentInfo opponent, int seed,
            bool isLivePeer = false, List<PvpNetAction> ghosts = null, bool isWeekendFair = false)
        {
            var stageDef = GameDefs.Stages[Math.Max(0, Math.Min(GameDefs.Stages.Length - 1, mapVariant))];
            var sim = new BattleSim(stageDef, progress, seed, false, isLivePeer, opponent, ghosts);
            sim.IsFairArenaMode = true;
            sim.IsWeekendFairMode = isWeekendFair;
            sim.ActiveLandmark = mapVariant == 1 ? LandmarkKind.WarDrum : (mapVariant == 2 ? LandmarkKind.EastWindAltar : LandmarkKind.WuchaoGranary);
            sim.FairArenaMult = isWeekendFair ? 1.0f : StatAggregator.FairArenaStatMultiplier(progress != null ? progress.Power : 1200, sim.Opponent.power);
            return sim;
        }

        void InitV10Extensions()
        {
            Progress.EnsureV10Integrity();
            PlayerSynergy = StatAggregator.EvaluateSynergy(Progress);
            _playerMysteryEmptyStreak = 0;
            _nextUltimatePowerMult = 1f;
            _landmarkTickTimer = 10f;
            _bossTickTimer = 14f;
            LandmarkCoord = new HexCoord(0, 0);
            LandmarkOwner = Faction.None;
        }

        int GetEffectiveOfferCost(SlotOfferKind offer, Faction faction)
        {
            int raw = GameDefs.OfferCost(offer);
            if (faction == Faction.Player && HighBarracksDiscountTimer > 0f
                && (offer == SlotOfferKind.Barracks100 || offer == SlotOfferKind.Barracks250))
                return raw / 2;
            return raw;
        }

        int GetEquippedTowerCardIdV10()
        {
            var deck = Progress.ActiveDeck;
            int id = deck != null && deck.CardIds != null && deck.CardIds.Length > 1 ? deck.CardIds[1] : 16;
            var def = MasterCatalog.GetCard(id);
            return def.IsTower ? id : 16;
        }

        int GetStartingPlayerUnitCardIdV10()
        {
            var deck = Progress.ActiveDeck;
            int bestId = 0;
            int bestRarity = int.MaxValue;
            for (int i = 2; i < 8 && deck != null && i < deck.CardIds.Length; i++)
            {
                int cid = deck.CardIds[i];
                var def = MasterCatalog.GetCard(cid);
                if (def.IsGranary || def.IsTower) continue;
                if ((int)def.Rarity < bestRarity)
                {
                    bestRarity = (int)def.Rarity;
                    bestId = cid;
                }
            }
            return bestId;
        }

        int RollPlayerDeckCardForOfferV10(SlotOfferKind offer, HexCoord coord)
        {
            double r = _rng.NextDouble();
            Rarity tier;
            if (offer == SlotOfferKind.Barracks250)
            {
                double epicCut = IsLegendaryWaveActive ? 0.72 : 0.90;
                tier = r < epicCut ? Rarity.Epic : Rarity.Legendary;
            }
            else if (offer == SlotOfferKind.Barracks100)
            {
                double legProb = IsLegendaryWaveActive ? 0.10 : 0.02;
                tier = r < 0.48 ? Rarity.Common : (r < 0.86 ? Rarity.Rare : (r < 1.0 - legProb ? Rarity.Epic : Rarity.Legendary));
            }
            else
            {
                double legProb = IsLegendaryWaveActive ? 0.04 : 0.01;
                tier = r < 0.72 ? Rarity.Common : (r < 0.92 ? Rarity.Rare : (r < 1.0 - legProb ? Rarity.Epic : Rarity.Legendary));
            }
            return RollPlayerDeckCardByTierV10(tier, coord, allowAdjAffinity: offer != SlotOfferKind.Barracks250, allowEpicAdj: offer == SlotOfferKind.Barracks100);
        }

        int RollPlayerDeckCardByTierV10(Rarity targetTier, HexCoord coord, bool allowAdjAffinity, bool allowEpicAdj = false)
        {
            // 自然合营亲和（与敌方完全对称：50金仅亲和普通/稀有，100金可亲和史诗，绝不靠50金白嫖史诗营破坏公平！）
            if (allowAdjAffinity && _rng.NextDouble() < 0.18)
            {
                for (int d = 0; d < 6; d++)
                {
                    if (Grid.TryGetValue(coord.Neighbor(d), out var nb) && nb.Building != null &&
                        nb.Building.Faction == Faction.Player && nb.Building.Kind == BuildingKind.Barracks &&
                        nb.Building.StarLevel == 1 && nb.Building.CardId >= 0)
                    {
                        var adjDef = MasterCatalog.GetCard(nb.Building.CardId);
                        if (adjDef.Rarity <= Rarity.Rare || (allowEpicAdj && adjDef.Rarity == Rarity.Epic))
                            return nb.Building.CardId;
                    }
                }
            }

            var deck = Progress.ActiveDeck;
            var exact = new List<int>(6);
            var closest = new List<int>(6);
            int bestDist = int.MaxValue;
            for (int i = 2; i < 8 && deck != null && i < deck.CardIds.Length; i++)
            {
                int cid = deck.CardIds[i];
                var def = MasterCatalog.GetCard(cid);
                if (def.IsGranary || def.IsTower) continue;
                int dist = Math.Abs((int)def.Rarity - (int)targetTier);
                if (dist == 0) exact.Add(cid);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    closest.Clear();
                    closest.Add(cid);
                }
                else if (dist == bestDist)
                {
                    closest.Add(cid);
                }
            }
            if (exact.Count > 0) return exact[_rng.Next(exact.Count)];
            if (closest.Count > 0) return closest[_rng.Next(closest.Count)];
            return targetTier == Rarity.Legendary ? 5 : targetTier == Rarity.Epic ? 4 : targetTier == Rarity.Rare ? 2 : 0;
        }

        /// <summary>将全部 24 卡 + 敌军兵种精准映射至 6 大建筑外观与兵种克制原型（彻底消除千营一面！）。</summary>
        public static TroopArchetype ResolveTroopArchetype(int cardId, UnitKind fallbackKind)
        {
            switch (cardId)
            {
                case 0: case 1: case 6: case 12: case 18: return TroopArchetype.Infantry;
                case 2: case 7: case 13:                   return TroopArchetype.Archer;
                case 5: case 9: case 14: case 19:          return TroopArchetype.Cavalry;
                case 3: case 4: case 8:                    return TroopArchetype.Heavy;
                case 10: case 15: case 20: case 21:        return TroopArchetype.Mage;
                case 22:                                   return TroopArchetype.Warlord;
            }
            switch (fallbackKind)
            {
                case UnitKind.ShuArcher: case UnitKind.WeiArcher:   return TroopArchetype.Archer;
                case UnitKind.ShuZhaoYun: case UnitKind.WeiCavalry: return TroopArchetype.Cavalry;
                case UnitKind.ShuGuanYu: case UnitKind.WeiBoss:     return TroopArchetype.Heavy;
                default:                                            return TroopArchetype.Infantry;
            }
        }

        public static string ArchetypeShortName(TroopArchetype a)
        {
            switch (a)
            {
                case TroopArchetype.Archer:  return "弓弩";
                case TroopArchetype.Cavalry: return "铁骑";
                case TroopArchetype.Heavy:   return "重甲";
                case TroopArchetype.Mage:    return "谋士";
                case TroopArchetype.Warlord: return "无双";
                default:                     return "步盾";
            }
        }

        /// <summary>真实兵种循环克制（对标 Hex Warriors）：骑兵克远程(+25%) · 步枪克骑兵(+25%) · 弓谋克步重(+20%)！</summary>
        public static float CounterMultiplier(TroopArchetype atk, TroopArchetype def)
        {
            if (atk == TroopArchetype.Cavalry && (def == TroopArchetype.Archer || def == TroopArchetype.Mage)) return 1.25f;
            if (atk == TroopArchetype.Infantry && def == TroopArchetype.Cavalry) return 1.25f;
            if ((atk == TroopArchetype.Archer || atk == TroopArchetype.Mage) && (def == TroopArchetype.Infantry || def == TroopArchetype.Heavy)) return 1.20f;
            return 1.0f;
        }

        /// <summary>单座建筑原地花费军饷升星（1★→2★ / 2★→3★），与免费相邻 2合1 形成双轨策略成长！</summary>
        public int GetBuildingUpgradeCost(BuildingState b)
        {
            if (b == null || b.Kind == BuildingKind.Citadel || b.StarLevel >= 3) return 0;
            bool isEcoOrDef = b.Kind == BuildingKind.Granary || b.Kind == BuildingKind.Tower;
            return b.StarLevel == 1 ? (isEcoOrDef ? 75 : 80) : (isEcoOrDef ? 150 : 160);
        }

        public bool TryUpgradeBuilding(HexCoord coord, out int costGold) =>
            TryUpgradeBuildingInternal(coord, Faction.Player, true, out costGold);

        bool TryUpgradeBuildingInternal(HexCoord coord, Faction faction, bool recordOutbound, out int costGold)
        {
            costGold = 0;
            if (IsFinished) return false;
            if (!Grid.TryGetValue(coord, out var cell) || cell.Building == null) return false;
            var b = cell.Building;
            if (b.Faction != faction || b.Kind == BuildingKind.Citadel || b.StarLevel >= 3) return false;

            costGold = GetBuildingUpgradeCost(b);
            if (costGold <= 0) return false;
            float gold = faction == Faction.Player ? PlayerGold : EnemyGold;
            if (gold < costGold) return false;

            if (faction == Faction.Player) PlayerGold -= costGold;
            else EnemyGold -= costGold;

            int nextStar = b.StarLevel + 1;
            b.StarLevel = nextStar;
            b.MaxHp *= nextStar >= 3 ? 1.50f : 1.70f;
            b.Hp = b.MaxHp;
            if (b.Kind == BuildingKind.Barracks)
            {
                b.ActionInterval *= nextStar >= 3 ? 0.85f : 0.84f;
                b.ActionTimer = b.ActionInterval * 0.72f;
                if (faction == Faction.Player || _enemySpawnPaceGuard <= 0f)
                {
                    SpawnUnitFromBuilding(b);
                    if (faction == Faction.Enemy) _enemySpawnPaceGuard = 0.56f;
                }
            }
            else if (b.Kind == BuildingKind.Tower)
            {
                b.ActionInterval *= nextStar >= 3 ? 0.85f : 0.82f;
            }
            b.SpawnAnim = 1.0f;

            if (faction == Faction.Player)
            {
                MergeCountInMatch++;
                UltimateCharge = Math.Min(100f, UltimateCharge + 10f);
                if (recordOutbound) RecordLocalAction("upgrade", coord.Q, coord.R);
            }
            else
            {
                EnemyUltimateCharge = Math.Min(100f, EnemyUltimateCharge + 10f);
            }

            coord.ToWorldXZ(out float px, out float pz);
            string bName = b.Kind == BuildingKind.Granary ? "屯田粮仓"
                         : b.Kind == BuildingKind.Tower ? (b.CardId >= 0 ? MasterCatalog.GetCard(b.CardId).Name : "连弩箭塔")
                         : (b.CardId >= 0 ? MasterCatalog.GetCard(b.CardId).Name + "营" : GameDefs.Units[b.SpawnUnit].Name + "营");
            Events.Add(new SimEvent
            {
                Kind = SimEventKind.Merged2Star,
                Faction = faction,
                X = px, Z = pz,
                TargetX = px, TargetZ = pz,
                Rarity = nextStar >= 3 ? Rarity.Legendary : Rarity.Epic,
                UnitKind = b.SpawnUnit,
                BuildingKind = b.Kind,
                StarLevel = nextStar,
                CardId = b.CardId,
                Value = costGold,
                Label = $"{nextStar}★ {bName}升阶!"
            });
            RecomputeWallsAndFrontiers();
            RecountTerritory();
            return true;
        }

        /// <summary>3 种防御塔真实差异化攻击：连弩箭塔(高速点射) / 投石霹雳台(火焰范围溅射+灼烧) / 八卦雷塔(3连环闪电链+减速)！支持 1★/2★/3★ 阶跃！</summary>
        void FireTowerAttackV10(BuildingState b, float bx, float bz, UnitState target)
        {
            float lvlMult = b.Faction == Faction.Player
                ? (b.CardId >= 0 ? (1f + (Progress.GetOwnedCard(b.CardId).Level - 1) * 0.045f) : Progress.GetTowerLevelMult())
                : 1f;
            float starDmgMult = b.StarLevel >= 3 ? 2.25f : (b.StarLevel >= 2 ? 1.55f : 1.0f);
            float baseAtk = (b.Faction == Faction.Player && b.CardId >= 0) ? MasterCatalog.GetCard(b.CardId).BaseAtk : 30f;
            float dmg = baseAtk * starDmgMult * (b.Faction == Faction.Player ? Progress.TerritoryAtkMultiplier * lvlMult * PlayerDmgBuff : Stage.EnemyStatMult * EnemyDmgBuff);

            if (b.Faction == Faction.Player && b.CardId == 17)
            {
                // 投石霹雳台：火焰轰击主目标 + 半径 1.45 格内全敌军 65% AoE 溅射 + 灼烧真伤！
                SpawnProjectile(b.Faction, UnitKind.ShuArcher, 2, bx, bz, target.X, target.Z, target.Id, 0, dmg);
                for (int i = 0; i < Units.Count; i++)
                {
                    var u = Units[i];
                    if (u.Faction == b.Faction || u.Hp <= 0f) continue;
                    float dx = u.X - target.X, dz = u.Z - target.Z;
                    if (dx * dx + dz * dz <= 1.45f * 1.45f)
                    {
                        if (u.Id != target.Id) u.Hp -= dmg * 0.65f;
                        u.BurnDps = Math.Max(u.BurnDps, 14f);
                        u.BurnTimer = 2.5f;
                        u.HitFlash = 0.8f;
                    }
                }
            }
            else if (b.Faction == Faction.Player && b.CardId == 23)
            {
                // 八卦雷塔：3 连环闪电链同时电击最多 3 名敌军并施加 18% 减速！
                int chains = 0;
                for (int i = 0; i < Units.Count && chains < 3; i++)
                {
                    var u = Units[i];
                    if (u.Faction == b.Faction || u.Hp <= 0f) continue;
                    float dx = u.X - bx, dz = u.Z - bz;
                    if (dx * dx + dz * dz <= 4.3f * 4.3f)
                    {
                        float chainDmg = dmg * (chains == 0 ? 1.0f : 0.72f);
                        SpawnProjectile(b.Faction, UnitKind.ShuArcher, 2, bx, bz, u.X, u.Z, u.Id, 0, chainDmg);
                        u.MoveSpeed = Math.Max(0.45f, u.MoveSpeed * 0.86f);
                        chains++;
                    }
                }
                if (chains > 0) UltimateCharge = Math.Min(100f, UltimateCharge + chains * 1.8f);
            }
            else
            {
                SpawnProjectile(b.Faction, b.Faction == Faction.Player ? UnitKind.ShuArcher : UnitKind.WeiArcher, 1, bx, bz, target.X, target.Z, target.Id, 0, dmg);
            }
        }

        /// <summary>局内可选 IAA 紧急军饷空投（每局限 1 次，永不弹窗打断玩家，纯可选点击：+120 军饷 + 12 秒全营倍兵！）。</summary>
        public bool TryClaimEmergencyAirdropViaAd()
        {
            if (IsFinished || EmergencyAirdropClaimed) return false;
            EmergencyAirdropClaimed = true;
            EmergencyAirdropOffered = true;
            PlayerGold += 120f;
            DoubleSpawnTimer = Math.Max(DoubleSpawnTimer, 12f);
            Events.Add(new SimEvent
            {
                Kind = SimEventKind.StratagemApplied,
                Faction = Faction.Player,
                X = 0f, Z = -1.2f,
                Value = 120,
                Label = "紧急军饷空投 +120金 · 倍兵12s！"
            });
            return true;
        }

        /// <summary>拆迁己方低阶兵营或粮仓，返还 50% 军饷并立即腾出前线战略格（根治原版 P3 痛点！）。</summary>
        public bool TryDemolishBuilding(HexCoord coord, out int refundGold)
        {
            refundGold = 0;
            if (IsFinished || (IsPausedForStratagem && !IsLivePeerPvp)) return false;
            if (!Grid.TryGetValue(coord, out var cell) || cell.Building == null) return false;
            var b = cell.Building;
            if (b.Faction != Faction.Player || b.Kind == BuildingKind.Citadel) return false;
            if (PlayerBuildingCount <= 2) return false; // 至少保留主城+1建筑防误拆自杀

            refundGold = b.Kind == BuildingKind.Granary || b.Kind == BuildingKind.Tower ? 25 : (b.StarLevel >= 2 ? 50 : 25);
            Buildings.Remove(b);
            cell.Building = null;
            PlayerGold += refundGold;
            RecomputeWallsAndFrontiers();
            RecountTerritory();
            coord.ToWorldXZ(out float x, out float z);
            Events.Add(new SimEvent { Kind = SimEventKind.CoinHarvested, Faction = Faction.Player, X = x, Z = z, Value = refundGold, Label = $"拆迁返饷 +{refundGold}" });
            return true;
        }

        void TickV10Systems(float dt)
        {
            if (QingnangHealTimer > 0f) QingnangHealTimer = Math.Max(0f, QingnangHealTimer - dt);
            if (ThunderDrumTimer > 0f) ThunderDrumTimer = Math.Max(0f, ThunderDrumTimer - dt);
            if (HighBarracksDiscountTimer > 0f) HighBarracksDiscountTimer = Math.Max(0f, HighBarracksDiscountTimer - dt);
            if (DoubleGranaryTimer > 0f) DoubleGranaryTimer = Math.Max(0f, DoubleGranaryTimer - dt);
            if (TowerDoubleSpeedTimer > 0f) TowerDoubleSpeedTimer = Math.Max(0f, TowerDoubleSpeedTimer - dt);
            if (MoveHasteTimer > 0f) MoveHasteTimer = Math.Max(0f, MoveHasteTimer - dt);

            // 1. 青囊灵木 10s 全局回血光环
            if (_counterPopThrottle > 0f) _counterPopThrottle = Math.Max(0f, _counterPopThrottle - dt);
            if (QingnangHealTimer > 0f)
            {
                _healTickTimer += dt;
                if (_healTickTimer >= 1.0f)
                {
                    _healTickTimer -= 1.0f;
                    for (int i = 0; i < Units.Count; i++)
                        if (Units[i].Faction == Faction.Player)
                            Units[i].Hp = Math.Min(Units[i].MaxHp, Units[i].Hp + Units[i].MaxHp * 0.08f);
                    for (int i = 0; i < Buildings.Count; i++)
                        if (Buildings[i].Faction == Faction.Player)
                            Buildings[i].Hp = Math.Min(Buildings[i].MaxHp, Buildings[i].Hp + Buildings[i].MaxHp * 0.04f);
                }
            }

            // 2. 灼烧真伤持续跳字（完全无视 IronArmor 物理减伤！）
            _burnTickTimer += dt;
            if (_burnTickTimer >= 0.5f)
            {
                _burnTickTimer -= 0.5f;
                for (int i = 0; i < Units.Count; i++)
                {
                    var u = Units[i];
                    if (u.BurnTimer <= 0f || u.BurnDps <= 0f) continue;
                    u.BurnTimer = Math.Max(0f, u.BurnTimer - 0.5f);
                    float trueDmg = u.BurnDps * 0.5f;
                    if (u.Faction == Faction.Enemy && ActiveBossMechanic == BossMechanicKind.IronArmor)
                        trueDmg *= 1.55f; // 东吴灼烧真伤精准克制许褚玄铁金身！
                    u.Hp -= trueDmg;
                    u.HitFlash = 0.6f;
                }
            }

            // 3. 诸葛雷鼓 + 蜀汉羁绊产兵额外加速推进（在常规公平天梯对阵中仅当玩家激活自定义多阵营策略或战役模式时叠加，保证 Arena 1 中等拉锯 50–75%！）
            float extraSpawnRate = (ThunderDrumTimer > 0f ? 0.55f : 0f)
                                 + (CampaignStage != null || IsFairArenaMode ? (PlayerSynergy.SpawnSpeedMult - 1f) : 0f);
            if (extraSpawnRate > 0.01f)
            {
                for (int i = 0; i < Buildings.Count; i++)
                {
                    var b = Buildings[i];
                    if (b.Faction == Faction.Player && b.Kind == BuildingKind.Barracks)
                        b.ActionTimer += dt * extraSpawnRate;
                    else if (b.Faction == Faction.Player && b.Kind == BuildingKind.Granary && DoubleGranaryTimer > 0f)
                        b.ActionTimer += dt;
                    else if (b.Faction == Faction.Player && b.Kind == BuildingKind.Tower && TowerDoubleSpeedTimer > 0f)
                        b.ActionTimer += dt;
                }
            }

            // 4. 中立战略据点（(0,0) 中心夺格实时生效 + 占领易主震撼事件！全 6 章均激活战略争夺）
            if (ActiveLandmark != LandmarkKind.None)
            {
                if (Grid.TryGetValue(LandmarkCoord, out var lc) && lc.Owner != LandmarkOwner)
                {
                    LandmarkOwner = lc.Owner;
                    if (LandmarkOwner != Faction.None)
                    {
                        LandmarkCoord.ToWorldXZ(out float lx, out float lz);
                        Events.Add(new SimEvent
                        {
                            Kind = SimEventKind.LandmarkCaptured,
                            Faction = LandmarkOwner,
                            X = lx, Z = lz,
                            Label = LandmarkOwner == Faction.Player ? "★ 我军占领中立战略据点！" : "⚠ 敌军抢占中立战略据点！"
                        });
                    }
                }

                if (LandmarkOwner != Faction.None)
                {
                    if (ActiveLandmark == LandmarkKind.LotusPond)
                    {
                        _landmarkGoldAccum += dt * 1.8f;
                        if (_landmarkGoldAccum >= 1f)
                        {
                            float g = (float)Math.Floor(_landmarkGoldAccum);
                            _landmarkGoldAccum -= g;
                            if (LandmarkOwner == Faction.Player) PlayerGold += g;
                            else EnemyGold += g;
                        }
                        if (LandmarkOwner == Faction.Player) UltimateCharge = Math.Min(100f, UltimateCharge + dt * 0.8f);
                        else EnemyUltimateCharge = Math.Min(100f, EnemyUltimateCharge + dt * 0.8f);
                    }
                    else if (ActiveLandmark == LandmarkKind.WuchaoGranary)
                    {
                        _landmarkGoldAccum += dt * 4.0f;
                        if (_landmarkGoldAccum >= 1f)
                        {
                            float g = (float)Math.Floor(_landmarkGoldAccum);
                            _landmarkGoldAccum -= g;
                            if (LandmarkOwner == Faction.Player) PlayerGold += g;
                            else EnemyGold += g;
                        }
                    }
                    else if (ActiveLandmark == LandmarkKind.SevenStarLamp)
                    {
                        if (LandmarkOwner == Faction.Player) UltimateCharge = Math.Min(100f, UltimateCharge + dt * 2.4f);
                        else EnemyUltimateCharge = Math.Min(100f, EnemyUltimateCharge + dt * 2.4f);
                    }
                    else if (ActiveLandmark == LandmarkKind.EastWindAltar)
                    {
                        _landmarkTickTimer -= dt;
                        if (_landmarkTickTimer <= 0f)
                        {
                            _landmarkTickTimer = 14f;
                            Faction targetFac = LandmarkOwner == Faction.Player ? Faction.Enemy : Faction.Player;
                            for (int i = 0; i < Units.Count; i++)
                            {
                                if (Units[i].Faction == targetFac)
                                {
                                    Units[i].BurnDps = Math.Max(Units[i].BurnDps, 24f);
                                    Units[i].BurnTimer = 4.0f;
                                }
                            }
                        }
                    }
                }
            }

            // 5. 6 大城主 Boss 周期专属机制（3×3 克制闭环）
            if (ActiveBossMechanic != BossMechanicKind.None)
            {
                _bossTickTimer -= dt;
                if (_bossTickTimer <= 0f)
                {
                    switch (ActiveBossMechanic)
                    {
                        case BossMechanicKind.ShieldWall:
                            _bossTickTimer = 22f;
                            for (int i = 0; i < Buildings.Count; i++)
                                if (Buildings[i].Faction == Faction.Enemy) Buildings[i].ShieldHp += 220f;
                            for (int i = 0; i < Units.Count; i++)
                                if (Units[i].Faction == Faction.Enemy) Units[i].ShieldHp += 120f;
                            Events.Add(new SimEvent { Kind = SimEventKind.StratagemApplied, Faction = Faction.Enemy, Label = "⚠ 曹仁发动【玄铁壁垒】全军加护盾！" });
                            break;
                        case BossMechanicKind.CavalryRush:
                            _bossTickTimer = 20f;
                            for (int k = 0; k < 2; k++)
                                SpawnUnitDirect(new HexCoord(k == 0 ? -1 : 1, 3), Faction.Enemy, UnitKind.WeiCavalry, 1);
                            Events.Add(new SimEvent { Kind = SimEventKind.StratagemApplied, Faction = Faction.Enemy, Label = "⚠ 夏侯渊发动【奔雷突袭】双骑奇袭！" });
                            break;
                        case BossMechanicKind.GoldFlood:
                            _bossTickTimer = 18f;
                            EnemyGold += 60f;
                            Events.Add(new SimEvent { Kind = SimEventKind.StratagemApplied, Faction = Faction.Enemy, Label = "⚠ 袁绍发动【粮山钱海】军饷 +60！" });
                            break;
                        case BossMechanicKind.UnstoppableCleave:
                            _bossTickTimer = 18f;
                            for (int i = 0; i < Units.Count; i++)
                                if (Units[i].Faction == Faction.Player && Units[i].Z >= -2.5f)
                                    Units[i].Hp -= 68f * Stage.EnemyStatMult;
                            Events.Add(new SimEvent { Kind = SimEventKind.StratagemApplied, Faction = Faction.Enemy, Label = "⚠ 吕布发动【方天狂扫】横扫前排！" });
                            break;
                        case BossMechanicKind.FrostDrain:
                            _bossTickTimer = 20f;
                            UltimateCharge = Math.Max(0f, UltimateCharge - 12f);
                            Events.Add(new SimEvent { Kind = SimEventKind.StratagemApplied, Faction = Faction.Enemy, Label = "⚠ 司马懿发动【冰雷封阵】窃取怒气！" });
                            break;
                        default:
                            _bossTickTimer = 25f;
                            break;
                    }
                }
            }

            // 6. 局内高意图 IAA 紧急空投提示（仅当 42s 后且处于劣势或军饷见底，绝不暂停、纯可选！）
            if (!EmergencyAirdropOffered && !EmergencyAirdropClaimed && !IsLivePeerPvp && ElapsedTime >= 42f && RemainingTime >= 35f)
            {
                if (EnemyTileCount >= PlayerTileCount + 5 || (PlayerGold < 28f && ElapsedTime >= 65f))
                {
                    EmergencyAirdropOffered = true;
                    Events.Add(new SimEvent
                    {
                        Kind = SimEventKind.EmergencyAirdropReady,
                        Faction = Faction.Player,
                        Label = "紧急军饷空投已就绪！"
                    });
                }
            }
        }

        /// <summary>执行非火船的 5 件主公宝物差异化主动大招（火船沿用原版 5 船 V 字编队）。</summary>
        bool TryCastNonFireshipArtifactV10()
        {
            ArtifactId aid = (ArtifactId)Math.Max(0, Math.Min(MasterCatalog.Artifacts.Length - 1, Progress.ActiveArtifactId));
            if (aid == ArtifactId.ChibiFireship) return false;

            float powerMult = _nextUltimatePowerMult;
            _nextUltimatePowerMult = 1f;
            var adef = MasterCatalog.GetArtifact(aid);

            switch (aid)
            {
                case ArtifactId.QingnangWood:
                    QingnangHealTimer = 10f * powerMult;
                    for (int i = 0; i < Units.Count; i++)
                        if (Units[i].Faction == Faction.Player)
                            Units[i].Hp = Math.Min(Units[i].MaxHp, Units[i].Hp + Units[i].MaxHp * 0.36f);
                    break;
                case ArtifactId.QimenTeleport:
                    HexCoord drop = FindBestFrontlineEmptyHex(Faction.Enemy);
                    for (int k = 0; k < 4; k++)
                        SpawnUnitDirect(drop, Faction.Player, k == 0 ? UnitKind.ShuZhaoYun : UnitKind.ShuGuanYu, 2);
                    break;
                case ArtifactId.CharmScheme:
                    int converted = 0;
                    for (int i = 0; i < Units.Count && converted < 4; i++)
                    {
                        var u = Units[i];
                        if (u.Faction != Faction.Enemy) continue;
                        u.Faction = Faction.Player;
                        u.Hp = u.MaxHp;
                        u.Kind = u.IsRanged ? UnitKind.ShuArcher : UnitKind.ShuGuanYu;
                        converted++;
                    }
                    break;
                case ArtifactId.ZhugeThunderDrum:
                    ThunderDrumTimer = 12f * powerMult;
                    break;
                case ArtifactId.ImperialSeal:
                    PlayerGold += 160f * powerMult;
                    for (int i = 0; i < Buildings.Count; i++)
                    {
                        var b = Buildings[i];
                        if (b.Faction == Faction.Player && b.Kind == BuildingKind.Barracks && b.StarLevel == 1)
                        {
                            b.StarLevel = 2;
                            b.MaxHp *= 1.85f;
                            b.Hp = b.MaxHp;
                            break;
                        }
                    }
                    for (int i = 0; i < Units.Count; i++)
                        if (Units[i].Faction == Faction.Enemy) Units[i].Hp -= 120f * powerMult;
                    break;
            }

            Events.Add(new SimEvent
            {
                Kind = SimEventKind.UltimateCast,
                Faction = Faction.Player,
                X = 0f, Z = 1.2f,
                ArtifactId = aid,
                Label = $"{adef.Name}·{adef.ActiveTitle}!"
            });
            RecountTerritory();
            CheckVictory();
            return true;
        }

        int ResolveCardIdForPlayerUnit(UnitKind kind)
        {
            var deck = Progress.ActiveDeck;
            for (int i = 2; i < deck.CardIds.Length; i++)
            {
                var def = MasterCatalog.GetCard(deck.CardIds[i]);
                if (def.VisualUnitKind == kind) return def.Id;
            }
            return kind == UnitKind.ShuZhaoYun ? 5 : kind == UnitKind.ShuGuanYu ? 4 : kind == UnitKind.ShuArcher ? 2 : 0;
        }

        void ApplyV10UnitModifiersOnSpawn(BuildingState b, UnitState u)
        {
            if (b.Faction != Faction.Player) return;

            int cid = b.CardId >= 0 ? b.CardId : ResolveCardIdForPlayerUnit(b.SpawnUnit);
            u.CardId = cid;
            var cdef = MasterCatalog.GetCard(cid);

            // 1. 公平演武战力封印压缩
            if (IsFairArenaMode)
            {
                u.Attack *= FairArenaMult;
                u.MaxHp *= FairArenaMult;
                u.Hp = u.MaxHp;
            }

            // 2. 4 阵营 × 2 职业羁绊真实加成（在战役与公平演武模式完整生效，与敌方成长对等博弈）
            bool applySynergy = CampaignStage != null || IsFairArenaMode;
            if (applySynergy && !u.IsRanged)
            {
                u.MoveSpeed *= PlayerSynergy.MeleeSpeedMult;
                u.SiegeBonusPct += (PlayerSynergy.MeleeSiegeMult - 1f);
                if (PlayerSynergy.WeiTier >= 2) u.ShieldHp += u.MaxHp * 0.14f;
            }
            else if (applySynergy && u.IsRanged)
            {
                u.Range += PlayerSynergy.RangedRangeAdd;
                u.AttackCd /= PlayerSynergy.RangedAtkSpdMult;
            }
            if (QingnangHealTimer > 0f || (ActiveLandmark == LandmarkKind.WarDrum && LandmarkOwner == Faction.Player))
                u.AttackCd *= 0.85f;
            if (MoveHasteTimer > 0f || (ActiveLandmark == LandmarkKind.HulaoBeacon && LandmarkOwner == Faction.Player))
                u.MoveSpeed *= 1.22f;

            // 3. 单卡 4 档符文真实属性注入（0 假文案！）
            float rHp = StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.HpPct);
            float rAtk = StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.AtkPct);
            float rSpd = StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.MoveSpdPct);
            float rShield = StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.ShieldOnSpawnPct);
            u.MaxHp *= (1f + rHp);
            u.Hp = u.MaxHp;
            u.Attack *= (1f + rAtk);
            u.MoveSpeed *= (1f + rSpd);
            u.Range += StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.RangeBonus);
            u.ShieldHp += u.MaxHp * rShield;
            u.ReflectPct = StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.ReflectDmgPct) + (PlayerSynergy.WeiTier >= 1 ? 0.12f * PlayerSynergy.WeiTier : 0f);
            u.ArmorPiercePct = StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.ArmorPiercePct);
            u.SiegeBonusPct += StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.SiegeBonusPct) + PlayerSiegeBonus;
            u.LifestealPct = StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.LifestealPct);
            u.CritChancePct = StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.CritChancePct)
                            + (ThunderDrumTimer > 0f ? 0.30f : 0f)
                            + (applySynergy && PlayerSynergy.ShuTier >= 2 ? 0.14f : 0f);
            u.GoldOnHitChance = StatAggregator.GetCardRuneValue(Progress, cid, RuneEffectKind.GoldOnHitChance);

            // 曹魏铁壁/东吴火谋/白毦亲卫自带职业标志特性 + 初始特技冷却错峰 + 军衔殿堂光环
            if (cdef.Id == 1) u.ShieldHp += u.MaxHp * 0.20f;
            if (cdef.Camp == CampKind.Wu && PlayerSynergy.WuTier >= 1) u.BurnDps += 10f * PlayerSynergy.WuTier;
            if (HasFriendAssistBoost) { u.MaxHp *= 1.10f; u.Hp = u.MaxHp; }
            if (ActiveWeeklyAffix == 2 && ResolveTroopArchetype(cid, u.Kind) == TroopArchetype.Cavalry) u.Attack *= 1.25f;
            u.SkillCooldown = 1.6f + (float)_rng.NextDouble() * 1.4f;
        }

        /// <summary>将全部 24 卡 + 敌方精锐映射至 8 种局内可视主动特技（彻底告别白板平 A 数值怪！）。</summary>
        public static HeroSkillKind ResolveHeroSkillKind(int cardId, UnitKind fallbackKind)
        {
            switch (cardId)
            {
                case 4:  return HeroSkillKind.QinglongCleave;   // 武圣关羽：青龙扇形顺劈
                case 5: case 19: return HeroSkillKind.DragonPierce; // 赵云/西凉铁骑：龙胆冲锋穿刺
                case 22: return HeroSkillKind.UnrivaledHalberd; // 飞将吕布：无双360°戟斩吸血
                case 15: case 13: return HeroSkillKind.ChibiFirestorm; // 周瑜/火矢弓：赤壁火雨灼烧
                case 10: case 21: return HeroSkillKind.FrostThunderNova; // 司马懿/张角：玄冰雷狱减速
                case 3: case 9: case 14: case 18: return HeroSkillKind.SiegeRoar; // 张飞/典韦/甘宁/黄巾：破城震击
                case 1: case 6: case 12: return HeroSkillKind.JadeSanctuary; // 白毦/刀盾/水师：玉盾固阵
                case 20: return HeroSkillKind.LotusHeal;        // 貂蝉：倾城回春疗伤
            }
            if (fallbackKind == UnitKind.ShuGuanYu) return HeroSkillKind.QinglongCleave;
            if (fallbackKind == UnitKind.ShuZhaoYun || fallbackKind == UnitKind.WeiCavalry) return HeroSkillKind.DragonPierce;
            if (fallbackKind == UnitKind.WeiBoss) return HeroSkillKind.UnrivaledHalberd;
            return HeroSkillKind.None;
        }

        bool TryCastUnitActiveSkillV10(UnitState u, UnitState targetUnit, BuildingState targetBld)
        {
            HeroSkillKind sk = ResolveHeroSkillKind(u.CardId, u.Kind);
            if (sk == HeroSkillKind.None) return false;

            float tx = targetUnit != null ? targetUnit.X : u.X + u.FacingX * 1.1f;
            float tz = targetUnit != null ? targetUnit.Z : u.Z + u.FacingZ * 1.1f;
            if (targetUnit == null && targetBld != null) targetBld.Coord.ToWorldXZ(out tx, out tz);

            float cd = sk == HeroSkillKind.UnrivaledHalberd ? 3.8f
                     : sk == HeroSkillKind.ChibiFirestorm || sk == HeroSkillKind.FrostThunderNova ? 4.2f
                     : sk == HeroSkillKind.LotusHeal || sk == HeroSkillKind.JadeSanctuary ? 4.6f : 3.5f;
            u.SkillCooldown = cd;
            string skillName = "";
            int totalHit = 0;

            switch (sk)
            {
                case HeroSkillKind.QinglongCleave:
                    skillName = "青龙横扫";
                    for (int i = 0; i < Units.Count && totalHit < 4; i++)
                    {
                        var o = Units[i];
                        if (o.Faction == u.Faction || o.Hp <= 0f) continue;
                        float dx = o.X - tx, dz = o.Z - tz;
                        if (dx * dx + dz * dz <= 1.75f * 1.75f)
                        {
                            float d = u.Attack * 1.45f;
                            ApplyV10CombatDamageToUnit(u, o, ref d);
                            o.HitFlash = 1f;
                            o.KnockbackX += u.FacingX * 0.42f;
                            o.KnockbackZ += u.FacingZ * 0.42f;
                            totalHit++;
                        }
                    }
                    if (totalHit == 0 && targetBld != null)
                    {
                        float bd = u.Attack * 1.40f * (IsFeverClimax ? 1.38f : 1f);
                        ApplyV10CombatDamageToBuilding(u, targetBld, ref bd);
                        targetBld.HitFlash = 1f;
                        totalHit = 1;
                    }
                    break;

                case HeroSkillKind.DragonPierce:
                    skillName = "龙胆穿刺";
                    // 向前突进穿刺击退敌阵
                    float lx = u.X + u.FacingX * 0.65f, lz = u.Z + u.FacingZ * 0.65f;
                    if (Grid.ContainsKey(HexCoord.FromWorldXZ(lx, lz))) { u.X = lx; u.Z = lz; }
                    for (int i = 0; i < Units.Count && totalHit < 3; i++)
                    {
                        var o = Units[i];
                        if (o.Faction == u.Faction || o.Hp <= 0f) continue;
                        float dx = o.X - tx, dz = o.Z - tz;
                        if (dx * dx + dz * dz <= 1.65f * 1.65f)
                        {
                            float d = u.Attack * 1.50f;
                            ApplyV10CombatDamageToUnit(u, o, ref d);
                            o.HitFlash = 1f;
                            o.KnockbackX += u.FacingX * 0.56f;
                            o.KnockbackZ += u.FacingZ * 0.56f;
                            totalHit++;
                        }
                    }
                    if (totalHit == 0 && targetBld != null)
                    {
                        float bd = u.Attack * 1.35f * (IsFeverClimax ? 1.38f : 1f);
                        ApplyV10CombatDamageToBuilding(u, targetBld, ref bd);
                        targetBld.HitFlash = 1f;
                        totalHit = 1;
                    }
                    break;

                case HeroSkillKind.UnrivaledHalberd:
                    skillName = "无双戟斩";
                    float dealtSum = 0f;
                    for (int i = 0; i < Units.Count && totalHit < 5; i++)
                    {
                        var o = Units[i];
                        if (o.Faction == u.Faction || o.Hp <= 0f) continue;
                        float dx = o.X - u.X, dz = o.Z - u.Z;
                        if (dx * dx + dz * dz <= 2.15f * 2.15f)
                        {
                            float d = u.Attack * 1.62f;
                            ApplyV10CombatDamageToUnit(u, o, ref d);
                            dealtSum += d;
                            o.HitFlash = 1f;
                            float len = Math.Max(0.1f, (float)Math.Sqrt(dx * dx + dz * dz));
                            o.KnockbackX += (dx / len) * 0.48f;
                            o.KnockbackZ += (dz / len) * 0.48f;
                            totalHit++;
                        }
                    }
                    if (dealtSum > 0f) u.Hp = Math.Min(u.MaxHp, u.Hp + dealtSum * 0.35f);
                    if (totalHit == 0 && targetBld != null)
                    {
                        float bd = u.Attack * 1.55f * (IsFeverClimax ? 1.38f : 1f);
                        ApplyV10CombatDamageToBuilding(u, targetBld, ref bd);
                        targetBld.HitFlash = 1f;
                        totalHit = 1;
                    }
                    break;

                case HeroSkillKind.ChibiFirestorm:
                    skillName = "赤壁火雨";
                    float burnScale = ActiveWeeklyAffix == 3 ? 2.0f : 1.0f;
                    for (int i = 0; i < Units.Count && totalHit < 5; i++)
                    {
                        var o = Units[i];
                        if (o.Faction == u.Faction || o.Hp <= 0f) continue;
                        float dx = o.X - tx, dz = o.Z - tz;
                        if (dx * dx + dz * dz <= 1.70f * 1.70f)
                        {
                            float d = u.Attack * 1.35f;
                            ApplyV10CombatDamageToUnit(u, o, ref d);
                            o.BurnDps = Math.Max(o.BurnDps, 18f * burnScale);
                            o.BurnTimer = Math.Max(o.BurnTimer, 3.5f);
                            o.HitFlash = 1f;
                            totalHit++;
                        }
                    }
                    if (targetBld != null)
                    {
                        float bd = u.Attack * 1.30f * (IsFeverClimax ? 1.38f : 1f);
                        ApplyV10CombatDamageToBuilding(u, targetBld, ref bd);
                        targetBld.HitFlash = 1f;
                        totalHit++;
                    }
                    break;

                case HeroSkillKind.FrostThunderNova:
                    skillName = "玄冰雷狱";
                    for (int i = 0; i < Units.Count && totalHit < 5; i++)
                    {
                        var o = Units[i];
                        if (o.Faction == u.Faction || o.Hp <= 0f) continue;
                        float dx = o.X - tx, dz = o.Z - tz;
                        if (dx * dx + dz * dz <= 1.90f * 1.90f)
                        {
                            float d = u.Attack * 1.22f;
                            ApplyV10CombatDamageToUnit(u, o, ref d);
                            o.SlowTimer = Math.Max(o.SlowTimer, 3.2f);
                            o.HitFlash = 1f;
                            totalHit++;
                        }
                    }
                    if (totalHit == 0 && targetBld != null)
                    {
                        float bd = u.Attack * 1.25f * (IsFeverClimax ? 1.38f : 1f);
                        ApplyV10CombatDamageToBuilding(u, targetBld, ref bd);
                        targetBld.HitFlash = 1f;
                        totalHit = 1;
                    }
                    break;

                case HeroSkillKind.SiegeRoar:
                    skillName = "破城震击";
                    if (targetBld != null)
                    {
                        float bd = u.Attack * 1.78f * (IsFeverClimax ? 1.38f : 1f);
                        ApplyV10CombatDamageToBuilding(u, targetBld, ref bd);
                        targetBld.HitFlash = 1f;
                        totalHit = 1;
                    }
                    else
                    {
                        for (int i = 0; i < Units.Count && totalHit < 3; i++)
                        {
                            var o = Units[i];
                            if (o.Faction == u.Faction || o.Hp <= 0f) continue;
                            float dx = o.X - tx, dz = o.Z - tz;
                            if (dx * dx + dz * dz <= 1.55f * 1.55f)
                            {
                                float d = u.Attack * 1.38f;
                                ApplyV10CombatDamageToUnit(u, o, ref d);
                                o.HitFlash = 1f;
                                o.KnockbackX += u.FacingX * 0.45f;
                                o.KnockbackZ += u.FacingZ * 0.45f;
                                totalHit++;
                            }
                        }
                    }
                    break;

                case HeroSkillKind.JadeSanctuary:
                    skillName = "玉盾固阵";
                    int shielded = 0;
                    for (int i = 0; i < Units.Count && shielded < 3; i++)
                    {
                        var a = Units[i];
                        if (a.Faction != u.Faction || a.Hp <= 0f) continue;
                        float dx = a.X - u.X, dz = a.Z - u.Z;
                        if (dx * dx + dz * dz <= 1.80f * 1.80f)
                        {
                            a.ShieldHp = Math.Min(a.MaxHp * 0.55f, a.ShieldHp + a.MaxHp * 0.24f);
                            shielded++;
                        }
                    }
                    tx = u.X; tz = u.Z;
                    totalHit = shielded;
                    break;

                case HeroSkillKind.LotusHeal:
                    skillName = "倾城回春";
                    int healed = 0;
                    for (int i = 0; i < Units.Count && healed < 3; i++)
                    {
                        var a = Units[i];
                        if (a.Faction != u.Faction || a.Hp <= 0f) continue;
                        float dx = a.X - u.X, dz = a.Z - u.Z;
                        if (dx * dx + dz * dz <= 2.40f * 2.40f)
                        {
                            a.Hp = Math.Min(a.MaxHp, a.Hp + a.MaxHp * 0.22f);
                            a.AttackTimer = Math.Min(a.AttackTimer, a.AttackCd * 0.5f);
                            healed++;
                        }
                    }
                    tx = u.X; tz = u.Z;
                    totalHit = healed;
                    break;
            }

            if (totalHit > 0)
            {
                Events.Add(new SimEvent
                {
                    Kind = SimEventKind.HeroSkillCast,
                    Faction = u.Faction,
                    UnitKind = u.Kind,
                    CardId = u.CardId,
                    StarLevel = u.StarLevel,
                    SkillKind = sk,
                    X = u.X, Z = u.Z,
                    TargetX = tx, TargetZ = tz,
                    Value = (int)Math.Round(u.Attack * 1.4f),
                    Label = skillName
                });
                return true;
            }
            return false;
        }

        void MaybeTriggerExtraUnitSpawnV10(BuildingState b, UnitState first)
        {
            if (b.Faction != Faction.Player || Units.Count > 90) return;
            float prob = PlayerSynergy.ExtraUnitProb
                       + StatAggregator.GetCardRuneValue(Progress, first.CardId, RuneEffectKind.ExtraSpawnChance)
                       + (b.StarLevel >= 3 ? 0.30f : 0f);
            var cdef = MasterCatalog.GetCard(first.CardId);
            bool extra = cdef.SpawnCount >= 2 || (prob > 0.01f && _rng.NextDouble() < prob);
            if (!extra) return;

            Units.Add(new UnitState
            {
                Id = _nextId++,
                Faction = first.Faction,
                Kind = first.Kind,
                StarLevel = first.StarLevel,
                CardId = first.CardId,
                X = first.X + 0.28f,
                Z = first.Z - 0.18f,
                FacingX = first.FacingX,
                FacingZ = first.FacingZ,
                MaxHp = first.MaxHp,
                Hp = first.MaxHp,
                ShieldHp = first.ShieldHp,
                Attack = first.Attack,
                AttackCd = first.AttackCd,
                Range = first.Range,
                MoveSpeed = first.MoveSpeed,
                IsRanged = first.IsRanged,
                ReflectPct = first.ReflectPct,
                ArmorPiercePct = first.ArmorPiercePct,
                SiegeBonusPct = first.SiegeBonusPct,
                LifestealPct = first.LifestealPct,
                CritChancePct = first.CritChancePct,
                IsMoving = true,
            });
        }

        void ApplyV10CombatDamageToUnit(UnitState attacker, UnitState defender, ref float dmg)
        {
            // 0. 真实兵种循环克制（骑兵克弓谋 +25% · 步枪克骑兵 +25% · 弓谋克步重 +20%）
            var atkArch = ResolveTroopArchetype(attacker.CardId, attacker.Kind);
            var defArch = ResolveTroopArchetype(defender.CardId, defender.Kind);
            float counterM = CounterMultiplier(atkArch, defArch);
            dmg *= counterM;

            // 1. 暴击计算
            bool isCrit = attacker.CritChancePct > 0.01f && _rng.NextDouble() < attacker.CritChancePct;
            if (isCrit) dmg *= 1.65f;

            // 节流触发可视【克制! / 暴击!】艺术跳字事件，让玩家真切感知兵种克制与暴击爽感！
            if ((counterM > 1.05f || isCrit) && _counterPopThrottle <= 0f && attacker.Faction == Faction.Player)
            {
                _counterPopThrottle = 0.55f;
                Events.Add(new SimEvent
                {
                    Kind = SimEventKind.CounterHit,
                    Faction = attacker.Faction,
                    TargetX = defender.X,
                    TargetZ = defender.Z,
                    Value = (int)Math.Round(dmg),
                    Label = isCrit ? $"暴击 -{Math.Round(dmg)}" : $"克制 -{Math.Round(dmg)}"
                });
            }

            // 2. Boss 许褚玄铁金身（物理直伤 -45%，高穿甲与东吴灼烧真伤完美克制！）
            if (defender.Faction == Faction.Enemy && ActiveBossMechanic == BossMechanicKind.IronArmor)
            {
                float physMit = Math.Max(0f, 0.45f * (1f - attacker.ArmorPiercePct));
                dmg *= (1f - physMit);
            }

            // 3. 护盾吸收（蜀汉暴击破盾 2.6× 克制曹仁玄铁壁垒！）
            if (defender.ShieldHp > 0f)
            {
                float shieldMult = (isCrit || (attacker.Faction == Faction.Player && PlayerSynergy.ShuTier >= 2)) ? 2.6f : 1.0f;
                float shieldDmg = dmg * shieldMult;
                if (defender.ShieldHp >= shieldDmg)
                {
                    defender.ShieldHp -= shieldDmg;
                    dmg = 0f;
                }
                else
                {
                    float remainRatio = 1f - (defender.ShieldHp / Math.Max(1f, shieldDmg));
                    defender.ShieldHp = 0f;
                    dmg *= remainRatio;
                }
            }
            defender.Hp -= dmg;

            // 4. 东吴灼烧真伤挂载
            if (attacker.Faction == Faction.Player)
            {
                float burnFromSynergy = PlayerSynergy.BurnBonusPct * attacker.Attack;
                float burnFromRune = StatAggregator.GetCardRuneValue(Progress, attacker.CardId, RuneEffectKind.BurnTrueDmg);
                float totalBurn = burnFromSynergy + burnFromRune;
                if (totalBurn > 1f)
                {
                    defender.BurnDps = Math.Max(defender.BurnDps, totalBurn);
                    defender.BurnTimer = 3.0f;
                }
                if (attacker.LifestealPct > 0.01f && dmg > 0f)
                    attacker.Hp = Math.Min(attacker.MaxHp, attacker.Hp + dmg * attacker.LifestealPct);
                if (attacker.GoldOnHitChance > 0.01f && _rng.NextDouble() < attacker.GoldOnHitChance)
                    PlayerGold += 2f;
            }

            // 5. 曹魏铁壁反伤（精准克制夏侯渊奔雷轻骑突袭！）
            if (defender.ReflectPct > 0.01f && !attacker.IsRanged && dmg > 0f)
            {
                float counterMult = (ActiveBossMechanic == BossMechanicKind.CavalryRush && defender.Faction == Faction.Player) ? 2.2f : 1.0f;
                attacker.Hp -= dmg * defender.ReflectPct * counterMult;
            }
        }

        void ApplyV10CombatDamageToBuilding(UnitState attacker, BuildingState bld, ref float dmg)
        {
            if (attacker.SiegeBonusPct > 0.01f) dmg *= (1f + attacker.SiegeBonusPct);
            if (bld.Faction == Faction.Enemy && ActiveBossMechanic == BossMechanicKind.IronArmor)
                dmg *= (1f - Math.Max(0f, 0.35f * (1f - attacker.ArmorPiercePct)));
            if (bld.ShieldHp > 0f)
            {
                float shieldMult = (attacker.Faction == Faction.Player && PlayerSynergy.ShuTier >= 2) ? 2.4f : 1.0f;
                float sd = dmg * shieldMult;
                if (bld.ShieldHp >= sd) { bld.ShieldHp -= sd; dmg = 0f; }
                else { float rem = 1f - bld.ShieldHp / Math.Max(1f, sd); bld.ShieldHp = 0f; dmg *= rem; }
            }
            bld.Hp -= dmg;
        }

        /// <summary>18 锦囊 v1.0.0 广告刷新：保底刷出 2 张金色传说策 + 1 张紫策！</summary>
        public bool RerollStratagemsForGoldViaAd()
        {
            if (!IsPausedForStratagem) return false;
            PendingStratagems.Clear();
            PendingStratagemsV10.Clear();
            var goldIndices = new[] { 0, 1, 2, 3, 4, 5 };
            int g1 = goldIndices[_rng.Next(goldIndices.Length)];
            int g2 = goldIndices[(g1 + 1 + _rng.Next(goldIndices.Length - 1)) % goldIndices.Length];
            int p1 = 6 + _rng.Next(6);
            int[] picks = { g1, g2, p1 };
            for (int i = 0; i < picks.Length; i++)
            {
                var v10 = MasterCatalog.Stratagems[picks[i]];
                PendingStratagemsV10.Add(v10);
                PendingStratagems.Add(new StratagemDef(v10.LegacyId, v10.Title, v10.Tag, v10.Desc, v10.Tier == Rarity.Legendary));
            }
            return true;
        }
    }
}
