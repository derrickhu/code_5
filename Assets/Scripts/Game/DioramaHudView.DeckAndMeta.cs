using System;
using System.Collections.Generic;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》v0.4.0 外围养成与局内指南旗舰弹窗模块：
    /// 1. 阵容牌库与卡牌详情升级弹窗（对标《占城大师》6 卡完整升级闭环：花金币升 Lv.1→10，实时提战力与局内攻血！）；
    /// 2. 九州领地 24 格开荒弹窗（花木材拓土，清晰呈现永久光环收益）；
    /// 3. 局内官方 6 档概率与「合营 2★」兵书指南弹窗（1:1 对标《占城大师》指南）；
    /// 4. 战利品军匣开箱庆贺弹窗（木匣 / 玉匣 / 鎏金虎符匣）。
    /// </summary>
    public sealed partial class DioramaHudView
    {
        public event Action<int> OnUpgradeCard;
        public event Action<int> OnOpenChest;

        // 牌库网格与卡牌详情弹窗
        GameObject _deckModal;
        Text _deckCoinsTxt, _deckPowerTxt;
        readonly List<DeckGridCardUi> _deckCards = new List<DeckGridCardUi>();

        GameObject _cardDetailModal;
        Image _cdFrameBg, _cdArtImg, _cdLvFillImg;
        Text _cdNameTxt, _cdRarityTxt, _cdLvTxt, _cdDescTxt, _cdPowerPreviewTxt;
        Text _cdStatLbl1, _cdStatLbl2, _cdStatLbl3, _cdStatLbl4, _cdStatLbl5, _cdStatLbl6;
        Text _cdStatVal1, _cdStatVal2, _cdStatVal3, _cdStatVal4, _cdStatVal5, _cdStatVal6;
        Button _cdUpgradeBtn;
        Text _cdUpgradeBtnTxt;
        int _detailCardIdx;

        // 九州领地弹窗
        GameObject _terrModal;
        Text _tmProgressTxt, _tmWoodTxt, _tmAuraTxt, _tmBtnTxt;
        Image _tmFillImg;
        Button _tmUnlockBtn;

        // 局内官方概率指南弹窗
        GameObject _guideModal;

        // 军匣开箱奖励弹窗
        GameObject _chestModal;
        Image _chestRewardIcon;
        Text _chestRewardTitle, _chestRewardBody;

        sealed class DeckGridCardUi
        {
            public Image Bg;
            public Image Portrait;
            public Image LvFill;
            public Text NameTxt;
            public Text LvTxt;
            public Text CostTxt;
            public GameObject ReadyDot;
        }

        void BuildDeckAndMetaModals(RectTransform root)
        {
            BuildDeckModal(root);
            BuildCardDetailModal(root);
            BuildTerritoryModal(root);
            BuildGuideModal(root);
            BuildChestRewardModal(root);
        }

        public void HideAllMetaModals()
        {
            if (_deckModal != null) _deckModal.SetActive(false);
            if (_cardDetailModal != null) _cardDetailModal.SetActive(false);
            if (_terrModal != null) _terrModal.SetActive(false);
            if (_guideModal != null) _guideModal.SetActive(false);
            if (_chestModal != null) _chestModal.SetActive(false);
        }

        public void ShowDeckModal(PlayerProgress prog)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            _deckModal.SetActive(true);
            RefreshDeckModal(prog);
        }

        public void RefreshDeckModal(PlayerProgress prog)
        {
            if (prog == null) return;
            prog.EnsureInitialized();
            if (_deckCoinsTxt != null) _deckCoinsTxt.text = $"金币 {prog.Coins}";
            if (_deckPowerTxt != null) _deckPowerTxt.text = $"全军战力 {prog.Power}";

            for (int i = 0; i < _deckCards.Count && i < GameDefs.DeckCards.Length; i++)
            {
                var def = GameDefs.DeckCards[i];
                var ui = _deckCards[i];
                int lv = prog.GetCardLevel(i);
                int cost = prog.GetCardUpgradeCost(i);
                bool canUp = prog.CanUpgradeCard(i);

                ui.Bg.sprite = GetUiSprite(RarityCardSkin(def.Rarity));
                ui.Portrait.sprite = GetArtSprite(def.SpriteKey);
                ui.NameTxt.text = def.Name;
                ui.LvTxt.text = $"Lv.{lv} / 10";
                if (ui.LvFill != null)
                    ui.LvFill.fillAmount = Mathf.Clamp(lv / 10f, 0.18f, 1f);
                ui.CostTxt.text = lv >= 10 ? "已满级" : (canUp ? $"↑ 可升 ({cost}币)" : $"需 {cost} 金币");
                ui.CostTxt.color = canUp ? ColGoldTrim : new Color(0.84f, 0.88f, 0.86f, 0.92f);
                if (ui.ReadyDot != null) ui.ReadyDot.SetActive(canUp);
            }

            if (_cardDetailModal != null && _cardDetailModal.activeSelf)
                RefreshCardDetail(prog, _detailCardIdx);
        }

        public void ShowCardDetail(PlayerProgress prog, int cardIdx)
        {
            _detailCardIdx = Mathf.Clamp(cardIdx, 0, GameDefs.DeckCards.Length - 1);
            _cardDetailModal.SetActive(true);
            RefreshCardDetail(prog, _detailCardIdx);
        }

        void RefreshCardDetail(PlayerProgress prog, int cardIdx)
        {
            var def = GameDefs.DeckCards[cardIdx];
            int lv = prog.GetCardLevel(cardIdx);
            int cost = prog.GetCardUpgradeCost(cardIdx);
            bool canUp = prog.CanUpgradeCard(cardIdx);

            _cdFrameBg.sprite = GetUiSprite(RarityCardSkin(def.Rarity));
            _cdArtImg.sprite = GetArtSprite(def.SpriteKey);
            _cdNameTxt.text = def.Name;
            _cdRarityTxt.text = def.RoleTag;
            _cdRarityTxt.color = RarityTextColor(def.Rarity);
            _cdLvTxt.text = $"等级 Lv.{lv} / 10";
            if (_cdLvFillImg != null)
                _cdLvFillImg.fillAmount = Mathf.Clamp(lv / 10f, 0.18f, 1f);
            _cdDescTxt.text = def.Desc;
            if (_cdPowerPreviewTxt != null)
                _cdPowerPreviewTxt.text = lv >= 10 ? "★ 已修炼至满级巅峰" : $"★ 升级立涨全军战力  +65   (攻血同步提升)";

            if (def.IsGranary)
            {
                int payout = GameDefs.GranaryBasePayout + (lv - 1) / 2;
                int bldHp = Mathf.RoundToInt(2100f * (1f + (lv - 1) * 0.05f));
                SetStatTile(_cdStatLbl1, _cdStatVal1, "建筑血量", $"{bldHp}  <color=#138A4B>+105</color>");
                SetStatTile(_cdStatLbl2, _cdStatVal2, "产金周期", $"{GameDefs.GranaryCycleSec:F1} 秒");
                SetStatTile(_cdStatLbl3, _cdStatVal3, "单次产金", $"+{payout} 金");
                SetStatTile(_cdStatLbl4, _cdStatVal4, "每秒增速", $"+{payout / GameDefs.GranaryCycleSec:F1}/秒");
                SetStatTile(_cdStatLbl5, _cdStatVal5, "战术定位", "后排滚雪球");
                SetStatTile(_cdStatLbl6, _cdStatVal6, "连城护甲", "减伤 32%");
            }
            else if (def.IsTower)
            {
                float m = 1f + (lv - 1) * 0.06f;
                SetStatTile(_cdStatLbl1, _cdStatVal1, "箭塔血量", $"{Mathf.RoundToInt(2040f * m)}  <color=#138A4B>+122</color>");
                SetStatTile(_cdStatLbl2, _cdStatVal2, "射击间隔", "1.55 秒");
                SetStatTile(_cdStatLbl3, _cdStatVal3, "弩箭伤害", $"{Mathf.RoundToInt(30f * m)}  <color=#138A4B>+2</color>");
                SetStatTile(_cdStatLbl4, _cdStatVal4, "警戒射程", "3.85 格");
                SetStatTile(_cdStatLbl5, _cdStatVal5, "战术定位", "前线守备塔");
                SetStatTile(_cdStatLbl6, _cdStatVal6, "连城护甲", "减伤 32%");
            }
            else
            {
                var u = GameDefs.Units[def.UnitKind];
                float m = 1f + (lv - 1) * 0.05f;
                int hp = Mathf.RoundToInt(u.MaxHp * m);
                int atk = Mathf.RoundToInt(u.Attack * m);
                int bhp = Mathf.RoundToInt(u.BuildingHp * m);
                SetStatTile(_cdStatLbl1, _cdStatVal1, "兵营血量", $"{bhp}  <color=#138A4B>+{Mathf.RoundToInt(u.BuildingHp * 0.05f)}</color>");
                SetStatTile(_cdStatLbl2, _cdStatVal2, "出兵间隔", $"{u.SpawnInterval:F1} 秒");
                SetStatTile(_cdStatLbl3, _cdStatVal3, "单位攻击", $"{atk}  <color=#138A4B>+{Mathf.Max(1, Mathf.RoundToInt(u.Attack * 0.05f))}</color>");
                SetStatTile(_cdStatLbl4, _cdStatVal4, "单位血量", $"{hp}  <color=#138A4B>+{Mathf.RoundToInt(u.MaxHp * 0.05f)}</color>");
                SetStatTile(_cdStatLbl5, _cdStatVal5, "行军速度", $"{u.MoveSpeed:F2} 格/秒");
                SetStatTile(_cdStatLbl6, _cdStatVal6, "攻击范围", $"{u.AttackRange:F2} 格");
            }

            _cdUpgradeBtn.interactable = canUp;
            _cdUpgradeBtnTxt.text = lv >= 10 ? "已达最高等级" : (canUp ? $"    立即升级 Lv.{lv + 1}（{cost}币）" : $"    金币不足（需 {cost} 币）");
        }

        static void SetStatTile(Text lbl, Text val, string title, string value)
        {
            if (lbl != null) lbl.text = title;
            if (val != null) val.text = value;
        }

        public void ShowTerritoryModal(PlayerProgress prog)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            _terrModal.SetActive(true);
            RefreshTerritoryModal(prog);
        }

        public void RefreshTerritoryModal(PlayerProgress prog)
        {
            if (prog == null) return;
            int unlocked = prog.TerritoryTilesUnlocked;
            int atkPct = Mathf.RoundToInt((prog.TerritoryAtkMultiplier - 1f) * 100f);
            int cost = prog.NextTerritoryWoodCost;
            _tmProgressTxt.text = $"九州六边形领地：{unlocked} / 24 格";
            _tmWoodTxt.text = $"当前木材：{prog.Wood}";
            _tmAuraTxt.text = $"永久实战光环：全军攻血 +{atkPct}%  ·  开局军饷 +{prog.TerritoryGoldBonus}  ·  粮仓加成 +{unlocked / 3}";
            _tmFillImg.rectTransform.anchorMax = new Vector2(Mathf.Clamp(unlocked / 24f, 0.04f, 1f), 1f);
            bool can = unlocked < 24 && prog.Wood >= cost;
            _tmUnlockBtn.interactable = can;
            _tmBtnTxt.text = unlocked >= 24 ? "九州一统 · 领地圆满" : (can ? $"拓土开荒（消耗 {cost} 木材）" : $"木材不足（需 {cost} 木）");
        }

        public void ShowGuideModal()
        {
            HideAllPvpModals();
            HideAllMetaModals();
            _guideModal.SetActive(true);
        }

        public void ShowChestRewardModal(string chestName, int coins, int wood, bool isGold)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            _chestModal.SetActive(true);
            _chestRewardIcon.sprite = GetUiSprite(isGold ? "icon_chest_gold" : "icon_chest_wood");
            _chestRewardTitle.text = $"开启【{chestName}】";
            _chestRewardBody.text = $"获得军资金币  +{coins}\n获得筑城木材  +{wood}\n\n快前往【阵容牌库】升级名将，战力飙升！";
        }

        // ==================== 构建五大外围/指南标准化 Style A 弹窗 ====================

        void BuildDeckModal(RectTransform root)
        {
            _deckModal = MakePanel("DeckModal", root, new Color(0.04f, 0.07f, 0.07f, 0.86f));
            var mrt = _deckModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("DeckBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(972, 1220), "ui_panel_modal");

            var ribbon = MakeSlicedBox("DeckRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(780, 126), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "蜀汉阵容牌库", _brushFont, 60, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8);
            hdr.rectTransform.sizeDelta = new Vector2(540, 84);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));
            MakeCloseButton("CloseDeckX", box, new Vector2(-18, -18), () => _deckModal.SetActive(false));

            // 顶部资源状态条（金币 + 全军战力）
            var coinPill = MakeSlicedBox("CoinBar", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-216, -112), new Vector2(400, 62), "ui_pill_gold");
            MakeIcon("CIco", coinPill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(42, 42), "icon_coin");
            _deckCoinsTxt = MakeText("CTxt", coinPill, "金币 360", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleLeft);
            _deckCoinsTxt.rectTransform.anchorMin = Vector2.zero; _deckCoinsTxt.rectTransform.anchorMax = Vector2.one;
            _deckCoinsTxt.rectTransform.offsetMin = new Vector2(68, 2); _deckCoinsTxt.rectTransform.offsetMax = new Vector2(-14, 2);

            var powPill = MakeSlicedBox("PowBar", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(216, -112), new Vector2(400, 62), "ui_pill_tag");
            MakeIcon("PIco", powPill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(42, 42), "icon_swords_vs");
            _deckPowerTxt = MakeText("PTxt", powPill, "全军战力 1200", _heavyFont, 26, ColJadeBright, TextAnchor.MiddleLeft);
            _deckPowerTxt.rectTransform.anchorMin = Vector2.zero; _deckPowerTxt.rectTransform.anchorMax = Vector2.one;
            _deckPowerTxt.rectTransform.offsetMin = new Vector2(68, 2); _deckPowerTxt.rectTransform.offsetMax = new Vector2(-14, 2);

            var tip = MakeText("DeckTip", box, "点击任意卡牌查看详情并消耗金币升级，实时增强实战攻血！", _boldFont, 23, ColCreamText, TextAnchor.MiddleCenter);
            tip.rectTransform.anchorMin = tip.rectTransform.anchorMax = tip.rectTransform.pivot = new Vector2(0.5f, 1);
            tip.rectTransform.anchoredPosition = new Vector2(0, -186);
            tip.rectTransform.sizeDelta = new Vector2(860, 38);

            // 2 行 × 3 列 稀有度瓷釉卡牌阵
            _deckCards.Clear();
            for (int i = 0; i < GameDefs.DeckCards.Length; i++)
            {
                int idx = i;
                int row = i / 3;
                int col = i % 3;
                float x = (col - 1) * 292f;
                float y = 178f - row * 384f;

                var def = GameDefs.DeckCards[i];
                var card = MakeSlicedBox($"DeckCard_{i}", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(272, 356), RarityCardSkin(def.Rarity));
                var btn = card.gameObject.AddComponent<Button>();
                card.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() =>
                {
                    AudioManager.Instance?.Play("sfx_click", 0.7f);
                    OnUpgradeCard?.Invoke(-(idx + 1)); // 负数约定：打开卡牌详情页
                });

                var roleTag = MakeText("Role", card, def.RoleTag, _boldFont, 20, def.Rarity == Rarity.Legendary ? ColCreamText : RarityTextColor(def.Rarity), TextAnchor.MiddleCenter);
                roleTag.rectTransform.anchoredPosition = new Vector2(0, 144);
                roleTag.rectTransform.sizeDelta = new Vector2(236, 30);
                var rOutl = roleTag.gameObject.AddComponent<Outline>();
                rOutl.effectColor = new Color(0.06f, 0.03f, 0.02f, 0.94f);
                rOutl.effectDistance = new Vector2(1.5f, -1.5f);

                var portGo = new GameObject("Art");
                portGo.transform.SetParent(card, false);
                var prt = portGo.AddComponent<RectTransform>();
                prt.anchoredPosition = new Vector2(0, 38);
                prt.sizeDelta = new Vector2(174, 174);
                var pImg = portGo.AddComponent<Image>();
                pImg.sprite = GetArtSprite(def.SpriteKey);
                pImg.preserveAspect = true;
                pImg.raycastTarget = false;

                var nameTxt = MakeText("Name", card, def.Name, _heavyFont, 29, ColCreamText, TextAnchor.MiddleCenter);
                nameTxt.rectTransform.anchoredPosition = new Vector2(0, -54);
                nameTxt.rectTransform.sizeDelta = new Vector2(246, 36);
                AddShadowOutline(nameTxt.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.95f));

                var lvTxt = MakeText("Lv", card, "Lv.1 / 10", _boldFont, 20, ColJadeBright, TextAnchor.MiddleCenter);
                lvTxt.rectTransform.anchoredPosition = new Vector2(0, -84);
                lvTxt.rectTransform.sizeDelta = new Vector2(236, 26);

                var lvTrack = MakeSlicedBox("LvTrack", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -106), new Vector2(198, 16), "ui_bar_track");
                var lfGo = new GameObject("LvFill");
                lfGo.transform.SetParent(lvTrack, false);
                StretchFull(lfGo.AddComponent<RectTransform>(), 2f);
                var lvFillImg = lfGo.AddComponent<Image>();
                lvFillImg.sprite = GetUiSprite("ui_bar_fill_jade");
                lvFillImg.type = Image.Type.Filled;
                lvFillImg.fillMethod = Image.FillMethod.Horizontal;
                lvFillImg.fillAmount = 0.18f;

                var costTxt = MakeText("Cost", card, "↑ 可升 (80币)", _heavyFont, 21, ColGoldTrim, TextAnchor.MiddleCenter);
                costTxt.rectTransform.anchoredPosition = new Vector2(0, -134);
                costTxt.rectTransform.sizeDelta = new Vector2(246, 28);
                AddShadowOutline(costTxt.gameObject, new Color(0.06f, 0.03f, 0.02f, 0.90f));

                var dot = MakeSlicedBox("ReadyDot", card, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-22, -22), new Vector2(36, 36), "ui_btn_gold");
                dot.GetComponent<Image>().raycastTarget = false;
                var dotTxt = MakeText("Up", dot, "↑", _heavyFont, 22, ColDarkInk, TextAnchor.MiddleCenter);
                StretchFull(dotTxt.rectTransform);

                _deckCards.Add(new DeckGridCardUi
                {
                    Bg = card.GetComponent<Image>(),
                    Portrait = pImg,
                    LvFill = lvFillImg,
                    NameTxt = nameTxt,
                    LvTxt = lvTxt,
                    CostTxt = costTxt,
                    ReadyDot = dot.gameObject
                });
            }

            var closeBtn = MakeArtButton("CloseDeckBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 42), new Vector2(400, 88), UiBtnStyle.Jade, "返回大厅", 30, out _);
            closeBtn.onClick.AddListener(() => _deckModal.SetActive(false));
            _deckModal.SetActive(false);
        }

        void BuildCardDetailModal(RectTransform root)
        {
            _cardDetailModal = MakePanel("CardDetailModal", root, new Color(0.03f, 0.06f, 0.06f, 0.88f));
            var mrt = _cardDetailModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            // v0.7.0 顶级商业化卡牌详情窗（340px 破框名将 + 等级进度条 + 暖象牙内嵌展柜 + 6 枚定制发光属性图标 + 战力实时增幅预告！）
            var box = MakeSlicedBox("CdBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -68), new Vector2(952, 1140), "ui_panel_modal");
            MakeCloseButton("CloseCdX", box, new Vector2(-18, -18), () => _cardDetailModal.SetActive(false));

            var frame = MakeSlicedBox("ArtHalo", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 68), new Vector2(292, 292), "ui_card_legend");
            _cdFrameBg = frame.GetComponent<Image>();
            var artGo = new GameObject("Art");
            artGo.transform.SetParent(frame, false);
            var artRt = artGo.AddComponent<RectTransform>();
            artRt.anchoredPosition = new Vector2(0, 14);
            artRt.sizeDelta = new Vector2(334, 334);
            _cdArtImg = artGo.AddComponent<Image>();
            _cdArtImg.preserveAspect = true;
            _cdArtImg.raycastTarget = false;

            _cdNameTxt = MakeText("CdName", box, "武圣关羽", _brushFont, 72, ColGoldTrim, TextAnchor.MiddleCenter);
            _cdNameTxt.rectTransform.anchoredPosition = new Vector2(0, 356);
            _cdNameTxt.rectTransform.sizeDelta = new Vector2(680, 86);
            AddShadowOutline(_cdNameTxt.gameObject, new Color(0.06f, 0.03f, 0.02f, 0.96f));

            _cdRarityTxt = MakeText("CdRar", box, "史诗·猛将", _heavyFont, 27, ColGoldTrim, TextAnchor.MiddleRight);
            _cdRarityTxt.rectTransform.anchoredPosition = new Vector2(-232, 294);
            _cdRarityTxt.rectTransform.sizeDelta = new Vector2(230, 36);

            _cdLvTxt = MakeText("CdLv", box, "等级 Lv.1 / 10", _heavyFont, 27, ColJadeBright, TextAnchor.MiddleLeft);
            _cdLvTxt.rectTransform.anchoredPosition = new Vector2(22, 294);
            _cdLvTxt.rectTransform.sizeDelta = new Vector2(210, 36);

            var cdLvTrack = MakeSlicedBox("CdLvTrack", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(256, 294), new Vector2(214, 24), "ui_bar_track");
            var cdLfGo = new GameObject("Fill");
            cdLfGo.transform.SetParent(cdLvTrack, false);
            StretchFull(cdLfGo.AddComponent<RectTransform>(), 3f);
            _cdLvFillImg = cdLfGo.AddComponent<Image>();
            _cdLvFillImg.sprite = GetUiSprite("ui_bar_fill_jade");
            _cdLvFillImg.type = Image.Type.Filled;
            _cdLvFillImg.fillMethod = Image.FillMethod.Horizontal;
            _cdLvFillImg.fillAmount = 0.18f;

            // 暖象牙羊皮纸高对比属性展柜（告别黑底压灰框！对标《永远的蔚蓝星球》《占城大师》亮色属性卡！）
            var ivoryPanel = MakeSlicedBox("CdIvoryShowcase", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 38), new Vector2(868, 436), "ui_panel_parchment_inner");

            void MakeIvoryStatTile(string n, float x, float y, string iconKey, out Text lblOut, out Text valOut)
            {
                var tile = MakeSlicedBox(n, ivoryPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(394, 96), "ui_card_stat_ivory");
                MakeIcon("Ico", tile, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 2), new Vector2(62, 62), iconKey);
                lblOut = MakeText("L", tile, "属性", _boldFont, 21, new Color(0.46f, 0.34f, 0.18f, 1f), TextAnchor.MiddleLeft);
                lblOut.rectTransform.anchorMin = lblOut.rectTransform.anchorMax = lblOut.rectTransform.pivot = new Vector2(0, 0.5f);
                lblOut.rectTransform.anchoredPosition = new Vector2(90, 20);
                lblOut.rectTransform.sizeDelta = new Vector2(288, 28);
                valOut = MakeText("V", tile, "0", _heavyFont, 27, ColDarkInk, TextAnchor.MiddleLeft);
                valOut.supportRichText = true;
                valOut.rectTransform.anchorMin = valOut.rectTransform.anchorMax = valOut.rectTransform.pivot = new Vector2(0, 0.5f);
                valOut.rectTransform.anchoredPosition = new Vector2(90, -14);
                valOut.rectTransform.sizeDelta = new Vector2(292, 36);
            }

            MakeIvoryStatTile("ST1", -206,  140, "icon_stat_bld_hp",  out _cdStatLbl1, out _cdStatVal1);
            MakeIvoryStatTile("ST2",  206,  140, "icon_stat_cd",      out _cdStatLbl2, out _cdStatVal2);
            MakeIvoryStatTile("ST3", -206,   32, "icon_stat_atk",     out _cdStatLbl3, out _cdStatVal3);
            MakeIvoryStatTile("ST4",  206,   32, "icon_stat_unit_hp", out _cdStatLbl4, out _cdStatVal4);
            MakeIvoryStatTile("ST5", -206,  -76, "icon_stat_spd",     out _cdStatLbl5, out _cdStatVal5);
            MakeIvoryStatTile("ST6",  206,  -76, "icon_stat_rng",     out _cdStatLbl6, out _cdStatVal6);

            _cdDescTxt = MakeText("CdDesc", ivoryPanel, "", _boldFont, 23, new Color(0.28f, 0.20f, 0.12f, 1f), TextAnchor.MiddleCenter);
            _cdDescTxt.rectTransform.anchorMin = _cdDescTxt.rectTransform.anchorMax = _cdDescTxt.rectTransform.pivot = new Vector2(0.5f, 0);
            _cdDescTxt.rectTransform.anchoredPosition = new Vector2(0, 24);
            _cdDescTxt.rectTransform.sizeDelta = new Vector2(800, 62);

            // 战力实时增幅预告条（58px 宽敞居中胶囊，绝不挤底边！）
            var powPrev = MakeSlicedBox("CdPowerPrev", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 248), new Vector2(704, 58), "ui_pill_tag");
            _cdPowerPreviewTxt = MakeText("PowPrevTxt", powPrev, "★ 升级立涨全军战力  +65", _heavyFont, 24, ColGoldTrim, TextAnchor.MiddleCenter);
            _cdPowerPreviewTxt.rectTransform.anchorMin = Vector2.zero;
            _cdPowerPreviewTxt.rectTransform.anchorMax = Vector2.one;
            _cdPowerPreviewTxt.rectTransform.offsetMin = new Vector2(14f, 6f);
            _cdPowerPreviewTxt.rectTransform.offsetMax = new Vector2(-14f, 0f);

            _cdUpgradeBtn = MakeArtButton("CdUpBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 128), new Vector2(700, 106), UiBtnStyle.Gold, "    立即升级 Lv.2（80币）", 34, out _cdUpgradeBtnTxt);
            MakeIcon("CdUpCoin", _cdUpgradeBtn.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(46, 3), new Vector2(56, 56), "icon_coin");
            _cdUpgradeBtn.onClick.AddListener(() => OnUpgradeCard?.Invoke(_detailCardIdx));

            var backBtn = MakeArtButton("CdBackBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(360, 76), UiBtnStyle.Slate, "返回牌库", 27, out _);
            backBtn.onClick.AddListener(() => _cardDetailModal.SetActive(false));
            _cardDetailModal.SetActive(false);
        }

        void BuildTerritoryModal(RectTransform root)
        {
            _terrModal = MakePanel("TerritoryModal", root, new Color(0.04f, 0.08f, 0.08f, 0.85f));
            var mrt = _terrModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("TerrBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(936, 820), "ui_panel_modal");

            var ribbon = MakeSlicedBox("TerrRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(760, 126), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "九州领地拓土", _brushFont, 60, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8);
            hdr.rectTransform.sizeDelta = new Vector2(540, 82);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));
            MakeCloseButton("CloseTerrX", box, new Vector2(-18, -18), () => _terrModal.SetActive(false));

            MakeIcon("TerrEmblem", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(150, 150), "icon_territory");

            _tmProgressTxt = MakeText("TmProg", box, "九州六边形领地：0 / 24 格", _heavyFont, 34, ColCreamText, TextAnchor.MiddleCenter);
            _tmProgressTxt.rectTransform.anchoredPosition = new Vector2(0, 96);
            _tmProgressTxt.rectTransform.sizeDelta = new Vector2(780, 48);

            var track = MakeSlicedBox("TmTrack", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 32), new Vector2(760, 34), "ui_bar_track");
            var fGo = new GameObject("Fill");
            fGo.transform.SetParent(track, false);
            StretchFull(fGo.AddComponent<RectTransform>(), 4f);
            _tmFillImg = fGo.AddComponent<Image>();
            _tmFillImg.sprite = GetUiSprite("ui_bar_fill_jade");
            _tmFillImg.type = Image.Type.Sliced;

            var woodPill = MakeSlicedBox("TmWoodPill", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -34), new Vector2(400, 62), "ui_pill_gold");
            MakeIcon("WIco", woodPill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(44, 44), "icon_wood");
            _tmWoodTxt = MakeText("WTxt", woodPill, "当前木材：160", _heavyFont, 26, ColGoldTrim, TextAnchor.MiddleCenter);
            _tmWoodTxt.rectTransform.anchorMin = Vector2.zero; _tmWoodTxt.rectTransform.anchorMax = Vector2.one;
            _tmWoodTxt.rectTransform.offsetMin = new Vector2(52, 2); _tmWoodTxt.rectTransform.offsetMax = new Vector2(-12, 2);

            var auraCard = MakeSlicedBox("TmAuraCard", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -142), new Vector2(812, 112), "ui_card_jade");
            _tmAuraTxt = MakeText("AuraTxt", auraCard, "", _heavyFont, 24, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_tmAuraTxt.rectTransform, 18f);

            _tmUnlockBtn = MakeArtButton("TmUnlockBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 126), new Vector2(680, 98), UiBtnStyle.Gold, "拓土开荒（消耗 80 木材）", 32, out _tmBtnTxt);
            _tmUnlockBtn.onClick.AddListener(() => OnUnlockTerritory?.Invoke());

            var closeBtn = MakeArtButton("CloseTerrBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(340, 74), UiBtnStyle.Slate, "返回大厅", 26, out _);
            closeBtn.onClick.AddListener(() => _terrModal.SetActive(false));
            _terrModal.SetActive(false);
        }

        void BuildGuideModal(RectTransform root)
        {
            _guideModal = MakePanel("GuideModal", root, new Color(0.04f, 0.08f, 0.08f, 0.85f));
            var mrt = _guideModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("GuideBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(952, 1136), "ui_panel_modal");

            var ribbon = MakeSlicedBox("GuideRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(760, 126), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "沙盘兵书指南", _brushFont, 60, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8);
            hdr.rectTransform.sizeDelta = new Vector2(520, 82);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));
            MakeCloseButton("CloseGuideX", box, new Vector2(-18, -18), () => _guideModal.SetActive(false));

            (string tokPath, string title, string odds, string cardSkin)[] rows =
            {
                ("Art/Tokens/tok_mine",         "粮仓 50金",  "稳定产金：每 5 秒产出 +12 军饷（开局先建 2~3 座滚雪球！）", "ui_card_gold"),
                ("Art/Tokens/tok_tower",        "连弩 50金",  "防御箭塔：自动远程点射 3.85 格内敌军，守住前线要道！", "ui_card_jade"),
                ("Art/Tokens/tok_mystery",      "盲盒 25金",  "以小博大：空地 70% · 枪兵 10% · 史诗关羽 15% · 传奇赵云 5%", "ui_card_mahogany"),
                ("Art/Tokens/tok_barracks",     "兵营 50金",  "常规征兵：普通 74% · 稀有 20% · 史诗 5% · 传奇 1%", "ui_card_jade"),
                ("Art/Tokens/tok_barracks_100", "精营 100金", "精锐征兵：普通 50% · 稀有 40% · 史诗 8% · 传奇 2%（1:25后10%）", "ui_card_rare"),
                ("Art/Tokens/tok_barracks_250", "神营 250金", "名将必出：史诗关羽 90% · 传奇赵云 10%（1:25传奇降临后28%！）", "ui_card_legend"),
            };

            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                float y = 352f - i * 116f;
                var rowBg = MakeSlicedBox($"GuideRow_{i}", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(856, 102), r.cardSkin);
                var icoGo = new GameObject("Tok");
                icoGo.transform.SetParent(rowBg, false);
                var irt = icoGo.AddComponent<RectTransform>();
                irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0, 0.5f);
                irt.anchoredPosition = new Vector2(18, 2);
                irt.sizeDelta = new Vector2(76, 76);
                var iImg = icoGo.AddComponent<Image>();
                iImg.sprite = GetArtSprite(r.tokPath);
                iImg.preserveAspect = true;

                var t1 = MakeText("T1", rowBg, r.title, _heavyFont, 27, i == 5 ? ColCreamText : ColGoldTrim, TextAnchor.MiddleLeft);
                t1.rectTransform.anchoredPosition = new Vector2(36, 22);
                t1.rectTransform.sizeDelta = new Vector2(660, 34);
                var t1o = t1.gameObject.AddComponent<Outline>();
                t1o.effectColor = new Color(0.05f, 0.03f, 0.02f, 0.94f);
                t1o.effectDistance = new Vector2(1.5f, -1.5f);

                var t2 = MakeText("T2", rowBg, r.odds, _boldFont, 21, ColCreamText, TextAnchor.MiddleLeft);
                t2.rectTransform.anchoredPosition = new Vector2(36, -18);
                t2.rectTransform.sizeDelta = new Vector2(710, 44);
                AddShadowOutline(t2.gameObject, new Color(0.04f, 0.03f, 0.02f, 0.92f));
            }

            // 底部「合营 2★」与决战狂潮秘籍卡（无悬垂标点，排版整洁）
            var mergeTip = MakeSlicedBox("MergeGuideCard", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -352), new Vector2(856, 124), "ui_card_epic");
            var mTxt = MakeText("MTxt", mergeTip, "★ 独创绝技【合营 2★】与【决战狂潮】\n相邻同兵种 1★ 兵营亮起金束，点击【合营2★】攻血+85%、立爆精锐并腾地再建！\n最后 60 秒进入决战狂潮，双方军饷+40%、产兵+30%！", _heavyFont, 21, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(mTxt.rectTransform, 16f);

            var okBtn = MakeArtButton("CloseGuideBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(400, 84), UiBtnStyle.Jade, "我明白了 · 返回战场", 28, out _);
            okBtn.onClick.AddListener(() => _guideModal.SetActive(false));
            _guideModal.SetActive(false);
        }

        void BuildChestRewardModal(RectTransform root)
        {
            _chestModal = MakePanel("ChestRewardModal", root, new Color(0.04f, 0.07f, 0.07f, 0.86f));
            var mrt = _chestModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("ChestBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 680), "ui_panel_modal");
            var ribbon = MakeSlicedBox("ChestRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(680, 122), "ui_banner_ribbon");
            _chestRewardTitle = MakeText("CHdr", ribbon, "开启军匣", _brushFont, 58, ColGoldTrim, TextAnchor.MiddleCenter);
            _chestRewardTitle.rectTransform.anchoredPosition = new Vector2(0, 8);
            _chestRewardTitle.rectTransform.sizeDelta = new Vector2(520, 80);
            AddShadowOutline(_chestRewardTitle.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));

            _chestRewardIcon = MakeIcon("CIcon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -108), new Vector2(180, 180), "icon_chest_gold");

            var bodyCard = MakeSlicedBox("CBodyCard", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -48), new Vector2(680, 184), "ui_card_gold");
            _chestRewardBody = MakeText("CBody", bodyCard, "", _heavyFont, 27, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_chestRewardBody.rectTransform, 18f);

            var okBtn = MakeArtButton("ChestOkBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 42), new Vector2(420, 92), UiBtnStyle.Jade, "收入军库", 32, out _);
            okBtn.onClick.AddListener(() => _chestModal.SetActive(false));
            _chestModal.SetActive(false);
        }

        static string RarityCardSkin(Rarity r)
        {
            switch (r)
            {
                case Rarity.Legendary: return "ui_card_legend";
                case Rarity.Epic:      return "ui_card_epic";
                case Rarity.Rare:      return "ui_card_rare";
                default:               return "ui_card_jade";
            }
        }

        static Color RarityRingColor(Rarity r)
        {
            switch (r)
            {
                case Rarity.Legendary: return new Color(1.00f, 0.82f, 0.24f, 1f);
                case Rarity.Epic:      return new Color(0.84f, 0.48f, 1.00f, 1f);
                case Rarity.Rare:      return new Color(0.32f, 0.76f, 1.00f, 1f);
                default:               return new Color(0.34f, 0.94f, 0.62f, 1f);
            }
        }

        static Color RarityTextColor(Rarity r)
        {
            switch (r)
            {
                case Rarity.Legendary: return new Color(1.00f, 0.92f, 0.48f, 1f);
                case Rarity.Epic:      return new Color(0.94f, 0.74f, 1.00f, 1f);
                case Rarity.Rare:      return new Color(0.68f, 0.90f, 1.00f, 1f);
                default:               return new Color(0.68f, 0.98f, 0.82f, 1f);
            }
        }
    }
}
