using System;
using System.Collections.Generic;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》v1.0.0 完整 24 卡 8 槽自由构筑 + 3 预设 + 4 阵营×2 职业羁绊 + 单卡 6 维/4 符文详情 + 6 宝物馆。
    /// </summary>
    public sealed partial class DioramaHudView
    {
        public event Action<int> OnSelectDeckPreset;
        public event Action<int, int> OnSetDeckSlot; // (slotIdx, cardId)
        public event Action<int> OnUpgradeCardV10;
        public event Action<int, int> OnUpgradeRuneV10; // (cardId, runeSlot)
        public event Action<ArtifactId> OnEquipArtifact;
        public event Action<ArtifactId> OnUpgradeArtifact;

        GameObject _deckV10Modal;
        GameObject _deckV10DeckPane;
        GameObject _deckV10ArtifactPane;
        Text _dv10HeaderStatsTxt, _dv10SynergyTxt;
        Button _dv10TabDeckBtn, _dv10TabArtBtn;
        readonly Button[] _dv10PresetBtns = new Button[3];
        readonly Image[] _dv10PresetBgs = new Image[3];
        readonly Image[] _dv10FilterBgs = new Image[5];
        readonly Text[] _dv10FilterTxts = new Text[5];
        readonly int[] _dv10FilterVals = { -1, 1, 2, 3, 4 };
        readonly List<DeckSlotChipUi> _dv10ActiveSlots = new List<DeckSlotChipUi>();
        readonly List<DeckRosterCardUi> _dv10RosterCards = new List<DeckRosterCardUi>();
        readonly List<ArtifactCardUi> _dv10ArtCards = new List<ArtifactCardUi>();
        int _dv10CampFilter = -1; // -1=全, 1=蜀, 2=魏, 3=吴, 4=群
        int _dv10PendingSlotIdx = -1;
        GameSession _dv10LastSession;

        // 单卡深度详情（6 维发光属性 + Lv.1..30 + 4 档真实符文树）
        GameObject _cardDetailV10Modal;
        Image _cd10Frame, _cd10Art, _cd10LvFill;
        Text _cd10Name, _cd10Tag, _cd10Lv, _cd10Desc, _cd10FragTxt, _cd10UpBtnTxt;
        Button _cd10UpBtn, _cd10EquipBtn;
        readonly Text[] _cd10StatLbl = new Text[6];
        readonly Text[] _cd10StatVal = new Text[6];
        readonly RuneRowUi[] _cd10RuneRows = new RuneRowUi[4];
        int _cd10CardId;

        sealed class DeckSlotChipUi
        {
            public Image Bg, Art;
            public Text NameTxt, LvTxt;
            public Button Btn;
        }

        sealed class DeckRosterCardUi
        {
            public GameObject Root;
            public Image Bg, Art, LvFill;
            public Text NameTxt, LvTxt, FragTxt;
            public GameObject ReadyDot, LockOverlay, EquippedTag;
            public Button Btn;
            public int CardId;
        }

        sealed class RuneRowUi
        {
            public Image Bg;
            public Text TitleTxt, DescTxt, BtnTxt;
            public Button Btn;
        }

        sealed class ArtifactCardUi
        {
            public Image Bg, Icon;
            public Text NameTxt, LvTxt, DescTxt, AuraTxt, EqTxt, UpTxt;
            public Button EqBtn, UpBtn;
        }

        void BuildV10DeckAndArtifactModals(RectTransform root)
        {
            BuildDeckV10Modal(root);
            BuildCardDetailV10Modal(root);
        }

        public void HideV10DeckModals()
        {
            if (_deckV10Modal != null) _deckV10Modal.SetActive(false);
            if (_cardDetailV10Modal != null) _cardDetailV10Modal.SetActive(false);
        }

        public void ShowDeckV10Modal(GameSession session, bool openArtifactTab = false)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllV10Modals();
            _dv10LastSession = session;
            _dv10PendingSlotIdx = -1;
            if (_deckV10Modal != null) _deckV10Modal.SetActive(true);
            SwitchDeckV10SubTab(openArtifactTab);
            RefreshDeckV10Modal(session);
        }

        void SwitchDeckV10SubTab(bool artifactTab)
        {
            if (_deckV10DeckPane != null) _deckV10DeckPane.SetActive(!artifactTab);
            if (_deckV10ArtifactPane != null) _deckV10ArtifactPane.SetActive(artifactTab);
            if (_dv10TabDeckBtn != null) _dv10TabDeckBtn.GetComponent<Image>().sprite = GetUiSprite(!artifactTab ? "ui_btn_gold" : "ui_btn_slate");
            if (_dv10TabArtBtn != null) _dv10TabArtBtn.GetComponent<Image>().sprite = GetUiSprite(artifactTab ? "ui_btn_gold" : "ui_btn_slate");
        }

        public void RefreshDeckV10Modal(GameSession session)
        {
            if (session == null || _deckV10Modal == null) return;
            _dv10LastSession = session;
            var p = session.Progress;
            p.EnsureV10Integrity(session.NowUtcSec);

            if (_dv10HeaderStatsTxt != null)
                _dv10HeaderStatsTxt.text = $"全军战力 {session.CurrentPower:N0}   ·   铜钱 {p.Coins:N0}   ·   兵法残卷 {p.Scrolls:N0}   ·   收集 {p.GetUnlockedCardCount()}/24";

            // 羁绊栏实时真源渲染（精炼单行零裁切！）
            var syn = StatAggregator.EvaluateSynergy(p);
            if (_dv10SynergyTxt != null)
            {
                var segs = new List<string>(6);
                if (syn.ShuCount >= 2) segs.Add($"<color=#56FFA4>蜀{syn.ShuCount} 产兵+{Mathf.RoundToInt((syn.SpawnSpeedMult - 1f) * 100)}%</color>");
                if (syn.WeiCount >= 2) segs.Add($"<color=#72E4FF>魏{syn.WeiCount} 城防+{Mathf.RoundToInt((syn.WallAndBldMult - 1f) * 100)}%</color>");
                if (syn.WuCount >= 2)  segs.Add($"<color=#FF9674>吴{syn.WuCount} 灼烧+{Mathf.RoundToInt(syn.BurnBonusPct * 100)}%</color>");
                if (syn.QunCount >= 2) segs.Add($"<color=#E6A2FF>群{syn.QunCount} 爆兵+{Mathf.RoundToInt(syn.ExtraUnitProb * 100)}%</color>");
                if (syn.MeleeTier > 0) segs.Add($"近战{syn.MeleeCount} 破城+{Mathf.RoundToInt((syn.MeleeSiegeMult - 1f) * 100)}%");
                if (syn.RangedTier > 0) segs.Add($"远程{syn.RangedCount} 射程+{syn.RangedRangeAdd:F1}");
                _dv10SynergyTxt.text = segs.Count == 0 ? "上阵同阵营 2/4/6 卡即可激活强力阵营羁绊！" : string.Join(" · ", segs);
            }

            // 3 套预设高亮 + 5 个阵营筛选按钮高亮
            for (int i = 0; i < 3; i++)
                if (_dv10PresetBgs[i] != null)
                    _dv10PresetBgs[i].sprite = GetUiSprite(i == p.ActiveDeckPreset ? "ui_btn_jade" : "ui_btn_slate");
            for (int i = 0; i < 5; i++)
            {
                bool activeF = _dv10FilterVals[i] == _dv10CampFilter;
                if (_dv10FilterBgs[i] != null) _dv10FilterBgs[i].sprite = GetUiSprite(activeF ? "ui_btn_gold" : "ui_btn_slate");
                if (_dv10FilterTxts[i] != null)
                {
                    _dv10FilterTxts[i].color = activeF ? ColDarkInk : ColCreamText;
                    foreach (var eff in _dv10FilterTxts[i].GetComponents<Shadow>()) eff.enabled = !activeF;
                }
            }

            // 8 卡当前出战槽
            var deck = p.ActiveDeck;
            var equippedSet = new HashSet<int>();
            for (int i = 0; i < _dv10ActiveSlots.Count && i < 8; i++)
            {
                int cid = deck.CardIds[i];
                equippedSet.Add(cid);
                var def = MasterCatalog.GetCard(cid);
                var oc = p.GetOwnedCard(cid);
                var ui = _dv10ActiveSlots[i];
                ui.Bg.sprite = GetUiSprite(_dv10PendingSlotIdx == i ? "ui_card_gold" : RarityCardSkin(def.Rarity));
                ui.Art.sprite = GetArtSprite(def.SpriteKey);
                int dot = def.Name.IndexOf('·');
                string shortName = dot > 0 ? def.Name.Substring(0, dot) : (def.Name.Length > 5 ? def.Name.Substring(0, 5) : def.Name);
                ui.NameTxt.text = shortName;
                ui.LvTxt.text = $"Lv.{oc.Level}";
            }

            // 24 卡收藏网格
            for (int i = 0; i < _dv10RosterCards.Count; i++)
            {
                var ui = _dv10RosterCards[i];
                var def = MasterCatalog.GetCard(ui.CardId);
                bool match = _dv10CampFilter < 0 || (int)def.Camp == _dv10CampFilter;
                ui.Root.SetActive(match);
                if (!match) continue;

                var oc = p.GetOwnedCard(ui.CardId);
                bool canUp = session.CanUpgradeCard(ui.CardId);
                ui.Bg.sprite = GetUiSprite(RarityCardSkin(def.Rarity));
                if (def.Rarity == Rarity.Legendary) ApplyGoldSheen(ui.Bg);
                else ui.Bg.material = null;
                ui.Art.sprite = GetArtSprite(def.SpriteKey);
                ui.NameTxt.text = def.Name;
                ui.LvTxt.text = oc.Unlocked ? $"Lv.{oc.Level}" : "未解锁";
                int needF = EconomyService.CardUpgradeFragCost(oc.Level);
                ui.FragTxt.text = oc.Unlocked ? (oc.Level >= 30 ? "满级" : $"片 {oc.Fragments}/{needF}") : "坊市/战役获";
                ui.LvFill.fillAmount = oc.Unlocked ? Mathf.Clamp01(oc.Fragments / (float)Math.Max(1, needF)) : 0f;
                ui.ReadyDot.SetActive(canUp);
                ui.LockOverlay.SetActive(!oc.Unlocked);
                ui.EquippedTag.SetActive(equippedSet.Contains(ui.CardId));
            }

            // 6 件主公宝物馆
            for (int i = 0; i < _dv10ArtCards.Count && i < MasterCatalog.Artifacts.Length; i++)
            {
                var adef = MasterCatalog.Artifacts[i];
                var ui = _dv10ArtCards[i];
                int lv = p.ArtifactLevels[i];
                bool unlocked = lv > 0;
                bool equipped = p.ActiveArtifactId == i;
                int upCost = EconomyService.ArtifactUpgradeScrollCost(Math.Max(1, lv));
                bool canUp = unlocked && lv < 20 && p.Scrolls >= upCost;

                ui.Bg.sprite = GetUiSprite(equipped ? "ui_card_gold" : RarityCardSkin(adef.Rarity));
                ui.Icon.sprite = GetUiSprite(adef.IconKey);
                ui.NameTxt.text = adef.Name;
                ui.LvTxt.text = unlocked ? $"Lv.{lv}/20" : "未解锁";
                ui.DescTxt.text = unlocked ? $"{adef.ActiveTitle}：{adef.ActiveDesc}" : $"解锁：{adef.UnlockHint}";
                ui.AuraTxt.text = $"全局光环：{adef.AuraLabel} +{(Math.Max(1, lv) * adef.AuraPerLevelPct):F1}%";
                ui.EqTxt.text = equipped ? "已装配" : (unlocked ? "装 配" : "未解锁");
                ui.EqBtn.interactable = unlocked && !equipped;
                ui.UpTxt.text = !unlocked ? "锁定" : (lv >= 20 ? "满级" : $"升级({upCost}卷)");
                ui.UpBtn.interactable = canUp;
            }

            if (_cardDetailV10Modal != null && _cardDetailV10Modal.activeSelf)
                RefreshCardDetailV10(session, _cd10CardId);
        }

        public void ShowCardDetailV10(GameSession session, int cardId)
        {
            if (session == null || _cardDetailV10Modal == null) return;
            _cd10CardId = Mathf.Clamp(cardId, 0, MasterCatalog.Cards.Length - 1);
            _cardDetailV10Modal.SetActive(true);
            _cardDetailV10Modal.transform.SetAsLastSibling();
            RefreshCardDetailV10(session, _cd10CardId);
        }

        void RefreshCardDetailV10(GameSession session, int cardId)
        {
            var p = session.Progress;
            var def = MasterCatalog.GetCard(cardId);
            var oc = p.GetOwnedCard(cardId);
            int coinCost = EconomyService.CardUpgradeCoinCost(oc.Level);
            int fragCost = EconomyService.CardUpgradeFragCost(oc.Level);
            bool canUp = session.CanUpgradeCard(cardId);

            _cd10Frame.sprite = GetUiSprite(RarityCardSkin(def.Rarity));
            _cd10Art.sprite = GetArtSprite(def.SpriteKey);
            _cd10Name.text = def.Name;
            _cd10Tag.text = $"{def.RoleTag} · {def.SpecialTag}";
            _cd10Tag.color = def.Rarity == Rarity.Legendary ? new Color(0.70f, 0.38f, 0.04f, 1f)
                           : def.Rarity == Rarity.Epic ? new Color(0.46f, 0.14f, 0.62f, 1f)
                           : def.Rarity == Rarity.Rare ? new Color(0.10f, 0.38f, 0.68f, 1f)
                           : new Color(0.16f, 0.42f, 0.28f, 1f);
            _cd10Lv.text = oc.Unlocked ? $"Lv.{oc.Level} / 30" : "尚未解锁";
            _cd10FragTxt.text = $"碎片 {oc.Fragments} / {fragCost}";
            _cd10LvFill.fillAmount = Mathf.Clamp(oc.Fragments / (float)Math.Max(1, fragCost), 0.08f, 1f);
            _cd10Desc.text = def.Desc;

            // 100% 调 StatAggregator 唯一真源（UI 与战斗零漂移！）
            StatAggregator.EvaluateCardSixDim(p, cardId, 0, out float bHp, out float cd, out float atk, out float uHp, out float spd, out float rng);
            StatAggregator.EvaluateCardSixDim(p, cardId, 1, out float bHpN, out _, out float atkN, out float uHpN, out _, out _);

            string Delta(float cur, float nxt) => oc.Level >= 30 ? "" : $" <color=#138A4B>+{Mathf.RoundToInt(Mathf.Max(0f, nxt - cur))}</color>";
            _cd10StatLbl[0].text = "建筑血量"; _cd10StatVal[0].text = $"{Mathf.RoundToInt(bHp)}{Delta(bHp, bHpN)}";
            _cd10StatLbl[1].text = "周期间隔"; _cd10StatVal[1].text = $"{cd:F1} 秒";
            _cd10StatLbl[2].text = def.IsGranary ? "单次产金" : "单次攻击";
            _cd10StatVal[2].text = def.IsGranary ? $"+{GameDefs.GranaryBasePayout + (oc.Level - 1) / 2} 金" : $"{Mathf.RoundToInt(atk)}{Delta(atk, atkN)}";
            _cd10StatLbl[3].text = def.IsGranary ? "连城减伤" : "士兵血量";
            _cd10StatVal[3].text = def.IsGranary ? "32%" : $"{Mathf.RoundToInt(uHp)}{Delta(uHp, uHpN)}";
            _cd10StatLbl[4].text = "移动速度"; _cd10StatVal[4].text = def.MoveSpeed > 0.01f ? $"{spd:F2}" : "固定守备";
            _cd10StatLbl[5].text = "攻击射程"; _cd10StatVal[5].text = def.Range > 0.01f ? $"{rng:F2} 格" : "全图军饷";

            for (int r = 0; r < 4; r++)
            {
                var rdef = def.Runes[r];
                var row = _cd10RuneRows[r];
                int rLv = oc.RuneLevels[r];
                bool rUnlocked = oc.Unlocked && oc.Level >= rdef.UnlockCardLevel;
                int sCost = EconomyService.RuneUpgradeScrollCost(rLv);
                bool rCanUp = rUnlocked && rLv < 10 && p.Scrolls >= sCost;

                row.TitleTxt.text = $"{rdef.Name}  {(rUnlocked ? $"Lv.{rLv}/10" : $"(Lv.{rdef.UnlockCardLevel}解锁)")}";
                float val = rdef.ValueAt(Math.Max(1, rLv));
                string valStr = rdef.Effect == RuneEffectKind.BurnTrueDmg ? $"+{val:F0}真伤"
                              : rdef.Effect == RuneEffectKind.RangeBonus ? $"+{val:F2}格"
                              : $"+{Mathf.RoundToInt(val * 100f)}%";
                row.DescTxt.text = $"{rdef.Desc} {valStr}";
                row.BtnTxt.text = !rUnlocked ? "未解锁" : (rLv >= 10 ? "满级" : $"研习 {sCost}卷");
                row.Btn.interactable = rCanUp;
            }

            _cd10UpBtnTxt.text = !oc.Unlocked ? "需先获取碎片解锁"
                               : oc.Level >= 30 ? "已达满级巅峰"
                               : $"升至 Lv.{oc.Level + 1}  ({coinCost}币 · {fragCost}片)";
            _cd10UpBtn.interactable = canUp;
            _cd10EquipBtn.gameObject.SetActive(oc.Unlocked);
        }

        void BuildDeckV10Modal(RectTransform root)
        {
            _deckV10Modal = MakePanel("V10DeckModal", root, new Color(0.03f, 0.06f, 0.06f, 0.88f));
            StretchModalBackdrop(_deckV10Modal.GetComponent<RectTransform>());

            var box = MakeSlicedBox("DeckV10Box", _deckV10Modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(996, 1580), "ui_panel_modal");

            var ribbon = MakeSlicedBox("DeckRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, 34), new Vector2(780, 124), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "名将牌库  宝物馆", _brushFont, 58, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(600, 80);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseDeckV10X", box, new Vector2(-18, -18), () => _deckV10Modal.SetActive(false));

            // 顶栏双子页签
            _dv10TabDeckBtn = MakeArtButton("TabDeck24", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-190, -104), new Vector2(340, 66), UiBtnStyle.Gold, "名将牌库 (24卡)", 26, out _);
            _dv10TabDeckBtn.onClick.AddListener(() => SwitchDeckV10SubTab(false));
            _dv10TabArtBtn = MakeArtButton("TabArt6", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(190, -104), new Vector2(340, 66), UiBtnStyle.Slate, "主公宝物 (6件)", 26, out _);
            _dv10TabArtBtn.onClick.AddListener(() => SwitchDeckV10SubTab(true));

            _dv10HeaderStatsTxt = MakeText("DV10Stats", box, "", _heavyFont, 23, ColCreamText, TextAnchor.MiddleCenter);
            _dv10HeaderStatsTxt.rectTransform.anchorMin = new Vector2(0, 1); _dv10HeaderStatsTxt.rectTransform.anchorMax = new Vector2(1, 1);
            _dv10HeaderStatsTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _dv10HeaderStatsTxt.rectTransform.anchoredPosition = new Vector2(0, -178); _dv10HeaderStatsTxt.rectTransform.sizeDelta = new Vector2(-48, 34);

            // ==================== 页签 A：24 卡牌库与 8 卡编队 ====================
            _deckV10DeckPane = new GameObject("DeckPane");
            _deckV10DeckPane.transform.SetParent(box, false);
            var dpRt = _deckV10DeckPane.AddComponent<RectTransform>();
            dpRt.anchorMin = Vector2.zero; dpRt.anchorMax = Vector2.one;
            dpRt.offsetMin = new Vector2(28, 26); dpRt.offsetMax = new Vector2(-28, -216);

            // 3 套预设 + 羁绊栏
            string[] pNames = { "① 蜀汉连营", "② 魏武铁壁", "③ 江东焚天" };
            for (int i = 0; i < 3; i++)
            {
                int pi = i;
                var pb = MakeArtButton($"Preset_{i}", dpRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2((i - 1) * 296f, -4), new Vector2(278, 54), i == 0 ? UiBtnStyle.Jade : UiBtnStyle.Slate, pNames[i], 22, out _);
                _dv10PresetBtns[i] = pb;
                _dv10PresetBgs[i] = pb.GetComponent<Image>();
                pb.onClick.AddListener(() => OnSelectDeckPreset?.Invoke(pi));
            }

            var synBar = MakeSlicedBox("SynBar", dpRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -64), new Vector2(910, 60), "ui_hud_topbar");
            _dv10SynergyTxt = MakeText("SynTxt", synBar, "", _heavyFont, 20, ColCreamText, TextAnchor.MiddleCenter);
            _dv10SynergyTxt.resizeTextForBestFit = true;
            _dv10SynergyTxt.resizeTextMinSize = 15;
            _dv10SynergyTxt.resizeTextMaxSize = 20;
            _dv10SynergyTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            StretchFull(_dv10SynergyTxt.rectTransform, 14f);
            AddShadowOutline(_dv10SynergyTxt.gameObject, new Color(0.04f, 0.05f, 0.04f, 0.90f));

            // 当前 8 卡出战槽（2行×4列）
            var activeZone = MakeSlicedBox("Active8Zone", dpRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -130), new Vector2(910, 290), "ui_panel_parchment_inner");
            var azLbl = MakeText("AzL", activeZone, "出战阵容 8/8 · 点槽换阵 · 再点查看详情与强化", _boldFont, 20, ColDarkInk, TextAnchor.MiddleCenter);
            azLbl.rectTransform.anchorMin = new Vector2(0, 1); azLbl.rectTransform.anchorMax = new Vector2(1, 1); azLbl.rectTransform.pivot = new Vector2(0.5f, 1);
            azLbl.rectTransform.anchoredPosition = new Vector2(0, -8); azLbl.rectTransform.sizeDelta = new Vector2(-24, 28);

            _dv10ActiveSlots.Clear();
            for (int i = 0; i < 8; i++)
            {
                int slotIdx = i;
                int r = i / 4;
                int c = i % 4;
                float x = (c - 1.5f) * 218f;
                float y = -44f - r * 118f;
                var chip = MakeSlicedBox($"Slot8_{i}", activeZone, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(x, y), new Vector2(204, 108), "ui_card_jade");
                var btn = chip.gameObject.AddComponent<Button>();
                chip.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() =>
                {
                    if (_dv10LastSession == null) return;
                    if (_dv10PendingSlotIdx == slotIdx)
                    {
                        _dv10PendingSlotIdx = -1;
                        ShowCardDetailV10(_dv10LastSession, _dv10LastSession.Progress.ActiveDeck.CardIds[slotIdx]);
                    }
                    else
                    {
                        _dv10PendingSlotIdx = slotIdx;
                        RefreshDeckV10Modal(_dv10LastSession);
                        ShowToastBanner("请点击下方任意已解锁卡牌换入此槽（再点一次查看详情）");
                    }
                });

                var artGo = new GameObject("Art");
                artGo.transform.SetParent(chip, false);
                var artRt = artGo.AddComponent<RectTransform>();
                artRt.anchorMin = artRt.anchorMax = artRt.pivot = new Vector2(0, 0.5f);
                artRt.anchoredPosition = new Vector2(12, 0); artRt.sizeDelta = new Vector2(76, 76);
                var artImg = artGo.AddComponent<Image>(); artImg.preserveAspect = true; artImg.raycastTarget = false;

                var nt = MakeText("N", chip, "枪兵", _heavyFont, 21, ColCreamText, TextAnchor.MiddleLeft);
                nt.resizeTextForBestFit = true;
                nt.resizeTextMinSize = 16;
                nt.resizeTextMaxSize = 21;
                nt.horizontalOverflow = HorizontalWrapMode.Overflow;
                nt.rectTransform.anchorMin = nt.rectTransform.anchorMax = nt.rectTransform.pivot = new Vector2(0, 0.5f);
                nt.rectTransform.anchoredPosition = new Vector2(90, 17); nt.rectTransform.sizeDelta = new Vector2(106, 28);
                AddShadowOutline(nt.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.92f));
                var lt = MakeText("L", chip, "Lv.1", _heavyFont, 20, ColGoldTrim, TextAnchor.MiddleLeft);
                lt.rectTransform.anchorMin = lt.rectTransform.anchorMax = lt.rectTransform.pivot = new Vector2(0, 0.5f);
                lt.rectTransform.anchoredPosition = new Vector2(90, -17); lt.rectTransform.sizeDelta = new Vector2(100, 26);
                AddShadowOutline(lt.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.88f));

                _dv10ActiveSlots.Add(new DeckSlotChipUi { Bg = chip.GetComponent<Image>(), Art = artImg, NameTxt = nt, LvTxt = lt, Btn = btn });
            }

            // 阵营筛选栏（点击实时切换高亮金丸！）
            (string lbl, int val)[] filters = { ("全部", -1), ("蜀汉", 1), ("曹魏", 2), ("东吴", 3), ("群雄", 4) };
            for (int i = 0; i < filters.Length; i++)
            {
                int fv = filters[i].val;
                var fb = MakeArtButton($"Filter_{i}", dpRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2((i - 2) * 180f, -430), new Vector2(166, 48), i == 0 ? UiBtnStyle.Gold : UiBtnStyle.Slate, filters[i].lbl, 22, out var fTxt);
                _dv10FilterBgs[i] = fb.GetComponent<Image>();
                _dv10FilterTxts[i] = fTxt;
                fb.onClick.AddListener(() => { _dv10CampFilter = fv; if (_dv10LastSession != null) RefreshDeckV10Modal(_dv10LastSession); });
            }

            // 可滚动 24 卡收藏区（ScrollRect）
            var scrollGo = new GameObject("RosterScroll", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            scrollGo.transform.SetParent(dpRt, false);
            var sRt = (RectTransform)scrollGo.transform;
            sRt.anchorMin = new Vector2(0, 0); sRt.anchorMax = new Vector2(1, 1);
            sRt.offsetMin = new Vector2(8, 6); sRt.offsetMax = new Vector2(-8, -488);
            scrollGo.GetComponent<Image>().color = new Color(0.05f, 0.09f, 0.08f, 0.36f);
            scrollGo.GetComponent<Mask>().showMaskGraphic = true;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var cRt = (RectTransform)contentGo.transform;
            cRt.anchorMin = new Vector2(0, 1); cRt.anchorMax = new Vector2(1, 1); cRt.pivot = new Vector2(0.5f, 1);
            cRt.anchoredPosition = Vector2.zero; cRt.sizeDelta = new Vector2(0, 1200);
            var glg = contentGo.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(210, 246);
            glg.spacing = new Vector2(14, 14);
            glg.padding = new RectOffset(14, 14, 14, 14);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 4;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = cRt; sr.horizontal = false; sr.vertical = true; sr.scrollSensitivity = 36f;

            _dv10RosterCards.Clear();
            for (int i = 0; i < MasterCatalog.Cards.Length; i++)
            {
                int cid = i;
                var card = MakeSlicedBox($"Roster_{i}", cRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(210, 246), "ui_card_jade");
                var btn = card.gameObject.AddComponent<Button>();
                card.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() =>
                {
                    if (_dv10LastSession == null) return;
                    if (_dv10PendingSlotIdx >= 0)
                    {
                        int slot = _dv10PendingSlotIdx;
                        _dv10PendingSlotIdx = -1;
                        OnSetDeckSlot?.Invoke(slot, cid);
                    }
                    else
                    {
                        ShowCardDetailV10(_dv10LastSession, cid);
                    }
                });

                var artGo = new GameObject("Art");
                artGo.transform.SetParent(card, false);
                var artRt = artGo.AddComponent<RectTransform>();
                artRt.anchorMin = artRt.anchorMax = artRt.pivot = new Vector2(0.5f, 1);
                artRt.anchoredPosition = new Vector2(0, -14); artRt.sizeDelta = new Vector2(114, 114);
                var artImg = artGo.AddComponent<Image>(); artImg.preserveAspect = true; artImg.raycastTarget = false;

                var nt = MakeText("N", card, MasterCatalog.Cards[i].Name, _heavyFont, 22, ColCreamText, TextAnchor.MiddleCenter);
                nt.rectTransform.anchoredPosition = new Vector2(0, -18); nt.rectTransform.sizeDelta = new Vector2(188, 30);
                AddShadowOutline(nt.gameObject, new Color(0.04f, 0.04f, 0.03f, 0.94f));

                var lt = MakeText("L", card, "Lv.1", _heavyFont, 20, ColGoldTrim, TextAnchor.MiddleCenter);
                lt.rectTransform.anchoredPosition = new Vector2(0, -46); lt.rectTransform.sizeDelta = new Vector2(180, 24);
                AddShadowOutline(lt.gameObject, new Color(0.04f, 0.04f, 0.03f, 0.88f));

                var trk = MakeSlicedBox("Trk", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(162, 14), "ui_bar_track");
                var flGo = new GameObject("Fl"); flGo.transform.SetParent(trk, false); StretchFull(flGo.AddComponent<RectTransform>(), 2f);
                var flImg = flGo.AddComponent<Image>(); flImg.sprite = GetUiSprite("ui_bar_fill_jade"); flImg.type = Image.Type.Filled; flImg.fillMethod = Image.FillMethod.Horizontal;

                var ft = MakeText("F", card, "片 0/2", _heavyFont, 19, new Color(0.92f, 0.97f, 0.93f, 1f), TextAnchor.MiddleCenter);
                ft.rectTransform.anchoredPosition = new Vector2(0, -92); ft.rectTransform.sizeDelta = new Vector2(184, 26);
                AddShadowOutline(ft.gameObject, new Color(0.04f, 0.04f, 0.03f, 0.88f));

                var eq = MakeSlicedBox("EqTag", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -12), new Vector2(64, 26), "ui_btn_jade");
                eq.GetComponent<Image>().raycastTarget = false;
                var eqT = MakeText("ET", eq, "上阵", _heavyFont, 17, Color.white, TextAnchor.MiddleCenter); StretchFull(eqT.rectTransform);
                AddShadowOutline(eqT.gameObject, new Color(0.04f, 0.06f, 0.04f, 0.90f));

                // 阵营微徽（蜀/魏/吴/群，一眼识别 4 阵营羁绊！）
                var campKind = MasterCatalog.Cards[i].Camp;
                if (campKind != CampKind.Neutral)
                {
                    string campChar = campKind == CampKind.Shu ? "蜀" : campKind == CampKind.Wei ? "魏" : campKind == CampKind.Wu ? "吴" : "群";
                    Color campCol = campKind == CampKind.Shu ? new Color(0.14f, 0.62f, 0.36f, 0.98f)
                                  : campKind == CampKind.Wei ? new Color(0.16f, 0.44f, 0.78f, 0.98f)
                                  : campKind == CampKind.Wu  ? new Color(0.82f, 0.28f, 0.20f, 0.98f)
                                  : new Color(0.58f, 0.24f, 0.72f, 0.98f);
                    var cb = MakeBox("CampChip", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -42), new Vector2(34, 28), campCol);
                    cb.GetComponent<Image>().raycastTarget = false;
                    var ct = MakeText("CT", cb, campChar, _heavyFont, 18, ColCreamText, TextAnchor.MiddleCenter); StretchFull(ct.rectTransform);
                    AddShadowOutline(ct.gameObject, new Color(0.04f, 0.04f, 0.04f, 0.88f));
                }

                var dot = MakeSlicedBox("RDot", card, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -12), new Vector2(56, 26), "ui_btn_crimson");
                dot.GetComponent<Image>().raycastTarget = false;
                var dotT = MakeText("DT", dot, "可升", _heavyFont, 17, Color.white, TextAnchor.MiddleCenter); StretchFull(dotT.rectTransform);
                AddShadowOutline(dotT.gameObject, new Color(0.10f, 0.02f, 0.02f, 0.90f));

                var lk = MakePanel("LockOv", card, new Color(0.02f, 0.04f, 0.04f, 0.56f));
                StretchFull(lk.GetComponent<RectTransform>());
                lk.SetActive(false);

                _dv10RosterCards.Add(new DeckRosterCardUi
                {
                    Root = card.gameObject, Bg = card.GetComponent<Image>(), Art = artImg, LvFill = flImg,
                    NameTxt = nt, LvTxt = lt, FragTxt = ft,
                    ReadyDot = dot.gameObject, LockOverlay = lk, EquippedTag = eq.gameObject, Btn = btn, CardId = cid
                });
            }

            // ==================== 页签 B：6 件主公宝物馆 ====================
            _deckV10ArtifactPane = new GameObject("ArtifactPane");
            _deckV10ArtifactPane.transform.SetParent(box, false);
            var apRt = _deckV10ArtifactPane.AddComponent<RectTransform>();
            apRt.anchorMin = Vector2.zero; apRt.anchorMax = Vector2.one;
            apRt.offsetMin = new Vector2(28, 26); apRt.offsetMax = new Vector2(-28, -216);

            _dv10ArtCards.Clear();
            for (int i = 0; i < MasterCatalog.Artifacts.Length; i++)
            {
                ArtifactId aid = (ArtifactId)i;
                int r = i / 2;
                int c = i % 2;
                float x = (c == 0 ? -228f : 228f);
                float y = -20f - r * 432f;
                var card = MakeSlicedBox($"ArtCard_{i}", apRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(x, y), new Vector2(442, 412), "ui_card_epic");

                var ico = MakeIcon("AIco", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(98, 98), MasterCatalog.Artifacts[i].IconKey);
                var nt = MakeText("AN", card, MasterCatalog.Artifacts[i].Name, _heavyFont, 27, ColGoldTrim, TextAnchor.MiddleCenter);
                nt.rectTransform.anchoredPosition = new Vector2(0, 66); nt.rectTransform.sizeDelta = new Vector2(410, 36);
                AddShadowOutline(nt.gameObject, new Color(0.06f, 0.03f, 0.02f, 0.96f));
                var lt = MakeText("AL", card, "Lv.1/20", _boldFont, 20, ColJadeBright, TextAnchor.MiddleCenter);
                lt.rectTransform.anchoredPosition = new Vector2(0, 34); lt.rectTransform.sizeDelta = new Vector2(360, 26);
                var dt = MakeText("AD", card, "", _boldFont, 18, ColCreamText, TextAnchor.MiddleCenter);
                dt.rectTransform.anchoredPosition = new Vector2(0, -24); dt.rectTransform.sizeDelta = new Vector2(396, 78);
                var at = MakeText("AA", card, "", _heavyFont, 20, ColGoldTrim, TextAnchor.MiddleCenter);
                at.rectTransform.anchoredPosition = new Vector2(0, -92); at.rectTransform.sizeDelta = new Vector2(398, 30);

                var eqBtn = MakeArtButton("EqBtn", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-102, 20), new Vector2(192, 68), UiBtnStyle.Jade, "装 配", 23, out var eqTxt);
                eqBtn.onClick.AddListener(() => OnEquipArtifact?.Invoke(aid));
                var upBtn = MakeArtButton("UpBtn", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(102, 20), new Vector2(196, 68), UiBtnStyle.Gold, "升级", 22, out var upTxt);
                upBtn.onClick.AddListener(() => OnUpgradeArtifact?.Invoke(aid));

                _dv10ArtCards.Add(new ArtifactCardUi
                {
                    Bg = card.GetComponent<Image>(), Icon = ico, NameTxt = nt, LvTxt = lt,
                    DescTxt = dt, AuraTxt = at, EqBtn = eqBtn, EqTxt = eqTxt, UpBtn = upBtn, UpTxt = upTxt
                });
            }

            _deckV10ArtifactPane.SetActive(false);
            _deckV10Modal.SetActive(false);
        }

        void BuildCardDetailV10Modal(RectTransform root)
        {
            _cardDetailV10Modal = MakePanel("V10CardDetailModal", root, new Color(0.03f, 0.06f, 0.06f, 0.90f));
            StretchModalBackdrop(_cardDetailV10Modal.GetComponent<RectTransform>());

            var box = MakeSlicedBox("CD10Box", _cardDetailV10Modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(948, 1420), "ui_panel_modal");
            MakeCloseButton("CloseCD10X", box, new Vector2(-18, -18), () => _cardDetailV10Modal.SetActive(false));

            // 顶部卡片头
            var topCard = MakeSlicedBox("CD10Top", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -56), new Vector2(860, 240), "ui_panel_parchment_inner");
            var frame = MakeSlicedBox("CD10Frame", topCard, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(28, 0), new Vector2(182, 194), "ui_card_legend");
            _cd10Frame = frame.GetComponent<Image>();
            var artGo = new GameObject("Art"); artGo.transform.SetParent(frame, false);
            var artRt = artGo.AddComponent<RectTransform>(); StretchFull(artRt, 14f);
            _cd10Art = artGo.AddComponent<Image>(); _cd10Art.preserveAspect = true; _cd10Art.raycastTarget = false;

            _cd10Name = MakeText("N", topCard, "名将", _heavyFont, 38, ColDarkInk, TextAnchor.MiddleLeft);
            _cd10Name.rectTransform.anchorMin = _cd10Name.rectTransform.anchorMax = _cd10Name.rectTransform.pivot = new Vector2(0, 1);
            _cd10Name.rectTransform.anchoredPosition = new Vector2(230, -24); _cd10Name.rectTransform.sizeDelta = new Vector2(580, 46);

            _cd10Tag = MakeText("Tag", topCard, "", _heavyFont, 24, ColGoldTrim, TextAnchor.MiddleLeft);
            _cd10Tag.rectTransform.anchorMin = _cd10Tag.rectTransform.anchorMax = _cd10Tag.rectTransform.pivot = new Vector2(0, 1);
            _cd10Tag.rectTransform.anchoredPosition = new Vector2(230, -76); _cd10Tag.rectTransform.sizeDelta = new Vector2(580, 34);

            _cd10Lv = MakeText("Lv", topCard, "Lv.1 / 30", _heavyFont, 24, new Color(0.10f, 0.42f, 0.30f, 1f), TextAnchor.MiddleLeft);
            _cd10Lv.rectTransform.anchorMin = _cd10Lv.rectTransform.anchorMax = _cd10Lv.rectTransform.pivot = new Vector2(0, 1);
            _cd10Lv.rectTransform.anchoredPosition = new Vector2(230, -116); _cd10Lv.rectTransform.sizeDelta = new Vector2(240, 34);

            _cd10FragTxt = MakeText("Fr", topCard, "碎片 0/2", _boldFont, 22, new Color(0.42f, 0.30f, 0.16f, 1f), TextAnchor.MiddleRight);
            _cd10FragTxt.rectTransform.anchorMin = _cd10FragTxt.rectTransform.anchorMax = _cd10FragTxt.rectTransform.pivot = new Vector2(1, 1);
            _cd10FragTxt.rectTransform.anchoredPosition = new Vector2(-34, -118); _cd10FragTxt.rectTransform.sizeDelta = new Vector2(300, 32);

            var barTrk = MakeSlicedBox("LvBar", topCard, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(100, 26), new Vector2(-264, 24), "ui_bar_track");
            var fGo = new GameObject("Fill"); fGo.transform.SetParent(barTrk, false); StretchFull(fGo.AddComponent<RectTransform>(), 3f);
            _cd10LvFill = fGo.AddComponent<Image>(); _cd10LvFill.sprite = GetUiSprite("ui_bar_fill_jade"); _cd10LvFill.type = Image.Type.Filled; _cd10LvFill.fillMethod = Image.FillMethod.Horizontal;

            _cd10Desc = MakeText("Desc", box, "", _boldFont, 23, ColCreamText, TextAnchor.MiddleCenter);
            _cd10Desc.rectTransform.anchorMin = new Vector2(0.5f, 1); _cd10Desc.rectTransform.anchorMax = new Vector2(0.5f, 1); _cd10Desc.rectTransform.pivot = new Vector2(0.5f, 1);
            _cd10Desc.rectTransform.anchoredPosition = new Vector2(0, -306); _cd10Desc.rectTransform.sizeDelta = new Vector2(850, 56);

            // 6 维发光属性卡（2行×3列，复刻 v0.7.0 暖象牙发光图标卡！）
            string[] statIcons = { "icon_stat_bld_hp", "icon_stat_cd", "icon_stat_atk", "icon_stat_unit_hp", "icon_stat_spd", "icon_stat_rng" };
            for (int i = 0; i < 6; i++)
            {
                int r = i / 3; int c = i % 3;
                var st = MakeSlicedBox($"St10_{i}", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2((c - 1) * 288f, -372f - r * 116f), new Vector2(272, 102), "ui_card_stat_ivory");
                MakeIcon("I", st, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(56, 56), statIcons[i]);
                var lb = MakeText("L", st, "", _boldFont, 20, new Color(0.44f, 0.34f, 0.22f, 1f), TextAnchor.MiddleLeft);
                lb.rectTransform.anchorMin = lb.rectTransform.anchorMax = lb.rectTransform.pivot = new Vector2(0, 0.5f);
                lb.rectTransform.anchoredPosition = new Vector2(82, 20); lb.rectTransform.sizeDelta = new Vector2(180, 28);
                var vl = MakeText("V", st, "", _heavyFont, 24, ColDarkInk, TextAnchor.MiddleLeft);
                vl.rectTransform.anchorMin = vl.rectTransform.anchorMax = vl.rectTransform.pivot = new Vector2(0, 0.5f);
                vl.rectTransform.anchoredPosition = new Vector2(82, -16); vl.rectTransform.sizeDelta = new Vector2(184, 34);
                _cd10StatLbl[i] = lb; _cd10StatVal[i] = vl;
            }

            // 4 档真实符文技能树
            var runeHdr = MakeText("RHdr", box, "★ 四重兵法符文树（消耗兵法残卷研习，局内真实生效）", _heavyFont, 24, ColGoldTrim, TextAnchor.MiddleLeft);
            runeHdr.rectTransform.anchorMin = runeHdr.rectTransform.anchorMax = runeHdr.rectTransform.pivot = new Vector2(0.5f, 1);
            runeHdr.rectTransform.anchoredPosition = new Vector2(0, -608); runeHdr.rectTransform.sizeDelta = new Vector2(856, 36);

            for (int r = 0; r < 4; r++)
            {
                int slot = r;
                var row = MakeSlicedBox($"RuneRow_{r}", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(0, -654f - r * 144f), new Vector2(860, 130), "ui_panel_parchment_inner");
                var rt = MakeText("RT", row, "符文", _heavyFont, 25, ColDarkInk, TextAnchor.MiddleLeft);
                rt.rectTransform.anchorMin = rt.rectTransform.anchorMax = rt.rectTransform.pivot = new Vector2(0, 0.5f);
                rt.rectTransform.anchoredPosition = new Vector2(28, 22); rt.rectTransform.sizeDelta = new Vector2(560, 34);
                var rd = MakeText("RD", row, "效果", _boldFont, 21, new Color(0.38f, 0.28f, 0.16f, 1f), TextAnchor.MiddleLeft);
                rd.rectTransform.anchorMin = rd.rectTransform.anchorMax = rd.rectTransform.pivot = new Vector2(0, 0.5f);
                rd.rectTransform.anchoredPosition = new Vector2(28, -20); rd.rectTransform.sizeDelta = new Vector2(560, 32);
                var rb = MakeArtButton("RBtn", row, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                    new Vector2(-22, 0), new Vector2(204, 72), UiBtnStyle.Jade, "研习", 22, out var rbt);
                rb.onClick.AddListener(() => OnUpgradeRuneV10?.Invoke(_cd10CardId, slot));
                _cd10RuneRows[r] = new RuneRowUi { Bg = row.GetComponent<Image>(), TitleTxt = rt, DescTxt = rd, Btn = rb, BtnTxt = rbt };
            }

            // 底部升级 & 快捷上阵按钮
            _cd10UpBtn = MakeArtButton("CD10UpBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(-114, 42), new Vector2(600, 96), UiBtnStyle.Gold, "升 级", 28, out _cd10UpBtnTxt);
            _cd10UpBtn.onClick.AddListener(() => OnUpgradeCardV10?.Invoke(_cd10CardId));

            _cd10EquipBtn = MakeArtButton("CD10EqBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(316, 42), new Vector2(216, 96), UiBtnStyle.Jade, "快捷上阵", 25, out _);
            _cd10EquipBtn.onClick.AddListener(() =>
            {
                var def = MasterCatalog.GetCard(_cd10CardId);
                int slot = def.IsGranary ? 0 : (def.IsTower ? 1 : 2);
                OnSetDeckSlot?.Invoke(slot, _cd10CardId);
                _cardDetailV10Modal.SetActive(false);
            });

            _cardDetailV10Modal.SetActive(false);
        }
    }
}
