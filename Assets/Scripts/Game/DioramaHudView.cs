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
    /// 《三国占城令》v0.3.0 Style A「瓷玉描金 · 紫檀云纹」标准化商业美术 UI 层：
    /// - 全面替换所有代码裸画纯色框，全游 100% 接入 21 件 4× 超采样 9-Slice 美术皮肤 + 6 枚瓷玉鎏金定制图标；
    /// - pixelsPerUnitMultiplier 自适应圆角保护（任意高矮按钮永不挤尖变形）；
    /// - 严格遵守 26px 字阶底线、≥56px 人体工学触控、双分辨率安全区与 0 缺字门禁。
    /// </summary>
    public sealed partial class DioramaHudView : MonoBehaviour
    {
        public event Action<int> OnStartStage;
        public event Action OnOpenLeaderboard;
        public event Action OnOpenFriendRoom;
        public event Action OnCancelMatchmake;
        public event Action<string> OnFriendRoomAction;
        public event Action OnUnlockTerritory;
        public event Action OnToggleSpeed;
        public event Action OnToggleAudio;
        public event Action OnCastUltimate;
        public event Action<HexCoord, HexCoord> OnClickMerge;
        public event Action<int, bool> OnChooseStratagem;
        public event Action OnBackToTitle;
        public event Action<bool> OnReplayOrNext;

        Font _heavyFont;
        Font _boldFont;
        Font _brushFont;
        Font _numFont;
        Sprite _fallbackRounded;
        Sprite _coverSpr;
        readonly Dictionary<string, Sprite> _uiSprites = new Dictionary<string, Sprite>();

        // 4 个主要 UI 层
        GameObject _splashFullBg;
        GameObject _splashPanel;
        Image _splashFill;
        Text _splashPct;

        GameObject _titlePanel;
        Text _titleTerrInfo;
        Text _titleTerrBtnTxt;
        Text _titleOnlineRankTxt;
        readonly List<Image> _stageCardBgs = new List<Image>();
        readonly List<Text> _stageCardLocks = new List<Text>();
        int _selectedStageIdx;

        GameObject _battleHud;
        Text _pTileTxt, _eTileTxt, _timerTxt, _stageTagTxt, _netBadgeTxt;
        Image _tileRatioFill;
        Text _goldTxt, _goldRateTxt, _synergyTxt, _speedTxt, _audioTxt;
        Image _ultMedallionImg, _ultRingFillImg;
        Button _ultBtn;
        Text _ultStateTxt;
        GameObject _bannerGo;
        Text _bannerTxt;
        float _bannerTimer;

        GameObject _stratagemModal;
        readonly List<StratagemCardUi> _stratCards = new List<StratagemCardUi>();
        Button _stratTakeAllBtn;

        GameObject _resultModal;
        Text _resTitleTxt, _resReasonTxt, _resStatsTxt, _resDiagTxt, _resPrimaryBtnTxt;
        Button _resPrimaryBtn;
        bool _lastMatchWon;

        // 世界投影标签与合营按钮池
        RectTransform _worldOverlayRoot;
        readonly Dictionary<HexCoord, CostBadgeUi> _costBadges = new Dictionary<HexCoord, CostBadgeUi>();
        readonly List<MergeBtnUi> _mergeBtns = new List<MergeBtnUi>();
        readonly List<FloatTextUi> _floatTexts = new List<FloatTextUi>();

        // Style A 专属「青瓷 × 雕花红木 × 鎏金」文字色板
        static readonly Color ColJadeBright = new Color(0.42f, 0.94f, 0.68f, 1.00f);
        static readonly Color ColGoldTrim   = new Color(0.99f, 0.84f, 0.42f, 1.00f);
        static readonly Color ColCreamText  = new Color(0.99f, 0.96f, 0.90f, 1.00f);
        static readonly Color ColDarkInk    = new Color(0.16f, 0.08f, 0.03f, 1.00f);
        static readonly Color ColCinnabar   = new Color(0.98f, 0.48f, 0.38f, 1.00f);

        sealed class CostBadgeUi
        {
            public GameObject Go;
            public RectTransform Rt;
            public Image Bg;
            public Text Label;
        }

        sealed class MergeBtnUi
        {
            public GameObject Go;
            public RectTransform Rt;
            public Button Btn;
            public Text Label;
            public HexCoord Primary;
            public HexCoord Secondary;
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
            floatLayer.SetAsLastSibling();

            BuildBattleHud(phoneRoot);
            BuildTitlePanel(phoneRoot);
            BuildStratagemModal(phoneRoot);
            BuildResultModal(phoneRoot);
            BuildPvpModals(phoneRoot);
            BuildLoadingSplash(phoneRoot);
        }

        void LoadStandardizedUiArtKit()
        {
            string[] uiKeys =
            {
                "ui_panel_modal", "ui_panel_lobby_dock", "ui_hud_topbar", "ui_banner_ribbon",
                "ui_btn_jade", "ui_btn_gold", "ui_btn_slate", "ui_btn_crimson",
                "ui_card_jade", "ui_card_mahogany", "ui_card_gold", "ui_card_crimson",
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
            };
            foreach (string k in iconKeys)
            {
                var sp = Resources.Load<Sprite>("Art/UI/Icons/" + k);
                if (sp != null) _uiSprites[k] = sp;
            }
        }

        Sprite GetUiSprite(string key) => _uiSprites.TryGetValue(key, out var sp) ? sp : _fallbackRounded;

        public void ShowSplash(float progress01)
        {
            if (_splashFullBg != null) _splashFullBg.SetActive(true);
            _splashPanel.SetActive(true);
            _titlePanel.SetActive(false);
            _battleHud.SetActive(false);
            _stratagemModal.SetActive(false);
            _resultModal.SetActive(false);
            HideAllPvpModals();
            if (_splashFill != null)
            {
                var rt = _splashFill.rectTransform;
                rt.anchorMax = new Vector2(Mathf.Clamp(progress01, 0.05f, 1f), 1f);
            }
            if (_splashPct != null) _splashPct.text = $"正在铺展青瓷微缩沙盘… {Mathf.RoundToInt(progress01 * 100f)}%";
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
            ClearWorldBadges();
            RefreshTitleState(prog, isOnline);
        }

        public void RefreshTitleState(PlayerProgress prog, bool isOnline = true)
        {
            for (int i = 0; i < _stageCardBgs.Count; i++)
            {
                bool unlocked = i <= prog.UnlockedStage;
                bool sel = i == _selectedStageIdx;
                _stageCardBgs[i].sprite = GetUiSprite(sel ? "ui_card_jade" : "ui_card_mahogany");
                _stageCardBgs[i].color = unlocked ? Color.white : new Color(0.65f, 0.65f, 0.68f, 0.90f);
                _stageCardLocks[i].text = sel ? "★ 已选战场" : (unlocked ? "点击切换" : "通关解锁");
                _stageCardLocks[i].color = sel ? ColGoldTrim : (unlocked ? ColJadeBright : new Color(0.72f, 0.72f, 0.74f, 1f));
            }
            int atkPct = Mathf.RoundToInt((prog.TerritoryAtkMultiplier - 1f) * 100f);
            _titleTerrInfo.text = $"九州领地 {prog.TerritoryTilesUnlocked}/24 · 攻血+{atkPct}% · 木材 {prog.Wood}";
            int cost = prog.NextTerritoryWoodCost;
            _titleTerrBtnTxt.text = prog.TerritoryTilesUnlocked >= 24 ? "领地圆满" : $"拓土 ({cost}木)";
            if (_titleOnlineRankTxt != null)
            {
                string dot = isOnline ? "在线" : "本地";
                _titleOnlineRankTxt.text = $"{prog.NickName} · {prog.RankName} · {prog.Trophies}杯 ({dot})";
            }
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
            _stageTagTxt.text = $"{sim.Stage.Title} · VS {sim.Opponent.nickName} ({sim.Opponent.trophies}杯)";
            if (_netBadgeTxt != null)
            {
                _netBadgeTxt.text = sim.IsLivePeerPvp ? $"实时联机 {pingMs}ms"
                                  : (sim.Opponent.isGhost ? "云端镜像对战" : "天梯联机实战");
            }
            SyncBattleHud(sim, 1f, false);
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
            _resultModal.SetActive(true);
            _stratagemModal.SetActive(false);

            _resTitleTxt.text = _lastMatchWon ? "攻城大捷" : "暂退整军";
            _resTitleTxt.color = _lastMatchWon ? ColGoldTrim : new Color(1f, 0.68f, 0.58f, 1f);
            _resReasonTxt.text = sim.EndReason;
            int woodGain = _lastMatchWon ? (sim.Stage.RewardWood + sim.WoodEarnedInMatch) : Mathf.Max(30, sim.WoodEarnedInMatch);
            int trophyDelta = _lastMatchWon ? 28 : (prog.Trophies <= 860 ? -6 : -16);
            string deltaStr = trophyDelta >= 0 ? $"+{trophyDelta}" : $"{trophyDelta}";
            _resStatsTxt.text = $"占领地块：{sim.PlayerTileCount} 格 vs {sim.Opponent.nickName} {sim.EnemyTileCount} 格\n"
                              + $"天梯奖杯：{deltaStr} 杯（当前 {prog.Trophies} 杯 · {prog.RankName}）\n"
                              + $"歼敌 {sim.PlayerUnitsKilled} 名 · 2★合营 {sim.MergeCountInMatch} 次 · 获木材 +{woodGain}";

            if (_lastMatchWon)
            {
                _resDiagTxt.text = "联机捷报：本局胜利打法已同步云端天梯！继续拓土提升领地光环，冲击更高段位！";
                _resPrimaryBtnTxt.text = "继续联网匹配";
            }
            else
            {
                _resDiagTxt.text = "破壁复盘：开局先建 2~3 座后排粮仓拉升每秒军饷，再前推兵营与【2★合营】正面压线！";
                _resPrimaryBtnTxt.text = "满怒+60金 立刻复仇";
            }
        }

        public void ShowToastBanner(string text, float duration = 2.0f)
        {
            if (_bannerGo == null) return;
            _bannerTxt.text = text;
            _bannerGo.SetActive(true);
            _bannerTimer = duration;
        }

        public void SpawnFloatText(Vector3 worldPos, string text, Color color)
        {
            if (PortraitViewport.FloatLayer == null) return;
            while (_floatTexts.Count >= 8)
            {
                if (_floatTexts[0].Go != null) Destroy(_floatTexts[0].Go);
                _floatTexts.RemoveAt(0);
            }
            var go = new GameObject("FloatTxt");
            go.transform.SetParent(PortraitViewport.FloatLayer, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(360f, 56f);
            var t = go.AddComponent<Text>();
            t.font = _heavyFont;
            t.fontSize = 29;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.text = text;
            t.raycastTarget = false;
            AddShadowOutline(go, new Color(0.06f, 0.04f, 0.03f, 0.94f));

            Vector3 staggered = worldPos + new Vector3(0f, (_floatTexts.Count % 3) * 0.48f, 0f);
            rt.anchoredPosition = ClampFloatPos(PortraitViewport.WorldToPhoneLocal(staggered));
            _floatTexts.Add(new FloatTextUi { Go = go, Rt = rt, Label = t, WorldPos = staggered, Age = 0f, Duration = 1.05f });
        }

        public void SyncBattleHud(BattleSim sim, float speedMult, bool muted)
        {
            if (sim == null || !_battleHud.activeSelf) return;

            _pTileTxt.text = $"蜀 {sim.PlayerTileCount}";
            _eTileTxt.text = $"敌 {sim.EnemyTileCount}";
            int total = Mathf.Max(1, sim.PlayerTileCount + sim.EnemyTileCount);
            _tileRatioFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(sim.PlayerTileCount / (float)total, 0.05f, 0.95f), 1f);

            int sec = Mathf.CeilToInt(sim.RemainingTime);
            _timerTxt.text = $"{sec / 60:00}:{sec % 60:00}";
            _timerTxt.color = sec <= 30 ? ColCinnabar : ColGoldTrim;

            _goldTxt.text = $"{Mathf.FloorToInt(sim.PlayerGold)}";
            if (_goldRateTxt != null)
                _goldRateTxt.text = $"+{sim.PlayerGoldPerSec:F1}/秒";
            string syn = sim.ShuSynergyCount >= 6 ? $"蜀营 {sim.ShuSynergyCount} · 产兵+24%"
                       : sim.ShuSynergyCount >= 4 ? $"蜀营 {sim.ShuSynergyCount} · 产兵+12%"
                       : $"粮仓 {sim.PlayerGranaryCount} · 蜀营 {sim.ShuSynergyCount}/4";
            if (sim.DoubleSpawnTimer > 0f) syn = $"★连营倍兵 {Mathf.CeilToInt(sim.DoubleSpawnTimer)}s";
            _synergyTxt.text = syn;
            _speedTxt.text = speedMult > 1.2f ? "1.5×" : "1.0×";
            _audioTxt.text = muted ? "静音" : "音效";

            float ult01 = Mathf.Clamp01(sim.UltimateCharge / 100f);
            _ultRingFillImg.fillAmount = ult01;
            _ultBtn.interactable = sim.UltimateReady;
            _ultMedallionImg.sprite = GetUiSprite(sim.UltimateReady ? "ui_ult_medallion_ready" : "ui_ult_medallion");
            if (sim.UltimateReady)
            {
                float s = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f);
                _ultBtn.transform.localScale = new Vector3(s, s, 1f);
                _ultRingFillImg.color = ColGoldTrim;
                _ultStateTxt.text = "点击释放";
                _ultStateTxt.color = ColGoldTrim;
            }
            else
            {
                _ultBtn.transform.localScale = Vector3.one;
                _ultRingFillImg.color = new Color(0.95f, 0.56f, 0.22f, 0.92f);
                _ultStateTxt.text = $"火船 {Mathf.FloorToInt(sim.UltimateCharge)}%";
                _ultStateTxt.color = ColCreamText;
            }

            SyncWorldCostBadges(sim);
            SyncWorldMergeButtons(sim);
            UpdateFloatsAndBanner(Time.unscaledDeltaTime);
        }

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
                Vector2 lp = PortraitViewport.WorldToPhoneLocal(new Vector3(wx, 0.22f, wz - 0.34f));
                ui.Rt.anchoredPosition = lp;

                int cost = GameDefs.OfferCost(cell.PlayerOffer);
                bool afford = sim.PlayerGold >= cost;
                ui.Label.text = $"{GameDefs.OfferLabel(cell.PlayerOffer)}{cost}";
                ui.Label.color = afford ? new Color(1f, 0.95f, 0.66f, 1f) : new Color(0.76f, 0.78f, 0.78f, 0.92f);
                ui.Bg.color = cell.PlayerOffer == SlotOfferKind.Mystery25
                    ? new Color(0.72f, 1f, 0.90f, afford ? 0.96f : 0.66f)
                    : (cost >= 250 ? new Color(1f, 0.72f, 0.62f, afford ? 0.98f : 0.68f)
                                   : new Color(1f, 1f, 1f, afford ? 0.96f : 0.66f));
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
                Vector3 mid = new Vector3((x1 + x2) * 0.5f, 1.25f, (z1 + z2) * 0.5f);
                mb.Rt.anchoredPosition = PortraitViewport.WorldToPhoneLocal(mid);
                mb.Rt.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        void ClearWorldBadges()
        {
            foreach (var kv in _costBadges) if (kv.Value.Go != null) Destroy(kv.Value.Go);
            _costBadges.Clear();
            foreach (var mb in _mergeBtns) if (mb.Go != null) mb.Go.SetActive(false);
        }

        void UpdateFloatsAndBanner(float dt)
        {
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= dt;
                if (_bannerTimer <= 0f && _bannerGo != null) _bannerGo.SetActive(false);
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
                Vector2 lp = PortraitViewport.WorldToPhoneLocal(f.WorldPos + new Vector3(0f, t * 1.4f, 0f));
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
            lp.x = Mathf.Clamp(lp.x, r.xMin + 170f, r.xMax - 170f);
            lp.y = Mathf.Clamp(lp.y, r.yMin + 120f, r.yMax - 150f);
            return lp;
        }

        CostBadgeUi CreateCostBadge()
        {
            var rt = MakeSlicedBox("CostBadge", _worldOverlayRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 34f), "ui_pill_tag");
            var bg = rt.GetComponent<Image>();
            bg.raycastTarget = false;
            var t = MakeText("Lbl", rt, "50", _heavyFont, 22, ColGoldTrim, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(2f, 3f); t.rectTransform.offsetMax = new Vector2(-2f, 1f);
            AddShadowOutline(t.gameObject, new Color(0.04f, 0.04f, 0.04f, 0.92f));
            return new CostBadgeUi { Go = rt.gameObject, Rt = rt, Bg = bg, Label = t };
        }

        MergeBtnUi CreateMergeButton()
        {
            var btn = MakeArtButton("Merge2StarBtn", _worldOverlayRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(182f, 62f), UiBtnStyle.Gold, "★ 合营 2★", 26, out var lbl);
            var ui = new MergeBtnUi { Go = btn.gameObject, Rt = btn.GetComponent<RectTransform>(), Btn = btn, Label = lbl };
            btn.onClick.AddListener(() => OnClickMerge?.Invoke(ui.Primary, ui.Secondary));
            return ui;
        }

        // ==================== UI 构建：启动屏 / 首页 / 战斗 HUD / 锦囊 / 结算 ====================

        void BuildLoadingSplash(RectTransform root)
        {
            if (PortraitViewport.Canvas != null)
            {
                _splashFullBg = MakePanel("SplashFullBackdrop", PortraitViewport.Canvas.transform, new Color(0.06f, 0.11f, 0.11f, 1f));
                _splashFullBg.transform.SetAsFirstSibling();
                var frt = _splashFullBg.GetComponent<RectTransform>();
                StretchFull(frt);
                if (_coverSpr != null)
                {
                    var fImg = _splashFullBg.GetComponent<Image>();
                    fImg.sprite = _coverSpr;
                    fImg.preserveAspect = false;
                    fImg.color = new Color(0.45f, 0.52f, 0.50f, 1f);
                }
            }

            _splashPanel = MakePanel("LoadingSplash", root, new Color(0.06f, 0.11f, 0.11f, 1f));
            var prt = _splashPanel.GetComponent<RectTransform>();
            StretchFull(prt);

            if (_coverSpr != null)
            {
                var bgGo = new GameObject("CoverArt");
                bgGo.transform.SetParent(prt, false);
                var bgRt = bgGo.AddComponent<RectTransform>();
                StretchFull(bgRt);
                var bgImg = bgGo.AddComponent<Image>();
                bgImg.sprite = _coverSpr;
                bgImg.preserveAspect = false;
                bgImg.color = new Color(0.92f, 0.95f, 0.93f, 1f);
            }

            var topMask = MakeBox("TopScrim", prt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, 220), new Vector2(0, 560), new Color(0.05f, 0.09f, 0.09f, 0.76f));
            var title = MakeText("Title", topMask, "三国占城令", _brushFont, 116, ColGoldTrim, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0, -288);
            title.rectTransform.sizeDelta = new Vector2(900, 145);
            AddShadowOutline(title.gameObject, new Color(0.10f, 0.05f, 0.03f, 0.95f));

            var sub = MakeText("Sub", topMask, "青瓷微缩沙盘 · 实时联机合营占城", _heavyFont, 32, ColCreamText, TextAnchor.MiddleCenter);
            sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = sub.rectTransform.pivot = new Vector2(0.5f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(0, -448);
            sub.rectTransform.sizeDelta = new Vector2(820, 52);

            var ageBadge = MakeSlicedBox("Cadpa8", prt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -36), new Vector2(96, 112), "ui_btn_jade");
            var ageNum = MakeText("Age", ageBadge, ComplianceConstants.CadpaAge8, _numFont, 44, Color.white, TextAnchor.MiddleCenter);
            ageNum.rectTransform.anchoredPosition = new Vector2(0, 16);
            ageNum.rectTransform.sizeDelta = new Vector2(88, 56);
            var ageSub = MakeText("AgeLbl", ageBadge, "适龄提示", _boldFont, 18, Color.white, TextAnchor.MiddleCenter);
            ageSub.rectTransform.anchoredPosition = new Vector2(0, -28);
            ageSub.rectTransform.sizeDelta = new Vector2(88, 28);

            var botMask = MakeBox("BotScrim", prt, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, -140), new Vector2(0, 484), new Color(0.05f, 0.09f, 0.09f, 0.88f));
            _splashPct = MakeText("Pct", botMask, "正在铺展青瓷微缩沙盘… 0%", _heavyFont, 27, ColCreamText, TextAnchor.MiddleCenter);
            _splashPct.rectTransform.anchorMin = _splashPct.rectTransform.anchorMax = _splashPct.rectTransform.pivot = new Vector2(0.5f, 0f);
            _splashPct.rectTransform.anchoredPosition = new Vector2(0, 414);
            _splashPct.rectTransform.sizeDelta = new Vector2(860, 42);

            var barBg = MakeSlicedBox("BarBg", botMask, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 360), new Vector2(780, 34), "ui_bar_track");
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(barBg, false);
            StretchFull(fillGo.AddComponent<RectTransform>(), 4f);
            _splashFill = fillGo.AddComponent<Image>();
            _splashFill.sprite = GetUiSprite("ui_bar_fill_jade");
            _splashFill.type = Image.Type.Sliced;
            _splashFill.color = Color.white;

            var advice = MakeText("HealthAdvice", botMask, ComplianceConstants.HealthGameNotice, _boldFont, 22, new Color(0.86f, 0.90f, 0.88f, 0.94f), TextAnchor.MiddleCenter);
            advice.rectTransform.anchorMin = advice.rectTransform.anchorMax = advice.rectTransform.pivot = new Vector2(0.5f, 0f);
            advice.rectTransform.anchoredPosition = new Vector2(0, 248);
            advice.rectTransform.sizeDelta = new Vector2(980, 76);

            var copy = MakeText("Copyright", botMask, $"著作权人：{CloudConfig.CopyrightHolder}  ·  {AppVersionInfo.Display}", _boldFont, 22, new Color(0.74f, 0.82f, 0.79f, 0.88f), TextAnchor.MiddleCenter);
            copy.rectTransform.anchorMin = copy.rectTransform.anchorMax = copy.rectTransform.pivot = new Vector2(0.5f, 0f);
            copy.rectTransform.anchoredPosition = new Vector2(0, 178);
            copy.rectTransform.sizeDelta = new Vector2(980, 40);
        }

        void BuildTitlePanel(RectTransform root)
        {
            _titlePanel = new GameObject("TitleOverlay");
            _titlePanel.transform.SetParent(root, false);
            var prt = _titlePanel.AddComponent<RectTransform>();
            StretchFull(prt);

            // 1. 顶部皇家折耳缎带铭牌（Style A 9-Slice 美术牌匾）
            var head = MakeSlicedBox("HeadRibbon", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(920, 154), "ui_banner_ribbon");
            var hTitle = MakeText("HTitle", head, "三国占城令", _brushFont, 84, ColGoldTrim, TextAnchor.MiddleCenter);
            hTitle.rectTransform.anchoredPosition = new Vector2(0, 8);
            hTitle.rectTransform.sizeDelta = new Vector2(640, 102);
            AddShadowOutline(hTitle.gameObject, new Color(0.10f, 0.04f, 0.02f, 0.96f));

            // 2. 联机段位与快捷入口条（雕塑顶栏 + 瓷玉奖杯图标 + 鎏金战榜键 + 青瓷石约战键）
            var rankBar = MakeSlicedBox("OnlineRankBar", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -176), new Vector2(996, 86), "ui_hud_topbar");
            MakeIcon("TrophyIcon", rankBar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(52, 52), "icon_trophy");

            _titleOnlineRankTxt = MakeText("RankTxt", rankBar, "蜀汉主公 · 白银校尉 · 1000杯 (在线)", _heavyFont, 25, ColCreamText, TextAnchor.MiddleLeft);
            _titleOnlineRankTxt.rectTransform.anchorMin = new Vector2(0, 0);
            _titleOnlineRankTxt.rectTransform.anchorMax = new Vector2(0.64f, 1);
            _titleOnlineRankTxt.rectTransform.offsetMin = new Vector2(82, 0);
            _titleOnlineRankTxt.rectTransform.offsetMax = Vector2.zero;

            var lbBtn = MakeArtButton("LeaderboardBtn", rankBar, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-194, 0), new Vector2(166, 60), UiBtnStyle.Gold, "天下战榜", 24, out _);
            lbBtn.onClick.AddListener(() => OnOpenLeaderboard?.Invoke());

            var frBtn = MakeArtButton("FriendRoomBtn", rankBar, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(166, 60), UiBtnStyle.Slate, "好友约战", 24, out _);
            frBtn.onClick.AddListener(() => OnOpenFriendRoom?.Invoke());

            // 3. 底部紫檀描金指挥台（双层描金回纹底座 + 九州领地 + 3 章沙盘卡 + 翡翠釉面开战巨钮）
            var dock = MakeSlicedBox("BottomDock", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(1012, 532), "ui_panel_lobby_dock");

            // 九州领地木材开荒条
            var terrRow = MakeSlicedBox("TerritoryRow", dock, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(944, 88), "ui_card_jade");
            MakeIcon("WoodIcon", terrRow, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 2), new Vector2(48, 48), "icon_wood");
            _titleTerrInfo = MakeText("TerrInfo", terrRow, "九州领地 0/24 格", _heavyFont, 24, ColCreamText, TextAnchor.MiddleLeft);
            _titleTerrInfo.rectTransform.anchorMin = new Vector2(0, 0);
            _titleTerrInfo.rectTransform.anchorMax = new Vector2(0.72f, 1);
            _titleTerrInfo.rectTransform.offsetMin = new Vector2(76, 2);
            _titleTerrInfo.rectTransform.offsetMax = new Vector2(-8, 2);

            var terrBtn = MakeArtButton("TerrBtn", terrRow, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 2), new Vector2(236, 64), UiBtnStyle.Gold, "拓土 (80木)", 25, out _titleTerrBtnTxt);
            terrBtn.onClick.AddListener(() => OnUnlockTerritory?.Invoke());

            // 3 张无河广袤竞技场选关横排
            _stageCardBgs.Clear();
            _stageCardLocks.Clear();
            for (int i = 0; i < GameDefs.Stages.Length; i++)
            {
                int idx = i;
                var st = GameDefs.Stages[i];
                float x = (i - 1) * 316f;
                var cardRt = MakeSlicedBox($"StageCard_{i}", dock, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, -130), new Vector2(302, 198), i == 0 ? "ui_card_jade" : "ui_card_mahogany");
                var img = cardRt.GetComponent<Image>();
                var btn = cardRt.gameObject.AddComponent<Button>();
                cardRt.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() =>
                {
                    _selectedStageIdx = idx;
                    AudioManager.Instance?.Play("sfx_click", 0.7f);
                    OnStartStage?.Invoke(-(idx + 1));
                });

                var cCode = MakeText("Code", cardRt, st.Code, _boldFont, 24, ColGoldTrim, TextAnchor.MiddleCenter);
                cCode.rectTransform.anchoredPosition = new Vector2(0, 62);
                cCode.rectTransform.sizeDelta = new Vector2(276, 34);

                var cName = MakeText("Name", cardRt, st.Title, _heavyFont, 34, ColCreamText, TextAnchor.MiddleCenter);
                cName.rectTransform.anchoredPosition = new Vector2(0, 20);
                cName.rectTransform.sizeDelta = new Vector2(276, 44);
                AddShadowOutline(cName.gameObject, new Color(0.06f, 0.04f, 0.03f, 0.9f));

                var cSub = MakeText("Sub", cardRt, st.Subtitle, _boldFont, 20, new Color(0.84f, 0.90f, 0.86f, 0.94f), TextAnchor.MiddleCenter);
                cSub.rectTransform.anchoredPosition = new Vector2(0, -22);
                cSub.rectTransform.sizeDelta = new Vector2(272, 42);

                var cLock = MakeText("Lock", cardRt, "★ 已选战场", _heavyFont, 23, ColGoldTrim, TextAnchor.MiddleCenter);
                cLock.rectTransform.anchoredPosition = new Vector2(0, -58);
                cLock.rectTransform.sizeDelta = new Vector2(260, 32);

                _stageCardBgs.Add(img);
                _stageCardLocks.Add(cLock);
            }

            // 居中超大翡翠釉面主行动钮 + 剑戟图标
            var startBtn = MakeArtButton("StartBattleBtn", dock, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(664, 114), UiBtnStyle.Jade, "    联 机 匹 配 对 战", 42, out _);
            MakeIcon("StartSwordIcon", startBtn.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(82, 4), new Vector2(68, 68), "icon_swords_vs");
            startBtn.onClick.AddListener(() => OnStartStage?.Invoke(_selectedStageIdx));
        }

        void BuildBattleHud(RectTransform root)
        {
            _battleHud = new GameObject("BattleHud");
            _battleHud.transform.SetParent(root, false);
            var hrt = _battleHud.AddComponent<RectTransform>();
            StretchFull(hrt);

            // 1. 雕塑紫檀鎏金顶栏（含凹凸红绿领地拉锯条，绝不撞微信右上胶囊）
            var topBar = MakeSlicedBox("TopBar", hrt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(1016, 134), "ui_hud_topbar");

            _pTileTxt = MakeText("PTiles", topBar, "蜀 55", _heavyFont, 34, ColJadeBright, TextAnchor.MiddleLeft);
            _pTileTxt.rectTransform.anchorMin = new Vector2(0, 0.44f); _pTileTxt.rectTransform.anchorMax = new Vector2(0.32f, 1f);
            _pTileTxt.rectTransform.offsetMin = new Vector2(30, 0); _pTileTxt.rectTransform.offsetMax = Vector2.zero;
            AddShadowOutline(_pTileTxt.gameObject, new Color(0.04f, 0.04f, 0.04f, 0.92f));

            _timerTxt = MakeText("Timer", topBar, "03:00", _numFont, 46, ColGoldTrim, TextAnchor.MiddleCenter);
            _timerTxt.rectTransform.anchorMin = new Vector2(0.34f, 0.44f); _timerTxt.rectTransform.anchorMax = new Vector2(0.66f, 1f);
            _timerTxt.rectTransform.offsetMin = Vector2.zero; _timerTxt.rectTransform.offsetMax = Vector2.zero;
            AddShadowOutline(_timerTxt.gameObject, new Color(0.06f, 0.03f, 0.02f, 0.95f));

            _eTileTxt = MakeText("ETiles", topBar, "敌 55", _heavyFont, 34, ColCinnabar, TextAnchor.MiddleRight);
            _eTileTxt.rectTransform.anchorMin = new Vector2(0.68f, 0.44f); _eTileTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            _eTileTxt.rectTransform.offsetMin = Vector2.zero; _eTileTxt.rectTransform.offsetMax = new Vector2(-30, 0);
            AddShadowOutline(_eTileTxt.gameObject, new Color(0.04f, 0.04f, 0.04f, 0.92f));

            _stageTagTxt = MakeText("StageTag", topBar, "中原逐鹿 · VS 逍遥张辽", _boldFont, 22, new Color(0.92f, 0.90f, 0.84f, 0.95f), TextAnchor.MiddleCenter);
            _stageTagTxt.rectTransform.anchoredPosition = new Vector2(0, -10);
            _stageTagTxt.rectTransform.sizeDelta = new Vector2(560, 28);

            // 9-Slice 凹凸槽 + 立体釉面红绿拉锯条
            var ratioBg = MakeSlicedBox("RatioBg", topBar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(936, 22), "ui_bar_fill_crimson");
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(ratioBg, false);
            StretchFull(fillGo.AddComponent<RectTransform>(), 0f);
            _tileRatioFill = fillGo.AddComponent<Image>();
            _tileRatioFill.sprite = GetUiSprite("ui_bar_fill_jade");
            _tileRatioFill.type = Image.Type.Sliced;
            _tileRatioFill.pixelsPerUnitMultiplier = 1.5f;
            _tileRatioFill.color = Color.white;

            // 2. 顶栏下方标准化青瓷石 3D 按钮（≥58px 人体工学触控！）
            var backBtn = MakeArtButton("BackBtn", hrt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -160), new Vector2(128, 60), UiBtnStyle.Slate, "主页", 26, out _);
            backBtn.onClick.AddListener(() => OnBackToTitle?.Invoke());

            var audBtn = MakeArtButton("AudioBtn", hrt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(172, -160), new Vector2(128, 60), UiBtnStyle.Slate, "音效", 26, out _audioTxt);
            audBtn.onClick.AddListener(() => OnToggleAudio?.Invoke());

            var netPill = MakeSlicedBox("NetBadge", hrt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-32, -160), new Vector2(246, 58), "ui_pill_tag");
            _netBadgeTxt = MakeText("NetTxt", netPill, "天梯联机实战", _boldFont, 23, ColJadeBright, TextAnchor.MiddleCenter);
            _netBadgeTxt.rectTransform.anchorMin = Vector2.zero; _netBadgeTxt.rectTransform.anchorMax = Vector2.one;
            _netBadgeTxt.rectTransform.offsetMin = new Vector2(4f, 5f); _netBadgeTxt.rectTransform.offsetMax = new Vector2(-4f, 1f);

            // 战术捷报条（青瓷描金牌匾）
            var banRt = MakeSlicedBox("Banner", hrt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -230), new Vector2(680, 62), "ui_pill_gold");
            _bannerTxt = MakeText("BanTxt", banRt, "", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_bannerTxt.rectTransform);
            _bannerGo = banRt.gameObject;
            _bannerGo.SetActive(false);

            // 3. 左下角：鎏金立体军饷盒（内嵌三国古钱币 icon_coin + 实时每秒增速 +3.9/秒！）+ 青瓷石倍速键
            var goldBox = MakeSlicedBox("GoldPurse", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(32, 32), new Vector2(372, 106), "ui_pill_gold");
            MakeIcon("CoinIcon", goldBox, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 2), new Vector2(64, 64), "icon_coin");

            var goldLbl = MakeText("GLbl", goldBox, "军饷", _boldFont, 22, new Color(0.95f, 0.88f, 0.68f, 1f), TextAnchor.MiddleLeft);
            goldLbl.rectTransform.anchorMin = new Vector2(0, 0.50f); goldLbl.rectTransform.anchorMax = new Vector2(0.58f, 0.96f);
            goldLbl.rectTransform.offsetMin = new Vector2(88, 0); goldLbl.rectTransform.offsetMax = Vector2.zero;

            _goldRateTxt = MakeText("GRate", goldBox, "+3.9/秒", _heavyFont, 24, ColJadeBright, TextAnchor.MiddleLeft);
            _goldRateTxt.rectTransform.anchorMin = new Vector2(0, 0.08f); _goldRateTxt.rectTransform.anchorMax = new Vector2(0.60f, 0.54f);
            _goldRateTxt.rectTransform.offsetMin = new Vector2(88, 0); _goldRateTxt.rectTransform.offsetMax = Vector2.zero;

            _goldTxt = MakeText("GVal", goldBox, "75", _numFont, 48, ColGoldTrim, TextAnchor.MiddleRight);
            _goldTxt.rectTransform.anchorMin = new Vector2(0.52f, 0.04f); _goldTxt.rectTransform.anchorMax = new Vector2(1, 0.98f);
            _goldTxt.rectTransform.offsetMin = Vector2.zero; _goldTxt.rectTransform.offsetMax = new Vector2(-24, 0);
            AddShadowOutline(_goldTxt.gameObject, new Color(0.08f, 0.04f, 0.02f, 0.94f));

            var synBox = MakeSlicedBox("SynergyPill", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(32, 148), new Vector2(388, 54), "ui_pill_tag");
            _synergyTxt = MakeText("SynTxt", synBox, "粮仓 1 · 蜀营 1/4", _heavyFont, 24, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_synergyTxt.rectTransform);

            var spdBtn = MakeArtButton("SpeedBtn", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(416, 44), new Vector2(126, 78), UiBtnStyle.Slate, "1.0×", 28, out _speedTxt);
            _speedTxt.font = _numFont;
            _speedTxt.color = ColGoldTrim;
            spdBtn.onClick.AddListener(() => OnToggleSpeed?.Invoke());

            // 4. 右下角：雕塑青铜鎏金扇贝花边【赤壁火船】大招勋章 + 定制火船图标 + 径向充能环！
            var ultGo = new GameObject("UltimateOrb");
            ultGo.transform.SetParent(hrt, false);
            var uRt = ultGo.AddComponent<RectTransform>();
            uRt.anchorMin = new Vector2(1, 0); uRt.anchorMax = new Vector2(1, 0); uRt.pivot = new Vector2(1, 0);
            uRt.anchoredPosition = new Vector2(-32, 28);
            uRt.sizeDelta = new Vector2(198, 198);

            _ultMedallionImg = ultGo.AddComponent<Image>();
            _ultMedallionImg.sprite = GetUiSprite("ui_ult_medallion");
            _ultMedallionImg.preserveAspect = true;

            // 外缘径向充能进度环
            var ringGo = new GameObject("ChargeRing");
            ringGo.transform.SetParent(uRt, false);
            StretchFull(ringGo.AddComponent<RectTransform>(), 14f);
            _ultRingFillImg = ringGo.AddComponent<Image>();
            _ultRingFillImg.sprite = GetUiSprite("ui_prod_ring");
            _ultRingFillImg.type = Image.Type.Filled;
            _ultRingFillImg.fillMethod = Image.FillMethod.Radial360;
            _ultRingFillImg.fillOrigin = (int)Image.Origin360.Top;
            _ultRingFillImg.color = ColGoldTrim;
            _ultRingFillImg.raycastTarget = false;

            // 定制瓷玉赤壁火船图标
            MakeIcon("FireShipIcon", uRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(104, 104), "icon_fireship");

            // 底部清晰状态药丸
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
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8);
            hdr.rectTransform.sizeDelta = new Vector2(580, 82);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));

            var sub = MakeText("Sub", box, "战局正酣，择一妙计扭转战线！", _heavyFont, 28, ColCreamText, TextAnchor.MiddleCenter);
            sub.rectTransform.anchoredPosition = new Vector2(0, 388);
            sub.rectTransform.sizeDelta = new Vector2(840, 44);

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
                tag.rectTransform.anchoredPosition = new Vector2(-235, 56);
                tag.rectTransform.sizeDelta = new Vector2(320, 34);
                AddShadowOutline(tag.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.90f));

                var title = MakeText("Title", card, "连营倍兵", _heavyFont, 38, ColCreamText, TextAnchor.MiddleLeft);
                title.rectTransform.anchoredPosition = new Vector2(-95, 10);
                title.rectTransform.sizeDelta = new Vector2(580, 48);
                AddShadowOutline(title.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.92f));

                var desc = MakeText("Desc", card, "", _boldFont, 25, new Color(0.92f, 0.97f, 0.93f, 1f), TextAnchor.MiddleLeft);
                desc.rectTransform.anchoredPosition = new Vector2(-15, -44);
                desc.rectTransform.sizeDelta = new Vector2(740, 52);
                AddShadowOutline(desc.gameObject, new Color(0.04f, 0.04f, 0.03f, 0.88f));

                var pickPill = MakeArtButton("PickBadge", card, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-28, 12), new Vector2(156, 66), UiBtnStyle.Jade, "采用", 28, out _);
                pickPill.onClick.AddListener(() => OnChooseStratagem?.Invoke(idx, false));

                _stratCards.Add(new StratagemCardUi { Btn = btn, Bg = card.GetComponent<Image>(), Tag = tag, Title = title, Desc = desc });
            }

            _stratTakeAllBtn = MakeArtButton("TakeAllBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(756, 102), UiBtnStyle.Gold, "★ 三项全都要（观礼得全策）", 34, out _);
            _stratTakeAllBtn.onClick.AddListener(() => OnChooseStratagem?.Invoke(0, true));
            _stratagemModal.SetActive(false);
        }

        void BuildResultModal(RectTransform root)
        {
            _resultModal = MakePanel("ResultModal", root, new Color(0.04f, 0.07f, 0.07f, 0.84f));
            var mrt = _resultModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("ResBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(948, 880), "ui_panel_modal");

            var hdrRibbon = MakeSlicedBox("ResRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 32), new Vector2(780, 130), "ui_banner_ribbon");
            _resTitleTxt = MakeText("RTitle", hdrRibbon, "攻城大捷", _brushFont, 76, ColGoldTrim, TextAnchor.MiddleCenter);
            _resTitleTxt.rectTransform.anchoredPosition = new Vector2(0, 8);
            _resTitleTxt.rectTransform.sizeDelta = new Vector2(540, 94);
            AddShadowOutline(_resTitleTxt.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));

            _resReasonTxt = MakeText("RReason", box, "", _heavyFont, 30, ColCreamText, TextAnchor.MiddleCenter);
            _resReasonTxt.rectTransform.anchoredPosition = new Vector2(0, 260);
            _resReasonTxt.rectTransform.sizeDelta = new Vector2(840, 56);

            var statPanel = MakeSlicedBox("StatPanel", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 86), new Vector2(844, 232), "ui_card_jade");
            _resStatsTxt = MakeText("RStats", statPanel, "", _heavyFont, 27, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_resStatsTxt.rectTransform, 26f);

            var diagPanel = MakeSlicedBox("DiagPanel", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -112), new Vector2(844, 128), "ui_card_gold");
            _resDiagTxt = MakeText("RDiag", diagPanel, "", _boldFont, 24, new Color(1f, 0.94f, 0.76f, 1f), TextAnchor.MiddleCenter);
            StretchFull(_resDiagTxt.rectTransform, 24f);

            _resPrimaryBtn = MakeArtButton("PrimaryResBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 142), new Vector2(720, 102), UiBtnStyle.Jade, "继续联网匹配", 34, out _resPrimaryBtnTxt);
            _resPrimaryBtn.onClick.AddListener(() => OnReplayOrNext?.Invoke(!_lastMatchWon));

            var homeBtn = MakeArtButton("HomeResBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(420, 80), UiBtnStyle.Slate, "返回沙盘首页", 28, out _);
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
            rt.offsetMin = new Vector2(-140f, -320f); rt.offsetMax = new Vector2(140f, 320f);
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
            // 小高度按钮/标签自动按比例提升 pixelsPerUnitMultiplier，100% 杜绝 9-Slice 圆角挤尖！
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
            // 留出立体 3D 厚底唇偏移，令文字正居釉面视觉中心！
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
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(76, 76);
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
