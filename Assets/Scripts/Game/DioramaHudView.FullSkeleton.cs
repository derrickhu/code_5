using System;
using System.Collections.Generic;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》v0.8.0 完整游戏框架骨架模块（1:1 补齐《占城大师》/ Hex Warriors 全部 5 大局外系统）：
    /// 1. 军需商店（Shop）：每日免费领 + 金币特惠 + 观礼大包 + 玉璧卡匣（全 4 货币真实闭环）；
    /// 2. 每日军务（Daily Quests）：5 档活跃宝箱（20/40/60/80/100）+ 5 项实战联动任务；
    /// 3. 奖杯段位之路（Trophy Road）：6 档段位里程碑奖励点击即领；
    /// 4. 主公宝物/神器（Relics）：3 件可装配局内大招（赤壁火船 / 青囊回春木 / 诸葛八卦阵）+ 兵法残卷升阶；
    /// 5. 可视化 24 格六边形九州疆域图 + 领地挂机产出箱（支持观礼 2× 领取）。
    /// </summary>
    public sealed partial class DioramaHudView
    {
        public event Action OnOpenShop;
        public event Action OnOpenQuests;
        public event Action OnOpenTrophyRoad;
        public event Action OnOpenRelics;
        public event Action<int> OnBuyShopOffer;
        public event Action<int> OnClaimQuest;
        public event Action<int> OnClaimActiveChest;
        public event Action<int> OnClaimTrophyMilestone;
        public event Action<int> OnEquipRelic;
        public event Action<int> OnUpgradeRelic;
        public event Action<int> OnUpgradeCardRune;
        public event Action<bool> OnClaimIdleTerritory;

        // 1. 军需商店弹窗
        GameObject _shopModal;
        Text _shopResTxt;
        readonly List<ShopCardUi> _shopCards = new List<ShopCardUi>();

        // 2. 每日军务弹窗
        GameObject _questModal;
        Text _questActiveTxt;
        Image _questActiveFill;
        readonly List<ActiveChestBtnUi> _activeChests = new List<ActiveChestBtnUi>();
        readonly List<QuestRowUi> _questRows = new List<QuestRowUi>();

        // 3. 奖杯之路弹窗
        GameObject _trophyModal;
        Text _trophyCurTxt;
        readonly List<TrophyRowUi> _trophyRows = new List<TrophyRowUi>();

        // 4. 主公宝物/神器弹窗
        GameObject _relicModal;
        Text _relicRunesTxt, _relicAuraTxt;
        readonly List<RelicRowUi> _relicRows = new List<RelicRowUi>();

        // 大厅红点钩子
        GameObject _questRedDotLobby, _trophyRedDotLobby, _shopRedDotTab;

        sealed class ShopCardUi
        {
            public Button BuyBtn;
            public Text BuyBtnTxt;
            public Image BuyBtnBg;
        }

        sealed class ActiveChestBtnUi
        {
            public Button Btn;
            public Image Bg;
            public Text Lbl;
        }

        sealed class QuestRowUi
        {
            public Text TitleTxt;
            public Text ProgTxt;
            public Image Fill;
            public Button ClaimBtn;
            public Image ClaimBg;
            public Text ClaimTxt;
        }

        sealed class TrophyRowUi
        {
            public Text StatusTxt;
            public Button ClaimBtn;
            public Image ClaimBg;
            public Text ClaimTxt;
        }

        sealed class RelicRowUi
        {
            public Text LvTxt;
            public Text AuraTxt;
            public Button EquipBtn;
            public Image EquipBg;
            public Text EquipTxt;
            public Button UpBtn;
            public Text UpTxt;
        }

        void BuildFullSkeletonModals(RectTransform root)
        {
            BuildShopModal(root);
            BuildDailyQuestModal(root);
            BuildTrophyRoadModal(root);
            BuildRelicsModal(root);
        }

        public void HideAllSkeletonModals()
        {
            if (_shopModal != null) _shopModal.SetActive(false);
            if (_questModal != null) _questModal.SetActive(false);
            if (_trophyModal != null) _trophyModal.SetActive(false);
            if (_relicModal != null) _relicModal.SetActive(false);
        }

        public void RefreshSkeletonIndicators(PlayerProgress prog)
        {
            if (prog == null) return;
            prog.EnsureInitialized();
            if (_questRedDotLobby != null) _questRedDotLobby.SetActive(prog.HasAnyClaimableQuestOrChest());
            if (_trophyRedDotLobby != null) _trophyRedDotLobby.SetActive(prog.HasAnyClaimableTrophyMilestone());
            if (_shopRedDotTab != null) _shopRedDotTab.SetActive(!prog.ShopBoughtToday[0]);

            if (_shopModal != null && _shopModal.activeSelf) RefreshShopModal(prog);
            if (_questModal != null && _questModal.activeSelf) RefreshDailyQuestModal(prog);
            if (_trophyModal != null && _trophyModal.activeSelf) RefreshTrophyRoadModal(prog);
            if (_relicModal != null && _relicModal.activeSelf) RefreshRelicsModal(prog);
        }

        // ==================== 1. 军需商店（Shop） ====================

        public void ShowShopModal(PlayerProgress prog)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllSkeletonModals();
            _shopModal.SetActive(true);
            RefreshShopModal(prog);
        }

        public void RefreshShopModal(PlayerProgress prog)
        {
            if (prog == null || _shopModal == null) return;
            prog.EnsureInitialized();
            _shopResTxt.text = $"金币 {prog.Coins}   ·   木材 {prog.Wood}   ·   残卷 {prog.Runes}   ·   玉璧 {prog.JadeGems}";
            for (int i = 0; i < _shopCards.Count && i < GameDefs.ShopOffers.Length; i++)
            {
                var o = GameDefs.ShopOffers[i];
                var ui = _shopCards[i];
                bool soldOut = o.CostCurrency != 2 && prog.ShopBoughtToday[i];
                ui.BuyBtn.interactable = !soldOut;
                if (soldOut)
                {
                    ui.BuyBtnBg.sprite = GetUiSprite("ui_btn_slate");
                    ui.BuyBtnTxt.text = "今日已领";
                    ui.BuyBtnTxt.color = new Color(0.82f, 0.86f, 0.86f, 0.88f);
                }
                else if (o.CostCurrency == 0)
                {
                    ui.BuyBtnBg.sprite = GetUiSprite("ui_btn_jade");
                    ui.BuyBtnTxt.text = o.Idx == 0 ? "免费领取" : "观礼领取";
                    ui.BuyBtnTxt.color = ColCreamText;
                }
                else if (o.CostCurrency == 1)
                {
                    ui.BuyBtnBg.sprite = GetUiSprite("ui_btn_gold");
                    ui.BuyBtnTxt.text = $"{o.CostAmount} 金币";
                    ui.BuyBtnTxt.color = ColDarkInk;
                }
                else
                {
                    ui.BuyBtnBg.sprite = GetUiSprite("ui_btn_gold");
                    ui.BuyBtnTxt.text = $"{o.CostAmount} 玉璧";
                    ui.BuyBtnTxt.color = ColDarkInk;
                }
            }
        }

        void BuildShopModal(RectTransform root)
        {
            _shopModal = MakePanel("ShopModal", root, new Color(0.03f, 0.06f, 0.06f, 0.86f));
            var mrt = _shopModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("ShopBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(968, 1210), "ui_panel_modal");
            var ribbon = MakeSlicedBox("ShopRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(780, 126), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "军需特惠商行", _brushFont, 60, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(540, 82);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseShopX", box, new Vector2(-18, -18), () => _shopModal.SetActive(false));

            var resBar = MakeSlicedBox("ShopResBar", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -108), new Vector2(868, 58), "ui_pill_gold");
            _shopResTxt = MakeText("SRTxt", resBar, "", _heavyFont, 24, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_shopResTxt.rectTransform, 10f);

            var showcase = MakeSlicedBox("ShopIvoryGrid", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -14), new Vector2(886, 864), "ui_panel_parchment_inner");

            _shopCards.Clear();
            for (int i = 0; i < GameDefs.ShopOffers.Length; i++)
            {
                int idx = i;
                var o = GameDefs.ShopOffers[i];
                int row = i / 2;
                int col = i % 2;
                float x = (col == 0 ? -212f : 212f);
                float y = 270f - row * 270f;

                var card = MakeSlicedBox($"ShopOffer_{i}", showcase, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(404, 246), "ui_card_stat_ivory");
                MakeIcon("Ico", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -22), new Vector2(74, 74), o.IconKey);

                var t1 = MakeText("T1", card, o.Title, _heavyFont, 27, ColDarkInk, TextAnchor.MiddleLeft);
                t1.rectTransform.anchorMin = t1.rectTransform.anchorMax = t1.rectTransform.pivot = new Vector2(0, 1);
                t1.rectTransform.anchoredPosition = new Vector2(108, -22); t1.rectTransform.sizeDelta = new Vector2(280, 36);

                string rew = "";
                if (o.GiveCoins > 0) rew += $"金+{o.GiveCoins} ";
                if (o.GiveWood > 0) rew += $"木+{o.GiveWood} ";
                if (o.GiveRunes > 0) rew += $"卷+{o.GiveRunes} ";
                if (o.GiveGems > 0) rew += $"玉+{o.GiveGems}";
                var tRew = MakeText("TRew", card, rew.Trim(), _heavyFont, 22, new Color(0.08f, 0.44f, 0.28f, 1f), TextAnchor.MiddleLeft);
                tRew.rectTransform.anchorMin = tRew.rectTransform.anchorMax = tRew.rectTransform.pivot = new Vector2(0, 1);
                tRew.rectTransform.anchoredPosition = new Vector2(108, -62); tRew.rectTransform.sizeDelta = new Vector2(282, 34);

                var tDesc = MakeText("TDesc", card, o.Desc, _boldFont, 19, new Color(0.38f, 0.30f, 0.20f, 1f), TextAnchor.MiddleLeft);
                tDesc.rectTransform.anchorMin = tDesc.rectTransform.anchorMax = tDesc.rectTransform.pivot = new Vector2(0, 0.5f);
                tDesc.rectTransform.anchoredPosition = new Vector2(24, -4); tDesc.rectTransform.sizeDelta = new Vector2(358, 46);

                var buyBtn = MakeArtButton($"Buy_{i}", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(342, 62), UiBtnStyle.Gold, "购买", 25, out var buyTxt);
                buyBtn.onClick.AddListener(() => OnBuyShopOffer?.Invoke(idx));
                _shopCards.Add(new ShopCardUi { BuyBtn = buyBtn, BuyBtnTxt = buyTxt, BuyBtnBg = buyBtn.GetComponent<Image>() });
            }

            var closeBtn = MakeArtButton("CloseShopBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(380, 82), UiBtnStyle.Jade, "返回大厅", 29, out _);
            closeBtn.onClick.AddListener(() => _shopModal.SetActive(false));
            _shopModal.SetActive(false);
        }

        // ==================== 2. 每日军务 5 宝箱（Daily Quests） ====================

        public void ShowDailyQuestModal(PlayerProgress prog)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllSkeletonModals();
            _questModal.SetActive(true);
            RefreshDailyQuestModal(prog);
        }

        public void RefreshDailyQuestModal(PlayerProgress prog)
        {
            if (prog == null || _questModal == null) return;
            prog.EnsureInitialized();
            _questActiveTxt.text = $"今日军务活跃度：{prog.DailyActivePoints} / 100";
            _questActiveFill.fillAmount = Mathf.Clamp01(prog.DailyActivePoints / 100f);

            for (int i = 0; i < _activeChests.Count; i++)
            {
                int req = (i + 1) * 20;
                bool claimed = prog.ActiveChestClaimed[i];
                bool ready = prog.CanClaimActiveChest(i);
                var ac = _activeChests[i];
                ac.Btn.interactable = ready;
                ac.Bg.sprite = GetUiSprite(claimed ? "ui_btn_slate" : (ready ? "ui_btn_gold" : "ui_card_mahogany"));
                ac.Lbl.text = claimed ? "已领" : (ready ? $"领{req}" : $"{req}点");
                ac.Lbl.color = ready ? ColDarkInk : ColCreamText;
            }

            for (int i = 0; i < _questRows.Count && i < GameDefs.DailyQuests.Length; i++)
            {
                var q = GameDefs.DailyQuests[i];
                var ui = _questRows[i];
                int cur = Mathf.Min(q.Target, prog.QuestProgress[i]);
                bool claimed = prog.QuestClaimed[i];
                bool ready = prog.CanClaimQuest(i);
                ui.TitleTxt.text = $"{q.Title}  (金+{q.RewardCoins} 卷+{q.RewardRunes} 玉+{q.RewardGems})";
                ui.ProgTxt.text = $"{cur} / {q.Target}";
                ui.Fill.fillAmount = Mathf.Clamp(cur / (float)Mathf.Max(1, q.Target), cur > 0 ? 0.18f : 0f, 1f);
                ui.ClaimBtn.interactable = ready;
                ui.ClaimBg.sprite = GetUiSprite(claimed ? "ui_btn_slate" : (ready ? "ui_btn_gold" : "ui_btn_slate"));
                ui.ClaimTxt.text = claimed ? "已领" : (ready ? "领 取" : "进行中");
                ui.ClaimTxt.color = ready ? ColDarkInk : ColCreamText;
            }
        }

        void BuildDailyQuestModal(RectTransform root)
        {
            _questModal = MakePanel("DailyQuestModal", root, new Color(0.03f, 0.06f, 0.06f, 0.86f));
            var mrt = _questModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("QuestBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(968, 1210), "ui_panel_modal");
            var ribbon = MakeSlicedBox("QuestRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(780, 126), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "每日军务五宝箱", _brushFont, 58, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(560, 82);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseQuestX", box, new Vector2(-18, -18), () => _questModal.SetActive(false));

            // 顶部 5 档活跃度宝箱区
            var topCard = MakeSlicedBox("ActiveChestZone", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -108), new Vector2(876, 206), "ui_panel_parchment_inner");
            _questActiveTxt = MakeText("ActTxt", topCard, "今日军务活跃度：0 / 100", _heavyFont, 27, ColDarkInk, TextAnchor.MiddleCenter);
            _questActiveTxt.rectTransform.anchorMin = _questActiveTxt.rectTransform.anchorMax = _questActiveTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _questActiveTxt.rectTransform.anchoredPosition = new Vector2(0, -24); _questActiveTxt.rectTransform.sizeDelta = new Vector2(780, 36);

            var actTrack = MakeSlicedBox("ActTrack", topCard, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -68), new Vector2(780, 24), "ui_bar_track");
            var afGo = new GameObject("Fill"); afGo.transform.SetParent(actTrack, false); StretchFull(afGo.AddComponent<RectTransform>(), 3f);
            _questActiveFill = afGo.AddComponent<Image>();
            _questActiveFill.sprite = GetUiSprite("ui_bar_fill_jade");
            _questActiveFill.type = Image.Type.Filled; _questActiveFill.fillMethod = Image.FillMethod.Horizontal;

            _activeChests.Clear();
            for (int i = 0; i < 5; i++)
            {
                int tier = i;
                float x = (i - 2) * 158f;
                var cRt = MakeSlicedBox($"ActChest_{i}", topCard, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x, 22), new Vector2(142, 76), "ui_card_mahogany");
                var btn = cRt.gameObject.AddComponent<Button>();
                cRt.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() => OnClaimActiveChest?.Invoke(tier));
                MakeIcon("Ico", cRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 2), new Vector2(44, 44), i >= 3 ? "icon_chest_gold" : "icon_chest_wood");
                var lbl = MakeText("L", cRt, $"{(i + 1) * 20}点", _heavyFont, 21, ColCreamText, TextAnchor.MiddleRight);
                lbl.rectTransform.anchorMin = Vector2.zero; lbl.rectTransform.anchorMax = Vector2.one;
                lbl.rectTransform.offsetMin = new Vector2(52, 2); lbl.rectTransform.offsetMax = new Vector2(-10, 2);
                _activeChests.Add(new ActiveChestBtnUi { Btn = btn, Bg = cRt.GetComponent<Image>(), Lbl = lbl });
            }

            // 5 条军务任务列表
            var listZone = MakeSlicedBox("QuestListZone", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -118), new Vector2(876, 690), "ui_panel_parchment_inner");
            _questRows.Clear();
            for (int i = 0; i < GameDefs.DailyQuests.Length; i++)
            {
                int idx = i;
                float y = 250f - i * 124f;
                var row = MakeSlicedBox($"QRow_{i}", listZone, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(812, 108), "ui_card_stat_ivory");
                var tTitle = MakeText("QT", row, "", _heavyFont, 21, ColDarkInk, TextAnchor.MiddleLeft);
                tTitle.rectTransform.anchorMin = tTitle.rectTransform.anchorMax = tTitle.rectTransform.pivot = new Vector2(0, 0.5f);
                tTitle.rectTransform.anchoredPosition = new Vector2(26, 22); tTitle.rectTransform.sizeDelta = new Vector2(594, 40);

                var qTrack = MakeSlicedBox("QTrack", row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28, -20), new Vector2(440, 22), "ui_bar_track");
                var qfGo = new GameObject("Fill"); qfGo.transform.SetParent(qTrack, false); StretchFull(qfGo.AddComponent<RectTransform>(), 2f);
                var qFill = qfGo.AddComponent<Image>();
                qFill.sprite = GetUiSprite("ui_bar_fill_jade"); qFill.type = Image.Type.Filled; qFill.fillMethod = Image.FillMethod.Horizontal;

                var tProg = MakeText("QP", row, "0/1", _heavyFont, 22, new Color(0.10f, 0.36f, 0.28f, 1f), TextAnchor.MiddleLeft);
                tProg.rectTransform.anchorMin = tProg.rectTransform.anchorMax = tProg.rectTransform.pivot = new Vector2(0, 0.5f);
                tProg.rectTransform.anchoredPosition = new Vector2(480, -20); tProg.rectTransform.sizeDelta = new Vector2(110, 32);

                var cBtn = MakeArtButton($"QClaim_{i}", row, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 2), new Vector2(166, 68), UiBtnStyle.Gold, "领取", 25, out var cTxt);
                cBtn.onClick.AddListener(() => OnClaimQuest?.Invoke(idx));
                _questRows.Add(new QuestRowUi { TitleTxt = tTitle, ProgTxt = tProg, Fill = qFill, ClaimBtn = cBtn, ClaimBg = cBtn.GetComponent<Image>(), ClaimTxt = cTxt });
            }

            var closeBtn = MakeArtButton("CloseQuestBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(380, 80), UiBtnStyle.Jade, "返回大厅", 29, out _);
            closeBtn.onClick.AddListener(() => _questModal.SetActive(false));
            _questModal.SetActive(false);
        }

        // ==================== 3. 奖杯段位之路（Trophy Road） ====================

        public void ShowTrophyRoadModal(PlayerProgress prog)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllSkeletonModals();
            _trophyModal.SetActive(true);
            RefreshTrophyRoadModal(prog);
        }

        public void RefreshTrophyRoadModal(PlayerProgress prog)
        {
            if (prog == null || _trophyModal == null) return;
            prog.EnsureInitialized();
            _trophyCurTxt.text = $"当前段位：{prog.RankName}  ·  {prog.Trophies} 奖杯（连胜冲刺海量福利！）";
            for (int i = 0; i < _trophyRows.Count && i < GameDefs.TrophyMilestones.Length; i++)
            {
                var m = GameDefs.TrophyMilestones[i];
                var ui = _trophyRows[i];
                bool claimed = prog.TrophyMilestonesClaimed[i];
                bool ready = prog.CanClaimTrophyMilestone(i);
                ui.StatusTxt.text = $"{m.RequiredTrophies}杯 · 【{m.Title}】\n奖励：金+{m.Coins}  木+{m.Wood}  卷+{m.Runes}  玉+{m.Gems}";
                ui.ClaimBtn.interactable = ready;
                ui.ClaimBg.sprite = GetUiSprite(claimed ? "ui_btn_slate" : (ready ? "ui_btn_gold" : "ui_btn_slate"));
                ui.ClaimTxt.text = claimed ? "已领取" : (ready ? "领 取" : "未达成");
                ui.ClaimTxt.color = ready ? ColDarkInk : ColCreamText;
            }
        }

        void BuildTrophyRoadModal(RectTransform root)
        {
            _trophyModal = MakePanel("TrophyRoadModal", root, new Color(0.03f, 0.06f, 0.06f, 0.86f));
            var mrt = _trophyModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("TrBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(968, 1140), "ui_panel_modal");
            var ribbon = MakeSlicedBox("TrRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(780, 126), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "天梯奖杯之路", _brushFont, 60, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(540, 82);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseTrX", box, new Vector2(-18, -18), () => _trophyModal.SetActive(false));

            _trophyCurTxt = MakeText("TrCur", box, "", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleCenter);
            _trophyCurTxt.rectTransform.anchorMin = _trophyCurTxt.rectTransform.anchorMax = _trophyCurTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _trophyCurTxt.rectTransform.anchoredPosition = new Vector2(0, -118); _trophyCurTxt.rectTransform.sizeDelta = new Vector2(860, 40);

            var listZone = MakeSlicedBox("TrList", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -18), new Vector2(876, 780), "ui_panel_parchment_inner");
            _trophyRows.Clear();
            for (int i = 0; i < GameDefs.TrophyMilestones.Length; i++)
            {
                int idx = i;
                float y = 304f - i * 120f;
                var row = MakeSlicedBox($"TrRow_{i}", listZone, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(812, 102), "ui_card_stat_ivory");
                MakeIcon("TIco", row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(54, 54), "icon_trophy");
                var st = MakeText("ST", row, "", _heavyFont, 21, ColDarkInk, TextAnchor.MiddleLeft);
                st.rectTransform.anchorMin = st.rectTransform.anchorMax = st.rectTransform.pivot = new Vector2(0, 0.5f);
                st.rectTransform.anchoredPosition = new Vector2(86, 0); st.rectTransform.sizeDelta = new Vector2(534, 76);
                var btn = MakeArtButton($"TrClaim_{i}", row, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 2), new Vector2(166, 68), UiBtnStyle.Gold, "领取", 25, out var cTxt);
                btn.onClick.AddListener(() => OnClaimTrophyMilestone?.Invoke(idx));
                _trophyRows.Add(new TrophyRowUi { StatusTxt = st, ClaimBtn = btn, ClaimBg = btn.GetComponent<Image>(), ClaimTxt = cTxt });
            }

            var closeBtn = MakeArtButton("CloseTrBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(380, 80), UiBtnStyle.Jade, "返回大厅", 29, out _);
            closeBtn.onClick.AddListener(() => _trophyModal.SetActive(false));
            _trophyModal.SetActive(false);
        }

        // ==================== 4. 主公宝物/神器体系（Relics） ====================

        public void ShowRelicsModal(PlayerProgress prog)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllSkeletonModals();
            _relicModal.SetActive(true);
            RefreshRelicsModal(prog);
        }

        public void RefreshRelicsModal(PlayerProgress prog)
        {
            if (prog == null || _relicModal == null) return;
            prog.EnsureInitialized();
            _relicRunesTxt.text = $"兵法残卷 {prog.Runes}";
            _relicAuraTxt.text = $"神器总光环：全军攻 +{Mathf.RoundToInt((prog.RelicAtkAura - 1f) * 100f)}%  ·  血 +{Mathf.RoundToInt((prog.RelicHpAura - 1f) * 100f)}%";
            for (int i = 0; i < _relicRows.Count && i < GameDefs.Relics.Length; i++)
            {
                var r = GameDefs.Relics[i];
                var ui = _relicRows[i];
                int lv = prog.GetRelicLevel(i);
                int cost = prog.GetRelicUpgradeCost(i);
                bool eq = prog.EquippedRelic == i;
                bool canUp = prog.CanUpgradeRelic(i);
                int curAtk = Mathf.RoundToInt(lv * r.AtkBonusPerLv * 100f);
                int curHp = Mathf.RoundToInt(lv * r.HpBonusPerLv * 100f);
                ui.LvTxt.text = $"{r.Name}  [{r.Tag} · Lv.{lv}/10]";
                ui.AuraTxt.text = $"{r.ActiveDesc}\n当前已生效光环：全军攻+{curAtk}% · 血+{curHp}%（升阶再涨）";
                ui.EquipBg.sprite = GetUiSprite(eq ? "ui_btn_jade" : "ui_btn_slate");
                ui.EquipTxt.text = eq ? "★ 已上阵" : "装配上阵";
                ui.EquipBtn.transition = eq ? Selectable.Transition.None : Selectable.Transition.ColorTint;
                ui.EquipBtn.interactable = !eq;
                SetArtButtonState(ui.UpBtn, ui.UpTxt, UiBtnStyle.Gold, canUp);
                ui.UpTxt.text = lv >= 10 ? "已满级" : $"升阶({cost}卷)";
            }
        }

        void BuildRelicsModal(RectTransform root)
        {
            _relicModal = MakePanel("RelicsModal", root, new Color(0.03f, 0.06f, 0.06f, 0.86f));
            var mrt = _relicModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("RelicBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(968, 1140), "ui_panel_modal");
            var ribbon = MakeSlicedBox("RelicRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(780, 126), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "主公神器宝物", _brushFont, 60, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(540, 82);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseRelicX", box, new Vector2(-18, -18), () => _relicModal.SetActive(false));

            var rPill = MakeSlicedBox("RunePill", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-232, -110), new Vector2(360, 56), "ui_pill_gold");
            _relicRunesTxt = MakeText("RT", rPill, "兵法残卷 60", _heavyFont, 25, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_relicRunesTxt.rectTransform);

            var aPill = MakeSlicedBox("AuraPill", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(180, -110), new Vector2(440, 56), "ui_pill_tag");
            _relicAuraTxt = MakeText("AT", aPill, "神器总光环", _heavyFont, 22, ColJadeBright, TextAnchor.MiddleCenter);
            StretchFull(_relicAuraTxt.rectTransform);

            var listZone = MakeSlicedBox("RelicIvoryZone", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -18), new Vector2(880, 770), "ui_panel_parchment_inner");
            _relicRows.Clear();
            for (int i = 0; i < GameDefs.Relics.Length; i++)
            {
                int idx = i;
                var r = GameDefs.Relics[i];
                float y = 238f - i * 240f;
                var row = MakeSlicedBox($"RelicCard_{i}", listZone, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(816, 218), "ui_card_stat_ivory");
                var iFrame = MakeSlicedBox("IFrame", row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(126, 126), RarityCardSkin(r.Rarity));
                MakeIcon("RIco", iFrame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(86, 86), r.IconKey);

                var lvT = MakeText("RLv", row, r.Name, _heavyFont, 28, ColDarkInk, TextAnchor.MiddleLeft);
                lvT.rectTransform.anchorMin = lvT.rectTransform.anchorMax = lvT.rectTransform.pivot = new Vector2(0, 1);
                lvT.rectTransform.anchoredPosition = new Vector2(166, -24); lvT.rectTransform.sizeDelta = new Vector2(620, 38);

                var auT = MakeText("RAu", row, "", _boldFont, 20, new Color(0.32f, 0.24f, 0.16f, 1f), TextAnchor.UpperLeft);
                auT.rectTransform.anchorMin = auT.rectTransform.anchorMax = auT.rectTransform.pivot = new Vector2(0, 1);
                auT.rectTransform.anchoredPosition = new Vector2(166, -62); auT.rectTransform.sizeDelta = new Vector2(624, 64);

                var eqBtn = MakeArtButton($"EqRelic_{i}", row, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(166, 14), new Vector2(280, 62), UiBtnStyle.Jade, "装配上阵", 24, out var eqTxt);
                eqBtn.onClick.AddListener(() => OnEquipRelic?.Invoke(idx));

                var upBtn = MakeArtButton($"UpRelic_{i}", row, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 14), new Vector2(280, 62), UiBtnStyle.Gold, "升阶", 24, out var upTxt);
                upBtn.onClick.AddListener(() => OnUpgradeRelic?.Invoke(idx));

                _relicRows.Add(new RelicRowUi { LvTxt = lvT, AuraTxt = auT, EquipBtn = eqBtn, EquipBg = eqBtn.GetComponent<Image>(), EquipTxt = eqTxt, UpBtn = upBtn, UpTxt = upTxt });
            }

            var backDeck = MakeArtButton("BackToDeckBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(380, 80), UiBtnStyle.Jade, "返回阵容牌库", 28, out _);
            backDeck.onClick.AddListener(() => { _relicModal.SetActive(false); OnOpenDeck?.Invoke(); });
            _relicModal.SetActive(false);
        }
    }
}
