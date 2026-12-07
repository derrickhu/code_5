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
        public float AttackAnim;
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
        public string Label;
    }

    /// <summary>
    /// 《三国占城令》纯 C# 确定性六边形占城微 RTS 仿真内核：
    /// 85% 原味复刻《占城大师》（6档盲盒拓荒、自动合围城墙、踩格翻色、主公大招、全城崩塌KO）
    /// + 15% 三大微创新（2:00/1:00军师3选1锦囊、相邻同兵营2合1升星腾格、九州战役+公平体验）。
    /// </summary>
    public sealed class BattleSim
    {
        public readonly StageDef Stage;
        public readonly PlayerProgress Progress;
        public readonly Dictionary<HexCoord, HexCell> Grid = new Dictionary<HexCoord, HexCell>();
        public readonly List<BuildingState> Buildings = new List<BuildingState>();
        public readonly List<UnitState> Units = new List<UnitState>();
        public readonly List<WallEdge> Walls = new List<WallEdge>();
        public readonly List<MergePair> MergePairs = new List<MergePair>();
        public readonly List<SimEvent> Events = new List<SimEvent>();

        public float RemainingTime { get; private set; }
        public float ElapsedTime { get; private set; }
        public float PlayerGold { get; private set; }
        public float EnemyGold { get; private set; }
        public float UltimateCharge { get; private set; } // 0..100
        public bool UltimateReady => UltimateCharge >= 100f;
        public float DoubleSpawnTimer { get; private set; }
        public float PlayerDmgBuff { get; private set; } = 1f;

        public int PlayerTileCount { get; private set; }
        public int EnemyTileCount { get; private set; }
        public int PlayerBuildingCount { get; private set; }
        public int EnemyBuildingCount { get; private set; }
        public int PlayerUnitsKilled { get; private set; }
        public int WoodEarnedInMatch { get; private set; }
        public int MergeCountInMatch { get; private set; }
        public int BuiltCountInMatch { get; private set; }
        public int ShuSynergyCount { get; private set; }
        public int RangedSynergyCount { get; private set; }
        public bool IsPausedForStratagem { get; private set; }
        public readonly List<StratagemDef> PendingStratagems = new List<StratagemDef>(3);

        public bool IsFinished { get; private set; }
        public Faction Winner { get; private set; }
        public bool WonByBaseCollapse { get; private set; }
        public string EndReason { get; private set; } = "";

        readonly Random _rng;
        readonly List<HexCoord> _bridges = new List<HexCoord>();
        int _nextId = 1;
        float _passiveGoldAccum;
        float _enemyAiTimer;
        int _stratagemWavesTriggered;
        int _offerSeq;

        public BattleSim(StageDef stage, PlayerProgress progress = null, int seed = 20261207, bool revengeBoost = false)
        {
            Stage = stage ?? GameDefs.Stages[0];
            Progress = progress ?? new PlayerProgress();
            _rng = new Random(seed + Stage.Index * 7919);

            RemainingTime = Stage.MatchDurationSec;
            PlayerGold = Stage.StartGold + Progress.TerritoryGoldBonus + (revengeBoost ? 100 : 0);
            EnemyGold = Stage.StartGold * 0.85f;
            UltimateCharge = revengeBoost ? 100f : 18f;
            _enemyAiTimer = 5.5f;

            BuildMap(Stage.MapVariant);
            PlaceStartingBases();
            RecomputeWallsAndFrontiers();
            RecountTerritory();
        }

        void BuildMap(int variant)
        {
            Grid.Clear();
            _bridges.Clear();

            // 精致的 9:16 竖屏对称六边形沙盘（r = -5 .. +5，居中对齐视觉黄金区）
            for (int r = -5; r <= 5; r++)
            {
                int qMin, qMax;
                int absR = Math.Abs(r);
                if (absR == 5) { qMin = -1; qMax = 2; }
                else if (absR == 4) { qMin = -2; qMax = 3; }
                else { qMin = -3; qMax = 3; }

                for (int q = qMin; q <= qMax; q++)
                {
                    // 让 x 轴尽量左右对称（因为 pointy-top x 依赖 q + r*0.5）
                    float xCenter = q + r * 0.5f;
                    if (Math.Abs(xCenter) > 2.85f) continue;

                    var coord = new HexCoord(q, r);
                    TileKind kind = TileKind.Land;
                    Faction owner = r < 0 ? Faction.Player : (r > 0 ? Faction.Enemy : Faction.None);

                    // 中央河道与过江石桥地形设计（对应三章特色地貌）
                    if (r == 0)
                    {
                        bool isBridge = false;
                        if (variant == 0)
                        {
                            // 赤壁双桥（1:1 对齐 style_A_battle.png 双石桥 + 中央青瓷江水！）
                            isBridge = (q == -2 || q == 2);
                        }
                        else if (variant == 1)
                        {
                            // 虎牢单关（中路唯一重兵石桥，两侧绝险江水）
                            isBridge = (q == 0);
                        }
                        else
                        {
                            // 官渡三路（左/中/右三桥全线对攻）
                            isBridge = (q == -2 || q == 0 || q == 2);
                        }

                        if (isBridge)
                        {
                            kind = TileKind.Bridge;
                            owner = Faction.None;
                            _bridges.Add(coord);
                        }
                        else
                        {
                            kind = TileKind.Water;
                            owner = Faction.None;
                        }
                    }
                    else if (variant == 0 && r == 1 && (q == -1 || q == 0))
                    {
                        // 河湾微缩江岔，让水面更有层次感
                        kind = TileKind.Water;
                        owner = Faction.None;
                    }
                    else if (variant == 1 && Math.Abs(r) == 1 && Math.Abs(xCenter) > 1.85f)
                    {
                        kind = TileKind.Water;
                        owner = Faction.None;
                    }

                    if (kind != TileKind.Water)
                        Grid[coord] = new HexCell(coord, kind, owner);
                }
            }
        }

        void PlaceStartingBases()
        {
            // 玩家南岸起始 4 座联动微型古建群（1 粮仓 + 2 相邻蜀汉枪兵营 + 1 守桥连弩塔），
            // 开局即呈现 style_A_battle.png 标志性迷你长城合围 + 暖金灯笼 + 立即体验「合营 2★」！
            var pCenter = PickNearestLand(0f, -5.8f, Faction.Player);
            var pLeft = pCenter.Neighbor(3);  // W
            var pRight = pCenter.Neighbor(0); // E
            var pFront = pCenter.Neighbor(1); // NE (面朝双桥守卫)
            if (!Grid.ContainsKey(pLeft)) pLeft = pCenter.Neighbor(2);
            if (!Grid.ContainsKey(pRight)) pRight = pCenter.Neighbor(1);
            if (!Grid.ContainsKey(pFront) || pFront == pLeft || pFront == pRight) pFront = pCenter.Neighbor(2);

            SpawnBuildingInternal(pCenter, Faction.Player, BuildingKind.Barracks, UnitKind.ShuSpear, 1, false);
            if (Grid.ContainsKey(pLeft))
                SpawnBuildingInternal(pLeft, Faction.Player, BuildingKind.Granary, UnitKind.ShuSpear, 1, false);
            if (Grid.ContainsKey(pRight))
                SpawnBuildingInternal(pRight, Faction.Player, BuildingKind.Barracks, UnitKind.ShuSpear, 1, false);
            if (Grid.ContainsKey(pFront) && Grid[pFront].Building == null)
                SpawnBuildingInternal(pFront, Faction.Player, BuildingKind.Tower, UnitKind.ShuArcher, 1, false);

            // 敌方北岸起始朱砂主城 + 1 敌金矿 + 1 敌兵营 + 1 守桥箭塔（对称拉锯，确保双桥激战自然推进到 2:00 军师急报！）
            var eCenter = PickNearestLand(0f, 5.8f, Faction.Enemy);
            var eLeft = eCenter.Neighbor(3);
            var eRight = eCenter.Neighbor(0);
            var eFront = eCenter.Neighbor(4); // SW (面朝双桥守卫)
            if (!Grid.ContainsKey(eLeft)) eLeft = eCenter.Neighbor(4);
            if (!Grid.ContainsKey(eRight)) eRight = eCenter.Neighbor(5);
            if (!Grid.ContainsKey(eFront) || eFront == eLeft || eFront == eRight) eFront = eCenter.Neighbor(5);

            SpawnBuildingInternal(eCenter, Faction.Enemy, BuildingKind.Citadel, UnitKind.WeiSword, 1, false);
            if (Grid.ContainsKey(eLeft))
                SpawnBuildingInternal(eLeft, Faction.Enemy, BuildingKind.Granary, UnitKind.WeiSword, 1, false);
            if (Grid.ContainsKey(eRight))
                SpawnBuildingInternal(eRight, Faction.Enemy, BuildingKind.Barracks, UnitKind.WeiSword, 1, false);
            if (Grid.ContainsKey(eFront) && Grid[eFront].Building == null)
                SpawnBuildingInternal(eFront, Faction.Enemy, BuildingKind.Tower, UnitKind.WeiArcher, 1, false);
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
            if (IsFinished || IsPausedForStratagem || dt <= 0f) return;
            dt = Math.Min(dt, 0.1f);

            ElapsedTime += dt;
            RemainingTime = Math.Max(0f, RemainingTime - dt);

            // 1. 被动基础军饷（每秒稳定增长，避免卡死）
            _passiveGoldAccum += dt;
            if (_passiveGoldAccum >= 0.5f)
            {
                _passiveGoldAccum -= 0.5f;
                PlayerGold += 5.5f + Progress.TerritoryGoldBonus * 0.15f;
                EnemyGold += Stage.EnemyGoldPerSec * 0.5f;
            }

            if (DoubleSpawnTimer > 0f)
                DoubleSpawnTimer = Math.Max(0f, DoubleSpawnTimer - dt);

            // 2. 检查微创新①：2:00 与 1:00「军师急报」3选1锦囊触发
            if (_stratagemWavesTriggered == 0 && RemainingTime <= 120f)
            {
                _stratagemWavesTriggered = 1;
                TriggerStratagemChoice();
                return;
            }
            if (_stratagemWavesTriggered == 1 && RemainingTime <= 60f)
            {
                _stratagemWavesTriggered = 2;
                TriggerStratagemChoice();
                return;
            }

            // 3. 地块闪光衰减
            foreach (var cell in Grid.Values)
            {
                if (cell.CaptureFlashTimer > 0f)
                    cell.CaptureFlashTimer = Math.Max(0f, cell.CaptureFlashTimer - dt * 1.4f);
            }

            // 4. 建筑运行（粮仓产金 / 兵营出兵 / 连弩箭塔射箭）
            StepBuildings(dt);

            // 5. 敌方指挥官 AI 拓荒
            StepEnemyAi(dt);

            // 6. 兵团自动行军、过桥交锋与踩格翻色占领
            StepUnits(dt);

            // 7. 统计领地与胜负判定
            RecountTerritory();
            CheckVictory();
        }

        /// <summary>玩家点击己方建筑相邻的前沿六边形地块进行盲盒建造。</summary>
        public bool TryBuildAt(HexCoord coord)
        {
            if (IsFinished || IsPausedForStratagem) return false;
            if (!Grid.TryGetValue(coord, out var cell)) return false;
            if (cell.Kind != TileKind.Land || cell.Owner != Faction.Player) return false;
            if (cell.Building != null || cell.PlayerOffer == SlotOfferKind.None) return false;

            int cost = GameDefs.OfferCost(cell.PlayerOffer);
            if (PlayerGold < cost) return false;

            PlayerGold -= cost;
            SlotOfferKind offer = cell.PlayerOffer;
            cell.PlayerOffer = SlotOfferKind.None;
            coord.ToWorldXZ(out float wx, out float wz);

            if (offer == SlotOfferKind.Granary50)
            {
                SpawnBuildingInternal(coord, Faction.Player, BuildingKind.Granary, UnitKind.ShuSpear, 1, true);
            }
            else if (offer == SlotOfferKind.Tower50)
            {
                SpawnBuildingInternal(coord, Faction.Player, BuildingKind.Tower, UnitKind.ShuArcher, 1, true);
            }
            else if (offer == SlotOfferKind.Mystery25)
            {
                // 25 金盲盒：65% 空地 / 12% 普通 / 17% 史诗 / 6% 传奇（保留极高心跳爽感）
                double roll = _rng.NextDouble();
                if (roll < 0.65)
                {
                    Events.Add(new SimEvent
                    {
                        Kind = SimEventKind.MysteryEmpty,
                        Faction = Faction.Player,
                        X = wx, Z = wz,
                        Label = "空盲盒"
                    });
                    // 空盲盒返还一次立刻重刷的 50 金槽位，绝不留死格
                    cell.PlayerOffer = SlotOfferKind.Barracks50;
                    return true;
                }
                UnitKind u = roll < 0.77 ? UnitKind.ShuSpear : (roll < 0.94 ? UnitKind.ShuGuanYu : UnitKind.ShuZhaoYun);
                SpawnBuildingInternal(coord, Faction.Player, BuildingKind.Barracks, u, 1, true);
            }
            else
            {
                UnitKind u = RollBarracksUnit(offer, Faction.Player);
                SpawnBuildingInternal(coord, Faction.Player, BuildingKind.Barracks, u, 1, true);
            }

            BuiltCountInMatch++;
            RecomputeWallsAndFrontiers();
            RecountTerritory();
            return true;
        }

        /// <summary>微创新②：将两座相邻同兵种 1★ 兵营「2 合 1」融合成 2★ 黄金龙纹精锐营，并腾出副格！</summary>
        public bool TryMergeBarracks(HexCoord primary, HexCoord secondary)
        {
            if (IsFinished || IsPausedForStratagem) return false;
            if (primary.DistanceTo(secondary) != 1) return false;
            if (!Grid.TryGetValue(primary, out var c1) || !Grid.TryGetValue(secondary, out var c2)) return false;
            var b1 = c1.Building;
            var b2 = c2.Building;
            if (b1 == null || b2 == null) return false;
            if (b1.Faction != Faction.Player || b2.Faction != Faction.Player) return false;
            if (b1.Kind != BuildingKind.Barracks || b2.Kind != BuildingKind.Barracks) return false;
            if (b1.StarLevel != 1 || b2.StarLevel != 1 || b1.SpawnUnit != b2.SpawnUnit) return false;

            // 移除副格建筑，腾出宝贵前线格；主格晋升 2★ 精锐营并立即产 1 名金星精锐兵！
            Buildings.Remove(b2);
            c2.Building = null;

            b1.StarLevel = 2;
            b1.MaxHp *= 1.85f;
            b1.Hp = b1.MaxHp;
            b1.ActionInterval *= 0.80f;
            b1.ActionTimer = b1.ActionInterval * 0.75f;
            b1.SpawnAnim = 1.0f;

            SpawnUnitFromBuilding(b1);
            MergeCountInMatch++;
            UltimateCharge = Math.Min(100f, UltimateCharge + 14f);

            primary.ToWorldXZ(out float px, out float pz);
            secondary.ToWorldXZ(out float sx, out float sz);
            Events.Add(new SimEvent
            {
                Kind = SimEventKind.Merged2Star,
                Faction = Faction.Player,
                X = px, Z = pz,
                TargetX = sx, TargetZ = sz,
                Rarity = Rarity.Legendary,
                Label = $"2★ {GameDefs.Units[b1.SpawnUnit].Name}营!"
            });

            RecomputeWallsAndFrontiers();
            RecountTerritory();
            return true;
        }

        /// <summary>主动释放主公宝物大招【赤壁火船】：横扫中前线敌军并染绿前排敌格。</summary>
        public bool TryCastUltimate()
        {
            if (IsFinished || IsPausedForStratagem || !UltimateReady) return false;
            UltimateCharge = 0f;

            float dmg = 165f * Progress.TerritoryAtkMultiplier * PlayerDmgBuff;
            for (int i = Units.Count - 1; i >= 0; i--)
            {
                var u = Units[i];
                if (u.Faction != Faction.Enemy) continue;
                u.Hp -= dmg;
                u.HitFlash = 1f;
                if (u.Hp <= 0f)
                {
                    Units.RemoveAt(i);
                    PlayerUnitsKilled++;
                    WoodEarnedInMatch += 4;
                }
            }

            // 灼伤前排敌方建筑并翻绿前线最多 4 格敌方空地
            int flipped = 0;
            foreach (var b in Buildings)
            {
                if (b.Faction == Faction.Enemy)
                {
                    b.Hp -= dmg * 0.65f;
                    b.HitFlash = 1f;
                }
            }
            CleanupDeadBuildings();

            foreach (var cell in Grid.Values)
            {
                if (flipped >= 4) break;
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
                Label = "赤壁火船·烈焰焚江!"
            });
            RecountTerritory();
            CheckVictory();
            return true;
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
        }

        /// <summary>微创新①：选择 1 项锦囊，或通过激励视频触发「三项全都要」！</summary>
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
                    DoubleSpawnTimer = 18f;
                    break;
                case StratagemId.GoldWindfall:
                    PlayerGold += 200f;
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
                        PlayerGold += 160f;
                    }
                    break;
                case StratagemId.FireOilStrike:
                    for (int i = Units.Count - 1; i >= 0; i--)
                    {
                        if (Units[i].Faction != Faction.Enemy) continue;
                        Units[i].Hp *= 0.58f;
                        Units[i].HitFlash = 1f;
                    }
                    break;
                case StratagemId.IronWalls:
                    PlayerDmgBuff += 0.25f;
                    foreach (var b in Buildings)
                        if (b.Faction == Faction.Player)
                            b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * 0.5f);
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

        UnitKind RollBarracksUnit(SlotOfferKind offer, Faction faction)
        {
            double r = _rng.NextDouble();
            Rarity tier;
            if (offer == SlotOfferKind.Barracks250)
                tier = r < 0.90 ? Rarity.Epic : Rarity.Legendary;
            else if (offer == SlotOfferKind.Barracks100)
                tier = r < 0.48 ? Rarity.Common : (r < 0.86 ? Rarity.Rare : (r < 0.96 ? Rarity.Epic : Rarity.Legendary));
            else
                tier = r < 0.72 ? Rarity.Common : (r < 0.92 ? Rarity.Rare : (r < 0.985 ? Rarity.Epic : Rarity.Legendary));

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
            float hpMult = faction == Faction.Player ? Progress.TerritoryHpMultiplier : (0.92f + Stage.Index * 0.14f);
            float baseHp = kind == BuildingKind.Citadel ? 1650f
                         : kind == BuildingKind.Granary ? 360f
                         : kind == BuildingKind.Tower ? 500f
                         : udef.BuildingHp * 1.40f;

            float interval = kind == BuildingKind.Granary ? 4.8f
                           : kind == BuildingKind.Tower ? 1.45f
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
                ActionTimer = interval * 0.55f,
                SpawnAnim = 1.0f,
            };
            cell.Building = b;
            cell.Owner = faction;
            cell.PlayerOffer = SlotOfferKind.None;
            Buildings.Add(b);

            if (emitEvent)
            {
                coord.ToWorldXZ(out float wx, out float wz);
                string lbl = kind == BuildingKind.Granary ? "粮仓"
                           : kind == BuildingKind.Tower ? "连弩塔"
                           : udef.Name + "营";
                Events.Add(new SimEvent
                {
                    Kind = SimEventKind.Built,
                    Faction = faction,
                    X = wx, Z = wz,
                    Rarity = kind == BuildingKind.Barracks ? udef.Rarity : Rarity.Common,
                    Label = lbl
                });
            }
            return b;
        }

        void StepBuildings(float dt)
        {
            // 计算蜀汉阵营羁绊（≥4 兵营产兵提速 18%，≥6 提速 32%）
            int pBarracks = 0, pRanged = 0;
            for (int i = 0; i < Buildings.Count; i++)
            {
                var b = Buildings[i];
                if (b.Faction == Faction.Player && b.Kind == BuildingKind.Barracks)
                {
                    pBarracks++;
                    if (GameDefs.Units[b.SpawnUnit].IsRanged) pRanged++;
                }
            }
            ShuSynergyCount = pBarracks;
            RangedSynergyCount = pRanged;
            float synergySpeed = pBarracks >= 6 ? 1.32f : (pBarracks >= 4 ? 1.18f : 1.0f);

            for (int i = 0; i < Buildings.Count; i++)
            {
                var b = Buildings[i];
                if (b.HitFlash > 0f) b.HitFlash = Math.Max(0f, b.HitFlash - dt * 4f);
                if (b.SpawnAnim > 0f) b.SpawnAnim = Math.Max(0f, b.SpawnAnim - dt * 3f);

                float rate = 1f;
                if (b.Faction == Faction.Player && b.Kind == BuildingKind.Barracks)
                {
                    rate *= synergySpeed;
                    if (DoubleSpawnTimer > 0f) rate *= 2.0f;
                }

                b.ActionTimer += dt * rate;
                if (b.ActionTimer < b.ActionInterval) continue;

                if (b.Kind == BuildingKind.Granary)
                {
                    b.ActionTimer -= b.ActionInterval;
                    int payout = 18 + (b.Faction == Faction.Player ? Progress.TerritoryGoldBonus : Stage.Index * 3);
                    if (b.Faction == Faction.Player) PlayerGold += payout;
                    else EnemyGold += payout;
                    b.Coord.ToWorldXZ(out float bx, out float bz);
                    Events.Add(new SimEvent { Kind = SimEventKind.CoinHarvested, Faction = b.Faction, X = bx, Z = bz, Value = payout });
                }
                else if (b.Kind == BuildingKind.Tower)
                {
                    // 连弩箭塔搜索 3.8 格内最近敌军射箭
                    b.Coord.ToWorldXZ(out float bx, out float bz);
                    UnitState target = FindNearestEnemyUnit(bx, bz, b.Faction, 3.85f);
                    if (target != null)
                    {
                        b.ActionTimer = 0f;
                        float dmg = 34f * (b.Faction == Faction.Player ? Progress.TerritoryAtkMultiplier * PlayerDmgBuff : 1f);
                        target.Hp -= dmg;
                        target.HitFlash = 1f;
                        Events.Add(new SimEvent
                        {
                            Kind = SimEventKind.ArrowFired,
                            Faction = b.Faction,
                            X = bx, Z = bz,
                            TargetX = target.X, TargetZ = target.Z,
                            Value = (int)dmg
                        });
                    }
                    else
                    {
                        b.ActionTimer = b.ActionInterval;
                    }
                }
                else if (b.Kind == BuildingKind.Barracks || b.Kind == BuildingKind.Citadel)
                {
                    b.ActionTimer -= b.ActionInterval;
                    if (Units.Count < 140)
                        SpawnUnitFromBuilding(b);
                }
            }
        }

        void SpawnUnitFromBuilding(BuildingState b)
        {
            var def = GameDefs.Units[b.SpawnUnit];
            b.Coord.ToWorldXZ(out float bx, out float bz);
            float starMult = b.StarLevel >= 2 ? 1.85f : 1.0f;
            float metaAtk = b.Faction == Faction.Player ? Progress.TerritoryAtkMultiplier * PlayerDmgBuff : (0.90f + Stage.Index * 0.14f);
            float metaHp = b.Faction == Faction.Player ? Progress.TerritoryHpMultiplier : (0.90f + Stage.Index * 0.14f);
            float jx = (float)(_rng.NextDouble() - 0.5) * 0.45f;
            float jz = (b.Faction == Faction.Player ? 0.35f : -0.35f);

            Units.Add(new UnitState
            {
                Id = _nextId++,
                Faction = b.Faction,
                Kind = b.SpawnUnit,
                StarLevel = b.StarLevel,
                X = bx + jx,
                Z = bz + jz,
                FacingX = b.Faction == Faction.Player ? 1f : -1f,
                MaxHp = def.MaxHp * starMult * metaHp,
                Hp = def.MaxHp * starMult * metaHp,
                Attack = def.Attack * starMult * metaAtk,
                AttackCd = def.AttackCooldown,
                AttackTimer = 0f,
                Range = def.AttackRange,
                MoveSpeed = def.MoveSpeed,
                IsRanged = def.IsRanged,
                WalkPhase = (float)(_rng.NextDouble() * 6.28),
            });
        }

        void StepEnemyAi(float dt)
        {
            _enemyAiTimer -= dt;
            if (_enemyAiTimer > 0f) return;
            // 前 50 秒温和节奏（保证新手一定能体验到 2:00 军师急报），中后盘逐步加快施压
            float paceMult = ElapsedTime < 50f ? 1.35f : (ElapsedTime < 110f ? 1.0f : 0.82f);
            _enemyAiTimer = Stage.EnemyAiInterval * paceMult;

            // 找所有与敌方已有建筑相邻的空敌格
            var candidates = new List<HexCoord>();
            foreach (var cell in Grid.Values)
            {
                if (cell.Kind != TileKind.Land || cell.Owner != Faction.Enemy || cell.Building != null) continue;
                if (HasAdjacentBuilding(cell.Coord, Faction.Enemy))
                    candidates.Add(cell.Coord);
            }
            if (candidates.Count == 0 || EnemyGold < 50f) return;

            // 优先向前线扩展
            candidates.Sort((a, b) => a.R.CompareTo(b.R));
            HexCoord pick = candidates[_rng.Next(Math.Min(3, candidates.Count))];

            int enemyMines = 0, enemyTowers = 0;
            foreach (var b in Buildings)
            {
                if (b.Faction != Faction.Enemy) continue;
                if (b.Kind == BuildingKind.Granary) enemyMines++;
                if (b.Kind == BuildingKind.Tower) enemyTowers++;
            }

            if (enemyMines < 2 + Stage.Index && EnemyGold >= 50f && _rng.NextDouble() < 0.42)
            {
                EnemyGold -= 50f;
                SpawnBuildingInternal(pick, Faction.Enemy, BuildingKind.Granary, UnitKind.WeiSword, 1, true);
            }
            else if (enemyTowers < 1 + Stage.Index && EnemyGold >= 50f && _rng.NextDouble() < 0.25)
            {
                EnemyGold -= 50f;
                SpawnBuildingInternal(pick, Faction.Enemy, BuildingKind.Tower, UnitKind.WeiArcher, 1, true);
            }
            else if (ElapsedTime > 55f && EnemyGold >= 250f && _rng.NextDouble() < 0.55)
            {
                EnemyGold -= 250f;
                UnitKind u = RollBarracksUnit(SlotOfferKind.Barracks250, Faction.Enemy);
                SpawnBuildingInternal(pick, Faction.Enemy, BuildingKind.Barracks, u, 1, true);
            }
            else if (ElapsedTime > 30f && EnemyGold >= 100f && _rng.NextDouble() < 0.60)
            {
                EnemyGold -= 100f;
                UnitKind u = RollBarracksUnit(SlotOfferKind.Barracks100, Faction.Enemy);
                SpawnBuildingInternal(pick, Faction.Enemy, BuildingKind.Barracks, u, 1, true);
            }
            else
            {
                EnemyGold -= 50f;
                UnitKind u = RollBarracksUnit(SlotOfferKind.Barracks50, Faction.Enemy);
                SpawnBuildingInternal(pick, Faction.Enemy, BuildingKind.Barracks, u, 1, true);
            }
            RecomputeWallsAndFrontiers();
        }

        void StepUnits(float dt)
        {
            for (int i = Units.Count - 1; i >= 0; i--)
            {
                var u = Units[i];
                if (u.Hp <= 0f)
                {
                    if (u.Faction == Faction.Enemy)
                    {
                        PlayerUnitsKilled++;
                        WoodEarnedInMatch += (u.Kind == UnitKind.WeiBoss ? 10 : 3);
                        UltimateCharge = Math.Min(100f, UltimateCharge + 6.5f);
                    }
                    Units.RemoveAt(i);
                    continue;
                }

                if (u.HitFlash > 0f) u.HitFlash = Math.Max(0f, u.HitFlash - dt * 5f);
                if (u.AttackAnim > 0f) u.AttackAnim = Math.Max(0f, u.AttackAnim - dt * 4f);
                if (u.AttackTimer > 0f) u.AttackTimer = Math.Max(0f, u.AttackTimer - dt);

                // 1. 优先索敌：射程内的敌兵 > 射程内的敌建筑
                UnitState enemyUnit = FindNearestEnemyUnit(u.X, u.Z, u.Faction, u.Range + 0.35f);
                BuildingState enemyBld = enemyUnit == null ? FindNearestEnemyBuilding(u.X, u.Z, u.Faction, u.Range + 0.72f) : null;

                if (enemyUnit != null)
                {
                    u.FacingX = enemyUnit.X >= u.X ? 1f : -1f;
                    if (u.AttackTimer <= 0f)
                    {
                        u.AttackTimer = u.AttackCd;
                        u.AttackAnim = 1f;
                        enemyUnit.Hp -= u.Attack;
                        enemyUnit.HitFlash = 1f;
                        Events.Add(new SimEvent
                        {
                            Kind = u.IsRanged ? SimEventKind.ArrowFired : SimEventKind.UnitHit,
                            Faction = u.Faction,
                            X = u.X, Z = u.Z,
                            TargetX = enemyUnit.X, TargetZ = enemyUnit.Z,
                            Value = (int)u.Attack
                        });
                    }
                    continue;
                }

                if (enemyBld != null)
                {
                    enemyBld.Coord.ToWorldXZ(out float bx, out float bz);
                    u.FacingX = bx >= u.X ? 1f : -1f;
                    if (u.AttackTimer <= 0f)
                    {
                        u.AttackTimer = u.AttackCd;
                        u.AttackAnim = 1f;
                        // 合围城墙给集群建筑提供 22% 减伤（凸显连城城墙的真实策略价值！）
                        float dmg = u.Attack * (IsBuildingWalled(enemyBld) ? 0.78f : 1.0f);
                        enemyBld.Hp -= dmg;
                        enemyBld.HitFlash = 1f;
                        Events.Add(new SimEvent
                        {
                            Kind = u.IsRanged ? SimEventKind.ArrowFired : SimEventKind.UnitHit,
                            Faction = u.Faction,
                            X = u.X, Z = u.Z,
                            TargetX = bx, TargetZ = bz,
                            Value = (int)dmg
                        });
                    }
                    continue;
                }

                // 2. 自动跨桥寻路推进（如果尚未过河，优先奔向最近石桥；过河后奔向最近敌军建筑或敌兵）
                ComputeWaypoint(u, out float tx, out float tz);
                float dx = tx - u.X;
                float dz = tz - u.Z;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                if (dist > 0.05f)
                {
                    float step = u.MoveSpeed * dt;
                    float nx = u.X + (dx / dist) * step;
                    float nz = u.Z + (dz / dist) * step;

                    // 简易软分离防叠成完全一点
                    ApplySoftSeparation(u, i, ref nx, ref nz, dt);

                    // 保证不落入河水（只在 Land / Bridge 上行走）
                    HexCoord nextHex = HexCoord.FromWorldXZ(nx, nz);
                    if (Grid.ContainsKey(nextHex))
                    {
                        u.X = nx;
                        u.Z = nz;
                    }
                    else
                    {
                        // 沿直线朝目标微拉回可行走桥面
                        u.X += (dx / dist) * step * 0.65f;
                        u.Z += (dz / dist) * step * 0.65f;
                    }
                    u.FacingX = dx >= 0f ? 1f : -1f;
                    u.WalkPhase += dt * 11f;
                }

                // 3. 踩格翻色占领！（核心爽点：踩到敌方空陆地格立刻翻色！）
                HexCoord curHex = HexCoord.FromWorldXZ(u.X, u.Z);
                if (Grid.TryGetValue(curHex, out var cell) && cell.Kind == TileKind.Land && cell.Building == null && cell.Owner != u.Faction)
                {
                    cell.Owner = u.Faction;
                    cell.CaptureFlashTimer = 1.0f;
                    if (u.Faction == Faction.Player)
                        UltimateCharge = Math.Min(100f, UltimateCharge + 4.0f);
                    curHex.ToWorldXZ(out float fx, out float fz);
                    Events.Add(new SimEvent { Kind = SimEventKind.TileFlipped, Faction = u.Faction, X = fx, Z = fz });
                }
            }

            CleanupDeadBuildings();
        }

        void ApplySoftSeparation(UnitState u, int selfIdx, ref float nx, ref float nz, float dt)
        {
            float pushX = 0f, pushZ = 0f;
            int count = 0;
            for (int j = 0; j < Units.Count && count < 4; j++)
            {
                if (j == selfIdx) continue;
                var o = Units[j];
                if (o.Faction != u.Faction) continue;
                float rx = nx - o.X;
                float rz = nz - o.Z;
                float d2 = rx * rx + rz * rz;
                if (d2 > 0.0001f && d2 < 0.22f)
                {
                    float d = (float)Math.Sqrt(d2);
                    pushX += (rx / d) * (0.47f - d);
                    pushZ += (rz / d) * (0.47f - d);
                    count++;
                }
            }
            if (count > 0)
            {
                nx += pushX * dt * 2.2f;
                nz += pushZ * dt * 2.2f;
            }
        }

        void ComputeWaypoint(UnitState u, out float tx, out float tz)
        {
            // 先看附近 2.6 格内有无可直接迎击的敌兵（且同在河一侧或桥上）
            UnitState nearEnemy = FindNearestEnemyUnit(u.X, u.Z, u.Faction, 2.4f);
            if (nearEnemy != null && Math.Sign(nearEnemy.Z) == Math.Sign(u.Z))
            {
                tx = nearEnemy.X;
                tz = nearEnemy.Z;
                return;
            }

            // 未过河时先瞄准最近的石桥中心点
            bool needCross = (u.Faction == Faction.Player && u.Z < -0.55f)
                          || (u.Faction == Faction.Enemy && u.Z > 0.55f);
            if (needCross && _bridges.Count > 0)
            {
                HexCoord bestBridge = _bridges[0];
                float bestD = float.MaxValue;
                for (int i = 0; i < _bridges.Count; i++)
                {
                    _bridges[i].ToWorldXZ(out float bx, out float bz);
                    float d = (bx - u.X) * (bx - u.X) + (bz - u.Z) * (bz - u.Z);
                    if (d < bestD) { bestD = d; bestBridge = _bridges[i]; }
                }
                bestBridge.ToWorldXZ(out tx, out tz);
                tz += (u.Faction == Faction.Player ? 0.65f : -0.65f);
                return;
            }

            // 已过河：奔向最近敌方建筑
            BuildingState b = FindNearestEnemyBuilding(u.X, u.Z, u.Faction, 999f);
            if (b != null)
            {
                b.Coord.ToWorldXZ(out tx, out tz);
                return;
            }
            tx = 0f;
            tz = u.Faction == Faction.Player ? 6f : -6f;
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
                    PlayerGold += 35f;
                    WoodEarnedInMatch += 12;
                    UltimateCharge = Math.Min(100f, UltimateCharge + 15f);
                }
                else
                {
                    cell.Owner = Faction.Enemy;
                    cell.CaptureFlashTimer = 1f;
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

        /// <summary>重算自动合围城墙外缘 + 前沿盲盒可建槽位 + 相邻可 2 合 1 兵营对。</summary>
        public void RecomputeWallsAndFrontiers()
        {
            // 1. 自动合围城墙（连接 ≥2 座建筑的外边界全部自动生成迷你长城石墙！）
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

            // 2. 刷新玩家前沿可建盲盒槽位（仅相邻空己方格亮起；已有槽位保持稳定不乱跳）
            var newlyRevealed = new List<HexCell>();
            foreach (var cell in Grid.Values)
            {
                if (cell.Kind != TileKind.Land || cell.Owner != Faction.Player || cell.Building != null)
                {
                    cell.PlayerOffer = SlotOfferKind.None;
                    continue;
                }
                if (HasAdjacentBuilding(cell.Coord, Faction.Player))
                {
                    if (cell.PlayerOffer == SlotOfferKind.None)
                        newlyRevealed.Add(cell);
                }
                else
                {
                    cell.PlayerOffer = SlotOfferKind.None;
                }
            }

            // 开局前 6 个前沿槽位按保底顺序配齐全部 6 种类型（盲盒25/粮仓50/连弩50/兵营50/100/250），视觉丰富且绝不卡开局！
            SlotOfferKind[] guaranteed =
            {
                SlotOfferKind.Mystery25,
                SlotOfferKind.Granary50,
                SlotOfferKind.Tower50,
                SlotOfferKind.Barracks50,
                SlotOfferKind.Barracks100,
                SlotOfferKind.Barracks250,
            };
            foreach (var cell in newlyRevealed)
            {
                if (_offerSeq < guaranteed.Length)
                {
                    cell.PlayerOffer = guaranteed[_offerSeq++];
                }
                else
                {
                    double roll = _rng.NextDouble();
                    cell.PlayerOffer = roll < 0.22 ? SlotOfferKind.Mystery25
                                     : roll < 0.36 ? SlotOfferKind.Granary50
                                     : roll < 0.48 ? SlotOfferKind.Tower50
                                     : roll < 0.72 ? SlotOfferKind.Barracks50
                                     : roll < 0.90 ? SlotOfferKind.Barracks100
                                     : SlotOfferKind.Barracks250;
                }
            }

            // 3. 扫描可 2 合 1 的相邻同兵种 1★ 兵营对（微创新②）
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
                        // 优先把靠前线（R 更大）的格作为主合营位，腾出后方格或次位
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
            int pt = 0, et = 0, pb = 0, eb = 0;
            foreach (var c in Grid.Values)
            {
                if (c.Kind != TileKind.Land) continue;
                if (c.Owner == Faction.Player) pt++;
                else if (c.Owner == Faction.Enemy) et++;
            }
            foreach (var b in Buildings)
            {
                if (b.Faction == Faction.Player) pb++;
                else if (b.Faction == Faction.Enemy) eb++;
            }
            PlayerTileCount = pt;
            EnemyTileCount = et;
            PlayerBuildingCount = pb;
            EnemyBuildingCount = eb;
        }

        void CheckVictory()
        {
            if (IsFinished) return;
            if (EnemyBuildingCount == 0)
            {
                FinishMatch(Faction.Player, true, "敌方全城崩塌沉江，大获全胜！");
            }
            else if (PlayerBuildingCount == 0)
            {
                FinishMatch(Faction.Enemy, true, "我方城池失守，重整旗鼓再战！");
            }
            else if (RemainingTime <= 0f)
            {
                bool pWin = PlayerTileCount >= EnemyTileCount;
                FinishMatch(pWin ? Faction.Player : Faction.Enemy, false,
                    pWin ? $"倒计时结束，我方以 {PlayerTileCount} : {EnemyTileCount} 占城取胜！"
                         : $"倒计时结束，敌方以 {EnemyTileCount} : {PlayerTileCount} 暂占上风！");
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
                Progress.Wood += Stage.RewardWood + WoodEarnedInMatch;
                Progress.Coins += Stage.RewardCoins;
                if (Stage.Index + 1 > Progress.UnlockedStage && Stage.Index + 1 < GameDefs.Stages.Length)
                    Progress.UnlockedStage = Stage.Index + 1;
            }
            else
            {
                // 战败也给保底木材，驱动「领地开荒变强 -> 破壁复仇」正循环
                Progress.Wood += Math.Max(25, WoodEarnedInMatch);
                Progress.Coins += 60;
            }

            Events.Add(new SimEvent { Kind = SimEventKind.MatchEnded, Faction = winner, Label = reason });
        }
    }
}
