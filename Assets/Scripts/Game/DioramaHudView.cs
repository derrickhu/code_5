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
        public event Action OnOpenLeaderboard;
        public event Action OnOpenFriendRoom;
        public event Action OnOpenDeck;
        public event Action OnOpenTerritory;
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

        Font _heavyFont;
        Font _boldFont;
        Font _brushFont;
        Font _numFont;
        Sprite _fallbackRounded;
        Sprite _coverSpr;
        readonly Dictionary<string, Sprite> _uiSprites = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Sprite> _artSpriteCache = new Dictionary<string, Sprite>();

        // 1. 合规启动屏
        GameObject _splashFullBg;
        GameObject _splashPanel;
        Image _splashFill;
        Text _splashPct;

        // 2. 旗舰联机主界面（Lobby）
        GameObject _titlePanel;
        Text _titleNameTxt, _titleRankTxt, _titleOnlineDotTxt;
        Text _titleWoodTxt, _titleCoinsTxt, _titlePowerTxt;
        Text _titleArenaRibbonTxt, _titleArenaSubTxt;
        Text _titleTrophyRoadTxt;
        Image _titleTrophyFill;
        GameObject _deckRedDotWing, _deckRedDotTab, _terrGoldDotTab;
        readonly List<ChestSlotUi> _chestSlots = new List<ChestSlotUi>();
        int _selectedStageIdx;

        // 3. 局内核心战斗 HUD
        GameObject _battleHud;
        Text _pTileTxt, _eTileTxt, _timerTxt, _stageTagTxt, _netBadgeTxt;
        Image _tileRatioFill, _netBadgeBg;
        Text _goldTxt, _goldRateTxt, _synergyTxt, _speedTxt, _audioTxt;
        Image _ultMedallionImg, _ultRingFillImg;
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

        // 3C. 建筑点击视察精简浮条 + 战术表情气泡
        GameObject _inspectGo;
        Image _inspectRingImg, _inspectPortImg;
        Text _inspectTitleTxt, _inspectStatsTxt;
        float _inspectTimer;

        GameObject _emoteBubbleGo;
        Text _emoteBubbleTxt;
        float _emoteTimer;

        // 4. 军师急报 3选1锦囊弹窗
        GameObject _stratagemModal;
        readonly List<StratagemCardUi> _stratCards = new List<StratagemCardUi>();
        Button _stratTakeAllBtn;

        // 5. 旗舰级 MVP 结算弹窗
        GameObject _resultModal;
        Image _resMvpFrameImg, _resMvpHeroImg, _resRew3Icon;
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
            public UnitKind CachedUnit;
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
            BuildLoadingSplash(phoneRoot);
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
                "ui_pill_gold", "ui_pill_tag",
                "ui_bar_track", "ui_bar_fill_jade", "ui_bar_fill_crimson",
                "ui_ult_medallion", "ui_ult_medallion_ready", "ui_btn_close", "ui_prod_ring",
            };
            foreach (string k in uiKeys)
            {
                var sp = Resources.Load<Sprite>("Art/UI/" + k);
                if (sp != null) _uiSprites[k] = sp;
            }

            string[] iconKeys =
            {
                "icon_coin", "icon_trophy", "icon_fireship", "icon_wood", "icon_swords_vs", "icon_friends",
                "icon_deck", "icon_chest_wood", "icon_chest_gold", "icon_territory",
                "icon_guide", "icon_camera_reset", "icon_chat_emote", "icon_avatar_shu", "icon_avatar_wei",
            };
            foreach (string k in iconKeys)
            {
                var sp = Resources.Load<Sprite>("Art/UI/Icons/" + k);
                if (sp != null) _uiSprites[k] = sp;
            }
        }

        Sprite GetUiSprite(string key) => _uiSprites.TryGetValue(key, out var sp) ? sp : _fallbackRounded;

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
            if (_splashFill != null)
                _splashFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(progress01, 0.05f, 1f), 1f);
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
            ClearWorldOverlays();
            RefreshTitleState(prog, isOnline);
        }

        public void RefreshTitleState(PlayerProgress prog, bool isOnline = true)
        {
            if (prog == null) return;
            prog.EnsureInitialized();

            if (_titleNameTxt != null) _titleNameTxt.text = prog.NickName;
            if (_titleRankTxt != null) _titleRankTxt.text = $"{prog.RankName} · {prog.Trophies}杯";
            if (_titleOnlineDotTxt != null)
            {
                _titleOnlineDotTxt.text = isOnline ? "● 在线" : "● 本地";
                _titleOnlineDotTxt.color = isOnline ? ColJadeBright : new Color(0.82f, 0.84f, 0.82f, 1f);
            }
            if (_titleWoodTxt != null) _titleWoodTxt.text = $"木材 {prog.Wood}";
            if (_titleCoinsTxt != null) _titleCoinsTxt.text = $"金币 {prog.Coins}";
            if (_titlePowerTxt != null) _titlePowerTxt.text = $"战力 {prog.Power}";

            var st = GameDefs.Stages[_selectedStageIdx];
            if (_titleArenaRibbonTxt != null) _titleArenaRibbonTxt.text = $"{st.Code}  {st.Title}";
            if (_titleArenaSubTxt != null) _titleArenaSubTxt.text = $"{st.Subtitle}  ·  胜场奖 {st.RewardCoins}金币";

            // 奖杯进阶进度条
            int nextGoal = prog.Trophies < 1120 ? 1120 : (prog.Trophies < 1350 ? 1350 : (prog.Trophies < 1700 ? 1700 : 2200));
            string nextRank = GameDefs.RankNameFor(nextGoal);
            int prevGoal = nextGoal == 1120 ? 980 : (nextGoal == 1350 ? 1120 : (nextGoal == 1700 ? 1350 : 1700));
            float ratio = Mathf.Clamp01((prog.Trophies - prevGoal) / (float)Mathf.Max(1, nextGoal - prevGoal));
            if (_titleTrophyFill != null)
                _titleTrophyFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(ratio, 0.06f, 1f), 1f);
            if (_titleTrophyRoadTxt != null)
                _titleTrophyRoadTxt.text = $"段位进阶 {prog.Trophies}/{nextGoal}杯  ·  胜+28杯 冲刺【{nextRank}】";

            bool canUpCard = prog.CanUpgradeAnyCard();
            if (_deckRedDotWing != null) _deckRedDotWing.SetActive(canUpCard);
            if (_deckRedDotTab != null) _deckRedDotTab.SetActive(canUpCard);
            bool canTerr = prog.TerritoryTilesUnlocked < 24 && prog.Wood >= prog.NextTerritoryWoodCost;
            if (_terrGoldDotTab != null) _terrGoldDotTab.SetActive(canTerr);

            // 3 槽战利品军匣状态刷新
            for (int i = 0; i < _chestSlots.Count && i < prog.ChestSlots.Length; i++)
            {
                int tier = prog.ChestSlots[i];
                var ui = _chestSlots[i];
                if (tier > 0)
                {
                    bool isGold = tier >= 2;
                    ui.Bg.sprite = GetUiSprite(tier >= 3 ? "ui_card_legend" : (tier == 2 ? "ui_card_gold" : "ui_card_jade"));
                    ui.Bg.color = Color.white;
                    ui.Icon.sprite = GetUiSprite(isGold ? "icon_chest_gold" : "icon_chest_wood");
                    ui.Icon.color = Color.white;
                    ui.NameTxt.text = tier >= 3 ? "鎏金虎符匣" : (tier == 2 ? "白银玉匣" : "青铜军匣");
                    ui.NameTxt.color = ColCreamText;
                    ui.ActionTxt.text = "★ 点击开启";
                    ui.ActionTxt.color = ColGoldTrim;
                    ui.Btn.interactable = true;
                }
                else
                {
                    ui.Bg.sprite = GetUiSprite("ui_card_mahogany");
                    ui.Bg.color = new Color(0.84f, 0.82f, 0.80f, 0.92f);
                    ui.Icon.sprite = GetUiSprite("icon_chest_wood");
                    ui.Icon.color = new Color(0.42f, 0.40f, 0.38f, 0.45f);
                    ui.NameTxt.text = "空军匣槽";
                    ui.NameTxt.color = new Color(0.76f, 0.74f, 0.70f, 0.85f);
                    ui.ActionTxt.text = "胜场掉落";
                    ui.ActionTxt.color = new Color(0.68f, 0.72f, 0.70f, 0.82f);
                    ui.Btn.interactable = false;
                }
            }

            if (_deckModal != null && _deckModal.activeSelf) RefreshDeckModal(prog);
            if (_terrModal != null && _terrModal.activeSelf) RefreshTerritoryModal(prog);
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
            ClearWorldOverlays();
            if (_cutInGo != null) _cutInGo.SetActive(false);
            _cutInTimer = 0f;
            if (_bannerGo != null) _bannerGo.SetActive(false);
            _bannerTimer = 0f;
            if (_inspectGo != null) _inspectGo.SetActive(false);
            if (_emoteBubbleGo != null) _emoteBubbleGo.SetActive(false);
            _stageTagTxt.text = $"{sim.Stage.Title} · VS {sim.Opponent.nickName} ({sim.Opponent.trophies}杯)";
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
            _resultModal.SetActive(true);
            _stratagemModal.SetActive(false);
            HideAllMetaModals();

            _resTitleTxt.text = _lastMatchWon ? "攻城大捷" : "暂退整军";
            _resTitleTxt.color = _lastMatchWon ? ColGoldTrim : new Color(1f, 0.68f, 0.58f, 1f);

            var mvpDef = GameDefs.Units[sim.MvpUnitKind];
            _resMvpFrameImg.sprite = GetUiSprite(RarityCardSkin(mvpDef.Rarity));
            _resMvpHeroImg.sprite = GetUnitPortraitSprite(sim.MvpUnitKind);
            _resMvpTagTxt.text = _lastMatchWon ? $"★ 本局 MVP · {mvpDef.Name} ★" : $"整军再战 · 主力 {mvpDef.Name}";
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

            _resStatsTxt.text = $"占城比分：蜀汉 {sim.PlayerTileCount} 格  vs  {sim.Opponent.nickName} {sim.EnemyTileCount} 格\n"
                              + $"天梯段位：{prog.RankName} · {prog.Trophies}杯 ({deltaStr})   |   歼敌 {sim.PlayerUnitsKilled} · 2★合营 {sim.MergeCountInMatch} 次";

            _resDoubleBtn.gameObject.SetActive(true);
            _resDoubleBtn.interactable = true;
            _resPrimaryBtnTxt.text = _lastMatchWon ? "继续联网匹配" : "满怒+60金 立刻复仇";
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

        /// <summary>触发 1:25 非阻塞全宽斜切【传奇名将降临】英雄登场横幅（自动清场建营小卡，修复 P1-3！）。</summary>
        public void ShowHeroCutIn(string title, string sub, UnitKind heroKind, float duration = 2.6f)
        {
            if (_cutInGo == null) return;
            ClearCardReveals();
            _cutInHeroImg.sprite = GetUnitPortraitSprite(heroKind);
            _cutInTitleTxt.text = title;
            _cutInSubTxt.text = sub;
            _cutInGo.SetActive(true);
            _cutInTimer = duration;
        }

        /// <summary>点击任意已建我方建筑时，呼出不遮挡操作的底部视察浮条，彻底看清兵种/星级/合营指南！</summary>
        public void ShowBuildingInspector(BuildingState b, PlayerProgress prog)
        {
            if (_inspectGo == null || b == null) return;
            _inspectGo.SetActive(true);
            _inspectTimer = 3.2f;

            if (b.Kind == BuildingKind.Granary)
            {
                int lv = prog.GetCardLevel(4);
                int pay = GameDefs.GranaryBasePayout + prog.GetGranaryBonusPayout();
                _inspectRingImg.color = ColGoldTrim;
                _inspectPortImg.sprite = GetArtSprite("Art/Buildings/bld_granary");
                _inspectTitleTxt.text = $"屯田粮仓  Lv.{lv}";
                _inspectStatsTxt.text = $"血量 {Mathf.CeilToInt(b.Hp)}/{Mathf.CeilToInt(b.MaxHp)}  ·  每5秒产 +{pay} 金（保护在石墙内！）";
            }
            else if (b.Kind == BuildingKind.Tower)
            {
                int lv = prog.GetCardLevel(5);
                _inspectRingImg.color = ColJadeBright;
                _inspectPortImg.sprite = GetArtSprite("Art/Buildings/bld_tower_pagoda");
                _inspectTitleTxt.text = $"连弩箭塔  Lv.{lv}";
                _inspectStatsTxt.text = $"血量 {Mathf.CeilToInt(b.Hp)}/{Mathf.CeilToInt(b.MaxHp)}  ·  自动点射 3.85 格内逼近敌兵";
            }
            else
            {
                var def = GameDefs.Units[b.SpawnUnit];
                int cardIdx = b.SpawnUnit == UnitKind.ShuSpear ? 0 : b.SpawnUnit == UnitKind.ShuArcher ? 1 : b.SpawnUnit == UnitKind.ShuGuanYu ? 2 : 3;
                int lv = prog.GetCardLevel(cardIdx);
                _inspectRingImg.color = RarityRingColor(def.Rarity);
                _inspectPortImg.sprite = GetUnitPortraitSprite(b.SpawnUnit);
                string star = b.StarLevel >= 2 ? "★★ 金营" : "★ 1星";
                _inspectTitleTxt.text = $"{def.Name}营  [{GameDefs.RarityName(def.Rarity)} · {star} · Lv.{lv}]";
                string mergeHint = b.StarLevel >= 2 ? "已合营至 2★ 黄金精锐（攻血+85%！）" : "相邻再建同兵种营即亮金束【合营 2★】";
                _inspectStatsTxt.text = $"血量 {Mathf.CeilToInt(b.Hp)}/{Mathf.CeilToInt(b.MaxHp)}  ·  {b.ActionInterval:F1}s出兵  ·  {mergeHint}";
            }
        }

        public void ShowEmoteCallout(string text)
        {
            if (_emoteBubbleGo == null) return;
            _emoteBubbleTxt.text = text;
            _emoteBubbleGo.SetActive(true);
            _emoteTimer = 1.85f;
        }

        /// <summary>建营/2★合营瞬间在六边形格上方弹出带色框稀有度武将立绘卡（仅稀有/史诗/传奇/2★触发，且传奇横幅期间自动静音防叠字！）。</summary>
        public void SpawnCardRevealPopup(Vector3 worldPos, UnitKind unitKind, Rarity rarity, int starLevel)
        {
            if (_cardRevealRoot == null || _cutInTimer > 0f) return;
            if (rarity == Rarity.Common && starLevel < 2) return;
            while (_cardReveals.Count >= 3)
            {
                if (_cardReveals[0].Go != null) Destroy(_cardReveals[0].Go);
                _cardReveals.RemoveAt(0);
            }

            var def = GameDefs.Units[unitKind];
            var cardRt = MakeSlicedBox("CardReveal", _cardRevealRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(114, 140), RarityCardSkin(rarity));
            cardRt.GetComponent<Image>().raycastTarget = false;

            string rarLbl = starLevel >= 2 ? "★★ 合营" : GameDefs.RarityName(rarity);
            var rTxt = MakeText("Rar", cardRt, rarLbl, _heavyFont, 20, RarityTextColor(rarity), TextAnchor.MiddleCenter);
            rTxt.rectTransform.anchoredPosition = new Vector2(0, 50);
            rTxt.rectTransform.sizeDelta = new Vector2(104, 26);
            AddShadowOutline(rTxt.gameObject, new Color(0.04f, 0.03f, 0.02f, 0.96f));

            var artGo = new GameObject("Portrait");
            artGo.transform.SetParent(cardRt, false);
            var artRt = artGo.AddComponent<RectTransform>();
            artRt.anchoredPosition = new Vector2(0, 4);
            artRt.sizeDelta = new Vector2(78, 78);
            var artImg = artGo.AddComponent<Image>();
            artImg.sprite = GetUnitPortraitSprite(unitKind);
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;

            var nTxt = MakeText("Name", cardRt, def.Name, _heavyFont, 19, ColCreamText, TextAnchor.MiddleCenter);
            nTxt.rectTransform.anchoredPosition = new Vector2(0, -48);
            nTxt.rectTransform.sizeDelta = new Vector2(106, 26);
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
            while (_floatTexts.Count >= 9)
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
            t.fontSize = fontSize;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.text = text;
            t.raycastTarget = false;
            AddShadowOutline(go, new Color(0.06f, 0.04f, 0.03f, 0.95f));

            Vector3 staggered = worldPos + new Vector3(0f, (_floatTexts.Count % 3) * 0.42f, 0f);
            rt.anchoredPosition = ClampFloatPos(PortraitViewport.WorldToPhoneLocal(staggered));
            _floatTexts.Add(new FloatTextUi { Go = go, Rt = rt, Label = t, WorldPos = staggered, Age = 0f, Duration = 1.0f });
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
            if (sim.IsFeverClimax && _netBadgeTxt != null)
            {
                _netBadgeTxt.text = "★ 决战狂潮 +40%";
                _netBadgeTxt.color = ColGoldTrim;
                if (_netBadgeBg != null) _netBadgeBg.color = new Color(1.0f, 0.74f, 0.56f, 1f);
            }

            _goldTxt.text = $"{Mathf.FloorToInt(sim.PlayerGold)}";
            if (_goldRateTxt != null)
                _goldRateTxt.text = $"+{sim.PlayerGoldPerSec:F1}/秒";
            string syn = sim.ShuSynergyCount >= 6 ? $"蜀营 {sim.ShuSynergyCount} · 产兵+24%"
                       : sim.ShuSynergyCount >= 4 ? $"蜀营 {sim.ShuSynergyCount} · 产兵+12%"
                       : $"粮仓 {sim.PlayerGranaryCount} · 蜀营 {sim.ShuSynergyCount}/4";
            if (sim.DoubleSpawnTimer > 0f) syn = $"★连营倍兵 {Mathf.CeilToInt(sim.DoubleSpawnTimer)}s";
            else if (sim.IsFeverClimax) syn = $"★决战狂潮 · 蜀营 {sim.ShuSynergyCount}";
            _synergyTxt.text = syn;
            _speedTxt.text = speedMult > 1.2f ? "1.5×" : "1.0×";
            _audioTxt.text = muted ? "静音" : "音效";

            if (_camResetBtn != null)
                _camResetBtn.GetComponent<Image>().color = isCameraPanned ? Color.white : new Color(0.84f, 0.88f, 0.86f, 0.88f);

            float ult01 = Mathf.Clamp01(sim.UltimateCharge / 100f);
            _ultRingFillImg.fillAmount = ult01;
            _ultBtn.interactable = sim.UltimateReady;
            _ultMedallionImg.sprite = GetUiSprite(sim.UltimateReady ? "ui_ult_medallion_ready" : "ui_ult_medallion");
            if (sim.UltimateReady)
            {
                float s = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f);
                _ultBtn.transform.localScale = new Vector3(s, s, 1f);
                _ultRingFillImg.color = new Color(1.0f, 0.90f, 0.36f, 1f);
                _ultStateTxt.text = "点击释放";
                _ultStateTxt.color = ColGoldTrim;
            }
            else
            {
                _ultBtn.transform.localScale = Vector3.one;
                // 金属鎏金质感充能环（彻底修复 QA P2-4 扁平橙圈质感！）
                _ultRingFillImg.color = new Color(0.96f, 0.78f, 0.32f, 0.96f);
                _ultStateTxt.text = $"火船 {Mathf.FloorToInt(sim.UltimateCharge)}%";
                _ultStateTxt.color = ColCreamText;
            }

            SyncWorldCostBadges(sim);
            SyncBuildingOverlays(sim);
            SyncWorldMergeButtons(sim);
            UpdateTimedOverlays(Time.unscaledDeltaTime);
        }

        /// <summary>去框化高对比费用标签（迷你金铜钱 + 粗描边数字，买得起暖金发光，买不起柔和暗红，绝不遮盖六边形砖！）。</summary>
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
                ui.Rt.anchoredPosition = PortraitViewport.WorldToPhoneLocal(new Vector3(wx, 0.22f, wz - 0.34f));

                int cost = GameDefs.OfferCost(cell.PlayerOffer);
                bool afford = sim.PlayerGold >= cost;
                string tag = cell.PlayerOffer == SlotOfferKind.Mystery25   ? "?"
                           : cell.PlayerOffer == SlotOfferKind.Granary50   ? "粮"
                           : cell.PlayerOffer == SlotOfferKind.Tower50     ? "塔"
                           : cell.PlayerOffer == SlotOfferKind.Barracks250 ? "神"
                           : cell.PlayerOffer == SlotOfferKind.Barracks100 ? "精" : "营";
                ui.Label.text = $"{tag}{cost}";
                ui.Label.color = afford
                    ? (cost >= 250 ? new Color(1f, 0.90f, 0.32f, 1f) : new Color(1f, 0.98f, 0.80f, 1f))
                    : new Color(1.00f, 0.72f, 0.62f, 0.94f);
                ui.CoinImg.color = afford ? Color.white : new Color(0.74f, 0.66f, 0.62f, 0.80f);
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

        /// <summary>每座我方建筑：360° 圆形径向生产环（翡翠产兵/鎏金产粮）+ 兵营常驻武将头像稀有度圆徽与 ★★ 金冠！</summary>
        void SyncBuildingOverlays(BattleSim sim)
        {
            var alive = new HashSet<int>();
            foreach (var b in sim.Buildings)
            {
                if (b.Faction != Faction.Player) continue;
                alive.Add(b.Id);

                if (!_bldOverlays.TryGetValue(b.Id, out var ov))
                {
                    ov = CreateBuildingOverlay(b);
                    _bldOverlays[b.Id] = ov;
                }

                b.Coord.ToWorldXZ(out float wx, out float wz);
                Vector2 basePt = PortraitViewport.WorldToPhoneLocal(new Vector3(wx, 0.24f, wz - 0.36f));
                ov.RingRt.anchoredPosition = basePt;
                ov.RingFill.fillAmount = Mathf.Clamp01(b.Progress01);

                bool isBarracks = b.Kind == BuildingKind.Barracks;
                ov.BadgeGo.SetActive(isBarracks);
                if (isBarracks)
                {
                    Vector2 headPt = PortraitViewport.WorldToPhoneLocal(new Vector3(wx + 0.44f, 0.86f, wz + 0.24f));
                    ov.BadgeRt.anchoredPosition = headPt;
                    if (ov.CachedUnit != b.SpawnUnit)
                    {
                        ov.CachedUnit = b.SpawnUnit;
                        var def = GameDefs.Units[b.SpawnUnit];
                        ov.BadgeRing.color = RarityRingColor(def.Rarity);
                        ov.BadgePortrait.sprite = GetUnitPortraitSprite(b.SpawnUnit);
                    }
                    ov.Star2Go.SetActive(b.StarLevel >= 2);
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

            float pulse = 1f + 0.07f * Mathf.Sin(Time.unscaledTime * 6.5f);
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
                mb.Rt.anchoredPosition = PortraitViewport.WorldToPhoneLocal(mid);
                mb.Rt.localScale = new Vector3(pulse, pulse, 1f);

                var def = GameDefs.Units[pair.UnitKind];
                string shortName = pair.UnitKind == UnitKind.ShuSpear ? "枪兵"
                                 : pair.UnitKind == UnitKind.ShuArcher ? "连弩"
                                 : pair.UnitKind == UnitKind.ShuGuanYu ? "关羽" : "赵云";
                mb.PortImg.sprite = GetUnitPortraitSprite(pair.UnitKind);
                mb.RingImg.color = RarityRingColor(def.Rarity);
                mb.Label.text = $"{shortName} 合营2★";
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
                Vector2 lp = PortraitViewport.WorldToPhoneLocal(f.WorldPos + new Vector3(0f, t * 1.25f, 0f));
                f.Rt.anchoredPosition = ClampFloatPos(lp);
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
            rt.sizeDelta = new Vector2(96f, 30f);

            var coin = MakeIcon("C", rt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(24, 24), "icon_coin");
            var t = MakeText("Lbl", rt, "营50", _heavyFont, 22, ColGoldTrim, TextAnchor.MiddleLeft);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(30f, -2f); t.rectTransform.offsetMax = new Vector2(8f, 2f);
            var outl = t.gameObject.AddComponent<Outline>();
            outl.effectColor = new Color(0.03f, 0.03f, 0.02f, 0.98f);
            outl.effectDistance = new Vector2(2.3f, -2.3f);
            AddShadowOutline(t.gameObject, new Color(0.02f, 0.02f, 0.02f, 0.94f));
            return new CostBadgeUi { Go = go, Rt = rt, CoinImg = coin, Label = t };
        }

        BuildingOverlayUi CreateBuildingOverlay(BuildingState b)
        {
            var root = new GameObject($"BldOv_{b.Id}");
            root.transform.SetParent(_worldOverlayRoot, false);
            var rrt = root.AddComponent<RectTransform>();
            StretchFull(rrt);

            // 1. 360° 圆形径向生产环（轻量通透暗底环 + 翡翠/鎏金径向进度圈，不压城墙！）
            var ringWell = new GameObject("ProdRingWell");
            ringWell.transform.SetParent(rrt, false);
            var ringRt = ringWell.AddComponent<RectTransform>();
            ringRt.sizeDelta = new Vector2(42f, 42f);
            var wellImg = ringWell.AddComponent<Image>();
            wellImg.sprite = GetUiSprite("ui_radial_ring");
            wellImg.color = new Color(0.05f, 0.09f, 0.09f, 0.58f);
            wellImg.raycastTarget = false;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(ringRt, false);
            StretchFull(fillGo.AddComponent<RectTransform>(), 2f);
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = GetUiSprite("ui_radial_ring");
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Radial360;
            fillImg.fillOrigin = (int)Image.Origin360.Top;
            fillImg.fillClockwise = true;
            fillImg.color = b.Kind == BuildingKind.Granary
                ? new Color(1.00f, 0.82f, 0.22f, 0.98f)
                : new Color(0.26f, 0.96f, 0.54f, 0.98f);
            fillImg.raycastTarget = false;

            // 2. 兵营右上角常驻武将头像稀有度圆徽 + ★★ 升星皇冠！
            var badgeGo = new GameObject("UnitBadge");
            badgeGo.transform.SetParent(rrt, false);
            var badgeRt = badgeGo.AddComponent<RectTransform>();
            badgeRt.sizeDelta = new Vector2(58f, 58f);
            var ringImg = badgeGo.AddComponent<Image>();
            ringImg.sprite = GetUiSprite("ui_badge_ring");
            ringImg.color = RarityRingColor(GameDefs.Units[b.SpawnUnit].Rarity);
            ringImg.raycastTarget = false;

            var portGo = new GameObject("Portrait");
            portGo.transform.SetParent(badgeRt, false);
            StretchFull(portGo.AddComponent<RectTransform>(), 7f);
            var portImg = portGo.AddComponent<Image>();
            portImg.sprite = GetUnitPortraitSprite(b.SpawnUnit);
            portImg.preserveAspect = true;
            portImg.raycastTarget = false;

            var starGo = MakeSlicedBox("Star2Badge", badgeRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(54, 24), "ui_btn_gold");
            starGo.GetComponent<Image>().raycastTarget = false;
            var sTxt = MakeText("ST", starGo, "★★", _heavyFont, 16, ColDarkInk, TextAnchor.MiddleCenter);
            StretchFull(sTxt.rectTransform);
            starGo.gameObject.SetActive(b.StarLevel >= 2);

            return new BuildingOverlayUi
            {
                Root = root, RootRt = rrt, RingRt = ringRt, RingFill = fillImg,
                BadgeGo = badgeGo, BadgeRt = badgeRt, BadgeRing = ringImg, BadgePortrait = portImg,
                Star2Go = starGo.gameObject, CachedUnit = b.SpawnUnit, CachedKind = b.Kind,
            };
        }

        MergeBtnUi CreateMergeButton()
        {
            var btn = MakeArtButton("Merge2StarBtn", _worldOverlayRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(238f, 68f), UiBtnStyle.Gold, "      关羽 合营2★", 24, out var lbl);
            lbl.rectTransform.offsetMin = new Vector2(58f, 8f);
            lbl.rectTransform.offsetMax = new Vector2(-10f, -2f);
            lbl.alignment = TextAnchor.MiddleCenter;

            var ringRt = MakeSlicedBox("MRing", btn.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 3), new Vector2(50, 50), "ui_badge_ring");
            var ringImg = ringRt.GetComponent<Image>();
            ringImg.type = Image.Type.Simple;
            ringImg.raycastTarget = false;

            var portGo = new GameObject("MPort");
            portGo.transform.SetParent(ringRt, false);
            StretchFull(portGo.AddComponent<RectTransform>(), 6f);
            var portImg = portGo.AddComponent<Image>();
            portImg.preserveAspect = true;
            portImg.raycastTarget = false;

            var ui = new MergeBtnUi { Go = btn.gameObject, Rt = btn.GetComponent<RectTransform>(), Btn = btn, PortImg = portImg, RingImg = ringImg, Label = lbl };
            btn.onClick.AddListener(() => OnClickMerge?.Invoke(ui.Primary, ui.Secondary));
            return ui;
        }

        // ==================== UI 构建：启动屏 / 旗舰主界面 / 战斗 HUD / 锦囊 / MVP 结算 ====================

        void BuildLoadingSplash(RectTransform root)
        {
            if (PortraitViewport.Canvas != null)
            {
                _splashFullBg = MakePanel("SplashFullBackdrop", PortraitViewport.Canvas.transform, new Color(0.06f, 0.11f, 0.11f, 1f));
                _splashFullBg.transform.SetAsFirstSibling();
                StretchFull(_splashFullBg.GetComponent<RectTransform>());
                if (_coverSpr != null)
                {
                    var fImg = _splashFullBg.GetComponent<Image>();
                    fImg.sprite = _coverSpr;
                    fImg.preserveAspect = false;
                    fImg.color = new Color(0.92f, 0.95f, 0.93f, 1f);
                }
            }

            _splashPanel = MakePanel("LoadingSplash", root, new Color(0.06f, 0.11f, 0.11f, 0f));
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
                bgImg.color = new Color(0.92f, 0.95f, 0.93f, 1f);
            }

            // 修复 19.5:9 刘海长屏顶部接缝：TopScrim 向上延伸 +380px，确保 seam_gap = 0.0！
            var topMask = MakeBox("TopScrim", prt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, 380), new Vector2(0, 720), new Color(0.05f, 0.09f, 0.09f, 0.78f));
            var title = MakeText("Title", topMask, "三国占城令", _brushFont, 116, ColGoldTrim, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0, -448);
            title.rectTransform.sizeDelta = new Vector2(900, 145);
            AddShadowOutline(title.gameObject, new Color(0.10f, 0.05f, 0.03f, 0.95f));

            var sub = MakeText("Sub", topMask, "青瓷微缩沙盘 · 实时联机合营占城", _heavyFont, 32, ColCreamText, TextAnchor.MiddleCenter);
            sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = sub.rectTransform.pivot = new Vector2(0.5f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(0, -608);
            sub.rectTransform.sizeDelta = new Vector2(820, 52);

            var ageBadge = MakeSlicedBox("Cadpa8", prt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -36), new Vector2(96, 112), "ui_btn_jade");
            var ageNum = MakeText("Age", ageBadge, ComplianceConstants.CadpaAge8, _numFont, 44, Color.white, TextAnchor.MiddleCenter);
            ageNum.rectTransform.anchoredPosition = new Vector2(0, 16); ageNum.rectTransform.sizeDelta = new Vector2(88, 56);
            var ageSub = MakeText("AgeLbl", ageBadge, "适龄提示", _boldFont, 18, Color.white, TextAnchor.MiddleCenter);
            ageSub.rectTransform.anchoredPosition = new Vector2(0, -28); ageSub.rectTransform.sizeDelta = new Vector2(88, 28);

            var botMask = MakeBox("BotScrim", prt, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, -200), new Vector2(0, 544), new Color(0.05f, 0.09f, 0.09f, 0.88f));
            _splashPct = MakeText("Pct", botMask, "正在铺展青瓷微缩沙盘… 0%", _heavyFont, 27, ColCreamText, TextAnchor.MiddleCenter);
            _splashPct.rectTransform.anchorMin = _splashPct.rectTransform.anchorMax = _splashPct.rectTransform.pivot = new Vector2(0.5f, 0f);
            _splashPct.rectTransform.anchoredPosition = new Vector2(0, 474); _splashPct.rectTransform.sizeDelta = new Vector2(860, 42);

            var barBg = MakeSlicedBox("BarBg", botMask, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 420), new Vector2(780, 34), "ui_bar_track");
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(barBg, false);
            StretchFull(fillGo.AddComponent<RectTransform>(), 4f);
            _splashFill = fillGo.AddComponent<Image>();
            _splashFill.sprite = GetUiSprite("ui_bar_fill_jade");
            _splashFill.type = Image.Type.Sliced;

            var advice = MakeText("HealthAdvice", botMask, ComplianceConstants.HealthGameNotice, _boldFont, 22, new Color(0.86f, 0.90f, 0.88f, 0.94f), TextAnchor.MiddleCenter);
            advice.rectTransform.anchorMin = advice.rectTransform.anchorMax = advice.rectTransform.pivot = new Vector2(0.5f, 0f);
            advice.rectTransform.anchoredPosition = new Vector2(0, 308); advice.rectTransform.sizeDelta = new Vector2(980, 76);

            var copy = MakeText("Copyright", botMask, $"著作权人：{CloudConfig.CopyrightHolder}  ·  {AppVersionInfo.Display}", _boldFont, 22, new Color(0.74f, 0.82f, 0.79f, 0.88f), TextAnchor.MiddleCenter);
            copy.rectTransform.anchorMin = copy.rectTransform.anchorMax = copy.rectTransform.pivot = new Vector2(0.5f, 0f);
            copy.rectTransform.anchoredPosition = new Vector2(0, 238); copy.rectTransform.sizeDelta = new Vector2(980, 40);
        }

        /// <summary>旗舰核心主界面（对标《占城大师》/ Hex Warriors 黄金布局 × Style A 瓷玉描金工艺）。</summary>
        void BuildTitlePanel(RectTransform root)
        {
            _titlePanel = new GameObject("TitleOverlay");
            _titlePanel.transform.SetParent(root, false);
            var prt = _titlePanel.AddComponent<RectTransform>();
            StretchFull(prt);

            // 1. 顶部左侧主公名片卡（左对齐 684px 宽，严格左锚定杜绝奖杯图标与文字重叠，修复 P1-1！）
            var profCard = MakeSlicedBox("ProfileCard", prt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -18), new Vector2(684, 98), "ui_hud_topbar");
            var avRing = MakeSlicedBox("AvatarRing", profCard, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(78, 78), "ui_badge_ring");
            avRing.GetComponent<Image>().type = Image.Type.Simple;
            avRing.GetComponent<Image>().color = ColGoldTrim;
            MakeIcon("ShuAvatar", avRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62, 62), "icon_avatar_shu");

            _titleNameTxt = MakeText("PName", profCard, "蜀汉主公", _heavyFont, 30, ColCreamText, TextAnchor.MiddleLeft);
            _titleNameTxt.rectTransform.anchorMin = _titleNameTxt.rectTransform.anchorMax = _titleNameTxt.rectTransform.pivot = new Vector2(0, 0.5f);
            _titleNameTxt.rectTransform.anchoredPosition = new Vector2(104, 18);
            _titleNameTxt.rectTransform.sizeDelta = new Vector2(360, 38);
            AddShadowOutline(_titleNameTxt.gameObject, new Color(0.06f, 0.04f, 0.02f, 0.94f));

            _titleOnlineDotTxt = MakeText("OnlineDot", profCard, "● 在线", _boldFont, 22, ColJadeBright, TextAnchor.MiddleRight);
            _titleOnlineDotTxt.rectTransform.anchorMin = _titleOnlineDotTxt.rectTransform.anchorMax = _titleOnlineDotTxt.rectTransform.pivot = new Vector2(1, 0.5f);
            _titleOnlineDotTxt.rectTransform.anchoredPosition = new Vector2(-22, 18);
            _titleOnlineDotTxt.rectTransform.sizeDelta = new Vector2(148, 32);

            MakeIcon("RankTrophy", profCard, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(104, -20), new Vector2(30, 30), "icon_trophy");
            _titleRankTxt = MakeText("PRank", profCard, "白银校尉 · 1040杯", _boldFont, 24, ColGoldTrim, TextAnchor.MiddleLeft);
            _titleRankTxt.rectTransform.anchorMin = _titleRankTxt.rectTransform.anchorMax = _titleRankTxt.rectTransform.pivot = new Vector2(0, 0.5f);
            _titleRankTxt.rectTransform.anchoredPosition = new Vector2(142, -20);
            _titleRankTxt.rectTransform.sizeDelta = new Vector2(440, 34);

            // 2. 顶栏三联瓷玉资源条（木材 / 金币 / 全军战力）
            var woodPill = MakeSlicedBox("WoodPill", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-344, -126), new Vector2(328, 60), "ui_pill_gold");
            MakeIcon("WIco", woodPill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 1), new Vector2(42, 42), "icon_wood");
            _titleWoodTxt = MakeText("WTxt", woodPill, "木材 160", _heavyFont, 25, ColCreamText, TextAnchor.MiddleLeft);
            _titleWoodTxt.rectTransform.anchorMin = Vector2.zero; _titleWoodTxt.rectTransform.anchorMax = Vector2.one;
            _titleWoodTxt.rectTransform.offsetMin = new Vector2(64, 2); _titleWoodTxt.rectTransform.offsetMax = new Vector2(-10, 2);

            var coinPill = MakeSlicedBox("CoinPill", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -126), new Vector2(328, 60), "ui_pill_gold");
            MakeIcon("CIco", coinPill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 1), new Vector2(42, 42), "icon_coin");
            _titleCoinsTxt = MakeText("CTxt", coinPill, "金币 360", _heavyFont, 25, ColGoldTrim, TextAnchor.MiddleLeft);
            _titleCoinsTxt.rectTransform.anchorMin = Vector2.zero; _titleCoinsTxt.rectTransform.anchorMax = Vector2.one;
            _titleCoinsTxt.rectTransform.offsetMin = new Vector2(64, 2); _titleCoinsTxt.rectTransform.offsetMax = new Vector2(-10, 2);

            var powPill = MakeSlicedBox("PowPill", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(344, -126), new Vector2(328, 60), "ui_pill_tag");
            MakeIcon("PIco", powPill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 1), new Vector2(40, 40), "icon_swords_vs");
            _titlePowerTxt = MakeText("PTxt", powPill, "战力 1200", _heavyFont, 25, ColJadeBright, TextAnchor.MiddleLeft);
            _titlePowerTxt.rectTransform.anchorMin = Vector2.zero; _titlePowerTxt.rectTransform.anchorMax = Vector2.one;
            _titlePowerTxt.rectTransform.offsetMin = new Vector2(62, 2); _titlePowerTxt.rectTransform.offsetMax = new Vector2(-10, 2);

            // 3. 中部竞技场折耳缎带名牌 + 左右立体切换箭头（中间留出 930px 纯净 3D 微缩沙盘展示区！）
            var arenaRib = MakeSlicedBox("ArenaRibbon", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -198), new Vector2(780, 108), "ui_banner_ribbon");
            _titleArenaRibbonTxt = MakeText("ATitle", arenaRib, "竞技场一  中原逐鹿", _brushFont, 54, ColGoldTrim, TextAnchor.MiddleCenter);
            _titleArenaRibbonTxt.rectTransform.anchoredPosition = new Vector2(0, 8);
            _titleArenaRibbonTxt.rectTransform.sizeDelta = new Vector2(560, 74);
            AddShadowOutline(_titleArenaRibbonTxt.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));

            var subPill = MakeSlicedBox("ArenaSubPill", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -308), new Vector2(520, 46), "ui_pill_tag");
            _titleArenaSubTxt = MakeText("ASub", subPill, "广袤平川 · 正面会战", _boldFont, 22, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_titleArenaSubTxt.rectTransform);

            // 左右竞技场切换箭头（严格对称 centered pivot，100% 完整显露！）
            var prevBtn = MakeCircleArrowBtn("ArenaPrevBtn", prt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(62, 160), true);
            prevBtn.onClick.AddListener(() =>
            {
                _selectedStageIdx = (_selectedStageIdx + GameDefs.Stages.Length - 1) % GameDefs.Stages.Length;
                AudioManager.Instance?.Play("sfx_click", 0.7f);
                OnStartStage?.Invoke(-(_selectedStageIdx + 1));
            });

            var nextBtn = MakeCircleArrowBtn("ArenaNextBtn", prt, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-62, 160), false);
            nextBtn.onClick.AddListener(() =>
            {
                _selectedStageIdx = (_selectedStageIdx + 1) % GameDefs.Stages.Length;
                AudioManager.Instance?.Play("sfx_click", 0.7f);
                OnStartStage?.Invoke(-(_selectedStageIdx + 1));
            });

            // 4. 沙盘下方：段位奖杯进阶条（对标《占城大师》主界面奖杯之路！）
            var roadBar = MakeSlicedBox("TrophyRoad", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 568), new Vector2(828, 68), "ui_hud_topbar");
            MakeIcon("RoadIco", roadBar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(44, 44), "icon_trophy");
            var rTrack = MakeSlicedBox("RTrack", roadBar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(22, 10), new Vector2(-88, 18), "ui_bar_track");
            var rfGo = new GameObject("RFill");
            rfGo.transform.SetParent(rTrack, false);
            StretchFull(rfGo.AddComponent<RectTransform>(), 2f);
            _titleTrophyFill = rfGo.AddComponent<Image>();
            _titleTrophyFill.sprite = GetUiSprite("ui_bar_fill_jade");
            _titleTrophyFill.type = Image.Type.Sliced;

            _titleTrophyRoadTxt = MakeText("RoadTxt", roadBar, "段位进阶 1040/1120杯 · 胜+28杯", _heavyFont, 22, ColCreamText, TextAnchor.MiddleLeft);
            _titleTrophyRoadTxt.rectTransform.anchorMin = new Vector2(0, 0.36f); _titleTrophyRoadTxt.rectTransform.anchorMax = new Vector2(1, 1f);
            _titleTrophyRoadTxt.rectTransform.offsetMin = new Vector2(68, 0); _titleTrophyRoadTxt.rectTransform.offsetMax = new Vector2(-16, 0);

            // 5. 黄金三角核心行动区（左：阵容牌库 | 中：超大翡翠联机对战巨钮 | 右：好友约战，严格留出 26px 光学呼吸间距！）
            var deckWing = MakeArtButton("WingDeckBtn", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-374, 424), new Vector2(214, 120), UiBtnStyle.Slate, "", 22, out _);
            MakeIcon("WDeckIco", deckWing.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(62, 62), "icon_deck");
            var wdLbl = MakeText("WDeckLbl", deckWing.transform, "阵容牌库", _heavyFont, 24, ColCreamText, TextAnchor.MiddleCenter);
            wdLbl.rectTransform.anchorMin = new Vector2(0, 0); wdLbl.rectTransform.anchorMax = new Vector2(1, 0); wdLbl.rectTransform.pivot = new Vector2(0.5f, 0);
            wdLbl.rectTransform.anchoredPosition = new Vector2(0, 20); wdLbl.rectTransform.sizeDelta = new Vector2(0, 32);
            AddShadowOutline(wdLbl.gameObject, new Color(0.04f, 0.05f, 0.04f, 0.90f));
            var dDot = MakeSlicedBox("DeckWingDot", deckWing.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-6, -4), new Vector2(78, 28), "ui_btn_crimson");
            dDot.GetComponent<Image>().raycastTarget = false;
            var dDotT = MakeText("DT", dDot, "可升级", _heavyFont, 17, Color.white, TextAnchor.MiddleCenter);
            StretchFull(dDotT.rectTransform);
            _deckRedDotWing = dDot.gameObject;
            deckWing.onClick.AddListener(() => OnOpenDeck?.Invoke());

            var startBtn = MakeArtButton("StartBattleBtn", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 420), new Vector2(468, 128), UiBtnStyle.Jade, "   联机匹配对战", 40, out _);
            MakeIcon("StartSwordIcon", startBtn.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(36, 4), new Vector2(68, 68), "icon_swords_vs");
            startBtn.onClick.AddListener(() => OnStartStage?.Invoke(_selectedStageIdx));

            var friendWing = MakeArtButton("WingFriendBtn", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(374, 424), new Vector2(214, 120), UiBtnStyle.Gold, "", 22, out _);
            MakeIcon("WFrIco", friendWing.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(66, 56), "icon_friends");
            var wfLbl = MakeText("WFrLbl", friendWing.transform, "好友约战", _heavyFont, 24, ColDarkInk, TextAnchor.MiddleCenter);
            wfLbl.rectTransform.anchorMin = new Vector2(0, 0); wfLbl.rectTransform.anchorMax = new Vector2(1, 0); wfLbl.rectTransform.pivot = new Vector2(0.5f, 0);
            wfLbl.rectTransform.anchoredPosition = new Vector2(0, 20); wfLbl.rectTransform.sizeDelta = new Vector2(0, 32);
            friendWing.onClick.AddListener(() => OnOpenFriendRoom?.Invoke());

            // 6. 3 槽战利品军匣展示排（对标《占城大师》宝箱位，下缘留出充裕呼吸间距！）
            _chestSlots.Clear();
            for (int i = 0; i < 3; i++)
            {
                int slotIdx = i;
                float x = (i - 1) * 336f;
                var slot = MakeSlicedBox($"ChestSlot_{i}", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x, 192), new Vector2(316, 212), "ui_card_mahogany");
                var btn = slot.gameObject.AddComponent<Button>();
                slot.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() => OnOpenChest?.Invoke(slotIdx));

                var ico = MakeIcon("CIco", slot, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(98, 98), "icon_chest_wood");
                var nTxt = MakeText("CName", slot, "空军匣槽", _heavyFont, 25, ColCreamText, TextAnchor.MiddleCenter);
                nTxt.rectTransform.anchoredPosition = new Vector2(0, -26); nTxt.rectTransform.sizeDelta = new Vector2(280, 34);
                AddShadowOutline(nTxt.gameObject, new Color(0.06f, 0.04f, 0.02f, 0.92f));

                var aTxt = MakeText("CAct", slot, "胜场掉落", _heavyFont, 22, ColGoldTrim, TextAnchor.MiddleCenter);
                aTxt.rectTransform.anchoredPosition = new Vector2(0, -60); aTxt.rectTransform.sizeDelta = new Vector2(280, 32);

                _chestSlots.Add(new ChestSlotUi { Bg = slot.GetComponent<Image>(), Icon = ico, NameTxt = nTxt, ActionTxt = aTxt, Btn = btn });
            }

            // 7. 底部 4 格旗舰导航坞（牌库 | 对战[高亮] | 九州 | 战榜）
            var tabBar = MakeSlicedBox("BottomTabBar", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(1032, 154), "ui_tab_bar");
            BuildNavTab(tabBar, -372f, "牌库", "icon_deck", false, () => OnOpenDeck?.Invoke(), out _deckRedDotTab);
            BuildNavTab(tabBar, -124f, "对战", "icon_swords_vs", true, () => AudioManager.Instance?.Play("sfx_click", 0.6f), out _);
            BuildNavTab(tabBar, 124f,  "九州", "icon_territory", false, () => OnOpenTerritory?.Invoke(), out _terrGoldDotTab);
            BuildNavTab(tabBar, 372f,  "战榜", "icon_trophy", false, () => OnOpenLeaderboard?.Invoke(), out _);
        }

        void BuildNavTab(Transform parent, float x, string label, string iconKey, bool active, Action onClick, out GameObject dotObj)
        {
            var rt = MakeSlicedBox($"Tab_{label}", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, active ? 10f : 0f), new Vector2(236, active ? 142 : 126), active ? "ui_tab_active" : "ui_card_mahogany");
            var btn = rt.gameObject.AddComponent<Button>();
            rt.gameObject.AddComponent<UiButtonPressFeel>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            MakeIcon("Ico", rt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(active ? 72 : 62, active ? 72 : 62), iconKey);
            var t = MakeText("Lbl", rt, label, _heavyFont, active ? 28 : 25, active ? ColGoldTrim : ColCreamText, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = new Vector2(0, 0); t.rectTransform.anchorMax = new Vector2(1, 0); t.rectTransform.pivot = new Vector2(0.5f, 0);
            t.rectTransform.anchoredPosition = new Vector2(0, 12); t.rectTransform.sizeDelta = new Vector2(0, 34);
            AddShadowOutline(t.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.94f));

            var dotGo = new GameObject("Dot");
            dotGo.transform.SetParent(rt, false);
            var dotRt = dotGo.AddComponent<RectTransform>();
            dotRt.anchorMin = dotRt.anchorMax = dotRt.pivot = new Vector2(1, 1);
            dotRt.anchoredPosition = new Vector2(-24, -20);
            dotRt.sizeDelta = new Vector2(24, 24);
            var dotImg = dotGo.AddComponent<Image>();
            dotImg.sprite = GetUiSprite("ui_badge_ring");
            dotImg.color = new Color(0.98f, 0.34f, 0.24f, 1f);
            dotImg.raycastTarget = false;
            dotGo.SetActive(false);
            dotObj = dotGo;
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

        void BuildBattleHud(RectTransform root)
        {
            _battleHud = new GameObject("BattleHud");
            _battleHud.transform.SetParent(root, false);
            var hrt = _battleHud.AddComponent<RectTransform>();
            StretchFull(hrt);

            // 1. 雕塑紫檀鎏金顶栏（含蜀/魏双方武将圆徽 + 中央倒计时 + 凹凸红绿领地拉锯条）
            var topBar = MakeSlicedBox("TopBar", hrt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(1016, 140), "ui_hud_topbar");

            var pRing = MakeSlicedBox("PRing", topBar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 12), new Vector2(68, 68), "ui_badge_ring");
            pRing.GetComponent<Image>().type = Image.Type.Simple; pRing.GetComponent<Image>().color = ColJadeBright;
            MakeIcon("PAv", pRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54, 54), "icon_avatar_shu");

            _pTileTxt = MakeText("PTiles", topBar, "蜀 55", _heavyFont, 34, ColJadeBright, TextAnchor.MiddleLeft);
            _pTileTxt.rectTransform.anchorMin = new Vector2(0, 0.44f); _pTileTxt.rectTransform.anchorMax = new Vector2(0.34f, 1f);
            _pTileTxt.rectTransform.offsetMin = new Vector2(96, 0); _pTileTxt.rectTransform.offsetMax = Vector2.zero;
            AddShadowOutline(_pTileTxt.gameObject, new Color(0.04f, 0.04f, 0.04f, 0.92f));

            _timerTxt = MakeText("Timer", topBar, "03:00", _numFont, 46, ColGoldTrim, TextAnchor.MiddleCenter);
            _timerTxt.rectTransform.anchorMin = new Vector2(0.34f, 0.44f); _timerTxt.rectTransform.anchorMax = new Vector2(0.66f, 1f);
            _timerTxt.rectTransform.offsetMin = Vector2.zero; _timerTxt.rectTransform.offsetMax = Vector2.zero;
            AddShadowOutline(_timerTxt.gameObject, new Color(0.06f, 0.03f, 0.02f, 0.95f));

            var eRing = MakeSlicedBox("ERing", topBar, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 12), new Vector2(68, 68), "ui_badge_ring");
            eRing.GetComponent<Image>().type = Image.Type.Simple; eRing.GetComponent<Image>().color = ColCinnabar;
            MakeIcon("EAv", eRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54, 54), "icon_avatar_wei");

            _eTileTxt = MakeText("ETiles", topBar, "敌 55", _heavyFont, 34, ColCinnabar, TextAnchor.MiddleRight);
            _eTileTxt.rectTransform.anchorMin = new Vector2(0.66f, 0.44f); _eTileTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            _eTileTxt.rectTransform.offsetMin = Vector2.zero; _eTileTxt.rectTransform.offsetMax = new Vector2(-96, 0);
            AddShadowOutline(_eTileTxt.gameObject, new Color(0.04f, 0.04f, 0.04f, 0.92f));

            _stageTagTxt = MakeText("StageTag", topBar, "中原逐鹿 · VS 逍遥张辽", _boldFont, 21, new Color(0.92f, 0.90f, 0.84f, 0.95f), TextAnchor.MiddleCenter);
            _stageTagTxt.rectTransform.anchoredPosition = new Vector2(0, -10);
            _stageTagTxt.rectTransform.sizeDelta = new Vector2(540, 28);

            var ratioBg = MakeSlicedBox("RatioBg", topBar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(936, 22), "ui_bar_fill_crimson");
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(ratioBg, false);
            StretchFull(fillGo.AddComponent<RectTransform>(), 0f);
            _tileRatioFill = fillGo.AddComponent<Image>();
            _tileRatioFill.sprite = GetUiSprite("ui_bar_fill_jade");
            _tileRatioFill.type = Image.Type.Sliced;
            _tileRatioFill.pixelsPerUnitMultiplier = 1.5f;

            // 2. 顶栏下方标准化青瓷石 3D 按钮（主页 / 音效 / 兵书指南）+ 右侧联机/狂潮状态章
            var backBtn = MakeArtButton("BackBtn", hrt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -166), new Vector2(114, 58), UiBtnStyle.Slate, "主页", 24, out _);
            backBtn.onClick.AddListener(() => OnBackToTitle?.Invoke());

            var audBtn = MakeArtButton("AudioBtn", hrt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(154, -166), new Vector2(114, 58), UiBtnStyle.Slate, "音效", 24, out _audioTxt);
            audBtn.onClick.AddListener(() => OnToggleAudio?.Invoke());

            var guideBtn = MakeArtButton("GuideBtn", hrt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(278, -166), new Vector2(146, 58), UiBtnStyle.Gold, "    指南", 24, out _);
            MakeIcon("GIco", guideBtn.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 3), new Vector2(38, 38), "icon_guide");
            guideBtn.onClick.AddListener(() => { AudioManager.Instance?.Play("sfx_click", 0.7f); ShowGuideModal(); });

            var netPill = MakeSlicedBox("NetBadge", hrt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -166), new Vector2(262, 58), "ui_pill_tag");
            _netBadgeBg = netPill.GetComponent<Image>();
            _netBadgeTxt = MakeText("NetTxt", netPill, "天梯联机实战", _heavyFont, 23, ColJadeBright, TextAnchor.MiddleCenter);
            _netBadgeTxt.rectTransform.anchorMin = Vector2.zero; _netBadgeTxt.rectTransform.anchorMax = Vector2.one;
            _netBadgeTxt.rectTransform.offsetMin = new Vector2(6f, 5f); _netBadgeTxt.rectTransform.offsetMax = new Vector2(-6f, 1f);

            // 战术捷报条
            var banRt = MakeSlicedBox("Banner", hrt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -236), new Vector2(720, 62), "ui_pill_gold");
            _bannerTxt = MakeText("BanTxt", banRt, "", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_bannerTxt.rectTransform);
            _bannerGo = banRt.gameObject;
            _bannerGo.SetActive(false);

            // 2B. 传奇名将降临斜切英雄登场横幅（非阻塞，1:25 燃爆全场！）
            var cutRt = MakeSlicedBox("HeroCutIn", hrt, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(0, 196), "ui_cutin_slash");
            cutRt.GetComponent<Image>().raycastTarget = false;
            _cutInHeroImg = MakeIcon("CutHero", cutRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(44, 16), new Vector2(220, 220), "icon_avatar_shu");
            _cutInTitleTxt = MakeText("CutTitle", cutRt, "传奇名将降临 常山赵云出世", _brushFont, 54, ColGoldTrim, TextAnchor.MiddleLeft);
            _cutInTitleTxt.rectTransform.anchorMin = new Vector2(0, 0.45f); _cutInTitleTxt.rectTransform.anchorMax = new Vector2(1, 1f);
            _cutInTitleTxt.rectTransform.offsetMin = new Vector2(276, 0); _cutInTitleTxt.rectTransform.offsetMax = new Vector2(-28, -14);
            AddShadowOutline(_cutInTitleTxt.gameObject, new Color(0.08f, 0.02f, 0.02f, 0.96f));
            _cutInSubTxt = MakeText("CutSub", cutRt, "神营传奇暴率翻倍 · 前线空降神营250！", _heavyFont, 27, ColCreamText, TextAnchor.MiddleLeft);
            _cutInSubTxt.rectTransform.anchorMin = new Vector2(0, 0); _cutInSubTxt.rectTransform.anchorMax = new Vector2(1, 0.48f);
            _cutInSubTxt.rectTransform.offsetMin = new Vector2(276, 18); _cutInSubTxt.rectTransform.offsetMax = new Vector2(-28, 0);
            _cutInGo = cutRt.gameObject;
            _cutInGo.SetActive(false);

            // 2C. 建筑点击视察精简浮条（位于底部 HUD 上方，零挡视线）
            var inspRt = MakeSlicedBox("BuildingInspector", hrt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 218), new Vector2(640, 94), "ui_hud_topbar");
            inspRt.GetComponent<Image>().raycastTarget = false;
            var iRing = MakeSlicedBox("IRing", inspRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(68, 68), "ui_badge_ring");
            _inspectRingImg = iRing.GetComponent<Image>(); _inspectRingImg.type = Image.Type.Simple; _inspectRingImg.raycastTarget = false;
            var ipGo = new GameObject("IPort"); ipGo.transform.SetParent(iRing, false); StretchFull(ipGo.AddComponent<RectTransform>(), 8f);
            _inspectPortImg = ipGo.AddComponent<Image>(); _inspectPortImg.preserveAspect = true; _inspectPortImg.raycastTarget = false;
            _inspectTitleTxt = MakeText("ITitle", inspRt, "", _heavyFont, 25, ColGoldTrim, TextAnchor.MiddleLeft);
            _inspectTitleTxt.rectTransform.anchorMin = new Vector2(0, 0.48f); _inspectTitleTxt.rectTransform.anchorMax = new Vector2(1, 1f);
            _inspectTitleTxt.rectTransform.offsetMin = new Vector2(96, 0); _inspectTitleTxt.rectTransform.offsetMax = new Vector2(-14, -4);
            _inspectStatsTxt = MakeText("IStats", inspRt, "", _boldFont, 20, ColCreamText, TextAnchor.MiddleLeft);
            _inspectStatsTxt.rectTransform.anchorMin = new Vector2(0, 0); _inspectStatsTxt.rectTransform.anchorMax = new Vector2(1, 0.50f);
            _inspectStatsTxt.rectTransform.offsetMin = new Vector2(96, 6); _inspectStatsTxt.rectTransform.offsetMax = new Vector2(-14, 0);
            _inspectGo = inspRt.gameObject;
            _inspectGo.SetActive(false);

            // 3. 左下角：鎏金军饷盒 + 倍速钮 + 镜头复位指南针钮（对标《占城大师》底部左区！）
            var goldBox = MakeSlicedBox("GoldPurse", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 30), new Vector2(354, 104), "ui_pill_gold");
            MakeIcon("CoinIcon", goldBox, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 2), new Vector2(60, 60), "icon_coin");
            var goldLbl = MakeText("GLbl", goldBox, "军饷", _boldFont, 22, new Color(0.95f, 0.88f, 0.68f, 1f), TextAnchor.MiddleLeft);
            goldLbl.rectTransform.anchorMin = new Vector2(0, 0.50f); goldLbl.rectTransform.anchorMax = new Vector2(0.58f, 0.96f);
            goldLbl.rectTransform.offsetMin = new Vector2(84, 0); goldLbl.rectTransform.offsetMax = Vector2.zero;
            _goldRateTxt = MakeText("GRate", goldBox, "+3.9/秒", _heavyFont, 24, ColJadeBright, TextAnchor.MiddleLeft);
            _goldRateTxt.rectTransform.anchorMin = new Vector2(0, 0.08f); _goldRateTxt.rectTransform.anchorMax = new Vector2(0.60f, 0.54f);
            _goldRateTxt.rectTransform.offsetMin = new Vector2(84, 0); _goldRateTxt.rectTransform.offsetMax = Vector2.zero;
            _goldTxt = MakeText("GVal", goldBox, "75", _numFont, 46, ColGoldTrim, TextAnchor.MiddleRight);
            _goldTxt.rectTransform.anchorMin = new Vector2(0.52f, 0.04f); _goldTxt.rectTransform.anchorMax = new Vector2(1, 0.98f);
            _goldTxt.rectTransform.offsetMin = Vector2.zero; _goldTxt.rectTransform.offsetMax = new Vector2(-22, 0);
            AddShadowOutline(_goldTxt.gameObject, new Color(0.08f, 0.04f, 0.02f, 0.94f));

            var synBox = MakeSlicedBox("SynergyPill", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 144), new Vector2(368, 52), "ui_pill_tag");
            _synergyTxt = MakeText("SynTxt", synBox, "粮仓 1 · 蜀营 1/4", _heavyFont, 23, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_synergyTxt.rectTransform);

            var spdBtn = MakeArtButton("SpeedBtn", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(394, 42), new Vector2(112, 78), UiBtnStyle.Slate, "1.0×", 27, out _speedTxt);
            _speedTxt.font = _numFont; _speedTxt.color = ColGoldTrim;
            spdBtn.onClick.AddListener(() => OnToggleSpeed?.Invoke());

            _camResetBtn = MakeArtButton("CamResetBtn", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(516, 42), new Vector2(82, 78), UiBtnStyle.Slate, "", 20, out _);
            MakeIcon("CamIco", _camResetBtn.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 3), new Vector2(54, 54), "icon_camera_reset");
            _camResetBtn.onClick.AddListener(() => OnResetCamera?.Invoke());

            // 4. 右下角：雕塑青铜鎏金【赤壁火船】大招勋章（金属鎏金径向充能环）+ 战术表情气泡钮！
            var emoteBtn = MakeArtButton("EmoteBtn", hrt, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-38, 232), new Vector2(84, 72), UiBtnStyle.Slate, "", 20, out _);
            MakeIcon("EmIco", emoteBtn.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 3), new Vector2(52, 46), "icon_chat_emote");
            emoteBtn.onClick.AddListener(() => OnSendEmote?.Invoke());

            var ebRt = MakeSlicedBox("EmoteBubble", hrt, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-132, 240), new Vector2(216, 62), "ui_card_gold");
            _emoteBubbleTxt = MakeText("EbTxt", ebRt, "全军冲锋！", _heavyFont, 26, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_emoteBubbleTxt.rectTransform);
            _emoteBubbleGo = ebRt.gameObject;
            _emoteBubbleGo.SetActive(false);

            var ultGo = new GameObject("UltimateOrb");
            ultGo.transform.SetParent(hrt, false);
            var uRt = ultGo.AddComponent<RectTransform>();
            uRt.anchorMin = new Vector2(1, 0); uRt.anchorMax = new Vector2(1, 0); uRt.pivot = new Vector2(1, 0);
            uRt.anchoredPosition = new Vector2(-30, 26); uRt.sizeDelta = new Vector2(198, 198);

            _ultMedallionImg = ultGo.AddComponent<Image>();
            _ultMedallionImg.sprite = GetUiSprite("ui_ult_medallion");
            _ultMedallionImg.preserveAspect = true;

            var ringGo = new GameObject("ChargeRing");
            ringGo.transform.SetParent(uRt, false);
            StretchFull(ringGo.AddComponent<RectTransform>(), 14f);
            _ultRingFillImg = ringGo.AddComponent<Image>();
            _ultRingFillImg.sprite = GetUiSprite("ui_radial_ring");
            _ultRingFillImg.type = Image.Type.Filled;
            _ultRingFillImg.fillMethod = Image.FillMethod.Radial360;
            _ultRingFillImg.fillOrigin = (int)Image.Origin360.Top;
            _ultRingFillImg.color = ColGoldTrim;
            _ultRingFillImg.raycastTarget = false;

            MakeIcon("FireShipIcon", uRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(104, 104), "icon_fireship");

            var ultPill = MakeSlicedBox("UltPill", uRt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(154, 42), "ui_pill_tag");
            ultPill.GetComponent<Image>().raycastTarget = false;
            _ultStateTxt = MakeText("UltTxt", ultPill, "火船 12%", _heavyFont, 22, ColCreamText, TextAnchor.MiddleCenter);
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

            _stratTakeAllBtn = MakeArtButton("TakeAllBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(756, 102), UiBtnStyle.Gold, "★ 三项全都要（观礼得全策）", 34, out _);
            _stratTakeAllBtn.onClick.AddListener(() => OnChooseStratagem?.Invoke(0, true));
            _stratagemModal.SetActive(false);
        }

        /// <summary>旗舰 MVP 胜利结算弹窗（对标 Hex Warriors MVP Victory：英雄高光立绘 + 3 格瓷玉战利品卡 + 观礼双倍包！）。</summary>
        void BuildResultModal(RectTransform root)
        {
            _resultModal = MakePanel("ResultModal", root, new Color(0.04f, 0.07f, 0.07f, 0.86f));
            var mrt = _resultModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("ResBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(952, 1140), "ui_panel_modal");

            var hdrRibbon = MakeSlicedBox("ResRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(780, 130), "ui_banner_ribbon");
            _resTitleTxt = MakeText("RTitle", hdrRibbon, "攻城大捷", _brushFont, 76, ColGoldTrim, TextAnchor.MiddleCenter);
            _resTitleTxt.rectTransform.anchoredPosition = new Vector2(0, 8); _resTitleTxt.rectTransform.sizeDelta = new Vector2(540, 94);
            AddShadowOutline(_resTitleTxt.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));

            // 顶部 MVP 名将立绘展示台
            var mvpFrame = MakeSlicedBox("MvpFrame", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -108), new Vector2(214, 214), "ui_card_legend");
            _resMvpFrameImg = mvpFrame.GetComponent<Image>();
            var mvpArtGo = new GameObject("MvpHero");
            mvpArtGo.transform.SetParent(mvpFrame, false);
            StretchFull(mvpArtGo.AddComponent<RectTransform>(), 18f);
            _resMvpHeroImg = mvpArtGo.AddComponent<Image>();
            _resMvpHeroImg.preserveAspect = true;

            _resMvpTagTxt = MakeText("MvpTag", box, "★ 本局 MVP · 武圣关羽 ★", _heavyFont, 30, ColGoldTrim, TextAnchor.MiddleCenter);
            _resMvpTagTxt.rectTransform.anchoredPosition = new Vector2(0, 224); _resMvpTagTxt.rectTransform.sizeDelta = new Vector2(820, 42);

            _resReasonTxt = MakeText("RReason", box, "", _boldFont, 26, ColCreamText, TextAnchor.MiddleCenter);
            _resReasonTxt.rectTransform.anchoredPosition = new Vector2(0, 178); _resReasonTxt.rectTransform.sizeDelta = new Vector2(840, 42);

            // 3 格瓷玉战利品卡（木材 / 金币 / 军匣或奖杯，底部文字上抬留足呼吸边距）
            var r1 = MakeSlicedBox("Rew1", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-272, 54), new Vector2(252, 168), "ui_card_jade");
            MakeIcon("R1I", r1, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(82, 82), "icon_wood");
            _resRew1Txt = MakeText("R1T", r1, "木材 +95", _heavyFont, 26, ColCreamText, TextAnchor.MiddleCenter);
            _resRew1Txt.rectTransform.anchoredPosition = new Vector2(0, -40); _resRew1Txt.rectTransform.sizeDelta = new Vector2(236, 38);

            var r2 = MakeSlicedBox("Rew2", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 54), new Vector2(252, 168), "ui_card_gold");
            MakeIcon("R2I", r2, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(82, 82), "icon_coin");
            _resRew2Txt = MakeText("R2T", r2, "金币 +220", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleCenter);
            _resRew2Txt.rectTransform.anchoredPosition = new Vector2(0, -40); _resRew2Txt.rectTransform.sizeDelta = new Vector2(236, 38);

            var r3 = MakeSlicedBox("Rew3", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(272, 54), new Vector2(252, 168), "ui_card_epic");
            _resRew3Icon = MakeIcon("R3I", r3, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(82, 82), "icon_chest_gold");
            _resRew3Txt = MakeText("R3T", r3, "军匣 ×1", _heavyFont, 26, ColCreamText, TextAnchor.MiddleCenter);
            _resRew3Txt.rectTransform.anchoredPosition = new Vector2(0, -40); _resRew3Txt.rectTransform.sizeDelta = new Vector2(236, 38);

            var statPanel = MakeSlicedBox("StatPanel", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -112), new Vector2(844, 128), "ui_card_mahogany");
            _resStatsTxt = MakeText("RStats", statPanel, "", _heavyFont, 24, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_resStatsTxt.rectTransform, 18f);

            _resDoubleBtn = MakeArtButton("DoublePackBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 246), new Vector2(740, 92), UiBtnStyle.Gold, "★ 观礼双倍军饷包（+200金币 +100木材）", 29, out _);
            _resDoubleBtn.onClick.AddListener(() => { if (!_doubleClaimed) OnClaimDoubleReward?.Invoke(); });

            _resPrimaryBtn = MakeArtButton("PrimaryResBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 134), new Vector2(740, 98), UiBtnStyle.Jade, "继续联网匹配", 34, out _resPrimaryBtnTxt);
            _resPrimaryBtn.onClick.AddListener(() => OnReplayOrNext?.Invoke(!_lastMatchWon));

            var homeBtn = MakeArtButton("HomeResBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(400, 78), UiBtnStyle.Slate, "返回沙盘大厅", 27, out _);
            homeBtn.onClick.AddListener(() => OnBackToTitle?.Invoke());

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
            if (sp != null && size.y > 1f && sp.rect.height > size.y + 4f)
                img.pixelsPerUnitMultiplier = Mathf.Clamp(sp.rect.height / size.y, 1f, 2.5f);
            return rt;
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
            rt.gameObject.AddComponent<UiButtonPressFeel>();

            outTxt = MakeText("Lbl", rt, label, _heavyFont, fontSize, tc, TextAnchor.MiddleCenter);
            outTxt.rectTransform.anchorMin = Vector2.zero;
            outTxt.rectTransform.anchorMax = Vector2.one;
            outTxt.rectTransform.offsetMin = new Vector2(10f, 8f);
            outTxt.rectTransform.offsetMax = new Vector2(-10f, -2f);
            if (style != UiBtnStyle.Gold)
                AddShadowOutline(outTxt.gameObject, new Color(0.04f, 0.05f, 0.04f, 0.88f));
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
            t.font = font; t.fontSize = size; t.color = col; t.alignment = align; t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void AddShadowOutline(GameObject go, Color col)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = col;
            s.effectDistance = new Vector2(2f, -3f);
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
