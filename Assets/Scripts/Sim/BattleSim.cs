using System;
using System.Collections.Generic;

namespace SanGuo.Sim
{
    public sealed class HexCell
    {
        public readonly HexCoord Coord;
        public TileKind Kind;
        public Faction Owner;
        public SlotOfferKind PlayerOffer;
        public SlotOfferKind EnemyOffer;
        public BuildingState Building;
        public float CaptureFlashTimer;

        public HexCell(HexCoord coord, TileKind kind, Faction owner)
        {
            Coord = coord;
            Kind = kind;
            Owner = owner;
        }
    }

    public sealed class BuildingState
    {
        public int Id;
        public HexCoord Coord;
        public Faction Faction;
        public BuildingKind Kind;
        public UnitKind SpawnUnit;
        public int StarLevel = 1; // 1 = 普通, 2 = 2合1 黄金精锐营, 3 = 3★ 无双霸主营
        public int CardId = -1;   // v1.0.0 24 卡 ID 映射
        public float ShieldHp;    // 城主 Boss 护盾 / 铁壁锦囊护盾
        public float Hp;
        public float MaxHp;
        public float ActionTimer;
        public float ActionInterval;
        public float HitFlash;
        public float SpawnAnim;

        public float Progress01 => ActionInterval > 0.01f ? Math.Max(0f, Math.Min(1f, ActionTimer / ActionInterval)) : 0f;
    }

    public sealed class UnitState
    {
        public int Id;
        public Faction Faction;
        public UnitKind Kind;
        public int StarLevel;
        public int CardId = -1;
        public float ShieldHp;
        public float BurnDps;
        public float BurnTimer;
        public float ReflectPct;
        public float ArmorPiercePct;
        public float SiegeBonusPct;
        public float LifestealPct;
        public float CritChancePct;
        public float GoldOnHitChance;
        public float X;
        public float Z;
        public float FacingX;
        public float FacingZ;   // v0.6.0 真全向移动/朝向分量（+Z 向上背身冲锋 / -Z 向下正身冲锋 / 侧向横移）
        public float Hp;
        public float MaxHp;
        public float Attack;
        public float AttackCd;
        public float AttackTimer;
        public float Range;
        public float MoveSpeed;
        public bool IsRanged;
        public float HitFlash;
        public float WalkPhase;
        public float AttackAnim; // 1.0 -> 0.0 over 0.48s (驱动 8 帧高张力连贯攻击动作)
        public bool IsMoving;
        // v0.7.0 挥砍高潮帧精准打击 + 受击物理击退
        public float HitDelayTimer;
        public int PendingTargetUnitId;
        public int PendingTargetBldId;
        public float PendingTargetX;
        public float PendingTargetZ;
        public float PendingDmg;
        public float KnockbackX;
        public float KnockbackZ;
        // v1.0.7 局内武将主动特技冷却与冰封减速状态
        public float SkillCooldown;
        public float SlowTimer;
    }

    public sealed class ProjectileState
    {
        public int Id;
        public Faction Faction;
        public UnitKind SourceUnit;
        public int SourceStar;
        public float StartX;
        public float StartZ;
        public float X;
        public float Z;
        public float TargetX;
        public float TargetZ;
        public int TargetUnitId;
        public int TargetBldId;
        public float Damage;
        public float Age;
        public float FlightTime;
    }

    public struct WallEdge
    {
        public HexCoord Cell;
        public int Dir;
        public Faction Faction;
    }

    public struct MergePair
    {
        public HexCoord Primary;
        public HexCoord Secondary;
        public UnitKind UnitKind;
        public int CardId;
        public int NextStarLevel;
    }

    public enum HeroSkillKind
    {
        None = 0,
        QinglongCleave = 1,   // 关羽·青龙扇形顺劈
        DragonPierce = 2,     // 赵云/铁骑·龙胆穿刺冲锋
        UnrivaledHalberd = 3, // 吕布/Boss·无双方天横扫吸血
        ChibiFirestorm = 4,   // 周瑜/火弓·赤壁火雨灼烧
        FrostThunderNova = 5, // 司马懿/张角·玄冰雷狱减速
        SiegeRoar = 6,        // 张飞/典韦/甘宁·破城震击
        JadeSanctuary = 7,    // 白毦/刀盾/水师·玉盾固阵
        LotusHeal = 8,        // 貂蝉·倾城回春疗伤
    }

    public enum SimEventKind
    {
        Built = 0,
        MysteryEmpty = 1,
        WallRebuilt = 2,
        TileFlipped = 3,
        CoinHarvested = 4,
        Merged2Star = 5,
        UnitHit = 6,
        ArrowFired = 7,
        UltimateCast = 8,
        StratagemOpened = 9,
        StratagemApplied = 10,
        BuildingDestroyed = 11,
        MatchEnded = 12,
        LegendaryWaveArrived = 13,
        FeverClimaxStarted = 14,
        UnitDied = 15,
        ProjectileHit = 16,
        LandmarkCaptured = 17,
        EmergencyAirdropReady = 18,
        HeroSkillCast = 19,
        CounterHit = 20,
    }

    public struct SimEvent
    {
        public SimEventKind Kind;
        public Faction Faction;
        public float X;
        public float Z;
        public float TargetX;
        public float TargetZ;
        public int Value;
        public Rarity Rarity;
        public UnitKind UnitKind;
        public BuildingKind BuildingKind;
        public int StarLevel;
        public int CardId;
        public ArtifactId ArtifactId;
        public HeroSkillKind SkillKind;
        public string Label;
    }

    /// <summary>
    /// 《三国占城令》v0.2.0 确定性联机 PvP 六边形占城微 RTS 仿真内核：
    /// - 1:1 复刻《占城大师》视频实测金币成长曲线（1.5/s 被动 + 2.4/s 每粮仓，75金 + 1营1仓公平对称开局）
    /// - 1:1 复刻官方 6 档盲盒概率表（?25 / 粮仓50 / 塔50 / 兵营50·100·250）
    /// - 完整支持双人实时联网指令同步（镜像坐标 -q,-r）、云端玩家获胜 Ghost 回放与中等难度公平天梯指挥官。
    /// </summary>
    public sealed partial class BattleSim
    {
        public readonly StageDef Stage;
        public readonly PlayerProgress Progress;
        public readonly PvpOpponentInfo Opponent;
        public readonly bool IsLivePeerPvp;

        public readonly Dictionary<HexCoord, HexCell> Grid = new Dictionary<HexCoord, HexCell>();
        public readonly List<BuildingState> Buildings = new List<BuildingState>();
        public readonly List<UnitState> Units = new List<UnitState>();
        public readonly List<ProjectileState> Projectiles = new List<ProjectileState>();
        public readonly List<WallEdge> Walls = new List<WallEdge>();
        public readonly List<MergePair> MergePairs = new List<MergePair>();
        public readonly List<SimEvent> Events = new List<SimEvent>();

        // 联机帧指令队列（发送至云端房间 + 录制成 Ghost 镜像）
        public readonly List<PvpNetAction> OutboundActions = new List<PvpNetAction>();
        public readonly List<PvpNetAction> RecordedActions = new List<PvpNetAction>();

        public float RemainingTime { get; private set; }
        public float ElapsedTime { get; private set; }
        public int CurrentTick => (int)Math.Round(ElapsedTime * 10f);
        public float PlayerGold { get; private set; }
        public float EnemyGold { get; private set; }
        public float PlayerGoldPerSec { get; private set; }
        public float EnemyGoldPerSec { get; private set; }
        public int PlayerGranaryCount { get; private set; }
        public int EnemyGranaryCount { get; private set; }

        public float UltimateCharge { get; private set; } // 0..100
        public float EnemyUltimateCharge { get; private set; }
        public bool UltimateReady => UltimateCharge >= 100f;
        public float DoubleSpawnTimer { get; private set; }
        public float EnemyDoubleSpawnTimer { get; private set; }
        public float PlayerDmgBuff { get; private set; } = 1f;
        public float EnemyDmgBuff { get; private set; } = 1f;

        public int PlayerTileCount { get; private set; }
        public int EnemyTileCount { get; private set; }
        public int PlayerBuildingCount { get; private set; }
        public int EnemyBuildingCount { get; private set; }
        public int PlayerUnitsKilled { get; private set; }
        public int WoodEarnedInMatch { get; private set; }
        public int MergeCountInMatch { get; private set; }
        public int EnemyMergeCount { get; private set; }
        public int BuiltCountInMatch { get; private set; }
        public int ShuSynergyCount { get; private set; }
        public int RangedSynergyCount { get; private set; }
        public bool IsLegendaryWaveActive { get; private set; }
        public bool IsSupplySurgeActive { get; private set; }
        public bool IsFeverClimax { get; private set; }
        public float FeverSiegeMultiplier = 1.90f;
        public UnitKind MvpUnitKind { get; private set; } = UnitKind.ShuSpear;
        public int MvpCardId { get; private set; } = 0;
        public bool ChestAwardedInMatch { get; private set; }
        public bool IsPausedForStratagem { get; private set; }
        public readonly List<StratagemDef> PendingStratagems = new List<StratagemDef>(3);

        public bool IsFinished { get; private set; }
        public Faction Winner { get; private set; }
        public bool WonByBaseCollapse { get; private set; }
        public string EndReason { get; private set; } = "";

        readonly Random _rng;
        readonly List<HexCoord> _bridges = new List<HexCoord>();
        readonly List<PvpNetAction> _ghostQueue = new List<PvpNetAction>();
        int _ghostCursor;
        int _nextId = 1;
        int _outboundSeq;
        float _passiveGoldAccum;
        float _enemyAiTimer;
        float _enemySpawnPaceGuard; // 防同帧泉涌保护：限制敌军兵营出兵自然错峰（>=0.48s 间隔）
        float _enemyUltTelegraph;   // 敌方大招 1.2s 预警读条（绝不无征兆瞬间秒兵！）
        int _stratagemWavesTriggered;
        int _offerSeqPlayer;
        int _offerSeqEnemy;

        public BattleSim(
            StageDef stage,
            PlayerProgress progress = null,
            int seed = 20261207,
            bool revengeBoost = false,
            bool isLivePeerPvp = false,
            PvpOpponentInfo opponent = null,
            List<PvpNetAction> ghostActions = null)
        {
            Stage = stage ?? GameDefs.Stages[0];
            Progress = progress ?? new PlayerProgress();
            IsLivePeerPvp = isLivePeerPvp;
            Opponent = opponent ?? new PvpOpponentInfo
            {
                uid = "ladder_caoren",
                nickName = "征南曹仁",
                trophies = Math.Max(920, Progress.Trophies + 15),
                rankName = GameDefs.RankNameFor(Math.Max(920, Progress.Trophies + 15)),
                power = Progress.Power + 80,
                isLivePeer = isLivePeerPvp,
            };

            if (ghostActions != null && ghostActions.Count > 0)
            {
                _ghostQueue.AddRange(ghostActions);
                _ghostQueue.Sort((a, b) => a.tick.CompareTo(b.tick));
            }

            _rng = new Random(seed + Stage.Index * 7919);

            RemainingTime = Stage.MatchDurationSec;
            // 公平对称 75 金开局（复仇加速提供 +60 金与满怒）
            PlayerGold = Stage.StartGold + Progress.TerritoryGoldBonus + (revengeBoost ? 60 : 0);
            EnemyGold = Stage.StartGold;
            UltimateCharge = revengeBoost ? 100f : 12f;
            EnemyUltimateCharge = 12f;
            // 常规公平天梯 5.4s 起手；战役第 1–2 关新手局在 BattleSim.V10 CreateForCampaign 中自动给予 9.5s 友好开局呼吸窗！
            _enemyAiTimer = 5.4f;
            _enemySpawnPaceGuard = 0f;
            _enemyUltTelegraph = 0f;

            BuildMap(Stage.MapVariant);
            PlaceStartingBases();
            InitV10Extensions();
            RecomputeWallsAndFrontiers();
            RecountTerritory();
        }

        public static HexCoord MirrorCoord(HexCoord c) => new HexCoord(-c.Q, -c.R);

        void BuildMap(int variant)
        {
            // v1.0.7 6 大真实地形博弈拓扑（保留 0..2 满屏 >=82 格零裁切，并引入中央双潭、3D 跨江石桥、单桥咽喉、斜峡与八卦星岛！）
            Grid.Clear();
            _bridges.Clear();
            int v = ((variant % 6) + 6) % 6;

            for (int r = -6; r <= 6; r++)
            {
                for (int q = -8; q <= 8; q++)
                {
                    float xCenter = q + r * 0.5f;
                    if (Math.Abs(xCenter) > 3.05f) continue;

                    var coord = new HexCoord(q, r);
                    TileKind kind = TileKind.Land;
                    Faction owner = r < 0 ? Faction.Player : (r > 0 ? Faction.Enemy : Faction.None);

                    if (v == 0)
                    {
                        // 地形 0 · 中原逐鹿：85 格无缝阔野正面硬刚
                    }
                    else if (v == 1)
                    {
                        // 地形 1 · 长坂双丘：中线双潭 (-2,0) & (2,0) 切出中路大道 + 左右包抄走廊（83 格）
                        if (r == 0 && (q == -2 || q == 2))
                        {
                            kind = TileKind.Water;
                            owner = Faction.None;
                        }
                    }
                    else if (v == 2)
                    {
                        // 地形 2 · 赤壁浅滩：东侧江湾水域 + 中线双 3D 雕栏石桥 (-1,0)/(1,0) 桥头堡争渡（82 格）
                        if (Math.Abs(r) <= 1 && xCenter >= 2.45f)
                        {
                            kind = TileKind.Water;
                            owner = Faction.None;
                        }
                        else if (r == 0 && (q == -1 || q == 1))
                        {
                            kind = TileKind.Bridge;
                            owner = Faction.None;
                            _bridges.Add(coord);
                        }
                    }
                    else if (v == 3)
                    {
                        // 地形 3 · 官渡粮道：葫芦四水锁江，仅留中央咽喉通道 + 两侧 3D 石桥
                        if (r == 0 && (q == -2 || q == -1 || q == 1 || q == 2))
                        {
                            kind = TileKind.Water;
                            owner = Faction.None;
                        }
                        else if ((q == 0 && r == -1) || (q == 0 && r == 1))
                        {
                            kind = TileKind.Bridge;
                            owner = Faction.None;
                            _bridges.Add(coord);
                        }
                    }
                    else if (v == 4)
                    {
                        // 地形 4 · 虎牢雄关：斜向东西险隘双湖，逼出对角线穿插迂回
                        if ((r == 1 && (q == -2 || q == -1)) || (r == -1 && (q == 1 || q == 2)))
                        {
                            kind = TileKind.Water;
                            owner = Faction.None;
                        }
                        else if (r == 0 && (q == -2 || q == 2))
                        {
                            kind = TileKind.Bridge;
                            owner = Faction.None;
                            _bridges.Add(coord);
                        }
                    }
                    else
                    {
                        // 地形 5 · 五丈星原：八卦四象水池对称菱形星阵
                        if ((r == 1 && (q == -2 || q == 1)) || (r == -1 && (q == -1 || q == 2)))
                        {
                            kind = TileKind.Water;
                            owner = Faction.None;
                        }
                    }

                    if (kind != TileKind.Water)
                        Grid[coord] = new HexCell(coord, kind, owner);
                }
            }
        }

        void PlaceStartingBases()
        {
            // 双方主营严格沿中轴 x = 0 南北正对（(2,-4) vs (-2,4)），确保首波兵 11~13 秒内在中线迎头硬碰硬正面交战！
            var pBarracks = new HexCoord(2, -4); // x = 2 + (-4)*0.5 = 0.0, z = -6.0
            if (!Grid.ContainsKey(pBarracks)) pBarracks = PickNearestLand(0f, -6.0f, Faction.Player);
            var pGranary = new HexCoord(2, -5);  // 正后方连城粮仓，自动生成外围石墙保护！
            if (!Grid.ContainsKey(pGranary)) pGranary = pBarracks.Neighbor(4);

            int startCardId = GetStartingPlayerUnitCardIdV10();
            var startCardDef = MasterCatalog.GetCard(startCardId);
            var pStartBar = SpawnBuildingInternal(pBarracks, Faction.Player, BuildingKind.Barracks, startCardDef.VisualUnitKind, 1, false, startCardId);
            pStartBar.MaxHp = 5800f * Progress.TerritoryHpMultiplier;
            pStartBar.Hp = pStartBar.MaxHp;
            if (Grid.ContainsKey(pGranary))
                SpawnBuildingInternal(pGranary, Faction.Player, BuildingKind.Granary, startCardDef.VisualUnitKind, 1, false, 11);

            var eBarracks = Grid.ContainsKey(MirrorCoord(pBarracks)) ? MirrorCoord(pBarracks) : PickNearestLand(0f, 6.0f, Faction.Enemy);
            var eGranary = Grid.ContainsKey(MirrorCoord(pGranary)) ? MirrorCoord(pGranary) : eBarracks.Neighbor(1);

            SpawnBuildingInternal(eBarracks, Faction.Enemy, BuildingKind.Citadel, UnitKind.WeiSword, 1, false);
            if (Grid.ContainsKey(eGranary) && Grid[eGranary].Building == null)
                SpawnBuildingInternal(eGranary, Faction.Enemy, BuildingKind.Granary, UnitKind.WeiSword, 1, false);
        }

        HexCoord PickNearestLand(float targetX, float targetZ, Faction preferOwner)
        {
            HexCoord best = default;
            float bestDist = float.MaxValue;
            foreach (var kv in Grid)
            {
                if (kv.Value.Kind != TileKind.Land) continue;
                if (preferOwner != Faction.None && kv.Value.Owner != preferOwner) continue;
                kv.Key.ToWorldXZ(out float x, out float z);
                float d = (x - targetX) * (x - targetX) + (z - targetZ) * (z - targetZ);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = kv.Key;
                }
            }
            return best;
        }

        public void Step(float dt)
        {
            if (IsFinished || dt <= 0f) return;
            // 实时双人联机时弹锦囊不暂停全局时钟（防不同步）；单人/镜像天梯可暂停安心挑策
            if (IsPausedForStratagem && !IsLivePeerPvp) return;

            dt = Math.Min(dt, 0.1f);
            ElapsedTime += dt;
            RemainingTime = Math.Max(0f, RemainingTime - dt);

            // 1. 1:1 复刻《占城大师》基础被动金币（1.5 金/秒，最后 60s 决战狂潮双边同步 +40%）
            float feverGoldMult = IsFeverClimax ? 1.40f : 1.0f;
            _passiveGoldAccum += dt * feverGoldMult;
            if (_passiveGoldAccum >= 0.5f)
            {
                _passiveGoldAccum -= 0.5f;
                float add = GameDefs.BasePassiveGoldPerSec * 0.5f;
                PlayerGold += add;
                EnemyGold += add;
            }

            if (DoubleSpawnTimer > 0f) DoubleSpawnTimer = Math.Max(0f, DoubleSpawnTimer - dt);
            if (EnemyDoubleSpawnTimer > 0f) EnemyDoubleSpawnTimer = Math.Max(0f, EnemyDoubleSpawnTimer - dt);
            if (_enemySpawnPaceGuard > 0f) _enemySpawnPaceGuard = Math.Max(0f, _enemySpawnPaceGuard - dt);
            if (_enemyUltTelegraph > 0f)
            {
                _enemyUltTelegraph -= dt;
                if (_enemyUltTelegraph <= 0f)
                {
                    _enemyUltTelegraph = 0f;
                    ExecuteEnemyUltimateImpact();
                }
            }

            // 2. 1:1 对标《占城大师》/ Hex Warriors 零弹窗纯实时节奏拐点（彻底取消粗糙割裂的局内三选一暂停弹窗！）：
            //    - 2:00 军饷补给潮（无暂停即时双方 +40 金 + 前线刷出高阶精锐营格，自然推高局内节奏）
            //    - 1:25 传奇名将降临（非阻塞斜切横幅 + 神营传奇暴率翻倍）
            //    - 1:00 最后一分钟「决战狂潮」（双边军饷+40% / 出兵+30%）
            if (!IsSupplySurgeActive && RemainingTime <= 120f)
            {
                IsSupplySurgeActive = true;
                PlayerGold += 40f;
                EnemyGold += 40f;
                BoostFrontlineOfferToElite();
                Events.Add(new SimEvent
                {
                    Kind = SimEventKind.StratagemApplied,
                    Faction = Faction.Player,
                    Value = 40,
                    Label = "★ 军饷补给潮 · 双方+40金 · 前线刷出精锐营！"
                });
            }
            if (!IsLegendaryWaveActive && RemainingTime <= 85f)
            {
                IsLegendaryWaveActive = true;
                BoostFrontlineOfferToLegendary();
                Events.Add(new SimEvent
                {
                    Kind = SimEventKind.LegendaryWaveArrived,
                    Faction = Faction.Player,
                    UnitKind = UnitKind.ShuZhaoYun,
                    Rarity = Rarity.Legendary,
                    Label = "传奇名将降临 · 常山赵云出世！"
                });
            }
            if (!IsFeverClimax && RemainingTime <= 60f)
            {
                IsFeverClimax = true;
                Events.Add(new SimEvent
                {
                    Kind = SimEventKind.FeverClimaxStarted,
                    Faction = Faction.Player,
                    Label = "决战狂潮 · 军饷+40% · 产兵+30%！"
                });
            }

            // 3. 地块闪光衰减
            foreach (var cell in Grid.Values)
            {
                if (cell.CaptureFlashTimer > 0f)
                    cell.CaptureFlashTimer = Math.Max(0f, cell.CaptureFlashTimer - dt * 1.4f);
            }

            // 4. 建筑运行（粮仓 5s +12 金滚动成长 / 兵营出兵 / 连弩塔射箭）
            TickV10Systems(dt);
            StepBuildings(dt);

            // 5. 敌方指挥官（彻底杜绝 Ghost + AI 双大脑并发作弊：有云端 Ghost 录像时只回放 Ghost，耗尽后才切公平 AI！）
            if (!IsLivePeerPvp)
            {
                if (_ghostQueue.Count > 0 && _ghostCursor < _ghostQueue.Count)
                    StepGhostPlayback();
                else
                    StepEnemyCommander(dt);
            }

            // 6. 兵团真实步态行军、精准挥砍帧打击、物理箭矢飞行与踩格翻色
            StepProjectiles(dt);
            StepUnits(dt);

            // 7. 统计领地、实时金速与胜负判定
            RecountTerritory();
            CheckVictory();
        }

        void RecordLocalAction(string kind, int q = 0, int r = 0, int q2 = 0, int r2 = 0, int idx = 0)
        {
            var act = new PvpNetAction
            {
                seq = ++_outboundSeq,
                tick = CurrentTick,
                kind = kind,
                q = q, r = r, q2 = q2, r2 = r2, idx = idx
            };
            OutboundActions.Add(act);
            RecordedActions.Add(act);
        }

        /// <summary>执行来自云端联机房间（或真实玩家 Ghost）的镜像对手指令。</summary>
        public void ApplyRemoteAction(PvpNetAction act)
        {
            if (act == null || IsFinished) return;
            switch (act.kind)
            {
                case "build":
                    TryBuildAtInternal(MirrorCoord(new HexCoord(act.q, act.r)), Faction.Enemy, false);
                    break;
                case "merge":
                    TryMergeBarracksInternal(MirrorCoord(new HexCoord(act.q, act.r)), MirrorCoord(new HexCoord(act.q2, act.r2)), Faction.Enemy, false);
                    break;
                case "upgrade":
                    TryUpgradeBuildingInternal(MirrorCoord(new HexCoord(act.q, act.r)), Faction.Enemy, false, out _);
                    break;
                case "ultimate":
                    TryCastEnemyUltimate();
                    break;
                case "stratagem":
                    EnemyGold += 85f;
                    break;
            }
        }

        public bool TryBuildAt(HexCoord coord) => TryBuildAtInternal(coord, Faction.Player, true);

        bool TryBuildAtInternal(HexCoord coord, Faction faction, bool recordOutbound)
        {
            if (IsFinished || (faction == Faction.Player && IsPausedForStratagem && !IsLivePeerPvp)) return false;
            if (!Grid.TryGetValue(coord, out var cell)) return false;
            if (cell.Kind != TileKind.Land || cell.Owner != faction || cell.Building != null) return false;

            SlotOfferKind offer = faction == Faction.Player ? cell.PlayerOffer : cell.EnemyOffer;
            if (offer == SlotOfferKind.None) return false;

            int cost = GetEffectiveOfferCost(offer, faction);
            float gold = faction == Faction.Player ? PlayerGold : EnemyGold;
            if (gold < cost) return false;

            if (faction == Faction.Player) PlayerGold -= cost;
            else EnemyGold -= cost;

            if (faction == Faction.Player) cell.PlayerOffer = SlotOfferKind.None;
            else cell.EnemyOffer = SlotOfferKind.None;

            coord.ToWorldXZ(out float wx, out float wz);

            if (offer == SlotOfferKind.Granary50)
            {
                SpawnBuildingInternal(coord, faction, BuildingKind.Granary,
                    faction == Faction.Player ? UnitKind.ShuSpear : UnitKind.WeiSword, 1, true, faction == Faction.Player ? 11 : -1);
            }
            else if (offer == SlotOfferKind.Tower50)
            {
                int towerCardId = faction == Faction.Player ? GetEquippedTowerCardIdV10() : -1;
                SpawnBuildingInternal(coord, faction, BuildingKind.Tower,
                    faction == Faction.Player ? UnitKind.ShuArcher : UnitKind.WeiArcher, 1, true, towerCardId);
            }
            else if (offer == SlotOfferKind.Mystery25)
            {
                // 1:1 复刻《占城大师》官方指南概率 + 防非酋保底（连空 2 次后第 3 次必出兵营！）+ 新手第 1 关首枚盲盒 100% 高光爆名将！
                double roll = _rng.NextDouble();
                bool stage1FirstHook = faction == Faction.Player && CampaignStage != null && CampaignStage.StageNumber == 1 && !_stage1FirstMysteryAwarded;
                bool forcePity = stage1FirstHook || (faction == Faction.Player && _playerMysteryEmptyStreak >= 2);
                if (!forcePity && roll < 0.65)
                {
                    if (faction == Faction.Player)
                    {
                        _playerMysteryEmptyStreak++;
                        Events.Add(new SimEvent { Kind = SimEventKind.MysteryEmpty, Faction = faction, X = wx, Z = wz, Label = "空盲盒·再试手气" });
                    }
                }
                else
                {
                    if (faction == Faction.Player)
                    {
                        _playerMysteryEmptyStreak = 0;
                        Rarity mTier = stage1FirstHook ? Rarity.Epic
                                     : (roll < 0.77 ? Rarity.Common : (roll < 0.94 ? Rarity.Epic : Rarity.Legendary));
                        if (stage1FirstHook) _stage1FirstMysteryAwarded = true;
                        int cid = RollPlayerDeckCardByTierV10(mTier, coord, allowAdjAffinity: false);
                        var cdef = MasterCatalog.GetCard(cid);
                        SpawnBuildingInternal(coord, faction, BuildingKind.Barracks, cdef.VisualUnitKind, 1, true, cid);
                    }
                    else
                    {
                        UnitKind uk = roll < 0.77 ? UnitKind.WeiSword : (roll < 0.94 ? UnitKind.WeiCavalry : UnitKind.WeiBoss);
                        SpawnBuildingInternal(coord, faction, BuildingKind.Barracks, uk, 1, true, -1);
                    }
                }
            }
            else
            {
                if (faction == Faction.Player)
                {
                    int cid = RollPlayerDeckCardForOfferV10(offer, coord);
                    var cdef = MasterCatalog.GetCard(cid);
                    SpawnBuildingInternal(coord, faction, BuildingKind.Barracks, cdef.VisualUnitKind, 1, true, cid);
                }
                else
                {
                    UnitKind uk = RollBarracksUnit(offer, faction, coord);
                    SpawnBuildingInternal(coord, faction, BuildingKind.Barracks, uk, 1, true, -1);
                }
            }

            if (faction == Faction.Player)
            {
                BuiltCountInMatch++;
                UltimateCharge = Math.Min(100f, UltimateCharge + 6f);
                if (recordOutbound) RecordLocalAction("build", coord.Q, coord.R);
            }
            else
            {
                EnemyUltimateCharge = Math.Min(100f, EnemyUltimateCharge + 6f);
            }

            RecomputeWallsAndFrontiers();
            RecountTerritory();
            return true;
        }

        public bool TryMergeBarracks(HexCoord primary, HexCoord secondary) =>
            TryMergeBarracksInternal(primary, secondary, Faction.Player, true);

        bool TryMergeBarracksInternal(HexCoord primary, HexCoord secondary, Faction faction, bool recordOutbound)
        {
            if (IsFinished || (faction == Faction.Player && IsPausedForStratagem && !IsLivePeerPvp)) return false;
            if (primary.DistanceTo(secondary) != 1) return false;
            if (!Grid.TryGetValue(primary, out var c1) || !Grid.TryGetValue(secondary, out var c2)) return false;
            var b1 = c1.Building;
            var b2 = c2.Building;
            if (b1 == null || b2 == null) return false;
            if (b1.Faction != faction || b2.Faction != faction) return false;
            if (b1.Kind != BuildingKind.Barracks || b2.Kind != BuildingKind.Barracks) return false;
            bool sameCard = (b1.CardId >= 0 && b2.CardId >= 0) ? (b1.CardId == b2.CardId) : (b1.SpawnUnit == b2.SpawnUnit);
            // 任意品质相邻双营均支持 1★→2★ 与 2★→3★ 免费合营升星（既升阶又腾地，彻底释放兵营成长乐趣！）
            bool canMerge2 = b1.StarLevel == 1 && b2.StarLevel == 1 && sameCard;
            bool canMerge3 = b1.StarLevel == 2 && b2.StarLevel == 2 && sameCard;
            if (!canMerge2 && !canMerge3) return false;

            int nextStar = canMerge3 ? 3 : 2;
            Buildings.Remove(b2);
            c2.Building = null;

            b1.StarLevel = nextStar;
            b1.MaxHp *= canMerge3 ? 1.50f : 1.70f;
            b1.Hp = b1.MaxHp;
            b1.ActionInterval *= canMerge3 ? 0.85f : 0.84f;
            b1.ActionTimer = b1.ActionInterval * 0.72f;
            b1.SpawnAnim = 1.0f;

            if (faction == Faction.Player || _enemySpawnPaceGuard <= 0f)
            {
                SpawnUnitFromBuilding(b1);
                if (faction == Faction.Enemy) _enemySpawnPaceGuard = 0.56f;
            }
            if (faction == Faction.Player)
            {
                MergeCountInMatch++;
                UltimateCharge = Math.Min(100f, UltimateCharge + 14f);
                if (recordOutbound) RecordLocalAction("merge", primary.Q, primary.R, secondary.Q, secondary.R);
            }
            else
            {
                EnemyMergeCount++;
                EnemyUltimateCharge = Math.Min(100f, EnemyUltimateCharge + 14f);
            }

            primary.ToWorldXZ(out float px, out float pz);
            secondary.ToWorldXZ(out float sx, out float sz);
            string mergeUnitName = b1.CardId >= 0 ? MasterCatalog.GetCard(b1.CardId).Name : GameDefs.Units[b1.SpawnUnit].Name;
            Events.Add(new SimEvent
            {
                Kind = SimEventKind.Merged2Star,
                Faction = faction,
                X = px, Z = pz,
                TargetX = sx, TargetZ = sz,
                Rarity = Rarity.Legendary,
                UnitKind = b1.SpawnUnit,
                BuildingKind = BuildingKind.Barracks,
                StarLevel = nextStar,
                CardId = b1.CardId,
                Label = $"{nextStar}★ {mergeUnitName}营!"
            });

            RecomputeWallsAndFrontiers();
            RecountTerritory();
            return true;
        }

        public bool TryCastUltimate()
        {
            if (IsFinished || (IsPausedForStratagem && !IsLivePeerPvp) || !UltimateReady) return false;
            UltimateCharge = 0f;
            UltimateCastCountInMatch++;
            RecordLocalAction("ultimate");

            if (TryCastNonFireshipArtifactV10())
                return true;

            float dmg = 175f * Progress.TerritoryAtkMultiplier * PlayerDmgBuff * _nextUltimatePowerMult;
            _nextUltimatePowerMult = 1f;
            for (int i = Units.Count - 1; i >= 0; i--)
            {
                var u = Units[i];
                if (u.Faction != Faction.Enemy) continue;
                u.Hp -= dmg;
                u.HitFlash = 1f;
                if (u.Hp <= 0f)
                {
                    EmitUnitDeath(u, 0f, 0.9f);
                    Units.RemoveAt(i);
                    PlayerUnitsKilled++;
                    WoodEarnedInMatch += 4;
                }
            }

            foreach (var b in Buildings)
            {
                if (b.Faction == Faction.Enemy)
                {
                    b.Hp -= dmg * 0.52f;
                    b.HitFlash = 1f;
                }
            }
            CleanupDeadBuildings();

            int flipped = 0;
            foreach (var cell in Grid.Values)
            {
                if (flipped >= 3) break;
                if (cell.Kind == TileKind.Land && cell.Owner == Faction.Enemy && cell.Building == null && cell.Coord.R <= 2)
                {
                    cell.Owner = Faction.Player;
                    cell.CaptureFlashTimer = 1f;
                    flipped++;
                    cell.Coord.ToWorldXZ(out float fx, out float fz);
                    Events.Add(new SimEvent { Kind = SimEventKind.TileFlipped, Faction = Faction.Player, X = fx, Z = fz });
                }
            }

            Events.Add(new SimEvent
            {
                Kind = SimEventKind.UltimateCast,
                Faction = Faction.Player,
                X = 0f, Z = 1.2f,
                ArtifactId = ArtifactId.ChibiFireship,
                Label = "赤壁火船·烈焰焚江!"
            });
            RecountTerritory();
            CheckVictory();
            return true;
        }

        bool TryCastEnemyUltimate()
        {
            if (IsFinished || EnemyUltimateCharge < 100f || _enemyUltTelegraph > 0f) return false;
            EnemyUltimateCharge = 0f;
            // 1.2s 清晰预警读条（绝不无征兆瞬间秒杀玩家攻城部队！）
            _enemyUltTelegraph = 1.2f;
            Events.Add(new SimEvent
            {
                Kind = SimEventKind.StratagemApplied,
                Faction = Faction.Enemy,
                X = 0f, Z = 1.5f,
                Label = $"⚠ {Opponent.nickName} 正在蓄力【铁骑火矢】…"
            });
            return true;
        }

        void ExecuteEnemyUltimateImpact()
        {
            if (IsFinished) return;
            float dmg = 145f * Stage.EnemyStatMult * EnemyDmgBuff;
            for (int i = Units.Count - 1; i >= 0; i--)
            {
                var u = Units[i];
                if (u.Faction != Faction.Player) continue;
                u.Hp -= dmg;
                u.HitFlash = 1f;
                if (u.Hp <= 0f)
                {
                    EmitUnitDeath(u, 0f, -0.9f);
                    Units.RemoveAt(i);
                }
            }
            foreach (var b in Buildings)
            {
                if (b.Faction == Faction.Player)
                {
                    b.Hp -= dmg * 0.42f;
                    b.HitFlash = 1f;
                }
            }
            CleanupDeadBuildings();
            int flipped = 0;
            foreach (var cell in Grid.Values)
            {
                if (flipped >= 3) break;
                if (cell.Kind == TileKind.Land && cell.Owner == Faction.Player && cell.Building == null && cell.Coord.R >= -2)
                {
                    cell.Owner = Faction.Enemy;
                    cell.CaptureFlashTimer = 1f;
                    flipped++;
                    cell.Coord.ToWorldXZ(out float fx, out float fz);
                    Events.Add(new SimEvent { Kind = SimEventKind.TileFlipped, Faction = Faction.Enemy, X = fx, Z = fz });
                }
            }
            Events.Add(new SimEvent
            {
                Kind = SimEventKind.UltimateCast,
                Faction = Faction.Enemy,
                X = 0f, Z = -1.2f,
                Label = $"{Opponent.nickName} 发动【铁骑火矢】!"
            });
            RecountTerritory();
            CheckVictory();
        }

        void TriggerStratagemChoice()
        {
            IsPausedForStratagem = true;
            PendingStratagems.Clear();
            var pool = new List<StratagemDef>(GameDefs.Stratagems);
            for (int i = 0; i < 3 && pool.Count > 0; i++)
            {
                int idx = _rng.Next(pool.Count);
                PendingStratagems.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            Events.Add(new SimEvent { Kind = SimEventKind.StratagemOpened, Faction = Faction.Player, Label = "军师急报" });

            // v0.6.0 彻底根治「2:00 敌兵突然泉涌」Bug：
            // 严禁偷偷给敌方加 11s 翻倍出兵或 +95/+110 暴金！仅对等轻幅补防并明文告知玩家！
            if (!IsLivePeerPvp && _ghostQueue.Count == 0)
            {
                if (_stratagemWavesTriggered == 1)
                {
                    EnemyGold += 75f;
                    Events.Add(new SimEvent { Kind = SimEventKind.StratagemApplied, Faction = Faction.Enemy, Label = $"{Opponent.nickName} 启用锦囊：借粮补饷 +75" });
                }
                else
                {
                    EnemyDmgBuff += 0.12f;
                    foreach (var b in Buildings)
                        if (b.Faction == Faction.Enemy)
                            b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * 0.20f);
                    Events.Add(new SimEvent { Kind = SimEventKind.StratagemApplied, Faction = Faction.Enemy, Label = $"{Opponent.nickName} 启用锦囊：固守修城" });
                }
            }
        }

        public bool ChooseStratagem(int index, bool takeAllViaAd = false)
        {
            if (!IsPausedForStratagem || PendingStratagems.Count == 0) return false;
            if (takeAllViaAd)
            {
                foreach (var s in PendingStratagems)
                    ApplySingleStratagem(s);
            }
            else
            {
                if (index < 0 || index >= PendingStratagems.Count) return false;
                ApplySingleStratagem(PendingStratagems[index]);
            }

            RecordLocalAction("stratagem", 0, 0, 0, 0, takeAllViaAd ? 9 : index);
            PendingStratagems.Clear();
            IsPausedForStratagem = false;
            RecomputeWallsAndFrontiers();
            RecountTerritory();
            CheckVictory();
            return true;
        }

        void ApplySingleStratagem(StratagemDef def)
        {
            switch (def.Id)
            {
                case StratagemId.DoubleSpawn:
                    DoubleSpawnTimer = 16f;
                    break;
                case StratagemId.GoldWindfall:
                    PlayerGold += 120f;
                    break;
                case StratagemId.DropGuanYu:
                    HexCoord spot = FindBestFrontlineEmptyHex(Faction.Player);
                    if (Grid.ContainsKey(spot) && Grid[spot].Building == null)
                    {
                        var b = SpawnBuildingInternal(spot, Faction.Player, BuildingKind.Barracks, UnitKind.ShuGuanYu, 1, true);
                        SpawnUnitFromBuilding(b);
                    }
                    else
                    {
                        PlayerGold += 110f;
                    }
                    break;
                case StratagemId.FireOilStrike:
                    for (int i = Units.Count - 1; i >= 0; i--)
                    {
                        if (Units[i].Faction != Faction.Enemy) continue;
                        Units[i].Hp *= 0.62f;
                        Units[i].HitFlash = 1f;
                    }
                    break;
                case StratagemId.IronWalls:
                    PlayerDmgBuff += 0.18f;
                    foreach (var b in Buildings)
                        if (b.Faction == Faction.Player)
                            b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * 0.45f);
                    break;
                case StratagemId.InstantUltimate:
                    UltimateCharge = 100f;
                    break;
            }
            Events.Add(new SimEvent { Kind = SimEventKind.StratagemApplied, Faction = Faction.Player, Label = def.Title });
        }

        HexCoord FindBestFrontlineEmptyHex(Faction faction)
        {
            HexCoord best = default;
            float bestZ = faction == Faction.Player ? float.MinValue : float.MaxValue;
            bool found = false;
            foreach (var cell in Grid.Values)
            {
                if (cell.Kind != TileKind.Land || cell.Owner != faction || cell.Building != null) continue;
                cell.Coord.ToWorldXZ(out _, out float z);
                if ((faction == Faction.Player && z > bestZ) || (faction == Faction.Enemy && z < bestZ))
                {
                    bestZ = z;
                    best = cell.Coord;
                    found = true;
                }
            }
            return found ? best : default;
        }

        void BoostFrontlineOfferToElite()
        {
            HexCell bestP = null, bestE = null;
            foreach (var c in Grid.Values)
            {
                if (c.Kind != TileKind.Land || c.Building != null) continue;
                if (c.Owner == Faction.Player && c.PlayerOffer != SlotOfferKind.None && c.PlayerOffer != SlotOfferKind.Granary50 && c.PlayerOffer != SlotOfferKind.Barracks250)
                    if (bestP == null || c.Coord.R > bestP.Coord.R) bestP = c;
                if (c.Owner == Faction.Enemy && c.EnemyOffer != SlotOfferKind.None && c.EnemyOffer != SlotOfferKind.Granary50 && c.EnemyOffer != SlotOfferKind.Barracks250)
                    if (bestE == null || c.Coord.R < bestE.Coord.R) bestE = c;
            }
            if (bestP != null) bestP.PlayerOffer = SlotOfferKind.Barracks100;
            if (bestE != null) bestE.EnemyOffer = SlotOfferKind.Barracks100;
        }

        void BoostFrontlineOfferToLegendary()
        {
            HexCell best = null;
            foreach (var c in Grid.Values)
            {
                if (c.Kind == TileKind.Land && c.Owner == Faction.Player && c.Building == null && c.PlayerOffer != SlotOfferKind.None && c.PlayerOffer != SlotOfferKind.Granary50)
                {
                    if (best == null || c.Coord.R > best.Coord.R) best = c;
                }
            }
            if (best != null) best.PlayerOffer = SlotOfferKind.Barracks250;
        }

        UnitKind RollBarracksUnit(SlotOfferKind offer, Faction faction, HexCoord coord = default)
        {
            // 1:1 复刻《占城大师》官方指南概率表 + 1:25 传奇降临后双边同步提升传奇暴率！
            // 额外自然合营亲和（+18% 同稀有度相邻匹配）：让真人玩家每局稳定体验 2~4 次爽快的【合营 2★】！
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
                double epicCut = 1.0 - legProb;
                tier = r < 0.48 ? Rarity.Common : (r < 0.86 ? Rarity.Rare : (r < epicCut ? Rarity.Epic : Rarity.Legendary));
            }
            else
            {
                double legProb = IsLegendaryWaveActive ? 0.04 : 0.01;
                double epicCut = 1.0 - legProb;
                tier = r < 0.72 ? Rarity.Common : (r < 0.92 ? Rarity.Rare : (r < epicCut ? Rarity.Epic : Rarity.Legendary));
            }

            if (offer != SlotOfferKind.Barracks250 && _rng.NextDouble() < 0.22)
            {
                for (int d = 0; d < 6; d++)
                {
                    if (Grid.TryGetValue(coord.Neighbor(d), out var nb) && nb.Building != null &&
                        nb.Building.Faction == faction && nb.Building.Kind == BuildingKind.Barracks && nb.Building.StarLevel == 1)
                    {
                        var adjRar = GameDefs.Units[nb.Building.SpawnUnit].Rarity;
                        if (adjRar <= Rarity.Rare || offer == SlotOfferKind.Barracks100)
                            return nb.Building.SpawnUnit;
                    }
                }
            }

            if (faction == Faction.Player)
            {
                switch (tier)
                {
                    case Rarity.Legendary: return UnitKind.ShuZhaoYun;
                    case Rarity.Epic:      return UnitKind.ShuGuanYu;
                    case Rarity.Rare:      return UnitKind.ShuArcher;
                    default:               return UnitKind.ShuSpear;
                }
            }
            switch (tier)
            {
                case Rarity.Legendary: return UnitKind.WeiBoss;
                case Rarity.Epic:      return UnitKind.WeiCavalry;
                case Rarity.Rare:      return UnitKind.WeiArcher;
                default:               return UnitKind.WeiSword;
            }
        }

        BuildingState SpawnBuildingInternal(HexCoord coord, Faction faction, BuildingKind kind, UnitKind unitKind, int star, bool emitEvent, int cardId = -1)
        {
            var cell = Grid[coord];
            var udef = GameDefs.Units[unitKind];
            bool useV10Card = faction == Faction.Player && cardId >= 0 && cardId < MasterCatalog.Cards.Length;
            CardDefV10 cdef = useV10Card ? MasterCatalog.Cards[cardId] : null;
            float cardHpMult = faction == Faction.Player
                ? (useV10Card ? (1f + (Progress.GetOwnedCard(cardId).Level - 1) * 0.045f)
                  : kind == BuildingKind.Tower ? Progress.GetTowerLevelMult()
                  : kind == BuildingKind.Granary ? (1f + (Progress.GetCardLevel(4) - 1) * 0.05f)
                  : Progress.GetUnitLevelMult(unitKind))
                : 1f;
            float hpMult = (faction == Faction.Player ? Progress.TerritoryHpMultiplier : Stage.EnemyStatMult) * cardHpMult;
            if (faction == Faction.Player && (CampaignStage != null || IsFairArenaMode))
                hpMult *= PlayerSynergy.WallAndBldMult;

            float baseHp = kind == BuildingKind.Citadel ? 5800f
                         : useV10Card ? cdef.BuildingHp
                         : kind == BuildingKind.Granary ? 1900f
                         : kind == BuildingKind.Tower ? 1900f
                         : udef.BuildingHp;

            float interval = kind == BuildingKind.Granary ? GameDefs.GranaryCycleSec
                           : kind == BuildingKind.Tower ? (useV10Card ? cdef.AtkCd : 1.55f)
                           : (useV10Card && cdef.SpawnInterval > 0.5f ? cdef.SpawnInterval : udef.SpawnInterval);

            var b = new BuildingState
            {
                Id = _nextId++,
                Coord = coord,
                Faction = faction,
                Kind = kind,
                SpawnUnit = unitKind,
                StarLevel = star,
                CardId = useV10Card ? cardId : (faction == Faction.Player && kind == BuildingKind.Barracks ? ResolveCardIdForPlayerUnit(unitKind) : -1),
                MaxHp = baseHp * hpMult,
                Hp = baseHp * hpMult,
                ActionInterval = interval,
                // 自然错峰起跑（0.12~0.32），杜绝新造多营同帧齐喷造成「泉涌」假象！
                ActionTimer = interval * (0.12f + (float)_rng.NextDouble() * 0.20f),
                SpawnAnim = 1.0f,
            };
            cell.Building = b;
            cell.Owner = faction;
            cell.PlayerOffer = SlotOfferKind.None;
            cell.EnemyOffer = SlotOfferKind.None;
            Buildings.Add(b);

            Rarity effRarity = useV10Card ? cdef.Rarity : udef.Rarity;
            if (faction == Faction.Player && kind == BuildingKind.Barracks)
            {
                var curMvpRar = MasterCatalog.GetCard(MvpCardId).Rarity;
                if ((int)effRarity >= (int)curMvpRar)
                {
                    MvpUnitKind = unitKind;
                    if (b.CardId >= 0) MvpCardId = b.CardId;
                }
            }

            if (emitEvent)
            {
                coord.ToWorldXZ(out float wx, out float wz);
                string rarPrefix = effRarity == Rarity.Legendary ? "★★传奇·"
                                 : effRarity == Rarity.Epic      ? "★史诗·"
                                 : effRarity == Rarity.Rare      ? "稀有·"
                                 : "普通·";
                string cardLabel = useV10Card ? cdef.Name : udef.Name;
                string lbl = kind == BuildingKind.Granary ? "粮仓 +2.4/秒"
                           : kind == BuildingKind.Tower   ? (useV10Card ? cdef.Name : "连弩塔")
                           : rarPrefix + cardLabel;
                Events.Add(new SimEvent
                {
                    Kind = SimEventKind.Built,
                    Faction = faction,
                    X = wx, Z = wz,
                    Rarity = kind == BuildingKind.Barracks ? effRarity : Rarity.Common,
                    UnitKind = unitKind,
                    BuildingKind = kind,
                    StarLevel = star,
                    CardId = b.CardId,
                    Label = lbl
                });
            }
            return b;
        }

        void StepBuildings(float dt)
        {
            int pBarracks = 0, pRanged = 0, eBarracks = 0;
            for (int i = 0; i < Buildings.Count; i++)
            {
                var b = Buildings[i];
                if (b.Kind == BuildingKind.Barracks || b.Kind == BuildingKind.Citadel)
                {
                    if (b.Faction == Faction.Player)
                    {
                        pBarracks++;
                        if (GameDefs.Units[b.SpawnUnit].IsRanged) pRanged++;
                    }
                    else if (b.Faction == Faction.Enemy)
                    {
                        eBarracks++;
                    }
                }
            }
            ShuSynergyCount = pBarracks;
            RangedSynergyCount = pRanged;
            float pSynSpeed = pBarracks >= 6 ? 1.24f : (pBarracks >= 4 ? 1.12f : 1.0f);
            float eSynSpeed = eBarracks >= 6 ? 1.24f : (eBarracks >= 4 ? 1.12f : 1.0f);

            for (int i = 0; i < Buildings.Count; i++)
            {
                var b = Buildings[i];
                if (b.HitFlash > 0f) b.HitFlash = Math.Max(0f, b.HitFlash - dt * 3.5f);
                if (b.SpawnAnim > 0f) b.SpawnAnim = Math.Max(0f, b.SpawnAnim - dt * 2.8f);

                float rate = 1f;
                if (b.Kind == BuildingKind.Granary)
                {
                    if (IsFeverClimax) rate *= 1.40f;
                }
                else if (b.Kind == BuildingKind.Barracks || b.Kind == BuildingKind.Citadel)
                {
                    if (IsFeverClimax) rate *= 1.30f;
                    if (b.Faction == Faction.Player)
                    {
                        rate *= pSynSpeed;
                        if (DoubleSpawnTimer > 0f) rate *= 2.0f;
                    }
                    else
                    {
                        rate *= eSynSpeed;
                        if (EnemyDoubleSpawnTimer > 0f) rate *= 2.0f;
                    }
                }

                b.ActionTimer += dt * rate;
                if (b.ActionTimer < b.ActionInterval) continue;

                if (b.Kind == BuildingKind.Granary)
                {
                    b.ActionTimer -= b.ActionInterval;
                    int basePay = GameDefs.GranaryBasePayout + (b.Faction == Faction.Player ? Progress.GetGranaryBonusPayout() : 0);
                    float starPayMult = b.StarLevel >= 3 ? 2.35f : (b.StarLevel >= 2 ? 1.60f : 1.0f);
                    int payout = (int)Math.Round(basePay * starPayMult);
                    if (b.Faction == Faction.Player) PlayerGold += payout;
                    else EnemyGold += payout;
                    b.Coord.ToWorldXZ(out float bx, out float bz);
                    Events.Add(new SimEvent { Kind = SimEventKind.CoinHarvested, Faction = b.Faction, X = bx, Z = bz, Value = payout });
                }
                else if (b.Kind == BuildingKind.Tower)
                {
                    b.Coord.ToWorldXZ(out float bx, out float bz);
                    float towerRange = (b.Faction == Faction.Player && b.CardId >= 0) ? Math.Max(3.6f, MasterCatalog.GetCard(b.CardId).Range) : 3.85f;
                    UnitState target = FindNearestEnemyUnit(bx, bz, b.Faction, towerRange);
                    if (target != null)
                    {
                        b.ActionTimer = 0f;
                        FireTowerAttackV10(b, bx, bz, target);
                    }
                    else
                    {
                        b.ActionTimer = b.ActionInterval;
                    }
                }
                else if (b.Kind == BuildingKind.Barracks || b.Kind == BuildingKind.Citadel)
                {
                    // 敌军自然错峰防泉涌阀：若 0.58s 内刚出过敌兵，则本营顺延半秒，绝不出现多营同帧井喷！
                    if (b.Faction == Faction.Enemy && _enemySpawnPaceGuard > 0f)
                    {
                        b.ActionTimer = b.ActionInterval;
                        continue;
                    }
                    b.ActionTimer -= b.ActionInterval;
                    if (Units.Count < 140)
                    {
                        SpawnUnitFromBuilding(b);
                        if (b.Faction == Faction.Enemy) _enemySpawnPaceGuard = 0.56f;
                    }
                }
            }
        }

        public void SpawnUnitDirect(HexCoord coord, Faction faction, UnitKind kind, int star = 1)
        {
            var def = GameDefs.Units[kind];
            coord.ToWorldXZ(out float bx, out float bz);
            Units.Add(new UnitState
            {
                Id = _nextId++,
                Faction = faction,
                Kind = kind,
                StarLevel = star,
                X = bx, Z = bz,
                FacingX = faction == Faction.Player ? 0.35f : -0.35f,
                FacingZ = faction == Faction.Player ? 0.94f : -0.94f,
                MaxHp = def.MaxHp * (star >= 2 ? 1.85f : 1f),
                Hp = def.MaxHp * (star >= 2 ? 1.85f : 1f),
                Attack = def.Attack * (star >= 2 ? 1.85f : 1f),
                AttackCd = def.AttackCooldown,
                AttackTimer = 0f,
                Range = def.AttackRange,
                MoveSpeed = def.MoveSpeed,
                IsRanged = def.IsRanged,
                WalkPhase = 2f,
                IsMoving = true,
                SkillCooldown = 2.4f,
            });
        }

        void SpawnUnitFromBuilding(BuildingState b)
        {
            var def = GameDefs.Units[b.SpawnUnit];
            bool useCard = b.Faction == Faction.Player && b.CardId >= 0 && b.CardId < MasterCatalog.Cards.Length && !MasterCatalog.Cards[b.CardId].IsGranary && !MasterCatalog.Cards[b.CardId].IsTower;
            CardDefV10 cdef = useCard ? MasterCatalog.Cards[b.CardId] : null;
            b.Coord.ToWorldXZ(out float bx, out float bz);
            float starMult = b.StarLevel >= 3 ? 2.55f : (b.StarLevel >= 2 ? 1.72f : 1.0f);
            float cardMult = b.Faction == Faction.Player
                ? (useCard ? (1f + (Progress.GetOwnedCard(b.CardId).Level - 1) * 0.045f) : Progress.GetUnitLevelMult(b.SpawnUnit))
                : 1f;
            float metaAtk = (b.Faction == Faction.Player ? Progress.TerritoryAtkMultiplier * PlayerDmgBuff : Stage.EnemyStatMult * EnemyDmgBuff) * cardMult;
            float metaHp = (b.Faction == Faction.Player ? Progress.TerritoryHpMultiplier : Stage.EnemyStatMult) * cardMult;
            float jx = (float)(_rng.NextDouble() - 0.5) * 0.42f;
            float jz = (b.Faction == Faction.Player ? 0.36f : -0.36f);

            float uHp  = useCard ? cdef.BaseUnitHp : def.MaxHp;
            float uAtk = useCard ? cdef.BaseAtk : def.Attack;
            float uCd  = useCard ? cdef.AtkCd : def.AttackCooldown;
            float uRng = useCard ? cdef.Range : def.AttackRange;
            float uSpd = useCard ? cdef.MoveSpeed : def.MoveSpeed;
            bool uRanged = useCard ? (cdef.UnitClass == UnitClassKind.Ranged) : def.IsRanged;

            var spawned = new UnitState
            {
                Id = _nextId++,
                Faction = b.Faction,
                Kind = b.SpawnUnit,
                StarLevel = b.StarLevel,
                CardId = b.CardId,
                X = bx + jx,
                Z = bz + jz,
                FacingX = b.Faction == Faction.Player ? 0.25f : -0.25f,
                FacingZ = b.Faction == Faction.Player ? 1f : -1f,
                MaxHp = uHp * starMult * metaHp,
                Hp = uHp * starMult * metaHp,
                Attack = uAtk * starMult * metaAtk,
                AttackCd = uCd,
                AttackTimer = 0f,
                Range = uRng,
                MoveSpeed = uSpd,
                IsRanged = uRanged,
                WalkPhase = (float)(_rng.NextDouble() * 4.0),
                IsMoving = true,
            };
            ApplyV10UnitModifiersOnSpawn(b, spawned);
            Units.Add(spawned);
            MaybeTriggerExtraUnitSpawnV10(b, spawned);
        }

        void StepGhostPlayback()
        {
            while (_ghostCursor < _ghostQueue.Count && _ghostQueue[_ghostCursor].tick <= CurrentTick)
            {
                ApplyRemoteAction(_ghostQueue[_ghostCursor]);
                _ghostCursor++;
            }
        }

        /// <summary>
        /// 中等难度公平天梯对手指挥官（与玩家完全一致的金币成长公式，零经济作弊）：
        /// - 0..45s：先建 2~3 座粮仓滚雪球 + 补 1~2 座兵营；
        /// - 45..115s：防线承压时补连弩塔、主动 2合1 升星、攒 100 金出精锐骑射；
        /// - 115..180s：攒 250 金出虎将营 + 满怒放反击技！
        /// </summary>
        void StepEnemyCommander(float dt)
        {
            _enemyAiTimer -= dt;
            if (_enemyAiTimer > 0f) return;
            // v0.6.0 平滑人类落子节奏（4.9s -> 3.8s -> 3.3s），彻底消除 60s 节点突然 2.2s 连拍暴兵的「泉涌」割裂感！
            _enemyAiTimer = ElapsedTime < 55f ? Stage.EnemyDecisionInterval
                          : (ElapsedTime < 115f ? Stage.EnemyDecisionInterval * 0.78f : Stage.EnemyDecisionInterval * 0.68f);

            // 1. 优先检查敌方满怒反击大招（当玩家兵团压入北岸或中盘团战胶着时释放）
            if (EnemyUltimateCharge >= 100f)
            {
                int invading = 0;
                for (int i = 0; i < Units.Count; i++)
                    if (Units[i].Faction == Faction.Player && Units[i].Z > -0.6f) invading++;
                if (invading >= 2)
                {
                    TryCastEnemyUltimate();
                    return;
                }
            }

            // 2. 主动执行相邻同营 2合1（1★→2★ 与 2★史诗/传奇→3★，与玩家对等运用核心机制！）
            for (int i = 0; i < Buildings.Count; i++)
            {
                var a = Buildings[i];
                if (a.Faction != Faction.Enemy || a.Kind != BuildingKind.Barracks || a.StarLevel > 2) continue;
                for (int d = 0; d < 6; d++)
                {
                    if (!Grid.TryGetValue(a.Coord.Neighbor(d), out var nb) || nb.Building == null) continue;
                    var b = nb.Building;
                    if (b.Id != a.Id && b.Faction == Faction.Enemy && b.Kind == BuildingKind.Barracks && b.StarLevel == a.StarLevel && b.SpawnUnit == a.SpawnUnit)
                    {
                        if (TryMergeBarracksInternal(a.Coord, b.Coord, Faction.Enemy, false))
                            return;
                    }
                }
            }

            // 2B. 对等运用原地金币升星（60s 中盘增援后主动把前排 1★/2★ 兵营升阶，防止玩家升星后单方面碾压 AI！）
            if (ElapsedTime >= 60f && EnemyGold >= 85f)
            {
                BuildingState bestUp = null;
                int targetMaxStar = ElapsedTime >= 110f ? 2 : 1;
                for (int i = 0; i < Buildings.Count; i++)
                {
                    var eb = Buildings[i];
                    if (eb.Faction != Faction.Enemy || eb.Kind != BuildingKind.Barracks || eb.StarLevel > targetMaxStar) continue;
                    int upCost = GetBuildingUpgradeCost(eb);
                    if (upCost > 0 && EnemyGold >= upCost + 15f)
                    {
                        if (bestUp == null || eb.Coord.R < bestUp.Coord.R) bestUp = eb;
                    }
                }
                if (bestUp != null && TryUpgradeBuildingInternal(bestUp.Coord, Faction.Enemy, false, out _))
                    return;
            }

            // 3. 收集所有敌方前沿合法槽位
            var offers = new List<HexCell>();
            foreach (var cell in Grid.Values)
            {
                if (cell.Kind == TileKind.Land && cell.Owner == Faction.Enemy && cell.Building == null && cell.EnemyOffer != SlotOfferKind.None)
                    offers.Add(cell);
            }
            if (offers.Count == 0) return;

            int mines = EnemyGranaryCount;
            int towers = 0, barracks = 0;
            foreach (var b in Buildings)
            {
                if (b.Faction != Faction.Enemy) continue;
                if (b.Kind == BuildingKind.Tower) towers++;
                if (b.Kind == BuildingKind.Barracks || b.Kind == BuildingKind.Citadel) barracks++;
            }

            // 阶段目标：前期先抢粮仓至 3 座（跟玩家一样滚金币成长！），中期补塔/100金精营，后期憋 250 金神营
            int targetMines = ElapsedTime < 55f ? 3 : (ElapsedTime < 110f ? 4 : 5);
            bool underPressure = PlayerTileCount > EnemyTileCount + 3;

            HexCell chosen = null;

            // (a) 优先在后排安全格建粮仓滚经济（像真人一样躲在兵营城墙后！）
            if (mines < targetMines && (!underPressure || barracks >= 2))
            {
                HexCell bestMine = null;
                foreach (var c in offers)
                    if (c.EnemyOffer == SlotOfferKind.Granary50 && (bestMine == null || c.Coord.R > bestMine.Coord.R))
                        bestMine = c;
                if (bestMine != null)
                {
                    if (EnemyGold >= 50f) TryBuildAtInternal(bestMine.Coord, Faction.Enemy, false);
                    return; // 刻意等够 50 金建粮仓，呈现真实人类攒钱节奏！
                }
            }

            // 辅助函数：挑选最靠前（最小 R、靠近中线正面压进）的槽位建兵营/防塔
            HexCell PickFrontOffer(SlotOfferKind targetKind)
            {
                HexCell best = null;
                foreach (var c in offers)
                {
                    if (c.EnemyOffer != targetKind) continue;
                    if (best == null || c.Coord.R < best.Coord.R || (c.Coord.R == best.Coord.R && Math.Abs(c.Coord.Q + c.Coord.R * 0.5f) < Math.Abs(best.Coord.Q + best.Coord.R * 0.5f)))
                        best = c;
                }
                return best;
            }

            // (b) 承压补防塔
            if (underPressure && towers < 2)
            {
                chosen = PickFrontOffer(SlotOfferKind.Tower50);
                if (chosen != null && EnemyGold >= 50f)
                {
                    TryBuildAtInternal(chosen.Coord, Faction.Enemy, false);
                    return;
                }
            }

            // (c) 后期（>=105s）若刷出 250 金神营且经济充裕，攒钱必买！
            if (ElapsedTime >= 105f && mines >= 3)
            {
                var elite250 = PickFrontOffer(SlotOfferKind.Barracks250);
                if (elite250 != null)
                {
                    if (EnemyGold >= 250f) TryBuildAtInternal(elite250.Coord, Faction.Enemy, false);
                    else if (EnemyGold >= 150f) return; // 攒钱等 250 金神营
                }
            }

            // (d) 中期（>=45s）优先买 100 金精营
            if (ElapsedTime >= 45f)
            {
                var mid100 = PickFrontOffer(SlotOfferKind.Barracks100);
                if (mid100 != null)
                {
                    if (EnemyGold >= 100f) { TryBuildAtInternal(mid100.Coord, Faction.Enemy, false); return; }
                    if (EnemyGold >= 70f && !underPressure) return; // 稍微攒 3 秒买 100 金精营
                }
            }

            // (e) 常规 50 金兵营或 ?25 盲盒（始终向前排蛇形扩张推线！）
            chosen = PickFrontOffer(SlotOfferKind.Barracks50)
                  ?? PickFrontOffer(SlotOfferKind.Tower50)
                  ?? PickFrontOffer(SlotOfferKind.Mystery25);
            if (chosen != null && EnemyGold >= GameDefs.OfferCost(chosen.EnemyOffer))
                TryBuildAtInternal(chosen.Coord, Faction.Enemy, false);
        }

        void EmitUnitDeath(UnitState u, float kbX, float kbZ)
        {
            Events.Add(new SimEvent
            {
                Kind = SimEventKind.UnitDied,
                Faction = u.Faction,
                UnitKind = u.Kind,
                StarLevel = u.StarLevel,
                X = u.X,
                Z = u.Z,
                TargetX = u.X + kbX,
                TargetZ = u.Z + kbZ,
            });
        }

        void SpawnProjectile(Faction faction, UnitKind srcKind, int star, float sx, float sz, float tx, float tz, int targetUnitId, int targetBldId, float dmg)
        {
            float dist = (float)Math.Sqrt((tx - sx) * (tx - sx) + (tz - sz) * (tz - sz));
            float flight = Math.Max(0.14f, Math.Min(0.34f, dist * 0.085f));
            Projectiles.Add(new ProjectileState
            {
                Id = _nextId++,
                Faction = faction,
                SourceUnit = srcKind,
                SourceStar = star,
                StartX = sx,
                StartZ = sz,
                X = sx,
                Z = sz,
                TargetX = tx,
                TargetZ = tz,
                TargetUnitId = targetUnitId,
                TargetBldId = targetBldId,
                Damage = dmg,
                Age = 0f,
                FlightTime = flight,
            });
            Events.Add(new SimEvent
            {
                Kind = SimEventKind.ArrowFired,
                Faction = faction,
                UnitKind = srcKind,
                StarLevel = star,
                X = sx,
                Z = sz,
                TargetX = tx,
                TargetZ = tz,
                Value = (int)dmg
            });
        }

        UnitState FindUnitById(int id)
        {
            if (id <= 0) return null;
            for (int i = 0; i < Units.Count; i++)
                if (Units[i].Id == id) return Units[i];
            return null;
        }

        BuildingState FindBuildingById(int id)
        {
            if (id <= 0) return null;
            for (int i = 0; i < Buildings.Count; i++)
                if (Buildings[i].Id == id) return Buildings[i];
            return null;
        }

        void StepProjectiles(float dt)
        {
            for (int i = Projectiles.Count - 1; i >= 0; i--)
            {
                var p = Projectiles[i];
                p.Age += dt;
                var tu = FindUnitById(p.TargetUnitId);
                if (tu != null && tu.Hp > 0f) { p.TargetX = tu.X; p.TargetZ = tu.Z; }
                float t = Math.Min(1f, p.Age / Math.Max(0.05f, p.FlightTime));
                p.X = p.StartX + (p.TargetX - p.StartX) * t;
                p.Z = p.StartZ + (p.TargetZ - p.StartZ) * t;

                if (t >= 1f)
                {
                    if (tu != null && tu.Hp > 0f)
                    {
                        tu.Hp -= p.Damage;
                        tu.HitFlash = 1f;
                        float dx = p.TargetX - p.StartX, dz = p.TargetZ - p.StartZ;
                        float len = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dz * dz));
                        tu.KnockbackX += (dx / len) * 0.14f;
                        tu.KnockbackZ += (dz / len) * 0.14f;
                    }
                    else if (p.TargetBldId > 0)
                    {
                        var tb = FindBuildingById(p.TargetBldId);
                        if (tb != null && tb.Hp > 0f)
                        {
                            tb.Hp -= p.Damage;
                            tb.HitFlash = 1f;
                        }
                    }
                    Events.Add(new SimEvent
                    {
                        Kind = SimEventKind.ProjectileHit,
                        Faction = p.Faction,
                        UnitKind = p.SourceUnit,
                        X = p.StartX,
                        Z = p.StartZ,
                        TargetX = p.TargetX,
                        TargetZ = p.TargetZ,
                        Value = (int)p.Damage
                    });
                    Projectiles.RemoveAt(i);
                }
            }
        }

        void ResolvePendingMeleeHit(UnitState u)
        {
            float dmg = u.PendingDmg;
            if (dmg <= 0f) return;
            u.PendingDmg = 0f;
            float tx = u.PendingTargetX, tz = u.PendingTargetZ;
            bool landed = false;

            if (u.PendingTargetUnitId > 0)
            {
                var tu = FindUnitById(u.PendingTargetUnitId);
                if (tu != null && tu.Hp > 0f)
                {
                    ApplyV10CombatDamageToUnit(u, tu, ref dmg);
                    tu.HitFlash = 1f;
                    tx = tu.X; tz = tu.Z;
                    float dx = tx - u.X, dz = tz - u.Z;
                    float len = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dz * dz));
                    float kb = (u.Kind == UnitKind.ShuGuanYu || u.Kind == UnitKind.ShuZhaoYun || u.Kind == UnitKind.WeiBoss) ? 0.34f : 0.18f;
                    tu.KnockbackX += (dx / len) * kb;
                    tu.KnockbackZ += (dz / len) * kb;
                    landed = true;
                }
            }
            else if (u.PendingTargetBldId > 0)
            {
                var tb = FindBuildingById(u.PendingTargetBldId);
                if (tb != null && tb.Hp > 0f)
                {
                    ApplyV10CombatDamageToBuilding(u, tb, ref dmg);
                    tb.HitFlash = 1f;
                    tb.Coord.ToWorldXZ(out tx, out tz);
                    landed = true;
                }
            }
            u.PendingTargetUnitId = 0;
            u.PendingTargetBldId = 0;
            if (landed)
            {
                Events.Add(new SimEvent
                {
                    Kind = SimEventKind.UnitHit,
                    Faction = u.Faction,
                    UnitKind = u.Kind,
                    StarLevel = u.StarLevel,
                    X = u.X,
                    Z = u.Z,
                    TargetX = tx,
                    TargetZ = tz,
                    Value = (int)dmg
                });
            }
        }

        void StepUnits(float dt)
        {
            for (int i = Units.Count - 1; i >= 0; i--)
            {
                var u = Units[i];
                if (u.Hp <= 0f)
                {
                    EmitUnitDeath(u, u.KnockbackX * 2.4f, u.KnockbackZ * 2.4f);
                    if (u.Faction == Faction.Enemy)
                    {
                        PlayerUnitsKilled++;
                        WoodEarnedInMatch += (u.Kind == UnitKind.WeiBoss ? 10 : 3);
                        UltimateCharge = Math.Min(100f, UltimateCharge + 5.5f);
                    }
                    else
                    {
                        EnemyUltimateCharge = Math.Min(100f, EnemyUltimateCharge + 5.5f);
                    }
                    Units.RemoveAt(i);
                    continue;
                }

                // 物理受击击退衰减（受击瞬间产生干脆打击退感，同时严格约束在陆地内！）
                if (Math.Abs(u.KnockbackX) > 0.002f || Math.Abs(u.KnockbackZ) > 0.002f)
                {
                    float kx = u.X + u.KnockbackX * Math.Min(1f, dt * 14f);
                    float kz = u.Z + u.KnockbackZ * Math.Min(1f, dt * 14f);
                    if (Grid.ContainsKey(HexCoord.FromWorldXZ(kx, kz))) { u.X = kx; u.Z = kz; }
                    float damp = Math.Max(0f, 1f - dt * 12f);
                    u.KnockbackX *= damp;
                    u.KnockbackZ *= damp;
                }

                if (u.HitFlash > 0f) u.HitFlash = Math.Max(0f, u.HitFlash - dt * 4.5f);
                if (u.AttackAnim > 0f) u.AttackAnim = Math.Max(0f, u.AttackAnim - dt / 0.48f);
                if (u.AttackTimer > 0f) u.AttackTimer = Math.Max(0f, u.AttackTimer - dt);
                if (u.SkillCooldown > 0f) u.SkillCooldown = Math.Max(0f, u.SkillCooldown - dt);
                if (u.SlowTimer > 0f) u.SlowTimer = Math.Max(0f, u.SlowTimer - dt);
                if (u.HitDelayTimer > 0f)
                {
                    u.HitDelayTimer -= dt;
                    if (u.HitDelayTimer <= 0f)
                    {
                        u.HitDelayTimer = 0f;
                        ResolvePendingMeleeHit(u);
                    }
                }

                UnitState enemyUnit = FindNearestEnemyUnit(u.X, u.Z, u.Faction, u.Range + 0.35f);
                BuildingState enemyBld = enemyUnit == null ? FindNearestEnemyBuilding(u.X, u.Z, u.Faction, u.Range + 0.72f) : null;

                if (enemyUnit != null)
                {
                    u.IsMoving = false;
                    float adx = enemyUnit.X - u.X, adz = enemyUnit.Z - u.Z;
                    float alen = (float)Math.Sqrt(adx * adx + adz * adz);
                    if (alen > 0.01f) { u.FacingX = adx / alen; u.FacingZ = adz / alen; }
                    if (u.AttackTimer <= 0f)
                    {
                        u.AttackTimer = u.AttackCd;
                        u.AttackAnim = 1f;
                        if (u.SkillCooldown <= 0f && TryCastUnitActiveSkillV10(u, enemyUnit, null))
                        {
                            continue;
                        }
                        if (u.IsRanged)
                        {
                            SpawnProjectile(u.Faction, u.Kind, u.StarLevel, u.X, u.Z, enemyUnit.X, enemyUnit.Z, enemyUnit.Id, 0, u.Attack);
                        }
                        else
                        {
                            // 在第 3~4 帧挥砍/突刺高潮瞬间精准结算伤害 + 双通刀光枪芒 + 击退！（彻底告别举刀前空气掉血！）
                            u.HitDelayTimer = 0.16f;
                            u.PendingTargetUnitId = enemyUnit.Id;
                            u.PendingTargetBldId = 0;
                            u.PendingTargetX = enemyUnit.X;
                            u.PendingTargetZ = enemyUnit.Z;
                            u.PendingDmg = u.Attack;
                        }
                    }
                    continue;
                }

                if (enemyBld != null)
                {
                    u.IsMoving = false;
                    enemyBld.Coord.ToWorldXZ(out float bx, out float bz);
                    float adx = bx - u.X, adz = bz - u.Z;
                    float alen = (float)Math.Sqrt(adx * adx + adz * adz);
                    if (alen > 0.01f) { u.FacingX = adx / alen; u.FacingZ = adz / alen; }
                    if (u.AttackTimer <= 0f)
                    {
                        u.AttackTimer = u.AttackCd;
                        u.AttackAnim = 1f;
                        if (u.SkillCooldown <= 0f && TryCastUnitActiveSkillV10(u, null, enemyBld))
                        {
                            continue;
                        }
                        // 合围城墙 26% 减伤 + 最后60秒决战狂潮攻城破壁 +90%，让中后期强攻能真实破城爆主堡绝杀！
                        float feverSiege = IsFeverClimax ? FeverSiegeMultiplier : 1.0f;
                        float dmg = u.Attack * (IsBuildingWalled(enemyBld) ? 0.74f : 1.0f) * feverSiege;
                        if (u.IsRanged)
                        {
                            SpawnProjectile(u.Faction, u.Kind, u.StarLevel, u.X, u.Z, bx, bz, 0, enemyBld.Id, dmg);
                        }
                        else
                        {
                            u.HitDelayTimer = 0.16f;
                            u.PendingTargetUnitId = 0;
                            u.PendingTargetBldId = enemyBld.Id;
                            u.PendingTargetX = bx;
                            u.PendingTargetZ = bz;
                            u.PendingDmg = dmg;
                        }
                    }
                    continue;
                }

                // 自动跨桥寻路推进（步态周期严格绑定真实地面位移，冰封减速实时生效，彻底消除滑步！）
                ComputeWaypoint(u, out float tx, out float tz);
                float dx = tx - u.X;
                float dz = tz - u.Z;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                if (dist > 0.05f)
                {
                    float oldX = u.X, oldZ = u.Z;
                    float spdMult = (u.SlowTimer > 0f ? 0.65f : 1.0f) * (ActiveWeeklyAffix == 1 ? 1.20f : 1.0f);
                    float step = u.MoveSpeed * spdMult * dt;
                    float nx = u.X + (dx / dist) * step;
                    float nz = u.Z + (dz / dist) * step;
                    ApplySoftSeparation(u, i, ref nx, ref nz, dt);

                    HexCoord nextHex = HexCoord.FromWorldXZ(nx, nz);
                    if (Grid.ContainsKey(nextHex))
                    {
                        u.X = nx;
                        u.Z = nz;
                    }
                    else
                    {
                        // 严禁涉水踩空格！遇到中央装饰青莲池或边界水湾时，自动沿切向切入相邻实心陆地格绕行！
                        float sideDir = (u.X >= 0.05f) ? 1f : (u.X <= -0.05f ? -1f : ((u.Id % 2 == 0) ? 1f : -1f));
                        float sx = u.X + sideDir * step * 0.92f;
                        float sz = u.Z + Math.Sign(dz) * step * 0.35f;
                        if (Grid.ContainsKey(HexCoord.FromWorldXZ(sx, sz)))
                        {
                            u.X = sx;
                            u.Z = sz;
                        }
                        else if (Grid.ContainsKey(HexCoord.FromWorldXZ(sx, u.Z)))
                        {
                            u.X = sx;
                        }
                    }
                    float moved = (float)Math.Sqrt((u.X - oldX) * (u.X - oldX) + (u.Z - oldZ) * (u.Z - oldZ));
                    u.IsMoving = moved > 0.0005f;
                    if (moved > 0.0005f)
                    {
                        float vx = (u.X - oldX) / moved;
                        float vz = (u.Z - oldZ) / moved;
                        // 平滑插值全向朝向（防止微抖导致上下/左右贴图闪烁！）
                        float blend = Math.Min(1f, dt * 11f);
                        u.FacingX = u.FacingX + (vx - u.FacingX) * blend;
                        u.FacingZ = u.FacingZ + (vz - u.FacingZ) * blend;
                    }
                    // 每走 1.0 世界格推进 7.8 帧（完美匹配 8 帧 Veo 丝滑步态循环，彻底告别滑步与顿挫！）
                    u.WalkPhase += moved * 7.8f;
                }
                else
                {
                    u.IsMoving = false;
                }

                // 踩格翻色占领
                HexCoord curHex = HexCoord.FromWorldXZ(u.X, u.Z);
                if (Grid.TryGetValue(curHex, out var cell) && cell.Kind == TileKind.Land && cell.Building == null && cell.Owner != u.Faction)
                {
                    cell.Owner = u.Faction;
                    cell.CaptureFlashTimer = 1.0f;
                    if (u.Faction == Faction.Player) UltimateCharge = Math.Min(100f, UltimateCharge + 3.5f);
                    else EnemyUltimateCharge = Math.Min(100f, EnemyUltimateCharge + 3.5f);
                    curHex.ToWorldXZ(out float fx, out float fz);
                    Events.Add(new SimEvent { Kind = SimEventKind.TileFlipped, Faction = u.Faction, X = fx, Z = fz });
                }
            }

            CleanupDeadBuildings();
        }

        void ApplySoftSeparation(UnitState u, int selfIdx, ref float nx, ref float nz, float dt)
        {
            // v0.7.0 清晰军阵展开推斥（0.46f 间距，最多 8 邻兵，彻底杜绝前线十兵叠成一团糊糊！）
            float pushX = 0f, pushZ = 0f;
            int count = 0;
            const float minDist = 0.68f;
            const float minDistSq = minDist * minDist;
            for (int j = 0; j < Units.Count && count < 8; j++)
            {
                if (j == selfIdx) continue;
                var o = Units[j];
                if (o.Faction != u.Faction) continue;
                float rx = nx - o.X;
                float rz = nz - o.Z;
                float d2 = rx * rx + rz * rz;
                if (d2 > 0.0001f && d2 < minDistSq)
                {
                    float d = (float)Math.Sqrt(d2);
                    float w = (minDist - d) / minDist;
                    pushX += (rx / d) * w;
                    pushZ += (rz / d) * w;
                    count++;
                }
            }
            if (count > 0)
            {
                nx += pushX * dt * 2.55f;
                nz += pushZ * dt * 2.55f;
            }
        }

        void ComputeWaypoint(UnitState u, out float tx, out float tz)
        {
            // v0.3.0 正面会战寻路：取消跨中线 Z 符号隔离限制，4.6 格内只要有敌军立刻主动迎头冲锋接战！
            UnitState nearEnemy = FindNearestEnemyUnit(u.X, u.Z, u.Faction, 4.6f);
            if (nearEnemy != null)
            {
                tx = nearEnemy.X;
                tz = nearEnemy.Z;
                return;
            }

            // 无近距敌兵时，沿开放六边形平川直扑最近敌方建筑（全线畅通正面对决！）
            BuildingState b = FindNearestEnemyBuilding(u.X, u.Z, u.Faction, 999f);
            if (b != null)
            {
                b.Coord.ToWorldXZ(out tx, out tz);
                return;
            }
            tx = 0f;
            tz = u.Faction == Faction.Player ? 8f : -8f;
        }

        bool IsBuildingWalled(BuildingState b)
        {
            for (int d = 0; d < 6; d++)
            {
                if (Grid.TryGetValue(b.Coord.Neighbor(d), out var n) && n.Building != null && n.Building.Faction == b.Faction)
                    return true;
            }
            return false;
        }

        void CleanupDeadBuildings()
        {
            bool changed = false;
            for (int i = Buildings.Count - 1; i >= 0; i--)
            {
                var b = Buildings[i];
                if (b.Hp > 0f) continue;
                var cell = Grid[b.Coord];
                cell.Building = null;
                if (b.Faction == Faction.Enemy)
                {
                    cell.Owner = Faction.Player;
                    cell.CaptureFlashTimer = 1f;
                    PlayerGold += 30f;
                    WoodEarnedInMatch += 12;
                    UltimateCharge = Math.Min(100f, UltimateCharge + 14f);
                }
                else
                {
                    cell.Owner = Faction.Enemy;
                    cell.CaptureFlashTimer = 1f;
                    EnemyGold += 30f;
                    EnemyUltimateCharge = Math.Min(100f, EnemyUltimateCharge + 14f);
                }
                b.Coord.ToWorldXZ(out float bx, out float bz);
                Events.Add(new SimEvent { Kind = SimEventKind.BuildingDestroyed, Faction = b.Faction, X = bx, Z = bz });
                Buildings.RemoveAt(i);
                changed = true;
            }
            if (changed)
                RecomputeWallsAndFrontiers();
        }

        UnitState FindNearestEnemyUnit(float x, float z, Faction myFaction, float maxRange)
        {
            UnitState best = null;
            float bestD2 = maxRange * maxRange;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u.Faction == myFaction || u.Hp <= 0f) continue;
                float d2 = (u.X - x) * (u.X - x) + (u.Z - z) * (u.Z - z);
                if (d2 < bestD2) { bestD2 = d2; best = u; }
            }
            return best;
        }

        BuildingState FindNearestEnemyBuilding(float x, float z, Faction myFaction, float maxRange)
        {
            BuildingState best = null;
            float bestD2 = maxRange * maxRange;
            for (int i = 0; i < Buildings.Count; i++)
            {
                var b = Buildings[i];
                if (b.Faction == myFaction || b.Hp <= 0f) continue;
                b.Coord.ToWorldXZ(out float bx, out float bz);
                float d2 = (bx - x) * (bx - x) + (bz - z) * (bz - z);
                if (d2 < bestD2) { bestD2 = d2; best = b; }
            }
            return best;
        }

        bool HasAdjacentBuilding(HexCoord coord, Faction faction)
        {
            for (int d = 0; d < 6; d++)
            {
                if (Grid.TryGetValue(coord.Neighbor(d), out var n) && n.Building != null && n.Building.Faction == faction)
                    return true;
            }
            return false;
        }

        static readonly SlotOfferKind[] GuaranteedOffers =
        {
            SlotOfferKind.Granary50,
            SlotOfferKind.Mystery25,
            SlotOfferKind.Barracks50,
            SlotOfferKind.Tower50,
            SlotOfferKind.Barracks100,
            SlotOfferKind.Barracks250,
        };

        SlotOfferKind RollNextOffer(ref int seq)
        {
            if (seq < GuaranteedOffers.Length) return GuaranteedOffers[seq++];
            double roll = _rng.NextDouble();
            return roll < 0.24 ? SlotOfferKind.Mystery25
                 : roll < 0.42 ? SlotOfferKind.Granary50
                 : roll < 0.54 ? SlotOfferKind.Tower50
                 : roll < 0.74 ? SlotOfferKind.Barracks50
                 : roll < 0.90 ? SlotOfferKind.Barracks100
                 : SlotOfferKind.Barracks250;
        }

        public void RecomputeWallsAndFrontiers()
        {
            // 1. 自动合围城墙
            Walls.Clear();
            foreach (var b in Buildings)
            {
                if (!IsBuildingWalled(b)) continue;
                for (int d = 0; d < 6; d++)
                {
                    var nbCoord = b.Coord.Neighbor(d);
                    bool sameCluster = Grid.TryGetValue(nbCoord, out var nb)
                                    && nb.Building != null
                                    && nb.Building.Faction == b.Faction;
                    if (!sameCluster)
                        Walls.Add(new WallEdge { Cell = b.Coord, Dir = d, Faction = b.Faction });
                }
            }

            // 2. 双向公平前沿盲盒槽位（玩家侧 + 敌方侧完全对称刷出 6 档）
            foreach (var cell in Grid.Values)
            {
                if (cell.Kind != TileKind.Land || cell.Building != null)
                {
                    cell.PlayerOffer = SlotOfferKind.None;
                    cell.EnemyOffer = SlotOfferKind.None;
                    continue;
                }

                if (cell.Owner == Faction.Player && HasAdjacentBuilding(cell.Coord, Faction.Player))
                {
                    if (cell.PlayerOffer == SlotOfferKind.None)
                        cell.PlayerOffer = RollNextOffer(ref _offerSeqPlayer);
                    cell.EnemyOffer = SlotOfferKind.None;
                }
                else if (cell.Owner == Faction.Enemy && HasAdjacentBuilding(cell.Coord, Faction.Enemy))
                {
                    if (cell.EnemyOffer == SlotOfferKind.None)
                        cell.EnemyOffer = RollNextOffer(ref _offerSeqEnemy);
                    cell.PlayerOffer = SlotOfferKind.None;
                }
                else
                {
                    cell.PlayerOffer = SlotOfferKind.None;
                    cell.EnemyOffer = SlotOfferKind.None;
                }
            }

            // 3. 扫描玩家可 2 合 1（1★→2★ 与 2★→3★ 全品质支持免费合营升星）的相邻同卡兵营对
            MergePairs.Clear();
            var used = new HashSet<int>();
            for (int i = 0; i < Buildings.Count; i++)
            {
                var a = Buildings[i];
                if (a.Faction != Faction.Player || a.Kind != BuildingKind.Barracks || a.StarLevel > 2 || used.Contains(a.Id))
                    continue;
                for (int d = 0; d < 6; d++)
                {
                    if (!Grid.TryGetValue(a.Coord.Neighbor(d), out var nb) || nb.Building == null) continue;
                    var b = nb.Building;
                    if (b.Id == a.Id || used.Contains(b.Id)) continue;
                    bool sameCard = (a.CardId >= 0 && b.CardId >= 0) ? (a.CardId == b.CardId) : (a.SpawnUnit == b.SpawnUnit);
                    if (b.Faction == Faction.Player && b.Kind == BuildingKind.Barracks && b.StarLevel == a.StarLevel && sameCard)
                    {
                        var prim = a.Coord.R >= b.Coord.R ? a.Coord : b.Coord;
                        var sec = a.Coord.R >= b.Coord.R ? b.Coord : a.Coord;
                        MergePairs.Add(new MergePair
                        {
                            Primary = prim,
                            Secondary = sec,
                            UnitKind = a.SpawnUnit,
                            CardId = a.CardId,
                            NextStarLevel = a.StarLevel + 1
                        });
                        used.Add(a.Id);
                        used.Add(b.Id);
                        break;
                    }
                }
            }

            Events.Add(new SimEvent { Kind = SimEventKind.WallRebuilt });
        }

        void RecountTerritory()
        {
            int pt = 0, et = 0, pb = 0, eb = 0, pg = 0, eg = 0;
            foreach (var c in Grid.Values)
            {
                if (c.Kind != TileKind.Land) continue;
                if (c.Owner == Faction.Player) pt++;
                else if (c.Owner == Faction.Enemy) et++;
            }
            float pGranaryEquiv = 0f, eGranaryEquiv = 0f;
            foreach (var b in Buildings)
            {
                if (b.Faction == Faction.Player)
                {
                    pb++;
                    if (b.Kind == BuildingKind.Granary)
                    {
                        pg++;
                        pGranaryEquiv += b.StarLevel >= 3 ? 2.35f : (b.StarLevel >= 2 ? 1.60f : 1.0f);
                    }
                }
                else if (b.Faction == Faction.Enemy)
                {
                    eb++;
                    if (b.Kind == BuildingKind.Granary)
                    {
                        eg++;
                        eGranaryEquiv += b.StarLevel >= 3 ? 2.35f : (b.StarLevel >= 2 ? 1.60f : 1.0f);
                    }
                }
            }
            PlayerTileCount = pt;
            EnemyTileCount = et;
            PlayerBuildingCount = pb;
            EnemyBuildingCount = eb;
            PlayerGranaryCount = pg;
            EnemyGranaryCount = eg;

            float feverMult = IsFeverClimax ? 1.40f : 1.0f;
            float pGranaryRate = (GameDefs.GranaryBasePayout + Progress.GetGranaryBonusPayout()) / GameDefs.GranaryCycleSec;
            float eGranaryRate = GameDefs.GranaryBasePayout / GameDefs.GranaryCycleSec;
            PlayerGoldPerSec = (GameDefs.BasePassiveGoldPerSec + pGranaryEquiv * pGranaryRate) * feverMult;
            EnemyGoldPerSec = (GameDefs.BasePassiveGoldPerSec + eGranaryEquiv * eGranaryRate) * feverMult;
        }

        public void ResolveByScoreNow()
        {
            if (IsFinished) return;
            RecountTerritory();
            bool pWin = PlayerTileCount >= EnemyTileCount;
            string winText = PlayerTileCount == EnemyTileCount
                ? $"势均力敌，我军以兵力占优险胜 ({PlayerTileCount} : {EnemyTileCount})！"
                : $"决战结束，我方以 {PlayerTileCount} : {EnemyTileCount} 占城大捷！";
            FinishMatch(pWin ? Faction.Player : Faction.Enemy, false,
                pWin ? winText
                     : $"决战结束，【{Opponent.nickName}】以 {EnemyTileCount} : {PlayerTileCount} 暂占上风！");
        }

        void CheckVictory()
        {
            if (IsFinished) return;
            if (EnemyBuildingCount == 0)
                FinishMatch(Faction.Player, true, $"破城绝杀！攻破【{Opponent.nickName}】全城大捷！");
            else if (PlayerBuildingCount == 0)
                FinishMatch(Faction.Enemy, true, $"城池失守于【{Opponent.nickName}】，整军再战！");
            else if (RemainingTime <= 0f)
            {
                bool pWin = PlayerTileCount >= EnemyTileCount;
                string winText = PlayerTileCount == EnemyTileCount
                    ? $"势均力敌，我军以兵力占优险胜 ({PlayerTileCount} : {EnemyTileCount})！"
                    : $"决战结束，我方以 {PlayerTileCount} : {EnemyTileCount} 占城险胜！";
                FinishMatch(pWin ? Faction.Player : Faction.Enemy, false,
                    pWin ? winText
                         : $"决战结束，【{Opponent.nickName}】以 {EnemyTileCount} : {PlayerTileCount} 暂占上风！");
            }
        }

        void FinishMatch(Faction winner, bool collapse, string reason)
        {
            IsFinished = true;
            Winner = winner;
            WonByBaseCollapse = collapse;
            EndReason = reason;

            Progress.MatchesPlayed++;
            if (winner == Faction.Player)
            {
                Progress.MatchesWon++;
                Progress.Trophies += 28;
                Progress.Wood += Stage.RewardWood + WoodEarnedInMatch;
                Progress.Coins += Stage.RewardCoins;
                ChestAwardedInMatch = Progress.AwardVictoryChest(Stage.Index);
            }
            else
            {
                Progress.Trophies = Math.Max(0, Progress.Trophies - (Progress.Trophies <= 860 ? 6 : 16));
                Progress.Wood += Math.Max(30, WoodEarnedInMatch);
                Progress.Coins += 60;
            }

            Events.Add(new SimEvent { Kind = SimEventKind.MatchEnded, Faction = winner, Label = reason });
        }
    }
}
