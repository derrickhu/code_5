using System;
using System.Collections.Generic;
using Gp.PublishSdk;
using SanGuo.Platform;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>轻巧按钮按下缩放回弹手感组件（0.94× 瓷玉触感，全游所有标准化按钮统一挂载）。</summary>
    public sealed class UiButtonPressFeel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        Vector3 _restScale = Vector3.one;
        bool _pressed;

        void OnEnable()
        {
            _pressed = false;
            transform.localScale = Vector3.one;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _restScale = transform.localScale;
            _pressed = true;
            transform.localScale = _restScale * 0.94f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_pressed) { _pressed = false; transform.localScale = _restScale; }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_pressed) { _pressed = false; transform.localScale = _restScale; }
        }
    }

    public enum UiBtnStyle { Jade, Gold, Slate, Crimson }

    /// <summary>
    /// 《三国占城令》v0.4.0 极致商业化 Style A「瓷玉描金 · 紫檀云纹」全界面 HUD 系统：
    /// - 旗舰大厅：顶部主公名片+3资源条 + 中部 934px 无遮挡活体 3D 沙盘与左右切图箭头 + 奖杯进度条 + 黄金三角行动区 + 3槽战利品军匣 + 底部4格旗舰导航坞；
    /// - 极清局内战斗：每座建筑 360° 圆形径向生产环 + 兵营常驻武将头像稀有度圆徽 + 「合营 2★」3D金束与头像浮标 + 建营稀有度卡牌弹出 + 1:25 传奇降临斜切横幅 + 指南/镜头复位/战术表情；
    /// - 严格遵守双分辨率安全区、微信右上胶囊避让、24px+ 可读字阶与 0 缺字门禁。
    /// </summary>
    public sealed partial class DioramaHudView : MonoBehaviour
    {
        public event Action<int> OnStartStage;
        public event Action OnOpenProfile;
        public event Action OnOpenLeaderboard;
        public event Action OnOpenFriendRoom;
        public event Action OnOpenDeck;
        public event Action OnOpenTerritory;
        public event Action OnOpenShop;
        public event Action OnOpenQuestHub;
        public event Action OnOpenCampaign;
        public event Action OnOpenTrophyRoad;
        public event Action<int> OnClickTimedChest;
        public event Action<HexCoord> OnDemolishBuilding;
        public event Action<HexCoord> OnUpgradeBuilding;
        public event Action OnRerollStratagemGold;
        public event Action<bool> OnToggleBattleMode;
        public event Action OnRefillArenaTicketsAd;
        public event Action OnClaimEmergencyAirdropAd;
        public event Action OnCancelMatchmake;
        public event Action<string> OnFriendRoomAction;
        public event Action OnUnlockTerritory;
        public event Action OnToggleSpeed;
        public event Action OnToggleAudio;
        public event Action OnResetCamera;
        public event Action OnSendEmote;
        public event Action OnCastUltimate;
        public event Action<HexCoord, HexCoord> OnClickMerge;
        public event Action<int, bool> OnChooseStratagem;
        public event Action OnBackToTitle;
        public event Action<bool> OnReplayOrNext;
        public event Action OnClaimDoubleReward;
        public event Action OnShareBattleReport;
        public event Action OnActivateFriendAssist;

        Material _goldSheenMat;
        readonly List<RectTransform> _lobbyEmbers = new List<RectTransform>();

        Font _heavyFont;
        Font _boldFont;
        Font _brushFont;
        Font _numFont;
        Sprite _fallbackRounded;
        Sprite _coverSpr;
        readonly Dictionary<string, Sprite> _uiSprites = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Sprite> _artSpriteCache = new Dictionary<string, Sprite>();

        // 1. 合规启动屏（v2.0 官方套件标准）
        GameObject _splashFullBg;
        GameObject _splashPanel;
        Image _splashFill;
        RectTransform _splashHeadGlowRt;
        Text _splashPct;

        // 2. 旗舰联机主界面（Lobby — 皇家青瓷六边形底纹 + 悬浮 3D 竞技场微缩岛展示台 + 5格商业导航坞）
        GameObject _titlePanel;
        Image _titleArenaIslandImg;
        RectTransform _titleArenaIslandRt;
        RectTransform _islandShadowRt;
        RectTransform _startBattleBtnRt;
        Text _titleNameTxt, _titleRankTxt, _titleOnlineDotTxt;
        Text _titleWoodTxt, _titleCoinsTxt, _titleJadeTxt, _titlePowerTxt;
        Text _titleArenaRibbonTxt, _titleArenaSubTxt;
        Text _titleTrophyRoadTxt, _titleStartBtnTxt, _titleTicketTxt;
        Image _titleTrophyFill, _modeCampBg, _modeArenaBg;
        GameObject _deckRedDotWing;
        GameObject _lobbyStreakBadgeGo, _lobbyIdleBadgeGo;
        Text _lobbyStreakTxt, _lobbyIdleTxt;
        readonly Dictionary<FeatureId, GameObject> _navRedDots = new Dictionary<FeatureId, GameObject>();
        readonly Dictionary<FeatureId, GameObject> _navLockBadges = new Dictionary<FeatureId, GameObject>();
        readonly Dictionary<FeatureId, Text> _navLockTexts = new Dictionary<FeatureId, Text>();
        readonly List<ChestSlotUi> _chestSlots = new List<ChestSlotUi>();
        GameSession _lobbySessionRef;
        bool _lobbyIsArenaMode;
        float _chestTickAccum;
        int _selectedStageIdx;

        // 3. 局内核心战斗 HUD
        GameObject _battleHud;
        Text _pTileTxt, _eTileTxt, _timerTxt, _stageTagTxt, _netBadgeTxt;
        Image _tileRatioFill, _netBadgeBg;
        Text _goldTxt, _goldRateTxt, _synergyTxt, _speedTxt, _audioTxt;
        Image _audioIconImg;
        Image _ultMedallionImg, _ultRingFillImg, _ultIconImg;
        Button _ultBtn, _camResetBtn;
        Text _ultStateTxt;
        GameObject _bannerGo;
        Text _bannerTxt;
        float _bannerTimer;

        // 3B. 传奇降临斜切英雄横幅（对标 Hex Warriors LEGENDARY CARDS ARRIVE!）
        GameObject _cutInGo;
        Image _cutInHeroImg;
        Text _cutInTitleTxt, _cutInSubTxt;
        float _cutInTimer;

        // 3C. 建筑点击视察精简浮条（含原地升星 2★/3★ + 拆迁返 50% 军饷钮）+ 战术表情气泡
        GameObject _inspectGo;
        Image _inspectRingImg, _inspectPortImg;
        Text _inspectTitleTxt, _inspectStatsTxt;
        Button _inspectUpgradeBtn;
        Text _inspectUpgradeTxt;
        Button _inspectDemolishBtn;
        HexCoord _inspectedCoord;
        float _inspectTimer;

        GameObject _emoteBubbleGo;
        Text _emoteBubbleTxt;
        float _emoteTimer;

        // 3D. 局内 3 步交互引导靶环（首战零阻塞） + 可选 IAA 紧急军饷空投浮丸
        GameObject _battleGuideGo;
        RectTransform _battleGuideRt;
        Text _battleGuideTxt;
        GameObject _airdropBtnGo;
        RectTransform _airdropBtnRt;

        // 4. 军师急报 3选1锦囊弹窗（支持观礼刷新双金策 + 三项全都要）
        GameObject _stratagemModal;
        readonly List<StratagemCardUi> _stratCards = new List<StratagemCardUi>();
        Button _stratRerollBtn;
        Button _stratTakeAllBtn;

        // 5. 旗舰级 MVP 结算弹窗（对标 Hex Warriors 黄金展翅桂冠 + 破框大武将立绘 + 3格瓷玉战利品 + 双倍胜利礼包）
        GameObject _resultModal;
        Image _resMvpHeroImg, _resRew3Icon;
        Text _resTitleTxt, _resMvpTagTxt, _resReasonTxt;
        Text _resRew1Txt, _resRew2Txt, _resRew3Txt;
        Text _resStatsTxt, _resPrimaryBtnTxt;
        Button _resPrimaryBtn, _resDoubleBtn;
        bool _lastMatchWon;
        bool _doubleClaimed;

        // 6. 世界投影高清叠层（建筑圆环/头像徽章、极简费用字、带头像合营钮、建营卡牌弹出、飘字）
        RectTransform _worldOverlayRoot;
        RectTransform _cardRevealRoot;
        readonly Dictionary<HexCoord, CostBadgeUi> _costBadges = new Dictionary<HexCoord, CostBadgeUi>();
        readonly Dictionary<int, BuildingOverlayUi> _bldOverlays = new Dictionary<int, BuildingOverlayUi>();
        readonly List<MergeBtnUi> _mergeBtns = new List<MergeBtnUi>();
        readonly List<CardRevealUi> _cardReveals = new List<CardRevealUi>();
        readonly List<FloatTextUi> _floatTexts = new List<FloatTextUi>();

        // Style A 专属「青瓷 × 雕花红木 × 鎏金」文字色板
        static readonly Color ColJadeBright = new Color(0.42f, 0.94f, 0.68f, 1.00f);
        static readonly Color ColGoldTrim   = new Color(0.99f, 0.84f, 0.42f, 1.00f);
        static readonly Color ColCreamText  = new Color(0.99f, 0.96f, 0.90f, 1.00f);
        static readonly Color ColDarkInk    = new Color(0.16f, 0.08f, 0.03f, 1.00f);
        static readonly Color ColCinnabar   = new Color(0.98f, 0.48f, 0.38f, 1.00f);

        sealed class ChestSlotUi
        {
            public Image Bg;
            public Image Icon;
            public Text NameTxt;
            public Text ActionTxt;
            public Button Btn;
        }

        sealed class CostBadgeUi
        {
            public GameObject Go;
            public RectTransform Rt;
            public Image CoinImg;
            public Text Label;
        }

        sealed class BuildingOverlayUi
        {
            public GameObject Root;
            public RectTransform RootRt;
            public RectTransform RingRt;
            public Image RingFill;
            public GameObject BadgeGo;
            public RectTransform BadgeRt;
            public Image BadgeRing;
            public Image BadgePortrait;
            public GameObject Star2Go;
            public Text Star2Txt;
            public UnitKind CachedUnit;
            public int CachedCardId = -2;
            public BuildingKind CachedKind;
        }

        sealed class MergeBtnUi
        {
            public GameObject Go;
            public RectTransform Rt;
            public Button Btn;
            public Image PortImg;
            public Image RingImg;
            public Text Label;
            public HexCoord Primary;
            public HexCoord Secondary;
        }

        sealed class CardRevealUi
        {
            public GameObject Go;
            public RectTransform Rt;
            public Vector3 WorldPos;
            public Vector2 BaseScreenPos;
            public float Age;
            public float Duration;
        }

        sealed class StratagemCardUi
        {
            public Button Btn;
            public Image Bg;
            public Text Tag;
            public Text Title;
            public Text Desc;
        }

        sealed class FloatTextUi
        {
            public GameObject Go;
            public RectTransform Rt;
            public Text Label;
            public Vector3 WorldPos;
            public Vector2 BaseScreenPos;
            public float Age;
            public float Duration;
        }

        public void Init(RectTransform phoneRoot, RectTransform floatLayer)
        {
            _heavyFont = Resources.Load<Font>("Fonts/Heavy") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _boldFont  = Resources.Load<Font>("Fonts/Bold")  ?? _heavyFont;
            _brushFont = Resources.Load<Font>("Fonts/Brush") ?? _heavyFont;
            _numFont   = Resources.Load<Font>("Fonts/Number") ?? _heavyFont;

            _fallbackRounded = BuildFallbackSprite();
            LoadStandardizedUiArtKit();

            var covTex = Resources.Load<Texture2D>("Art/Cover/cover_style_a");
            if (covTex != null)
                _coverSpr = Sprite.Create(covTex, new Rect(0, 0, covTex.width, covTex.height), new Vector2(0.5f, 0.5f));

            var woGo = new GameObject("WorldOverlayLayer");
            woGo.transform.SetParent(phoneRoot, false);
            _worldOverlayRoot = woGo.AddComponent<RectTransform>();
            StretchFull(_worldOverlayRoot);

            var crGo = new GameObject("CardRevealLayer");
            crGo.transform.SetParent(phoneRoot, false);
            _cardRevealRoot = crGo.AddComponent<RectTransform>();
            StretchFull(_cardRevealRoot);

            floatLayer.SetAsLastSibling();

            BuildBattleHud(phoneRoot);
            BuildTitlePanel(phoneRoot);
            BuildStratagemModal(phoneRoot);
            BuildResultModal(phoneRoot);
            BuildPvpModals(phoneRoot);
            BuildDeckAndMetaModals(phoneRoot);
            BuildProfileAndJuiceSystems(phoneRoot, floatLayer);
            BuildV10ShopAndGachaModals(phoneRoot);
            BuildV10DeckAndArtifactModals(phoneRoot);
            BuildV10TerritoryAndQuestModals(phoneRoot);
            BuildV10CampaignAndRescueModals(phoneRoot, floatLayer);
            BuildLoadingSplash(phoneRoot);
            PortraitViewport.SafeAreaChanged -= ApplySafeAreaInsets;
            PortraitViewport.SafeAreaChanged += ApplySafeAreaInsets;
            ApplySafeAreaInsets();
            // 始终确保 FloatLayer（战力飙升横幅、功能解锁仪式、飞币弧线、飘字）位于所有弹窗最顶层！
            floatLayer.SetAsLastSibling();
        }

        RectTransform _splashSafeRt;
        RectTransform _titleSafeRt;
        RectTransform _battleSafeRt;

        void ApplySafeAreaInsets()
        {
            float top = PortraitViewport.TopSafeDesignPx;
            float bot = PortraitViewport.BottomSafeDesignPx;
            if (_splashSafeRt != null)
            {
                _splashSafeRt.offsetMin = new Vector2(0f, bot);
                _splashSafeRt.offsetMax = new Vector2(0f, -top);
            }
            if (_titleSafeRt != null)
            {
                _titleSafeRt.offsetMin = new Vector2(0f, bot);
                _titleSafeRt.offsetMax = new Vector2(0f, -top);
            }
            if (_battleSafeRt != null)
            {
                _battleSafeRt.offsetMin = new Vector2(0f, bot);
                _battleSafeRt.offsetMax = new Vector2(0f, -top);
            }
        }

        void LoadStandardizedUiArtKit()
        {
            string[] uiKeys =
            {
                "ui_panel_modal", "ui_panel_lobby_dock", "ui_hud_topbar", "ui_banner_ribbon",
                "ui_btn_jade", "ui_btn_gold", "ui_btn_slate", "ui_btn_crimson",
                "ui_card_jade", "ui_card_mahogany", "ui_card_gold", "ui_card_crimson",
                "ui_card_rare", "ui_card_epic", "ui_card_legend",
                "ui_tab_bar", "ui_tab_active", "ui_badge_ring", "ui_radial_ring", "ui_arrow_nav", "ui_cutin_slash",
                "ui_lobby_hex_bg", "ui_mvp_laurel", "arena_island_1", "arena_island_2", "arena_island_3",
                "ui_pill_gold", "ui_pill_tag",
                "ui_bar_track", "ui_bar_fill_jade", "ui_bar_fill_crimson",
                "ui_ult_medallion", "ui_ult_medallion_ready", "ui_btn_close", "ui_prod_ring",
                "logo_title", "ui_panel_parchment_inner", "ui_card_stat_ivory", "ui_btn_hud_circle",
                "ui_banner_power_surge", "ui_notif_dot",
            };
            foreach (string k in uiKeys)
            {
                var sp = Resources.Load<Sprite>("Art/UI/" + k);
                if (sp != null) _uiSprites[k] = sp;
            }

            string[] loadKeys =
            {
                "cadpa_8", "plate_bottom_jade", "bar_slot_jade_gold",
                "bar_fill_jade_gold", "bar_head_glow", "divider_jade_gold",
            };
            foreach (string k in loadKeys)
            {
                var sp = Resources.Load<Sprite>("Art/UI/Loading/" + k);
                if (sp != null) _uiSprites["load_" + k] = sp;
            }

            string[] iconKeys =
            {
                "icon_coin", "icon_trophy", "icon_fireship", "icon_wood", "icon_swords_vs", "icon_friends",
                "icon_deck", "icon_chest_wood", "icon_chest_gold", "icon_territory",
                "icon_guide", "icon_camera_reset", "icon_chat_emote", "icon_avatar_shu", "icon_avatar_wei",
                "icon_stat_bld_hp", "icon_stat_cd", "icon_stat_atk", "icon_stat_unit_hp", "icon_stat_spd", "icon_stat_rng",
                "icon_hud_home", "icon_hud_sound_on", "icon_hud_sound_off", "icon_hud_speed",
                "icon_artifact_wood", "icon_artifact_qimen", "icon_artifact_charm", "icon_artifact_drum", "icon_artifact_seal",
                "icon_shop", "icon_quests", "icon_scroll", "icon_jade", "icon_ticket", "icon_arena_crest",
                "icon_gacha_hero_pack", "icon_gacha_artifact_pack",
            };
            foreach (string k in iconKeys)
            {
                var sp = Resources.Load<Sprite>("Art/UI/Icons/" + k);
                if (sp != null) _uiSprites[k] = sp;
            }
        }

        Sprite GetUiSprite(string key) => _uiSprites.TryGetValue(key, out var sp) ? sp : _fallbackRounded;

        void ApplyGoldSheen(Image img)
        {
            if (img == null) return;
            if (_goldSheenMat == null)
            {
                var sh = Shader.Find("SanGuo/UiGoldSheen");
                if (sh != null) _goldSheenMat = new Material(sh);
            }
            if (_goldSheenMat != null) img.material = _goldSheenMat;
        }

        public void SpawnCounterPopup(Vector3 worldPos, string text, bool isHeroSkill)
        {
            Color col = isHeroSkill ? new Color(1.00f, 0.90f, 0.34f, 1f) : new Color(1.00f, 0.62f, 0.24f, 1f);
            SpawnFloatText(worldPos + new Vector3(0f, isHeroSkill ? 0.55f : 0.25f, 0f), text, col, isHeroSkill ? 30 : 25);
        }

        Sprite GetArtSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return _fallbackRounded;
            if (_artSpriteCache.TryGetValue(resourcePath, out var cached)) return cached;
            var sp = Resources.Load<Sprite>(resourcePath);
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>(resourcePath);
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            if (sp != null) _artSpriteCache[resourcePath] = sp;
            return sp ?? _fallbackRounded;
        }

        Sprite GetUnitPortraitSprite(UnitKind kind)
        {
            if (GameDefs.Units.TryGetValue(kind, out var def))
                return GetArtSprite("Art/Units/" + def.SpriteKey);
            return GetUiSprite("icon_avatar_shu");
        }

        // ==================== 界面状态切换 ====================

        public void ShowSplash(float progress01)
        {
            if (_splashFullBg != null) _splashFullBg.SetActive(true);
            _splashPanel.SetActive(true);
            _titlePanel.SetActive(false);
            _battleHud.SetActive(false);
            _stratagemModal.SetActive(false);
            _resultModal.SetActive(false);
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllV10Modals();
            HidePowerSurge();
            float pClamped = Mathf.Clamp(progress01, 0.05f, 1f);
            if (_splashFill != null)
                _splashFill.rectTransform.anchorMax = new Vector2(pClamped, 1f);
            if (_splashHeadGlowRt != null)
                _splashHeadGlowRt.anchorMin = _splashHeadGlowRt.anchorMax = new Vector2(pClamped, 0.5f);
            if (_splashPct != null)
                _splashPct.text = $"正在铺展青瓷微缩沙盘… {Mathf.RoundToInt(progress01 * 100f)}%";
        }

        public void ShowTitle(PlayerProgress prog, int selectedStage, bool isOnline = true)
        {
            _selectedStageIdx = Mathf.Clamp(selectedStage, 0, GameDefs.Stages.Length - 1);
            if (_splashFullBg != null) _splashFullBg.SetActive(false);
            _splashPanel.SetActive(false);
            _titlePanel.SetActive(true);
            _battleHud.SetActive(false);
            _stratagemModal.SetActive(false);
            _resultModal.SetActive(false);
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllV10Modals();
            ClearWorldOverlays();
            ClearFlyingOrbs();
            RefreshTitleState(prog, isOnline);
        }

        public void RefreshTitleState(PlayerProgress prog, bool isOnline = true)
        {
            if (prog == null) return;
            prog.EnsureInitialized();

            if (_titleNameTxt != null) _titleNameTxt.text = prog.NickName;
            if (_titleRankTxt != null) _titleRankTxt.text = $"{MasterCatalog.RankNameForV10(prog.Trophies)} · {prog.Trophies}杯";
            if (_titleOnlineDotTxt != null)
            {
                _titleOnlineDotTxt.text = isOnline ? "● 在线" : "● 本地";
                _titleOnlineDotTxt.color = isOnline ? ColJadeBright : new Color(0.82f, 0.84f, 0.82f, 1f);
            }
            if (_titleWoodTxt != null) _titleWoodTxt.text = prog.Wood.ToString("N0");
            if (_titleCoinsTxt != null) _titleCoinsTxt.text = prog.Coins.ToString("N0");
            if (_titleJadeTxt != null) _titleJadeTxt.text = prog.Jade.ToString("N0");
            if (_titlePowerTxt != null) _titlePowerTxt.text = prog.Power.ToString("N0");
            if (_titleTicketTxt != null) _titleTicketTxt.text = $"演武令 {prog.ArenaTickets}";

            if (_lobbySessionRef != null && !_lobbyIsArenaMode)
            {
                int nextSt = Mathf.Clamp(prog.HighestCampaignStage + 1, 1, 60);
                var cst = MasterCatalog.GetCampaignStage(nextSt);
                string cleanTitle = cst.Title.Replace(" · ", "  ");
                if (_titleArenaRibbonTxt != null) _titleArenaRibbonTxt.text = cleanTitle;
                if (_titleArenaSubTxt != null) _titleArenaSubTxt.text = $"推荐战力 {cst.RecommendedPower:N0}";
                if (_titleArenaIslandImg != null)
                {
                    string islandKey = cst.MapVariant % 3 == 0 ? "arena_island_1" : (cst.MapVariant % 3 == 1 ? "arena_island_2" : "arena_island_3");
                    _titleArenaIslandImg.sprite = GetUiSprite(islandKey);
                }
                if (_titleStartBtnTxt != null) _titleStartBtnTxt.text = $"   出征 第{cst.StageNumber}关";
            }
            else
            {
                var st = GameDefs.Stages[_selectedStageIdx];
                if (_titleArenaRibbonTxt != null) _titleArenaRibbonTxt.text = $"{st.Code}  {st.Title}";
                if (_titleArenaSubTxt != null) _titleArenaSubTxt.text = "公平演武 · 胜+28杯";
                if (_titleArenaIslandImg != null)
                {
                    string islandKey = _selectedStageIdx == 0 ? "arena_island_1" : (_selectedStageIdx == 1 ? "arena_island_2" : "arena_island_3");
                    _titleArenaIslandImg.sprite = GetUiSprite(islandKey);
                }
                if (_titleStartBtnTxt != null) _titleStartBtnTxt.text = "   公平演武对战";
            }

            if (_modeCampBg != null) _modeCampBg.sprite = GetUiSprite(!_lobbyIsArenaMode ? "ui_btn_gold" : "ui_btn_slate");
            if (_modeArenaBg != null) _modeArenaBg.sprite = GetUiSprite(_lobbyIsArenaMode ? "ui_btn_gold" : "ui_btn_slate");

            // 24 档奖杯进阶条（精炼短文紧贴岛台底座，点击直达奖杯之路！）
            int nextGoal = 3300;
            int prevGoal = 0;
            for (int i = 0; i < MasterCatalog.TrophyMilestones.Length; i++)
            {
                if (prog.Trophies < MasterCatalog.TrophyMilestones[i].RequiredTrophies)
                {
                    nextGoal = MasterCatalog.TrophyMilestones[i].RequiredTrophies;
                    prevGoal = i > 0 ? MasterCatalog.TrophyMilestones[i - 1].RequiredTrophies : 0;
                    break;
                }
            }
            string nextRank = MasterCatalog.RankNameForV10(nextGoal);
            float ratio = Mathf.Clamp01((prog.Trophies - prevGoal) / (float)Mathf.Max(1, nextGoal - prevGoal));
            if (_titleTrophyFill != null)
                _titleTrophyFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(ratio, 0.06f, 1f), 1f);
            if (_titleTrophyRoadTxt != null)
                _titleTrophyRoadTxt.text = $"{prog.Trophies} / {nextGoal} 杯  ·  {nextRank}";

            RefreshLobbyNavAndChestsV10(prog);

            if (_deckModal != null && _deckModal.activeSelf) RefreshDeckModal(prog);
            if (_terrModal != null && _terrModal.activeSelf) RefreshTerritoryModal(prog);
            if (_profileModal != null && _profileModal.activeSelf) RefreshProfileHub(prog);
            if (_lobbySessionRef != null)
            {
                RefreshFtueGuideChip(_lobbySessionRef);
                if (_shopModal != null && _shopModal.activeSelf) RefreshShopModal(_lobbySessionRef);
                if (_deckV10Modal != null && _deckV10Modal.activeSelf) RefreshDeckV10Modal(_lobbySessionRef);
                if (_terrV10Modal != null && _terrV10Modal.activeSelf) RefreshTerritoryV10Modal(_lobbySessionRef);
                if (_questV10Modal != null && _questV10Modal.activeSelf) RefreshQuestHubV10Modal(_lobbySessionRef);
                if (_campaignModal != null && _campaignModal.activeSelf) RefreshCampaignV10Modal(_lobbySessionRef);
                if (_trophyRoadModal != null && _trophyRoadModal.activeSelf) RefreshTrophyRoadModal(_lobbySessionRef);
            }
        }

        public void RefreshTitleStateV10(GameSession session, bool isOnline, bool isArenaMode)
        {
            _lobbySessionRef = session;
            _lobbyIsArenaMode = isArenaMode;
            if (session != null) RefreshTitleState(session.Progress, isOnline);
        }

        void RefreshLobbyNavAndChestsV10(PlayerProgress prog)
        {
            long now = _lobbySessionRef != null ? _lobbySessionRef.NowUtcSec : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var liveOps = _lobbySessionRef?.LiveOps;

            // 5 格商业底栏锁标（≤5字）+ 克制红点（当前所在的【出征】页不重复亮红点，告别五灯全亮杂乱感！）
            FeatureId[] navFeatures = { FeatureId.Shop, FeatureId.Deck, FeatureId.Campaign, FeatureId.Territory, FeatureId.QuestHub };
            for (int i = 0; i < navFeatures.Length; i++)
            {
                var fid = navFeatures[i];
                bool unlocked = FeatureRegistry.IsUnlocked(prog, fid, liveOps);
                bool hasDot = fid != FeatureId.Campaign && FeatureRegistry.HasRedDot(prog, fid, now, liveOps);
                if (_navRedDots.TryGetValue(fid, out var dotGo) && dotGo != null)
                    dotGo.SetActive(hasDot);
                if (_navLockBadges.TryGetValue(fid, out var lockGo) && lockGo != null)
                    lockGo.SetActive(!unlocked);
                if (_navLockTexts.TryGetValue(fid, out var lockTxt) && lockTxt != null)
                    lockTxt.text = FeatureRegistry.GetShortLockTag(fid);
            }
            if (_deckRedDotWing != null)
                _deckRedDotWing.SetActive(FeatureRegistry.HasRedDot(prog, FeatureId.Campaign, now, liveOps));

            // 侧翼精巧浮标（左：连胜火焰 | 右：领地挂机税赋 — 紧贴左右边距，彻底还中央悬浮微缩岛 100% 呼吸感！）
            if (_lobbyStreakBadgeGo != null)
            {
                bool showStreak = prog.WinStreak >= 2;
                _lobbyStreakBadgeGo.SetActive(showStreak);
                if (showStreak && _lobbyStreakTxt != null)
                    _lobbyStreakTxt.text = $"★ {prog.WinStreak}连胜 +{Math.Min(3, prog.WinStreak) * 10}金";
            }
            if (_lobbyIdleBadgeGo != null)
            {
                bool terrOpen = FeatureRegistry.IsUnlocked(prog, FeatureId.Territory, liveOps);
                int maxH = _lobbySessionRef?.LiveOps?.tuning != null ? Math.Max(4, _lobbySessionRef.LiveOps.tuning.offlineMaxHours) : 12;
                var idle = EconomyService.ComputeIdleTerritoryRewards(prog, now, maxH);
                bool showIdle = terrOpen && !idle.IsEmpty;
                _lobbyIdleBadgeGo.SetActive(showIdle);
                if (showIdle && _lobbyIdleTxt != null)
                    _lobbyIdleTxt.text = $"税赋 +{idle.Coins}";
            }

            // 4 槽真实倒计时军匣刷新
            prog.EnsureV10Integrity(now);
            for (int i = 0; i < _chestSlots.Count && i < prog.TimedChests.Length; i++)
            {
                var slot = prog.TimedChests[i];
                var ui = _chestSlots[i];
                if (!slot.IsEmpty)
                {
                    bool isGold = slot.Tier >= 2;
                    bool ready = slot.IsReady(now);
                    ui.Bg.sprite = GetUiSprite(ready ? "ui_card_gold" : (slot.Tier >= 3 ? "ui_card_legend" : (slot.Tier == 2 ? "ui_card_epic" : "ui_card_jade")));
                    ui.Bg.color = Color.white;
                    ui.Icon.sprite = GetUiSprite(isGold ? "icon_chest_gold" : "icon_chest_wood");
                    ui.Icon.color = Color.white;
                    ui.NameTxt.text = EconomyService.ChestTierName(slot.Tier);
                    ui.NameTxt.color = ColCreamText;
                    if (ready)
                    {
                        ui.ActionTxt.text = "★ 点击开启";
                        ui.ActionTxt.color = ColGoldTrim;
                    }
                    else if (slot.IsCounting)
                    {
                        long rem = slot.RemainingSec(now);
                        ui.ActionTxt.text = $"{rem / 60:00}:{rem % 60:00} 加速";
                        ui.ActionTxt.color = ColJadeBright;
                    }
                    else
                    {
                        int mins = Mathf.Max(1, (slot.DurationSec > 0 ? slot.DurationSec : EconomyService.ChestDurationSec(slot.Tier)) / 60);
                        ui.ActionTxt.text = $"解锁 ({mins}分)";
                        ui.ActionTxt.color = ColCreamText;
                    }
                    ui.Btn.interactable = true;
                }
                else
                {
                    ui.Bg.sprite = GetUiSprite("ui_card_mahogany");
                    ui.Bg.color = new Color(0.70f, 0.72f, 0.72f, 0.62f);
                    ui.Icon.sprite = GetUiSprite("icon_chest_wood");
                    ui.Icon.color = new Color(0.42f, 0.42f, 0.42f, 0.34f);
                    ui.NameTxt.text = "空军匣";
                    ui.NameTxt.color = new Color(0.74f, 0.76f, 0.74f, 0.62f);
                    ui.ActionTxt.text = "胜场掉落";
                    ui.ActionTxt.color = new Color(0.66f, 0.70f, 0.70f, 0.54f);
                    ui.Btn.interactable = false;
                }
            }
        }

        public void TickLobbyIdle(float dt)
        {
            if (_titleArenaIslandRt != null && _titlePanel != null && _titlePanel.activeSelf)
            {
                float hover = Mathf.Sin(Time.unscaledTime * 1.9f) * 8f;
                _titleArenaIslandRt.anchoredPosition = new Vector2(0f, 134f + hover);
                if (_islandShadowRt != null)
                {
                    float shScale = 1f - (hover / 8f) * 0.055f;
                    _islandShadowRt.localScale = new Vector3(shScale, shScale, 1f);
                }
                for (int e = 0; e < _lobbyEmbers.Count; e++)
                {
                    var ert = _lobbyEmbers[e];
                    if (ert == null) continue;
                    float t = Time.unscaledTime * (0.45f + (e % 3) * 0.14f) + e * 1.15f;
                    float ex = ((e % 4) - 1.5f) * 195f + Mathf.Sin(t * 1.3f) * 24f;
                    float ey = -110f + ((t * 54f) % 460f);
                    ert.anchoredPosition = new Vector2(ex, ey);
                    float pulse = 0.65f + 0.35f * Mathf.Sin(t * 3.2f);
                    ert.localScale = new Vector3(pulse, pulse, 1f);
                }
            }
            if (_startBattleBtnRt != null && _titlePanel != null && _titlePanel.activeSelf)
            {
                float hb = 1f + Mathf.Sin(Time.unscaledTime * 3.1f) * 0.015f;
                _startBattleBtnRt.localScale = new Vector3(hb, hb, 1f);
            }
            if (_lobbySessionRef != null && _titlePanel != null && _titlePanel.activeSelf)
            {
                _chestTickAccum += dt;
                if (_chestTickAccum >= 1f)
                {
                    _chestTickAccum = 0f;
                    RefreshLobbyNavAndChestsV10(_lobbySessionRef.Progress);
                }
            }
            if (_tv10NextPulseIdx >= 0 && _terrV10Modal != null && _terrV10Modal.activeSelf && _tv10NextPulseIdx < _tv10HexNodes.Count)
            {
                float tp = 1f + 0.11f * Mathf.Sin(Time.unscaledTime * 5.2f);
                _tv10HexNodes[_tv10NextPulseIdx].Bg.rectTransform.localScale = new Vector3(tp, tp, 1f);
            }
            TickGachaCeremony(dt);
            UpdateV10BannerTimers(dt);
            UpdateJuiceEffects(dt);
        }

        public void ShowBattle(BattleSim sim, int pingMs = 48)
        {
            if (_splashFullBg != null) _splashFullBg.SetActive(false);
            _splashPanel.SetActive(false);
            _titlePanel.SetActive(false);
            _battleHud.SetActive(true);
            _stratagemModal.SetActive(false);
            _resultModal.SetActive(false);
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllV10Modals();
            HidePowerSurge();
            ClearWorldOverlays();
            ClearFlyingOrbs();
            if (_cutInGo != null) _cutInGo.SetActive(false);
            _cutInTimer = 0f;
            if (_bannerGo != null) _bannerGo.SetActive(false);
            _bannerTimer = 0f;
            if (_inspectGo != null) _inspectGo.SetActive(false);
            if (_emoteBubbleGo != null) _emoteBubbleGo.SetActive(false);
            string oppShort = sim.Opponent != null && !string.IsNullOrEmpty(sim.Opponent.nickName) ? sim.Opponent.nickName : "敌军守将";
            int oppDot = oppShort.IndexOf('·');
            if (oppDot > 0) oppShort = oppShort.Substring(0, oppDot).Trim();
            _stageTagTxt.text = sim.CampaignStage != null
                ? $"第{sim.CampaignStage.StageNumber}关 {sim.CampaignStage.ChapterName} · VS {oppShort}"
                : $"{sim.Stage.Title} · VS {oppShort}";
            if (_netBadgeTxt != null)
            {
                _netBadgeTxt.text = sim.IsLivePeerPvp ? $"实时联机 {pingMs}ms"
                                  : (sim.Opponent.isGhost ? "云端镜像对战" : "天梯联机实战");
            }
            SyncBattleHud(sim, 1f, false, false);
        }

        public void ShowStratagemModal(List<StratagemDef> choices)
        {
            _stratagemModal.SetActive(true);
            for (int i = 0; i < _stratCards.Count; i++)
            {
                bool has = i < choices.Count;
                _stratCards[i].Btn.gameObject.SetActive(has);
                if (!has) continue;
                var c = choices[i];
                _stratCards[i].Bg.sprite = GetUiSprite(c.IsGolden ? "ui_card_gold" : "ui_card_jade");
                _stratCards[i].Bg.color = Color.white;
                _stratCards[i].Tag.text = c.IsGolden ? $"★ 金策 · {c.Tag}" : $"锦囊 · {c.Tag}";
                _stratCards[i].Tag.color = c.IsGolden ? ColGoldTrim : new Color(0.68f, 0.98f, 0.84f, 1f);
                _stratCards[i].Title.text = c.Title;
                _stratCards[i].Desc.text = c.Desc;
            }
        }

        public void HideStratagemModal() => _stratagemModal.SetActive(false);

        public void ShowResultModal(BattleSim sim, PlayerProgress prog)
        {
            _lastMatchWon = sim.Winner == Faction.Player;
            _doubleClaimed = false;
            ClearCardReveals();
            ClearFloatTexts();
            _resultModal.SetActive(true);
            _stratagemModal.SetActive(false);
            HideAllMetaModals();

            _resTitleTxt.text = _lastMatchWon ? "攻城大捷" : "暂退整军";
            _resTitleTxt.color = _lastMatchWon ? ColGoldTrim : new Color(1f, 0.68f, 0.58f, 1f);

            var mvpCard = MasterCatalog.GetCard(sim.MvpCardId >= 0 ? sim.MvpCardId : 0);
            _resMvpHeroImg.sprite = GetArtSprite(mvpCard.SpriteKey);
            string streakNote = (_lastMatchWon && prog.WinStreak >= 2) ? $" · {prog.WinStreak}连胜火热！" : "";
            _resMvpTagTxt.text = _lastMatchWon ? $"★ 本局 MVP · {mvpCard.Name}{streakNote} ★" : $"整军再战 · 主力 {mvpCard.Name}";
            _resReasonTxt.text = sim.EndReason;

            int woodGain = _lastMatchWon ? (sim.Stage.RewardWood + sim.WoodEarnedInMatch) : Mathf.Max(30, sim.WoodEarnedInMatch);
            int coinGain = _lastMatchWon ? sim.Stage.RewardCoins : 60;
            int trophyDelta = _lastMatchWon ? 28 : (prog.Trophies <= 860 ? -6 : -16);
            string deltaStr = trophyDelta >= 0 ? $"+{trophyDelta}" : $"{trophyDelta}";

            _resRew1Txt.text = $"木材 +{woodGain}";
            _resRew2Txt.text = $"金币 +{coinGain}";
            if (_lastMatchWon && sim.ChestAwardedInMatch)
            {
                _resRew3Icon.sprite = GetUiSprite(sim.Stage.Index >= 1 ? "icon_chest_gold" : "icon_chest_wood");
                _resRew3Txt.text = "军匣 ×1";
            }
            else
            {
                _resRew3Icon.sprite = GetUiSprite("icon_trophy");
                _resRew3Txt.text = $"{deltaStr} 奖杯";
            }

            _resStatsTxt.text = $"占城比分：我军 {sim.PlayerTileCount} 格  vs  {sim.Opponent.nickName} {sim.EnemyTileCount} 格\n"
                              + $"段位：{MasterCatalog.RankNameForV10(prog.Trophies)} · {prog.Trophies}杯 ({deltaStr})   |   歼敌 {sim.PlayerUnitsKilled} · 合营 {sim.MergeCountInMatch} 次";

            _resDoubleBtn.gameObject.SetActive(true);
            _resDoubleBtn.interactable = true;
            _resPrimaryBtnTxt.text = _lastMatchWon ? (sim.IsFairArenaMode ? "继续公平演武" : "出征下一关") : "满怒+60金 立刻复仇";
        }

        public void MarkDoubleRewardClaimed()
        {
            _doubleClaimed = true;
            if (_resDoubleBtn != null) _resDoubleBtn.interactable = false;
        }

        public void ShowToastBanner(string text, float duration = 2.2f)
        {
            if (_bannerGo == null) return;
            _bannerTxt.text = text;
            _bannerGo.SetActive(true);
            _bannerTimer = duration;
        }

        public void HideToastBanner()
        {
            _bannerTimer = 0f;
            if (_bannerGo != null) _bannerGo.SetActive(false);
        }

        public void HideHeroCutIn()
        {
            _cutInTimer = 0f;
            if (_cutInGo != null) _cutInGo.SetActive(false);
        }

        public void ClearCardReveals()
        {
            foreach (var cr in _cardReveals) if (cr.Go != null) Destroy(cr.Go);
            _cardReveals.Clear();
        }

        public void ClearFloatTexts()
        {
            foreach (var ft in _floatTexts) if (ft.Go != null) Destroy(ft.Go);
            _floatTexts.Clear();
        }

        /// <summary>触发 1:25 非阻塞全宽斜切【传奇名将降临】英雄登场横幅（自动清场建营小卡，修复 P1-3！）。</summary>
        public void ShowHeroCutIn(string title, string sub, UnitKind heroKind, float duration = 2.6f)
        {
            if (_cutInGo == null) return;
            ClearCardReveals();
            _bannerTimer = 0f;
            if (_bannerGo != null) _bannerGo.SetActive(false);
            _cutInHeroImg.sprite = GetUnitPortraitSprite(heroKind);
            _cutInTitleTxt.text = title;
            _cutInSubTxt.text = sub;
            _cutInGo.SetActive(true);
            _cutInTimer = duration;
        }

        /// <summary>点击任意已建我方建筑时，呼出扎实底部视察操作栏（支持原地花费军饷直升 2★/3★ 或拆迁返 50%！）。</summary>
        public void ShowBuildingInspector(BuildingState b, PlayerProgress prog, BattleSim sim = null)
        {
            if (_inspectGo == null || b == null) return;
            _inspectGo.SetActive(true);
            _inspectTimer = 4.2f;
            _inspectedCoord = b.Coord;
            bool canModify = b.Faction == Faction.Player && b.Kind != BuildingKind.Citadel;
            if (_inspectDemolishBtn != null)
                _inspectDemolishBtn.gameObject.SetActive(canModify);
            if (_inspectUpgradeBtn != null)
            {
                _inspectUpgradeBtn.gameObject.SetActive(canModify);
                if (canModify)
                {
                    int upCost = sim != null ? sim.GetBuildingUpgradeCost(b)
                               : (b.StarLevel >= 3 ? 0 : (b.StarLevel == 1 ? (b.Kind == BuildingKind.Barracks ? 80 : 75) : (b.Kind == BuildingKind.Barracks ? 160 : 150)));
                    bool maxed = b.StarLevel >= 3 || upCost <= 0;
                    bool afford = !maxed && (sim == null || sim.PlayerGold >= upCost);
                    _inspectUpgradeBtn.interactable = !maxed;
                    var uBg = _inspectUpgradeBtn.GetComponent<Image>();
                    if (uBg != null) uBg.sprite = GetUiSprite(maxed ? "ui_btn_slate" : (afford ? "ui_btn_gold" : "ui_btn_slate"));
                    if (_inspectUpgradeTxt != null)
                    {
                        _inspectUpgradeTxt.text = maxed ? "已满 3★" : $"升{b.StarLevel + 1}★ {upCost}金";
                        _inspectUpgradeTxt.color = (!maxed && afford) ? ColDarkInk : ColCreamText;
                    }
                }
            }

            string star = b.StarLevel >= 3 ? "★★★" : (b.StarLevel >= 2 ? "★★" : "★");
            if (b.Kind == BuildingKind.Granary)
            {
                int lv = prog.GetCardLevel(4);
                int basePay = GameDefs.GranaryBasePayout + prog.GetGranaryBonusPayout();
                int pay = Mathf.RoundToInt(basePay * (b.StarLevel >= 3 ? 2.35f : (b.StarLevel >= 2 ? 1.60f : 1f)));
                _inspectRingImg.color = ColGoldTrim;
                _inspectPortImg.sprite = GetArtSprite("Art/Buildings/bld_granary");
                _inspectTitleTxt.text = $"屯田粮仓  {star}  Lv.{lv}";
                _inspectStatsTxt.text = $"血量 {Mathf.CeilToInt(b.Hp)}/{Mathf.CeilToInt(b.MaxHp)} · 每5秒产 +{pay} 金";
            }
            else if (b.Kind == BuildingKind.Tower)
            {
                int tCid = b.CardId >= 0 ? b.CardId : 16;
                var tDef = MasterCatalog.GetCard(tCid);
                int lv = prog.GetOwnedCard(tCid).Level;
                _inspectRingImg.color = RarityRingColor(tDef.Rarity);
                _inspectPortImg.sprite = GetArtSprite(tDef.SpriteKey);
                _inspectTitleTxt.text = $"{tDef.Name}  {star}  Lv.{lv}";
                string tNote = tCid == 17 ? "范围烈焰溅射+灼烧" : (tCid == 23 ? "3连环闪电链+减速" : "高速精准点射敌军");
                _inspectStatsTxt.text = $"血量 {Mathf.CeilToInt(b.Hp)}/{Mathf.CeilToInt(b.MaxHp)} · {tNote}";
            }
            else
            {
                bool useCard = b.CardId >= 0 && b.CardId < MasterCatalog.Cards.Length;
                var cdef = useCard ? MasterCatalog.Cards[b.CardId] : null;
                var udef = GameDefs.Units[b.SpawnUnit];
                Rarity rar = useCard ? cdef.Rarity : udef.Rarity;
                string cName = useCard ? cdef.Name : udef.Name;
                int lv = useCard ? prog.GetOwnedCard(b.CardId).Level : prog.GetCardLevel(0);
                var arch = BattleSim.ResolveTroopArchetype(b.CardId, b.SpawnUnit);
                string counterTag = arch == TroopArchetype.Cavalry ? "铁骑·克远程"
                                  : arch == TroopArchetype.Infantry ? "步盾·克骑兵"
                                  : (arch == TroopArchetype.Archer || arch == TroopArchetype.Mage) ? $"{BattleSim.ArchetypeShortName(arch)}·克步重"
                                  : $"{BattleSim.ArchetypeShortName(arch)}·破城主力";
                _inspectRingImg.color = RarityRingColor(rar);
                _inspectPortImg.sprite = useCard ? GetArtSprite(cdef.SpriteKey) : GetUnitPortraitSprite(b.SpawnUnit);
                _inspectTitleTxt.text = $"{cName}营  {star} · {counterTag} · Lv.{lv}";
                _inspectStatsTxt.text = $"血量 {Mathf.CeilToInt(b.Hp)}/{Mathf.CeilToInt(b.MaxHp)} · {b.ActionInterval:F1}s出兵";
            }
        }

        public void HideBuildingInspector()
        {
            _inspectTimer = 0f;
            if (_inspectGo != null) _inspectGo.SetActive(false);
        }

        public void ShowEmoteCallout(string text)
        {
            if (_emoteBubbleGo == null) return;
            _emoteBubbleTxt.text = text;
            _emoteBubbleGo.SetActive(true);
            _emoteTimer = 1.85f;
        }

        /// <summary>建营/2★3★合营瞬间在六边形格上方弹出带色框稀有度武将立绘卡（全面支持 24 卡实时立绘与名称！）。</summary>
        public void SpawnCardRevealPopup(Vector3 worldPos, UnitKind unitKind, Rarity rarity, int starLevel, int cardId = -1)
        {
            if (_cardRevealRoot == null || _cutInTimer > 0f) return;
            if (rarity == Rarity.Common && starLevel < 2) return;
            while (_cardReveals.Count >= 3)
            {
                if (_cardReveals[0].Go != null) Destroy(_cardReveals[0].Go);
                _cardReveals.RemoveAt(0);
            }

            bool hasCard = cardId >= 0 && cardId < MasterCatalog.Cards.Length;
            string dispName = hasCard ? MasterCatalog.Cards[cardId].Name : GameDefs.Units[unitKind].Name;
            Sprite portSpr = hasCard ? GetArtSprite(MasterCatalog.Cards[cardId].SpriteKey) : GetUnitPortraitSprite(unitKind);
            var cardRt = MakeSlicedBox("CardReveal", _cardRevealRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118, 144), RarityCardSkin(rarity));
            cardRt.GetComponent<Image>().raycastTarget = false;

            string rarLbl = starLevel >= 3 ? "★★★ 无双" : (starLevel >= 2 ? "★★ 合营" : GameDefs.RarityName(rarity));
            var rTxt = MakeText("Rar", cardRt, rarLbl, _heavyFont, 19, RarityTextColor(rarity), TextAnchor.MiddleCenter);
            rTxt.rectTransform.anchoredPosition = new Vector2(0, 52);
            rTxt.rectTransform.sizeDelta = new Vector2(108, 26);
            AddShadowOutline(rTxt.gameObject, new Color(0.04f, 0.03f, 0.02f, 0.96f));

            var artGo = new GameObject("Portrait");
            artGo.transform.SetParent(cardRt, false);
            var artRt = artGo.AddComponent<RectTransform>();
            artRt.anchoredPosition = new Vector2(0, 4);
            artRt.sizeDelta = new Vector2(78, 78);
            var artImg = artGo.AddComponent<Image>();
            artImg.sprite = portSpr;
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;

            var nTxt = MakeText("Name", cardRt, dispName, _heavyFont, 18, ColCreamText, TextAnchor.MiddleCenter);
            nTxt.rectTransform.anchoredPosition = new Vector2(0, -50);
            nTxt.rectTransform.sizeDelta = new Vector2(110, 26);
            AddShadowOutline(nTxt.gameObject, new Color(0.04f, 0.03f, 0.02f, 0.96f));

            cardRt.anchoredPosition = ClampFloatPos(PortraitViewport.WorldToPhoneLocal(worldPos + new Vector3(0f, 0.9f, 0f)));
            _cardReveals.Add(new CardRevealUi
            {
                Go = cardRt.gameObject,
                Rt = cardRt,
                WorldPos = worldPos + new Vector3(0f, 0.9f, 0f),
                Age = 0f,
                Duration = starLevel >= 2 ? 1.85f : 1.45f,
            });
        }

        public void SpawnFloatText(Vector3 worldPos, string text, Color color, int fontSize = 27)
        {
            if (PortraitViewport.FloatLayer == null) return;
            bool isDmg = !string.IsNullOrEmpty(text) && text[0] == '-';
            // 抬高至单位/建筑顶冠上方并做多轨道防重叠避让，彻底杜绝飘字互叠或压盖兵营进度环！
            Vector3 baseWorld = worldPos + new Vector3(0f, isDmg ? 0.95f : 1.35f, 0f);
            Vector2 targetPos = ClampFloatPos(PortraitViewport.WorldToPhoneLocal(baseWorld));

            if (isDmg)
            {
                int dmgCount = 0;
                for (int i = 0; i < _floatTexts.Count; i++)
                {
                    if (_floatTexts[i].Label != null && _floatTexts[i].Label.text.StartsWith("-"))
                    {
                        dmgCount++;
                        if (Vector2.Distance(_floatTexts[i].Rt.anchoredPosition, targetPos) < 88f)
                            return;
                    }
                }
                if (dmgCount >= 3) return;
            }

            // 垂直错位防叠：避开全部活跃飘字与全部建筑 ProdRingWell
            for (int attempt = 0; attempt < 6; attempt++)
            {
                bool hit = false;
                for (int i = 0; i < _floatTexts.Count; i++)
                {
                    var p = _floatTexts[i].Rt.anchoredPosition;
                    if (Mathf.Abs(p.x - targetPos.x) < 210f && Mathf.Abs(p.y - targetPos.y) < 58f)
                    {
                        hit = true;
                        break;
                    }
                }
                if (!hit)
                {
                    foreach (var kv in _bldOverlays)
                    {
                        if (kv.Value.RingRt == null) continue;
                        var rp = kv.Value.RingRt.anchoredPosition;
                        if (Mathf.Abs(rp.x - targetPos.x) < 150f && Mathf.Abs(rp.y - targetPos.y) < 64f)
                        {
                            hit = true;
                            break;
                        }
                    }
                }
                if (!hit) break;
                targetPos.y += 62f;
                targetPos = ClampFloatPos(targetPos);
            }

            while (_floatTexts.Count >= 5)
            {
                if (_floatTexts[0].Go != null) Destroy(_floatTexts[0].Go);
                _floatTexts.RemoveAt(0);
            }
            var go = new GameObject("FloatTxt");
            go.transform.SetParent(PortraitViewport.FloatLayer, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(360f, 52f);
            var t = go.AddComponent<Text>();
            t.font = _heavyFont;
            t.fontSize = Mathf.Max(22, fontSize);
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.text = text;
            t.raycastTarget = false;
            AddShadowOutline(go, new Color(0.06f, 0.04f, 0.03f, 0.95f));

            rt.anchoredPosition = targetPos;
            _floatTexts.Add(new FloatTextUi { Go = go, Rt = rt, Label = t, WorldPos = baseWorld, BaseScreenPos = targetPos, Age = 0f, Duration = isDmg ? 0.68f : 0.95f });
        }

        // ==================== 局内实时 HUD 与世界叠层同步 ====================

        public void SyncBattleHud(BattleSim sim, float speedMult, bool muted, bool isCameraPanned = false)
        {
            if (sim == null || !_battleHud.activeSelf) return;

            _pTileTxt.text = $"蜀 {sim.PlayerTileCount}";
            _eTileTxt.text = $"敌 {sim.EnemyTileCount}";
            int total = Mathf.Max(1, sim.PlayerTileCount + sim.EnemyTileCount);
            _tileRatioFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(sim.PlayerTileCount / (float)total, 0.05f, 0.95f), 1f);

            int sec = Mathf.CeilToInt(sim.RemainingTime);
            _timerTxt.text = $"{sec / 60:00}:{sec % 60:00}";
            _timerTxt.color = sim.IsFeverClimax ? ColCinnabar : ColGoldTrim;
            // v1.0.5 单层精简顶栏：狂潮/据点状态融合进中央时钟副标，彻底撤除多余的第二排悬浮丸！
            if (_stageTagTxt != null)
            {
                if (sim.IsFeverClimax)
                {
                    _stageTagTxt.text = "★ 决战狂潮 · 产兵+30%";
                    _stageTagTxt.color = ColGoldTrim;
                }
                else if (sim.ActiveLandmark != LandmarkKind.None)
                {
                    string ow = sim.LandmarkOwner == Faction.Player ? "蜀占" : (sim.LandmarkOwner == Faction.Enemy ? "敌占" : "中立");
                    string lName = sim.ActiveLandmark == LandmarkKind.LotusPond ? "青莲池"
                                 : sim.ActiveLandmark == LandmarkKind.WarDrum ? "擂鼓台"
                                 : sim.ActiveLandmark == LandmarkKind.EastWindAltar ? "东风坛"
                                 : sim.ActiveLandmark == LandmarkKind.WuchaoGranary ? "乌巢仓"
                                 : sim.ActiveLandmark == LandmarkKind.HulaoBeacon ? "虎牢火" : "七星灯";
                    string stPrefix = sim.CampaignStage != null ? $"第{sim.CampaignStage.StageNumber}关" : sim.Stage.Title;
                    _stageTagTxt.text = $"{stPrefix} · {lName}({ow})";
                    _stageTagTxt.color = sim.LandmarkOwner == Faction.Player ? ColJadeBright
                                       : (sim.LandmarkOwner == Faction.Enemy ? new Color(1f, 0.72f, 0.64f, 1f) : new Color(0.95f, 0.93f, 0.86f, 0.94f));
                }
            }
            if (_netBadgeBg != null && _netBadgeBg.gameObject.activeSelf)
                _netBadgeBg.gameObject.SetActive(false);

            // 平滑滚动军饷里程表（收金币时丝滑滚动递增！）
            if (_displayedGold < 0f) _displayedGold = sim.PlayerGold;
            else _displayedGold = Mathf.MoveTowards(_displayedGold, sim.PlayerGold, Mathf.Max(28f, Mathf.Abs(sim.PlayerGold - _displayedGold) * 9f) * Time.unscaledDeltaTime);
            _goldTxt.text = $"{Mathf.FloorToInt(_displayedGold + 0.01f)}";
            if (_goldRateTxt != null)
                _goldRateTxt.text = $"+{sim.PlayerGoldPerSec:F1}/s";
            // 仅在真正激活阵营羁绊/倍兵/狂潮增益时显示纤细左下角加成条，平时保持底部绝对洁净！
            bool showSyn = sim.ShuSynergyCount >= 4 || sim.DoubleSpawnTimer > 0f || sim.IsFeverClimax;
            if (_synergyTxt != null && _synergyTxt.transform.parent != null)
                _synergyTxt.transform.parent.gameObject.SetActive(showSyn);
            if (showSyn && _synergyTxt != null)
            {
                string syn = sim.DoubleSpawnTimer > 0f ? $"★ 连营倍兵 {Mathf.CeilToInt(sim.DoubleSpawnTimer)}s"
                           : sim.IsFeverClimax ? $"★ 决战狂潮 · 蜀营 {sim.ShuSynergyCount}"
                           : sim.ShuSynergyCount >= 6 ? $"★ 蜀营 {sim.ShuSynergyCount} · 产兵+24%"
                           : $"★ 蜀营 {sim.ShuSynergyCount} · 产兵+12%";
                _synergyTxt.text = syn;
            }
            _speedTxt.text = speedMult > 1.2f ? "1.5×" : "1.0×";
            if (_audioIconImg != null)
                _audioIconImg.sprite = GetUiSprite(muted ? "icon_hud_sound_off" : "icon_hud_sound_on");
            if (_audioTxt != null) _audioTxt.text = muted ? "静音" : "音效";

            // 仅当玩家拖屏偏移过视角时才显示「镜头复位」按钮，居中态零杂乱！
            if (_camResetBtn != null && _camResetBtn.gameObject.activeSelf != isCameraPanned)
                _camResetBtn.gameObject.SetActive(isCameraPanned);

            float ult01 = Mathf.Clamp01(sim.UltimateCharge / 100f);
            _ultRingFillImg.fillAmount = ult01;
            _ultBtn.interactable = sim.UltimateReady;
            _ultMedallionImg.sprite = GetUiSprite(sim.UltimateReady ? "ui_ult_medallion_ready" : "ui_ult_medallion");
            var activeArt = MasterCatalog.GetArtifact((ArtifactId)Mathf.Clamp(sim.Progress != null ? sim.Progress.ActiveArtifactId : 0, 0, MasterCatalog.Artifacts.Length - 1));
            if (_ultIconImg != null) _ultIconImg.sprite = GetUiSprite(activeArt.IconKey);
            string artShort = activeArt.Name.Length > 2 ? activeArt.Name.Substring(0, 2) : activeArt.Name;
            float soulBounce = _ultOrbPunch > 0f ? (1f + Mathf.Sin(_ultOrbPunch * Mathf.PI) * 0.09f) : 1f;
            if (sim.UltimateReady)
            {
                float s = (1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f)) * soulBounce;
                _ultBtn.transform.localScale = new Vector3(s, s, 1f);
                _ultRingFillImg.color = new Color(1.0f, 0.90f, 0.36f, 1f);
                _ultStateTxt.text = "点击释放";
                _ultStateTxt.color = ColGoldTrim;
            }
            else
            {
                _ultBtn.transform.localScale = new Vector3(soulBounce, soulBounce, 1f);
                _ultRingFillImg.color = new Color(0.96f, 0.78f, 0.32f, 0.96f);
                _ultStateTxt.text = $"{artShort} {Mathf.FloorToInt(sim.UltimateCharge)}%";
                _ultStateTxt.color = ColCreamText;
            }

            SyncWorldCostBadges(sim);
            SyncBuildingOverlays(sim);
            SyncWorldMergeButtons(sim);
            SyncFirstBattleGuideAndAirdrop(sim);
            UpdateTimedOverlays(Time.unscaledDeltaTime);
            UpdateJuiceEffects(Time.unscaledDeltaTime);
        }

        /// <summary>首战 3 步无阻塞高亮靶环（粮仓→兵营→合营2★） + 局内高意图 IAA 紧急空投浮丸（绝不弹窗强打断！）。</summary>
        void SyncFirstBattleGuideAndAirdrop(BattleSim sim)
        {
            // 1. 可选 IAA 紧急空投浮丸（建筑视察栏弹出时自动让位，确保 0 遮挡！）
            if (_airdropBtnGo != null)
            {
                bool inspectorOpen = _inspectGo != null && _inspectGo.activeSelf;
                bool showAirdrop = !sim.IsFinished && sim.EmergencyAirdropOffered && !sim.EmergencyAirdropClaimed && !inspectorOpen;
                _airdropBtnGo.SetActive(showAirdrop);
                if (showAirdrop && _airdropBtnRt != null)
                {
                    float sc = 1f + 0.045f * Mathf.Sin(Time.unscaledTime * 5.2f);
                    _airdropBtnRt.localScale = new Vector3(sc, sc, 1f);
                }
            }

            // 2. 新手第 1 关 3 步实时靶环引导（完全不挡点击，做完 3 步自动消失！）
            if (_battleGuideGo == null) return;
            bool isFirstBattle = sim.Progress != null && sim.Progress.HighestCampaignStage == 0 && !sim.IsFinished && !sim.IsPausedForStratagem;
            if (!isFirstBattle)
            {
                _battleGuideGo.SetActive(false);
                return;
            }

            Vector3 targetWorld = Vector3.zero;
            string stepText = null;
            if (sim.MergePairs.Count > 0 && sim.MergeCountInMatch == 0)
            {
                var mp = sim.MergePairs[0];
                mp.Primary.ToWorldXZ(out float x1, out float z1);
                mp.Secondary.ToWorldXZ(out float x2, out float z2);
                targetWorld = new Vector3((x1 + x2) * 0.5f, 0.8f, (z1 + z2) * 0.5f);
                stepText = "③ 点金标【合营2★】攻血飙升！";
            }
            else if (sim.BuiltCountInMatch == 0)
            {
                int bestR = int.MinValue;
                foreach (var kv in sim.Grid)
                {
                    if (kv.Value.PlayerOffer == SlotOfferKind.Granary50 && sim.PlayerGold >= 50f && kv.Key.R > bestR)
                    {
                        bestR = kv.Key.R;
                        kv.Key.ToWorldXZ(out float x, out float z);
                        targetWorld = new Vector3(x, 0.4f, z);
                        stepText = "① 点建【粮仓】滚军饷！";
                    }
                }
            }
            else if (sim.BuiltCountInMatch == 1)
            {
                int bestR = int.MinValue;
                foreach (var kv in sim.Grid)
                {
                    if ((kv.Value.PlayerOffer == SlotOfferKind.Barracks50 || kv.Value.PlayerOffer == SlotOfferKind.Mystery25)
                        && sim.PlayerGold >= GameDefs.OfferCost(kv.Value.PlayerOffer) && kv.Key.R > bestR)
                    {
                        bestR = kv.Key.R;
                        kv.Key.ToWorldXZ(out float x, out float z);
                        targetWorld = new Vector3(x, 0.4f, z);
                        stepText = "② 点建【兵营】出兵占城！";
                    }
                }
            }

            _battleGuideGo.SetActive(!string.IsNullOrEmpty(stepText));
            if (!string.IsNullOrEmpty(stepText) && _battleGuideRt != null)
            {
                _battleGuideRt.SetAsLastSibling();
                Vector2 pt = PortraitViewport.WorldToPhoneLocal(targetWorld);
                pt.x = Mathf.Clamp(pt.x, -340f, 340f);
                pt.y = Mathf.Clamp(pt.y + 84f, -640f, 640f);
                float bob = Mathf.Sin(Time.unscaledTime * 5.6f) * 8f;
                _battleGuideRt.anchoredPosition = new Vector2(pt.x, pt.y + bob);
                if (_battleGuideTxt != null) _battleGuideTxt.text = stepText;
            }
        }

        /// <summary>1:1 对标《占城大师》极简纯粹费用标签（小金铜钱 + 粗描边纯数字，买得起白金高亮，买不起鲜红警示，彻底告别黑块与冗余汉字！）。</summary>
        void SyncWorldCostBadges(BattleSim sim)
        {
            var seen = new HashSet<HexCoord>();
            foreach (var kv in sim.Grid)
            {
                var cell = kv.Value;
                if (cell.PlayerOffer == SlotOfferKind.None || cell.Building != null) continue;
                seen.Add(kv.Key);

                if (!_costBadges.TryGetValue(kv.Key, out var ui))
                {
                    ui = CreateCostBadge();
                    _costBadges[kv.Key] = ui;
                }
                cell.Coord.ToWorldXZ(out float wx, out float wz);
                Vector2 bp = PortraitViewport.WorldToPhoneLocal(new Vector3(wx, 0.22f, wz - 0.36f));
                bp.x = Mathf.Clamp(bp.x, -482f, 482f);
                ui.Rt.anchoredPosition = bp;

                int cost = GameDefs.OfferCost(cell.PlayerOffer);
                bool afford = sim.PlayerGold >= cost;
                ui.Label.text = cost.ToString();
                ui.Label.color = afford
                    ? (cost >= 250 ? new Color(1f, 0.90f, 0.28f, 1f) : new Color(1f, 0.99f, 0.88f, 1f))
                    : new Color(1.00f, 0.36f, 0.30f, 1f);
                ui.CoinImg.color = afford ? Color.white : new Color(0.95f, 0.86f, 0.84f, 0.92f);
            }

            var del = new List<HexCoord>();
            foreach (var kv in _costBadges)
            {
                if (!seen.Contains(kv.Key))
                {
                    if (kv.Value.Go != null) Destroy(kv.Value.Go);
                    del.Add(kv.Key);
                }
            }
            foreach (var k in del) _costBadges.Remove(k);
        }

        /// <summary>每座建筑：我方翡翠/鎏金 360° 生产环 + 兵营常驻武将头像圆徽；敌方兵营同步展示赤红 360° 出兵进度环（让敌军增援节奏 100% 透明可见，杜绝黑箱泉涌感！）。</summary>
        void SyncBuildingOverlays(BattleSim sim)
        {
            var alive = new HashSet<int>();
            foreach (var b in sim.Buildings)
            {
                // 敌方只为兵营/主堡挂轻盈赤红 360° 产兵环，粮仓/塔不冗余占位
                bool isEnemySpawner = b.Faction == Faction.Enemy && (b.Kind == BuildingKind.Barracks || b.Kind == BuildingKind.Citadel);
                if (b.Faction != Faction.Player && !isEnemySpawner) continue;
                alive.Add(b.Id);

                if (!_bldOverlays.TryGetValue(b.Id, out var ov))
                {
                    ov = CreateBuildingOverlay(b);
                    _bldOverlays[b.Id] = ov;
                }

                b.Coord.ToWorldXZ(out float wx, out float wz);
                Vector2 basePt = PortraitViewport.WorldToPhoneLocal(new Vector3(wx, 0.24f, wz - 0.62f));
                basePt.x = Mathf.Clamp(basePt.x, -508f, 508f);
                ov.RingRt.anchoredPosition = basePt;
                ov.RingFill.fillAmount = Mathf.Clamp01(b.Progress01);

                // 1:1 对标《占城大师》/ Hex Warriors：6 大兵种建筑本身即自带高辨识屋顶地标，彻底取消贴在屋顶上的圆形头像贴纸！
                // 仅在 2★ / 3★ 升阶建筑基座前缘铆接精巧鎏金星徽（★★ / ★★★），与 3D 鎏金台基+战旗联动，零杂乱零漂浮！
                if (ov.BadgeGo != null && ov.BadgeGo.activeSelf) ov.BadgeGo.SetActive(false);
                bool showStar = b.Faction == Faction.Player && b.StarLevel >= 2;
                if (ov.Star2Go != null)
                {
                    ov.Star2Go.SetActive(showStar);
                    if (showStar)
                    {
                        var stRt = ov.Star2Go.GetComponent<RectTransform>();
                        stRt.anchoredPosition = basePt + new Vector2(36f, 2f);
                        if (ov.Star2Txt != null) ov.Star2Txt.text = b.StarLevel >= 3 ? "★★★" : "★★";
                    }
                }
            }

            var del = new List<int>();
            foreach (var kv in _bldOverlays)
            {
                if (!alive.Contains(kv.Key))
                {
                    if (kv.Value.Root != null) Destroy(kv.Value.Root);
                    del.Add(kv.Key);
                }
            }
            foreach (var id in del) _bldOverlays.Remove(id);
        }

        /// <summary>带武将头像与具体兵种名的【合营 2★】定制浮标，精准钉在两座目标兵营的 3D 金色光束正中！</summary>
        void SyncWorldMergeButtons(BattleSim sim)
        {
            while (_mergeBtns.Count < sim.MergePairs.Count)
                _mergeBtns.Add(CreateMergeButton());

            float pulse = 1f + 0.06f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f));
            for (int i = 0; i < _mergeBtns.Count; i++)
            {
                var mb = _mergeBtns[i];
                bool active = i < sim.MergePairs.Count;
                mb.Go.SetActive(active);
                if (!active) continue;

                var pair = sim.MergePairs[i];
                mb.Primary = pair.Primary;
                mb.Secondary = pair.Secondary;
                pair.Primary.ToWorldXZ(out float x1, out float z1);
                pair.Secondary.ToWorldXZ(out float x2, out float z2);
                Vector3 mid = new Vector3((x1 + x2) * 0.5f, 1.05f, (z1 + z2) * 0.5f);
                Vector2 mp = PortraitViewport.WorldToPhoneLocal(mid);
                mp.x = Mathf.Clamp(mp.x, -412f, 412f);
                mb.Rt.anchoredPosition = mp;
                mb.Rt.localScale = new Vector3(pulse, pulse, 1f);

                bool hasCard = pair.CardId >= 0 && pair.CardId < MasterCatalog.Cards.Length;
                int nxtStar = pair.NextStarLevel >= 3 ? 3 : 2;
                if (hasCard)
                {
                    var cdef = MasterCatalog.Cards[pair.CardId];
                    mb.PortImg.sprite = GetArtSprite(cdef.SpriteKey);
                    mb.RingImg.color = RarityRingColor(cdef.Rarity);
                    mb.Label.text = nxtStar >= 3 ? "无双3★" : "合营2★";
                }
                else
                {
                    var def = GameDefs.Units[pair.UnitKind];
                    mb.PortImg.sprite = GetUnitPortraitSprite(pair.UnitKind);
                    mb.RingImg.color = RarityRingColor(def.Rarity);
                    mb.Label.text = $"合营{nxtStar}★";
                }
            }
        }

        void ClearWorldOverlays()
        {
            foreach (var kv in _costBadges) if (kv.Value.Go != null) Destroy(kv.Value.Go);
            _costBadges.Clear();
            foreach (var kv in _bldOverlays) if (kv.Value.Root != null) Destroy(kv.Value.Root);
            _bldOverlays.Clear();
            foreach (var mb in _mergeBtns) if (mb.Go != null) mb.Go.SetActive(false);
            foreach (var cr in _cardReveals) if (cr.Go != null) Destroy(cr.Go);
            _cardReveals.Clear();
            foreach (var f in _floatTexts) if (f.Go != null) Destroy(f.Go);
            _floatTexts.Clear();
        }

        void UpdateTimedOverlays(float dt)
        {
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= dt;
                if (_bannerTimer <= 0f && _bannerGo != null) _bannerGo.SetActive(false);
            }
            if (_cutInTimer > 0f)
            {
                _cutInTimer -= dt;
                if (_cutInTimer <= 0f && _cutInGo != null) _cutInGo.SetActive(false);
            }
            if (_inspectTimer > 0f)
            {
                _inspectTimer -= dt;
                if (_inspectTimer <= 0f && _inspectGo != null) _inspectGo.SetActive(false);
            }
            if (_emoteTimer > 0f)
            {
                _emoteTimer -= dt;
                if (_emoteTimer <= 0f && _emoteBubbleGo != null) _emoteBubbleGo.SetActive(false);
            }

            for (int i = _cardReveals.Count - 1; i >= 0; i--)
            {
                var cr = _cardReveals[i];
                cr.Age += dt;
                float t = cr.Age / cr.Duration;
                if (t >= 1f)
                {
                    if (cr.Go != null) Destroy(cr.Go);
                    _cardReveals.RemoveAt(i);
                    continue;
                }
                float pop = t < 0.14f ? Mathf.Lerp(0.35f, 1.12f, t / 0.14f)
                          : (t < 0.24f ? Mathf.Lerp(1.12f, 1.0f, (t - 0.14f) / 0.10f) : 1.0f);
                cr.Rt.localScale = new Vector3(pop, pop, 1f);
                Vector2 lp = PortraitViewport.WorldToPhoneLocal(cr.WorldPos + new Vector3(0f, t * 0.72f, 0f));
                cr.Rt.anchoredPosition = ClampFloatPos(lp);
            }

            for (int i = _floatTexts.Count - 1; i >= 0; i--)
            {
                var f = _floatTexts[i];
                f.Age += dt;
                float t = f.Age / f.Duration;
                if (t >= 1f)
                {
                    if (f.Go != null) Destroy(f.Go);
                    _floatTexts.RemoveAt(i);
                    continue;
                }
                f.Rt.anchoredPosition = ClampFloatPos(f.BaseScreenPos + new Vector2(0f, t * 72f));
                var c = f.Label.color;
                c.a = t < 0.7f ? 1f : Mathf.Clamp01((1f - t) / 0.3f);
                f.Label.color = c;
            }
        }

        Vector2 ClampFloatPos(Vector2 lp)
        {
            if (PortraitViewport.FloatLayer == null) return lp;
            var r = PortraitViewport.FloatLayer.rect;
            lp.x = Mathf.Clamp(lp.x, r.xMin + 130f, r.xMax - 130f);
            lp.y = Mathf.Clamp(lp.y, r.yMin + 150f, r.yMax - 180f);
            return lp;
        }

        CostBadgeUi CreateCostBadge()
        {
            var go = new GameObject("CostBadge");
            go.transform.SetParent(_worldOverlayRoot, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(82f, 28f);

            var coin = MakeIcon("C", rt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(22, 22), "icon_coin");
            var t = MakeText("Lbl", rt, "50", _numFont, 24, ColGoldTrim, TextAnchor.MiddleLeft);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(28f, -2f); t.rectTransform.offsetMax = new Vector2(8f, 2f);
            var outl = t.gameObject.AddComponent<Outline>();
            outl.effectColor = new Color(0.05f, 0.04f, 0.03f, 0.98f);
            outl.effectDistance = new Vector2(2.2f, -2.2f);
            AddShadowOutline(t.gameObject, new Color(0.03f, 0.02f, 0.02f, 0.90f));
            return new CostBadgeUi { Go = go, Rt = rt, CoinImg = coin, Label = t };
        }

        BuildingOverlayUi CreateBuildingOverlay(BuildingState b)
        {
            var root = new GameObject($"BldOv_{b.Id}");
            root.transform.SetParent(_worldOverlayRoot, false);
            var rrt = root.AddComponent<RectTransform>();
            StretchFull(rrt);

            // 1. 扎实厚黑边 32px 360° 径向生产环（1:1 对标《占城大师》贴地实感雕刻环，醒目不飘！）
            var ringWell = new GameObject("ProdRingWell");
            ringWell.transform.SetParent(rrt, false);
            var ringRt = ringWell.AddComponent<RectTransform>();
            ringRt.sizeDelta = new Vector2(32f, 32f);
            var wellImg = ringWell.AddComponent<Image>();
            wellImg.sprite = GetUiSprite("ui_radial_ring");
            wellImg.color = new Color(0.05f, 0.08f, 0.09f, 0.92f);
            wellImg.raycastTarget = false;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(ringRt, false);
            StretchFull(fillGo.AddComponent<RectTransform>(), 3f);
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = GetUiSprite("ui_radial_ring");
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Radial360;
            fillImg.fillOrigin = (int)Image.Origin360.Top;
            fillImg.fillClockwise = true;
            fillImg.color = b.Faction == Faction.Enemy
                ? new Color(1.00f, 0.34f, 0.24f, 0.96f)
                : (b.Kind == BuildingKind.Granary
                    ? new Color(1.00f, 0.84f, 0.20f, 1.00f)
                    : new Color(0.20f, 0.96f, 0.44f, 1.00f));
            fillImg.raycastTarget = false;

            // 2. 隐藏旧版悬浮头像贴纸（保留字段零空指针）；改为仅在 2★/3★ 建筑基座前缘锚定精巧鎏金星徽！
            var badgeGo = new GameObject("UnitBadge");
            badgeGo.transform.SetParent(rrt, false);
            var badgeRt = badgeGo.AddComponent<RectTransform>();
            badgeRt.sizeDelta = new Vector2(32f, 32f);
            var ringImg = badgeGo.AddComponent<Image>();
            ringImg.raycastTarget = false;
            badgeGo.SetActive(false);

            var starGo = MakeSlicedBox("Star2Badge", rrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48, 22), "ui_btn_gold");
            starGo.GetComponent<Image>().raycastTarget = false;
            var sTxt = MakeText("ST", starGo, b.StarLevel >= 3 ? "★★★" : "★★", _heavyFont, 14, ColDarkInk, TextAnchor.MiddleCenter);
            StretchFull(sTxt.rectTransform);
            starGo.gameObject.SetActive(b.Faction == Faction.Player && b.StarLevel >= 2);

            return new BuildingOverlayUi
            {
                Root = root, RootRt = rrt, RingRt = ringRt, RingFill = fillImg,
                BadgeGo = badgeGo, BadgeRt = badgeRt, BadgeRing = ringImg, BadgePortrait = ringImg,
                Star2Go = starGo.gameObject, Star2Txt = sTxt, CachedUnit = b.SpawnUnit, CachedCardId = -2, CachedKind = b.Kind,
            };
        }

        MergeBtnUi CreateMergeButton()
        {
            var btn = MakeArtButton("Merge2StarBtn", _worldOverlayRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(196f, 60f), UiBtnStyle.Gold, "    合营2★", 23, out var lbl);
            lbl.rectTransform.offsetMin = new Vector2(44f, 6f);
            lbl.rectTransform.offsetMax = new Vector2(-8f, -2f);
            lbl.alignment = TextAnchor.MiddleCenter;

            var ringRt = MakeSlicedBox("MRing", btn.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(9, 2), new Vector2(38, 38), "ui_badge_ring");
            var ringImg = ringRt.GetComponent<Image>();
            ringImg.type = Image.Type.Simple;
            ringImg.raycastTarget = false;

            var portGo = new GameObject("MPort");
            portGo.transform.SetParent(ringRt, false);
            StretchFull(portGo.AddComponent<RectTransform>(), 4.5f);
            var portImg = portGo.AddComponent<Image>();
            portImg.preserveAspect = true;
            portImg.raycastTarget = false;

            var ui = new MergeBtnUi { Go = btn.gameObject, Rt = btn.GetComponent<RectTransform>(), Btn = btn, PortImg = portImg, RingImg = ringImg, Label = lbl };
            btn.onClick.AddListener(() => OnClickMerge?.Invoke(ui.Primary, ui.Secondary));
            return ui;
        }

        // ==================== UI 构建：启动屏 / 旗舰主界面 / 战斗 HUD / 锦囊 / MVP 结算 ====================

        /// <summary>v0.7.0 业界顶尖 v2.0 合规启动 Loading 屏（手绘 3D 玉金品牌 Logo + 英雄主视觉 KV + 官方 CADPA 8+ / 无缝青墨底板 / 雕塑玉金进度槽与流光星芒！）。</summary>
        void BuildLoadingSplash(RectTransform root)
        {
            if (PortraitViewport.Canvas != null)
            {
                _splashFullBg = MakePanel("SplashFullBackdrop", PortraitViewport.Canvas.transform, new Color(0.05f, 0.12f, 0.12f, 1f));
                _splashFullBg.transform.SetAsFirstSibling();
                StretchFull(_splashFullBg.GetComponent<RectTransform>());
                if (_coverSpr != null)
                {
                    var fImg = _splashFullBg.GetComponent<Image>();
                    fImg.sprite = _coverSpr;
                    fImg.preserveAspect = false;
                    fImg.color = Color.white;
                }
            }

            _splashPanel = MakePanel("LoadingSplash", root, new Color(0.05f, 0.12f, 0.12f, 0f));
            var prt = _splashPanel.GetComponent<RectTransform>();
            StretchFull(prt);

            if (_coverSpr != null)
            {
                var bgGo = new GameObject("CoverArt");
                bgGo.transform.SetParent(prt, false);
                var bgRt = bgGo.AddComponent<RectTransform>();
                StretchModalBackdrop(bgRt);
                var bgImg = bgGo.AddComponent<Image>();
                bgImg.sprite = _coverSpr;
                bgImg.preserveAspect = false;
                bgImg.color = Color.white;
            }

            // 1. 顶部 3D 雕塑玉金品牌 Logo（放进安全区容器确保全面屏胶囊/底条 0 侵入，同时底图满屏通顶！）
            var spSafeGo = new GameObject("SplashSafeArea");
            spSafeGo.transform.SetParent(prt, false);
            _splashSafeRt = spSafeGo.AddComponent<RectTransform>();
            StretchFull(_splashSafeRt);
            prt = _splashSafeRt;

            var logoGo = new GameObject("SculptedTitleLogo");
            logoGo.transform.SetParent(prt, false);
            var logoRt = logoGo.AddComponent<RectTransform>();
            logoRt.anchorMin = logoRt.anchorMax = logoRt.pivot = new Vector2(0.5f, 1f);
            logoRt.anchoredPosition = new Vector2(0f, -158f);
            logoRt.sizeDelta = new Vector2(760f, 190f);
            var logoImg = logoGo.AddComponent<Image>();
            logoImg.sprite = GetUiSprite("logo_title");
            logoImg.preserveAspect = true;
            logoImg.raycastTarget = false;

            var subPill = MakeSlicedBox("SplashSubPill", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -356), new Vector2(560, 48), "ui_pill_tag");
            var sub = MakeText("Sub", subPill, "青瓷微缩沙盘 · 实时联机合营占城", _heavyFont, 25, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(sub.rectTransform);
            AddShadowOutline(sub.gameObject, new Color(0.04f, 0.08f, 0.06f, 0.96f));

            // 2. 官方标准 T/CADPA 1-2021 绿色 8+ 适龄提示徽章（左上安全区避开刘海与 21:9 裁切！）
            var cadpaGo = new GameObject("Cadpa8Official");
            cadpaGo.transform.SetParent(prt, false);
            var cadpaRt = cadpaGo.AddComponent<RectTransform>();
            cadpaRt.anchorMin = cadpaRt.anchorMax = cadpaRt.pivot = new Vector2(0, 1);
            cadpaRt.anchoredPosition = new Vector2(54f, -38f);
            cadpaRt.sizeDelta = new Vector2(98f, 122f);
            var cadpaImg = cadpaGo.AddComponent<Image>();
            cadpaImg.sprite = GetUiSprite("load_cadpa_8");
            cadpaImg.preserveAspect = true;
            cadpaImg.raycastTarget = false;
            string _cadpaRef = ComplianceConstants.CadpaAge8;
            if (string.IsNullOrEmpty(_cadpaRef)) Debug.Log(_cadpaRef);

            // 3. 底部官方青墨无缝渐入大气暗场底板（顶部全透明零接缝，底部高对比！）
            var botPlateGo = new GameObject("OfficialJadeBottomPlate");
            botPlateGo.transform.SetParent(prt, false);
            var botPlateRt = botPlateGo.AddComponent<RectTransform>();
            botPlateRt.anchorMin = new Vector2(0, 0);
            botPlateRt.anchorMax = new Vector2(1, 0);
            botPlateRt.pivot = new Vector2(0.5f, 0);
            botPlateRt.anchoredPosition = new Vector2(0, -240f);
            botPlateRt.sizeDelta = new Vector2(280f, 880f);
            var botPlateImg = botPlateGo.AddComponent<Image>();
            botPlateImg.sprite = GetUiSprite("load_plate_bottom_jade");
            botPlateImg.preserveAspect = false;
            botPlateImg.raycastTarget = false;

            // 4. 官方雕塑玉金进度槽 + 流光填充 + 前端脉冲星芒
            _splashPct = MakeText("Pct", prt, "正在铺展青瓷微缩沙盘… 0%", _heavyFont, 27, ColGoldTrim, TextAnchor.MiddleCenter);
            _splashPct.rectTransform.anchorMin = _splashPct.rectTransform.anchorMax = _splashPct.rectTransform.pivot = new Vector2(0.5f, 0f);
            _splashPct.rectTransform.anchoredPosition = new Vector2(0, 316);
            _splashPct.rectTransform.sizeDelta = new Vector2(780, 42);
            AddShadowOutline(_splashPct.gameObject, new Color(0.03f, 0.08f, 0.07f, 0.96f));

            var slotGo = new GameObject("OfficialBarSlot");
            slotGo.transform.SetParent(prt, false);
            var slotRt = slotGo.AddComponent<RectTransform>();
            slotRt.anchorMin = slotRt.anchorMax = slotRt.pivot = new Vector2(0.5f, 0f);
            slotRt.anchoredPosition = new Vector2(0, 224);
            slotRt.sizeDelta = new Vector2(760, 80);
            var slotImg = slotGo.AddComponent<Image>();
            slotImg.sprite = GetUiSprite("load_bar_slot_jade_gold");
            slotImg.preserveAspect = true;
            slotImg.raycastTarget = false;

            var innerWin = new GameObject("FillWindow");
            innerWin.transform.SetParent(slotRt, false);
            var iwRt = innerWin.AddComponent<RectTransform>();
            iwRt.anchorMin = iwRt.anchorMax = iwRt.pivot = new Vector2(0.5f, 0.5f);
            iwRt.anchoredPosition = new Vector2(0f, 1f);
            iwRt.sizeDelta = new Vector2(498f, 16f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(iwRt, false);
            StretchFull(fillGo.AddComponent<RectTransform>(), 0f);
            _splashFill = fillGo.AddComponent<Image>();
            _splashFill.sprite = GetUiSprite("load_bar_fill_jade_gold");
            _splashFill.type = Image.Type.Simple;
            _splashFill.raycastTarget = false;

            var glowGo = new GameObject("HeadGlow");
            glowGo.transform.SetParent(iwRt, false);
            _splashHeadGlowRt = glowGo.AddComponent<RectTransform>();
            _splashHeadGlowRt.anchorMin = _splashHeadGlowRt.anchorMax = new Vector2(0.78f, 0.5f);
            _splashHeadGlowRt.pivot = new Vector2(0.5f, 0.5f);
            _splashHeadGlowRt.anchoredPosition = Vector2.zero;
            _splashHeadGlowRt.sizeDelta = new Vector2(68f, 68f);
            var glowImg = glowGo.AddComponent<Image>();
            glowImg.sprite = GetUiSprite("load_bar_head_glow");
            glowImg.preserveAspect = true;
            glowImg.raycastTarget = false;

            // 5. 官方双菱饰线 + 48 字《健康游戏忠告》 + 真实著作权与动态版本号
            var divGo = new GameObject("OfficialDivider");
            divGo.transform.SetParent(prt, false);
            var divRt = divGo.AddComponent<RectTransform>();
            divRt.anchorMin = divRt.anchorMax = divRt.pivot = new Vector2(0.5f, 0f);
            divRt.anchoredPosition = new Vector2(0, 174);
            divRt.sizeDelta = new Vector2(720, 34);
            var divImg = divGo.AddComponent<Image>();
            divImg.sprite = GetUiSprite("load_divider_jade_gold");
            divImg.preserveAspect = true;
            divImg.raycastTarget = false;

            var divTitle = MakeText("HealthTitle", divRt, "健康游戏忠告", _heavyFont, 22, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(divTitle.rectTransform);

            var advice = MakeText("HealthAdvice", prt, ComplianceConstants.HealthGameNotice, _boldFont, 21, new Color(0.92f, 0.94f, 0.90f, 0.95f), TextAnchor.MiddleCenter);
            advice.rectTransform.anchorMin = advice.rectTransform.anchorMax = advice.rectTransform.pivot = new Vector2(0.5f, 0f);
            advice.rectTransform.anchoredPosition = new Vector2(0, 96);
            advice.rectTransform.sizeDelta = new Vector2(780, 74);

            var copy = MakeText("Copyright", prt, $"著作权人：{CloudConfig.CopyrightHolder}  ·  {AppVersionInfo.Display}", _boldFont, 21, new Color(0.78f, 0.88f, 0.84f, 0.92f), TextAnchor.MiddleCenter);
            copy.rectTransform.anchorMin = copy.rectTransform.anchorMax = copy.rectTransform.pivot = new Vector2(0.5f, 0f);
            copy.rectTransform.anchoredPosition = new Vector2(0, 44);
            copy.rectTransform.sizeDelta = new Vector2(780, 38);
        }

        /// <summary>v0.5.0 旗舰核心主界面（皇家青瓷六边形底纹 + 悬浮 3D 微缩竞技场岛 + 黄金三角 + 3 槽军匣 + 4 格底栏，1:1 超越《占城大师》！）。</summary>
        void BuildTitlePanel(RectTransform root)
        {
            _titlePanel = new GameObject("TitleOverlay");
            _titlePanel.transform.SetParent(root, false);
            var prt = _titlePanel.AddComponent<RectTransform>();
            StretchFull(prt);

            // 0. 全幅皇家青瓷六边形微光底纹（19.5:9 与 9:16 均满屏无缝延展！）
            var bgGo = new GameObject("RoyalHexBg");
            bgGo.transform.SetParent(prt, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            StretchModalBackdrop(bgRt);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = GetUiSprite("ui_lobby_hex_bg");
            bgImg.preserveAspect = false;
            bgImg.raycastTarget = false;

            // 0A. 悬浮 3D 沙盘岛底座接地投影（令宏伟微缩岛稳稳坐落在皇家大殿石板上，绝不失重飘浮！）
            var shTex = HexDioramaMeshes.BuildSoftShadowTexture(64);
            var shSpr = Sprite.Create(shTex, new Rect(0, 0, shTex.width, shTex.height), new Vector2(0.5f, 0.5f));
            var islShGo = new GameObject("IslandFloorShadow");
            islShGo.transform.SetParent(prt, false);
            _islandShadowRt = islShGo.AddComponent<RectTransform>();
            _islandShadowRt.anchorMin = _islandShadowRt.anchorMax = _islandShadowRt.pivot = new Vector2(0.5f, 0.5f);
            _islandShadowRt.anchoredPosition = new Vector2(0f, -158f);
            _islandShadowRt.sizeDelta = new Vector2(540f, 140f);
            var islShImg = islShGo.AddComponent<Image>();
            islShImg.sprite = shSpr;
            islShImg.color = new Color(0.02f, 0.08f, 0.08f, 0.85f);
            islShImg.raycastTarget = false;

            // 0B. 中央超大悬浮 3D 六边形竞技场微缩岛（v1.0.6 配合接地底座投影，质感扎实如实体雕像！）
            var islandGo = new GameObject("FloatingArenaIsland");
            islandGo.transform.SetParent(prt, false);
            _titleArenaIslandRt = islandGo.AddComponent<RectTransform>();
            _titleArenaIslandRt.anchorMin = _titleArenaIslandRt.anchorMax = _titleArenaIslandRt.pivot = new Vector2(0.5f, 0.5f);
            _titleArenaIslandRt.anchoredPosition = new Vector2(0f, 134f);
            _titleArenaIslandRt.sizeDelta = new Vector2(820f, 820f);
            _titleArenaIslandImg = islandGo.AddComponent<Image>();
            _titleArenaIslandImg.sprite = GetUiSprite("arena_island_1");
            _titleArenaIslandImg.preserveAspect = true;
            _titleArenaIslandImg.raycastTarget = false;

            // 0C. 大厅活景微光粒子（8 枚柔和鎏金火星在赤壁岛台周围缓升闪烁，静止 3 秒依然栩栩如生！）
            _lobbyEmbers.Clear();
            var glowSpr = Sprite.Create(HexDioramaMeshes.BuildLanternGlowTexture(32), new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));
            for (int e = 0; e < 8; e++)
            {
                var eg = new GameObject($"LobbyEmber_{e}");
                eg.transform.SetParent(prt, false);
                var ert = eg.AddComponent<RectTransform>();
                ert.anchorMin = ert.anchorMax = ert.pivot = new Vector2(0.5f, 0.5f);
                float ex = ((e % 4) - 1.5f) * 190f + (e >= 4 ? 75f : -40f);
                float ey = -40f + (e * 62f) % 340f;
                ert.anchoredPosition = new Vector2(ex, ey);
                float esz = 18f + (e % 3) * 8f;
                ert.sizeDelta = new Vector2(esz, esz);
                var eImg = eg.AddComponent<Image>();
                eImg.sprite = glowSpr;
                eImg.color = new Color(1f, 0.88f, 0.44f, 0.58f);
                eImg.raycastTarget = false;
                _lobbyEmbers.Add(ert);
            }

            // 1. 顶部左侧紧凑主公名片卡（放入安全区容器自动避让微信胶囊与全面屏底条，背景底图保持满屏通顶！）
            var titleSafeGo = new GameObject("TitleSafeArea");
            titleSafeGo.transform.SetParent(prt, false);
            _titleSafeRt = titleSafeGo.AddComponent<RectTransform>();
            StretchFull(_titleSafeRt);
            prt = _titleSafeRt;

            var profCard = MakeSlicedBox("ProfileCard", prt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -14), new Vector2(648, 86), "ui_hud_topbar");
            var profBtn = profCard.gameObject.AddComponent<Button>();
            profCard.gameObject.AddComponent<UiButtonPressFeel>();
            profBtn.onClick.AddListener(() => OnOpenProfile?.Invoke());
            var avRing = MakeSlicedBox("AvatarRing", profCard, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(70, 70), "ui_badge_ring");
            avRing.GetComponent<Image>().type = Image.Type.Simple;
            avRing.GetComponent<Image>().color = ColGoldTrim;
            MakeIcon("ShuAvatar", avRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56), "icon_avatar_shu");

            _titleNameTxt = MakeText("PName", profCard, "蜀汉主公", _heavyFont, 27, ColCreamText, TextAnchor.MiddleLeft);
            _titleNameTxt.rectTransform.anchorMin = _titleNameTxt.rectTransform.anchorMax = _titleNameTxt.rectTransform.pivot = new Vector2(0, 0.5f);
            _titleNameTxt.rectTransform.anchoredPosition = new Vector2(94, 16);
            _titleNameTxt.rectTransform.sizeDelta = new Vector2(340, 34);
            AddShadowOutline(_titleNameTxt.gameObject, new Color(0.06f, 0.04f, 0.02f, 0.94f));

            _titleOnlineDotTxt = MakeText("OnlineDot", profCard, "● 在线", _boldFont, 20, ColJadeBright, TextAnchor.MiddleRight);
            _titleOnlineDotTxt.rectTransform.anchorMin = _titleOnlineDotTxt.rectTransform.anchorMax = _titleOnlineDotTxt.rectTransform.pivot = new Vector2(1, 0.5f);
            _titleOnlineDotTxt.rectTransform.anchoredPosition = new Vector2(-20, 16);
            _titleOnlineDotTxt.rectTransform.sizeDelta = new Vector2(132, 28);

            MakeIcon("RankTrophy", profCard, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(94, -18), new Vector2(26, 26), "icon_trophy");
            _titleRankTxt = MakeText("PRank", profCard, "白银校尉 · 1040杯", _boldFont, 22, ColGoldTrim, TextAnchor.MiddleLeft);
            _titleRankTxt.rectTransform.anchorMin = _titleRankTxt.rectTransform.anchorMax = _titleRankTxt.rectTransform.pivot = new Vector2(0, 0.5f);
            _titleRankTxt.rectTransform.anchoredPosition = new Vector2(126, -18);
            _titleRankTxt.rectTransform.sizeDelta = new Vector2(420, 30);

            // 2. 纤巧四联瓷玉资源条（高仅 50px，轻盈通透！）
            Text MakeTopResPill(string n, float x, string iconKey, Color col, string skin)
            {
                var p = MakeSlicedBox(n, prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, -108), new Vector2(246, 50), skin);
                MakeIcon("I", p, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(32, 32), iconKey);
                var t = MakeText("T", p, "0", _heavyFont, 22, col, TextAnchor.MiddleLeft);
                t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = new Vector2(48, 1); t.rectTransform.offsetMax = new Vector2(-8, 1);
                return t;
            }
            _titleWoodTxt  = MakeTopResPill("WoodPill",  -387f, "icon_wood",      ColCreamText,  "ui_pill_gold");
            _titleCoinsTxt = MakeTopResPill("CoinPill",  -129f, "icon_coin",      ColGoldTrim,   "ui_pill_gold");
            _titleJadeTxt  = MakeTopResPill("JadePill",   129f, "icon_jade",      ColJadeBright, "ui_pill_gold");
            _titlePowerTxt = MakeTopResPill("PowPill",    387f, "icon_swords_vs", ColJadeBright, "ui_pill_tag");

            // 3. 英雄关卡折耳缎带名牌 + 无框轻字战力副标（消除重复标题与黑框胶囊！）
            var arenaRib = MakeSlicedBox("ArenaRibbon", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -168), new Vector2(736, 90), "ui_banner_ribbon");
            _titleArenaRibbonTxt = MakeText("ATitle", arenaRib, "第1关  桃园初试", _brushFont, 48, ColGoldTrim, TextAnchor.MiddleCenter);
            _titleArenaRibbonTxt.rectTransform.anchoredPosition = new Vector2(0, 7);
            _titleArenaRibbonTxt.rectTransform.sizeDelta = new Vector2(560, 66);
            AddShadowOutline(_titleArenaRibbonTxt.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));

            _titleArenaSubTxt = MakeText("ASub", prt, "推荐战力 1,200", _heavyFont, 22, new Color(0.92f, 0.96f, 0.88f, 0.94f), TextAnchor.MiddleCenter);
            _titleArenaSubTxt.rectTransform.anchorMin = _titleArenaSubTxt.rectTransform.anchorMax = _titleArenaSubTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _titleArenaSubTxt.rectTransform.anchoredPosition = new Vector2(0, -262);
            _titleArenaSubTxt.rectTransform.sizeDelta = new Vector2(460, 30);
            AddShadowOutline(_titleArenaSubTxt.gameObject, new Color(0.04f, 0.08f, 0.07f, 0.92f));

            // 紧凑居中模式双切丸（九州战役 | 公平演武，均 >= 56px 人体工学触控下限！）
            var modeCampBtn = MakeArtButton("ModeCampBtn", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-92, -296), new Vector2(176, 56), UiBtnStyle.Gold, "九州战役", 22, out _);
            _modeCampBg = modeCampBtn.GetComponent<Image>();
            modeCampBtn.onClick.AddListener(() => OnToggleBattleMode?.Invoke(false));

            var modeArenaBtn = MakeArtButton("ModeArenaBtn", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(92, -296), new Vector2(176, 56), UiBtnStyle.Slate, "公平演武", 22, out _);
            _modeArenaBg = modeArenaBtn.GetComponent<Image>();
            modeArenaBtn.onClick.AddListener(() => OnToggleBattleMode?.Invoke(true));

            // 左右边缘紧凑侧翼徽章（全部 >= 56px 触控热区）
            var lbQuickBtn = MakeArtButton("LbQuickBtn", prt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -296), new Vector2(158, 56), UiBtnStyle.Jade, "九州战榜", 22, out _);
            lbQuickBtn.onClick.AddListener(() => OnOpenLeaderboard?.Invoke());

            var streakPill = MakeSlicedBox("LobbyStreakPill", prt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -362), new Vector2(212, 48), "ui_btn_crimson");
            streakPill.GetComponent<Image>().raycastTarget = false;
            _lobbyStreakTxt = MakeText("ST", streakPill, "★ 2连胜 +20金", _heavyFont, 22, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_lobbyStreakTxt.rectTransform, 6f);
            _lobbyStreakBadgeGo = streakPill.gameObject;
            _lobbyStreakBadgeGo.SetActive(false);

            var ticketPill = MakeSlicedBox("TicketPill", prt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -296), new Vector2(176, 56), "ui_pill_gold");
            var ticketBtn = ticketPill.gameObject.AddComponent<Button>();
            ticketPill.gameObject.AddComponent<UiButtonPressFeel>();
            ticketBtn.onClick.AddListener(() => OnRefillArenaTicketsAd?.Invoke());
            MakeIcon("TIco", ticketPill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(30, 30), "icon_ticket");
            _titleTicketTxt = MakeText("TTxt", ticketPill, "演武令 5", _heavyFont, 22, ColGoldTrim, TextAnchor.MiddleLeft);
            _titleTicketTxt.rectTransform.anchorMin = Vector2.zero; _titleTicketTxt.rectTransform.anchorMax = Vector2.one;
            _titleTicketTxt.rectTransform.offsetMin = new Vector2(44, 1); _titleTicketTxt.rectTransform.offsetMax = new Vector2(-6, 1);

            var idleShortcut = MakeArtButton("LobbyIdleTaxBtn", prt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -362), new Vector2(184, 56), UiBtnStyle.Gold, "税赋 +200", 22, out _lobbyIdleTxt);
            idleShortcut.onClick.AddListener(() => OnOpenTerritory?.Invoke());
            _lobbyIdleBadgeGo = idleShortcut.gameObject;
            _lobbyIdleBadgeGo.SetActive(false);

            // 左右地图切换箭头
            var prevBtn = MakeCircleArrowBtn("ArenaPrevBtn", prt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60, 128), true);
            prevBtn.onClick.AddListener(() =>
            {
                _selectedStageIdx = (_selectedStageIdx + GameDefs.Stages.Length - 1) % GameDefs.Stages.Length;
                AudioManager.Instance?.Play("sfx_click", 0.7f);
                OnStartStage?.Invoke(-(_selectedStageIdx + 1));
            });

            var nextBtn = MakeCircleArrowBtn("ArenaNextBtn", prt, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-60, 128), false);
            nextBtn.onClick.AddListener(() =>
            {
                _selectedStageIdx = (_selectedStageIdx + 1) % GameDefs.Stages.Length;
                AudioManager.Instance?.Play("sfx_click", 0.7f);
                OnStartStage?.Invoke(-(_selectedStageIdx + 1));
            });

            // 4. 岛台底座正下方：精炼紧致的奖杯里程碑条（1:1 复刻《占城大师》岛底奖杯进度条！）
            var roadBar = MakeSlicedBox("TrophyRoad", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 558), new Vector2(548, 56), "ui_hud_topbar");
            var roadBtn = roadBar.gameObject.AddComponent<Button>();
            roadBar.gameObject.AddComponent<UiButtonPressFeel>();
            roadBtn.onClick.AddListener(() => OnOpenTrophyRoad?.Invoke());
            MakeIcon("RoadIco", roadBar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(38, 38), "icon_trophy");
            var rTrack = MakeSlicedBox("RTrack", roadBar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(20, 8), new Vector2(-74, 15), "ui_bar_track");
            var rfGo = new GameObject("RFill");
            rfGo.transform.SetParent(rTrack, false);
            StretchFull(rfGo.AddComponent<RectTransform>(), 2f);
            _titleTrophyFill = rfGo.AddComponent<Image>();
            _titleTrophyFill.sprite = GetUiSprite("ui_bar_fill_jade");
            _titleTrophyFill.type = Image.Type.Sliced;

            _titleTrophyRoadTxt = MakeText("RoadTxt", roadBar, "1000 / 1150 杯 · 白银校尉", _heavyFont, 21, ColGoldTrim, TextAnchor.MiddleCenter);
            _titleTrophyRoadTxt.rectTransform.anchorMin = new Vector2(0, 0.36f); _titleTrophyRoadTxt.rectTransform.anchorMax = new Vector2(1, 1f);
            _titleTrophyRoadTxt.rectTransform.offsetMin = new Vector2(54, 0); _titleTrophyRoadTxt.rectTransform.offsetMax = new Vector2(-14, 0);
            AddShadowOutline(_titleTrophyRoadTxt.gameObject, new Color(0.04f, 0.05f, 0.04f, 0.92f));

            // 5. 黄金三角核心行动区（左：关卡选单 | 中：超大翡翠出征巨钮 | 右：好友约战 — 零重名！）
            var campWing = MakeArtButton("WingCampBtn", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-372, 412), new Vector2(204, 114), UiBtnStyle.Slate, "", 22, out _);
            MakeIcon("WCampIco", campWing.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(54, 54), "icon_arena_crest");
            var wcLbl = MakeText("WCampLbl", campWing.transform, "关卡选单", _heavyFont, 23, ColCreamText, TextAnchor.MiddleCenter);
            wcLbl.rectTransform.anchorMin = new Vector2(0, 0); wcLbl.rectTransform.anchorMax = new Vector2(1, 0); wcLbl.rectTransform.pivot = new Vector2(0.5f, 0);
            wcLbl.rectTransform.anchoredPosition = new Vector2(0, 20); wcLbl.rectTransform.sizeDelta = new Vector2(0, 30);
            AddShadowOutline(wcLbl.gameObject, new Color(0.04f, 0.05f, 0.04f, 0.94f));
            var dDot = MakeSlicedBox("CampWingDot", campWing.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-4, -2), new Vector2(74, 34), "ui_btn_crimson");
            dDot.GetComponent<Image>().raycastTarget = false;
            var dDotT = MakeText("DT", dDot, "领奖", _heavyFont, 18, Color.white, TextAnchor.MiddleCenter);
            StretchFull(dDotT.rectTransform);
            AddShadowOutline(dDotT.gameObject, new Color(0.10f, 0.02f, 0.02f, 0.90f));
            _deckRedDotWing = dDot.gameObject;
            campWing.onClick.AddListener(() => OnOpenCampaign?.Invoke());

            var startBtn = MakeArtButton("StartBattleBtn", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 408), new Vector2(468, 124), UiBtnStyle.Jade, "   出征 第1关", 40, out _titleStartBtnTxt);
            _startBattleBtnRt = startBtn.GetComponent<RectTransform>();
            ApplyGoldSheen(startBtn.GetComponent<Image>());
            MakeIcon("StartSwordIcon", startBtn.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(36, 4), new Vector2(64, 64), "icon_swords_vs");
            startBtn.onClick.AddListener(() => OnStartStage?.Invoke(_selectedStageIdx));

            var friendWing = MakeArtButton("WingFriendBtn", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(372, 412), new Vector2(204, 114), UiBtnStyle.Gold, "", 22, out _);
            MakeIcon("WFrIco", friendWing.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(58, 50), "icon_friends");
            var wfLbl = MakeText("WFrLbl", friendWing.transform, "好友约战", _heavyFont, 23, ColDarkInk, TextAnchor.MiddleCenter);
            wfLbl.rectTransform.anchorMin = new Vector2(0, 0); wfLbl.rectTransform.anchorMax = new Vector2(1, 0); wfLbl.rectTransform.pivot = new Vector2(0.5f, 0);
            wfLbl.rectTransform.anchoredPosition = new Vector2(0, 20); wfLbl.rectTransform.sizeDelta = new Vector2(0, 30);
            friendWing.onClick.AddListener(() => OnOpenFriendRoom?.Invoke());

            // 6. 4 槽真实倒计时战利品军匣排（紧致通透 196px，空槽柔和低存在感，高阶军匣闪耀突出！）
            _chestSlots.Clear();
            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                float x = (i - 1.5f) * 252f;
                var slot = MakeSlicedBox($"ChestSlot_{i}", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x, 190), new Vector2(238, 196), "ui_card_mahogany");
                var btn = slot.gameObject.AddComponent<Button>();
                ApplyCrispButtonColors(btn);
                slot.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() =>
                {
                    if (OnClickTimedChest != null) OnClickTimedChest.Invoke(slotIdx);
                    else OnOpenChest?.Invoke(slotIdx);
                });

                var ico = MakeIcon("CIco", slot, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(78, 78), "icon_chest_wood");
                var nTxt = MakeText("CName", slot, "空军匣", _heavyFont, 22, ColCreamText, TextAnchor.MiddleCenter);
                nTxt.rectTransform.anchoredPosition = new Vector2(0, -18); nTxt.rectTransform.sizeDelta = new Vector2(216, 30);
                AddShadowOutline(nTxt.gameObject, new Color(0.05f, 0.04f, 0.02f, 0.94f));

                var aTxt = MakeText("CAct", slot, "胜场掉落", _heavyFont, 20, ColGoldTrim, TextAnchor.MiddleCenter);
                aTxt.rectTransform.anchoredPosition = new Vector2(0, -48); aTxt.rectTransform.sizeDelta = new Vector2(216, 28);
                AddShadowOutline(aTxt.gameObject, new Color(0.05f, 0.04f, 0.02f, 0.90f));

                _chestSlots.Add(new ChestSlotUi { Bg = slot.GetComponent<Image>(), Icon = ico, NameTxt = nTxt, ActionTxt = aTxt, Btn = btn });
            }

            // 7. 底部 5 格商业旗舰导航坞（坊市 | 牌库 | 出征[高亮] | 九州 | 军务 — 声明式锁标 ≤5字 + 0 泄漏红点！）
            _navRedDots.Clear();
            _navLockBadges.Clear();
            _navLockTexts.Clear();
            var tabBar = MakeSlicedBox("BottomTabBar", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(1036, 154), "ui_tab_bar");
            BuildNavTabV10(tabBar, -404f, "坊市", "icon_shop",      FeatureId.Shop,      false, () => OnOpenShop?.Invoke());
            BuildNavTabV10(tabBar, -202f, "牌库", "icon_deck",      FeatureId.Deck,      false, () => OnOpenDeck?.Invoke());
            BuildNavTabV10(tabBar,    0f, "出征", "icon_swords_vs", FeatureId.Campaign,  true,  () => OnOpenCampaign?.Invoke());
            BuildNavTabV10(tabBar,  202f, "九州", "icon_territory", FeatureId.Territory, false, () => OnOpenTerritory?.Invoke());
            BuildNavTabV10(tabBar,  404f, "军务", "icon_quests",    FeatureId.QuestHub,  false, () => OnOpenQuestHub?.Invoke());
        }

        void BuildNavTabV10(Transform parent, float x, string label, string iconKey, FeatureId feature, bool active, Action onClick)
        {
            var rt = MakeSlicedBox($"Tab_{label}", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, active ? 10f : 0f), new Vector2(194, active ? 142 : 126), active ? "ui_tab_active" : "ui_card_mahogany");
            var btn = rt.gameObject.AddComponent<Button>();
            rt.gameObject.AddComponent<UiButtonPressFeel>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            MakeIcon("Ico", rt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(active ? 64 : 56, active ? 64 : 56), iconKey);
            var t = MakeText("Lbl", rt, label, _heavyFont, active ? 27 : 24, active ? ColGoldTrim : ColCreamText, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = new Vector2(0, 0); t.rectTransform.anchorMax = new Vector2(1, 0); t.rectTransform.pivot = new Vector2(0.5f, 0);
            t.rectTransform.anchoredPosition = new Vector2(0, active ? 20 : 18); t.rectTransform.sizeDelta = new Vector2(0, 32);
            AddShadowOutline(t.gameObject, new Color(0.04f, 0.03f, 0.02f, 0.96f));

            var dotGo = new GameObject("Dot");
            dotGo.transform.SetParent(rt, false);
            var dotRt = dotGo.AddComponent<RectTransform>();
            dotRt.anchorMin = dotRt.anchorMax = dotRt.pivot = new Vector2(1, 1);
            dotRt.anchoredPosition = new Vector2(-18, -16);
            dotRt.sizeDelta = new Vector2(26, 26);
            var dotImg = dotGo.AddComponent<Image>();
            dotImg.sprite = GetUiSprite("ui_notif_dot");
            dotImg.color = Color.white;
            dotImg.raycastTarget = false;
            dotGo.SetActive(false);
            _navRedDots[feature] = dotGo;

            var lockBadge = MakeSlicedBox("LockTag", rt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(126, 34), "ui_pill_tag");
            lockBadge.GetComponent<Image>().raycastTarget = false;
            var lt = MakeText("LT", lockBadge, FeatureRegistry.GetShortLockTag(feature), _heavyFont, 17, new Color(0.95f, 0.88f, 0.68f, 1f), TextAnchor.MiddleCenter);
            StretchFull(lt.rectTransform);
            lockBadge.gameObject.SetActive(false);
            _navLockBadges[feature] = lockBadge.gameObject;
            _navLockTexts[feature] = lt;
        }

        Button MakeCircleArrowBtn(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 piv, Vector2 pos, bool flipLeft)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = amin; rt.anchorMax = amax; rt.pivot = piv;
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(88, 88);
            var img = go.AddComponent<Image>();
            img.sprite = GetUiSprite("ui_arrow_nav");
            img.preserveAspect = true;
            if (flipLeft) rt.localScale = new Vector3(-1f, 1f, 1f);
            var btn = go.AddComponent<Button>();
            return btn;
        }

        /// <summary>v0.5.0 超薄悬浮局内战斗 HUD（1:1 复刻《占城大师》93% 满屏视野比例：四角悬浮，零重型遮挡条！）。</summary>
        void BuildBattleHud(RectTransform root)
        {
            _battleHud = new GameObject("BattleHud");
            _battleHud.transform.SetParent(root, false);
            var hOuter = _battleHud.AddComponent<RectTransform>();
            StretchFull(hOuter);
            var battleSafeGo = new GameObject("BattleSafeArea");
            battleSafeGo.transform.SetParent(hOuter, false);
            _battleSafeRt = battleSafeGo.AddComponent<RectTransform>();
            StretchFull(_battleSafeRt);
            var hrt = _battleSafeRt;

            // 1. 顶部扎实厚重感单层头栏（破框雕花头像徽章 + 高对比数字 + 沉稳青玉描金时钟，告别飘忽薄玻璃感！）
            var pChip = MakeSlicedBox("PlayerTopChip", hrt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -14), new Vector2(204, 66), "ui_hud_topbar");
            var pRing = MakeSlicedBox("PRing", pChip, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(-8, 0), new Vector2(68, 68), "ui_badge_ring");
            pRing.GetComponent<Image>().type = Image.Type.Simple; pRing.GetComponent<Image>().color = ColJadeBright;
            MakeIcon("PAv", pRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54, 54), "icon_avatar_shu");
            _pTileTxt = MakeText("PTiles", pChip, "蜀 48", _heavyFont, 31, ColJadeBright, TextAnchor.MiddleLeft);
            _pTileTxt.rectTransform.anchorMin = Vector2.zero; _pTileTxt.rectTransform.anchorMax = Vector2.one;
            _pTileTxt.rectTransform.offsetMin = new Vector2(68, 2); _pTileTxt.rectTransform.offsetMax = new Vector2(-10, 2);
            AddShadowOutline(_pTileTxt.gameObject, new Color(0.04f, 0.04f, 0.04f, 0.96f));

            var midClock = MakeSlicedBox("MidTimerCrest", hrt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(336, 82), "ui_hud_topbar");
            _timerTxt = MakeText("Timer", midClock, "03:00", _numFont, 38, ColGoldTrim, TextAnchor.MiddleCenter);
            _timerTxt.rectTransform.anchoredPosition = new Vector2(0, 16); _timerTxt.rectTransform.sizeDelta = new Vector2(210, 42);
            AddShadowOutline(_timerTxt.gameObject, new Color(0.06f, 0.03f, 0.02f, 0.96f));

            _stageTagTxt = MakeText("StageTag", midClock, "第1关 · 青莲池", _boldFont, 22, new Color(0.94f, 0.92f, 0.86f, 0.96f), TextAnchor.MiddleCenter);
            _stageTagTxt.rectTransform.anchoredPosition = new Vector2(0, -14); _stageTagTxt.rectTransform.sizeDelta = new Vector2(320, 28);

            var ratioBg = MakeSlicedBox("RatioBg", midClock, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(292, 11), "ui_bar_fill_crimson");
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(ratioBg, false);
            StretchFull(fillGo.AddComponent<RectTransform>(), 0f);
            _tileRatioFill = fillGo.AddComponent<Image>();
            _tileRatioFill.sprite = GetUiSprite("ui_bar_fill_jade");
            _tileRatioFill.type = Image.Type.Sliced;
            _tileRatioFill.pixelsPerUnitMultiplier = 1.8f;

            var eChip = MakeSlicedBox("EnemyTopChip", hrt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -14), new Vector2(204, 66), "ui_card_crimson");
            var eRing = MakeSlicedBox("ERing", eChip, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(8, 0), new Vector2(68, 68), "ui_badge_ring");
            eRing.GetComponent<Image>().type = Image.Type.Simple; eRing.GetComponent<Image>().color = ColCinnabar;
            MakeIcon("EAv", eRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54, 54), "icon_avatar_wei");
            _eTileTxt = MakeText("ETiles", eChip, "敌 48", _heavyFont, 31, new Color(1f, 0.82f, 0.76f, 1f), TextAnchor.MiddleRight);
            _eTileTxt.rectTransform.anchorMin = Vector2.zero; _eTileTxt.rectTransform.anchorMax = Vector2.one;
            _eTileTxt.rectTransform.offsetMin = new Vector2(10, 2); _eTileTxt.rectTransform.offsetMax = new Vector2(-68, 2);
            AddShadowOutline(_eTileTxt.gameObject, new Color(0.06f, 0.02f, 0.02f, 0.96f));

            // 1B. 边角微图标（升级为 58×58 严格达标 56px 手机人体工学触控热区）
            var guideRt = MakeSlicedBox("GuideBtn", hrt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -88), new Vector2(58, 58), "ui_btn_hud_circle");
            guideRt.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.90f);
            var guideBtn = guideRt.gameObject.AddComponent<Button>();
            guideRt.gameObject.AddComponent<UiButtonPressFeel>();
            MakeIcon("GIco", guideRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(36, 36), "icon_guide");
            guideBtn.onClick.AddListener(() => { AudioManager.Instance?.Play("sfx_click", 0.7f); ShowGuideModal(); });

            // NetBadge 已融合进中央时钟条，保留隐藏引用防止空指针
            var netPill = MakeSlicedBox("NetBadge", hrt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(84, -88), new Vector2(180, 44), "ui_pill_tag");
            _netBadgeBg = netPill.GetComponent<Image>();
            _netBadgeTxt = MakeText("NetTxt", netPill, "", _heavyFont, 22, ColJadeBright, TextAnchor.MiddleCenter);
            StretchFull(_netBadgeTxt.rectTransform, 6f);
            netPill.gameObject.SetActive(false);

            var backRt = MakeSlicedBox("BackBtn", hrt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-84, -88), new Vector2(58, 58), "ui_btn_hud_circle");
            backRt.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.90f);
            var backBtn = backRt.gameObject.AddComponent<Button>();
            backRt.gameObject.AddComponent<UiButtonPressFeel>();
            MakeIcon("HomeIco", backRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(36, 36), "icon_hud_home");
            backBtn.onClick.AddListener(() => OnBackToTitle?.Invoke());

            var audRt = MakeSlicedBox("AudioBtn", hrt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -88), new Vector2(58, 58), "ui_btn_hud_circle");
            audRt.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.90f);
            var audBtn = audRt.gameObject.AddComponent<Button>();
            audRt.gameObject.AddComponent<UiButtonPressFeel>();
            _audioIconImg = MakeIcon("AudIco", audRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(36, 36), "icon_hud_sound_on");
            _audioTxt = null;
            audBtn.onClick.AddListener(() => OnToggleAudio?.Invoke());

            // 战术捷报条（位于中央头栏下方 y=-102，轻盈干练零冗余！）
            var banRt = MakeSlicedBox("Banner", hrt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -104), new Vector2(620, 50), "ui_pill_gold");
            _bannerTxt = MakeText("BanTxt", banRt, "", _heavyFont, 22, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_bannerTxt.rectTransform);
            _bannerGo = banRt.gameObject;
            _bannerGo.SetActive(false);

            // 2B. 传奇名将降临 +7.5° 动感斜切英雄登场横幅（全出血斜带 + 破框 390px 常山赵云 + 单行行书标题，1:1 燃爆对标 Hex Warriors！）
            var cutRt = MakeSlicedBox("HeroCutIn", hrt, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 96), new Vector2(280, 214), "ui_cutin_slash");
            cutRt.localRotation = Quaternion.Euler(0f, 0f, 7.5f);
            cutRt.GetComponent<Image>().raycastTarget = false;
            _cutInHeroImg = MakeIcon("CutHero", cutRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(150, 36), new Vector2(390, 390), "icon_avatar_shu");
            _cutInHeroImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -7.5f);
            _cutInTitleTxt = MakeText("CutTitle", cutRt, "传奇名将 常山赵云", _brushFont, 58, ColGoldTrim, TextAnchor.MiddleLeft);
            _cutInTitleTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            _cutInTitleTxt.rectTransform.anchorMin = new Vector2(0, 0.46f); _cutInTitleTxt.rectTransform.anchorMax = new Vector2(1, 0.96f);
            _cutInTitleTxt.rectTransform.offsetMin = new Vector2(532, 0); _cutInTitleTxt.rectTransform.offsetMax = new Vector2(-152, 0);
            AddShadowOutline(_cutInTitleTxt.gameObject, new Color(0.08f, 0.02f, 0.02f, 0.98f));
            _cutInSubTxt = MakeText("CutSub", cutRt, "神营传奇暴率28% · 前线空降神营250！", _heavyFont, 27, ColCreamText, TextAnchor.MiddleLeft);
            _cutInSubTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            _cutInSubTxt.rectTransform.anchorMin = new Vector2(0, 0.08f); _cutInSubTxt.rectTransform.anchorMax = new Vector2(1, 0.46f);
            _cutInSubTxt.rectTransform.offsetMin = new Vector2(532, 4); _cutInSubTxt.rectTransform.offsetMax = new Vector2(-152, 0);
            AddShadowOutline(_cutInSubTxt.gameObject, new Color(0.06f, 0.02f, 0.02f, 0.94f));
            _cutInGo = cutRt.gameObject;
            _cutInGo.SetActive(false);

            // 2C. 建筑点击视察操作栏（带【原地升星 2★/3★】+【拆迁】双钮，让单座兵营/粮仓/塔均有清晰可玩成长！）
            var inspRt = MakeSlicedBox("BuildingInspector", hrt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(780, 88), "ui_hud_topbar");
            var iRing = MakeSlicedBox("IRing", inspRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(60, 60), "ui_badge_ring");
            _inspectRingImg = iRing.GetComponent<Image>(); _inspectRingImg.type = Image.Type.Simple; _inspectRingImg.raycastTarget = false;
            var ipGo = new GameObject("IPort"); ipGo.transform.SetParent(iRing, false); StretchFull(ipGo.AddComponent<RectTransform>(), 7f);
            _inspectPortImg = ipGo.AddComponent<Image>(); _inspectPortImg.preserveAspect = true; _inspectPortImg.raycastTarget = false;
            _inspectTitleTxt = MakeText("ITitle", inspRt, "", _heavyFont, 21, ColGoldTrim, TextAnchor.MiddleLeft);
            _inspectTitleTxt.resizeTextForBestFit = true; _inspectTitleTxt.resizeTextMinSize = 16; _inspectTitleTxt.resizeTextMaxSize = 21;
            _inspectTitleTxt.rectTransform.anchorMin = new Vector2(0, 0.48f); _inspectTitleTxt.rectTransform.anchorMax = new Vector2(1, 1f);
            _inspectTitleTxt.rectTransform.offsetMin = new Vector2(82, 0); _inspectTitleTxt.rectTransform.offsetMax = new Vector2(-286, -4);
            _inspectStatsTxt = MakeText("IStats", inspRt, "", _boldFont, 18, ColCreamText, TextAnchor.MiddleLeft);
            _inspectStatsTxt.rectTransform.anchorMin = new Vector2(0, 0); _inspectStatsTxt.rectTransform.anchorMax = new Vector2(1, 0.50f);
            _inspectStatsTxt.rectTransform.offsetMin = new Vector2(82, 4); _inspectStatsTxt.rectTransform.offsetMax = new Vector2(-286, 0);

            _inspectUpgradeBtn = MakeArtButton("UpgradeBldBtn", inspRt, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-118, 0), new Vector2(162, 60), UiBtnStyle.Gold, "升2★ 80金", 20, out _inspectUpgradeTxt);
            _inspectUpgradeBtn.onClick.AddListener(() => OnUpgradeBuilding?.Invoke(_inspectedCoord));

            _inspectDemolishBtn = MakeArtButton("DemolishBtn", inspRt, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(98, 60), UiBtnStyle.Crimson, "拆迁", 20, out _);
            _inspectDemolishBtn.onClick.AddListener(() => OnDemolishBuilding?.Invoke(_inspectedCoord));
            _inspectGo = inspRt.gameObject;
            _inspectGo.SetActive(false);

            // 3. 左下角扎实破框金币袋 + 雕刻倍速钮（对标《占城大师》厚重触感！）
            var goldBox = MakeSlicedBox("GoldPurse", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(26, 20), new Vector2(246, 68), "ui_hud_topbar");
            _goldPurseRt = goldBox;
            MakeIcon("CoinIcon", goldBox, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(-12, 2), new Vector2(60, 60), "icon_coin");
            _goldRateTxt = MakeText("GRate", goldBox, "+3.9/s", _heavyFont, 19, ColJadeBright, TextAnchor.MiddleLeft);
            _goldRateTxt.rectTransform.anchorMin = new Vector2(0, 0.14f); _goldRateTxt.rectTransform.anchorMax = new Vector2(0.56f, 0.86f);
            _goldRateTxt.rectTransform.offsetMin = new Vector2(56, 0); _goldRateTxt.rectTransform.offsetMax = Vector2.zero;
            _goldTxt = MakeText("GVal", goldBox, "75", _numFont, 42, ColGoldTrim, TextAnchor.MiddleRight);
            _goldTxt.rectTransform.anchorMin = new Vector2(0.44f, 0.04f); _goldTxt.rectTransform.anchorMax = new Vector2(1, 0.98f);
            _goldTxt.rectTransform.offsetMin = Vector2.zero; _goldTxt.rectTransform.offsetMax = new Vector2(-14, 0);
            AddShadowOutline(_goldTxt.gameObject, new Color(0.08f, 0.04f, 0.02f, 0.96f));

            var synBox = MakeSlicedBox("SynergyPill", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 96), new Vector2(248, 36), "ui_pill_tag");
            _synergyTxt = MakeText("SynTxt", synBox, "", _heavyFont, 18, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_synergyTxt.rectTransform);
            synBox.gameObject.SetActive(false);

            // 局内可选 IAA 紧急军饷空投金丸（绝不暂停弹窗，仅高意图劣势时刻在左下侧温和亮起！）
            var airBtn = MakeArtButton("EmergencyAirdropBtn", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 138), new Vector2(296, 52), UiBtnStyle.Gold, "★ 观礼空投 +120金·倍兵", 20, out _);
            airBtn.onClick.AddListener(() => OnClaimEmergencyAirdropAd?.Invoke());
            _airdropBtnRt = airBtn.GetComponent<RectTransform>();
            _airdropBtnGo = airBtn.gameObject;
            _airdropBtnGo.SetActive(false);

            // 新手首战 3 步实时交互靶环引导气泡（放在世界叠层顶层，不拦截点击！）
            var bgGuide = MakeSlicedBox("FirstBattleGuideChip", _worldOverlayRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(328, 52), "ui_btn_gold");
            bgGuide.GetComponent<Image>().raycastTarget = false;
            _battleGuideTxt = MakeText("GT", bgGuide, "① 点建【粮仓】滚军饷！", _heavyFont, 21, ColDarkInk, TextAnchor.MiddleCenter);
            StretchFull(_battleGuideTxt.rectTransform, 8f);
            _battleGuideRt = bgGuide;
            _battleGuideGo = bgGuide.gameObject;
            _battleGuideGo.SetActive(false);

            var spdRt = MakeSlicedBox("SpeedBtn", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(274, 20), new Vector2(96, 68), "ui_btn_hud_circle");
            var spdBtn = spdRt.gameObject.AddComponent<Button>();
            spdRt.gameObject.AddComponent<UiButtonPressFeel>();
            MakeIcon("SpdIco", spdRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 2), new Vector2(30, 30), "icon_hud_speed");
            _speedTxt = MakeText("SpdTxt", spdRt, "1.0×", _numFont, 23, ColGoldTrim, TextAnchor.MiddleRight);
            _speedTxt.rectTransform.anchorMin = Vector2.zero; _speedTxt.rectTransform.anchorMax = Vector2.one;
            _speedTxt.rectTransform.offsetMin = new Vector2(32, 3); _speedTxt.rectTransform.offsetMax = new Vector2(-10, 0);
            AddShadowOutline(_speedTxt.gameObject, new Color(0.04f, 0.04f, 0.04f, 0.94f));
            spdBtn.onClick.AddListener(() => OnToggleSpeed?.Invoke());

            var camRt = MakeSlicedBox("CamResetBtn", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(378, 20), new Vector2(68, 68), "ui_btn_hud_circle");
            _camResetBtn = camRt.gameObject.AddComponent<Button>();
            camRt.gameObject.AddComponent<UiButtonPressFeel>();
            MakeIcon("CamIco", camRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(38, 38), "icon_camera_reset");
            _camResetBtn.onClick.AddListener(() => OnResetCamera?.Invoke());
            camRt.gameObject.SetActive(false);

            // 4. 右下角：紧致雕塑青铜鎏金大招勋章 + 精巧战术表情钮！
            var emRt = MakeSlicedBox("EmoteBtn", hrt, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-22, 180), new Vector2(64, 60), "ui_btn_hud_circle");
            var emoteBtn = emRt.gameObject.AddComponent<Button>();
            emRt.gameObject.AddComponent<UiButtonPressFeel>();
            MakeIcon("EmIco", emRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(38, 34), "icon_chat_emote");
            emoteBtn.onClick.AddListener(() => OnSendEmote?.Invoke());

            var ebRt = MakeSlicedBox("EmoteBubble", hrt, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-94, 184), new Vector2(196, 52), "ui_card_gold");
            _emoteBubbleTxt = MakeText("EbTxt", ebRt, "全军冲锋！", _heavyFont, 22, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_emoteBubbleTxt.rectTransform);
            _emoteBubbleGo = ebRt.gameObject;
            _emoteBubbleGo.SetActive(false);

            var ultGo = new GameObject("UltimateOrb");
            ultGo.transform.SetParent(hrt, false);
            var uRt = ultGo.AddComponent<RectTransform>();
            _ultOrbRt = uRt;
            uRt.anchorMin = new Vector2(1, 0); uRt.anchorMax = new Vector2(1, 0); uRt.pivot = new Vector2(1, 0);
            uRt.anchoredPosition = new Vector2(-18, 16); uRt.sizeDelta = new Vector2(154, 154);

            _ultMedallionImg = ultGo.AddComponent<Image>();
            _ultMedallionImg.sprite = GetUiSprite("ui_ult_medallion");
            _ultMedallionImg.preserveAspect = true;

            var ringGo = new GameObject("ChargeRing");
            ringGo.transform.SetParent(uRt, false);
            StretchFull(ringGo.AddComponent<RectTransform>(), 11f);
            _ultRingFillImg = ringGo.AddComponent<Image>();
            _ultRingFillImg.sprite = GetUiSprite("ui_radial_ring");
            _ultRingFillImg.type = Image.Type.Filled;
            _ultRingFillImg.fillMethod = Image.FillMethod.Radial360;
            _ultRingFillImg.fillOrigin = (int)Image.Origin360.Top;
            _ultRingFillImg.color = ColGoldTrim;
            _ultRingFillImg.raycastTarget = false;

            _ultIconImg = MakeIcon("FireShipIcon", uRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 12), new Vector2(88, 88), "icon_fireship");

            var ultPill = MakeSlicedBox("UltPill", uRt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(138, 38), "ui_pill_tag");
            ultPill.GetComponent<Image>().raycastTarget = false;
            _ultStateTxt = MakeText("UltTxt", ultPill, "火船 12%", _heavyFont, 20, ColCreamText, TextAnchor.MiddleCenter);
            _ultStateTxt.rectTransform.anchorMin = Vector2.zero; _ultStateTxt.rectTransform.anchorMax = Vector2.one;
            _ultStateTxt.rectTransform.offsetMin = new Vector2(4f, 4f); _ultStateTxt.rectTransform.offsetMax = new Vector2(-4f, 0f);

            _ultBtn = ultGo.AddComponent<Button>();
            ultGo.AddComponent<UiButtonPressFeel>();
            _ultBtn.onClick.AddListener(() => OnCastUltimate?.Invoke());
        }

        void BuildStratagemModal(RectTransform root)
        {
            _stratagemModal = MakePanel("StratagemModal", root, new Color(0.04f, 0.07f, 0.07f, 0.80f));
            var mrt = _stratagemModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("Box", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(968, 1088), "ui_panel_modal");

            var hdrRibbon = MakeSlicedBox("HdrRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 32), new Vector2(820, 126), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", hdrRibbon, "军师急报 三选一", _brushFont, 58, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(580, 82);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));

            var sub = MakeText("Sub", box, "战局正酣，择一妙计扭转战线！", _heavyFont, 28, ColCreamText, TextAnchor.MiddleCenter);
            sub.rectTransform.anchoredPosition = new Vector2(0, 388); sub.rectTransform.sizeDelta = new Vector2(840, 44);

            _stratCards.Clear();
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float y = 216f - i * 218f;
                var card = MakeSlicedBox($"Card_{i}", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(860, 194), "ui_card_jade");
                var btn = card.gameObject.AddComponent<Button>();
                card.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() => OnChooseStratagem?.Invoke(idx, false));

                var tag = MakeText("Tag", card, "锦囊", _boldFont, 25, ColGoldTrim, TextAnchor.MiddleLeft);
                tag.rectTransform.anchoredPosition = new Vector2(-235, 56); tag.rectTransform.sizeDelta = new Vector2(320, 34);
                AddShadowOutline(tag.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.90f));

                var title = MakeText("Title", card, "连营倍兵", _heavyFont, 38, ColCreamText, TextAnchor.MiddleLeft);
                title.rectTransform.anchoredPosition = new Vector2(-95, 10); title.rectTransform.sizeDelta = new Vector2(580, 48);
                AddShadowOutline(title.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.92f));

                var desc = MakeText("Desc", card, "", _boldFont, 25, new Color(0.92f, 0.97f, 0.93f, 1f), TextAnchor.MiddleLeft);
                desc.rectTransform.anchoredPosition = new Vector2(-15, -44); desc.rectTransform.sizeDelta = new Vector2(740, 52);
                AddShadowOutline(desc.gameObject, new Color(0.04f, 0.04f, 0.03f, 0.88f));

                var pickPill = MakeArtButton("PickBadge", card, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-28, 12), new Vector2(156, 66), UiBtnStyle.Jade, "采用", 28, out _);
                pickPill.onClick.AddListener(() => OnChooseStratagem?.Invoke(idx, false));

                _stratCards.Add(new StratagemCardUi { Btn = btn, Bg = card.GetComponent<Image>(), Tag = tag, Title = title, Desc = desc });
            }

            _stratRerollBtn = MakeArtButton("RerollGoldBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-216, 48), new Vector2(408, 96), UiBtnStyle.Jade, "观礼刷新 (必出双金)", 27, out _);
            _stratRerollBtn.onClick.AddListener(() => OnRerollStratagemGold?.Invoke());

            _stratTakeAllBtn = MakeArtButton("TakeAllBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(216, 48), new Vector2(408, 96), UiBtnStyle.Gold, "★ 三项全都要 (观礼)", 27, out _);
            _stratTakeAllBtn.onClick.AddListener(() => OnChooseStratagem?.Invoke(0, true));
            _stratagemModal.SetActive(false);
        }

        /// <summary>旗舰 MVP 胜利结算弹窗（1:1 对标 Hex Warriors MVP Victory：破框黄金展翅桂冠 + 310px 大武将立绘 + 3 格战利品 + 双倍胜利包！）。</summary>
        void BuildResultModal(RectTransform root)
        {
            _resultModal = MakePanel("ResultModal", root, new Color(0.04f, 0.07f, 0.07f, 0.86f));
            var mrt = _resultModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("ResBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -54), new Vector2(952, 1060), "ui_panel_modal");

            // 顶部全尺寸 680x680 黄金展翅旭日翡翠绸带（修复 QA P1-2：1:1 原比例满幅展示，翡翠绸带托住大武将与 MVP 铭牌！）
            MakeIcon("MvpLaurel", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 74), new Vector2(680, 680), "ui_mvp_laurel");
            var mvpArtGo = new GameObject("MvpHero");
            mvpArtGo.transform.SetParent(box, false);
            var mvpRt = mvpArtGo.AddComponent<RectTransform>();
            mvpRt.anchorMin = mvpRt.anchorMax = new Vector2(0.5f, 1);
            mvpRt.pivot = new Vector2(0.5f, 0.5f);
            mvpRt.anchoredPosition = new Vector2(0, 142);
            mvpRt.sizeDelta = new Vector2(276, 276);
            _resMvpHeroImg = mvpArtGo.AddComponent<Image>();
            _resMvpHeroImg.preserveAspect = true;
            _resMvpHeroImg.raycastTarget = false;

            var mvpRibTxt = MakeText("MvpRibbonLbl", box, "★  M V P  ★", _heavyFont, 32, ColGoldTrim, TextAnchor.MiddleCenter);
            mvpRibTxt.rectTransform.anchorMin = mvpRibTxt.rectTransform.anchorMax = new Vector2(0.5f, 1);
            mvpRibTxt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            mvpRibTxt.rectTransform.anchoredPosition = new Vector2(0, -40);
            mvpRibTxt.rectTransform.sizeDelta = new Vector2(360, 44);
            var ribOut = mvpRibTxt.gameObject.AddComponent<Outline>();
            ribOut.effectColor = new Color(0.05f, 0.16f, 0.12f, 0.98f);
            ribOut.effectDistance = new Vector2(2.4f, -2.4f);

            _resTitleTxt = MakeText("RTitle", box, "攻城大捷", _brushFont, 86, ColGoldTrim, TextAnchor.MiddleCenter);
            _resTitleTxt.rectTransform.anchoredPosition = new Vector2(0, 356); _resTitleTxt.rectTransform.sizeDelta = new Vector2(620, 102);
            AddShadowOutline(_resTitleTxt.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.98f));

            _resMvpTagTxt = MakeText("MvpTag", box, "★ 本局 MVP · 武圣关羽 ★", _heavyFont, 29, ColJadeBright, TextAnchor.MiddleCenter);
            _resMvpTagTxt.rectTransform.anchoredPosition = new Vector2(0, 286); _resMvpTagTxt.rectTransform.sizeDelta = new Vector2(820, 40);

            _resReasonTxt = MakeText("RReason", box, "", _boldFont, 24, ColCreamText, TextAnchor.MiddleCenter);
            _resReasonTxt.rectTransform.anchoredPosition = new Vector2(0, 240); _resReasonTxt.rectTransform.sizeDelta = new Vector2(840, 38);

            // 3 格瓷玉战利品卡（木材 / 金币 / 军匣或奖杯）
            var r1 = MakeSlicedBox("Rew1", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-272, 118), new Vector2(252, 168), "ui_card_jade");
            MakeIcon("R1I", r1, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(84, 84), "icon_wood");
            _resRew1Txt = MakeText("R1T", r1, "木材 +95", _heavyFont, 26, ColCreamText, TextAnchor.MiddleCenter);
            _resRew1Txt.rectTransform.anchoredPosition = new Vector2(0, -40); _resRew1Txt.rectTransform.sizeDelta = new Vector2(236, 38);

            var r2 = MakeSlicedBox("Rew2", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 118), new Vector2(252, 168), "ui_card_gold");
            MakeIcon("R2I", r2, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(84, 84), "icon_coin");
            _resRew2Txt = MakeText("R2T", r2, "金币 +220", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleCenter);
            _resRew2Txt.rectTransform.anchoredPosition = new Vector2(0, -40); _resRew2Txt.rectTransform.sizeDelta = new Vector2(236, 38);

            var r3 = MakeSlicedBox("Rew3", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(272, 118), new Vector2(252, 168), "ui_card_epic");
            _resRew3Icon = MakeIcon("R3I", r3, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(84, 84), "icon_chest_gold");
            _resRew3Txt = MakeText("R3T", r3, "军匣 ×1", _heavyFont, 26, ColCreamText, TextAnchor.MiddleCenter);
            _resRew3Txt.rectTransform.anchoredPosition = new Vector2(0, -40); _resRew3Txt.rectTransform.sizeDelta = new Vector2(236, 38);

            var statPanel = MakeSlicedBox("StatPanel", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -34), new Vector2(844, 116), "ui_card_mahogany");
            _resStatsTxt = MakeText("RStats", statPanel, "", _heavyFont, 24, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_resStatsTxt.rectTransform, 16f);

            // 专属紫金「观礼胜利双倍包」横幅（1:1 复刻 Hex Warriors VICTORY PACK！）
            var vPack = MakeSlicedBox("VictoryPackBar", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 232), new Vector2(844, 112), "ui_card_epic");
            MakeIcon("VpCoin", vPack, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(58, 58), "icon_coin");
            MakeIcon("VpWood", vPack, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(86, 0), new Vector2(56, 56), "icon_wood");
            var vpTxt = MakeText("VpTxt", vPack, "胜利双倍包\n+200金币 · +100木材", _heavyFont, 24, ColGoldTrim, TextAnchor.MiddleLeft);
            vpTxt.rectTransform.anchorMin = Vector2.zero; vpTxt.rectTransform.anchorMax = Vector2.one;
            vpTxt.rectTransform.offsetMin = new Vector2(158, 6); vpTxt.rectTransform.offsetMax = new Vector2(-252, -2);
            _resDoubleBtn = MakeArtButton("DoublePackBtn", vPack, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 2), new Vector2(224, 78), UiBtnStyle.Gold, "观礼领取", 28, out _);
            _resDoubleBtn.onClick.AddListener(() => { if (!_doubleClaimed) OnClaimDoubleReward?.Invoke(); });

            _resPrimaryBtn = MakeArtButton("PrimaryResBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 122), new Vector2(740, 94), UiBtnStyle.Jade, "继续联网匹配", 34, out _resPrimaryBtnTxt);
            ApplyGoldSheen(_resPrimaryBtn.GetComponent<Image>());
            _resPrimaryBtn.onClick.AddListener(() => OnReplayOrNext?.Invoke(!_lastMatchWon));

            var homeBtn = MakeArtButton("HomeResBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-190, 30), new Vector2(356, 76), UiBtnStyle.Slate, "返回沙盘大厅", 26, out _);
            homeBtn.onClick.AddListener(() => OnBackToTitle?.Invoke());

            var shareReportBtn = MakeArtButton("ShareReportResBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(190, 30), new Vector2(356, 76), UiBtnStyle.Gold, "★ 晒战报 +120玉", 25, out _);
            ApplyGoldSheen(shareReportBtn.GetComponent<Image>());
            shareReportBtn.onClick.AddListener(() => OnShareBattleReport?.Invoke());

            _resultModal.SetActive(false);
        }

        // ==================== 标准化 Style A 9-Slice 美术控件工厂 ====================

        static void StretchFull(RectTransform rt, float pad = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad);
        }

        static void StretchModalBackdrop(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-140f, -380f); rt.offsetMax = new Vector2(140f, 380f);
        }

        GameObject MakePanel(string name, Transform parent, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = col;
            return go;
        }

        RectTransform MakeBox(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 piv, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = amin; rt.anchorMax = amax; rt.pivot = piv;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = col;
            return rt;
        }

        RectTransform MakeSlicedBox(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 piv, Vector2 pos, Vector2 size, string spriteKey)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = amin; rt.anchorMax = amax; rt.pivot = piv;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            var sp = GetUiSprite(spriteKey);
            img.sprite = sp;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            if (sp != null && size.y > 1f)
            {
                float logicalH = sp.rect.height * (100f / Mathf.Max(1f, sp.pixelsPerUnit));
                if (logicalH > size.y + 4f)
                    img.pixelsPerUnitMultiplier = Mathf.Clamp(logicalH / size.y, 1f, 2.5f);
            }
            return rt;
        }

        static void ApplyCrispButtonColors(Button btn)
        {
            if (btn == null) return;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.04f, 1.04f, 1.04f, 1f);
            cb.pressedColor = new Color(0.90f, 0.90f, 0.90f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.84f, 0.86f, 0.88f, 0.96f); // 彻底杜绝 Unity 默认 50% 透灰发糊！
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.06f;
            btn.colors = cb;
        }

        Image MakeIcon(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 piv, Vector2 pos, Vector2 size, string iconKey)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = amin; rt.anchorMax = amax; rt.pivot = piv;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = GetUiSprite(iconKey);
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        Button MakeArtButton(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 piv, Vector2 pos, Vector2 size,
            UiBtnStyle style, string label, int fontSize, out Text outTxt)
        {
            string sk = style == UiBtnStyle.Jade    ? "ui_btn_jade"
                      : style == UiBtnStyle.Gold    ? "ui_btn_gold"
                      : style == UiBtnStyle.Crimson ? "ui_btn_crimson"
                      : "ui_btn_slate";
            Color tc = style == UiBtnStyle.Gold ? ColDarkInk : ColCreamText;

            var rt = MakeSlicedBox(name, parent, amin, amax, piv, pos, size, sk);
            var btn = rt.gameObject.AddComponent<Button>();
            ApplyCrispButtonColors(btn);
            rt.gameObject.AddComponent<UiButtonPressFeel>();

            outTxt = MakeText("Lbl", rt, label, _heavyFont, fontSize, tc, TextAnchor.MiddleCenter);
            outTxt.rectTransform.anchorMin = Vector2.zero;
            outTxt.rectTransform.anchorMax = Vector2.one;
            outTxt.rectTransform.offsetMin = new Vector2(10f, 12f);
            outTxt.rectTransform.offsetMax = new Vector2(-10f, -4f);
            if (style != UiBtnStyle.Gold)
                AddShadowOutline(outTxt.gameObject, new Color(0.03f, 0.05f, 0.04f, 0.94f));
            return btn;
        }

        Button MakeCloseButton(string name, Transform parent, Vector2 pos, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(76, 76);
            var img = go.AddComponent<Image>();
            img.sprite = GetUiSprite("ui_btn_close");
            img.preserveAspect = true;
            var btn = go.AddComponent<Button>();
            go.AddComponent<UiButtonPressFeel>();
            btn.onClick.AddListener(() => { AudioManager.Instance?.Play("sfx_click", 0.65f); onClick?.Invoke(); });
            return btn;
        }

        Text MakeText(string name, Transform parent, string text, Font font, int size, Color col, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            // 1080x1920 竖屏移动端硬性可读底线：全站字号统一 >= 22px，彻底杜绝真机蚂蚁小字！
            t.font = font; t.fontSize = Mathf.Max(22, size); t.color = col; t.alignment = align; t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void AddShadowOutline(GameObject go, Color col)
        {
            // 商业级紧贴焦墨描边 + 克制微投影（彻底告别 (2,-3) 散离重影，在高清真机上字迹刀锋锐利！）
            var txt = go.GetComponent<Text>();
            float d = (txt != null && txt.fontSize >= 36) ? 2.1f : ((txt != null && txt.fontSize >= 26) ? 1.55f : 1.25f);
            var ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(col.r, col.g, col.b, Mathf.Max(0.88f, col.a));
            ol.effectDistance = new Vector2(d, -d);
            var s = go.AddComponent<Shadow>();
            s.effectColor = new Color(col.r, col.g, col.b, col.a * 0.45f);
            s.effectDistance = new Vector2(0f, -d * 1.15f);
        }

        static Sprite BuildFallbackSprite()
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var px = new Color[256];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4, 4, 4, 4));
        }
    }
}
