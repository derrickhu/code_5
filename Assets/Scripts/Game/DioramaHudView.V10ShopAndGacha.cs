using System;
using System.Collections.Generic;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》v1.0.0 坊市补给商城 + 5 幕名将/宝物招贤抽卡仪式 + 每日观影 1/3/6/9 阶梯宝箱。
    /// 全部采用 Style A「瓷玉描金 · 紫檀云纹」4× 超采 9-Slice 手绘皮肤，零代码裸框！
    /// </summary>
    public sealed partial class DioramaHudView
    {
        public event Action<int> OnBuyShopSlot;
        public event Action OnRefreshShopAd;
        public event Action<bool, int> OnGachaPull; // (isArtifactBanner, count 1 or 10)
        public event Action<int> OnClaimAdMilestone;
        public event Action OnDoubleLastChestAd;

        GameObject _shopModal;
        Text _shopResCoinsTxt, _shopResJadeTxt, _shopResScrollsTxt, _shopPityTxt, _shopAdCountTxt;
        Button _shopRefreshBtn;
        Text _shopRefreshBtnTxt;
        readonly List<ShopSlotUi> _shopSlotUis = new List<ShopSlotUi>();
        readonly List<AdMilestoneUi> _adMilestoneUis = new List<AdMilestoneUi>();

        // 5 幕动画招贤抽卡仪式弹窗（错峰弹卡 + 紫光假翻抖动爆裂变赤金反转 + 一键全翻！）
        GameObject _gachaModal;
        Text _gachaBannerTxt, _gachaSubTxt, _gachaCloseBtnTxt;
        RectTransform _gachaGridRoot;
        Button _gachaCloseBtn;
        readonly List<GachaCardAnimUi> _gachaCards = new List<GachaCardAnimUi>();
        float _gachaElapsed;
        bool _gachaFullyRevealed;

        // 旗舰 4 槽军匣开箱庆贺弹窗（展示武将立绘+碎片+铜钱+木材+残卷 + 观礼双倍 2× 按钮！）
        GameObject _chestUnboxV10Modal;
        Image _cu10ChestIcon, _cu10HeroIcon, _cu10HeroFrame;
        Text _cu10TitleTxt, _cu10HeroNameTxt, _cu10RewardsTxt;
        Button _cu10DoubleBtn;
        bool _cu10Doubled;

        sealed class GachaCardAnimUi
        {
            public GameObject Go;
            public RectTransform Rt;
            public Image FrameBg;
            public Text TagTxt;
            public GachaPullItem Item;
            public float RevealAt;
            public float FakeFlipAt;
            public bool Popped;
            public bool FlippedGold;
            public Vector2 BasePos;
        }

        sealed class ShopSlotUi
        {
            public Image FrameBg, Portrait;
            public Text NameTxt, FragTxt, PriceTxt, DiscountTxt;
            public GameObject DiscountBadge, SoldMask;
            public Button Btn;
        }

        sealed class AdMilestoneUi
        {
            public Image Bg;
            public Text TierTxt, StateTxt;
            public Button Btn;
        }

        void BuildV10ShopAndGachaModals(RectTransform root)
        {
            BuildShopModal(root);
            BuildGachaCeremonyModal(root);
            BuildTimedChestUnboxV10Modal(root);
        }

        public void HideV10ShopModals()
        {
            if (_shopModal != null) _shopModal.SetActive(false);
            if (_gachaModal != null) _gachaModal.SetActive(false);
            if (_chestUnboxV10Modal != null) _chestUnboxV10Modal.SetActive(false);
        }

        public void ShowShopModal(GameSession session)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllV10Modals();
            if (_shopModal != null) _shopModal.SetActive(true);
            RefreshShopModal(session);
        }

        public void RefreshShopModal(GameSession session)
        {
            if (session == null || _shopModal == null) return;
            var p = session.Progress;
            p.EnsureV10Integrity(session.NowUtcSec);

            if (_shopResCoinsTxt != null) _shopResCoinsTxt.text = p.Coins.ToString("N0");
            if (_shopResJadeTxt != null) _shopResJadeTxt.text = p.Jade.ToString("N0");
            if (_shopResScrollsTxt != null) _shopResScrollsTxt.text = p.Scrolls.ToString("N0");
            if (_shopPityTxt != null)
            {
                int toEpic = Math.Max(1, 10 - p.GachaEpicPity);
                int toLeg = Math.Max(1, 25 - p.GachaLegendPity);
                _shopPityTxt.text = $"招贤保底：再抽 {toEpic} 次必出史诗 · 再抽 {toLeg} 次必出传奇！";
            }
            if (_shopAdCountTxt != null)
                _shopAdCountTxt.text = $"今日观礼进度：{p.DailyAdWatchCount} / 9 次（首观破冰送 10 片史诗关羽！）";

            int remRef = Math.Max(0, 3 - p.DailyShopRefreshCount);
            if (_shopRefreshBtnTxt != null)
                _shopRefreshBtnTxt.text = remRef > 0 ? $"观礼换货 ({remRef}/3)" : "今日已满";
            if (_shopRefreshBtn != null) _shopRefreshBtn.interactable = remRef > 0;

            for (int i = 0; i < _shopSlotUis.Count && i < p.ShopOffers.Length; i++)
            {
                var offer = p.ShopOffers[i];
                var ui = _shopSlotUis[i];
                var def = MasterCatalog.GetCard(offer.CardId);
                ui.FrameBg.sprite = GetUiSprite(RarityCardSkin(def.Rarity));
                ui.Portrait.sprite = GetArtSprite(def.SpriteKey);
                ui.NameTxt.text = def.Name;
                ui.FragTxt.text = $"碎片 ×{offer.Fragments}";
                if (offer.Purchased)
                {
                    ui.PriceTxt.text = "已购得";
                    ui.PriceTxt.color = new Color(0.75f, 0.80f, 0.78f, 0.88f);
                }
                else if (offer.IsFreeIcebreaker)
                {
                    ui.PriceTxt.text = "★ 每日免费";
                    ui.PriceTxt.color = ColJadeBright;
                }
                else if (offer.PriceJade > 0)
                {
                    ui.PriceTxt.text = $"{offer.PriceJade} 玉璧";
                    ui.PriceTxt.color = p.Jade >= offer.PriceJade ? ColGoldTrim : new Color(1f, 0.56f, 0.48f, 1f);
                }
                else
                {
                    ui.PriceTxt.text = $"{offer.PriceCoins} 铜钱";
                    ui.PriceTxt.color = p.Coins >= offer.PriceCoins ? ColGoldTrim : new Color(1f, 0.56f, 0.48f, 1f);
                }
                ui.DiscountBadge.SetActive(!offer.Purchased && (offer.DiscountPct > 0 || offer.IsFreeIcebreaker));
                ui.DiscountTxt.text = offer.IsFreeIcebreaker ? "免单" : $"{10 - offer.DiscountPct / 10}折";
                ui.SoldMask.SetActive(offer.Purchased);
                ui.Btn.interactable = !offer.Purchased;
            }

            for (int i = 0; i < _adMilestoneUis.Count && i < MasterCatalog.DailyAdMilestones.Length; i++)
            {
                int need = MasterCatalog.DailyAdMilestones[i];
                bool claimed = (p.DailyAdMilestoneMask & (1 << i)) != 0;
                bool ready = !claimed && p.DailyAdWatchCount >= need;
                var ui = _adMilestoneUis[i];
                ui.TierTxt.text = $"{need}次礼";
                ui.StateTxt.text = claimed ? "已领" : (ready ? "★领取" : $"{p.DailyAdWatchCount}/{need}");
                ui.StateTxt.color = ready ? ColGoldTrim : (claimed ? new Color(0.68f, 0.74f, 0.72f, 0.86f) : ColCreamText);
                ui.Bg.sprite = GetUiSprite(ready ? "ui_card_gold" : "ui_card_mahogany");
                ui.Btn.interactable = ready;
            }
        }

        public void ShowGachaCeremony(List<GachaPullItem> items, bool isArtifactBanner, bool instantReveal = false)
        {
            if (_gachaModal == null || items == null || items.Count == 0) return;
            _gachaModal.SetActive(true);
            _gachaModal.transform.SetAsLastSibling();
            _gachaElapsed = 0f;
            _gachaFullyRevealed = instantReveal;

            bool hasLegend = false;
            bool hasFakeOut = false;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Rarity == Rarity.Legendary) hasLegend = true;
                if (items[i].FakeOutReversal) hasFakeOut = true;
            }

            _gachaBannerTxt.text = hasFakeOut
                ? "天命逆转  传奇名将降临"
                : (hasLegend ? "金光冲霄  无双传奇出世" : (isArtifactBanner ? "宝物玄匣  招贤礼成" : "名将卡匣  点将礼成"));
            _gachaBannerTxt.color = hasLegend ? ColGoldTrim : ColJadeBright;
            _gachaSubTxt.text = hasFakeOut
                ? "紫光骤裂化赤金！恭喜主公触发高光天命反转！"
                : $"本次共获 {items.Count} 项战利品，碎片已自动汇入牌库！";
            if (_gachaCloseBtnTxt != null)
                _gachaCloseBtnTxt.text = instantReveal ? "全部收入麾下" : "一键全翻";

            for (int i = 0; i < _gachaCards.Count; i++)
                if (_gachaCards[i].Go != null) Destroy(_gachaCards[i].Go);
            _gachaCards.Clear();

            int cols = items.Count == 1 ? 1 : 5;
            float cw = items.Count == 1 ? 320f : 162f;
            float ch = items.Count == 1 ? 380f : 232f;
            float gapX = 12f, gapY = 18f;

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                int r = i / cols;
                int c = i % cols;
                int rowCount = Math.Min(cols, items.Count - r * cols);
                float x = (c - (rowCount - 1) * 0.5f) * (cw + gapX);
                float y = items.Count == 1 ? 20f : (130f - r * (ch + gapY));

                string initSkin = (!instantReveal && it.FakeOutReversal) ? "ui_card_epic"
                                : (it.FakeOutReversal ? "ui_card_legend" : RarityCardSkin(it.Rarity));
                var card = MakeSlicedBox($"GItem_{i}", _gachaGridRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(x, y), new Vector2(cw, ch), initSkin);

                string spKey = it.CardId >= 0
                    ? MasterCatalog.GetCard(it.CardId).SpriteKey
                    : (it.ArtifactId >= 0 ? "Art/UI/Icons/" + MasterCatalog.Artifacts[it.ArtifactId].IconKey : "Art/UI/Icons/icon_scroll");
                var artGo = new GameObject("Art");
                artGo.transform.SetParent(card, false);
                var artRt = artGo.AddComponent<RectTransform>();
                artRt.anchorMin = artRt.anchorMax = artRt.pivot = new Vector2(0.5f, 1f);
                artRt.anchoredPosition = new Vector2(0, items.Count == 1 ? -30f : -14f);
                artRt.sizeDelta = items.Count == 1 ? new Vector2(210, 210) : new Vector2(106, 106);
                var artImg = artGo.AddComponent<Image>();
                artImg.sprite = GetArtSprite(spKey);
                artImg.preserveAspect = true;
                artImg.raycastTarget = false;

                string dispName = it.DisplayName ?? "";
                int dotIdx = dispName.IndexOf('·');
                if (items.Count > 1 && dotIdx > 0) dispName = dispName.Substring(0, dotIdx);
                var nTxt = MakeText("N", card, dispName, _heavyFont, items.Count == 1 ? 30 : 22, ColCreamText, TextAnchor.MiddleCenter);
                nTxt.rectTransform.anchorMin = new Vector2(0, 0); nTxt.rectTransform.anchorMax = new Vector2(1, 0);
                nTxt.rectTransform.pivot = new Vector2(0.5f, 0);
                nTxt.rectTransform.anchoredPosition = new Vector2(0, items.Count == 1 ? 62 : 46);
                nTxt.rectTransform.sizeDelta = new Vector2(-22, 44);
                AddShadowOutline(nTxt.gameObject, new Color(0.04f, 0.04f, 0.03f, 0.94f));

                string tagStr = (!instantReveal && it.FakeOutReversal) ? "史诗?"
                              : (it.FakeOutReversal ? "★逆转金" : (it.IsNewUnlock ? "★新解锁" : GameDefs.RarityName(it.Rarity)));
                Color tagCol = (!instantReveal && it.FakeOutReversal) ? RarityTextColor(Rarity.Epic)
                             : (it.FakeOutReversal ? ColGoldTrim : RarityTextColor(it.Rarity));
                var tTxt = MakeText("T", card, tagStr, _heavyFont, items.Count == 1 ? 24 : 22, tagCol, TextAnchor.MiddleCenter);
                tTxt.rectTransform.anchorMin = new Vector2(0, 0); tTxt.rectTransform.anchorMax = new Vector2(1, 0);
                tTxt.rectTransform.pivot = new Vector2(0.5f, 0);
                tTxt.rectTransform.anchoredPosition = new Vector2(0, 14);
                tTxt.rectTransform.sizeDelta = new Vector2(-20, 28);

                float revealAt = instantReveal ? 0f : (0.10f + i * 0.085f);
                if (!instantReveal) card.localScale = Vector3.zero;
                _gachaCards.Add(new GachaCardAnimUi
                {
                    Go = card.gameObject,
                    Rt = card,
                    FrameBg = card.GetComponent<Image>(),
                    TagTxt = tTxt,
                    Item = it,
                    RevealAt = revealAt,
                    FakeFlipAt = revealAt + 0.42f,
                    Popped = instantReveal,
                    FlippedGold = instantReveal || !it.FakeOutReversal,
                    BasePos = new Vector2(x, y),
                });
            }
        }

        public void RevealAllGachaInstant()
        {
            _gachaFullyRevealed = true;
            for (int i = 0; i < _gachaCards.Count; i++)
            {
                var c = _gachaCards[i];
                c.Popped = true;
                c.FlippedGold = true;
                if (c.Rt != null)
                {
                    c.Rt.localScale = Vector3.one;
                    c.Rt.anchoredPosition = c.BasePos;
                }
                if (c.FrameBg != null) c.FrameBg.sprite = GetUiSprite(RarityCardSkin(c.Item.Rarity));
                if (c.TagTxt != null)
                {
                    c.TagTxt.text = c.Item.FakeOutReversal ? "★逆转金" : (c.Item.IsNewUnlock ? "★新解锁" : GameDefs.RarityName(c.Item.Rarity));
                    c.TagTxt.color = RarityTextColor(c.Item.Rarity);
                }
            }
            if (_gachaCloseBtnTxt != null) _gachaCloseBtnTxt.text = "全部收入麾下";
        }

        void TickGachaCeremony(float dt)
        {
            if (_gachaModal == null || !_gachaModal.activeSelf || _gachaFullyRevealed) return;
            _gachaElapsed += dt;
            bool allDone = true;
            for (int i = 0; i < _gachaCards.Count; i++)
            {
                var c = _gachaCards[i];
                if (_gachaElapsed < c.RevealAt) { allDone = false; continue; }
                if (!c.Popped)
                {
                    c.Popped = true;
                    AudioManager.Instance?.PlayGachaRevealStep(i, c.Item.FakeOutReversal ? Rarity.Epic : c.Item.Rarity, false);
                }
                float age = _gachaElapsed - c.RevealAt;
                if (age < 0.22f)
                {
                    allDone = false;
                    float t = age / 0.22f;
                    float sc = t < 0.65f ? Mathf.Lerp(0.25f, 1.16f, t / 0.65f) : Mathf.Lerp(1.16f, 1.0f, (t - 0.65f) / 0.35f);
                    c.Rt.localScale = new Vector3(sc, sc, 1f);
                }
                else
                {
                    c.Rt.localScale = Vector3.one;
                }

                // 紫变金假翻震颤反转演出！
                if (!c.FlippedGold && c.Item.FakeOutReversal)
                {
                    allDone = false;
                    if (_gachaElapsed < c.FakeFlipAt)
                    {
                        float jx = Mathf.Sin(_gachaElapsed * 68f) * 6f;
                        c.Rt.anchoredPosition = c.BasePos + new Vector2(jx, 0f);
                    }
                    else
                    {
                        c.FlippedGold = true;
                        c.Rt.anchoredPosition = c.BasePos;
                        c.Rt.localScale = new Vector3(1.24f, 1.24f, 1f);
                        c.FrameBg.sprite = GetUiSprite("ui_card_legend");
                        c.TagTxt.text = "★逆转金";
                        c.TagTxt.color = ColGoldTrim;
                        AudioManager.Instance?.PlayGachaRevealStep(i, Rarity.Legendary, true);
                    }
                }
            }
            if (allDone)
            {
                _gachaFullyRevealed = true;
                if (_gachaCloseBtnTxt != null) _gachaCloseBtnTxt.text = "全部收入麾下";
            }
        }

        public void ShowTimedChestUnboxV10(RewardBundle rew, int tier, bool canDoubleAd)
        {
            if (_chestUnboxV10Modal == null || rew == null) return;
            _cu10Doubled = false;
            _chestUnboxV10Modal.SetActive(true);
            _chestUnboxV10Modal.transform.SetAsLastSibling();
            if (_cu10ChestIcon != null) _cu10ChestIcon.sprite = GetUiSprite(tier >= 2 ? "icon_chest_gold" : "icon_chest_wood");
            if (_cu10TitleTxt != null) _cu10TitleTxt.text = $"开启 {EconomyService.ChestTierName(tier)}";

            var cardDef = MasterCatalog.GetCard(rew.CardId >= 0 ? rew.CardId : 0);
            if (_cu10HeroFrame != null) _cu10HeroFrame.sprite = GetUiSprite(RarityCardSkin(cardDef.Rarity));
            if (_cu10HeroIcon != null) _cu10HeroIcon.sprite = GetArtSprite(cardDef.SpriteKey);
            if (_cu10HeroNameTxt != null) _cu10HeroNameTxt.text = $"★ 必出名将：【{cardDef.Name}】碎片 ×{Math.Max(1, rew.CardFragments)}";
            if (_cu10RewardsTxt != null)
                _cu10RewardsTxt.text = $"铜钱 +{rew.Coins:N0}   ·   木材 +{rew.Wood:N0}   ·   兵法残卷 +{rew.Scrolls:N0}";
            if (_cu10DoubleBtn != null)
            {
                _cu10DoubleBtn.gameObject.SetActive(canDoubleAd);
                _cu10DoubleBtn.interactable = canDoubleAd;
            }
        }

        public void MarkTimedChestDoubledV10(RewardBundle extra)
        {
            _cu10Doubled = true;
            if (_cu10DoubleBtn != null) _cu10DoubleBtn.interactable = false;
            if (_cu10RewardsTxt != null && extra != null)
                _cu10RewardsTxt.text = $"★ 已双倍翻倍！总计 铜钱 +{extra.Coins * 2:N0} · 木材 +{extra.Wood * 2:N0} · 残卷 +{extra.Scrolls * 2:N0}";
        }

        void BuildShopModal(RectTransform root)
        {
            _shopModal = MakePanel("V10ShopModal", root, new Color(0.03f, 0.06f, 0.06f, 0.88f));
            StretchModalBackdrop(_shopModal.GetComponent<RectTransform>());

            var box = MakeSlicedBox("ShopBox", _shopModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(986, 1540), "ui_panel_modal");

            var ribbon = MakeSlicedBox("ShopRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, 34), new Vector2(780, 124), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "军需坊市  招贤阁", _brushFont, 58, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(600, 80);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseShopX", box, new Vector2(-18, -18), () => _shopModal.SetActive(false));

            // 1. 顶部 3 货币条（铜钱 / 玉璧 / 残卷）
            Text MakeResPill(string n, float x, string iconKey, Color col)
            {
                var p = MakeSlicedBox(n, box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, -108), new Vector2(280, 56), "ui_pill_gold");
                MakeIcon("I", p, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(38, 38), iconKey);
                var t = MakeText("V", p, "0", _heavyFont, 25, col, TextAnchor.MiddleLeft);
                t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = new Vector2(60, 2); t.rectTransform.offsetMax = new Vector2(-10, 2);
                return t;
            }
            _shopResCoinsTxt   = MakeResPill("ShCoins", -298f, "icon_coin", ColGoldTrim);
            _shopResJadeTxt    = MakeResPill("ShJade",     0f, "icon_jade", ColJadeBright);
            _shopResScrollsTxt = MakeResPill("ShScr",    298f, "icon_scroll", ColCreamText);

            // 2. 每日观影 1/3/6/9 阶梯宝箱栏（破除 60% 零广多数！）
            var adZone = MakeSlicedBox("AdMilestoneZone", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -176), new Vector2(900, 206), "ui_panel_parchment_inner");
            _shopAdCountTxt = MakeText("AdCnt", adZone, "今日观礼进度：0 / 9 次", _heavyFont, 24, ColDarkInk, TextAnchor.MiddleLeft);
            _shopAdCountTxt.rectTransform.anchorMin = new Vector2(0, 1); _shopAdCountTxt.rectTransform.anchorMax = new Vector2(1, 1);
            _shopAdCountTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _shopAdCountTxt.rectTransform.anchoredPosition = new Vector2(0, -14); _shopAdCountTxt.rectTransform.sizeDelta = new Vector2(-44, 34);

            _adMilestoneUis.Clear();
            for (int i = 0; i < 4; i++)
            {
                int tierIdx = i;
                float x = (i - 1.5f) * 210f;
                var card = MakeSlicedBox($"AdTier_{i}", adZone, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                    new Vector2(x, 18), new Vector2(194, 134), "ui_card_mahogany");
                var btn = card.gameObject.AddComponent<Button>();
                ApplyCrispButtonColors(btn);
                card.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() => OnClaimAdMilestone?.Invoke(tierIdx));
                MakeIcon("CI", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(52, 52), i == 0 || i == 3 ? "icon_chest_gold" : "icon_chest_wood");
                var tt = MakeText("TT", card, $"{MasterCatalog.DailyAdMilestones[i]}次礼", _heavyFont, 22, ColCreamText, TextAnchor.MiddleCenter);
                tt.rectTransform.anchoredPosition = new Vector2(0, -10); tt.rectTransform.sizeDelta = new Vector2(174, 28);
                AddShadowOutline(tt.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.92f));
                var st = MakeText("ST", card, "0/1", _heavyFont, 21, ColGoldTrim, TextAnchor.MiddleCenter);
                st.rectTransform.anchoredPosition = new Vector2(0, -38); st.rectTransform.sizeDelta = new Vector2(174, 28);
                AddShadowOutline(st.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.92f));
                _adMilestoneUis.Add(new AdMilestoneUi { Bg = card.GetComponent<Image>(), TierTxt = tt, StateTxt = st, Btn = btn });
            }

            // 3. 每日精选 6 格碎片货架 + 刷新按钮
            var shelfLbl = MakeText("ShelfLbl", box, "每日精选名将碎片（首格每日免单）", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleLeft);
            shelfLbl.rectTransform.anchorMin = shelfLbl.rectTransform.anchorMax = shelfLbl.rectTransform.pivot = new Vector2(0, 1);
            shelfLbl.rectTransform.anchoredPosition = new Vector2(46, -396); shelfLbl.rectTransform.sizeDelta = new Vector2(540, 40);

            _shopRefreshBtn = MakeArtButton("ShopRefBtn", box, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-42, -390), new Vector2(268, 58), UiBtnStyle.Jade, "观礼换货 (3/3)", 22, out _shopRefreshBtnTxt);
            _shopRefreshBtn.onClick.AddListener(() => OnRefreshShopAd?.Invoke());

            _shopSlotUis.Clear();
            for (int i = 0; i < 6; i++)
            {
                int slotIdx = i;
                int row = i / 3;
                int col = i % 3;
                float x = (col - 1) * 298f;
                float y = -462f - row * 268f;
                var card = MakeSlicedBox($"ShopSlot_{i}", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(x, y), new Vector2(282, 250), "ui_card_jade");
                var btn = card.gameObject.AddComponent<Button>();
                card.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() => OnBuyShopSlot?.Invoke(slotIdx));

                var portGo = new GameObject("Port");
                portGo.transform.SetParent(card, false);
                var prt = portGo.AddComponent<RectTransform>();
                prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 1);
                prt.anchoredPosition = new Vector2(0, -16); prt.sizeDelta = new Vector2(118, 118);
                var pImg = portGo.AddComponent<Image>(); pImg.preserveAspect = true; pImg.raycastTarget = false;

                var nt = MakeText("N", card, "名将", _heavyFont, 24, ColCreamText, TextAnchor.MiddleCenter);
                nt.rectTransform.anchoredPosition = new Vector2(0, -18); nt.rectTransform.sizeDelta = new Vector2(256, 32);
                AddShadowOutline(nt.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.94f));

                var ft = MakeText("F", card, "碎片 ×5", _heavyFont, 21, new Color(0.90f, 0.96f, 0.92f, 1f), TextAnchor.MiddleCenter);
                ft.rectTransform.anchoredPosition = new Vector2(0, -48); ft.rectTransform.sizeDelta = new Vector2(250, 28);
                AddShadowOutline(ft.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.88f));

                var pt = MakeText("P", card, "200 铜钱", _heavyFont, 24, ColGoldTrim, TextAnchor.MiddleCenter);
                pt.rectTransform.anchoredPosition = new Vector2(0, -80); pt.rectTransform.sizeDelta = new Vector2(250, 32);
                AddShadowOutline(pt.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.94f));

                var dBadge = MakeSlicedBox("Disc", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -14), new Vector2(78, 32), "ui_btn_crimson");
                dBadge.GetComponent<Image>().raycastTarget = false;
                var dt = MakeText("DT", dBadge, "7折", _heavyFont, 19, Color.white, TextAnchor.MiddleCenter);
                StretchFull(dt.rectTransform);
                AddShadowOutline(dt.gameObject, new Color(0.10f, 0.02f, 0.02f, 0.90f));

                var mask = MakePanel("SoldMask", card, new Color(0.03f, 0.05f, 0.05f, 0.58f));
                StretchFull(mask.GetComponent<RectTransform>());
                mask.SetActive(false);

                _shopSlotUis.Add(new ShopSlotUi
                {
                    FrameBg = card.GetComponent<Image>(), Portrait = pImg,
                    NameTxt = nt, FragTxt = ft, PriceTxt = pt,
                    DiscountBadge = dBadge.gameObject, DiscountTxt = dt, SoldMask = mask, Btn = btn
                });
            }

            // 4. 底部招贤双卡匣区（名将卡匣 + 宝物玄匣，均支持 单抽 80 / 10连 720 吞吐阀！）
            var gachaZone = MakeSlicedBox("GachaZone", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 34), new Vector2(900, 446), "ui_panel_parchment_inner");

            _shopPityTxt = MakeText("Pity", gachaZone, "招贤保底：再抽 10 次必出史诗 · 25 次必出传奇！", _heavyFont, 23, new Color(0.56f, 0.16f, 0.10f, 1f), TextAnchor.MiddleCenter);
            _shopPityTxt.rectTransform.anchorMin = new Vector2(0, 1); _shopPityTxt.rectTransform.anchorMax = new Vector2(1, 1);
            _shopPityTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _shopPityTxt.rectTransform.anchoredPosition = new Vector2(0, -14); _shopPityTxt.rectTransform.sizeDelta = new Vector2(-36, 36);

            void BuildBannerCard(float x, string title, string sub, string iconKey, bool isArt)
            {
                var bc = MakeSlicedBox(isArt ? "BannerArt" : "BannerHero", gachaZone, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                    new Vector2(x, 22), new Vector2(424, 366), isArt ? "ui_card_epic" : "ui_card_legend");
                ApplyGoldSheen(bc.GetComponent<Image>());
                MakeIcon("BI", bc, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(158, 158), iconKey);
                var bt = MakeText("BT", bc, title, _heavyFont, 31, ColCreamText, TextAnchor.MiddleCenter);
                bt.rectTransform.anchoredPosition = new Vector2(0, -4); bt.rectTransform.sizeDelta = new Vector2(390, 40);
                AddShadowOutline(bt.gameObject, new Color(0.06f, 0.03f, 0.02f, 0.96f));
                var bs = MakeText("BS", bc, sub, _boldFont, 20, new Color(0.96f, 0.96f, 0.90f, 1f), TextAnchor.MiddleCenter);
                bs.rectTransform.anchoredPosition = new Vector2(0, -40); bs.rectTransform.sizeDelta = new Vector2(392, 38);

                var b1 = MakeArtButton("Pull1", bc, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-98, 18), new Vector2(182, 74), UiBtnStyle.Slate, "单抽 80玉", 22, out _);
                b1.onClick.AddListener(() => OnGachaPull?.Invoke(isArt, 1));
                var b10 = MakeArtButton("Pull10", bc, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(98, 18), new Vector2(186, 74), UiBtnStyle.Gold, "十连 720玉", 22, out _);
                ApplyGoldSheen(b10.GetComponent<Image>());
                b10.onClick.AddListener(() => OnGachaPull?.Invoke(isArt, 10));
            }
            BuildBannerCard(-218f, "三国名将卡匣", "必得武将碎片 · 概率出吕布/周瑜/赵云", "icon_gacha_hero_pack", false);
            BuildBannerCard( 218f, "上古宝物玄匣", "抽取 6 大传奇宝物与海量兵法残卷", "icon_gacha_artifact_pack", true);

            _shopModal.SetActive(false);
        }

        void BuildGachaCeremonyModal(RectTransform root)
        {
            _gachaModal = MakePanel("GachaCeremonyModal", root, new Color(0.02f, 0.04f, 0.05f, 0.93f));
            StretchModalBackdrop(_gachaModal.GetComponent<RectTransform>());

            var box = MakeSlicedBox("GachaBox", _gachaModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(968, 960), "ui_panel_modal");

            _gachaBannerTxt = MakeText("GBanner", box, "点将礼成", _brushFont, 56, ColGoldTrim, TextAnchor.MiddleCenter);
            _gachaBannerTxt.rectTransform.anchorMin = _gachaBannerTxt.rectTransform.anchorMax = _gachaBannerTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _gachaBannerTxt.rectTransform.anchoredPosition = new Vector2(0, -42); _gachaBannerTxt.rectTransform.sizeDelta = new Vector2(880, 72);
            AddShadowOutline(_gachaBannerTxt.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));

            _gachaSubTxt = MakeText("GSub", box, "", _heavyFont, 25, ColCreamText, TextAnchor.MiddleCenter);
            _gachaSubTxt.rectTransform.anchorMin = _gachaSubTxt.rectTransform.anchorMax = _gachaSubTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _gachaSubTxt.rectTransform.anchoredPosition = new Vector2(0, -118); _gachaSubTxt.rectTransform.sizeDelta = new Vector2(860, 40);

            var gridGo = new GameObject("GachaGrid");
            gridGo.transform.SetParent(box, false);
            _gachaGridRoot = gridGo.AddComponent<RectTransform>();
            _gachaGridRoot.anchorMin = _gachaGridRoot.anchorMax = _gachaGridRoot.pivot = new Vector2(0.5f, 0.5f);
            _gachaGridRoot.anchoredPosition = new Vector2(0, -18); _gachaGridRoot.sizeDelta = new Vector2(900, 560);

            _gachaCloseBtn = MakeArtButton("GachaOkBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 42), new Vector2(460, 92), UiBtnStyle.Gold, "全部收入麾下", 32, out _gachaCloseBtnTxt);
            _gachaCloseBtn.onClick.AddListener(() =>
            {
                if (!_gachaFullyRevealed) RevealAllGachaInstant();
                else _gachaModal.SetActive(false);
            });
            _gachaModal.SetActive(false);
        }

        void BuildTimedChestUnboxV10Modal(RectTransform root)
        {
            _chestUnboxV10Modal = MakePanel("TimedChestUnboxV10Modal", root, new Color(0.02f, 0.05f, 0.05f, 0.90f));
            StretchModalBackdrop(_chestUnboxV10Modal.GetComponent<RectTransform>());

            var box = MakeSlicedBox("CU10Box", _chestUnboxV10Modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(880, 960), "ui_panel_modal");

            var rib = MakeSlicedBox("CU10Rib", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 32), new Vector2(720, 120), "ui_banner_ribbon");
            _cu10TitleTxt = MakeText("T", rib, "开启鎏金军匣", _brushFont, 54, ColGoldTrim, TextAnchor.MiddleCenter);
            _cu10TitleTxt.rectTransform.anchoredPosition = new Vector2(0, 8); _cu10TitleTxt.rectTransform.sizeDelta = new Vector2(560, 76);
            AddShadowOutline(_cu10TitleTxt.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));

            _cu10ChestIcon = MakeIcon("ChestIco", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(148, 148), "icon_chest_gold");

            var heroZone = MakeSlicedBox("HeroRewZone", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, 62), new Vector2(760, 290), "ui_panel_parchment_inner");
            var hFrame = MakeSlicedBox("HFrame", heroZone, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(176, 176), "ui_card_epic");
            _cu10HeroFrame = hFrame.GetComponent<Image>();
            var hArtGo = new GameObject("HArt"); hArtGo.transform.SetParent(hFrame, false); StretchFull(hArtGo.AddComponent<RectTransform>(), 14f);
            _cu10HeroIcon = hArtGo.AddComponent<Image>(); _cu10HeroIcon.preserveAspect = true; _cu10HeroIcon.raycastTarget = false;
            _cu10HeroNameTxt = MakeText("HName", heroZone, "★ 必出名将碎片", _heavyFont, 27, ColDarkInk, TextAnchor.MiddleCenter);
            _cu10HeroNameTxt.rectTransform.anchorMin = new Vector2(0, 0); _cu10HeroNameTxt.rectTransform.anchorMax = new Vector2(1, 0); _cu10HeroNameTxt.rectTransform.pivot = new Vector2(0.5f, 0);
            _cu10HeroNameTxt.rectTransform.anchoredPosition = new Vector2(0, 22); _cu10HeroNameTxt.rectTransform.sizeDelta = new Vector2(-32, 42);

            var resBar = MakeSlicedBox("CU10ResBar", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, -138), new Vector2(760, 82), "ui_card_jade");
            _cu10RewardsTxt = MakeText("R", resBar, "铜钱 +500 · 木材 +200 · 残卷 +30", _heavyFont, 25, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_cu10RewardsTxt.rectTransform, 14f);

            _cu10DoubleBtn = MakeArtButton("CU10DoubleBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 148), new Vector2(720, 96), UiBtnStyle.Gold, "★ 观礼双倍全部战利品 (2×) ★", 30, out _);
            _cu10DoubleBtn.onClick.AddListener(() => { if (!_cu10Doubled) OnDoubleLastChestAd?.Invoke(); });

            var okBtn = MakeArtButton("CU10OkBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 42), new Vector2(420, 84), UiBtnStyle.Jade, "收入军库", 28, out _);
            okBtn.onClick.AddListener(() => _chestUnboxV10Modal.SetActive(false));
            _chestUnboxV10Modal.SetActive(false);
        }
    }
}
