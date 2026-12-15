using System.Collections.Generic;
using SanGuo.Sim;
using UnityEngine;

namespace SanGuo.Game
{
    /// <summary>
    /// Style A「瓷玉微缩沙盘」3D + 2.5D 混合实机渲染层：
    /// - 底层：自定义 HLSL 流动青瓷江水着色器（CeladonWater）；
    /// - 中层：真 3D 倒角青瓷/朱砂六边形砖（CeladonHexTile）+ 跨江石桥 + 自动合围 3D 迷你长城石墙与暖金灯笼；
    /// - 上层：BiRefNet 零白边手办级 2.5D 建筑与三国 Q 版武将（接地 Contact AO 阴影 + 弹跳步态 + 击白 + 2★金辉）；
    /// - 特效：双通光学 VFX（箭雨、刀光星芒、2合1 金龙合营阵、赤壁火船烈焰）+ 微震屏。
    /// </summary>
    public sealed class DioramaBoardView : MonoBehaviour
    {
        BattleSim _sim;
        Camera _cam;

        Transform _boardRoot;
        Transform _tileRoot;
        Transform _wallRoot;
        Transform _bldRoot;
        Transform _unitRoot;
        Transform _tokenRoot;
        Transform _enemyMarkerRoot;
        Transform _mergeLinkRoot;
        Transform _vfxRoot;

        Mesh _hexMesh;
        Mesh _bridgeMesh;
        Mesh _wallMesh;
        Mesh _cornerTurretMesh;
        Mesh _plinthMesh;
        Mesh _bannerMesh;
        Mesh _quadMesh;
        Mesh _centerQuadMesh;

        Material _waterMat;
        Material _wallMat;
        Material _enemyWallMat;
        Material _plinthMatCommon;
        Material _plinthMatRare;
        Material _plinthMatEpic;
        Material _plinthMatLegend;
        Material _plinthMatStar2;
        Material _plinthMatStar3;
        Material _plinthMatEnemy;
        Material _bannerMat;
        Material _shadowMat;
        Material _islandShadowMat;
        Material _lanternMat;
        Material _lanternCoreMat;
        Material _mergeRingMat;
        Material _mergeBeamMat;
        Material _enemyMarkerMat;
        Material _baseTileMat;
        Material _baseSpriteMat;
        Material _baseVfxAddMat;

        readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();
        readonly Dictionary<HexCoord, TileVisual> _tiles = new Dictionary<HexCoord, TileVisual>();
        readonly Dictionary<int, BuildingVisual> _buildings = new Dictionary<int, BuildingVisual>();
        readonly Dictionary<int, UnitVisual> _units = new Dictionary<int, UnitVisual>();
        readonly Dictionary<HexCoord, TokenVisual> _tokens = new Dictionary<HexCoord, TokenVisual>();
        readonly Dictionary<HexCoord, GameObject> _enemyMarkers = new Dictionary<HexCoord, GameObject>();
        readonly List<GameObject> _wallObjs = new List<GameObject>();
        readonly List<MergeLinkVisual> _mergeLinks = new List<MergeLinkVisual>();
        readonly List<VfxInstance> _vfxList = new List<VfxInstance>();
        readonly List<DyingUnitVisual> _dyingUnits = new List<DyingUnitVisual>();
        Material _heroRingShuMat;
        Material _heroRingWeiMat;
        Material _dustPuffMat;

        // v1.1.0 3D 中立战略据点光环与灯塔视觉
        GameObject _landmarkBeaconRoot;
        Transform _landmarkRingTf;
        Transform _landmarkCrestTf;
        Material _landmarkRingMat;
        Material _landmarkPillarMat;
        Material _landmarkCrestMat;

        MaterialPropertyBlock _mpb;
        Vector3 _camBasePos;
        float _camBaseOrthoSize = 8.15f;
        Vector2 _camPanOffset;
        Vector2 _camPanTarget;
        float _shakeTrauma;
        int _lastWallCount = -1;
        bool _showTokens = true;
        float _camZOffset;

        public bool IsCameraPanned => _camPanTarget.sqrMagnitude > 0.06f || _camPanOffset.sqrMagnitude > 0.06f;

        public void AddCameraPan(Vector2 worldDeltaXZ)
        {
            _camPanTarget.x = Mathf.Clamp(_camPanTarget.x + worldDeltaXZ.x, -1.9f, 1.9f);
            _camPanTarget.y = Mathf.Clamp(_camPanTarget.y + worldDeltaXZ.y, -2.8f, 2.8f);
        }

        public void ResetCameraPan()
        {
            _camPanTarget = Vector2.zero;
        }

        /// <summary>轻触任意六边形格触发优雅微下压回弹波纹，增强触手可及的实体棋子手感。</summary>
        public void TriggerHexTapRipple(HexCoord coord, float strength = 0.65f)
        {
            if (_tiles.TryGetValue(coord, out var tv))
                tv.FlipBounce = Mathf.Max(tv.FlipBounce, strength);
        }

        /// <summary>军饷不足点击扩建格：令牌原地左右急抖 + 瞬闪微红，零弹窗干扰。</summary>
        public void TriggerTokenDenyShake(HexCoord coord)
        {
            if (_tokens.TryGetValue(coord, out var tv))
                tv.DenyShake = 1.0f;
            TriggerHexTapRipple(coord, 0.35f);
        }

        /// <summary>落成建造时向周边 6 格传递一圈细腻棋盘涟漪（Supercell 级实体桌面反馈）。</summary>
        public void TriggerBuildRipple(HexCoord center)
        {
            TriggerHexTapRipple(center, 0.85f);
            for (int d = 0; d < 6; d++)
            {
                var n = center.Neighbor(d);
                if (_tiles.TryGetValue(n, out var ntv))
                    ntv.FlipBounce = Mathf.Max(ntv.FlipBounce, 0.42f);
            }
        }

        public void SetLobbyPresentation(bool isLobby)
        {
            _showTokens = !isLobby;
            _camZOffset = 0f;
            if (isLobby) { _camPanOffset = Vector2.zero; _camPanTarget = Vector2.zero; }
            // v0.5.0 旗舰大厅采用专属 3D 悬浮微缩竞技场岛展示台，大厅态自动隐藏底层战斗棋盘令画面零杂乱！
            if (_boardRoot != null) _boardRoot.gameObject.SetActive(!isLobby);
            if (_tokenRoot != null) _tokenRoot.gameObject.SetActive(_showTokens);
            if (_enemyMarkerRoot != null) _enemyMarkerRoot.gameObject.SetActive(_showTokens);
            if (_mergeLinkRoot != null) _mergeLinkRoot.gameObject.SetActive(_showTokens);
            if (_cam != null)
            {
                _cam.orthographicSize = _camBaseOrthoSize;
                _cam.transform.position = _camBasePos + new Vector3(_camPanOffset.x, 0f, _camPanOffset.y + _camZOffset);
            }
        }

        // v1.0.5 明快通透阳光青瓷 vs 暖润朱砂陶红（地面柔和退后，令前景建筑、城墙与名将 100% 锐利跳出！）
        static readonly Color ColPlayerJade      = new Color(0.60f, 0.83f, 0.69f, 1f);
        static readonly Color ColEnemyTerracotta = new Color(0.86f, 0.45f, 0.38f, 1f);
        static readonly Color ColNeutralJade     = new Color(0.76f, 0.84f, 0.78f, 1f);
        static readonly Color ColJadePulse       = new Color(0.32f, 0.98f, 0.68f, 1f);
        static readonly Color ColEnemyPulse      = new Color(0.98f, 0.36f, 0.25f, 1f);

        sealed class TileVisual
        {
            public HexCoord Coord;
            public GameObject Go;
            public MeshRenderer Renderer;
            public Color CurrentColor;
            public float FlipBounce;
        }

        sealed class BuildingVisual
        {
            public int Id;
            public GameObject Root;
            public MeshRenderer SpriteRend;
            public Material SpriteMat;
            public Transform SpriteTf;
            public Transform HpFill;
            public GameObject HpBarGo;
            public Transform ProgRing;
            public int StarLevel;
            public float Aspect;
        }

        sealed class UnitVisual
        {
            public int Id;
            public GameObject Root;
            public MeshRenderer SpriteRend;
            public Material SpriteMat;
            public Transform SpriteTf;
            public Transform HpFill;
            public GameObject HpBarGo;
            public float Aspect;
            public bool HasAnimSheet;
            public bool Is8x2Sheet;
            public bool Is8x4MultiDir;
            // v0.7.0 方向迟滞防抖 + 个人顿帧 + 扬尘节拍
            public float CommittedFlipX = 1f;
            public float CommittedWalkRow = 0.75f;
            public float HitStopTimer;
            public float DustTimer;
            public Vector4 LastUvRect = new Vector4(0f, 0.75f, 0.125f, 0.25f);
        }

        sealed class DyingUnitVisual
        {
            public GameObject Root;
            public Transform SpriteTf;
            public Material Mat;
            public Vector3 StartPos;
            public Vector3 KnockVel;
            public Vector3 BaseScale;
            public float Age;
            public float Duration;
            public float SpinDir;
        }

        sealed class TokenVisual
        {
            public HexCoord Coord;
            public SlotOfferKind Offer;
            public GameObject Root;
            public MeshRenderer Rend;
            public Material Mat;
            public Transform Tf;
            public float Aspect;
            public float DenyShake;
        }

        sealed class MergeLinkVisual
        {
            public GameObject Root;
            public Transform RingA;
            public Transform RingB;
            public Transform Beam;
        }

        sealed class VfxInstance
        {
            public GameObject Go;
            public MeshRenderer Rend;
            public Material Mat;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public float Age;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public float SpinSpeed;
            public bool IsProjectile;
            public bool IsWarship;
            public Color BaseColor;
        }

        public void Init(Camera cam)
        {
            _cam = cam;
            _camBasePos = cam.transform.position;
            _camBaseOrthoSize = cam.orthographicSize;
            _mpb = new MaterialPropertyBlock();

            _boardRoot = MakeGroup("DioramaBoard", transform);
            _tileRoot  = MakeGroup("HexTiles", _boardRoot);
            _wallRoot  = MakeGroup("GreatWalls", _boardRoot);
            _tokenRoot = MakeGroup("FrontierTokens", _boardRoot);
            _enemyMarkerRoot = MakeGroup("EnemyFrontierMarkers", _boardRoot);
            _mergeLinkRoot = MakeGroup("MergeLinks", _boardRoot);
            _bldRoot   = MakeGroup("Buildings", _boardRoot);
            _unitRoot  = MakeGroup("Units", _boardRoot);
            _vfxRoot   = MakeGroup("OpticalVfx", _boardRoot);

            _hexMesh          = HexDioramaMeshes.BuildBeveledHexMesh();
            _bridgeMesh       = HexDioramaMeshes.BuildStoneBridgeMesh();
            _wallMesh         = HexDioramaMeshes.BuildGreatWallSegmentMesh();
            _cornerTurretMesh = HexDioramaMeshes.BuildWallCornerTurretMesh();
            _plinthMesh       = HexDioramaMeshes.BuildHexPlinthMesh();
            _bannerMesh       = HexDioramaMeshes.BuildUpgradeBannerMesh();
            _quadMesh         = HexDioramaMeshes.BuildBottomAnchoredQuad(1f, 1f);
            _centerQuadMesh   = BuildCenterQuad();

            Shader waterSh  = Shader.Find("SanGuo/CeladonWater")       ?? Shader.Find("Unlit/Color");
            Shader tileSh   = Shader.Find("SanGuo/CeladonHexTile")     ?? Shader.Find("Standard");
            Shader wallSh   = Shader.Find("SanGuo/GraniteWall")        ?? Shader.Find("Standard");
            Shader sprSh    = Shader.Find("SanGuo/DioramaSprite")      ?? Shader.Find("Sprites/Default");
            Shader vfxAddSh = Shader.Find("SanGuo/OpticalVfxAdditive") ?? Shader.Find("Sprites/Default");

            _waterMat      = new Material(waterSh);
            _baseTileMat   = new Material(tileSh);
            _wallMat       = new Material(wallSh);
            // 蜀汉城墙：温润日照汉白玉石灰岩（柔和立体、绝不死白过曝抢戏！）
            _wallMat.SetColor("_Color", new Color(0.90f, 0.89f, 0.84f, 1f));
            _wallMat.SetColor("_ShadowColor", new Color(0.65f, 0.68f, 0.67f, 1f));
            // 敌方城墙：清晰赤铜玄石垒墙（清晰可读立体棱面，彻底告别黑糊一团！）
            _enemyWallMat  = new Material(wallSh);
            _enemyWallMat.SetColor("_Color", new Color(0.64f, 0.54f, 0.53f, 1f));
            _enemyWallMat.SetColor("_ShadowColor", new Color(0.42f, 0.35f, 0.37f, 1f));
            _enemyWallMat.SetColor("_LanternTint", new Color(1.00f, 0.42f, 0.24f, 1f));

            // 3D 接地石基材质分层（按品质与 1★/2★/3★ 星阶清晰区分，令建筑真正牢牢扎根于六边形砖面！）
            Material MakePlinthMat(Color lit, Color shd, float lantern = 0.08f)
            {
                var m = new Material(wallSh);
                m.SetColor("_Color", lit);
                m.SetColor("_ShadowColor", shd);
                m.SetFloat("_LanternStrength", lantern);
                return m;
            }
            _plinthMatCommon = MakePlinthMat(new Color(0.76f, 0.78f, 0.74f, 1f), new Color(0.48f, 0.52f, 0.50f, 1f));
            _plinthMatRare   = MakePlinthMat(new Color(0.56f, 0.74f, 0.80f, 1f), new Color(0.34f, 0.48f, 0.56f, 1f));
            _plinthMatEpic   = MakePlinthMat(new Color(0.66f, 0.56f, 0.76f, 1f), new Color(0.40f, 0.32f, 0.52f, 1f));
            _plinthMatLegend = MakePlinthMat(new Color(0.86f, 0.74f, 0.42f, 1f), new Color(0.58f, 0.44f, 0.20f, 1f), 0.16f);
            _plinthMatStar2  = MakePlinthMat(new Color(0.92f, 0.76f, 0.32f, 1f), new Color(0.64f, 0.46f, 0.14f, 1f), 0.24f);
            _plinthMatStar3  = MakePlinthMat(new Color(0.98f, 0.74f, 0.18f, 1f), new Color(0.72f, 0.42f, 0.08f, 1f), 0.38f);
            _plinthMatEnemy  = MakePlinthMat(new Color(0.56f, 0.44f, 0.44f, 1f), new Color(0.34f, 0.26f, 0.28f, 1f));
            _bannerMat       = MakePlinthMat(new Color(1.00f, 0.96f, 0.88f, 1f), new Color(0.70f, 0.56f, 0.44f, 1f), 0.24f);

            _baseSpriteMat = new Material(sprSh);
            _baseVfxAddMat = new Material(vfxAddSh);

            var softShadowTex = HexDioramaMeshes.BuildSoftShadowTexture();
            _shadowMat = new Material(sprSh) { mainTexture = softShadowTex };
            _islandShadowMat = new Material(sprSh) { mainTexture = softShadowTex };
            _islandShadowMat.SetColor("_Color", new Color(0.06f, 0.18f, 0.18f, 0.72f));

            var lanternTex = HexDioramaMeshes.BuildLanternGlowTexture();
            _lanternMat = new Material(vfxAddSh) { mainTexture = lanternTex };
            _lanternMat.SetFloat("_Boost", 0.92f);
            _lanternCoreMat = new Material(sprSh) { mainTexture = lanternTex };
            _lanternCoreMat.SetColor("_Color", new Color(1f, 0.88f, 0.40f, 0.95f));

            LoadAllArtTextures();

            var ringTex = Resources.Load<Texture2D>("Art/UI/ui_radial_ring");
            // 亮底沙盘改用 AlphaBlend 饱和鎏金环与金束（遵循 game-vfx-pipeline 亮底法，绝不 Additive 洗白！）
            _mergeRingMat = new Material(sprSh) { mainTexture = ringTex != null ? ringTex : lanternTex };
            _mergeRingMat.SetColor("_Color", new Color(1.0f, 0.78f, 0.10f, 0.88f));
            _mergeRingMat.SetFloat("_GoldRim", 0.35f);
            _mergeBeamMat = new Material(sprSh) { mainTexture = lanternTex };
            _mergeBeamMat.SetColor("_Color", new Color(1.0f, 0.82f, 0.16f, 0.82f));
            _mergeBeamMat.SetFloat("_GoldRim", 0.35f);

            var enemySlotTex = Resources.Load<Texture2D>("Art/UI/icon_enemy_slot");
            _enemyMarkerMat = new Material(sprSh) { mainTexture = enemySlotTex != null ? enemySlotTex : softShadowTex };
            _enemyMarkerMat.SetColor("_Color", new Color(1f, 1f, 1f, 0.86f));

            // v0.7.1 英雄脚底柔光阵营光环（AlphaBlend 半透明饱和色，绝不叠加白化洗画面！）
            _heroRingShuMat = new Material(sprSh) { mainTexture = ringTex != null ? ringTex : lanternTex };
            _heroRingShuMat.SetColor("_Color", new Color(0.18f, 0.88f, 0.62f, 0.34f));

            _heroRingWeiMat = new Material(sprSh) { mainTexture = ringTex != null ? ringTex : lanternTex };
            _heroRingWeiMat.SetColor("_Color", new Color(0.96f, 0.28f, 0.22f, 0.34f));

            _dustPuffMat = new Material(sprSh) { mainTexture = softShadowTex };
            _dustPuffMat.SetColor("_Color", new Color(0.92f, 0.90f, 0.80f, 0.45f));

            BuildWaterBackdrop();
        }

        void LoadAllArtTextures()
        {
            string[] paths =
            {
                "Art/Buildings/bld_granary",
                "Art/Buildings/bld_barracks_shu",
                "Art/Buildings/bld_barracks_elite",
                "Art/Buildings/bld_barracks_heavy",
                "Art/Buildings/bld_bar_archer",
                "Art/Buildings/bld_bar_cavalry",
                "Art/Buildings/bld_bar_mage",
                "Art/Buildings/bld_bar_warlord",
                "Art/Buildings/bld_tower_pagoda",
                "Art/Buildings/bld_tower_catapult",
                "Art/Buildings/bld_tower_lightning",
                "Art/Buildings/bld_enemy_citadel",
                "Art/Buildings/bld_enemy_barracks",
                "Art/Buildings/bld_enemy_archery",
                "Art/Buildings/bld_enemy_mine",
                "Art/Units/unit_shu_spear",
                "Art/Units/unit_shu_archer",
                "Art/Units/unit_shu_guanyu",
                "Art/Units/unit_shu_zhaoyun",
                "Art/Units/unit_shu_baiers",
                "Art/Units/unit_shu_zhangfei",
                "Art/Units/unit_wei_soldier",
                "Art/Units/unit_wei_archer",
                "Art/Units/unit_wei_cavalry",
                "Art/Units/unit_wei_boss",
                "Art/Units/unit_wei_dianwei",
                "Art/Units/unit_wei_simayi",
                "Art/Units/unit_wu_marine",
                "Art/Units/unit_wu_firearcher",
                "Art/Units/unit_wu_ganning",
                "Art/Units/unit_wu_zhouyu",
                "Art/Units/unit_qun_turban",
                "Art/Units/unit_qun_xiliang",
                "Art/Units/unit_qun_diaochan",
                "Art/Units/unit_qun_zhangjiao",
                "Art/Units/unit_qun_lvbu",
                "Art/UI/Icons/icon_fireship",
                "Art/UI/Icons/icon_artifact_wood",
                "Art/UI/Icons/icon_artifact_qimen",
                "Art/UI/Icons/icon_artifact_charm",
                "Art/UI/Icons/icon_artifact_drum",
                "Art/UI/Icons/icon_artifact_seal",
                "Art/Units/unit_shu_spear_anim",
                "Art/Units/unit_shu_archer_anim",
                "Art/Units/unit_shu_guanyu_anim",
                "Art/Units/unit_shu_zhaoyun_anim",
                "Art/Units/unit_wei_soldier_anim",
                "Art/Units/unit_wei_archer_anim",
                "Art/Units/unit_wei_cavalry_anim",
                "Art/Units/unit_wei_boss_anim",
                "Art/Units/unit_qun_lvbu_anim",
                "Art/Units/unit_wu_zhouyu_anim",
                "Art/Units/unit_shu_zhangfei_anim",
                "Art/Units/unit_wei_simayi_anim",
                "Art/Units/unit_qun_diaochan_anim",
                "Art/Units/unit_wei_dianwei_anim",
                "Art/Tokens/tok_mine",
                "Art/Tokens/tok_mystery",
                "Art/Tokens/tok_tower",
                "Art/Tokens/tok_barracks",
                "Art/Tokens/tok_barracks_100",
                "Art/Tokens/tok_barracks_250",
                "Art/Vfx/fx_arrow_bolt",
                "Art/Vfx/fx_clash_burst",
                "Art/Vfx/fx_merge_dragon",
                "Art/Vfx/fx_chibi_fire",
                "Art/Vfx/vfx_fireship_warship",
                "Art/Vfx/fx_guanyu_cleave",
                "Art/Vfx/fx_zhaoyun_dragon",
                "Art/Vfx/fx_steel_slash",
                "Art/Vfx/fx_hero_impact",
                "Art/Vfx/fx_skill_firestorm",
                "Art/Vfx/fx_skill_frostnova",
                "Art/Vfx/fx_skill_crimson_cleave",
                "Art/Vfx/fx_skill_shield_sanctuary",
            };
            foreach (string p in paths)
            {
                var tex = Resources.Load<Texture2D>(p);
                if (tex != null)
                {
                    string key = p.Substring(p.LastIndexOf('/') + 1);
                    _textures[key] = tex;
                }
            }
        }

        void BuildWaterBackdrop()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "CeladonRiverPlane";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_boardRoot, false);
            go.transform.position = new Vector3(0f, -0.22f, 0f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(68f, 88f, 1f);
            go.GetComponent<MeshRenderer>().sharedMaterial = _waterMat;
        }

        public void BindSim(BattleSim sim)
        {
            _sim = sim;
            ClearDynamicObjects();
            ApplyChapterAtmosphere();
            BuildTilesFromSim();
            BuildLandmarkBeaconIfNeeded();
            RebuildWalls();
            SyncVisuals(0f);
        }

        /// <summary>6 大战役章节专属青瓷江水情绪调色（严格遵循冷地暖景原则，保证前景建筑兵团 100% 高对比可读！）。</summary>
        void ApplyChapterAtmosphere()
        {
            if (_waterMat == null) return;
            int ch = _sim != null && _sim.CampaignStage != null
                ? Mathf.Clamp(_sim.CampaignStage.ChapterIndex, 0, 5)
                : (_sim != null ? (_sim.Stage.MapVariant % 3) : 0);

            switch (ch)
            {
                case 1: // 长坂双丘：清翠山涧青瓷
                    _waterMat.SetColor("_DeepColor",    new Color(0.14f, 0.34f, 0.35f, 1f));
                    _waterMat.SetColor("_MidColor",     new Color(0.22f, 0.48f, 0.46f, 1f));
                    _waterMat.SetColor("_ShallowColor", new Color(0.36f, 0.64f, 0.58f, 1f));
                    _waterMat.SetColor("_SunColor",     new Color(0.92f, 0.96f, 0.88f, 1f));
                    break;
                case 2: // 赤壁东风：夕照暖金赤江（冷蓝青深底 + 琥珀高光波纹，绝不染脏前排！）
                    _waterMat.SetColor("_DeepColor",    new Color(0.18f, 0.28f, 0.34f, 1f));
                    _waterMat.SetColor("_MidColor",     new Color(0.30f, 0.40f, 0.44f, 1f));
                    _waterMat.SetColor("_ShallowColor", new Color(0.46f, 0.54f, 0.50f, 1f));
                    _waterMat.SetColor("_SunColor",     new Color(1.00f, 0.82f, 0.56f, 1f));
                    break;
                case 3: // 官渡粮道：秋水鎏金青黛
                    _waterMat.SetColor("_DeepColor",    new Color(0.18f, 0.33f, 0.32f, 1f));
                    _waterMat.SetColor("_MidColor",     new Color(0.30f, 0.47f, 0.43f, 1f));
                    _waterMat.SetColor("_ShallowColor", new Color(0.45f, 0.62f, 0.54f, 1f));
                    _waterMat.SetColor("_SunColor",     new Color(0.98f, 0.90f, 0.70f, 1f));
                    break;
                case 4: // 虎牢雄关：玄铁冷靛雄关
                    _waterMat.SetColor("_DeepColor",    new Color(0.14f, 0.24f, 0.32f, 1f));
                    _waterMat.SetColor("_MidColor",     new Color(0.22f, 0.35f, 0.44f, 1f));
                    _waterMat.SetColor("_ShallowColor", new Color(0.34f, 0.48f, 0.56f, 1f));
                    _waterMat.SetColor("_SunColor",     new Color(0.92f, 0.86f, 0.78f, 1f));
                    break;
                case 5: // 五丈星原：星夜碧玉幽岚
                    _waterMat.SetColor("_DeepColor",    new Color(0.11f, 0.22f, 0.32f, 1f));
                    _waterMat.SetColor("_MidColor",     new Color(0.18f, 0.34f, 0.46f, 1f));
                    _waterMat.SetColor("_ShallowColor", new Color(0.30f, 0.50f, 0.60f, 1f));
                    _waterMat.SetColor("_SunColor",     new Color(0.84f, 0.94f, 1.00f, 1f));
                    break;
                default: // 中原逐鹿：宋代天青标准明媚青瓷
                    _waterMat.SetColor("_DeepColor",    new Color(0.19f, 0.37f, 0.36f, 1f));
                    _waterMat.SetColor("_MidColor",     new Color(0.28f, 0.50f, 0.47f, 1f));
                    _waterMat.SetColor("_ShallowColor", new Color(0.40f, 0.65f, 0.60f, 1f));
                    _waterMat.SetColor("_SunColor",     new Color(0.94f, 0.92f, 0.82f, 1f));
                    break;
            }
        }

        void BuildLandmarkBeaconIfNeeded()
        {
            if (_landmarkBeaconRoot != null) { Destroy(_landmarkBeaconRoot); _landmarkBeaconRoot = null; }
            if (_sim == null || _sim.ActiveLandmark == LandmarkKind.None) return;

            _sim.LandmarkCoord.ToWorldXZ(out float lx, out float lz);
            _landmarkBeaconRoot = new GameObject("StrategicLandmarkBeacon");
            _landmarkBeaconRoot.transform.SetParent(_boardRoot, false);
            _landmarkBeaconRoot.transform.position = new Vector3(lx, 0.26f, lz);

            var ringTex = Resources.Load<Texture2D>("Art/UI/ui_radial_ring");
            _landmarkRingMat = new Material(_baseVfxAddMat) { mainTexture = ringTex != null ? ringTex : _lanternMat.mainTexture };
            _landmarkRingMat.SetColor("_Color", new Color(0.98f, 0.82f, 0.28f, 0.44f));
            _landmarkRingMat.SetFloat("_Boost", 0.82f);

            var ringGo = new GameObject("LandmarkHexRing");
            ringGo.transform.SetParent(_landmarkBeaconRoot.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringGo.transform.localScale = new Vector3(1.38f, 1.38f, 1f);
            ringGo.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            ringGo.AddComponent<MeshRenderer>().sharedMaterial = _landmarkRingMat;
            _landmarkRingTf = ringGo.transform;

            _landmarkPillarMat = new Material(_baseVfxAddMat) { mainTexture = _lanternMat.mainTexture };
            _landmarkPillarMat.SetColor("_Color", new Color(1.0f, 0.86f, 0.32f, 0.42f));
            _landmarkPillarMat.SetFloat("_Boost", 1.35f);

            var pillarGo = new GameObject("LandmarkPillar");
            pillarGo.transform.SetParent(_landmarkBeaconRoot.transform, false);
            pillarGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            pillarGo.transform.rotation = _cam.transform.rotation;
            pillarGo.transform.localScale = new Vector3(0.76f, 1.75f, 1f);
            pillarGo.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            pillarGo.AddComponent<MeshRenderer>().sharedMaterial = _landmarkPillarMat;

            string crestKey = _sim.ActiveLandmark == LandmarkKind.WarDrum ? "icon_artifact_drum"
                            : _sim.ActiveLandmark == LandmarkKind.EastWindAltar ? "icon_fireship"
                            : _sim.ActiveLandmark == LandmarkKind.WuchaoGranary ? "bld_granary"
                            : _sim.ActiveLandmark == LandmarkKind.HulaoBeacon ? "icon_artifact_seal"
                            : "icon_artifact_qimen";
            _landmarkCrestMat = new Material(_baseSpriteMat);
            if (_textures.TryGetValue(crestKey, out var cTex)) _landmarkCrestMat.mainTexture = cTex;
            _landmarkCrestMat.SetFloat("_GoldRim", 0.55f);

            var crestGo = new GameObject("LandmarkCrest");
            crestGo.transform.SetParent(_landmarkBeaconRoot.transform, false);
            crestGo.transform.localPosition = new Vector3(0f, 1.02f, 0f);
            crestGo.transform.rotation = _cam.transform.rotation;
            crestGo.transform.localScale = new Vector3(0.84f, 0.84f, 1f);
            crestGo.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            crestGo.AddComponent<MeshRenderer>().sharedMaterial = _landmarkCrestMat;
            _landmarkCrestTf = crestGo.transform;
        }

        void SyncLandmarkBeacon()
        {
            if (_landmarkBeaconRoot == null || _sim == null) return;
            float pulse = 1f + 0.09f * Mathf.Sin(Time.time * 4.2f);
            if (_landmarkRingTf != null)
            {
                _landmarkRingTf.localScale = new Vector3(1.38f * pulse, 1.38f * pulse, 1f);
                _landmarkRingTf.Rotate(0f, 0f, 24f * Time.deltaTime, Space.Self);
            }
            if (_landmarkCrestTf != null)
            {
                float bob = Mathf.Sin(Time.time * 3.0f) * 0.10f;
                _landmarkCrestTf.localPosition = new Vector3(0f, 0.96f + bob, 0f);
            }
            Color col = _sim.LandmarkOwner == Faction.Player ? new Color(0.24f, 0.96f, 0.60f, 0.46f)
                      : _sim.LandmarkOwner == Faction.Enemy  ? new Color(1.00f, 0.34f, 0.26f, 0.48f)
                      : new Color(0.98f, 0.82f, 0.28f, 0.44f);
            if (_landmarkRingMat != null) _landmarkRingMat.SetColor("_Color", col);
            if (_landmarkPillarMat != null) _landmarkPillarMat.SetColor("_Color", new Color(col.r, col.g, col.b, 0.26f));
        }

        void ClearDynamicObjects()
        {
            foreach (var kv in _tiles) if (kv.Value.Go != null) Destroy(kv.Value.Go);
            _tiles.Clear();
            foreach (var kv in _buildings) if (kv.Value.Root != null) Destroy(kv.Value.Root);
            _buildings.Clear();
            foreach (var kv in _units) if (kv.Value.Root != null) Destroy(kv.Value.Root);
            _units.Clear();
            foreach (var kv in _tokens) if (kv.Value.Root != null) Destroy(kv.Value.Root);
            _tokens.Clear();
            foreach (var kv in _enemyMarkers) if (kv.Value != null) Destroy(kv.Value);
            _enemyMarkers.Clear();
            foreach (var go in _wallObjs) if (go != null) Destroy(go);
            _wallObjs.Clear();
            foreach (var ml in _mergeLinks) if (ml.Root != null) Destroy(ml.Root);
            _mergeLinks.Clear();
            foreach (var v in _vfxList) if (v.Go != null) Destroy(v.Go);
            _vfxList.Clear();
            foreach (var d in _dyingUnits) if (d.Root != null) Destroy(d.Root);
            _dyingUnits.Clear();
            if (_landmarkBeaconRoot != null) { Destroy(_landmarkBeaconRoot); _landmarkBeaconRoot = null; }
            _lastWallCount = -1;
        }

        void BuildTilesFromSim()
        {
            if (_sim == null) return;
            foreach (var kv in _sim.Grid)
            {
                var cell = kv.Value;
                cell.Coord.ToWorldXZ(out float wx, out float wz);

                var go = new GameObject($"Hex_{cell.Coord.Q}_{cell.Coord.R}");
                go.transform.SetParent(_tileRoot, false);
                go.transform.position = new Vector3(wx, 0f, wz);

                // 仅在沙盘外围临水边缘格与石桥铺设入水投影（彻底消除 55 个内陆地格缝隙里的黑圈杂影并减 DrawCall！）
                bool isPerimeter = cell.Kind == TileKind.Bridge;
                if (!isPerimeter)
                {
                    for (int d = 0; d < 6; d++)
                    {
                        if (!_sim.Grid.ContainsKey(cell.Coord.Neighbor(d)))
                        {
                            isPerimeter = true;
                            break;
                        }
                    }
                }
                if (isPerimeter)
                {
                    var wsh = new GameObject("WaterShadow");
                    wsh.transform.SetParent(go.transform, false);
                    wsh.transform.localPosition = new Vector3(0.20f, -0.205f, -0.20f);
                    wsh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    wsh.transform.localScale = cell.Kind == TileKind.Bridge ? new Vector3(1.9f, 2.4f, 1f) : new Vector3(2.26f, 2.26f, 1f);
                    wsh.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
                    wsh.AddComponent<MeshRenderer>().sharedMaterial = _islandShadowMat;
                }

                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();

                if (cell.Kind == TileKind.Bridge)
                {
                    mf.sharedMesh = _bridgeMesh;
                    mr.sharedMaterial = _wallMat;
                }
                else
                {
                    mf.sharedMesh = _hexMesh;
                    mr.sharedMaterial = _baseTileMat;
                }

                Color startCol = cell.Owner == Faction.Player ? ColPlayerJade
                               : cell.Owner == Faction.Enemy  ? ColEnemyTerracotta
                               : ColNeutralJade;
                _tiles[cell.Coord] = new TileVisual
                {
                    Coord = cell.Coord,
                    Go = go,
                    Renderer = mr,
                    CurrentColor = startCol,
                };
            }
        }

        public void RebuildWalls()
        {
            foreach (var go in _wallObjs) if (go != null) Destroy(go);
            _wallObjs.Clear();
            if (_sim == null) return;

            int edgeIdx = 0;
            var cornerKeys = new HashSet<long>();
            foreach (var w in _sim.Walls)
            {
                HexCoord.EdgeTransform(w.Cell, w.Dir, out float mx, out float mz, out float angRad);
                bool isSouthFront = (w.Dir == 4 || w.Dir == 5);
                var go = new GameObject("WallSeg");
                go.transform.SetParent(_wallRoot, false);
                go.transform.position = new Vector3(mx, 0.20f, mz);
                go.transform.rotation = Quaternion.Euler(0f, angRad * Mathf.Rad2Deg, 0f);
                // v1.0.5 低矮精雕矮垛：南向矮坎 0.56× 优雅托举城内建筑，背面/侧翼 0.88× 勾勒堡垒轮廓绝不拦腰遮挡！
                go.transform.localScale = new Vector3(1f, isSouthFront ? 0.56f : 0.88f, isSouthFront ? 0.74f : 0.86f);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _wallMesh;
                var mr = go.AddComponent<MeshRenderer>();
                Material wMat = w.Faction == Faction.Player ? _wallMat : _enemyWallMat;
                mr.sharedMaterial = wMat;

                // 120° 城墙拐角精巧矮角楼（闭合拐角接缝且零遮挡）
                Vector3 halfDir = new Vector3(Mathf.Cos(angRad), 0f, -Mathf.Sin(angRad)) * 0.50f;
                for (int end = -1; end <= 1; end += 2)
                {
                    float cx = mx + halfDir.x * end;
                    float cz = mz + halfDir.z * end;
                    long key = ((long)Mathf.RoundToInt(cx * 12f) << 24) ^ (Mathf.RoundToInt(cz * 12f) & 0xFFFFFFL) ^ ((long)w.Faction << 50);
                    if (cornerKeys.Add(key))
                    {
                        var post = new GameObject("WallCornerTurret");
                        post.transform.SetParent(_wallRoot, false);
                        post.transform.position = new Vector3(cx, 0.20f, cz);
                        post.transform.localScale = isSouthFront ? new Vector3(0.82f, 0.64f, 0.82f) : new Vector3(0.90f, 0.88f, 0.90f);
                        post.AddComponent<MeshFilter>().sharedMesh = _cornerTurretMesh;
                        post.AddComponent<MeshRenderer>().sharedMaterial = wMat;
                        _wallObjs.Add(post);
                    }
                }

                // 仅在玩家北侧/侧翼城墙每隔 3 段点缀 1 盏精致微缩暖灯珠（克制零光斑过曝，不遮建筑主体！）
                if (w.Faction == Faction.Player && !isSouthFront && (edgeIdx % 3 == 0))
                {
                    var core = new GameObject("LanternBead");
                    core.transform.SetParent(go.transform, false);
                    core.transform.localPosition = new Vector3(0f, 0.39f, 0f);
                    core.transform.rotation = _cam.transform.rotation;
                    core.transform.localScale = new Vector3(0.14f, 0.14f, 1f);
                    core.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
                    core.AddComponent<MeshRenderer>().sharedMaterial = _lanternCoreMat;

                    var lg = new GameObject("AmberLanternHalo");
                    lg.transform.SetParent(go.transform, false);
                    lg.transform.localPosition = new Vector3(0f, 0.40f, 0f);
                    lg.transform.rotation = _cam.transform.rotation;
                    lg.transform.localScale = new Vector3(0.28f, 0.28f, 1f);
                    lg.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
                    lg.AddComponent<MeshRenderer>().sharedMaterial = _lanternMat;
                }

                _wallObjs.Add(go);
                edgeIdx++;
            }
            _lastWallCount = _sim.Walls.Count;
        }

        public void AddTrauma(float amount) => _shakeTrauma = Mathf.Clamp01(_shakeTrauma + amount);

        /// <summary>响应模拟层事件，播双通光学特效与微震屏。</summary>
        public void ProcessEvent(SimEvent ev)
        {
            switch (ev.Kind)
            {
                case SimEventKind.WallRebuilt:
                    RebuildWalls();
                    break;
                case SimEventKind.Built:
                    AddTrauma(0.14f);
                    TriggerBuildRipple(HexCoord.FromWorldXZ(ev.X, ev.Z));
                    SpawnVfx("fx_clash_burst", new Vector3(ev.X, 0.55f, ev.Z), new Vector3(ev.X, 0.65f, ev.Z),
                        0.40f, 0.45f, 1.45f, 140f, false,
                        ev.Rarity >= Rarity.Epic ? new Color(1f, 0.85f, 0.25f, 1f) : new Color(0.75f, 0.96f, 0.82f, 0.9f));
                    for (int d = 0; d < 6; d++)
                    {
                        float a = d * 1.0472f + 0.25f;
                        SpawnDustPuff(new Vector3(ev.X + Mathf.Cos(a) * 0.38f, 0.26f, ev.Z + Mathf.Sin(a) * 0.30f),
                            new Vector3(ev.X + Mathf.Cos(a) * 0.92f, 0.44f, ev.Z + Mathf.Sin(a) * 0.76f), 0.38f, 0.38f, 0.82f);
                    }
                    break;
                case SimEventKind.TileFlipped:
                    var c = HexCoord.FromWorldXZ(ev.X, ev.Z);
                    if (_tiles.TryGetValue(c, out var tv)) tv.FlipBounce = 1.0f;
                    break;
                case SimEventKind.Merged2Star:
                    AddTrauma(0.46f);
                    TriggerBuildRipple(HexCoord.FromWorldXZ(ev.X, ev.Z));
                    TriggerHeroHitStopNear(ev.X, ev.Z, 0.045f);
                    SpawnVfx("fx_merge_dragon", new Vector3(ev.X, 0.38f, ev.Z), new Vector3(ev.X, 0.45f, ev.Z),
                        0.90f, 0.6f, 2.75f, 95f, false, new Color(1f, 0.92f, 0.42f, 1f));
                    SpawnVfx("fx_clash_burst", new Vector3(ev.X, 0.95f, ev.Z), new Vector3(ev.X, 1.25f, ev.Z),
                        0.50f, 0.4f, 2.05f, -120f, false, new Color(1f, 0.96f, 0.65f, 1f));
                    break;
                case SimEventKind.ArrowFired:
                {
                    float dist = Vector2.Distance(new Vector2(ev.X, ev.Z), new Vector2(ev.TargetX, ev.TargetZ));
                    float flight = Mathf.Clamp(dist * 0.085f, 0.14f, 0.34f);
                    SpawnVfx("fx_arrow_bolt", new Vector3(ev.X, 0.85f, ev.Z), new Vector3(ev.TargetX, 0.65f, ev.TargetZ),
                        flight, 0.92f, 0.96f, 0f, true, ev.Faction == Faction.Player ? new Color(0.75f, 1f, 0.85f, 1f) : new Color(1f, 0.68f, 0.56f, 1f));
                    break;
                }
                case SimEventKind.ProjectileHit:
                    SpawnVfx("fx_hero_impact", new Vector3(ev.TargetX, 0.72f, ev.TargetZ), new Vector3(ev.TargetX, 0.86f, ev.TargetZ),
                        0.22f, 0.34f, 0.92f, 180f, false, ev.Faction == Faction.Player ? new Color(0.72f, 1f, 0.82f, 0.95f) : new Color(1f, 0.62f, 0.42f, 0.95f));
                    break;
                case SimEventKind.UnitDied:
                    SpawnDyingUnit(ev);
                    break;
                case SimEventKind.UnitHit:
                {
                    Vector3 fromPos = new Vector3(ev.X, 0.90f, ev.Z);
                    Vector3 hitPos  = new Vector3(ev.TargetX, 0.88f, ev.TargetZ);
                    // 英雄重击 38ms 个人打击顿帧（Supercell 级厚重挥砍打击感！）
                    if (ev.UnitKind == UnitKind.ShuGuanYu || ev.UnitKind == UnitKind.ShuZhaoYun || ev.UnitKind == UnitKind.WeiBoss)
                        TriggerHeroHitStopNear(ev.X, ev.Z, 0.038f);
                    if (ev.UnitKind == UnitKind.ShuGuanYu)
                    {
                        AddTrauma(0.10f);
                        // 武圣关羽：亮底双通翠金青龙偃月刀气 + 精控爆裂星芒（绝不白化遮挡关羽红脸绿袍！）
                        SpawnDualPassVfx("fx_guanyu_cleave", Vector3.Lerp(fromPos, hitPos, 0.52f), hitPos + new Vector3(0f, 0.10f, 0f),
                            0.38f, 0.90f, 1.82f, 38f, true, Color.white);
                        SpawnDualPassVfx("fx_hero_impact", hitPos, hitPos + new Vector3(0f, 0.12f, 0f),
                            0.30f, 0.48f, 1.24f, 140f, false, new Color(0.84f, 1f, 0.86f, 0.88f));
                    }
                    else if (ev.UnitKind == UnitKind.ShuZhaoYun)
                    {
                        AddTrauma(0.12f);
                        // 常山赵云：冰蓝银龙螺旋穿刺枪芒（精准控尺 1.60 保留白马银枪剪影清晰可读！）
                        SpawnDualPassVfx("fx_zhaoyun_dragon", Vector3.Lerp(fromPos, hitPos, 0.45f), hitPos + new Vector3(0f, 0.08f, 0f),
                            0.36f, 0.82f, 1.60f, 0f, true, new Color(0.92f, 0.98f, 1f, 0.95f));
                        SpawnDualPassVfx("fx_hero_impact", hitPos, hitPos + new Vector3(0f, 0.12f, 0f),
                            0.30f, 0.46f, 1.22f, -150f, false, new Color(0.76f, 0.95f, 1f, 0.86f));
                    }
                    else if (ev.UnitKind == UnitKind.WeiBoss)
                    {
                        AddTrauma(0.09f);
                        SpawnDualPassVfx("fx_steel_slash", Vector3.Lerp(fromPos, hitPos, 0.5f), hitPos + new Vector3(0f, 0.10f, 0f),
                            0.38f, 0.85f, 2.10f, -55f, true, new Color(1f, 0.52f, 0.36f, 1f));
                        SpawnDualPassVfx("fx_hero_impact", hitPos, hitPos + new Vector3(0f, 0.12f, 0f),
                            0.32f, 0.50f, 1.45f, 160f, false, new Color(1f, 0.60f, 0.38f, 1f));
                    }
                    else
                    {
                        SpawnDualPassVfx("fx_steel_slash", Vector3.Lerp(fromPos, hitPos, 0.62f), hitPos,
                            0.28f, 0.55f, 1.25f, 35f, true, ev.Faction == Faction.Player ? new Color(1f, 0.96f, 0.72f, 0.96f) : new Color(1f, 0.70f, 0.54f, 0.96f));
                        SpawnVfx("fx_hero_impact", hitPos, hitPos + new Vector3(0f, 0.10f, 0f),
                            0.24f, 0.36f, 1.00f, 190f, false, new Color(1f, 0.88f, 0.48f, 0.90f));
                    }
                    break;
                }
                case SimEventKind.HeroSkillCast:
                {
                    Vector3 fromPos = new Vector3(ev.X, 0.92f, ev.Z);
                    Vector3 hitPos  = new Vector3(ev.TargetX, 0.88f, ev.TargetZ);
                    AddTrauma(ev.SkillKind == HeroSkillKind.UnrivaledHalberd || ev.SkillKind == HeroSkillKind.ChibiFirestorm ? 0.24f : 0.14f);
                    TriggerHeroHitStopNear(ev.X, ev.Z, 0.042f);
                    switch (ev.SkillKind)
                    {
                        case HeroSkillKind.QinglongCleave:
                            SpawnDualPassVfx("fx_guanyu_cleave", Vector3.Lerp(fromPos, hitPos, 0.45f), hitPos + new Vector3(0f, 0.15f, 0f),
                                0.46f, 1.05f, 2.35f, 45f, true, Color.white);
                            SpawnDualPassVfx("fx_hero_impact", hitPos, hitPos + new Vector3(0f, 0.14f, 0f),
                                0.36f, 0.55f, 1.55f, 160f, false, new Color(0.70f, 1f, 0.82f, 0.95f));
                            break;
                        case HeroSkillKind.DragonPierce:
                            SpawnDualPassVfx("fx_zhaoyun_dragon", fromPos, hitPos + new Vector3(0f, 0.12f, 0f),
                                0.44f, 0.95f, 2.25f, 0f, true, new Color(0.86f, 0.96f, 1f, 1f));
                            SpawnDualPassVfx("fx_hero_impact", hitPos, hitPos + new Vector3(0f, 0.14f, 0f),
                                0.34f, 0.50f, 1.48f, -180f, false, new Color(0.68f, 0.94f, 1f, 0.95f));
                            break;
                        case HeroSkillKind.UnrivaledHalberd:
                            SpawnDualPassVfx("fx_skill_crimson_cleave", fromPos, fromPos + new Vector3(0f, 0.18f, 0.15f),
                                0.52f, 1.15f, 2.75f, 125f, false, Color.white);
                            SpawnDualPassVfx("fx_hero_impact", hitPos, hitPos + new Vector3(0f, 0.18f, 0f),
                                0.42f, 0.65f, 1.85f, -150f, false, new Color(1f, 0.52f, 0.34f, 0.96f));
                            break;
                        case HeroSkillKind.ChibiFirestorm:
                            SpawnDualPassVfx("fx_skill_firestorm", hitPos + new Vector3(0f, 0.45f, 0f), hitPos + new Vector3(0f, 0.10f, 0f),
                                0.62f, 0.72f, 2.55f, 75f, false, Color.white);
                            SpawnVfx("fx_chibi_fire", hitPos, hitPos + new Vector3(0f, 0.25f, 0f),
                                0.52f, 0.85f, 2.10f, -60f, false, new Color(1f, 0.72f, 0.36f, 0.90f));
                            break;
                        case HeroSkillKind.FrostThunderNova:
                            SpawnDualPassVfx("fx_skill_frostnova", hitPos, hitPos + new Vector3(0f, 0.12f, 0f),
                                0.64f, 0.68f, 2.65f, -65f, false, Color.white);
                            SpawnVfx("fx_hero_impact", hitPos, hitPos + new Vector3(0f, 0.18f, 0f),
                                0.38f, 0.55f, 1.65f, 140f, false, new Color(0.62f, 0.92f, 1f, 0.92f));
                            break;
                        case HeroSkillKind.SiegeRoar:
                            SpawnDualPassVfx("fx_skill_crimson_cleave", Vector3.Lerp(fromPos, hitPos, 0.5f), hitPos,
                                0.44f, 0.85f, 2.10f, -40f, true, new Color(1f, 0.86f, 0.46f, 1f));
                            SpawnVfx("fx_clash_burst", hitPos, hitPos + new Vector3(0f, 0.16f, 0f),
                                0.40f, 0.55f, 1.75f, 150f, false, new Color(1f, 0.80f, 0.34f, 0.96f));
                            break;
                        case HeroSkillKind.JadeSanctuary:
                        case HeroSkillKind.LotusHeal:
                            Color auraC = ev.SkillKind == HeroSkillKind.LotusHeal ? new Color(1f, 0.76f, 0.90f, 0.96f) : Color.white;
                            SpawnDualPassVfx("fx_skill_shield_sanctuary", fromPos + new Vector3(0f, -0.35f, 0f), fromPos + new Vector3(0f, 0.22f, 0f),
                                0.68f, 0.82f, 2.25f, 45f, false, auraC);
                            break;
                    }
                    break;
                }
                case SimEventKind.LandmarkCaptured:
                    AddTrauma(0.36f);
                    Color lCol = ev.Faction == Faction.Player ? new Color(0.28f, 1.0f, 0.64f, 1f) : new Color(1.0f, 0.36f, 0.24f, 1f);
                    SpawnVfx("fx_merge_dragon", new Vector3(ev.X, 0.45f, ev.Z), new Vector3(ev.X, 0.65f, ev.Z),
                        0.85f, 0.6f, 3.1f, 80f, false, lCol);
                    SpawnVfx("fx_hero_impact", new Vector3(ev.X, 0.95f, ev.Z), new Vector3(ev.X, 1.35f, ev.Z),
                        0.50f, 0.5f, 2.2f, -120f, false, new Color(1f, 0.92f, 0.45f, 1f));
                    break;
                case SimEventKind.UltimateCast:
                    AddTrauma(0.78f);
                    bool pCast = ev.Faction == Faction.Player;
                    if (pCast && ev.ArtifactId != ArtifactId.ChibiFireship)
                    {
                        SpawnArtifactUltimateVfx(ev.ArtifactId);
                        break;
                    }
                    // 真·赤壁火船 5 艘 V 字烈焰战船编队冲锋前线（彻底告别旋转橙圆，呈现史诗级火攻压迫感！）
                    for (int k = -2; k <= 2; k++)
                    {
                        float x = k * 1.72f;
                        float zStagger = Mathf.Abs(k) * 0.72f;
                        float zStart = pCast ? (-3.2f - zStagger) : (3.2f + zStagger);
                        float zEnd   = pCast ? (5.2f - zStagger * 0.4f) : (-5.2f + zStagger * 0.4f);
                        SpawnWarshipVfx(new Vector3(x, 1.25f, zStart), new Vector3(x, 1.32f, zEnd), 1.25f, 2.45f, pCast);
                        // 船尾烈焰火浪尾迹
                        SpawnVfx("fx_chibi_fire",
                            new Vector3(x, 0.72f, zStart - (pCast ? 0.6f : -0.6f)),
                            new Vector3(x, 0.88f, zEnd - (pCast ? 1.2f : -1.2f)),
                            1.05f, 1.05f, 2.45f, 55f * (k % 2 == 0 ? 1 : -1), false,
                            new Color(1f, 0.48f, 0.14f, 0.78f));
                    }
                    break;
                case SimEventKind.BuildingDestroyed:
                    AddTrauma(0.38f);
                    SpawnVfx("fx_hero_impact", new Vector3(ev.X, 0.72f, ev.Z), new Vector3(ev.X, 1.05f, ev.Z),
                        0.48f, 0.65f, 2.35f, 110f, false, new Color(1f, 0.84f, 0.38f, 1f));
                    SpawnVfx("fx_chibi_fire", new Vector3(ev.X, 0.65f, ev.Z), new Vector3(ev.X, 0.95f, ev.Z),
                        0.55f, 0.6f, 2.1f, 120f, false, new Color(1f, 0.65f, 0.25f, 1f));
                    break;
            }
        }

        /// <summary>game-vfx-pipeline 亮底双通渲染：AlphaBlend 反预乘主层保 100% 浓烈色彩 + Additive 辉光辅层给流光余韵！</summary>
        void SpawnDualPassVfx(string texKey, Vector3 startPos, Vector3 endPos, float dur, float s0, float s1, float spin, bool isProj, Color col)
        {
            if (!_textures.TryGetValue(texKey, out var tex) || _vfxList.Count > 52) return;
            Quaternion baseRot = _cam.transform.rotation;
            if (isProj)
            {
                Vector3 dir = endPos - startPos;
                float ang = Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg;
                baseRot = _cam.transform.rotation * Quaternion.Euler(0f, 0f, ang * 0.65f);
            }
            // Pass 1: AlphaBlend 高饱和核心层（日光青瓷六边形地板上 100% 锐利不发白！）
            var coreGo = new GameObject("VfxCore_" + texKey);
            coreGo.transform.SetParent(_vfxRoot, false);
            coreGo.transform.position = startPos;
            coreGo.transform.rotation = baseRot;
            coreGo.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            var coreMr = coreGo.AddComponent<MeshRenderer>();
            var coreMat = new Material(_baseSpriteMat) { mainTexture = tex };
            coreMat.SetColor("_Color", col);
            coreMat.SetFloat("_GoldRim", 0.22f);
            coreMat.renderQueue = 3160;
            coreMr.sharedMaterial = coreMat;
            _vfxList.Add(new VfxInstance
            {
                Go = coreGo, Rend = coreMr, Mat = coreMat,
                StartPos = startPos, EndPos = endPos,
                Age = 0f, Duration = dur, StartScale = s0, EndScale = s1,
                SpinSpeed = spin, IsProjectile = isProj, IsWarship = true, BaseColor = col
            });
            // Pass 2: 柔和 Additive 辉光流光外晕层（0.32 透明度保鲜艳冰蓝/翠金不发白过曝！）
            Color glowCol = new Color(col.r, col.g, col.b, 0.32f);
            var glowGo = new GameObject("VfxGlow_" + texKey);
            glowGo.transform.SetParent(_vfxRoot, false);
            glowGo.transform.position = startPos + new Vector3(0f, 0.04f, 0f);
            glowGo.transform.rotation = baseRot;
            glowGo.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            var glowMr = glowGo.AddComponent<MeshRenderer>();
            var glowMat = new Material(_baseVfxAddMat) { mainTexture = tex };
            glowMat.SetColor("_Color", glowCol);
            glowMat.renderQueue = 3165;
            glowMr.sharedMaterial = glowMat;
            _vfxList.Add(new VfxInstance
            {
                Go = glowGo, Rend = glowMr, Mat = glowMat,
                StartPos = startPos + new Vector3(0f, 0.04f, 0f), EndPos = endPos + new Vector3(0f, 0.04f, 0f),
                Age = 0f, Duration = dur, StartScale = s0 * 1.18f, EndScale = s1 * 1.18f,
                SpinSpeed = spin, IsProjectile = isProj, IsWarship = false, BaseColor = glowCol
            });
        }

        void SpawnVfx(string texKey, Vector3 startPos, Vector3 endPos, float dur, float s0, float s1, float spin, bool isProj, Color col)
        {
            if (!_textures.TryGetValue(texKey, out var tex) || _vfxList.Count > 45) return;
            var go = new GameObject("Vfx_" + texKey);
            go.transform.SetParent(_vfxRoot, false);
            go.transform.position = startPos;
            go.transform.rotation = _cam.transform.rotation;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _centerQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(_baseVfxAddMat) { mainTexture = tex };
            mat.SetColor("_Color", col);
            mr.sharedMaterial = mat;

            if (isProj)
            {
                Vector3 dir = endPos - startPos;
                float ang = Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg;
                go.transform.rotation = _cam.transform.rotation * Quaternion.Euler(0f, 0f, ang * 0.65f);
            }

            _vfxList.Add(new VfxInstance
            {
                Go = go, Rend = mr, Mat = mat,
                StartPos = startPos, EndPos = endPos,
                Age = 0f, Duration = dur,
                StartScale = s0, EndScale = s1,
                SpinSpeed = spin, IsProjectile = isProj, IsWarship = false, BaseColor = col
            });
        }

        void SpawnWarshipVfx(Vector3 startPos, Vector3 endPos, float dur, float scale, bool northward)
        {
            string key = _textures.ContainsKey("vfx_fireship_warship") ? "vfx_fireship_warship" : "fx_chibi_fire";
            if (!_textures.TryGetValue(key, out var tex)) return;
            var go = new GameObject("Vfx_RedCliffWarship");
            go.transform.SetParent(_vfxRoot, false);
            go.transform.position = startPos;
            go.transform.rotation = _cam.transform.rotation * Quaternion.Euler(0f, 0f, northward ? 0f : 180f);
            go.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(_baseSpriteMat) { mainTexture = tex };
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_GoldRim", 0.68f);
            mat.renderQueue = 3150;
            mr.sharedMaterial = mat;

            _vfxList.Add(new VfxInstance
            {
                Go = go, Rend = mr, Mat = mat,
                StartPos = startPos, EndPos = endPos,
                Age = 0f, Duration = dur,
                StartScale = scale * 0.85f, EndScale = scale * 1.15f,
                SpinSpeed = 0f, IsProjectile = false, IsWarship = true, BaseColor = Color.white
            });
        }

        /// <summary>6 件主公宝物各自专属全场华丽 3D 光学特效（告别千篇一律，每件宝物都有标志性视觉奇观！）。</summary>
        void SpawnArtifactUltimateVfx(ArtifactId aid)
        {
            if (_sim == null) return;
            switch (aid)
            {
                case ArtifactId.QingnangWood:
                    // 青囊灵木：全军友方建筑与前排齐放翡翠回春光柱 + 莲华扩散波！
                    for (int i = 0; i < _sim.Buildings.Count; i++)
                    {
                        var b = _sim.Buildings[i];
                        if (b.Faction != Faction.Player) continue;
                        b.Coord.ToWorldXZ(out float bx, out float bz);
                        SpawnVfx("fx_merge_dragon", new Vector3(bx, 0.42f, bz), new Vector3(bx, 0.92f, bz),
                            1.10f, 0.6f, 2.4f, 65f, false, new Color(0.28f, 1.0f, 0.64f, 0.96f));
                    }
                    SpawnDualPassVfx("icon_artifact_wood", new Vector3(0f, 1.8f, -0.5f), new Vector3(0f, 2.3f, -0.5f),
                        1.20f, 1.2f, 2.8f, 0f, false, new Color(0.88f, 1f, 0.92f, 1f));
                    break;
                case ArtifactId.QimenTeleport:
                    // 奇门遁甲：敌方前线绽放青金八卦星门空降 2★ 奇兵！
                    for (int k = -1; k <= 1; k++)
                    {
                        float x = k * 1.65f;
                        SpawnVfx("fx_merge_dragon", new Vector3(x, 0.45f, 2.2f), new Vector3(x, 0.65f, 2.2f),
                            1.15f, 0.5f, 2.8f, -140f, false, new Color(0.35f, 0.92f, 1.0f, 1f));
                    }
                    SpawnDualPassVfx("icon_artifact_qimen", new Vector3(0f, 1.8f, 1.6f), new Vector3(0f, 2.1f, 1.6f),
                        1.15f, 1.1f, 2.7f, 90f, false, Color.white);
                    break;
                case ArtifactId.CharmScheme:
                    // 连环美人计：绯红金扇魅惑涟漪席卷敌军阵地，策反倒戈！
                    for (int k = -1; k <= 1; k++)
                    {
                        SpawnVfx("fx_hero_impact", new Vector3(k * 1.5f, 0.9f, 1.2f), new Vector3(k * 1.5f, 1.5f, 1.2f),
                            1.0f, 0.7f, 2.6f, 120f, false, new Color(1.0f, 0.42f, 0.68f, 0.95f));
                    }
                    SpawnDualPassVfx("icon_artifact_charm", new Vector3(0f, 1.7f, 0.8f), new Vector3(0f, 2.2f, 0.8f),
                        1.20f, 1.1f, 2.8f, -12f, false, Color.white);
                    break;
                case ArtifactId.ZhugeThunderDrum:
                    // 诸葛雷鼓：全场我方兵营轰出雷霆金波，攻速暴击瞬间拉满！
                    for (int i = 0; i < _sim.Buildings.Count; i++)
                    {
                        var b = _sim.Buildings[i];
                        if (b.Faction != Faction.Player || b.Kind != BuildingKind.Barracks) continue;
                        b.Coord.ToWorldXZ(out float bx, out float bz);
                        SpawnVfx("fx_clash_burst", new Vector3(bx, 0.65f, bz), new Vector3(bx, 1.05f, bz),
                            0.95f, 0.6f, 2.5f, 160f, false, new Color(1.0f, 0.86f, 0.28f, 1f));
                    }
                    SpawnDualPassVfx("icon_artifact_drum", new Vector3(0f, 1.7f, -0.8f), new Vector3(0f, 2.1f, -0.8f),
                        1.15f, 1.2f, 2.8f, 0f, false, Color.white);
                    break;
                case ArtifactId.ImperialSeal:
                    // 传国玉玺：受命于天巨玺镇压中线，赤金龙气震荡全屏！
                    SpawnVfx("fx_merge_dragon", new Vector3(0f, 0.5f, 0.4f), new Vector3(0f, 0.8f, 0.4f),
                        1.30f, 1.0f, 5.2f, 70f, false, new Color(1.0f, 0.88f, 0.28f, 1f));
                    SpawnDualPassVfx("icon_artifact_seal", new Vector3(0f, 2.6f, 0.4f), new Vector3(0f, 1.2f, 0.4f),
                        1.25f, 2.6f, 2.2f, 0f, false, Color.white);
                    break;
            }
        }

        public void SyncVisuals(float dt)
        {
            if (_sim == null) return;
            if (_sim.Walls.Count != _lastWallCount) RebuildWalls();

            UpdateCameraShake(dt);
            SyncTiles(dt);
            SyncLandmarkBeacon();
            SyncTokens(dt);
            SyncEnemyMarkers();
            SyncMergeLinks();
            SyncBuildings(dt);
            SyncUnits(dt);
            UpdateDyingUnits(dt);
            UpdateVfx(dt);
        }

        /// <summary>1:1 对标《占城大师》红方前沿暗纹扩建标记：让玩家直观预判敌军下一座建筑的扩张方向！</summary>
        void SyncEnemyMarkers()
        {
            if (!_showTokens || _sim == null) return;
            var alive = new HashSet<HexCoord>();
            foreach (var kv in _sim.Grid)
            {
                var cell = kv.Value;
                if (cell.EnemyOffer == SlotOfferKind.None || cell.Building != null) continue;
                alive.Add(kv.Key);
                if (!_enemyMarkers.ContainsKey(kv.Key))
                {
                    cell.Coord.ToWorldXZ(out float wx, out float wz);
                    var g = new GameObject($"EMark_{kv.Key.Q}_{kv.Key.R}");
                    g.transform.SetParent(_enemyMarkerRoot, false);
                    g.transform.position = new Vector3(wx, 0.24f, wz);
                    g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    g.transform.localScale = new Vector3(0.62f, 0.62f, 1f);
                    g.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
                    g.AddComponent<MeshRenderer>().sharedMaterial = _enemyMarkerMat;
                    _enemyMarkers[kv.Key] = g;
                }
            }
            var del = new List<HexCoord>();
            foreach (var kv in _enemyMarkers)
            {
                if (!alive.Contains(kv.Key))
                {
                    if (kv.Value != null) Destroy(kv.Value);
                    del.Add(kv.Key);
                }
            }
            foreach (var k in del) _enemyMarkers.Remove(k);
        }

        void UpdateCameraShake(float dt)
        {
            if (_cam == null) return;
            // 弹簧阻尼丝滑拖屏与自动居中回弹（告别生硬硬跳）
            float smooth = 1f - Mathf.Exp(-Mathf.Max(0.001f, dt) * 14f);
            _camPanOffset = Vector2.Lerp(_camPanOffset, _camPanTarget, smooth);
            if (_shakeTrauma > 0f)
            {
                _shakeTrauma = Mathf.Max(0f, _shakeTrauma - dt * 1.9f);
                float mag = _shakeTrauma * _shakeTrauma * 0.36f;
                float ox = (Mathf.PerlinNoise(Time.unscaledTime * 35f, 1.3f) - 0.5f) * mag;
                float oz = (Mathf.PerlinNoise(4.7f, Time.unscaledTime * 35f) - 0.5f) * mag;
                _cam.transform.position = _camBasePos + new Vector3(_camPanOffset.x + ox, 0f, _camPanOffset.y + oz + _camZOffset);
            }
            else
            {
                _cam.transform.position = _camBasePos + new Vector3(_camPanOffset.x, 0f, _camPanOffset.y + _camZOffset);
            }
        }

        /// <summary>为每一对可触发【合营 2★】的相邻同种兵营铺设 3D 双格金环 + 鎏金能量光束直连，彻底杜绝看不清哪两座合营！</summary>
        void SyncMergeLinks()
        {
            if (!_showTokens || _sim == null) return;
            int need = _sim.MergePairs.Count;
            while (_mergeLinks.Count < need)
            {
                var root = new GameObject($"MergeLink_{_mergeLinks.Count}");
                root.transform.SetParent(_mergeLinkRoot, false);

                Transform MakeRing(string n)
                {
                    var g = new GameObject(n);
                    g.transform.SetParent(root.transform, false);
                    g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    g.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
                    g.AddComponent<MeshRenderer>().sharedMaterial = _mergeRingMat;
                    return g.transform;
                }

                var beam = new GameObject("GoldBeam");
                beam.transform.SetParent(root.transform, false);
                beam.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                beam.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
                beam.AddComponent<MeshRenderer>().sharedMaterial = _mergeBeamMat;

                _mergeLinks.Add(new MergeLinkVisual
                {
                    Root = root,
                    RingA = MakeRing("RingA"),
                    RingB = MakeRing("RingB"),
                    Beam = beam.transform,
                });
            }

            float pulse = 1.0f + 0.12f * Mathf.Sin(Time.time * 6.2f);
            for (int i = 0; i < _mergeLinks.Count; i++)
            {
                var ml = _mergeLinks[i];
                bool active = i < need;
                ml.Root.SetActive(active);
                if (!active) continue;

                var pair = _sim.MergePairs[i];
                pair.Primary.ToWorldXZ(out float x1, out float z1);
                pair.Secondary.ToWorldXZ(out float x2, out float z2);

                ml.RingA.position = new Vector3(x1, 0.27f, z1);
                ml.RingA.localScale = new Vector3(1.42f * pulse, 1.42f * pulse, 1f);
                ml.RingB.position = new Vector3(x2, 0.27f, z2);
                ml.RingB.localScale = new Vector3(1.42f * pulse, 1.42f * pulse, 1f);

                float dx = x2 - x1;
                float dz = z2 - z1;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                float yaw = -Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
                ml.Beam.position = new Vector3((x1 + x2) * 0.5f, 0.36f, (z1 + z2) * 0.5f);
                ml.Beam.rotation = Quaternion.Euler(90f, yaw, 0f);
                ml.Beam.localScale = new Vector3(Mathf.Max(0.4f, dist * 1.02f), 0.26f * pulse, 1f);
            }
        }

        void SyncTiles(float dt)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.4f);
            foreach (var kv in _tiles)
            {
                var tv = kv.Value;
                if (!_sim.Grid.TryGetValue(kv.Key, out var cell)) continue;
                if (cell.Kind == TileKind.Bridge) continue;

                Color target = cell.Owner == Faction.Player ? ColPlayerJade
                             : cell.Owner == Faction.Enemy  ? ColEnemyTerracotta
                             : ColNeutralJade;
                tv.CurrentColor = Color.Lerp(tv.CurrentColor, target, dt > 0f ? Mathf.Min(1f, dt * 8f) : 1f);

                if (tv.FlipBounce > 0f)
                {
                    tv.FlipBounce = Mathf.Max(0f, tv.FlipBounce - dt * 2.8f);
                    float yHop = Mathf.Sin(tv.FlipBounce * Mathf.PI) * 0.24f;
                    tv.Go.transform.position = new Vector3(tv.Go.transform.position.x, yHop, tv.Go.transform.position.z);
                }
                else if (tv.Go.transform.position.y != 0f)
                {
                    tv.Go.transform.position = new Vector3(tv.Go.transform.position.x, 0f, tv.Go.transform.position.z);
                }

                bool canBuild = cell.PlayerOffer != SlotOfferKind.None;
                bool affordable = canBuild && _sim.PlayerGold >= GameDefs.OfferCost(cell.PlayerOffer);

                _mpb.Clear();
                _mpb.SetColor("_Color", tv.CurrentColor);
                // 柔和翡翠占领光晕（修复 P2-B：保留 3D 青瓷砖倒角层次，绝不过曝成荧光青！）
                _mpb.SetFloat("_CaptureGlow", cell.CaptureFlashTimer * 0.46f);
                _mpb.SetColor("_HighlightColor", cell.Owner == Faction.Player ? ColJadePulse : ColEnemyPulse);
                _mpb.SetFloat("_BuildableGlow", affordable ? (0.42f + 0.48f * pulse) : (canBuild ? 0.14f : 0f));
                tv.Renderer.SetPropertyBlock(_mpb);
            }
        }

        void SyncTokens(float dt)
        {
            var alive = new HashSet<HexCoord>();
            float bob = Mathf.Sin(Time.time * 3.1f) * 0.045f;

            foreach (var kv in _sim.Grid)
            {
                var cell = kv.Value;
                if (cell.PlayerOffer == SlotOfferKind.None || cell.Building != null) continue;
                alive.Add(kv.Key);

                if (!_tokens.TryGetValue(kv.Key, out var tv) || tv.Offer != cell.PlayerOffer)
                {
                    if (tv != null && tv.Root != null) Destroy(tv.Root);
                    tv = CreateTokenVisual(cell);
                    _tokens[kv.Key] = tv;
                }

                bool afford = _sim.PlayerGold >= GameDefs.OfferCost(cell.PlayerOffer);
                // 1:1 对标《占城大师》：所有前沿令牌保持清晰饱满轮廓，用下方红/白金价格精准区分买得起，绝不再灰糊成幽灵！
                float sc = afford ? (0.88f + bob * 0.38f) : 0.76f;
                float shakeX = 0f;
                Color tint = afford ? Color.white : new Color(0.86f, 0.87f, 0.88f, 0.94f);
                if (tv.DenyShake > 0f)
                {
                    tv.DenyShake = Mathf.Max(0f, tv.DenyShake - dt * 3.8f);
                    shakeX = Mathf.Sin(tv.DenyShake * Mathf.PI * 6f) * 0.14f * tv.DenyShake;
                    tint = Color.Lerp(tint, new Color(1f, 0.48f, 0.44f, 1f), tv.DenyShake * 0.7f);
                }
                tv.Tf.localPosition = new Vector3(shakeX, 0f, 0f);
                tv.Tf.localScale = new Vector3(sc * tv.Aspect, sc, 1f);
                tv.Mat.SetColor("_Color", tint);
                tv.Mat.SetFloat("_GoldRim", (afford && cell.PlayerOffer == SlotOfferKind.Barracks250) ? 0.72f : (afford ? 0.18f : 0f));
            }

            var toRemove = new List<HexCoord>();
            foreach (var kv in _tokens)
            {
                if (!alive.Contains(kv.Key))
                {
                    if (kv.Value.Root != null) Destroy(kv.Value.Root);
                    toRemove.Add(kv.Key);
                }
            }
            foreach (var k in toRemove) _tokens.Remove(k);
        }

        TokenVisual CreateTokenVisual(HexCell cell)
        {
            cell.Coord.ToWorldXZ(out float wx, out float wz);
            var root = new GameObject($"Tok_{cell.Coord.Q}_{cell.Coord.R}");
            root.transform.SetParent(_tokenRoot, false);
            // 贴地坐落 y=0.232 + 扎实接地投影，令前沿令牌牢牢“粘在地砖上”不漂浮！
            root.transform.position = new Vector3(wx, 0.232f, wz + 0.11f);

            var tsh = new GameObject("TokShadow");
            tsh.transform.SetParent(root.transform, false);
            tsh.transform.localPosition = new Vector3(0.05f, -0.008f, -0.05f);
            tsh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            tsh.transform.localScale = new Vector3(0.92f, 0.72f, 1f);
            tsh.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            tsh.AddComponent<MeshRenderer>().sharedMaterial = _shadowMat;

            var spr = new GameObject("Icon");
            spr.transform.SetParent(root.transform, false);
            spr.transform.rotation = _cam.transform.rotation;
            spr.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            var mr = spr.AddComponent<MeshRenderer>();

            string key = cell.PlayerOffer == SlotOfferKind.Mystery25   ? "tok_mystery"
                       : cell.PlayerOffer == SlotOfferKind.Granary50   ? "tok_mine"
                       : cell.PlayerOffer == SlotOfferKind.Tower50     ? "tok_tower"
                       : cell.PlayerOffer == SlotOfferKind.Barracks250 ? (_textures.ContainsKey("tok_barracks_250") ? "tok_barracks_250" : "tok_barracks")
                       : cell.PlayerOffer == SlotOfferKind.Barracks100 ? (_textures.ContainsKey("tok_barracks_100") ? "tok_barracks_100" : "tok_barracks")
                       : "tok_barracks";
            var mat = new Material(_baseSpriteMat);
            float aspect = 1f;
            if (_textures.TryGetValue(key, out var tex))
            {
                mat.mainTexture = tex;
                aspect = tex.width / (float)Mathf.Max(1, tex.height);
            }
            mr.sharedMaterial = mat;

            return new TokenVisual { Coord = cell.Coord, Offer = cell.PlayerOffer, Root = root, Rend = mr, Mat = mat, Tf = spr.transform, Aspect = aspect };
        }

        void SyncBuildings(float dt)
        {
            var aliveIds = new HashSet<int>();
            foreach (var b in _sim.Buildings)
            {
                aliveIds.Add(b.Id);
                if (!_buildings.TryGetValue(b.Id, out var bv) || bv.StarLevel != b.StarLevel)
                {
                    if (bv != null && bv.Root != null) Destroy(bv.Root);
                    bv = CreateBuildingVisual(b);
                    _buildings[b.Id] = bv;
                }

                // v0.7.0 建筑重落挤压弹性动效（从空落定 → 1.20×0.84 压扁 → 优雅回弹 1.00！）
                float sx = 1f, sy = 1f, dropY = 0f;
                if (b.SpawnAnim > 0f)
                {
                    float p = 1f - b.SpawnAnim; // 0 -> 1
                    if (p < 0.25f)
                    {
                        float k = p / 0.25f;
                        dropY = Mathf.Lerp(0.46f, 0f, k * k);
                        sx = Mathf.Lerp(0.86f, 1.04f, k);
                        sy = Mathf.Lerp(1.14f, 0.96f, k);
                    }
                    else if (p < 0.58f)
                    {
                        float k = (p - 0.25f) / 0.33f;
                        float sq = Mathf.Sin(k * Mathf.PI);
                        sx = 1f + sq * 0.20f;
                        sy = 1f - sq * 0.16f;
                    }
                    else
                    {
                        float k = (p - 0.58f) / 0.42f;
                        float bounce = Mathf.Sin(k * Mathf.PI) * 0.06f;
                        sx = 1f - bounce * 0.5f;
                        sy = 1f + bounce;
                    }
                }
                float breath = 1f + Mathf.Sin(Time.time * 2.2f + b.Id) * 0.010f;
                // v1.0.6 建筑居中坐实于 3D 庭院石台基顶面（前缘 z=-0.50 对齐石台前檐，彻底消除空台基与悬浮感！）
                float plinthTopY = b.StarLevel >= 3 ? 0.095f : (b.StarLevel >= 2 ? 0.068f : 0.042f);
                float baseScale = b.Kind == BuildingKind.Citadel ? 1.82f
                                : b.StarLevel >= 3 ? 1.84f
                                : b.StarLevel >= 2 ? 1.68f
                                : b.Kind == BuildingKind.Tower ? 1.72f
                                : b.Kind == BuildingKind.Granary ? 1.50f : 1.54f;
                bv.SpriteTf.localPosition = new Vector3(0f, plinthTopY - 0.012f + dropY, -0.50f);
                bv.SpriteTf.localScale = new Vector3(baseScale * bv.Aspect * sx, baseScale * sy * breath, 1f);

                bv.SpriteMat.SetFloat("_Flash", Mathf.Min(0.42f, b.HitFlash * 0.42f));
                bv.SpriteMat.SetFloat("_GoldRim", b.StarLevel >= 3 ? 0.68f : (b.StarLevel >= 2 ? 0.36f : 0f));

                // 血条（仅实际受损超过 7% 时显现，杜绝微弱全局擦伤让满城泛起杂乱绿条！）
                float hpRatio = Mathf.Clamp01(b.Hp / Mathf.Max(1f, b.MaxHp));
                bool showHp = hpRatio < 0.93f;
                if (bv.HpBarGo.activeSelf != showHp) bv.HpBarGo.SetActive(showHp);
                if (showHp) bv.HpFill.localScale = new Vector3(Mathf.Max(0.02f, hpRatio), 1f, 1f);

                // 生产进度条（绿金细条位于建筑脚底前沿）
                if (bv.ProgRing != null)
                {
                    float pr = b.Progress01;
                    bv.ProgRing.localScale = new Vector3(Mathf.Max(0.02f, pr), 1f, 1f);
                }
            }

            var toDel = new List<int>();
            foreach (var kv in _buildings)
            {
                if (!aliveIds.Contains(kv.Key))
                {
                    if (kv.Value.Root != null) Destroy(kv.Value.Root);
                    toDel.Add(kv.Key);
                }
            }
            foreach (var id in toDel) _buildings.Remove(id);
        }

        BuildingVisual CreateBuildingVisual(BuildingState b)
        {
            b.Coord.ToWorldXZ(out float wx, out float wz);
            var root = new GameObject($"Bld_{b.Id}_{b.Kind}");
            root.transform.SetParent(_bldRoot, false);
            // 锚点严丝合缝贴合六边形瓷砖顶面 y=0.22！
            root.transform.position = new Vector3(wx, 0.22f, wz);

            // 1. 方向性凝实接地 Contact AO 阴影（贴合石台基并向右下方微偏，呼应左上摄影棚暖光，彻底“粘在地上”！）
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(root.transform, false);
            sh.transform.localPosition = new Vector3(0.11f, 0.008f, -0.09f);
            sh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float shSc = b.StarLevel >= 3 ? 1.66f : (b.StarLevel >= 2 ? 1.56f : 1.46f);
            sh.transform.localScale = new Vector3(shSc, shSc * 0.86f, 1f);
            sh.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            sh.AddComponent<MeshRenderer>().sharedMaterial = _shadowMat;

            // 2. 3D 实心石砌六边形庭院基座（按品质/星阶变色加高，物理承托建筑底座零悬浮！）
            var plinth = new GameObject("GroundedPlinth");
            plinth.transform.SetParent(root.transform, false);
            plinth.transform.localPosition = Vector3.zero;
            float pH = b.StarLevel >= 3 ? 1.28f : (b.StarLevel >= 2 ? 0.92f : 0.56f);
            float pR = b.StarLevel >= 3 ? 1.06f : (b.StarLevel >= 2 ? 1.02f : 0.96f);
            plinth.transform.localScale = new Vector3(pR, pH, pR);
            plinth.AddComponent<MeshFilter>().sharedMesh = _plinthMesh;
            plinth.AddComponent<MeshRenderer>().sharedMaterial = ResolvePlinthMaterial(b);

            // 2B. 2★/3★ 升阶建筑前庭侧翼实心 3D 鎏金战旗 + 3★ 贴地金龙光环（一眼区分 1★/2★/3★ 建筑等级！）
            if (b.StarLevel >= 2 && b.Faction == Faction.Player)
            {
                float py = b.StarLevel >= 3 ? 0.095f : 0.068f;
                Vector3[] bannerPts = b.StarLevel >= 3
                    ? new[] { new Vector3(-0.68f, py, -0.24f), new Vector3(0.68f, py, -0.24f), new Vector3(-0.56f, py, 0.28f), new Vector3(0.56f, py, 0.28f) }
                    : new[] { new Vector3(-0.66f, py, -0.22f), new Vector3(0.66f, py, -0.22f) };
                for (int k = 0; k < bannerPts.Length; k++)
                {
                    var bn = new GameObject($"StarBanner_{k}");
                    bn.transform.SetParent(root.transform, false);
                    bn.transform.localPosition = bannerPts[k];
                    bn.transform.localRotation = Quaternion.Euler(0f, (k % 2 == 0) ? -18f : 162f, 0f);
                    float bs = b.StarLevel >= 3 ? 0.94f : 0.80f;
                    bn.transform.localScale = new Vector3(bs, bs, bs);
                    bn.AddComponent<MeshFilter>().sharedMesh = _bannerMesh;
                    bn.AddComponent<MeshRenderer>().sharedMaterial = _bannerMat;
                }
                if (b.StarLevel >= 3)
                {
                    var aura = new GameObject("Star3FloorAura");
                    aura.transform.SetParent(root.transform, false);
                    aura.transform.localPosition = new Vector3(0f, 0.018f, 0f);
                    aura.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    aura.transform.localScale = new Vector3(1.56f, 1.56f, 1f);
                    aura.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
                    aura.AddComponent<MeshRenderer>().sharedMaterial = _mergeRingMat;
                }
            }

            // 3. 高精度 6 大兵种差异化建筑立面（居中坐实于 3D 石砌台基顶面，零缝隙零漂浮！）
            var spr = new GameObject("Sprite");
            spr.transform.SetParent(root.transform, false);
            float plinthTopY = b.StarLevel >= 3 ? 0.095f : (b.StarLevel >= 2 ? 0.068f : 0.042f);
            spr.transform.localPosition = new Vector3(0f, plinthTopY - 0.012f, -0.50f);
            spr.transform.rotation = _cam.transform.rotation;
            spr.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            var mr = spr.AddComponent<MeshRenderer>();

            string key = ResolveBuildingTexKey(b);
            var mat = new Material(_baseSpriteMat);
            float aspect = 1f;
            if (_textures.TryGetValue(key, out var tex))
            {
                mat.mainTexture = tex;
                aspect = tex.width / (float)Mathf.Max(1, tex.height);
                spr.transform.localScale = new Vector3(1.54f * aspect, 1.54f, 1f);
            }
            mr.sharedMaterial = mat;

            Transform progFill = null;

            // 4. 头顶精巧血条（受击超过 7% 显现，贴近屋檐绝不横跨上方邻格！）
            var hpBar = MakeWorldBar(root.transform, new Vector3(0f, 1.30f, -0.26f), 0.84f, 0.10f,
                new Color(0.10f, 0.10f, 0.12f, 0.88f),
                b.Faction == Faction.Player ? new Color(0.28f, 0.92f, 0.54f, 1f) : new Color(0.94f, 0.30f, 0.24f, 1f),
                out var hpFill);
            hpBar.SetActive(false);

            return new BuildingVisual
            {
                Id = b.Id, Root = root, SpriteRend = mr, SpriteMat = mat,
                SpriteTf = spr.transform, HpBarGo = hpBar, HpFill = hpFill,
                ProgRing = progFill, StarLevel = b.StarLevel, Aspect = aspect
            };
        }

        Material ResolvePlinthMaterial(BuildingState b)
        {
            if (b.Faction == Faction.Enemy) return _plinthMatEnemy;
            if (b.StarLevel >= 3) return _plinthMatStar3;
            if (b.StarLevel >= 2) return _plinthMatStar2;
            if (b.Kind == BuildingKind.Granary || b.Kind == BuildingKind.Tower) return _plinthMatCommon;
            Rarity rar = b.CardId >= 0 ? MasterCatalog.GetCard(b.CardId).Rarity : GameDefs.Units[b.SpawnUnit].Rarity;
            switch (rar)
            {
                case Rarity.Legendary: return _plinthMatLegend;
                case Rarity.Epic:      return _plinthMatEpic;
                case Rarity.Rare:      return _plinthMatRare;
                default:               return _plinthMatCommon;
            }
        }

        string ResolveBuildingTexKey(BuildingState b)
        {
            if (b.Faction == Faction.Enemy)
            {
                if (b.Kind == BuildingKind.Citadel) return "bld_enemy_citadel";
                if (b.Kind == BuildingKind.Granary) return "bld_enemy_mine";
                if (b.SpawnUnit == UnitKind.WeiArcher && _textures.ContainsKey("bld_enemy_archery"))
                    return "bld_enemy_archery";
                return "bld_enemy_barracks";
            }
            if (b.Kind == BuildingKind.Granary) return "bld_granary";
            if (b.Kind == BuildingKind.Tower)
            {
                if (b.CardId == 17 && _textures.ContainsKey("bld_tower_catapult")) return "bld_tower_catapult";
                if (b.CardId == 23 && _textures.ContainsKey("bld_tower_lightning")) return "bld_tower_lightning";
                return "bld_tower_pagoda";
            }
            // 1:1 对标《占城大师》/ Hex Warriors：6 大兵种原型各有专属地标建筑轮廓（升至 2★/3★ 保留原建筑辨识度并用 3D 鎏金台基+战旗区隔星阶！）
            var arch = BattleSim.ResolveTroopArchetype(b.CardId, b.SpawnUnit);
            switch (arch)
            {
                case TroopArchetype.Archer:
                    if (_textures.ContainsKey("bld_bar_archer")) return "bld_bar_archer";
                    break;
                case TroopArchetype.Cavalry:
                    if (_textures.ContainsKey("bld_bar_cavalry")) return "bld_bar_cavalry";
                    break;
                case TroopArchetype.Mage:
                    if (_textures.ContainsKey("bld_bar_mage")) return "bld_bar_mage";
                    break;
                case TroopArchetype.Warlord:
                    if (_textures.ContainsKey("bld_bar_warlord")) return "bld_bar_warlord";
                    break;
                case TroopArchetype.Heavy:
                    return "bld_barracks_heavy";
            }
            return "bld_barracks_shu";
        }

        void SyncUnits(float dt)
        {
            var aliveIds = new HashSet<int>();
            foreach (var u in _sim.Units)
            {
                aliveIds.Add(u.Id);
                if (!_units.TryGetValue(u.Id, out var uv))
                {
                    uv = CreateUnitVisual(u);
                    _units[u.Id] = uv;
                }

                // v0.7.0 业界顶级 8 向丝滑步态 + 方向迟滞防抖 + 3段挥砍挤压拉伸 + 英雄 38ms 打击顿帧！
                if (uv.HitStopTimer > 0f)
                {
                    uv.HitStopTimer = Mathf.Max(0f, uv.HitStopTimer - dt);
                    continue;
                }

                bool attacking = u.AttackAnim > 0.01f;
                float atkProg = attacking ? (1f - u.AttackAnim) : 0f; // 0 -> 1
                float lungeAmt = 0f;
                float atkScaleX = 1f, atkScaleY = 1f;
                float atkLeanDeg = 0f;
                if (attacking)
                {
                    if (atkProg < 0.34f)
                    {
                        float k = atkProg / 0.34f;
                        lungeAmt = -0.07f * k;
                        atkScaleX = Mathf.Lerp(1f, 1.07f, k);
                        atkScaleY = Mathf.Lerp(1f, 0.92f, k);
                    }
                    else if (atkProg < 0.58f)
                    {
                        float k = (atkProg - 0.34f) / 0.24f;
                        float burst = Mathf.Sin(k * Mathf.PI);
                        lungeAmt = Mathf.Lerp(-0.07f, 0.26f, k);
                        atkScaleX = 1f - burst * 0.08f;
                        atkScaleY = 1f + burst * 0.14f;
                        atkLeanDeg = -u.FacingZ * 7.5f * burst;
                    }
                    else
                    {
                        float k = (atkProg - 0.58f) / 0.42f;
                        lungeAmt = Mathf.Lerp(0.26f, 0f, k);
                        atkScaleX = Mathf.Lerp(0.96f, 1f, k);
                        atkScaleY = Mathf.Lerp(1.06f, 1f, k);
                    }
                }
                float lungeX = u.FacingX * lungeAmt;
                float lungeZ = u.FacingZ * lungeAmt * 0.78f;
                float hop = (!attacking && u.IsMoving) ? Mathf.Abs(Mathf.Sin(u.WalkPhase * Mathf.PI * 0.25f)) * (uv.Is8x4MultiDir ? 0.026f : (uv.Is8x2Sheet ? 0.020f : 0.06f)) : 0f;
                uv.Root.transform.position = new Vector3(u.X + lungeX, 0.24f + hop, u.Z + lungeZ);

                // 方向迟滞防抖（彻底消除笔直北上时 FacingX≈0 导致的左右镜像高频鬼畜闪烁！）
                if (u.FacingX > 0.18f) uv.CommittedFlipX = 1f;
                else if (u.FacingX < -0.18f) uv.CommittedFlipX = -1f;

                if (uv.HasAnimSheet)
                {
                    if (uv.Is8x4MultiDir)
                    {
                        const float uStep = 0.125f;
                        const float vStep = 0.25f;
                        const float ix = 2f / 2048f;
                        const float iy = 2f / 1024f;
                        int col;
                        float rowY;
                        if (attacking)
                        {
                            // Row 3 (底部 y=0.00..0.25): 完整 8 帧 Veo 3.1 爆发攻击弧线（蓄力->劈斩/刺枪->余韵->收势）！
                            col = Mathf.Clamp(Mathf.FloorToInt(atkProg * 8f), 0, 7);
                            rowY = 0.0f;
                        }
                        else
                        {
                            col = u.IsMoving ? (Mathf.FloorToInt(u.WalkPhase) & 7) : 0;
                            float elevDeg = Mathf.Atan2(u.FacingZ, Mathf.Max(0.08f, Mathf.Abs(u.FacingX))) * Mathf.Rad2Deg;
                            // ±10° 仰角迟滞（杜绝斜向行军在背身/侧身/正身之间跳帧抖动！）
                            if (uv.CommittedWalkRow > 0.65f)
                            {
                                if (elevDeg < 22f) uv.CommittedWalkRow = elevDeg < -34f ? 0.50f : 0.25f;
                            }
                            else if (uv.CommittedWalkRow > 0.40f)
                            {
                                if (elevDeg > -22f) uv.CommittedWalkRow = elevDeg > 34f ? 0.75f : 0.25f;
                            }
                            else
                            {
                                if (elevDeg > 34f) uv.CommittedWalkRow = 0.75f;
                                else if (elevDeg < -34f) uv.CommittedWalkRow = 0.50f;
                            }
                            rowY = uv.CommittedWalkRow;
                        }
                        uv.LastUvRect = new Vector4(col * uStep + ix, rowY + iy, uStep - 2f * ix, vStep - 2f * iy);
                        uv.SpriteMat.SetVector("_UvRect", uv.LastUvRect);
                    }
                    else
                    {
                        int cols = uv.Is8x2Sheet ? 8 : 4;
                        float uStep = 1f / cols;
                        float ix = 2f / (uv.Is8x2Sheet ? 2048f : 1024f);
                        const float iy = 2f / 512f;
                        int col = attacking ? Mathf.Clamp(Mathf.FloorToInt(atkProg * 4f), 0, 3) : (u.IsMoving ? (Mathf.FloorToInt(u.WalkPhase) & (cols - 1)) : 0);
                        float rowY = attacking ? 0f : 0.5f;
                        uv.LastUvRect = new Vector4(col * uStep + ix, rowY + iy, uStep - 2f * ix, 0.5f - 2f * iy);
                        uv.SpriteMat.SetVector("_UvRect", uv.LastUvRect);
                    }
                }

                // 骑兵与传奇名将奔驰微扬尘（细腻生动感）
                if (!attacking && u.IsMoving && (u.Kind == UnitKind.ShuZhaoYun || u.Kind == UnitKind.WeiCavalry || u.Kind == UnitKind.ShuGuanYu || u.Kind == UnitKind.WeiBoss))
                {
                    uv.DustTimer -= dt;
                    if (uv.DustTimer <= 0f)
                    {
                        uv.DustTimer = (u.Kind == UnitKind.ShuZhaoYun || u.Kind == UnitKind.WeiCavalry) ? 0.24f : 0.38f;
                        SpawnDustPuff(new Vector3(u.X - u.FacingX * 0.25f, 0.25f, u.Z - u.FacingZ * 0.22f),
                            new Vector3(u.X - u.FacingX * 0.55f, 0.36f, u.Z - u.FacingZ * 0.45f), 0.32f, 0.22f, 0.48f);
                    }
                }

                // 英雄与骑兵宏伟体格分层：全部 24 卡按稀有度与骑将体格分级（吕布/赵云/周瑜/关羽气场全开，3★无双更显雄壮！）
                Rarity cardRar = (u.Faction == Faction.Player && u.CardId >= 0) ? MasterCatalog.GetCard(u.CardId).Rarity : GameDefs.Units[u.Kind].Rarity;
                float baseSz = (u.Kind == UnitKind.ShuZhaoYun || u.CardId == 22 || u.CardId == 5) ? 1.62f
                             : (u.Kind == UnitKind.WeiCavalry || u.CardId == 19 || u.CardId == 15) ? 1.52f
                             : (cardRar >= Rarity.Epic || u.Kind == UnitKind.WeiBoss || u.Kind == UnitKind.ShuGuanYu) ? 1.46f
                             : (cardRar == Rarity.Rare ? 1.26f : 1.18f);
                if (u.StarLevel >= 3) baseSz *= 1.24f;
                else if (u.StarLevel >= 2) baseSz *= 1.15f;

                float flipX = uv.HasAnimSheet
                    ? uv.CommittedFlipX
                    : (u.Faction == Faction.Player ? uv.CommittedFlipX : -uv.CommittedFlipX);
                float stridePulse = (!attacking && !uv.HasAnimSheet && u.IsMoving) ? Mathf.Sin(u.WalkPhase * Mathf.PI * 0.5f) : 0f;
                float marchTilt = stridePulse * 3.8f;
                float squashX = (!attacking && !uv.HasAnimSheet && u.IsMoving) ? (1f + Mathf.Abs(stridePulse) * 0.055f) : 1f;
                float squashY = (!attacking && !uv.HasAnimSheet && u.IsMoving) ? (1f - Mathf.Abs(stridePulse) * 0.045f) : 1f;
                uv.SpriteTf.localScale = new Vector3(baseSz * uv.Aspect * flipX * atkScaleX * squashX, baseSz * atkScaleY * squashY, 1f);
                uv.SpriteTf.rotation = _cam.transform.rotation * Quaternion.Euler(0f, 0f, (atkLeanDeg + marchTilt) * flipX);
                uv.SpriteMat.SetColor("_Color", u.SlowTimer > 0f ? new Color(0.68f, 0.90f, 1.00f, 1f) : Color.white);
                uv.SpriteMat.SetFloat("_Flash", u.HitFlash * 0.36f);
                uv.SpriteMat.SetFloat("_GoldRim", u.StarLevel >= 3 ? 0.96f : (u.StarLevel >= 2 ? 0.72f : (cardRar >= Rarity.Epic ? 0.34f : 0f)));

                float hpRatio = Mathf.Clamp01(u.Hp / Mathf.Max(1f, u.MaxHp));
                bool showHp = hpRatio < 0.98f;
                if (uv.HpBarGo.activeSelf != showHp) uv.HpBarGo.SetActive(showHp);
                if (showHp) uv.HpFill.localScale = new Vector3(Mathf.Max(0.02f, hpRatio), 1f, 1f);
            }

            var toDel = new List<int>();
            foreach (var kv in _units)
            {
                if (!aliveIds.Contains(kv.Key))
                {
                    if (kv.Value.Root != null) Destroy(kv.Value.Root);
                    toDel.Add(kv.Key);
                }
            }
            foreach (var id in toDel) _units.Remove(id);
        }

        UnitVisual CreateUnitVisual(UnitState u)
        {
            var root = new GameObject($"Unit_{u.Id}_{u.Kind}");
            root.transform.SetParent(_unitRoot, false);
            root.transform.position = new Vector3(u.X, 0.24f, u.Z);

            var sh = new GameObject("Shadow");
            sh.transform.SetParent(root.transform, false);
            sh.transform.localPosition = new Vector3(0.03f, 0.01f, -0.02f);
            sh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sh.transform.localScale = new Vector3(0.58f, 0.44f, 1f);
            sh.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            sh.AddComponent<MeshRenderer>().sharedMaterial = _shadowMat;

            // 仅真正史诗/传奇名将脚底铺柔和紧致阵营环（支持全部 24 卡史诗/传奇如吕布、周瑜、貂蝉、司马懿、张飞！）
            Rarity uRar = (u.Faction == Faction.Player && u.CardId >= 0) ? MasterCatalog.GetCard(u.CardId).Rarity : GameDefs.Units[u.Kind].Rarity;
            bool isChamp = uRar >= Rarity.Epic || u.StarLevel >= 3
                        || u.Kind == UnitKind.ShuGuanYu || u.Kind == UnitKind.ShuZhaoYun
                        || u.Kind == UnitKind.WeiBoss || u.Kind == UnitKind.WeiCavalry;
            if (isChamp)
            {
                var ring = new GameObject("ChampRing");
                ring.transform.SetParent(root.transform, false);
                ring.transform.localPosition = new Vector3(0f, 0.025f, 0f);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                float rSz = (uRar >= Rarity.Legendary || u.StarLevel >= 3 || u.Kind == UnitKind.ShuZhaoYun || u.Kind == UnitKind.WeiCavalry) ? 0.84f : 0.68f;
                ring.transform.localScale = new Vector3(rSz, rSz * 0.80f, 1f);
                ring.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
                ring.AddComponent<MeshRenderer>().sharedMaterial = u.Faction == Faction.Player ? _heroRingShuMat : _heroRingWeiMat;
            }

            var spr = new GameObject("Figurine");
            spr.transform.SetParent(root.transform, false);
            spr.transform.rotation = _cam.transform.rotation;
            spr.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            var mr = spr.AddComponent<MeshRenderer>();

            var mat = new Material(_baseSpriteMat);
            float aspect = 1f;
            bool hasAnim = false;
            bool is8x2 = false;
            bool is8x4 = false;
            string key = GameDefs.Units[u.Kind].SpriteKey;
            if (u.Faction == Faction.Player && u.CardId >= 0)
            {
                string cardPath = MasterCatalog.GetCard(u.CardId).SpriteKey;
                if (!string.IsNullOrEmpty(cardPath))
                {
                    int slash = cardPath.LastIndexOf('/');
                    string cardKey = slash >= 0 ? cardPath.Substring(slash + 1) : cardPath;
                    if (_textures.ContainsKey(cardKey + "_anim") || _textures.ContainsKey(cardKey))
                        key = cardKey;
                }
            }
            if (_textures.TryGetValue(key + "_anim", out var animTex))
            {
                mat.mainTexture = animTex;
                // 2048x1024 (2:1) = 8x4 全向多视角图集; 2048x512 (4:1) = 旧 8x2 图集
                is8x4 = animTex.width >= 1536 && animTex.height >= 768;
                is8x2 = !is8x4 && animTex.width >= animTex.height * 3;
                mat.SetVector("_UvRect", is8x4 ? new Vector4(0f, 0.75f, 0.125f, 0.25f) : new Vector4(0f, 0.5f, is8x2 ? 0.125f : 0.25f, 0.5f));
                aspect = 1f;
                hasAnim = true;
            }
            else if (_textures.TryGetValue(key, out var tex))
            {
                mat.mainTexture = tex;
                mat.SetVector("_UvRect", new Vector4(0f, 0f, 1f, 1f));
                aspect = tex.width / (float)Mathf.Max(1, tex.height);
            }
            mr.sharedMaterial = mat;

            float hpY = (u.Kind == UnitKind.ShuZhaoYun || u.Kind == UnitKind.WeiCavalry) ? 1.54f
                      : (u.Kind == UnitKind.ShuGuanYu || u.Kind == UnitKind.WeiBoss ? 1.44f : 1.18f);
            var hpBar = MakeWorldBar(root.transform, new Vector3(0f, hpY, 0.06f), 0.78f, 0.14f,
                new Color(0.06f, 0.06f, 0.08f, 0.92f),
                u.Faction == Faction.Player ? new Color(0.28f, 0.96f, 0.52f, 1f) : new Color(0.98f, 0.28f, 0.24f, 1f),
                out var hpFill);
            hpBar.SetActive(false);

            float initRow = u.Faction == Faction.Player ? 0.75f : 0.50f;
            float initFlip = u.FacingX >= 0f ? 1f : -1f;
            return new UnitVisual
            {
                Id = u.Id, Root = root, SpriteRend = mr, SpriteMat = mat, SpriteTf = spr.transform,
                HpBarGo = hpBar, HpFill = hpFill, Aspect = aspect, HasAnimSheet = hasAnim,
                Is8x2Sheet = is8x2, Is8x4MultiDir = is8x4, CommittedFlipX = initFlip, CommittedWalkRow = initRow
            };
        }

        void TriggerHeroHitStopNear(float x, float z, float dur)
        {
            foreach (var kv in _units)
            {
                var p = kv.Value.Root.transform.position;
                float d2 = (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z);
                if (d2 < 0.36f)
                    kv.Value.HitStopTimer = Mathf.Max(kv.Value.HitStopTimer, dur);
            }
        }

        void SpawnDustPuff(Vector3 startPos, Vector3 endPos, float dur, float s0, float s1)
        {
            if (_vfxList.Count > 58 || _dustPuffMat == null) return;
            var go = new GameObject("DustPuff");
            go.transform.SetParent(_vfxRoot, false);
            go.transform.position = startPos;
            go.transform.rotation = _cam.transform.rotation;
            go.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(_dustPuffMat);
            Color c = new Color(0.92f, 0.90f, 0.80f, 0.42f);
            mat.SetColor("_Color", c);
            mr.sharedMaterial = mat;
            _vfxList.Add(new VfxInstance
            {
                Go = go, Rend = mr, Mat = mat, StartPos = startPos, EndPos = endPos,
                Age = 0f, Duration = dur, StartScale = s0, EndScale = s1,
                SpinSpeed = 0f, IsProjectile = false, IsWarship = false, BaseColor = c
            });
        }

        void SpawnDyingUnit(SimEvent ev)
        {
            if (_dyingUnits.Count > 24) return;
            string key = GameDefs.Units[ev.UnitKind].SpriteKey;
            Texture2D tex = null;
            bool is8x4 = false;
            if (_textures.TryGetValue(key + "_anim", out var animTex))
            {
                tex = animTex;
                is8x4 = animTex.width >= 1536 && animTex.height >= 768;
            }
            else _textures.TryGetValue(key, out tex);
            if (tex == null) return;

            var root = new GameObject("DyingUnit_" + ev.UnitKind);
            root.transform.SetParent(_unitRoot, false);
            Vector3 startPos = new Vector3(ev.X, 0.24f, ev.Z);
            root.transform.position = startPos;

            var spr = new GameObject("Ghost");
            spr.transform.SetParent(root.transform, false);
            spr.transform.rotation = _cam.transform.rotation;
            spr.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            var mr = spr.AddComponent<MeshRenderer>();
            var mat = new Material(_baseSpriteMat) { mainTexture = tex };
            if (is8x4) mat.SetVector("_UvRect", new Vector4(0f, ev.Faction == Faction.Player ? 0.75f : 0.50f, 0.125f, 0.25f));
            mat.SetFloat("_Flash", 0.55f);
            mr.sharedMaterial = mat;

            float baseSz = ev.UnitKind == UnitKind.ShuZhaoYun ? 1.56f
                         : ev.UnitKind == UnitKind.WeiCavalry ? 1.46f
                         : ev.UnitKind == UnitKind.WeiBoss    ? 1.42f
                         : ev.UnitKind == UnitKind.ShuGuanYu  ? 1.38f : 1.12f;
            if (ev.StarLevel >= 2) baseSz *= 1.12f;
            Vector3 sc = new Vector3(baseSz, baseSz, 1f);
            spr.transform.localScale = sc;

            Vector3 kb = new Vector3(ev.TargetX - ev.X, 0f, ev.TargetZ - ev.Z);
            if (kb.sqrMagnitude < 0.04f)
                kb = new Vector3((_dyingUnits.Count % 2 == 0 ? 0.35f : -0.35f), 0f, ev.Faction == Faction.Player ? -0.45f : 0.45f);
            kb = kb.normalized * 0.75f;

            SpawnDustPuff(startPos, startPos + new Vector3(0f, 0.25f, 0f), 0.35f, 0.35f, 0.85f);

            _dyingUnits.Add(new DyingUnitVisual
            {
                Root = root, SpriteTf = spr.transform, Mat = mat,
                StartPos = startPos, KnockVel = kb, BaseScale = sc,
                Age = 0f, Duration = 0.42f, SpinDir = kb.x >= 0f ? -1f : 1f
            });
        }

        void UpdateDyingUnits(float dt)
        {
            for (int i = _dyingUnits.Count - 1; i >= 0; i--)
            {
                var d = _dyingUnits[i];
                d.Age += dt;
                float t = Mathf.Clamp01(d.Age / d.Duration);
                if (t >= 1f)
                {
                    if (d.Root != null) Destroy(d.Root);
                    _dyingUnits.RemoveAt(i);
                    continue;
                }
                float ease = 1f - (1f - t) * (1f - t);
                Vector3 pos = d.StartPos + d.KnockVel * ease;
                pos.y += Mathf.Sin(t * Mathf.PI) * 0.34f;
                d.Root.transform.position = pos;
                d.SpriteTf.rotation = _cam.transform.rotation * Quaternion.Euler(0f, 0f, d.SpinDir * ease * 42f);
                float shrink = Mathf.Lerp(1f, 0.72f, t);
                d.SpriteTf.localScale = d.BaseScale * shrink;
                d.Mat.SetColor("_Color", new Color(1f, 0.96f, 0.92f, 1f - t));
                d.Mat.SetFloat("_Flash", Mathf.Lerp(0.65f, 0f, t));
            }
        }

        void UpdateVfx(float dt)
        {
            for (int i = _vfxList.Count - 1; i >= 0; i--)
            {
                var v = _vfxList[i];
                v.Age += dt;
                float t = Mathf.Clamp01(v.Age / Mathf.Max(0.01f, v.Duration));
                if (t >= 1f)
                {
                    if (v.Go != null) Destroy(v.Go);
                    _vfxList.RemoveAt(i);
                    continue;
                }

                float ease = 1f - (1f - t) * (1f - t);
                Vector3 pos = Vector3.Lerp(v.StartPos, v.EndPos, ease);
                if (v.IsProjectile) pos.y += Mathf.Sin(t * Mathf.PI) * 0.65f;
                v.Go.transform.position = pos;

                float sc = Mathf.Lerp(v.StartScale, v.EndScale, ease);
                v.Go.transform.localScale = new Vector3(sc, sc, 1f);
                if (Mathf.Abs(v.SpinSpeed) > 0.1f)
                    v.Go.transform.Rotate(0f, 0f, v.SpinSpeed * dt, Space.Self);

                float alpha = v.IsWarship
                    ? (t < 0.12f ? t / 0.12f : (t > 0.82f ? Mathf.Clamp01((1f - t) / 0.18f) : 1f))
                    : (v.IsProjectile ? (1f - t * 0.25f) : (t < 0.2f ? t / 0.2f : 1f - (t - 0.2f) / 0.8f));
                var c = v.BaseColor;
                c.a = Mathf.Clamp01(alpha * v.BaseColor.a);
                v.Mat.SetColor("_Color", c);
            }
        }

        /// <summary>屏幕坐标射线拾取点击的六边形格（y=0.22 平面精准求交）。</summary>
        public bool TryPickHexAtScreen(Vector2 screenPos, out HexCoord coord)
        {
            coord = default;
            if (_cam == null || _sim == null) return false;
            Ray ray = _cam.ScreenPointToRay(screenPos);
            var plane = new Plane(Vector3.up, new Vector3(0f, 0.22f, 0f));
            if (!plane.Raycast(ray, out float enter)) return false;
            Vector3 hit = ray.GetPoint(enter);
            HexCoord c = HexCoord.FromWorldXZ(hit.x, hit.z);
            if (_sim.Grid.ContainsKey(c))
            {
                coord = c;
                return true;
            }
            return false;
        }

        GameObject MakeWorldBar(Transform parent, Vector3 localPos, float width, float height, Color bgCol, Color fillCol, out Transform fillPivot)
        {
            var go = new GameObject("WorldBar");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = _cam.transform.rotation;

            var bg = new GameObject("Bg");
            bg.transform.SetParent(go.transform, false);
            bg.transform.localScale = new Vector3(width, height, 1f);
            bg.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            var bgMat = new Material(Shader.Find("Sprites/Default")) { color = bgCol };
            bg.AddComponent<MeshRenderer>().sharedMaterial = bgMat;

            var pivot = new GameObject("FillPivot");
            pivot.transform.SetParent(go.transform, false);
            pivot.transform.localPosition = new Vector3(-width * 0.48f, 0f, -0.01f);
            fillPivot = pivot.transform;

            var fill = new GameObject("Fill");
            fill.transform.SetParent(pivot.transform, false);
            fill.transform.localPosition = new Vector3(width * 0.48f, 0f, 0f);
            fill.transform.localScale = new Vector3(width * 0.96f, height * 0.72f, 1f);
            fill.AddComponent<MeshFilter>().sharedMesh = _centerQuadMesh;
            var fMat = new Material(Shader.Find("Sprites/Default")) { color = fillCol };
            fill.AddComponent<MeshRenderer>().sharedMaterial = fMat;

            return go;
        }

        static Transform MakeGroup(string name, Transform parent)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        static Mesh BuildCenterQuad()
        {
            var m = new Mesh { name = "CenterQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            return m;
        }
    }
}
