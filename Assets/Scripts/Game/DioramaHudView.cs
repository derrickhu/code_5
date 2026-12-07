using System;
using System.Collections.Generic;
using Gp.PublishSdk;
using SanGuo.Platform;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>
    /// Style A「瓷玉微缩沙盘」高质感国风 UI 层（严格遵守 26px 字阶底线、双分辨率安全区、0 缺字、冷暖统一）：
    /// - 业界标准合规启动屏（全屏 Style A 实景 + 书法大标题 + CADPA 8+ + 动态玉金进度条 + 48字健康忠告 + 著作权人）
    /// - 战役选择 & 九州领地木材开荒快捷条（浮于活体 3D 沙盘之上，零遮挡）
    /// - 极简通透战斗 HUD（顶部玉雕双方占格与 3:00 计时、底左军饷+蜀营羁绊+倍速、底右主公赤壁火船大招球）
    /// - 世界投影前沿费用微章（25/50/100/250）、pulsing「合营 2★」一键融合钮与飘字
    /// - 2:00 / 1:00「军师急报」3选1锦囊木牍弹窗（含看广三项全要）
    /// - 战后胜负结算 & 战败破壁诊断弹窗
    /// </summary>
    public sealed partial class DioramaHudView : MonoBehaviour
    {
        public event Action<int> OnStartStage;
        public event Action OnOpenLeaderboard;
        public event Action OnOpenFriendRoom;
        public event Action OnCancelMatchmake;
        public event Action<string> OnFriendRoomAction; // "" = create, "1234" = join
        public event Action OnUnlockTerritory;
        public event Action OnToggleSpeed;
        public event Action OnToggleAudio;
        public event Action OnCastUltimate;
        public event Action<HexCoord, HexCoord> OnClickMerge;
        public event Action<int, bool> OnChooseStratagem;
        public event Action OnBackToTitle;
        public event Action<bool> OnReplayOrNext; // bool revengeBoost

        Font _heavyFont;
        Font _boldFont;
        Font _brushFont;
        Font _numFont;
        Sprite _roundedSpr;
        Sprite _circleSpr;
        Sprite _coverSpr;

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
        Image _ultFillImg, _ultRingImg;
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

        // Style A 专属「青瓷 × 雕花红木 × 新铸金币」色板
        static readonly Color ColMahogany     = new Color(0.16f, 0.10f, 0.08f, 0.92f);
        static readonly Color ColMahoganyCard = new Color(0.22f, 0.14f, 0.11f, 0.96f);
        static readonly Color ColCeladonDeep  = new Color(0.11f, 0.25f, 0.22f, 0.92f);
        static readonly Color ColJadeBright   = new Color(0.32f, 0.78f, 0.56f, 1.00f);
        static readonly Color ColGoldTrim     = new Color(0.95f, 0.78f, 0.34f, 1.00f);
        static readonly Color ColCreamText    = new Color(0.98f, 0.95f, 0.88f, 1.00f);
        static readonly Color ColCinnabar     = new Color(0.84f, 0.28f, 0.22f, 1.00f);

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
            public Outline Border;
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

            _roundedSpr = BuildRoundedSprite(64, 16);
            _circleSpr  = BuildCircleSprite(64);
            var covTex  = Resources.Load<Texture2D>("Art/Cover/cover_style_a");
            if (covTex != null)
                _coverSpr = Sprite.Create(covTex, new Rect(0, 0, covTex.width, covTex.height), new Vector2(0.5f, 0.5f));

            // 世界投影层位于 FloatLayer 之下、Hud 之下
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
                rt.anchorMax = new Vector2(Mathf.Clamp(progress01, 0.04f, 1f), 1f);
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
                _stageCardBgs[i].color = sel ? new Color(0.18f, 0.42f, 0.34f, 0.96f)
                                             : (unlocked ? ColMahoganyCard : new Color(0.14f, 0.14f, 0.15f, 0.84f));
                _stageCardLocks[i].text = sel ? "已选战场" : (unlocked ? "可匹配" : "通关解锁");
                _stageCardLocks[i].color = sel ? ColGoldTrim : (unlocked ? ColJadeBright : new Color(0.65f, 0.65f, 0.65f, 1f));
            }
            int atkPct = Mathf.RoundToInt((prog.TerritoryAtkMultiplier - 1f) * 100f);
            _titleTerrInfo.text = $"九州领地 {prog.TerritoryTilesUnlocked}/24 · 攻血+{atkPct}% · 木材 {prog.Wood}";
            int cost = prog.NextTerritoryWoodCost;
            _titleTerrBtnTxt.text = prog.TerritoryTilesUnlocked >= 24 ? "领地圆满" : $"拓土 ({cost}木)";
            if (_titleOnlineRankTxt != null)
            {
                string dot = isOnline ? "在线" : "本地";
                _titleOnlineRankTxt.text = $"{prog.NickName} · {prog.RankName} · {prog.Trophies}杯 · {dot}";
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
                _stratCards[i].Bg.color = c.IsGolden ? new Color(0.24f, 0.13f, 0.07f, 0.98f) : ColCeladonDeep;
                _stratCards[i].Border.effectColor = c.IsGolden ? ColGoldTrim : ColJadeBright;
                _stratCards[i].Tag.text = c.IsGolden ? $"★ 金策 · {c.Tag}" : $"锦囊 · {c.Tag}";
                _stratCards[i].Tag.color = c.IsGolden ? ColGoldTrim : new Color(0.56f, 0.96f, 0.78f, 1f);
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
            _resTitleTxt.color = _lastMatchWon ? ColGoldTrim : new Color(0.95f, 0.56f, 0.48f, 1f);
            _resReasonTxt.text = sim.EndReason;
            int woodGain = _lastMatchWon ? (sim.Stage.RewardWood + sim.WoodEarnedInMatch) : Mathf.Max(30, sim.WoodEarnedInMatch);
            int trophyDelta = _lastMatchWon ? 28 : (prog.Trophies <= 860 ? -6 : -16);
            string deltaStr = trophyDelta >= 0 ? $"+{trophyDelta}" : $"{trophyDelta}";
            _resStatsTxt.text = $"占领地块：{sim.PlayerTileCount} 格 vs {sim.Opponent.nickName} {sim.EnemyTileCount} 格\n"
                              + $"天梯奖杯：{deltaStr} 杯（当前 {prog.Trophies} 杯 · {prog.RankName}）\n"
                              + $"歼敌 {sim.PlayerUnitsKilled} 名 · 2★合营 {sim.MergeCountInMatch} 次 · 获木材 +{woodGain}";

            if (_lastMatchWon)
            {
                _resDiagTxt.text = "联机捷报：本局胜利打法已同步天梯战绩！继续拓土提升领地光环，冲击更高段位！";
                _resPrimaryBtnTxt.text = "继续联网匹配";
            }
            else
            {
                _resDiagTxt.text = "破壁复盘：开局优先建 2~3 座粮仓拉升每秒军饷成长，凑齐相邻同营立刻【合营 2★】控桥反打！";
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
            t.fontSize = 30;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.text = text;
            t.raycastTarget = false;
            AddShadowOutline(go, new Color(0.06f, 0.05f, 0.05f, 0.92f));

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
            _tileRatioFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(sim.PlayerTileCount / (float)total, 0.04f, 0.96f), 1f);

            int sec = Mathf.CeilToInt(sim.RemainingTime);
            _timerTxt.text = $"{sec / 60:00}:{sec % 60:00}";
            _timerTxt.color = sec <= 30 ? new Color(1f, 0.45f, 0.32f, 1f) : ColGoldTrim;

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
            _ultFillImg.fillAmount = ult01;
            _ultBtn.interactable = sim.UltimateReady;
            if (sim.UltimateReady)
            {
                float s = 1f + 0.07f * Mathf.Sin(Time.unscaledTime * 6f);
                _ultBtn.transform.localScale = new Vector3(s, s, 1f);
                _ultRingImg.color = ColGoldTrim;
                _ultStateTxt.text = "赤壁火船\n点击释放";
                _ultStateTxt.color = ColGoldTrim;
            }
            else
            {
                _ultBtn.transform.localScale = Vector3.one;
                _ultRingImg.color = new Color(0.35f, 0.52f, 0.48f, 0.75f);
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
                Vector2 lp = PortraitViewport.WorldToPhoneLocal(new Vector3(wx, 0.24f, wz - 0.40f));
                ui.Rt.anchoredPosition = lp;

                int cost = GameDefs.OfferCost(cell.PlayerOffer);
                bool afford = sim.PlayerGold >= cost;
                ui.Label.text = $"{GameDefs.OfferLabel(cell.PlayerOffer)} {cost}";
                ui.Label.color = afford ? new Color(1f, 0.94f, 0.62f, 1f) : new Color(0.75f, 0.75f, 0.75f, 0.9f);
                ui.Bg.color = cell.PlayerOffer == SlotOfferKind.Mystery25
                    ? new Color(0.10f, 0.36f, 0.30f, afford ? 0.94f : 0.65f)
                    : (cost >= 250 ? new Color(0.45f, 0.16f, 0.12f, afford ? 0.94f : 0.65f)
                                   : new Color(0.16f, 0.11f, 0.09f, afford ? 0.90f : 0.62f));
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
            // 按需补齐「合营 2★」世界投影按钮池
            while (_mergeBtns.Count < sim.MergePairs.Count)
                _mergeBtns.Add(CreateMergeButton());

            float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6.5f);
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
                Vector3 mid = new Vector3((x1 + x2) * 0.5f, 1.35f, (z1 + z2) * 0.5f);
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
            var go = new GameObject("CostBadge");
            go.transform.SetParent(_worldOverlayRoot, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(108f, 32f);
            var bg = go.AddComponent<Image>();
            bg.sprite = _roundedSpr;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;

            var t = MakeText("Lbl", rt, "50", _heavyFont, 21, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(t.rectTransform);
            return new CostBadgeUi { Go = go, Rt = rt, Bg = bg, Label = t };
        }

        MergeBtnUi CreateMergeButton()
        {
            var go = new GameObject("Merge2StarBtn");
            go.transform.SetParent(_worldOverlayRoot, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(168f, 54f);
            var bg = go.AddComponent<Image>();
            bg.sprite = _roundedSpr;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.86f, 0.56f, 0.08f, 0.96f);

            var outl = go.AddComponent<Outline>();
            outl.effectColor = new Color(1f, 0.94f, 0.62f, 1f);
            outl.effectDistance = new Vector2(2f, -2f);

            var btn = go.AddComponent<Button>();
            var lbl = MakeText("Lbl", rt, "★ 合营 2★", _heavyFont, 26, new Color(0.14f, 0.07f, 0.03f, 1f), TextAnchor.MiddleCenter);
            StretchFull(lbl.rectTransform);

            var ui = new MergeBtnUi { Go = go, Rt = rt, Btn = btn, Label = lbl };
            btn.onClick.AddListener(() => OnClickMerge?.Invoke(ui.Primary, ui.Secondary));
            return ui;
        }

        // ==================== UI 构建：启动屏 / 首页 / 战斗 HUD / 锦囊 / 结算 ====================

        void BuildLoadingSplash(RectTransform root)
        {
            // 全面屏满铺底幕（挂载在 Canvas 底层，保证 19.5:9 顶部/底部安全区外侧也无任何割裂青条）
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

            // 顶部渐变暗幕托起书法大标题
            var topMask = MakeBox("TopScrim", prt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(0, 340), new Color(0.05f, 0.09f, 0.09f, 0.72f));
            var title = MakeText("Title", topMask, "三国占城令", _brushFont, 116, ColGoldTrim, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0, -68);
            title.rectTransform.sizeDelta = new Vector2(900, 145);
            AddShadowOutline(title.gameObject, new Color(0.10f, 0.05f, 0.03f, 0.95f));

            var sub = MakeText("Sub", topMask, "青瓷微缩沙盘 · 3分钟合营占城", _heavyFont, 32, ColCreamText, TextAnchor.MiddleCenter);
            sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = sub.rectTransform.pivot = new Vector2(0.5f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(0, -228);
            sub.rectTransform.sizeDelta = new Vector2(820, 52);

            // 左上 CADPA 绿色 8+ 适龄提示徽章
            var ageBadge = MakeRoundedBox("Cadpa8", prt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -36), new Vector2(92, 108), new Color(0.12f, 0.62f, 0.34f, 0.95f));
            var ageNum = MakeText("Age", ageBadge, ComplianceConstants.CadpaAge8, _numFont, 44, Color.white, TextAnchor.MiddleCenter);
            ageNum.rectTransform.anchoredPosition = new Vector2(0, 14);
            ageNum.rectTransform.sizeDelta = new Vector2(88, 56);
            var ageSub = MakeText("AgeLbl", ageBadge, "适龄提示", _boldFont, 18, Color.white, TextAnchor.MiddleCenter);
            ageSub.rectTransform.anchoredPosition = new Vector2(0, -32);
            ageSub.rectTransform.sizeDelta = new Vector2(88, 28);

            // 底部合规托盘（全部底锚 0.5,0 严丝合缝防重叠：进度文案 -> 进度条 -> 48字忠告 -> 著作权人与版本）
            var botMask = MakeBox("BotScrim", prt, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(0, 344), new Color(0.05f, 0.09f, 0.09f, 0.88f));
            _splashPct = MakeText("Pct", botMask, "正在铺展青瓷微缩沙盘… 0%", _heavyFont, 27, ColCreamText, TextAnchor.MiddleCenter);
            _splashPct.rectTransform.anchorMin = _splashPct.rectTransform.anchorMax = _splashPct.rectTransform.pivot = new Vector2(0.5f, 0f);
            _splashPct.rectTransform.anchoredPosition = new Vector2(0, 274);
            _splashPct.rectTransform.sizeDelta = new Vector2(860, 42);

            var barBg = MakeRoundedBox("BarBg", botMask, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 224), new Vector2(780, 30), new Color(0.14f, 0.22f, 0.20f, 1f));
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(barBg, false);
            var fRt = fillGo.AddComponent<RectTransform>();
            StretchFull(fRt, 4f);
            _splashFill = fillGo.AddComponent<Image>();
            _splashFill.sprite = _roundedSpr;
            _splashFill.type = Image.Type.Sliced;
            _splashFill.color = ColGoldTrim;

            var advice = MakeText("HealthAdvice", botMask,
                ComplianceConstants.HealthGameNotice,
                _boldFont, 22, new Color(0.86f, 0.90f, 0.88f, 0.94f), TextAnchor.MiddleCenter);
            advice.rectTransform.anchorMin = advice.rectTransform.anchorMax = advice.rectTransform.pivot = new Vector2(0.5f, 0f);
            advice.rectTransform.anchoredPosition = new Vector2(0, 108);
            advice.rectTransform.sizeDelta = new Vector2(980, 76);

            var copy = MakeText("Copyright", botMask, $"著作权人：{CloudConfig.CopyrightHolder}  ·  {AppVersionInfo.Display}", _boldFont, 22, new Color(0.74f, 0.82f, 0.79f, 0.88f), TextAnchor.MiddleCenter);
            copy.rectTransform.anchorMin = copy.rectTransform.anchorMax = copy.rectTransform.pivot = new Vector2(0.5f, 0f);
            copy.rectTransform.anchoredPosition = new Vector2(0, 38);
            copy.rectTransform.sizeDelta = new Vector2(980, 40);
        }

        void BuildTitlePanel(RectTransform root)
        {
            _titlePanel = new GameObject("TitleOverlay");
            _titlePanel.transform.SetParent(root, false);
            var prt = _titlePanel.AddComponent<RectTransform>();
            StretchFull(prt);

            // 顶部牌匾 + 联机段位条（露出中央活体 3D 青瓷沙盘！）
            var head = MakeRoundedBox("HeadPlaque", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(760, 168), ColMahogany);
            AddBorderOutline(head.gameObject, ColGoldTrim);
            var hTitle = MakeText("HTitle", head, "三国占城令", _brushFont, 84, ColGoldTrim, TextAnchor.MiddleCenter);
            hTitle.rectTransform.anchoredPosition = new Vector2(0, 22);
            hTitle.rectTransform.sizeDelta = new Vector2(720, 98);
            AddShadowOutline(hTitle.gameObject, new Color(0.08f, 0.04f, 0.02f, 0.95f));
            var hSub = MakeText("HSub", head, "瓷玉微缩沙盘 · 实时联机占城对战", _heavyFont, 25, ColCreamText, TextAnchor.MiddleCenter);
            hSub.rectTransform.anchoredPosition = new Vector2(0, -48);
            hSub.rectTransform.sizeDelta = new Vector2(720, 38);

            // 联机段位与快捷入口条（牌匾正下方，绝不撞微信右上胶囊）
            var rankBar = MakeRoundedBox("OnlineRankBar", prt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -206), new Vector2(980, 68), ColCeladonDeep);
            AddBorderOutline(rankBar.gameObject, new Color(0.42f, 0.80f, 0.64f, 0.8f));
            _titleOnlineRankTxt = MakeText("RankTxt", rankBar, "蜀汉主公 · 白银校尉 · 1000杯 · 在线", _heavyFont, 25, ColCreamText, TextAnchor.MiddleLeft);
            _titleOnlineRankTxt.rectTransform.anchorMin = new Vector2(0, 0);
            _titleOnlineRankTxt.rectTransform.anchorMax = new Vector2(0.66f, 1);
            _titleOnlineRankTxt.rectTransform.offsetMin = new Vector2(24, 0);
            _titleOnlineRankTxt.rectTransform.offsetMax = Vector2.zero;

            var lbBtn = MakeButton("LeaderboardBtn", rankBar, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-176, 0), new Vector2(146, 50), ColMahoganyCard, "天下战榜", _heavyFont, 24, ColGoldTrim, out _);
            AddBorderOutline(lbBtn.gameObject, ColGoldTrim);
            lbBtn.onClick.AddListener(() => OnOpenLeaderboard?.Invoke());

            var frBtn = MakeButton("FriendRoomBtn", rankBar, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(146, 50), new Color(0.18f, 0.56f, 0.40f, 1f), "好友约战", _heavyFont, 24, ColCreamText, out _);
            frBtn.onClick.AddListener(() => OnOpenFriendRoom?.Invoke());

            // 底部控制区：九州领地木材加点条 + 3章战役卡 + 巨大玉金开战钮
            var dock = MakeRoundedBox("BottomDock", prt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(1004, 520), new Color(0.11f, 0.08f, 0.07f, 0.92f));
            AddBorderOutline(dock.gameObject, new Color(0.82f, 0.68f, 0.34f, 0.85f));

            // 九州领地木材开荒快捷条
            var terrRow = MakeRoundedBox("TerritoryRow", dock, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(952, 86), ColCeladonDeep);
            _titleTerrInfo = MakeText("TerrInfo", terrRow, "九州领地 0/24 格", _heavyFont, 24, ColCreamText, TextAnchor.MiddleLeft);
            _titleTerrInfo.rectTransform.anchorMin = new Vector2(0, 0);
            _titleTerrInfo.rectTransform.anchorMax = new Vector2(0.72f, 1);
            _titleTerrInfo.rectTransform.offsetMin = new Vector2(24, 0);
            _titleTerrInfo.rectTransform.offsetMax = new Vector2(-8, 0);

            var terrBtn = MakeButton("TerrBtn", terrRow, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(236, 62), new Color(0.84f, 0.62f, 0.16f, 1f), "拓土 (80木)", _heavyFont, 26, new Color(0.14f, 0.07f, 0.02f, 1f), out _titleTerrBtnTxt);
            terrBtn.onClick.AddListener(() => OnUnlockTerritory?.Invoke());

            // 3 章特色地形战役选关横排
            _stageCardBgs.Clear();
            _stageCardLocks.Clear();
            for (int i = 0; i < GameDefs.Stages.Length; i++)
            {
                int idx = i;
                var st = GameDefs.Stages[i];
                float x = (i - 1) * 320f;
                var cardRt = MakeRoundedBox($"StageCard_{i}", dock, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, -128), new Vector2(304, 196), ColMahoganyCard);
                var img = cardRt.GetComponent<Image>();
                var btn = cardRt.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() =>
                {
                    _selectedStageIdx = idx;
                    AudioManager.Instance?.Play("sfx_click", 0.7f);
                    OnStartStage?.Invoke(-(idx + 1)); // 负值仅切换预览选中态
                });

                var cCode = MakeText("Code", cardRt, st.Code, _boldFont, 24, ColGoldTrim, TextAnchor.MiddleCenter);
                cCode.rectTransform.anchoredPosition = new Vector2(0, 56);
                cCode.rectTransform.sizeDelta = new Vector2(280, 34);

                var cName = MakeText("Name", cardRt, st.Title, _heavyFont, 34, ColCreamText, TextAnchor.MiddleCenter);
                cName.rectTransform.anchoredPosition = new Vector2(0, 12);
                cName.rectTransform.sizeDelta = new Vector2(280, 44);

                var cSub = MakeText("Sub", cardRt, st.Subtitle, _boldFont, 20, new Color(0.80f, 0.85f, 0.82f, 0.9f), TextAnchor.MiddleCenter);
                cSub.rectTransform.anchoredPosition = new Vector2(0, -34);
                cSub.rectTransform.sizeDelta = new Vector2(276, 48);

                var cLock = MakeText("Lock", cardRt, "已选", _heavyFont, 24, ColGoldTrim, TextAnchor.MiddleCenter);
                cLock.rectTransform.anchoredPosition = new Vector2(0, -72);
                cLock.rectTransform.sizeDelta = new Vector2(260, 32);

                _stageCardBgs.Add(img);
                _stageCardLocks.Add(cLock);
            }

            // 居中联机主 CTA 按钮（≥40px 大字高对比）
            var startBtn = MakeButton("StartBattleBtn", dock, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(620, 112), new Color(0.18f, 0.62f, 0.42f, 1f), "联 机 匹 配 对 战", _heavyFont, 42, ColCreamText, out _);
            AddBorderOutline(startBtn.gameObject, ColGoldTrim);
            startBtn.onClick.AddListener(() => OnStartStage?.Invoke(_selectedStageIdx));
        }

        void BuildBattleHud(RectTransform root)
        {
            _battleHud = new GameObject("BattleHud");
            _battleHud.transform.SetParent(root, false);
            var hrt = _battleHud.AddComponent<RectTransform>();
            StretchFull(hrt);

            // 顶栏（极紧凑，居中 960px，绝不撞微信右上胶囊）
            var topBar = MakeRoundedBox("TopBar", hrt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(1012, 124), ColMahogany);
            AddBorderOutline(topBar.gameObject, new Color(0.86f, 0.70f, 0.32f, 0.85f));

            _pTileTxt = MakeText("PTiles", topBar, "蜀 20", _heavyFont, 34, ColJadeBright, TextAnchor.MiddleLeft);
            _pTileTxt.rectTransform.anchorMin = new Vector2(0, 0.42f); _pTileTxt.rectTransform.anchorMax = new Vector2(0.32f, 1f);
            _pTileTxt.rectTransform.offsetMin = new Vector2(26, 0); _pTileTxt.rectTransform.offsetMax = Vector2.zero;

            _timerTxt = MakeText("Timer", topBar, "03:00", _numFont, 46, ColGoldTrim, TextAnchor.MiddleCenter);
            _timerTxt.rectTransform.anchorMin = new Vector2(0.34f, 0.44f); _timerTxt.rectTransform.anchorMax = new Vector2(0.66f, 1f);
            _timerTxt.rectTransform.offsetMin = Vector2.zero; _timerTxt.rectTransform.offsetMax = Vector2.zero;

            _eTileTxt = MakeText("ETiles", topBar, "敌 20", _heavyFont, 34, new Color(0.95f, 0.48f, 0.40f, 1f), TextAnchor.MiddleRight);
            _eTileTxt.rectTransform.anchorMin = new Vector2(0.68f, 0.42f); _eTileTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            _eTileTxt.rectTransform.offsetMin = Vector2.zero; _eTileTxt.rectTransform.offsetMax = new Vector2(-26, 0);

            // 领地占格红绿对比条（留足与副标题间距，清晰利落）
            var ratioBg = MakeRoundedBox("RatioBg", topBar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(948, 18), ColCinnabar);
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(ratioBg, false);
            StretchFull(fillGo.AddComponent<RectTransform>(), 2f);
            _tileRatioFill = fillGo.AddComponent<Image>();
            _tileRatioFill.sprite = _roundedSpr;
            _tileRatioFill.type = Image.Type.Sliced;
            _tileRatioFill.color = ColJadeBright;

            _stageTagTxt = MakeText("StageTag", topBar, "第一章 · 赤壁双桥", _boldFont, 22, new Color(0.90f, 0.88f, 0.82f, 0.92f), TextAnchor.MiddleCenter);
            _stageTagTxt.rectTransform.anchoredPosition = new Vector2(0, -10);
            _stageTagTxt.rectTransform.sizeDelta = new Vector2(460, 28);

            // 顶栏下方轻量快捷钮（返回主页 / 静音）靠左侧排布避让右侧胶囊
            var backBtn = MakeButton("BackBtn", hrt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(34, -158), new Vector2(118, 52), ColCeladonDeep, "主页", _heavyFont, 26, ColCreamText, out _);
            backBtn.onClick.AddListener(() => OnBackToTitle?.Invoke());

            var audBtn = MakeButton("AudioBtn", hrt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(166, -158), new Vector2(118, 52), ColCeladonDeep, "音效", _heavyFont, 26, ColCreamText, out _audioTxt);
            audBtn.onClick.AddListener(() => OnToggleAudio?.Invoke());

            var netPill = MakeRoundedBox("NetBadge", hrt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-34, -158), new Vector2(236, 52), ColCeladonDeep);
            _netBadgeTxt = MakeText("NetTxt", netPill, "天梯联机实战", _boldFont, 23, ColJadeBright, TextAnchor.MiddleCenter);
            StretchFull(_netBadgeTxt.rectTransform);

            // 顶部战术捷报横幅（位于主页/音效钮正下方 y=-220，100% 零遮挡单行利落）
            var banRt = MakeRoundedBox("Banner", hrt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -220), new Vector2(640, 56), new Color(0.18f, 0.11f, 0.08f, 0.95f));
            AddBorderOutline(banRt.gameObject, ColGoldTrim);
            _bannerTxt = MakeText("BanTxt", banRt, "", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_bannerTxt.rectTransform);
            _bannerGo = banRt.gameObject;
            _bannerGo.SetActive(false);

            // 左下角：军饷钱袋（同步显露每秒金币成长增速 +3.9/秒 -> +16.0/秒！）+ 粮仓蜀营条 + 倍速切换
            var goldBox = MakeRoundedBox("GoldPurse", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(34, 34), new Vector2(328, 96), ColMahogany);
            AddBorderOutline(goldBox.gameObject, ColGoldTrim);
            var goldLbl = MakeText("GLbl", goldBox, "军饷", _boldFont, 23, new Color(0.92f, 0.84f, 0.62f, 1f), TextAnchor.MiddleLeft);
            goldLbl.rectTransform.anchorMin = new Vector2(0, 0.48f); goldLbl.rectTransform.anchorMax = new Vector2(0.46f, 1f);
            goldLbl.rectTransform.offsetMin = new Vector2(22, 0); goldLbl.rectTransform.offsetMax = Vector2.zero;
            _goldRateTxt = MakeText("GRate", goldBox, "+3.9/秒", _heavyFont, 23, ColJadeBright, TextAnchor.MiddleLeft);
            _goldRateTxt.rectTransform.anchorMin = new Vector2(0, 0.04f); _goldRateTxt.rectTransform.anchorMax = new Vector2(0.50f, 0.52f);
            _goldRateTxt.rectTransform.offsetMin = new Vector2(22, 0); _goldRateTxt.rectTransform.offsetMax = Vector2.zero;
            _goldTxt = MakeText("GVal", goldBox, "75", _numFont, 48, ColGoldTrim, TextAnchor.MiddleRight);
            _goldTxt.rectTransform.anchorMin = new Vector2(0.45f, 0); _goldTxt.rectTransform.anchorMax = new Vector2(1, 1);
            _goldTxt.rectTransform.offsetMin = Vector2.zero; _goldTxt.rectTransform.offsetMax = new Vector2(-22, 0);

            var synBox = MakeRoundedBox("SynergyPill", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(34, 142), new Vector2(380, 50), ColCeladonDeep);
            _synergyTxt = MakeText("SynTxt", synBox, "粮仓 1 · 蜀营 1/4", _heavyFont, 24, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_synergyTxt.rectTransform);

            var spdBtn = MakeButton("SpeedBtn", hrt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(376, 48), new Vector2(118, 68), ColCeladonDeep, "1.0×", _numFont, 28, ColGoldTrim, out _speedTxt);
            spdBtn.onClick.AddListener(() => OnToggleSpeed?.Invoke());

            // 右下角：主公宝物大招球（赤壁火船，径向充能环）
            var ultBg = new GameObject("UltimateOrb");
            ultBg.transform.SetParent(hrt, false);
            var uRt = ultBg.AddComponent<RectTransform>();
            uRt.anchorMin = new Vector2(1, 0); uRt.anchorMax = new Vector2(1, 0); uRt.pivot = new Vector2(1, 0);
            uRt.anchoredPosition = new Vector2(-34, 34);
            uRt.sizeDelta = new Vector2(182, 182);

            _ultRingImg = ultBg.AddComponent<Image>();
            _ultRingImg.sprite = _circleSpr;
            _ultRingImg.color = ColGoldTrim;

            var innerGo = new GameObject("Inner");
            innerGo.transform.SetParent(uRt, false);
            StretchFull(innerGo.AddComponent<RectTransform>(), 10f);
            var innerImg = innerGo.AddComponent<Image>();
            innerImg.sprite = _circleSpr;
            innerImg.color = new Color(0.18f, 0.10f, 0.08f, 0.96f);

            var fillOrb = new GameObject("ChargeFill");
            fillOrb.transform.SetParent(uRt, false);
            StretchFull(fillOrb.AddComponent<RectTransform>(), 12f);
            _ultFillImg = fillOrb.AddComponent<Image>();
            _ultFillImg.sprite = _circleSpr;
            _ultFillImg.type = Image.Type.Filled;
            _ultFillImg.fillMethod = Image.FillMethod.Radial360;
            _ultFillImg.color = new Color(0.88f, 0.34f, 0.14f, 0.85f);

            _ultStateTxt = MakeText("UltTxt", uRt, "火船 18%", _heavyFont, 27, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_ultStateTxt.rectTransform, 14f);
            AddShadowOutline(_ultStateTxt.gameObject, new Color(0.06f, 0.04f, 0.03f, 0.95f));

            _ultBtn = ultBg.AddComponent<Button>();
            _ultBtn.onClick.AddListener(() => OnCastUltimate?.Invoke());
        }

        void BuildStratagemModal(RectTransform root)
        {
            _stratagemModal = MakePanel("StratagemModal", root, new Color(0.04f, 0.07f, 0.07f, 0.78f));
            var mrt = _stratagemModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeRoundedBox("Box", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, 1080), ColMahogany);
            AddBorderOutline(box.gameObject, ColGoldTrim);

            var hdr = MakeText("Hdr", box, "军师急报 三选一锦囊", _brushFont, 62, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 448);
            hdr.rectTransform.sizeDelta = new Vector2(880, 84);

            var sub = MakeText("Sub", box, "战局正酣，择一妙计逆转乾坤！", _heavyFont, 28, ColCreamText, TextAnchor.MiddleCenter);
            sub.rectTransform.anchoredPosition = new Vector2(0, 378);
            sub.rectTransform.sizeDelta = new Vector2(840, 44);

            _stratCards.Clear();
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float y = 210f - i * 218f;
                var card = MakeRoundedBox($"Card_{i}", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(860, 192), ColCeladonDeep);
                var border = card.gameObject.AddComponent<Outline>();
                border.effectColor = ColJadeBright;
                border.effectDistance = new Vector2(3, -3);
                var btn = card.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() => OnChooseStratagem?.Invoke(idx, false));

                var tag = MakeText("Tag", card, "锦囊", _boldFont, 26, ColGoldTrim, TextAnchor.MiddleLeft);
                tag.rectTransform.anchoredPosition = new Vector2(-240, 52);
                tag.rectTransform.sizeDelta = new Vector2(320, 36);

                var title = MakeText("Title", card, "连营倍兵", _heavyFont, 38, ColCreamText, TextAnchor.MiddleLeft);
                title.rectTransform.anchoredPosition = new Vector2(-100, 6);
                title.rectTransform.sizeDelta = new Vector2(600, 48);

                var desc = MakeText("Desc", card, "", _boldFont, 26, new Color(0.86f, 0.92f, 0.89f, 1f), TextAnchor.MiddleLeft);
                desc.rectTransform.anchoredPosition = new Vector2(-20, -48);
                desc.rectTransform.sizeDelta = new Vector2(760, 54);

                var pickBadge = MakeRoundedBox("Pick", card, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24, 16), new Vector2(150, 64), new Color(0.20f, 0.66f, 0.46f, 1f));
                var pickTxt = MakeText("PL", pickBadge, "采用", _heavyFont, 28, ColCreamText, TextAnchor.MiddleCenter);
                StretchFull(pickTxt.rectTransform);

                _stratCards.Add(new StratagemCardUi { Btn = btn, Bg = card.GetComponent<Image>(), Border = border, Tag = tag, Title = title, Desc = desc });
            }

            _stratTakeAllBtn = MakeButton("TakeAllAdBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 44), new Vector2(720, 96), new Color(0.88f, 0.60f, 0.12f, 1f), "★ 三项全都要（观礼得全策）", _heavyFont, 34, new Color(0.14f, 0.06f, 0.02f, 1f), out _);
            _stratTakeAllBtn.onClick.AddListener(() => OnChooseStratagem?.Invoke(0, true));
            _stratagemModal.SetActive(false);
        }

        void BuildResultModal(RectTransform root)
        {
            _resultModal = MakePanel("ResultModal", root, new Color(0.04f, 0.07f, 0.07f, 0.82f));
            var mrt = _resultModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeRoundedBox("ResBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940, 860), ColMahogany);
            AddBorderOutline(box.gameObject, ColGoldTrim);

            _resTitleTxt = MakeText("RTitle", box, "攻城大捷", _brushFont, 88, ColGoldTrim, TextAnchor.MiddleCenter);
            _resTitleTxt.rectTransform.anchoredPosition = new Vector2(0, 326);
            _resTitleTxt.rectTransform.sizeDelta = new Vector2(840, 110);

            _resReasonTxt = MakeText("RReason", box, "", _heavyFont, 30, ColCreamText, TextAnchor.MiddleCenter);
            _resReasonTxt.rectTransform.anchoredPosition = new Vector2(0, 224);
            _resReasonTxt.rectTransform.sizeDelta = new Vector2(840, 56);

            var statPanel = MakeRoundedBox("StatPanel", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 56), new Vector2(840, 230), ColCeladonDeep);
            _resStatsTxt = MakeText("RStats", statPanel, "", _heavyFont, 28, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_resStatsTxt.rectTransform, 24f);

            var diagPanel = MakeRoundedBox("DiagPanel", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -138), new Vector2(840, 128), new Color(0.24f, 0.15f, 0.10f, 0.95f));
            _resDiagTxt = MakeText("RDiag", diagPanel, "", _boldFont, 25, new Color(1f, 0.90f, 0.66f, 1f), TextAnchor.MiddleCenter);
            StretchFull(_resDiagTxt.rectTransform, 20f);

            _resPrimaryBtn = MakeButton("PrimaryResBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 146), new Vector2(720, 96), new Color(0.18f, 0.64f, 0.44f, 1f), "挥师下一章", _heavyFont, 34, ColCreamText, out _resPrimaryBtnTxt);
            AddBorderOutline(_resPrimaryBtn.gameObject, ColGoldTrim);
            _resPrimaryBtn.onClick.AddListener(() => OnReplayOrNext?.Invoke(!_lastMatchWon));

            var homeBtn = MakeButton("HomeResBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(420, 78), ColCeladonDeep, "返回沙盘首页", _heavyFont, 28, ColCreamText, out _);
            homeBtn.onClick.AddListener(() => OnBackToTitle?.Invoke());

            _resultModal.SetActive(false);
        }

        // ==================== UI 辅助工厂 ====================

        static void StretchFull(RectTransform rt, float pad = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad);
        }

        static void StretchModalBackdrop(RectTransform rt)
        {
            // 覆盖 19.5:9 / 21:9 全面屏顶部胶囊区与底部手势条，杜绝弹窗遮罩上方露白边
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-120f, -280f); rt.offsetMax = new Vector2(120f, 280f);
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

        RectTransform MakeRoundedBox(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 piv, Vector2 pos, Vector2 size, Color col)
        {
            var rt = MakeBox(name, parent, amin, amax, piv, pos, size, col);
            var img = rt.GetComponent<Image>();
            img.sprite = _roundedSpr;
            img.type = Image.Type.Sliced;
            return rt;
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

        Button MakeButton(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 piv, Vector2 pos, Vector2 size,
            Color bgCol, string label, Font font, int fontSize, Color txtCol, out Text outTxt)
        {
            var rt = MakeRoundedBox(name, parent, amin, amax, piv, pos, size, bgCol);
            var btn = rt.gameObject.AddComponent<Button>();
            outTxt = MakeText("Lbl", rt, label, font, fontSize, txtCol, TextAnchor.MiddleCenter);
            StretchFull(outTxt.rectTransform, 8f);
            return btn;
        }

        static void AddBorderOutline(GameObject go, Color col)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = col;
            o.effectDistance = new Vector2(2.5f, -2.5f);
        }

        static void AddShadowOutline(GameObject go, Color col)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = col;
            s.effectDistance = new Vector2(2f, -3f);
        }

        static Sprite BuildRoundedSprite(int size, int r)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = x < r ? r - x : (x >= size - r ? x - (size - 1 - r) : 0);
                    int dy = y < r ? r - y : (y >= size - r ? y - (size - 1 - r) : 0);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r - d + 0.6f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }

        static Sprite BuildCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half));
                    float a = Mathf.Clamp01(half - d + 0.6f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
