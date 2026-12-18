using System;
using System.Collections.Generic;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》v1.0.0 九州名城 6 章 60 关战役选关 + Boss 克制情报 + 演武令扫荡
    /// + 24 档奖杯之路 + 战败 Top-2 破壁诊断弹窗 + 15m 渐进式 FTUE 引导气泡与解锁仪式横幅。
    /// </summary>
    public sealed partial class DioramaHudView
    {
        public event Action<int> OnStartCampaignStage;     // stageNum 1..60+
        public event Action<int> OnSweepCampaignStage;     // stageNum 1..60
        public event Action<int> OnApplyBossCounterDeck;   // stageNum 1..60+
        public event Action<int> OnClaimTrophyMilestone;   // milestoneIdx 0..23
        public event Action<FeatureId, int> OnRescueJump;  // (targetFeature, entityId)
        public event Action OnRescueRevengeAd;

        // ==================== 1. 九州名城 6 章 60 关战役弹窗 ====================
        GameObject _campaignModal;
        readonly Button[] _campChapterBtns = new Button[6];
        readonly Image[] _campChapterBgs = new Image[6];
        readonly List<StageNodeUi> _campStageNodes = new List<StageNodeUi>();
        Text _campIntelTitleTxt, _campIntelPowerTxt, _campIntelLandmarkTxt, _campIntelBossTxt, _campIntelRewardTxt;
        Image _campBossPortImg;
        Button _campCounterBtn, _campSweepBtn, _campBattleBtn, _campEndlessBtn;
        Text _campSweepBtnTxt, _campEndlessBtnTxt;
        int _campChapterIdx;
        int _campSelectedStage = 1;
        GameSession _campLastSession;

        sealed class StageNodeUi
        {
            public Image Bg;
            public Text NumTxt, TagTxt;
            public Button Btn;
        }

        // ==================== 2. 24 档奖杯之路弹窗 ====================
        GameObject _trophyRoadModal;
        Text _trHeaderTxt;
        readonly List<QuestRowUi> _trRows = new List<QuestRowUi>();

        // ==================== 3. 战败 Top-2 破壁诊断弹窗 ====================
        GameObject _defeatRescueModal;
        Text _drScoreTxt, _drBossHintTxt;
        readonly RescueCardUi[] _drCards = new RescueCardUi[2];
        readonly DefeatRescueSuggestion[] _drActiveSuggestions = new DefeatRescueSuggestion[2];

        sealed class RescueCardUi
        {
            public GameObject Root;
            public Text TitleTxt, SubTxt, GainTxt, BtnTxt;
            public Button Btn;
        }

        // ==================== 4. 15m FTUE 非阻塞引导与功能解锁横幅 ====================
        GameObject _ftueGuideChip;
        Text _ftueGuideTxt;
        GameObject _unlockBannerGo;
        Text _unlockBannerTxt;
        float _unlockBannerTimer;

        void BuildV10CampaignAndRescueModals(RectTransform root, RectTransform floatLayer)
        {
            BuildCampaignV10Modal(root);
            BuildTrophyRoadModal(root);
            BuildDefeatRescueModal(root);
            BuildFtueAndUnlockBanners(root, floatLayer);
        }

        public void HideV10CampaignAndRescueModals()
        {
            if (_campaignModal != null) _campaignModal.SetActive(false);
            if (_trophyRoadModal != null) _trophyRoadModal.SetActive(false);
            if (_defeatRescueModal != null) _defeatRescueModal.SetActive(false);
        }

        public void HideAllV10Modals()
        {
            HideV10ShopModals();
            HideV10DeckModals();
            HideV10TerritoryAndQuestModals();
            HideV10CampaignAndRescueModals();
        }

        public void ShowCampaignV10Modal(GameSession session, int focusStage = -1)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllV10Modals();
            _campLastSession = session;
            int target = focusStage > 0 ? focusStage : Mathf.Clamp(session.Progress.HighestCampaignStage + 1, 1, 60);
            _campSelectedStage = Mathf.Clamp(target, 1, 60);
            _campChapterIdx = Mathf.Clamp((_campSelectedStage - 1) / 10, 0, 5);
            if (_campaignModal != null) _campaignModal.SetActive(true);
            RefreshCampaignV10Modal(session);
        }

        public void RefreshCampaignV10Modal(GameSession session)
        {
            if (session == null || _campaignModal == null) return;
            _campLastSession = session;
            var p = session.Progress;
            p.EnsureV10Integrity(session.NowUtcSec);

            for (int c = 0; c < 6; c++)
            {
                if (_campChapterBgs[c] != null)
                    _campChapterBgs[c].sprite = GetUiSprite(c == _campChapterIdx ? "ui_btn_gold" : "ui_btn_slate");
                var t = _campChapterBtns[c] != null ? _campChapterBtns[c].GetComponentInChildren<Text>() : null;
                if (t != null)
                {
                    t.color = c == _campChapterIdx ? ColDarkInk : ColCreamText;
                    foreach (var eff in t.GetComponents<Shadow>()) eff.enabled = c != _campChapterIdx;
                }
            }

            int baseStage = _campChapterIdx * 10 + 1;
            int highest = p.HighestCampaignStage;
            for (int i = 0; i < _campStageNodes.Count && i < 10; i++)
            {
                int sNum = baseStage + i;
                var st = MasterCatalog.GetCampaignStage(sNum);
                var ui = _campStageNodes[i];
                bool cleared = sNum <= highest;
                bool playable = sNum <= highest + 1;
                bool selected = sNum == _campSelectedStage;

                ui.Bg.sprite = GetUiSprite(selected ? "ui_card_gold"
                    : st.IsBossStage ? (playable ? "ui_card_crimson" : "ui_card_mahogany")
                    : cleared ? "ui_card_jade" : "ui_card_mahogany");
                ui.Bg.color = playable ? Color.white : new Color(0.84f, 0.88f, 0.90f, 1f);
                ui.NumTxt.text = $"第{sNum}关";
                string shortBoss = st.BossName ?? "";
                int bd = shortBoss.IndexOf('·');
                if (bd > 0) shortBoss = shortBoss.Substring(0, bd).Trim();
                ui.TagTxt.text = st.IsBossStage ? $"★{shortBoss}" : (cleared ? "✓已破" : (playable ? "可出征" : "未开启"));
                ui.TagTxt.color = st.IsBossStage ? ColGoldTrim : (cleared ? ColJadeBright : (playable ? ColCreamText : new Color(0.78f, 0.84f, 0.84f, 0.95f)));
                ui.Btn.interactable = playable;
            }

            var sel = MasterCatalog.GetCampaignStage(_campSelectedStage);
            int curPow = session.CurrentPower;
            bool powerOk = curPow >= sel.RecommendedPower;
            if (_campIntelTitleTxt != null)
                _campIntelTitleTxt.text = $"{sel.Title}  ·  {sel.Subtitle}";
            if (_campIntelPowerTxt != null)
                _campIntelPowerTxt.text = $"推荐战力：{sel.RecommendedPower:N0}   |   我方当前：{(powerOk ? "<color=#228B4E>" : "<color=#C43426>")}{curPow:N0}</color>   |   演武令：{p.ArenaTickets}";
            if (_campIntelLandmarkTxt != null)
            {
                string[] terrainTags = { "中原阔野·85格", "长坂双潭·两翼包抄", "赤壁双桥·3D石桥争渡", "官渡咽喉·单桥锁江", "虎牢斜峡·双湖险隘", "五丈八卦·四象星阵" };
                string tTag = terrainTags[Math.Max(0, sel.ChapterIndex) % terrainTags.Length];
                _campIntelLandmarkTxt.text = $"地形【{tTag}】 · 据点：{LandmarkDisplayDesc(sel.Landmark)}";
            }
            if (_campBossPortImg != null)
            {
                string bossArt = sel.ChapterIndex == 0 ? "Art/Units/unit_wei_soldier"
                               : sel.ChapterIndex == 1 ? "Art/Units/unit_wei_cavalry"
                               : sel.ChapterIndex == 2 ? "Art/Units/unit_wei_dianwei"
                               : sel.ChapterIndex == 3 ? "Art/Units/unit_qun_xiliang"
                               : sel.ChapterIndex == 4 ? "Art/Units/unit_qun_lvbu"
                               : "Art/Units/unit_wei_simayi";
                _campBossPortImg.sprite = GetArtSprite(bossArt);
            }
            if (_campIntelBossTxt != null)
                _campIntelBossTxt.text = sel.IsBossStage
                    ? $"⚠ 城主 Boss【{sel.BossName}】：{sel.BossHint}（推荐：{MasterCatalog.CampName(sel.RecommendedCamp)} + {MasterCatalog.GetArtifact(sel.RecommendedArtifact).Name}）"
                    : $"战局情报：{sel.Subtitle} · 推荐阵营【{MasterCatalog.CampName(sel.RecommendedCamp)}】";

            bool isFirst = _campSelectedStage > highest;
            var rew = EconomyService.ComputeStageRewards(_campSelectedStage, isFirst, false, session.LiveOps?.tuning);
            if (_campIntelRewardTxt != null)
                _campIntelRewardTxt.text = $"{(isFirst ? "首通大奖" : "通关收益")}：铜钱 +{rew.Coins} · 木材 +{rew.Wood} · 残卷 +{rew.Scrolls}" + (rew.Jade > 0 ? $" · 玉璧 +{rew.Jade}" : "");

            bool canSweep = _campSelectedStage <= highest && p.ArenaTickets > 0;
            if (_campSweepBtn != null) _campSweepBtn.interactable = canSweep;
            if (_campSweepBtnTxt != null)
                _campSweepBtnTxt.text = _campSelectedStage <= highest ? $"扫荡 (耗1令)" : "首通后可扫荡";

            if (_campEndlessBtn != null)
            {
                bool endlessOpen = p.HighestCampaignStage >= 20;
                _campEndlessBtn.gameObject.SetActive(endlessOpen);
                var affix = EconomyService.GetWeeklyEndlessAffix(session.TodayDayKey);
                if (_campEndlessBtnTxt != null)
                    _campEndlessBtnTxt.text = $"★ 无尽词条周赛【{affix.Name}】 · 第 {Math.Max(61, p.EndlessFloor + 1)} 层 · 积分 {p.WeeklyEndlessScore}";
            }
        }

        public void ShowTrophyRoadModal(GameSession session)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllV10Modals();
            if (_trophyRoadModal != null) _trophyRoadModal.SetActive(true);
            RefreshTrophyRoadModal(session);
        }

        public void RefreshTrophyRoadModal(GameSession session)
        {
            if (session == null || _trophyRoadModal == null) return;
            var p = session.Progress;
            if (_trHeaderTxt != null)
                _trHeaderTxt.text = $"当前段位：【{MasterCatalog.RankNameForV10(p.Trophies)}】  ·  {p.Trophies} 奖杯（24 档丰厚里程碑！）";

            for (int i = 0; i < _trRows.Count && i < MasterCatalog.TrophyMilestones.Length; i++)
            {
                var m = MasterCatalog.TrophyMilestones[i];
                var ui = _trRows[i];
                bool claimed = (p.TrophyClaimedMask & (1 << i)) != 0;
                bool ready = !claimed && p.Trophies >= m.RequiredTrophies;
                string cardRew = m.UnlockCardId >= 0 ? $" · 送【{MasterCatalog.GetCard(m.UnlockCardId).Name}】×{m.UnlockCardFrags}" : "";
                ui.TitleTxt.text = $"[{m.RequiredTrophies}杯] {m.Title}";
                ui.SubTxt.text = $"铜钱+{m.Coins} · 木材+{m.Wood} · 玉璧+{m.Jade} · 残卷+{m.Scrolls}{cardRew}";
                ui.ProgTxt.text = p.Trophies >= m.RequiredTrophies ? "已达成" : $"差{m.RequiredTrophies - p.Trophies}杯";
                ui.BtnTxt.text = claimed ? "已领取" : (ready ? "领 取" : "未解锁");
                ui.ActionBtnBg.sprite = GetUiSprite(claimed ? "ui_btn_slate" : (ready ? "ui_btn_gold" : "ui_btn_slate"));
                ui.BtnTxt.color = (!claimed && ready) ? ColDarkInk : ColCreamText;
                ui.ActionBtn.interactable = ready;
            }
        }

        public void ShowDefeatRescueModal(BattleSim sim, GameSession session, List<DefeatRescueSuggestion> suggestions)
        {
            if (_defeatRescueModal == null) return;
            _resultModal.SetActive(false);
            _stratagemModal.SetActive(false);
            _defeatRescueModal.SetActive(true);
            _defeatRescueModal.transform.SetAsLastSibling();

            if (_drScoreTxt != null && sim != null)
                _drScoreTxt.text = $"惜败比分：我方 {sim.PlayerTileCount} 格  vs  {sim.Opponent.nickName} {sim.EnemyTileCount} 格  ·  已发放败战补给军饷！";
            if (_drBossHintTxt != null)
            {
                string hint = sim != null && sim.CampaignStage != null
                    ? $"军师诊断：{sim.CampaignStage.BossHint}"
                    : "军师诊断：优先双粮仓滚军饷，凑相邻同营【合营 2★】稳守中路！";
                _drBossHintTxt.text = hint;
            }

            for (int i = 0; i < 2; i++)
            {
                bool has = suggestions != null && i < suggestions.Count;
                _drCards[i].Root.SetActive(has);
                _drActiveSuggestions[i] = has ? suggestions[i] : null;
                if (!has) continue;
                var s = suggestions[i];
                _drCards[i].TitleTxt.text = s.Title;
                _drCards[i].SubTxt.text = s.SubDesc;
                _drCards[i].GainTxt.text = $"预计 +{s.EstimatedPowerGain} 战力";
                _drCards[i].BtnTxt.text = s.ActionLabel;
            }
        }

        public void RefreshFtueGuideChip(GameSession session)
        {
            if (_ftueGuideChip == null || session == null) return;
            var p = session.Progress;
            string hint = null;
            // 仅在真正新手前 3 关内温和提示下一步，绝不在中后期主大厅常驻长段文字条！
            if (p.HighestCampaignStage < 1)
                hint = "点击下方【出征 第1关】，3 分钟爽快开局！";
            else if (p.HighestCampaignStage < 3 && p.TotalCardsUpgraded < 1 && session.IsFeatureUnlocked(FeatureId.Deck))
                hint = "【牌库】已解锁：升级名将立涨战力！";
            else if (p.HighestCampaignStage < 2)
                hint = "再破第 2 关即可解锁 60 格【九州领地】！";
            else if (p.HighestCampaignStage < 3 && p.TerritoryTilesUnlocked < 1 && session.IsFeatureUnlocked(FeatureId.Territory))
                hint = "【九州】已解锁：点亮首格永久加攻血！";

            _ftueGuideChip.SetActive(!string.IsNullOrEmpty(hint));
            if (_ftueGuideTxt != null && !string.IsNullOrEmpty(hint)) _ftueGuideTxt.text = hint;
        }

        public void ShowFeatureUnlockCeremony(FeatureId feature)
        {
            if (_unlockBannerGo == null) return;
            var fd = FeatureRegistry.Get(feature);
            _unlockBannerTxt.text = $"★ 功勋卓著 · 已解锁新殿堂【{fd.Name}】！★";
            _unlockBannerGo.SetActive(true);
            _unlockBannerGo.transform.SetAsLastSibling();
            _unlockBannerTimer = 2.8f;
        }

        public static string LandmarkDisplayDesc(LandmarkKind lm)
        {
            switch (lm)
            {
                case LandmarkKind.WarDrum:       return "擂鼓台（占领中格全军攻速 +15%）";
                case LandmarkKind.EastWindAltar: return "东风祭坛（每14秒烈焰灼烧敌前排）";
                case LandmarkKind.WuchaoGranary: return "乌巢粮仓（占领持续 +4 军饷/秒）";
                case LandmarkKind.HulaoBeacon:   return "虎牢烽火（占领全军移速+22% · 破城强化）";
                case LandmarkKind.SevenStarLamp: return "七星灯台（占领主公宝物充能 +40%）";
                default:                         return "莲池平川（正面交锋 · 抢先合营2★控桥）";
            }
        }

        // ==================== 构建 UI ====================

        void BuildCampaignV10Modal(RectTransform root)
        {
            _campaignModal = MakePanel("V10CampaignModal", root, new Color(0.03f, 0.06f, 0.06f, 0.88f));
            StretchModalBackdrop(_campaignModal.GetComponent<RectTransform>());

            var box = MakeSlicedBox("CampBox", _campaignModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(996, 1520), "ui_panel_modal");

            var ribbon = MakeSlicedBox("CampRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, 34), new Vector2(800, 124), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "九州名城  六十关战役", _brushFont, 56, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(640, 80);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseCampX", box, new Vector2(-18, -18), () => _campaignModal.SetActive(false));

            // 6 章页签（2行×3列，字大易点零拥挤）
            string[] chNames = { "一·中原逐鹿", "二·长坂双丘", "三·赤壁东风", "四·官渡粮道", "五·虎牢雄关", "六·五丈星原" };
            for (int c = 0; c < 6; c++)
            {
                int ci = c;
                int row = c / 3;
                int col = c % 3;
                float x = (col - 1) * 302f;
                float y = -104f - row * 68f;
                var cb = MakeArtButton($"ChTab_{c}", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(x, y), new Vector2(288, 58), c == 0 ? UiBtnStyle.Gold : UiBtnStyle.Slate, chNames[c], 22, out _);
                _campChapterBtns[c] = cb;
                _campChapterBgs[c] = cb.GetComponent<Image>();
                cb.onClick.AddListener(() =>
                {
                    _campChapterIdx = ci;
                    _campSelectedStage = ci * 10 + 1;
                    if (_campLastSession != null) RefreshCampaignV10Modal(_campLastSession);
                });
            }

            // 10 关节点网格（2行×5列）
            var gridZone = MakeSlicedBox("StageGridZone", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -250), new Vector2(912, 430), "ui_panel_parchment_inner");

            _campStageNodes.Clear();
            for (int i = 0; i < 10; i++)
            {
                int slotIdx = i;
                int r = i / 5;
                int c = i % 5;
                float x = (c - 2) * 174f;
                float y = -34f - r * 190f;
                var node = MakeSlicedBox($"StNode_{i}", gridZone, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(x, y), new Vector2(162, 170), "ui_card_jade");
                var btn = node.gameObject.AddComponent<Button>();
                ApplyCrispButtonColors(btn);
                node.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() =>
                {
                    _campSelectedStage = _campChapterIdx * 10 + slotIdx + 1;
                    if (_campLastSession != null) RefreshCampaignV10Modal(_campLastSession);
                });

                var nt = MakeText("N", node, $"第{i + 1}关", _heavyFont, 25, ColCreamText, TextAnchor.MiddleCenter);
                nt.rectTransform.anchoredPosition = new Vector2(0, 24); nt.rectTransform.sizeDelta = new Vector2(150, 38);
                AddShadowOutline(nt.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.94f));

                var tt = MakeText("T", node, "可出征", _heavyFont, 20, ColGoldTrim, TextAnchor.MiddleCenter);
                tt.rectTransform.anchoredPosition = new Vector2(0, -22); tt.rectTransform.sizeDelta = new Vector2(150, 40);
                AddShadowOutline(tt.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.90f));

                _campStageNodes.Add(new StageNodeUi { Bg = node.GetComponent<Image>(), NumTxt = nt, TagTxt = tt, Btn = btn });
            }

            // 选中关军情情报卡 + Boss 克制提示 + 三大行动按钮
            var intelBox = MakeSlicedBox("StageIntelBox", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 128), new Vector2(912, 680), "ui_panel_parchment_inner");

            _campIntelTitleTxt = MakeText("ITitle", intelBox, "第 1 关 · 桃园初试", _heavyFont, 32, ColDarkInk, TextAnchor.MiddleCenter);
            _campIntelTitleTxt.rectTransform.anchorMin = new Vector2(0, 1); _campIntelTitleTxt.rectTransform.anchorMax = new Vector2(1, 1); _campIntelTitleTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _campIntelTitleTxt.rectTransform.anchoredPosition = new Vector2(0, -22); _campIntelTitleTxt.rectTransform.sizeDelta = new Vector2(-40, 44);

            _campIntelPowerTxt = MakeText("IPow", intelBox, "", _heavyFont, 23, ColDarkInk, TextAnchor.MiddleCenter);
            _campIntelPowerTxt.rectTransform.anchorMin = new Vector2(0, 1); _campIntelPowerTxt.rectTransform.anchorMax = new Vector2(1, 1); _campIntelPowerTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _campIntelPowerTxt.rectTransform.anchoredPosition = new Vector2(0, -76); _campIntelPowerTxt.rectTransform.sizeDelta = new Vector2(-40, 34);

            var lmCard = MakeSlicedBox("LmCard", intelBox, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -124), new Vector2(852, 82), "ui_card_stat_ivory");
            _campIntelLandmarkTxt = MakeText("LmT", lmCard, "", _heavyFont, 22, new Color(0.10f, 0.36f, 0.28f, 1f), TextAnchor.MiddleCenter);
            StretchFull(_campIntelLandmarkTxt.rectTransform, 14f);

            var bossCard = MakeSlicedBox("BossCard", intelBox, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -220), new Vector2(852, 138), "ui_card_stat_ivory");
            var bossFrame = MakeSlicedBox("BossPortFrame", bossCard, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(14, 0), new Vector2(114, 114), "ui_card_crimson");
            var bpGo = new GameObject("BossPort");
            bpGo.transform.SetParent(bossFrame, false);
            StretchFull(bpGo.AddComponent<RectTransform>(), 8f);
            _campBossPortImg = bpGo.AddComponent<Image>();
            _campBossPortImg.preserveAspect = true;
            _campBossPortImg.raycastTarget = false;
            _campIntelBossTxt = MakeText("BossT", bossCard, "", _boldFont, 21, new Color(0.54f, 0.16f, 0.10f, 1f), TextAnchor.MiddleLeft);
            _campIntelBossTxt.rectTransform.anchorMin = Vector2.zero; _campIntelBossTxt.rectTransform.anchorMax = Vector2.one;
            _campIntelBossTxt.rectTransform.offsetMin = new Vector2(144, 10); _campIntelBossTxt.rectTransform.offsetMax = new Vector2(-16, -10);

            _campIntelRewardTxt = MakeText("IRew", intelBox, "", _heavyFont, 23, new Color(0.14f, 0.34f, 0.22f, 1f), TextAnchor.MiddleCenter);
            _campIntelRewardTxt.rectTransform.anchorMin = new Vector2(0, 1); _campIntelRewardTxt.rectTransform.anchorMax = new Vector2(1, 1); _campIntelRewardTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _campIntelRewardTxt.rectTransform.anchoredPosition = new Vector2(0, -372); _campIntelRewardTxt.rectTransform.sizeDelta = new Vector2(-40, 40);

            _campCounterBtn = MakeArtButton("CampCounterBtn", intelBox, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(-216, 134), new Vector2(400, 82), UiBtnStyle.Gold, "一键克制换阵", 26, out _);
            _campCounterBtn.onClick.AddListener(() => OnApplyBossCounterDeck?.Invoke(_campSelectedStage));

            _campSweepBtn = MakeArtButton("CampSweepBtn", intelBox, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(216, 134), new Vector2(400, 82), UiBtnStyle.Slate, "扫荡 (耗1令)", 26, out _campSweepBtnTxt);
            _campSweepBtn.onClick.AddListener(() => OnSweepCampaignStage?.Invoke(_campSelectedStage));

            _campBattleBtn = MakeArtButton("CampBattleBtn", intelBox, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 26), new Vector2(832, 94), UiBtnStyle.Jade, "★ 立即出征本关 ★", 34, out _);
            _campBattleBtn.onClick.AddListener(() =>
            {
                _campaignModal.SetActive(false);
                OnStartCampaignStage?.Invoke(_campSelectedStage);
            });

            _campEndlessBtn = MakeArtButton("EndlessBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 28), new Vector2(832, 82), UiBtnStyle.Crimson, "★ 无尽群雄争霸 · 第 61 层", 28, out _campEndlessBtnTxt);
            _campEndlessBtn.onClick.AddListener(() =>
            {
                int floor = _campLastSession != null ? Math.Max(61, _campLastSession.Progress.EndlessFloor + 1) : 61;
                _campaignModal.SetActive(false);
                OnStartCampaignStage?.Invoke(floor);
            });
            _campEndlessBtn.gameObject.SetActive(false);

            _campaignModal.SetActive(false);
        }

        void BuildTrophyRoadModal(RectTransform root)
        {
            _trophyRoadModal = MakePanel("V10TrophyRoadModal", root, new Color(0.03f, 0.06f, 0.06f, 0.88f));
            StretchModalBackdrop(_trophyRoadModal.GetComponent<RectTransform>());

            var box = MakeSlicedBox("TRBox", _trophyRoadModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(986, 1500), "ui_panel_modal");

            var ribbon = MakeSlicedBox("TRRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, 34), new Vector2(780, 124), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "演武奖杯之路", _brushFont, 58, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(580, 80);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseTRX", box, new Vector2(-18, -18), () => _trophyRoadModal.SetActive(false));

            _trHeaderTxt = MakeText("TRHdr", box, "", _heavyFont, 25, ColGoldTrim, TextAnchor.MiddleCenter);
            _trHeaderTxt.rectTransform.anchorMin = new Vector2(0, 1); _trHeaderTxt.rectTransform.anchorMax = new Vector2(1, 1); _trHeaderTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _trHeaderTxt.rectTransform.anchoredPosition = new Vector2(0, -108); _trHeaderTxt.rectTransform.sizeDelta = new Vector2(-48, 38);

            var content = CreateVerticalScrollList(box, "TrophyRoadScroll", 30, 160);
            _trRows.Clear();
            for (int i = 0; i < MasterCatalog.TrophyMilestones.Length; i++)
            {
                int mIdx = i;
                _trRows.Add(BuildQuestRowItem(content, $"TR_{i}", () => OnClaimTrophyMilestone?.Invoke(mIdx)));
            }

            _trophyRoadModal.SetActive(false);
        }

        void BuildDefeatRescueModal(RectTransform root)
        {
            _defeatRescueModal = MakePanel("V10DefeatRescueModal", root, new Color(0.03f, 0.05f, 0.06f, 0.90f));
            StretchModalBackdrop(_defeatRescueModal.GetComponent<RectTransform>());

            var box = MakeSlicedBox("DRBox", _defeatRescueModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(952, 1140), "ui_panel_modal");

            var ribbon = MakeSlicedBox("DRRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, 34), new Vector2(780, 124), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "暂退整军  破壁良策", _brushFont, 56, new Color(1f, 0.72f, 0.56f, 1f), TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(620, 80);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.02f, 0.02f, 0.96f));

            _drScoreTxt = MakeText("DRScore", box, "", _heavyFont, 24, ColCreamText, TextAnchor.MiddleCenter);
            _drScoreTxt.rectTransform.anchorMin = new Vector2(0, 1); _drScoreTxt.rectTransform.anchorMax = new Vector2(1, 1); _drScoreTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _drScoreTxt.rectTransform.anchoredPosition = new Vector2(0, -112); _drScoreTxt.rectTransform.sizeDelta = new Vector2(-56, 40);

            var hintCard = MakeSlicedBox("DRHintCard", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -166), new Vector2(860, 118), "ui_panel_parchment_inner");
            _drBossHintTxt = MakeText("DRHint", hintCard, "", _boldFont, 23, new Color(0.50f, 0.16f, 0.10f, 1f), TextAnchor.MiddleCenter);
            StretchFull(_drBossHintTxt.rectTransform, 18f);

            var top2Lbl = MakeText("Top2Lbl", box, "★ 军师为您挑出当前性价比最高 2 条提战捷径：", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleLeft);
            top2Lbl.rectTransform.anchorMin = top2Lbl.rectTransform.anchorMax = top2Lbl.rectTransform.pivot = new Vector2(0, 1);
            top2Lbl.rectTransform.anchoredPosition = new Vector2(48, -304); top2Lbl.rectTransform.sizeDelta = new Vector2(840, 38);

            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                var card = MakeSlicedBox($"RescueCard_{i}", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(0, -356f - i * 196f), new Vector2(860, 178), "ui_card_jade");
                var tt = MakeText("T", card, "", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleLeft);
                tt.rectTransform.anchorMin = new Vector2(0, 0.62f); tt.rectTransform.anchorMax = new Vector2(0.73f, 0.92f);
                tt.rectTransform.offsetMin = new Vector2(26, 0); tt.rectTransform.offsetMax = Vector2.zero;
                AddShadowOutline(tt.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.94f));

                var st = MakeText("S", card, "", _boldFont, 20, ColCreamText, TextAnchor.MiddleLeft);
                st.rectTransform.anchorMin = new Vector2(0, 0.36f); st.rectTransform.anchorMax = new Vector2(0.73f, 0.62f);
                st.rectTransform.offsetMin = new Vector2(26, 0); st.rectTransform.offsetMax = Vector2.zero;

                var gt = MakeText("G", card, "预计 +100 战力", _heavyFont, 20, ColJadeBright, TextAnchor.MiddleLeft);
                gt.rectTransform.anchorMin = new Vector2(0, 0.12f); gt.rectTransform.anchorMax = new Vector2(0.73f, 0.35f);
                gt.rectTransform.offsetMin = new Vector2(26, 0); gt.rectTransform.offsetMax = Vector2.zero;

                var btn = MakeArtButton("JumpBtn", card, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                    new Vector2(-22, 0), new Vector2(194, 78), UiBtnStyle.Gold, "一键前往", 25, out var bTxt);
                btn.onClick.AddListener(() =>
                {
                    var s = _drActiveSuggestions[idx];
                    _defeatRescueModal.SetActive(false);
                    if (s != null) OnRescueJump?.Invoke(s.TargetFeature, s.TargetEntityId);
                });

                _drCards[i] = new RescueCardUi { Root = card.gameObject, TitleTxt = tt, SubTxt = st, GainTxt = gt, Btn = btn, BtnTxt = bTxt };
            }

            var revBtn = MakeArtButton("DRRevengeBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 134), new Vector2(780, 96), UiBtnStyle.Gold, "★ 观礼 · 开局满怒+60金 立刻复仇！", 30, out _);
            revBtn.onClick.AddListener(() =>
            {
                _defeatRescueModal.SetActive(false);
                OnRescueRevengeAd?.Invoke();
            });

            var backBtn = MakeArtButton("DRBackBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 34), new Vector2(420, 76), UiBtnStyle.Slate, "返回沙盘大厅", 26, out _);
            backBtn.onClick.AddListener(() =>
            {
                _defeatRescueModal.SetActive(false);
                OnBackToTitle?.Invoke();
            });

            _defeatRescueModal.SetActive(false);
        }

        void BuildFtueAndUnlockBanners(RectTransform root, RectTransform floatLayer)
        {
            // 轻盈非阻塞新手引导条（挂载至 _titleSafeRt 与奖杯条同步随全面屏安全区抬升，永不互撞！）
            Transform ftueParent = _titleSafeRt != null ? (Transform)_titleSafeRt : _titlePanel.transform;
            var chip = MakeSlicedBox("FtueGuideChip", ftueParent, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 628), new Vector2(604, 48), "ui_pill_gold");
            chip.GetComponent<Image>().raycastTarget = false;
            _ftueGuideTxt = MakeText("FT", chip, "", _heavyFont, 20, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_ftueGuideTxt.rectTransform, 12f);
            AddShadowOutline(_ftueGuideTxt.gameObject, new Color(0.05f, 0.04f, 0.02f, 0.94f));
            _ftueGuideChip = chip.gameObject;
            _ftueGuideChip.SetActive(false);

            // 新功能解锁庆祝横幅（位于 FloatLayer 顶层）
            var ub = MakeSlicedBox("FeatureUnlockBanner", floatLayer, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -242), new Vector2(860, 88), "ui_banner_power_surge");
            ub.GetComponent<Image>().raycastTarget = false;
            _unlockBannerTxt = MakeText("UBT", ub, "", _heavyFont, 30, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_unlockBannerTxt.rectTransform, 24f);
            AddShadowOutline(_unlockBannerTxt.gameObject, new Color(0.04f, 0.08f, 0.06f, 0.96f));
            _unlockBannerGo = ub.gameObject;
            _unlockBannerGo.SetActive(false);
        }

        void UpdateV10BannerTimers(float dt)
        {
            if (_unlockBannerTimer > 0f)
            {
                _unlockBannerTimer -= dt;
                if (_unlockBannerTimer <= 0f && _unlockBannerGo != null)
                    _unlockBannerGo.SetActive(false);
            }
        }
    }
}
