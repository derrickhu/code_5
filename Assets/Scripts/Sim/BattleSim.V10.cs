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
        public readonly List<StratagemDefV10> PendingStratagemsV10 = new List<StratagemDefV10>(3);

        int _playerMysteryEmptyStreak;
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
                180f, 75,
                c.AiDecisionInterval,
                c.EnemyStatMult,
                (int)Math.Round(95f * EconomyService.GetStageEconomyScale(c.StageNumber)),
                (int)Math.Round(220f * EconomyService.GetStageEconomyScale(c.StageNumber)),
                c.MapVariant % 3);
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
            if (c.StageNumber <= 2) sim._enemyAiTimer = 9.5f;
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

            // 4. 中立战略据点（(0,0) 中心夺格实时生效！）
            if (ActiveLandmark != LandmarkKind.None && ActiveLandmark != LandmarkKind.LotusPond)
            {
                if (Grid.TryGetValue(LandmarkCoord, out var lc))
                    LandmarkOwner = lc.Owner;

                if (LandmarkOwner != Faction.None)
                {
                    if (ActiveLandmark == LandmarkKind.WuchaoGranary)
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
            if (b.StarLevel >= 3)
            {
                u.MaxHp *= 1.55f;
                u.Hp = u.MaxHp;
                u.Attack *= 1.55f;
            }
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

            // 曹魏铁壁/东吴火谋/白毦亲卫自带职业标志特性
            if (cdef.Id == 1) u.ShieldHp += u.MaxHp * 0.20f;
            if (cdef.Camp == CampKind.Wu && PlayerSynergy.WuTier >= 1) u.BurnDps += 10f * PlayerSynergy.WuTier;
        }

        void MaybeTriggerExtraUnitSpawnV10(BuildingState b, UnitState first)
        {
            if (b.Faction != Faction.Player || Units.Count > 90) return;
            float prob = PlayerSynergy.ExtraUnitProb + StatAggregator.GetCardRuneValue(Progress, first.CardId, RuneEffectKind.ExtraSpawnChance);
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
            // 1. 暴击计算
            bool isCrit = attacker.CritChancePct > 0.01f && _rng.NextDouble() < attacker.CritChancePct;
            if (isCrit) dmg *= 1.65f;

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
