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
        public int StarLevel = 1; // 1 = 普通, 2 = 2合1 黄金精锐营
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
        public string Label;
    }

    /// <summary>
    /// 《三国占城令》v0.2.0 确定性联机 PvP 六边形占城微 RTS 仿真内核：
    /// - 1:1 复刻《占城大师》视频实测金币成长曲线（1.5/s 被动 + 2.4/s 每粮仓，75金 + 1营1仓公平对称开局）
    /// - 1:1 复刻官方 6 档盲盒概率表（?25 / 粮仓50 / 塔50 / 兵营50·100·250）
    /// - 完整支持双人实时联网指令同步（镜像坐标 -q,-r）、云端玩家获胜 Ghost 回放与中等难度公平天梯指挥官。
    /// </summary>
    public sealed class BattleSim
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
        public bool IsFeverClimax { get; private set; }
        public UnitKind MvpUnitKind { get; private set; } = UnitKind.ShuSpear;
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
        int _playerMysteryEmptyStreak;
        readonly float _effectiveEnemyStatMult;
        readonly bool _isNewbieFriendlyMatch;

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
            Progress.EnsureInitialized();
            IsLivePeerPvp = isLivePeerPvp;
            _isNewbieFriendlyMatch = !isLivePeerPvp && Stage.Index == 0 && Progress.MatchesPlayed < 2;
            _effectiveEnemyStatMult = _isNewbieFriendlyMatch ? 0.85f : Stage.EnemyStatMult;
            Opponent = opponent ?? new PvpOpponentInfo
            {
                uid = "ladder_caoren",
                nickName = "征南曹仁",
                trophies = Math.Max(920, Progress.Trophies + 15),
                rankName = GameDefs.RankNameFor(Math.Max(920, Progress.Trophies + 15)),
                power = Progress.Power + 40,
                isLivePeer = isLivePeerPvp,
            };

            if (ghostActions != null && ghostActions.Count > 0)
            {
                _ghostQueue.AddRange(ghostActions);
                _ghostQueue.Sort((a, b) => a.tick.CompareTo(b.tick));
            }

            _rng = new Random(seed + Stage.Index * 7919);

            RemainingTime = Stage.MatchDurationSec;
            // 公平对称 100 金开局（开局即可立刻连造 2 座建筑，绝不干等 10 秒！复仇加速 +60 金与满怒）
            PlayerGold = Stage.StartGold + Progress.TerritoryGoldBonus + (revengeBoost ? 60 : 0);
            EnemyGold = Stage.StartGold;
            UltimateCharge = revengeBoost ? 100f : 15f;
            EnemyUltimateCharge = 10f;
            // 给真人玩家充裕的先手开局节奏（新手局 10.5s / 常规局 8.6s 后 AI 才落第一子，彻底告别第 5 秒被 AI 抢先滚雪球！）
            _enemyAiTimer = _isNewbieFriendlyMatch ? 10.5f : 8.6f;
            _enemySpawnPaceGuard = 0f;
            _enemyUltTelegraph = 0f;

            BuildMap(Stage.MapVariant);
            PlaceStartingBases();
            RecomputeWallsAndFrontiers();
            RecountTerritory();
        }

        public static HexCoord MirrorCoord(HexCoord c) => new HexCoord(-c.Q, -c.R);

        void BuildMap(int variant)
        {
            // v0.6.0 零裁切 6.5×13 满屏精致大陆（85 格）：
            // |xCenter| <= 3.05f -> 最外格边缘 |wx| <= 6.062 < 镜宽 6.42，在 9:16 ~ 21:9 任意手机上 100% 完整显示所有 ?25 问号与边格，绝不截半屏！
            Grid.Clear();
            _bridges.Clear();

            for (int r = -6; r <= 6; r++)
            {
                for (int q = -8; q <= 8; q++)
                {
                    float xCenter = q + r * 0.5f;
                    if (Math.Abs(xCenter) > 3.05f) continue;

                    var coord = new HexCoord(q, r);
                    TileKind kind = TileKind.Land;
                    Faction owner = r < 0 ? Faction.Player : (r > 0 ? Faction.Enemy : Faction.None);

                    if (variant == 0)
                    {
                        // 竞技场一·中原逐鹿：全 85 格无缝满屏平川，零裁切！
                    }
                    else if (variant == 1)
                    {
                        // 竞技场二·长坂双丘：左右外沿 1 格险崖水景（83 格），中路超宽正面会战！
                        if (r == 0 && Math.Abs(xCenter) >= 2.95f)
                        {
                            kind = TileKind.Water;
                            owner = Faction.None;
                        }
                    }
                    else
                    {
                        // 竞技场三·赤壁浅滩：东侧外沿碧水江湾（82 格），中左阔土对决！
                        if (Math.Abs(r) <= 1 && xCenter >= 2.45f)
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

            var pStartBar = SpawnBuildingInternal(pBarracks, Faction.Player, BuildingKind.Barracks, UnitKind.ShuSpear, 1, false);
            pStartBar.MaxHp = 7000f * Progress.TerritoryHpMultiplier;
            pStartBar.Hp = pStartBar.MaxHp;
            if (Grid.ContainsKey(pGranary))
                SpawnBuildingInternal(pGranary, Faction.Player, BuildingKind.Granary, UnitKind.ShuSpear, 1, false);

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

            // 2. 前·中·后期三段节奏拐点：
            //    - 2:00 军师急报（三选一锦囊）
            //    - 1:25 传奇名将降临（对标 Hex Warriors LEGENDARY CARDS ARRIVE! 非阻塞横幅 + 神营传奇暴率翻倍）
            //    - 1:00 最后一分钟「决战狂潮」（双边军饷+40% / 出兵+30%）+ 第二轮军师急报
            if (_stratagemWavesTriggered == 0 && RemainingTime <= 120f)
            {
                _stratagemWavesTriggered = 1;
                TriggerStratagemChoice();
                if (!IsLivePeerPvp) return;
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
            if (_stratagemWavesTriggered == 1 && RemainingTime <= 60f)
            {
                _stratagemWavesTriggered = 2;
                TriggerStratagemChoice();
                if (!IsLivePeerPvp) return;
            }

            // 3. 地块闪光衰减
            foreach (var cell in Grid.Values)
            {
                if (cell.CaptureFlashTimer > 0f)
                    cell.CaptureFlashTimer = Math.Max(0f, cell.CaptureFlashTimer - dt * 1.4f);
            }

            // 4. 建筑运行（粮仓 5s +12 金滚动成长 / 兵营出兵 / 连弩塔射箭）
            StepBuildings(dt);

            // 5. 敌方指挥官（彻底修复 Ghost + AI 双大脑并发作弊 Bug！有云端 Ghost 录像时严格只回放 Ghost，录像耗尽后才切平滑 AI！）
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

            int cost = GameDefs.OfferCost(offer);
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
                    faction == Faction.Player ? UnitKind.ShuSpear : UnitKind.WeiSword, 1, true);
            }
            else if (offer == SlotOfferKind.Tower50)
            {
                SpawnBuildingInternal(coord, faction, BuildingKind.Tower,
                    faction == Faction.Player ? UnitKind.ShuArcher : UnitKind.WeiArcher, 1, true);
            }
            else if (offer == SlotOfferKind.Mystery25)
            {
                // 1:1 复刻《占城大师》官方指南概率 + 连续 2 次空盲盒第 3 次必出兵营防脸黑保底！
                double roll = _rng.NextDouble();
                bool forceHit = faction == Faction.Player && _playerMysteryEmptyStreak >= 2;
                if (!forceHit && roll < 0.70)
                {
                    if (faction == Faction.Player)
                    {
                        _playerMysteryEmptyStreak++;
                        Events.Add(new SimEvent { Kind = SimEventKind.MysteryEmpty, Faction = faction, X = wx, Z = wz, Label = "空盲盒·再试手气" });
                    }
                }
                else
                {
                    if (faction == Faction.Player) _playerMysteryEmptyStreak = 0;
                    double r2 = forceHit ? (0.70 + roll * 0.30) : roll;
                    UnitKind uk;
                    if (r2 < 0.80)      uk = faction == Faction.Player ? UnitKind.ShuSpear : UnitKind.WeiSword;
                    else if (r2 < 0.95) uk = faction == Faction.Player ? UnitKind.ShuGuanYu : UnitKind.WeiCavalry;
                    else                uk = faction == Faction.Player ? UnitKind.ShuZhaoYun : UnitKind.WeiBoss;
                    SpawnBuildingInternal(coord, faction, BuildingKind.Barracks, uk, 1, true);
                }
            }
            else
            {
                UnitKind uk = RollBarracksUnit(offer, faction, coord);
                SpawnBuildingInternal(coord, faction, BuildingKind.Barracks, uk, 1, true);
            }

            if (faction == Faction.Player)
            {
                BuiltCountInMatch++;
                Progress.AddQuestProgress(1, 1);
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
            if (b1.StarLevel != 1 || b2.StarLevel != 1 || b1.SpawnUnit != b2.SpawnUnit) return false;

            Buildings.Remove(b2);
            c2.Building = null;

            b1.StarLevel = 2;
            b1.MaxHp *= 1.85f;
            b1.Hp = b1.MaxHp;
            b1.ActionInterval *= 0.82f;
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
                Progress.AddQuestProgress(2, 1);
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
            Events.Add(new SimEvent
            {
                Kind = SimEventKind.Merged2Star,
                Faction = faction,
                X = px, Z = pz,
                TargetX = sx, TargetZ = sz,
                Rarity = Rarity.Legendary,
                UnitKind = b1.SpawnUnit,
                BuildingKind = BuildingKind.Barracks,
                StarLevel = 2,
                Label = $"2★ {GameDefs.Units[b1.SpawnUnit].Name}营!"
            });

            RecomputeWallsAndFrontiers();
            RecountTerritory();
            return true;
        }

        public bool TryCastUltimate()
        {
            if (IsFinished || (IsPausedForStratagem && !IsLivePeerPvp) || !UltimateReady) return false;
            UltimateCharge = 0f;
            RecordLocalAction("ultimate");

            var relic = Progress.ActiveRelicId;
            int relicLv = Progress.GetRelicLevel((int)relic);
            float lvBoost = 1f + (relicLv - 1) * 0.08f;
            string castLabel = "赤壁火船·烈焰焚江!";
            int flipTarget = 3;

            if (relic == RelicId.QingNangWood)
            {
                castLabel = "青囊回春·全军焕生+倍兵!";
                flipTarget = 2;
                DoubleSpawnTimer = Math.Max(DoubleSpawnTimer, 10f);
                for (int i = 0; i < Units.Count; i++)
                    if (Units[i].Faction == Faction.Player)
                        Units[i].Hp = Math.Min(Units[i].MaxHp, Units[i].Hp + Units[i].MaxHp * 0.55f);
                foreach (var b in Buildings)
                    if (b.Faction == Faction.Player)
                        b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * 0.55f);
            }
            else if (relic == RelicId.EightTrigrams)
            {
                castLabel = "诸葛八卦阵·神雷天降+武圣援军!";
                flipTarget = 2;
                for (int i = Units.Count - 1; i >= 0; i--)
                {
                    var u = Units[i];
                    if (u.Faction != Faction.Enemy) continue;
                    u.Hp -= Math.Max(110f * lvBoost, u.MaxHp * 0.45f);
                    u.HitFlash = 1f;
                    if (u.Hp <= 0f)
                    {
                        EmitUnitDeath(u, 0f, 0.9f);
                        Units.RemoveAt(i);
                        PlayerUnitsKilled++;
                        WoodEarnedInMatch += 4;
                    }
                }
                HexCoord dropSpot = FindBestFrontlineEmptyHex(Faction.Player);
                if (Grid.ContainsKey(dropSpot) && Grid[dropSpot].Building == null)
                {
                    var gb = SpawnBuildingInternal(dropSpot, Faction.Player, BuildingKind.Barracks, UnitKind.ShuGuanYu, 1, true);
                    SpawnUnitFromBuilding(gb);
                }
            }
            else
            {
                float dmg = 185f * lvBoost * Progress.TerritoryAtkMultiplier * PlayerDmgBuff;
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
            }
            CleanupDeadBuildings();

            int flipped = 0;
            foreach (var cell in Grid.Values)
            {
                if (flipped >= flipTarget) break;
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
                Label = castLabel
            });
            RecomputeWallsAndFrontiers();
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
            float dmg = 115f * _effectiveEnemyStatMult * EnemyDmgBuff;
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
                    b.Hp -= dmg * 0.34f;
                    b.HitFlash = 1f;
                }
            }
            CleanupDeadBuildings();
            int flipped = 0;
            foreach (var cell in Grid.Values)
            {
                if (flipped >= 2) break;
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

            // v0.8.0 彻底清零一切 AI 凭空领免费金币的隐形作弊！
            // AI 严禁在 2:00 凭空多拿 +75 金币导致突然连造建筑；仅在 1:00 决战期小幅修城稳住观赏性。
            if (!IsLivePeerPvp && _ghostQueue.Count == 0 && _stratagemWavesTriggered == 2)
            {
                foreach (var b in Buildings)
                    if (b.Faction == Faction.Enemy)
                        b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * 0.16f);
                Events.Add(new SimEvent { Kind = SimEventKind.StratagemApplied, Faction = Faction.Enemy, Label = $"{Opponent.nickName} 启用锦囊：固守修城" });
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

        BuildingState SpawnBuildingInternal(HexCoord coord, Faction faction, BuildingKind kind, UnitKind unitKind, int star, bool emitEvent)
        {
            var cell = Grid[coord];
            var udef = GameDefs.Units[unitKind];
            float cardHpMult = faction == Faction.Player
                ? (kind == BuildingKind.Tower ? Progress.GetTowerLevelMult()
                  : kind == BuildingKind.Granary ? (1f + (Progress.GetCardLevel(4) - 1) * 0.05f)
                  : Progress.GetUnitLevelMult(unitKind))
                : 1f;
            float hpMult = (faction == Faction.Player ? Progress.TerritoryHpMultiplier : _effectiveEnemyStatMult) * cardHpMult;
            float baseHp = kind == BuildingKind.Citadel ? 7000f
                         : kind == BuildingKind.Granary ? 2100f
                         : kind == BuildingKind.Tower ? 2040f
                         : udef.BuildingHp;

            float interval = kind == BuildingKind.Granary ? GameDefs.GranaryCycleSec
                           : kind == BuildingKind.Tower ? 1.55f
                           : udef.SpawnInterval;

            var b = new BuildingState
            {
                Id = _nextId++,
                Coord = coord,
                Faction = faction,
                Kind = kind,
                SpawnUnit = unitKind,
                StarLevel = star,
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

            if (faction == Faction.Player && kind == BuildingKind.Barracks)
            {
                if ((int)udef.Rarity >= (int)GameDefs.Units[MvpUnitKind].Rarity)
                    MvpUnitKind = unitKind;
            }

            if (emitEvent)
            {
                coord.ToWorldXZ(out float wx, out float wz);
                string rarPrefix = udef.Rarity == Rarity.Legendary ? "★★传奇·"
                                 : udef.Rarity == Rarity.Epic      ? "★史诗·"
                                 : udef.Rarity == Rarity.Rare      ? "稀有·"
                                 : "普通·";
                string lbl = kind == BuildingKind.Granary ? "粮仓 +2.4/秒"
                           : kind == BuildingKind.Tower   ? "连弩塔"
                           : rarPrefix + udef.Name;
                Events.Add(new SimEvent
                {
                    Kind = SimEventKind.Built,
                    Faction = faction,
                    X = wx, Z = wz,
                    Rarity = kind == BuildingKind.Barracks ? udef.Rarity : Rarity.Common,
                    UnitKind = unitKind,
                    BuildingKind = kind,
                    StarLevel = star,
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
                    int payout = GameDefs.GranaryBasePayout + (b.Faction == Faction.Player ? Progress.GetGranaryBonusPayout() : 0);
                    if (b.Faction == Faction.Player) PlayerGold += payout;
                    else EnemyGold += payout;
                    b.Coord.ToWorldXZ(out float bx, out float bz);
                    Events.Add(new SimEvent { Kind = SimEventKind.CoinHarvested, Faction = b.Faction, X = bx, Z = bz, Value = payout });
                }
                else if (b.Kind == BuildingKind.Tower)
                {
                    b.Coord.ToWorldXZ(out float bx, out float bz);
                    UnitState target = FindNearestEnemyUnit(bx, bz, b.Faction, 3.85f);
                    if (target != null)
                    {
                        b.ActionTimer = 0f;
                        float dmg = 30f * (b.Faction == Faction.Player ? Progress.TerritoryAtkMultiplier * Progress.GetTowerLevelMult() * PlayerDmgBuff : _effectiveEnemyStatMult * EnemyDmgBuff);
                        SpawnProjectile(b.Faction, b.Faction == Faction.Player ? UnitKind.ShuArcher : UnitKind.WeiArcher, 1, bx, bz, target.X, target.Z, target.Id, 0, dmg);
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
            });
        }

        void SpawnUnitFromBuilding(BuildingState b)
        {
            var def = GameDefs.Units[b.SpawnUnit];
            b.Coord.ToWorldXZ(out float bx, out float bz);
            float starMult = b.StarLevel >= 2 ? 1.85f : 1.0f;
            float cardMult = b.Faction == Faction.Player ? Progress.GetUnitLevelMult(b.SpawnUnit) : 1f;
            float metaAtk = (b.Faction == Faction.Player ? Progress.TerritoryAtkMultiplier * PlayerDmgBuff : _effectiveEnemyStatMult * EnemyDmgBuff) * cardMult;
            float metaHp = (b.Faction == Faction.Player ? Progress.TerritoryHpMultiplier : _effectiveEnemyStatMult) * cardMult;
            float jx = (float)(_rng.NextDouble() - 0.5) * 0.42f;
            float jz = (b.Faction == Faction.Player ? 0.36f : -0.36f);

            Units.Add(new UnitState
            {
                Id = _nextId++,
                Faction = b.Faction,
                Kind = b.SpawnUnit,
                StarLevel = b.StarLevel,
                X = bx + jx,
                Z = bz + jz,
                FacingX = b.Faction == Faction.Player ? 0.25f : -0.25f,
                FacingZ = b.Faction == Faction.Player ? 1f : -1f,
                MaxHp = def.MaxHp * starMult * metaHp,
                Hp = def.MaxHp * starMult * metaHp,
                Attack = def.Attack * starMult * metaAtk,
                AttackCd = def.AttackCooldown,
                AttackTimer = 0f,
                Range = def.AttackRange,
                MoveSpeed = def.MoveSpeed,
                IsRanged = def.IsRanged,
                WalkPhase = (float)(_rng.NextDouble() * 4.0),
                IsMoving = true,
            });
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
            // v0.8.0 真实人类决策节奏（新手保护局更柔和，彻底消除 AI 机器式秒冲 3 粮仓碾压玩家建造速度！）
            float baseInt = _isNewbieFriendlyMatch ? 6.4f : Stage.EnemyDecisionInterval;
            _enemyAiTimer = ElapsedTime < 65f ? baseInt
                          : (ElapsedTime < 125f ? baseInt * 0.86f : baseInt * 0.78f);

            // 1. 优先检查敌方满怒反击大招（新手前两局更克制，仅我方大举压境时反击）
            if (EnemyUltimateCharge >= 100f)
            {
                int invading = 0;
                for (int i = 0; i < Units.Count; i++)
                    if (Units[i].Faction == Faction.Player && Units[i].Z > 0.2f) invading++;
                if (invading >= (_isNewbieFriendlyMatch ? 4 : 3))
                {
                    TryCastEnemyUltimate();
                    return;
                }
            }

            // 2. 主动执行相邻同营 2合1 升星（新手局留给玩家体验，常规/高阶局自然触发）
            if (!_isNewbieFriendlyMatch)
            {
                for (int i = 0; i < Buildings.Count; i++)
                {
                    var a = Buildings[i];
                    if (a.Faction != Faction.Enemy || a.Kind != BuildingKind.Barracks || a.StarLevel != 1) continue;
                    for (int d = 0; d < 6; d++)
                    {
                        if (!Grid.TryGetValue(a.Coord.Neighbor(d), out var nb) || nb.Building == null) continue;
                        var b = nb.Building;
                        if (b.Id != a.Id && b.Faction == Faction.Enemy && b.Kind == BuildingKind.Barracks && b.StarLevel == 1 && b.SpawnUnit == a.SpawnUnit)
                        {
                            if (TryMergeBarracksInternal(a.Coord, b.Coord, Faction.Enemy, false))
                                return;
                        }
                    }
                }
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

            // v0.8.0 公平自适应经济上限：AI 粮仓数严禁大幅超过玩家（至多比玩家多 1 座，且受阶段上限约束），
            // 且前 22 秒像真实玩家一样先出 1 座兵营/盲盒，绝不第 5 秒无脑偷冲 3 粮仓！
            int stageMineCap = _isNewbieFriendlyMatch ? 2 : (Stage.Index == 0 ? 3 : 4);
            int targetMines = Math.Min(stageMineCap, Math.Max(1, PlayerGranaryCount + (Stage.Index >= 1 ? 1 : 0)));
            bool underPressure = PlayerTileCount > EnemyTileCount + 4;

            HexCell chosen = null;

            // (a) 竞技场一 22 秒后且兵营 >= 2 才补粮仓（绝不偷经济碾压新手）；竞技场二/三逐级解锁更成熟运营节奏
            float granaryUnlockSec = Stage.Index == 0 ? 22f : (Stage.Index == 1 ? 14f : 8f);
            if (ElapsedTime >= granaryUnlockSec && (Stage.Index >= 2 || barracks >= 2) && mines < targetMines && !underPressure)
            {
                HexCell bestMine = null;
                foreach (var c in offers)
                    if (c.EnemyOffer == SlotOfferKind.Granary50 && (bestMine == null || c.Coord.R > bestMine.Coord.R))
                        bestMine = c;
                if (bestMine != null && EnemyGold >= 50f)
                {
                    TryBuildAtInternal(bestMine.Coord, Faction.Enemy, false);
                    return;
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
                    tu.Hp -= dmg;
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
                    tb.Hp -= dmg;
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
                        // 合围城墙 32% 减伤（凸显连城防守价值，延长阵地拉锯爽感）
                        float dmg = u.Attack * (IsBuildingWalled(enemyBld) ? 0.68f : 1.0f);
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

                // 自动跨桥寻路推进（步态周期严格绑定真实地面位移，彻底消除滑步！）
                ComputeWaypoint(u, out float tx, out float tz);
                float dx = tx - u.X;
                float dz = tz - u.Z;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                if (dist > 0.05f)
                {
                    float oldX = u.X, oldZ = u.Z;
                    float step = u.MoveSpeed * dt;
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

            // 3. 扫描玩家可 2 合 1 的相邻同兵种 1★ 兵营对
            MergePairs.Clear();
            var used = new HashSet<int>();
            for (int i = 0; i < Buildings.Count; i++)
            {
                var a = Buildings[i];
                if (a.Faction != Faction.Player || a.Kind != BuildingKind.Barracks || a.StarLevel != 1 || used.Contains(a.Id))
                    continue;
                for (int d = 0; d < 6; d++)
                {
                    if (!Grid.TryGetValue(a.Coord.Neighbor(d), out var nb) || nb.Building == null) continue;
                    var b = nb.Building;
                    if (b.Id == a.Id || used.Contains(b.Id)) continue;
                    if (b.Faction == Faction.Player && b.Kind == BuildingKind.Barracks && b.StarLevel == 1 && b.SpawnUnit == a.SpawnUnit)
                    {
                        var prim = a.Coord.R >= b.Coord.R ? a.Coord : b.Coord;
                        var sec = a.Coord.R >= b.Coord.R ? b.Coord : a.Coord;
                        MergePairs.Add(new MergePair { Primary = prim, Secondary = sec, UnitKind = a.SpawnUnit });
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
            foreach (var b in Buildings)
            {
                if (b.Faction == Faction.Player)
                {
                    pb++;
                    if (b.Kind == BuildingKind.Granary) pg++;
                }
                else if (b.Faction == Faction.Enemy)
                {
                    eb++;
                    if (b.Kind == BuildingKind.Granary) eg++;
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
            PlayerGoldPerSec = (GameDefs.BasePassiveGoldPerSec + pg * pGranaryRate) * feverMult;
            EnemyGoldPerSec = (GameDefs.BasePassiveGoldPerSec + eg * eGranaryRate) * feverMult;
        }

        public void ResolveByScoreNow()
        {
            if (IsFinished) return;
            RecountTerritory();
            bool pWin = PlayerTileCount >= EnemyTileCount;
            FinishMatch(pWin ? Faction.Player : Faction.Enemy, false,
                pWin ? $"决战结束，我方以 {PlayerTileCount} : {EnemyTileCount} 占城大捷！"
                     : $"决战结束，【{Opponent.nickName}】以 {EnemyTileCount} : {PlayerTileCount} 暂占上风！");
        }

        void CheckVictory()
        {
            if (IsFinished) return;
            if (EnemyBuildingCount == 0)
                FinishMatch(Faction.Player, true, $"攻破【{Opponent.nickName}】全城，大获全胜！");
            else if (PlayerBuildingCount == 0)
                FinishMatch(Faction.Enemy, true, $"城池失守于【{Opponent.nickName}】，整军再战！");
            else if (RemainingTime <= 0f)
            {
                bool pWin = PlayerTileCount >= EnemyTileCount;
                FinishMatch(pWin ? Faction.Player : Faction.Enemy, false,
                    pWin ? $"决战结束，我方以 {PlayerTileCount} : {EnemyTileCount} 占城险胜！"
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
            Progress.AddQuestProgress(0, 1);
            Progress.IdleTerritoryClaimableWood += 18 + Progress.TerritoryTilesUnlocked * 3;
            Progress.IdleTerritoryClaimableCoins += 35 + Progress.TerritoryTilesUnlocked * 6;
            if (winner == Faction.Player)
            {
                Progress.MatchesWon++;
                Progress.Trophies += 28;
                Progress.Wood += Stage.RewardWood + WoodEarnedInMatch;
                Progress.Coins += Stage.RewardCoins;
                Progress.Runes += 18 + Stage.Index * 6;
                Progress.JadeGems += 12;
                ChestAwardedInMatch = Progress.AwardVictoryChest(Stage.Index);
            }
            else
            {
                Progress.Trophies = Math.Max(0, Progress.Trophies - (Progress.Trophies <= 860 ? 6 : 16));
                Progress.Wood += Math.Max(40, WoodEarnedInMatch);
                Progress.Coins += 85;
                Progress.Runes += 8;
            }

            Events.Add(new SimEvent { Kind = SimEventKind.MatchEnded, Faction = winner, Label = reason });
        }
    }
}
