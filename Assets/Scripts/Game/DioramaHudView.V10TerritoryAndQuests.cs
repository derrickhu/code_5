using System;
using System.Collections.Generic;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》v1.0.0 60 格交互式九州领地岛（含 12h 离线挂机 1×/2× + 王城扩建无尽吞吐阀）
    /// 与军务枢纽（每日活跃 5 宝箱 + 8 日常 + 真 7 日 14 任务 + 16 千秋成就 + 密令兑换）。
    /// </summary>
    public sealed partial class DioramaHudView
    {
        public event Action OnUnlockTerritoryV10;
        public event Action OnRoyalExpansionV10;
        public event Action OnPromoteMilitaryRank;
        public event Action<bool> OnClaimIdleTerritory; // doubledByAd
        public event Action<int> OnClaimDailyQuest;
        public event Action<int> OnClaimDailyActiveChest;
        public event Action<int> OnClaimSevenDayTask;
        public event Action<int> OnClaimAchievement;
        public event Action<string> OnRedeemGiftCode;
        public event Action OnUnlockSeasonPassAd;
        public event Action<int, bool> OnClaimSeasonPassTier; // (tier1Based, advanced)
        public event Action<FeatureId, int> OnQuestJumpToFeature; // (targetFeature, subTab)

        // ==================== 1. 60 格九州领地大地图 ====================
        GameObject _terrV10Modal;
        Text _tv10TitleTxt, _tv10BuffTxt, _tv10WoodTxt;
        Text _tv10IdleTxt, _tv10NextTileNameTxt, _tv10NextTileDescTxt, _tv10UnlockBtnTxt;
        Text _tv10RankTxt, _tv10RankBtnTxt;
        Button _tv10Idle1xBtn, _tv10Idle2xBtn, _tv10UnlockBtn, _tv10RankBtn;
        readonly List<HexTileNodeUi> _tv10HexNodes = new List<HexTileNodeUi>();
        readonly List<Image> _tv10RoadLines = new List<Image>();
        int _tv10NextPulseIdx = -1;
        GameSession _tv10LastSession;

        sealed class HexTileNodeUi
        {
            public Image Bg;
            public Image Icon;
            public Text Label;
            public Button Btn;
            public int TileIndex;
        }

        // ==================== 2. 军务枢纽（4 子页签：每日 / 七日 / 成就 / S1赛季战令 + 密令兑换） ====================
        GameObject _questV10Modal;
        GameObject _qv10DailyPane, _qv10SevenPane, _qv10AchievePane, _qv10PassPane;
        Button _qv10TabDailyBtn, _qv10TabSevenBtn, _qv10TabAchBtn, _qv10TabPassBtn;
        Text _qv10ActiveScoreTxt, _qv10SevenHdrTxt;
        Text _qv10PassTitleTxt, _qv10PassExpTxt, _qv10PassUnlockBtnTxt;
        Image _qv10ActiveFill, _qv10PassExpFill;
        Button _qv10PassUnlockBtn;
        readonly List<ActiveChestUi> _qv10ActiveChests = new List<ActiveChestUi>();
        readonly List<QuestRowUi> _qv10DailyRows = new List<QuestRowUi>();
        readonly List<QuestRowUi> _qv10SevenRows = new List<QuestRowUi>();
        readonly List<QuestRowUi> _qv10AchRows = new List<QuestRowUi>();
        readonly List<SeasonPassRowUi> _qv10PassRows = new List<SeasonPassRowUi>();
        InputField _qv10GiftInput;
        int _qv10ActiveSubTab;

        sealed class SeasonPassRowUi
        {
            public Text TierTxt, FreeTxt, AdvTxt;
            public Button FreeBtn, AdvBtn;
            public Image FreeBtnBg, AdvBtnBg;
            public Text FreeBtnTxt, AdvBtnTxt;
        }

        sealed class ActiveChestUi
        {
            public Image Bg;
            public Text PtsTxt, StateTxt;
            public Button Btn;
        }

        sealed class QuestRowUi
        {
            public Image Bg;
            public Image RewardIcon;
            public Text TitleTxt, SubTxt, ProgTxt, BtnTxt;
            public Button ActionBtn;
            public Image ActionBtnBg;
        }

        void BuildV10TerritoryAndQuestModals(RectTransform root)
        {
            BuildTerritoryV10Modal(root);
            BuildQuestHubV10Modal(root);
        }

        public void HideV10TerritoryAndQuestModals()
        {
            if (_terrV10Modal != null) _terrV10Modal.SetActive(false);
            if (_questV10Modal != null) _questV10Modal.SetActive(false);
        }

        public void ShowTerritoryV10Modal(GameSession session)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllV10Modals();
            _tv10LastSession = session;
            if (_terrV10Modal != null) _terrV10Modal.SetActive(true);
            RefreshTerritoryV10Modal(session);
        }

        public void RefreshTerritoryV10Modal(GameSession session)
        {
            if (session == null || _terrV10Modal == null) return;
            _tv10LastSession = session;
            var p = session.Progress;
            p.EnsureV10Integrity(session.NowUtcSec);

            int unlocked = Mathf.Clamp(p.TerritoryTilesUnlocked, 0, 60);
            int regionIdx = Mathf.Clamp(unlocked / 10, 0, MasterCatalog.TerritoryRegionTitles.Length - 1);
            string regionTitle = MasterCatalog.TerritoryRegionTitles[regionIdx];
            if (_tv10TitleTxt != null) _tv10TitleTxt.text = $"{regionTitle}  ·  光复 {unlocked}/60 格";
            if (_tv10WoodTxt != null) _tv10WoodTxt.text = $"木材 {p.Wood:N0}";

            int atkPct = Mathf.RoundToInt((p.TerritoryAtkMultiplier - 1f) * 100f);
            int hpPct = Mathf.RoundToInt((p.TerritoryHpMultiplier - 1f) * 100f);
            string royalTag = p.RoyalExpansionRank > 0 ? $"  ·  王城扩建 {p.RoyalExpansionRank}阶" : "";
            if (_tv10BuffTxt != null)
                _tv10BuffTxt.text = $"九州全局光环：全军攻击 +{atkPct}%  ·  全军生命 +{hpPct}%{royalTag}";

            // 12h 离线挂机征收条
            int maxH = session.LiveOps?.tuning != null ? Math.Max(4, session.LiveOps.tuning.offlineMaxHours) : 12;
            var idle = EconomyService.ComputeIdleTerritoryRewards(p, session.NowUtcSec, maxH);
            if (_tv10IdleTxt != null)
            {
                _tv10IdleTxt.text = idle.IsEmpty
                    ? "领地税赋正在积攒中（每小时按已光复领地自动产铜钱/木材）"
                    : $"待征收税赋：铜钱 +{idle.Coins}  ·  木材 +{idle.Wood}  ·  残卷 +{idle.Scrolls}";
            }
            if (_tv10Idle1xBtn != null) _tv10Idle1xBtn.interactable = !idle.IsEmpty;
            if (_tv10Idle2xBtn != null) _tv10Idle2xBtn.interactable = !idle.IsEmpty && p.DailyOffline2xCount < 2;

            // 军衔殿堂（铜钱高阶吞吐阀）状态刷新
            if (_tv10RankTxt != null)
            {
                string rTitle = EconomyService.MilitaryRankTitle(p.MilitaryRank);
                _tv10RankTxt.text = $"军衔【{rTitle}】{p.MilitaryRank}/30阶 · 永久攻血 +{(p.MilitaryRank * 1.5f):F1}%";
            }
            if (_tv10RankBtn != null && _tv10RankBtnTxt != null)
            {
                if (p.MilitaryRank >= 30)
                {
                    _tv10RankBtnTxt.text = "已封顶";
                    _tv10RankBtn.interactable = false;
                }
                else
                {
                    int rCost = EconomyService.MilitaryRankCoinCost(p.MilitaryRank);
                    _tv10RankBtnTxt.text = $"晋升 ({rCost:N0}币)";
                    _tv10RankBtn.interactable = p.Coins >= rCost;
                }
            }

            // 60 格真实螺旋六边形节点着色 + 黄金征服连线 + 第 36 格传国玉玺标记
            _tv10NextPulseIdx = unlocked < 60 ? unlocked : -1;
            for (int i = 0; i < _tv10RoadLines.Count; i++)
            {
                bool lit = i + 1 < unlocked;
                bool next = i + 1 == unlocked;
                _tv10RoadLines[i].color = lit ? new Color(0.96f, 0.80f, 0.34f, 0.88f)
                                       : next ? new Color(1.00f, 0.88f, 0.42f, 0.65f)
                                       : new Color(0.32f, 0.42f, 0.44f, 0.38f);
            }
            for (int i = 0; i < _tv10HexNodes.Count && i < MasterCatalog.TerritoryTiles.Length; i++)
            {
                var ui = _tv10HexNodes[i];
                var tile = MasterCatalog.TerritoryTiles[i];
                bool isOpen = i < unlocked;
                bool isNext = i == unlocked && unlocked < 60;
                bool isSealTile = i == 35;
                ui.Bg.rectTransform.localScale = Vector3.one;
                if (isOpen)
                {
                    ui.Bg.sprite = GetUiSprite("ui_btn_hud_circle");
                    ui.Bg.color = isSealTile ? new Color(1.00f, 0.86f, 0.28f, 1f)
                                : tile.Kind == TerritoryTileKind.MysteryVault ? new Color(0.96f, 0.74f, 0.24f, 1f)
                                : tile.Kind == TerritoryTileKind.GoldVein     ? new Color(0.28f, 0.82f, 0.56f, 1f)
                                : tile.Kind == TerritoryTileKind.RunePavilion ? new Color(0.32f, 0.72f, 0.96f, 1f)
                                : new Color(0.28f, 0.76f, 0.54f, 1f);
                    // 1:1 呼应《占城大师》cn1_80 实景领地岛：已光复格直接点亮微缩实体建筑图标（粮仓/连弩营/箭楼/金宝箱/玉玺）！
                    if (ui.Icon != null)
                    {
                        ui.Icon.gameObject.SetActive(true);
                        ui.Icon.sprite = isSealTile ? GetUiSprite("icon_artifact_seal")
                                       : tile.Kind == TerritoryTileKind.MysteryVault ? GetUiSprite("icon_chest_gold")
                                       : tile.Kind == TerritoryTileKind.GoldVein     ? GetArtSprite("Art/Buildings/bld_granary")
                                       : tile.Kind == TerritoryTileKind.RunePavilion ? GetArtSprite("Art/Buildings/bld_bar_archer")
                                       : GetArtSprite("Art/Buildings/bld_tower_pagoda");
                    }
                    ui.Label.text = "";
                    ui.Btn.interactable = false;
                }
                else if (isNext)
                {
                    ui.Bg.sprite = GetUiSprite("ui_btn_gold");
                    ui.Bg.color = Color.white;
                    if (ui.Icon != null) ui.Icon.gameObject.SetActive(false);
                    ui.Label.text = "拓";
                    ui.Label.color = Color.white;
                    ui.Btn.interactable = true;
                }
                else
                {
                    ui.Bg.sprite = GetUiSprite("ui_btn_hud_circle");
                    ui.Bg.color = isSealTile ? new Color(0.84f, 0.62f, 0.22f, 0.98f) : new Color(0.26f, 0.36f, 0.38f, 0.90f);
                    if (ui.Icon != null)
                    {
                        ui.Icon.gameObject.SetActive(isSealTile);
                        if (isSealTile) ui.Icon.sprite = GetUiSprite("icon_artifact_seal");
                    }
                    ui.Label.text = isSealTile ? "" : (i + 1).ToString();
                    ui.Label.color = new Color(0.82f, 0.88f, 0.88f, 0.88f);
                    ui.Btn.interactable = false;
                }
            }

            // 底部行动卡：60 格前拓土 / 60 格满后无缝切王城扩建吞吐阀
            if (unlocked < 60)
            {
                var next = MasterCatalog.TerritoryTiles[unlocked];
                int cost = EconomyService.TerritoryTileWoodCost(unlocked);
                bool canAfford = p.Wood >= cost;
                if (_tv10NextTileNameTxt != null) _tv10NextTileNameTxt.text = $"下一待光复地块 [{unlocked + 1}/60]：{next.Name}";
                string extra = unlocked == 35 ? "（第 36 格额外解锁传奇宝物【传国玉玺】！）" : "";
                if (_tv10NextTileDescTxt != null) _tv10NextTileDescTxt.text = $"{next.AuraDesc}{extra}";
                if (_tv10UnlockBtnTxt != null) _tv10UnlockBtnTxt.text = canAfford ? $"耗 {cost} 木材 · 立即拓土" : $"木材不足 ({p.Wood}/{cost})";
                if (_tv10UnlockBtn != null) _tv10UnlockBtn.interactable = canAfford;
            }
            else
            {
                int cost = EconomyService.RoyalExpansionWoodCost(p.RoyalExpansionRank);
                bool canAfford = p.Wood >= cost;
                if (_tv10NextTileNameTxt != null) _tv10NextTileNameTxt.text = $"★ 九州全境光复 · 王城扩建第 {p.RoyalExpansionRank + 1} 阶 ★";
                if (_tv10NextTileDescTxt != null) _tv10NextTileDescTxt.text = "消耗木材永久提升全军攻血 +2%，并立获 80 玉璧 + 60 残卷！";
                if (_tv10UnlockBtnTxt != null) _tv10UnlockBtnTxt.text = canAfford ? $"耗 {cost} 木材 · 王城扩建" : $"木材不足 ({p.Wood}/{cost})";
                if (_tv10UnlockBtn != null) _tv10UnlockBtn.interactable = canAfford;
            }
        }

        public void ShowQuestHubV10Modal(GameSession session, int subTab = 0)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideProfileModal();
            HideAllV10Modals();
            if (_questV10Modal != null) _questV10Modal.SetActive(true);
            SwitchQuestSubTab(subTab);
            RefreshQuestHubV10Modal(session);
        }

        void SwitchQuestSubTab(int subTab)
        {
            _qv10ActiveSubTab = Mathf.Clamp(subTab, 0, 3);
            if (_qv10DailyPane != null) _qv10DailyPane.SetActive(_qv10ActiveSubTab == 0);
            if (_qv10SevenPane != null) _qv10SevenPane.SetActive(_qv10ActiveSubTab == 1);
            if (_qv10AchievePane != null) _qv10AchievePane.SetActive(_qv10ActiveSubTab == 2);
            if (_qv10PassPane != null) _qv10PassPane.SetActive(_qv10ActiveSubTab == 3);
            if (_qv10TabDailyBtn != null) _qv10TabDailyBtn.GetComponent<Image>().sprite = GetUiSprite(_qv10ActiveSubTab == 0 ? "ui_btn_gold" : "ui_btn_slate");
            if (_qv10TabSevenBtn != null) _qv10TabSevenBtn.GetComponent<Image>().sprite = GetUiSprite(_qv10ActiveSubTab == 1 ? "ui_btn_gold" : "ui_btn_slate");
            if (_qv10TabAchBtn != null) _qv10TabAchBtn.GetComponent<Image>().sprite = GetUiSprite(_qv10ActiveSubTab == 2 ? "ui_btn_gold" : "ui_btn_slate");
            if (_qv10TabPassBtn != null) _qv10TabPassBtn.GetComponent<Image>().sprite = GetUiSprite(_qv10ActiveSubTab == 3 ? "ui_btn_gold" : "ui_btn_slate");
        }

        public void RefreshQuestHubV10Modal(GameSession session)
        {
            if (session == null || _questV10Modal == null) return;
            var p = session.Progress;
            p.EnsureV10Integrity(session.NowUtcSec);
            float scale = EconomyService.GetStageEconomyScale(Math.Max(1, p.HighestCampaignStage));

            // 1. 每日活跃 5 宝箱 + 8 日常
            if (_qv10ActiveScoreTxt != null) _qv10ActiveScoreTxt.text = $"今日军务活跃度：{p.DailyActivePoints} / 100（满 100 必得赵云碎片！）";
            if (_qv10ActiveFill != null) _qv10ActiveFill.fillAmount = Mathf.Clamp01(p.DailyActivePoints / 100f);

            for (int i = 0; i < _qv10ActiveChests.Count && i < MasterCatalog.DailyActiveThresholds.Length; i++)
            {
                int need = MasterCatalog.DailyActiveThresholds[i];
                bool claimed = (p.DailyActiveChestMask & (1 << i)) != 0;
                bool ready = !claimed && p.DailyActivePoints >= need;
                var ui = _qv10ActiveChests[i];
                ui.PtsTxt.text = $"{need}活跃";
                ui.StateTxt.text = claimed ? "已领" : (ready ? "★领取" : "未达");
                ui.StateTxt.color = ready ? ColGoldTrim : (claimed ? new Color(0.68f, 0.74f, 0.72f, 0.86f) : ColCreamText);
                ui.Bg.sprite = GetUiSprite(ready ? "ui_card_gold" : "ui_card_mahogany");
                ui.Btn.interactable = ready;
            }

            for (int i = 0; i < _qv10DailyRows.Count && i < MasterCatalog.DailyQuests.Length; i++)
            {
                var q = MasterCatalog.DailyQuests[i];
                var ui = _qv10DailyRows[i];
                int cur = Mathf.Min(q.Target, p.DailyQuestProgress[i]);
                bool claimed = (p.DailyQuestClaimedMask & (1 << i)) != 0;
                bool done = cur >= q.Target;
                int cRew = (int)Math.Round(q.BaseCoins * scale);
                int wRew = (int)Math.Round(q.BaseWood * scale);

                ui.TitleTxt.text = $"{q.Title}  (+{q.ActivePoints}活跃)";
                if (ui.RewardIcon != null) ui.RewardIcon.sprite = GetUiSprite("icon_coin");
                ui.SubTxt.text = $"+{cRew}  |  +{wRew}木" + (q.Scrolls > 0 ? $"  |  +{q.Scrolls}卷" : "");
                ui.ProgTxt.text = $"{cur}/{q.Target}";
                ui.BtnTxt.text = claimed ? "已领取" : (done ? "领 取" : "前 往");
                ui.ActionBtnBg.sprite = GetUiSprite(claimed ? "ui_btn_slate" : (done ? "ui_btn_gold" : "ui_btn_jade"));
                ui.BtnTxt.color = (!claimed && done) ? ColDarkInk : ColCreamText;
                foreach (var eff in ui.BtnTxt.GetComponents<Shadow>()) eff.enabled = claimed || !done;
                ui.ActionBtn.interactable = !claimed;
            }

            // 2. 开国真 7 日 14 任务
            if (_qv10SevenHdrTxt != null)
                _qv10SevenHdrTxt.text = $"当前累计登录第 {p.LoginDays} 天 · 第5日送宝物【连环美人计】· 第7日送传奇【战神吕布】！";

            for (int i = 0; i < _qv10SevenRows.Count && i < MasterCatalog.SevenDayTasks.Length; i++)
            {
                var t = MasterCatalog.SevenDayTasks[i];
                var ui = _qv10SevenRows[i];
                int cur = Mathf.Min(t.Target, QuestGoalRegistry.ReadCumulative(p, t.Goal));
                bool dayOpen = t.UnlockDay <= p.LoginDays;
                bool claimed = (p.SevenDayClaimedMask & (1 << i)) != 0;
                bool ready = dayOpen && !claimed && cur >= t.Target;

                ui.TitleTxt.text = $"[第{t.UnlockDay}日] {t.Title}";
                if (ui.RewardIcon != null) ui.RewardIcon.sprite = GetUiSprite("icon_jade");
                string bonus = t.BonusArtifactId >= 0 ? $" · {MasterCatalog.Artifacts[t.BonusArtifactId].Name}"
                             : t.BonusCardId >= 0 ? $" · {MasterCatalog.GetCard(t.BonusCardId).Name}×{t.BonusCardFrags}" : "";
                ui.SubTxt.text = $"+{t.JadeReward}玉  |  +{t.CoinsReward}币{bonus}";
                ui.ProgTxt.text = $"{cur}/{t.Target}";
                ui.BtnTxt.text = claimed ? "已领取" : (!dayOpen ? $"第{t.UnlockDay}天开" : (ready ? "领 取" : "前 往"));
                ui.ActionBtnBg.sprite = GetUiSprite(claimed || !dayOpen ? "ui_btn_slate" : (ready ? "ui_btn_gold" : "ui_btn_jade"));
                ui.BtnTxt.color = (!claimed && dayOpen && ready) ? ColDarkInk : ColCreamText;
                foreach (var eff in ui.BtnTxt.GetComponents<Shadow>()) eff.enabled = claimed || !dayOpen || !ready;
                ui.ActionBtn.interactable = !claimed && dayOpen;
            }

            // 3. 16 千秋成就
            for (int i = 0; i < _qv10AchRows.Count && i < MasterCatalog.Achievements.Length; i++)
            {
                var a = MasterCatalog.Achievements[i];
                var ui = _qv10AchRows[i];
                int cur = Mathf.Min(a.Target, QuestGoalRegistry.ReadCumulative(p, a.Goal));
                bool claimed = (p.AchievementClaimedMask & (1 << i)) != 0;
                bool ready = !claimed && cur >= a.Target;

                ui.TitleTxt.text = a.Title;
                if (ui.RewardIcon != null) ui.RewardIcon.sprite = GetUiSprite("icon_jade");
                ui.SubTxt.text = $"+{a.JadeReward}玉  |  +{a.ScrollsReward}残卷";
                ui.ProgTxt.text = $"{cur}/{a.Target}";
                ui.BtnTxt.text = claimed ? "已达成" : (ready ? "领 取" : "进行中");
                ui.ActionBtnBg.sprite = GetUiSprite(claimed ? "ui_btn_slate" : (ready ? "ui_btn_gold" : "ui_btn_jade"));
                ui.BtnTxt.color = (!claimed && ready) ? ColDarkInk : ColCreamText;
                foreach (var eff in ui.BtnTxt.GetComponents<Shadow>()) eff.enabled = claimed || !ready;
                ui.ActionBtn.interactable = ready;
            }

            // 4. S1 14日纯IAA赛季战令刷新
            int perTier = SeasonPassService.GetExpPerTier(session.LiveOps);
            int maxExp = SeasonPassService.MaxTiers * perTier;
            int reached = SeasonPassService.EvaluateReachedTier(p.SeasonPassExp, session.LiveOps);
            string sTitle = SeasonPassService.GetActiveSeasonTitle(session.LiveOps);
            if (_qv10PassTitleTxt != null)
                _qv10PassTitleTxt.text = $"{sTitle} · 14日演武战令 (攻血 +{reached * 0.5f:F1}%)";
            if (_qv10PassExpTxt != null)
                _qv10PassExpTxt.text = $"当前第 {reached}/{SeasonPassService.MaxTiers} 阶 · 军功 {p.SeasonPassExp}/{maxExp}";
            if (_qv10PassExpFill != null)
                _qv10PassExpFill.fillAmount = Mathf.Clamp01(maxExp > 0 ? p.SeasonPassExp / (float)maxExp : 0f);
            if (_qv10PassUnlockBtn != null && _qv10PassUnlockBtnTxt != null)
            {
                _qv10PassUnlockBtn.interactable = !p.SeasonPassAdvUnlocked;
                _qv10PassUnlockBtnTxt.text = p.SeasonPassAdvUnlocked ? "进阶已激活" : "观礼激活进阶";
            }
            for (int i = 0; i < _qv10PassRows.Count && i < SeasonPassService.Tiers.Length; i++)
            {
                var td = SeasonPassService.Tiers[i];
                var r = _qv10PassRows[i];
                int bit = 1 << i;
                bool unlocked = td.Tier <= reached;
                bool fClaimed = (p.SeasonPassFreeMask & bit) != 0;
                bool aClaimed = (p.SeasonPassAdvMask & bit) != 0;
                bool fReady = unlocked && !fClaimed;
                bool aReady = unlocked && p.SeasonPassAdvUnlocked && !aClaimed;

                r.TierTxt.text = $"{td.Tier}阶";
                r.FreeTxt.text = td.FreeDesc;
                r.AdvTxt.text = td.AdvDesc;

                r.FreeBtnTxt.text = fClaimed ? "已领" : (fReady ? "领取" : "未达");
                r.FreeBtnBg.sprite = GetUiSprite(fClaimed ? "ui_btn_slate" : (fReady ? "ui_btn_gold" : "ui_btn_jade"));
                r.FreeBtn.interactable = fReady;

                r.AdvBtnTxt.text = aClaimed ? "已领" : (!p.SeasonPassAdvUnlocked ? "观礼开" : (aReady ? "领取" : "未达"));
                r.AdvBtnBg.sprite = GetUiSprite(aClaimed ? "ui_btn_slate" : (aReady ? "ui_btn_gold" : "ui_btn_jade"));
                r.AdvBtn.interactable = aReady || !p.SeasonPassAdvUnlocked;
            }
        }

        // ==================== 构建：60 格九州领地大地图 ====================

        void BuildTerritoryV10Modal(RectTransform root)
        {
            _terrV10Modal = MakePanel("V10TerritoryModal", root, new Color(0.03f, 0.06f, 0.06f, 0.88f));
            StretchModalBackdrop(_terrV10Modal.GetComponent<RectTransform>());

            var box = MakeSlicedBox("TerrV10Box", _terrV10Modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(996, 1580), "ui_panel_modal");

            var ribbon = MakeSlicedBox("TerrRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, 34), new Vector2(780, 124), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "九州大地图  拓土开疆", _brushFont, 58, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(640, 80);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseTerrV10X", box, new Vector2(-18, -18), () => _terrV10Modal.SetActive(false));

            // 顶栏：州域头衔 + 木材余额 + 全局光环
            _tv10TitleTxt = MakeText("TV10Title", box, "一阶 · 桃园新邑 · 光复 0/60 格", _heavyFont, 27, ColGoldTrim, TextAnchor.MiddleLeft);
            _tv10TitleTxt.rectTransform.anchorMin = _tv10TitleTxt.rectTransform.anchorMax = _tv10TitleTxt.rectTransform.pivot = new Vector2(0, 1);
            _tv10TitleTxt.rectTransform.anchoredPosition = new Vector2(44, -104); _tv10TitleTxt.rectTransform.sizeDelta = new Vector2(640, 40);

            var wPill = MakeSlicedBox("TV10WoodPill", box, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-42, -98), new Vector2(256, 54), "ui_pill_gold");
            MakeIcon("WI", wPill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(36, 36), "icon_wood");
            _tv10WoodTxt = MakeText("WT", wPill, "木材 0", _heavyFont, 23, ColCreamText, TextAnchor.MiddleLeft);
            _tv10WoodTxt.rectTransform.anchorMin = Vector2.zero; _tv10WoodTxt.rectTransform.anchorMax = Vector2.one;
            _tv10WoodTxt.rectTransform.offsetMin = new Vector2(56, 2); _tv10WoodTxt.rectTransform.offsetMax = new Vector2(-10, 2);

            _tv10BuffTxt = MakeText("TV10Buff", box, "九州全局光环：全军攻击 +0% · 全军生命 +0%", _boldFont, 22, ColJadeBright, TextAnchor.MiddleLeft);
            _tv10BuffTxt.rectTransform.anchorMin = _tv10BuffTxt.rectTransform.anchorMax = _tv10BuffTxt.rectTransform.pivot = new Vector2(0, 1);
            _tv10BuffTxt.rectTransform.anchoredPosition = new Vector2(44, -148); _tv10BuffTxt.rectTransform.sizeDelta = new Vector2(900, 34);

            // 12h 离线挂机税赋条
            var idleBar = MakeSlicedBox("IdleTaxBar", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -192), new Vector2(912, 136), "ui_panel_parchment_inner");
            _tv10IdleTxt = MakeText("IdleTxt", idleBar, "待征收税赋：铜钱 +0 · 木材 +0", _heavyFont, 23, ColDarkInk, TextAnchor.MiddleLeft);
            _tv10IdleTxt.rectTransform.anchorMin = new Vector2(0, 1); _tv10IdleTxt.rectTransform.anchorMax = new Vector2(1, 1); _tv10IdleTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _tv10IdleTxt.rectTransform.anchoredPosition = new Vector2(0, -14); _tv10IdleTxt.rectTransform.sizeDelta = new Vector2(-40, 34);

            _tv10Idle1xBtn = MakeArtButton("Idle1xBtn", idleBar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-216, 18), new Vector2(400, 66), UiBtnStyle.Slate, "普通征收 (1×)", 24, out _);
            _tv10Idle1xBtn.onClick.AddListener(() => OnClaimIdleTerritory?.Invoke(false));
            _tv10Idle2xBtn = MakeArtButton("Idle2xBtn", idleBar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(216, 18), new Vector2(400, 66), UiBtnStyle.Gold, "★ 观礼双倍征收 (2×)", 24, out _);
            _tv10Idle2xBtn.onClick.AddListener(() => OnClaimIdleTerritory?.Invoke(true));

            // 60 格交互式螺旋六边形沙盘视口（铺皇家青瓷六边形暗纹 + 鎏金征服路线 + 玉质发光地块！）
            var mapPanel = MakeSlicedBox("Hex60Canvas", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, 6), new Vector2(912, 824), "ui_card_mahogany");
            mapPanel.gameObject.AddComponent<RectMask2D>();
            var hexBgGo = new GameObject("MapHexWaterBg");
            hexBgGo.transform.SetParent(mapPanel, false);
            var hbgRt = hexBgGo.AddComponent<RectTransform>();
            StretchFull(hbgRt, 8f);
            var hexBgImg = hexBgGo.AddComponent<Image>();
            hexBgImg.sprite = GetUiSprite("ui_lobby_hex_bg");
            hexBgImg.preserveAspect = true;
            hexBgImg.color = new Color(0.82f, 0.96f, 0.92f, 0.42f);
            hexBgImg.raycastTarget = false;
            var arf = hexBgGo.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            arf.aspectRatio = 1080f / 1920f;

            var legend = MakeText("Legend", mapPanel, "粮仓·金矿   弩营·兵法   箭楼·烽火   宝箱·奇遇   玉玺·36格赠传奇", _boldFont, 18, new Color(0.94f, 0.96f, 0.90f, 0.94f), TextAnchor.MiddleCenter);
            legend.rectTransform.anchorMin = new Vector2(0, 1); legend.rectTransform.anchorMax = new Vector2(1, 1); legend.rectTransform.pivot = new Vector2(0.5f, 1);
            legend.rectTransform.anchoredPosition = new Vector2(0, -16); legend.rectTransform.sizeDelta = new Vector2(-24, 30);
            AddShadowOutline(legend.gameObject, new Color(0.03f, 0.06f, 0.06f, 0.92f));

            _tv10HexNodes.Clear();
            _tv10RoadLines.Clear();
            float hexSize = 46.5f;
            float sqrt3 = Mathf.Sqrt(3f);
            var rawPts = new Vector2[MasterCatalog.TerritoryTiles.Length];
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < MasterCatalog.TerritoryTiles.Length; i++)
            {
                var tile = MasterCatalog.TerritoryTiles[i];
                float px = hexSize * (sqrt3 * tile.Q + sqrt3 * 0.5f * tile.R);
                float py = hexSize * (1.5f * tile.R);
                rawPts[i] = new Vector2(px, py);
                if (px < minX) minX = px; if (px > maxX) maxX = px;
                if (py < minY) minY = py; if (py > maxY) maxY = py;
            }
            Vector2 centerShift = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f + 16f);

            // 先铺 59 段拓土路线连线（位于节点下方）
            for (int i = 0; i < rawPts.Length - 1; i++)
            {
                Vector2 a = rawPts[i] - centerShift;
                Vector2 b = rawPts[i + 1] - centerShift;
                Vector2 mid = (a + b) * 0.5f;
                Vector2 diff = b - a;
                float len = diff.magnitude;
                float ang = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
                var lineRt = MakeBox($"Road_{i}", mapPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    mid, new Vector2(len, 6f), new Color(0.32f, 0.42f, 0.44f, 0.42f));
                lineRt.localRotation = Quaternion.Euler(0f, 0f, ang);
                var img = lineRt.GetComponent<Image>();
                img.raycastTarget = false;
                _tv10RoadLines.Add(img);
            }

            // 再铺 60 枚精确居正的六边形领地节点
            for (int i = 0; i < MasterCatalog.TerritoryTiles.Length; i++)
            {
                int idx = i;
                Vector2 pt = rawPts[i] - centerShift;
                var nodeRt = MakeSlicedBox($"HexTile_{i}", mapPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    pt, new Vector2(68, 68), "ui_btn_hud_circle");
                var img = nodeRt.GetComponent<Image>();
                img.type = Image.Type.Sliced;
                var btn = nodeRt.gameObject.AddComponent<Button>();
                nodeRt.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() => OnUnlockTerritoryV10?.Invoke());

                var icoGo = new GameObject("MiniBld");
                icoGo.transform.SetParent(nodeRt, false);
                StretchFull(icoGo.AddComponent<RectTransform>(), 8f);
                var icoImg = icoGo.AddComponent<Image>();
                icoImg.preserveAspect = true;
                icoImg.raycastTarget = false;
                icoGo.SetActive(false);

                var lbl = MakeText("L", nodeRt, (i + 1).ToString(), _heavyFont, 20, ColCreamText, TextAnchor.MiddleCenter);
                StretchFull(lbl.rectTransform);
                AddShadowOutline(lbl.gameObject, new Color(0.04f, 0.04f, 0.04f, 0.94f));

                _tv10HexNodes.Add(new HexTileNodeUi { Bg = img, Icon = icoImg, Label = lbl, Btn = btn, TileIndex = idx });
            }

            // 底部下一格详情 & 拓土/王城扩建行动卡 + 军衔殿堂铜钱晋升条
            var actBox = MakeSlicedBox("TerrActionCard", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 26), new Vector2(912, 294), "ui_panel_parchment_inner");

            var rankStrip = MakeSlicedBox("MilitaryRankBar", actBox, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -10), new Vector2(868, 68), "ui_card_gold");
            _tv10RankTxt = MakeText("RankT", rankStrip, "军衔【义军百夫长】0/30阶 · 永久攻血 +0.0%", _heavyFont, 22, ColCreamText, TextAnchor.MiddleLeft);
            _tv10RankTxt.rectTransform.anchorMin = Vector2.zero; _tv10RankTxt.rectTransform.anchorMax = Vector2.one;
            _tv10RankTxt.rectTransform.offsetMin = new Vector2(18, 2); _tv10RankTxt.rectTransform.offsetMax = new Vector2(-248, 2);
            AddShadowOutline(_tv10RankTxt.gameObject, new Color(0.06f, 0.03f, 0.01f, 0.92f));
            _tv10RankBtn = MakeArtButton("PromoteRankBtn", rankStrip, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(-10, 0), new Vector2(228, 56), UiBtnStyle.Jade, "晋升 (4,200币)", 22, out _tv10RankBtnTxt);
            _tv10RankBtn.onClick.AddListener(() => OnPromoteMilitaryRank?.Invoke());

            _tv10NextTileNameTxt = MakeText("NName", actBox, "下一待光复地块", _heavyFont, 26, ColDarkInk, TextAnchor.MiddleCenter);
            _tv10NextTileNameTxt.rectTransform.anchorMin = new Vector2(0, 1); _tv10NextTileNameTxt.rectTransform.anchorMax = new Vector2(1, 1); _tv10NextTileNameTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _tv10NextTileNameTxt.rectTransform.anchoredPosition = new Vector2(0, -84); _tv10NextTileNameTxt.rectTransform.sizeDelta = new Vector2(-40, 36);

            _tv10NextTileDescTxt = MakeText("NDesc", actBox, "", _boldFont, 21, new Color(0.24f, 0.34f, 0.28f, 1f), TextAnchor.MiddleCenter);
            _tv10NextTileDescTxt.rectTransform.anchorMin = new Vector2(0, 1); _tv10NextTileDescTxt.rectTransform.anchorMax = new Vector2(1, 1); _tv10NextTileDescTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _tv10NextTileDescTxt.rectTransform.anchoredPosition = new Vector2(0, -124); _tv10NextTileDescTxt.rectTransform.sizeDelta = new Vector2(-48, 48);

            _tv10UnlockBtn = MakeArtButton("TerrUnlockMainBtn", actBox, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 18), new Vector2(760, 86), UiBtnStyle.Jade, "耗木材 · 立即拓土", 30, out _tv10UnlockBtnTxt);
            _tv10UnlockBtn.onClick.AddListener(() =>
            {
                if (_tv10LastSession != null && _tv10LastSession.Progress.TerritoryTilesUnlocked >= 60)
                    OnRoyalExpansionV10?.Invoke();
                else
                    OnUnlockTerritoryV10?.Invoke();
            });

            _terrV10Modal.SetActive(false);
        }

        // ==================== 构建：军务枢纽（3 子页签 + 密令兑换） ====================

        void BuildQuestHubV10Modal(RectTransform root)
        {
            _questV10Modal = MakePanel("V10QuestModal", root, new Color(0.03f, 0.06f, 0.06f, 0.88f));
            StretchModalBackdrop(_questV10Modal.GetComponent<RectTransform>());

            var box = MakeSlicedBox("QuestV10Box", _questV10Modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(996, 1560), "ui_panel_modal");

            var ribbon = MakeSlicedBox("QuestRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, 34), new Vector2(780, 124), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "军务大殿  建功立业", _brushFont, 58, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8); hdr.rectTransform.sizeDelta = new Vector2(620, 80);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseQuestV10X", box, new Vector2(-18, -18), () => _questV10Modal.SetActive(false));

            _qv10TabDailyBtn = MakeArtButton("TabQDaily", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-336, -104), new Vector2(214, 66), UiBtnStyle.Gold, "每日活跃", 24, out _);
            _qv10TabDailyBtn.onClick.AddListener(() => SwitchQuestSubTab(0));
            _qv10TabSevenBtn = MakeArtButton("TabQSeven", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-112, -104), new Vector2(214, 66), UiBtnStyle.Slate, "开国七日", 24, out _);
            _qv10TabSevenBtn.onClick.AddListener(() => SwitchQuestSubTab(1));
            _qv10TabAchBtn = MakeArtButton("TabQAch", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(112, -104), new Vector2(214, 66), UiBtnStyle.Slate, "千秋成就", 24, out _);
            _qv10TabAchBtn.onClick.AddListener(() => SwitchQuestSubTab(2));
            _qv10TabPassBtn = MakeArtButton("TabQPass", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(336, -104), new Vector2(214, 66), UiBtnStyle.Slate, "赛季战令", 24, out _);
            _qv10TabPassBtn.onClick.AddListener(() => SwitchQuestSubTab(3));

            // -------- 页签 0：每日活跃 5 宝箱 + 8 任务 --------
            _qv10DailyPane = new GameObject("DailyPane");
            _qv10DailyPane.transform.SetParent(box, false);
            var dpRt = _qv10DailyPane.AddComponent<RectTransform>();
            dpRt.anchorMin = Vector2.zero; dpRt.anchorMax = Vector2.one;
            dpRt.offsetMin = new Vector2(28, 28); dpRt.offsetMax = new Vector2(-28, -182);

            var actZone = MakeSlicedBox("ActiveZone", dpRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -6), new Vector2(912, 240), "ui_panel_parchment_inner");
            _qv10ActiveScoreTxt = MakeText("ActScore", actZone, "今日军务活跃度：0 / 100", _heavyFont, 24, ColDarkInk, TextAnchor.MiddleCenter);
            _qv10ActiveScoreTxt.rectTransform.anchorMin = new Vector2(0, 1); _qv10ActiveScoreTxt.rectTransform.anchorMax = new Vector2(1, 1); _qv10ActiveScoreTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _qv10ActiveScoreTxt.rectTransform.anchoredPosition = new Vector2(0, -12); _qv10ActiveScoreTxt.rectTransform.sizeDelta = new Vector2(-30, 34);

            var trk = MakeSlicedBox("ActTrk", actZone, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(844, 22), "ui_bar_track");
            var afGo = new GameObject("AF"); afGo.transform.SetParent(trk, false); StretchFull(afGo.AddComponent<RectTransform>(), 2f);
            _qv10ActiveFill = afGo.AddComponent<Image>();
            _qv10ActiveFill.sprite = GetUiSprite("ui_bar_fill_jade");
            _qv10ActiveFill.type = Image.Type.Filled; _qv10ActiveFill.fillMethod = Image.FillMethod.Horizontal;

            _qv10ActiveChests.Clear();
            for (int i = 0; i < 5; i++)
            {
                int tierIdx = i;
                float x = (i - 2) * 172f;
                var c = MakeSlicedBox($"ActChest_{i}", actZone, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                    new Vector2(x, 16), new Vector2(160, 136), "ui_card_mahogany");
                var btn = c.gameObject.AddComponent<Button>();
                ApplyCrispButtonColors(btn);
                c.gameObject.AddComponent<UiButtonPressFeel>();
                btn.onClick.AddListener(() => OnClaimDailyActiveChest?.Invoke(tierIdx));
                MakeIcon("I", c, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(52, 52), i >= 3 ? "icon_chest_gold" : "icon_chest_wood");
                var pt = MakeText("P", c, $"{MasterCatalog.DailyActiveThresholds[i]}活跃", _heavyFont, 20, ColCreamText, TextAnchor.MiddleCenter);
                pt.rectTransform.anchoredPosition = new Vector2(0, -10); pt.rectTransform.sizeDelta = new Vector2(148, 26);
                AddShadowOutline(pt.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.92f));
                var st = MakeText("S", c, "未达", _heavyFont, 21, ColGoldTrim, TextAnchor.MiddleCenter);
                st.rectTransform.anchoredPosition = new Vector2(0, -36); st.rectTransform.sizeDelta = new Vector2(148, 26);
                AddShadowOutline(st.gameObject, new Color(0.05f, 0.04f, 0.03f, 0.92f));
                _qv10ActiveChests.Add(new ActiveChestUi { Bg = c.GetComponent<Image>(), PtsTxt = pt, StateTxt = st, Btn = btn });
            }

            var dailyContent = CreateVerticalScrollList(dpRt, "DailyList", 8, 260);
            _qv10DailyRows.Clear();
            for (int i = 0; i < MasterCatalog.DailyQuests.Length; i++)
            {
                int qIdx = i;
                var qDef = MasterCatalog.DailyQuests[i];
                var row = BuildQuestRowItem(dailyContent, $"DQ_{i}", () =>
                {
                    if (_tv10LastSession == null) { OnClaimDailyQuest?.Invoke(qIdx); return; }
                    var pr = _tv10LastSession.Progress;
                    bool done = pr.DailyQuestProgress[qIdx] >= qDef.Target;
                    if (done) OnClaimDailyQuest?.Invoke(qIdx);
                    else
                    {
                        var g = QuestGoalRegistry.Get(qDef.Goal);
                        OnQuestJumpToFeature?.Invoke(g.JumpFeature, g.JumpSubTab);
                    }
                });
                _qv10DailyRows.Add(row);
            }

            // -------- 页签 1：开国七日 14 任务 --------
            _qv10SevenPane = new GameObject("SevenPane");
            _qv10SevenPane.transform.SetParent(box, false);
            var spRt = _qv10SevenPane.AddComponent<RectTransform>();
            spRt.anchorMin = Vector2.zero; spRt.anchorMax = Vector2.one;
            spRt.offsetMin = new Vector2(28, 28); spRt.offsetMax = new Vector2(-28, -182);

            var sBanner = MakeSlicedBox("SevenBanner", spRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -6), new Vector2(912, 86), "ui_card_gold");
            _qv10SevenHdrTxt = MakeText("SHdr", sBanner, "第5日送【连环美人计】· 第7日送【战神吕布】！", _heavyFont, 22, ColCreamText, TextAnchor.MiddleCenter);
            StretchFull(_qv10SevenHdrTxt.rectTransform, 12f);
            AddShadowOutline(_qv10SevenHdrTxt.gameObject, new Color(0.06f, 0.03f, 0.02f, 0.94f));

            var sevenContent = CreateVerticalScrollList(spRt, "SevenList", 8, 104);
            _qv10SevenRows.Clear();
            for (int i = 0; i < MasterCatalog.SevenDayTasks.Length; i++)
            {
                int tIdx = i;
                var tDef = MasterCatalog.SevenDayTasks[i];
                var row = BuildQuestRowItem(sevenContent, $"SD_{i}", () =>
                {
                    if (_tv10LastSession != null && QuestGoalRegistry.ReadCumulative(_tv10LastSession.Progress, tDef.Goal) < tDef.Target)
                    {
                        var g = QuestGoalRegistry.Get(tDef.Goal);
                        OnQuestJumpToFeature?.Invoke(g.JumpFeature, g.JumpSubTab);
                    }
                    else
                    {
                        OnClaimSevenDayTask?.Invoke(tIdx);
                    }
                });
                _qv10SevenRows.Add(row);
            }

            // -------- 页签 2：16 千秋成就 + 底部密令兑换 --------
            _qv10AchievePane = new GameObject("AchievePane");
            _qv10AchievePane.transform.SetParent(box, false);
            var apRt = _qv10AchievePane.AddComponent<RectTransform>();
            apRt.anchorMin = Vector2.zero; apRt.anchorMax = Vector2.one;
            apRt.offsetMin = new Vector2(28, 28); apRt.offsetMax = new Vector2(-28, -182);

            var achContent = CreateVerticalScrollList(apRt, "AchList", 142, 8);
            _qv10AchRows.Clear();
            for (int i = 0; i < MasterCatalog.Achievements.Length; i++)
            {
                int aIdx = i;
                var row = BuildQuestRowItem(achContent, $"ACH_{i}", () => OnClaimAchievement?.Invoke(aIdx));
                _qv10AchRows.Add(row);
            }

            // 密令兑换底栏
            var giftBar = MakeSlicedBox("GiftCodeBar", apRt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 6), new Vector2(912, 122), "ui_panel_parchment_inner");
            var gHint = MakeText("GHint", giftBar, "军师密令兑换（可试：SGZC666 / SGZC888 / ZHAOYUN / CHIBI2026）", _boldFont, 19, ColDarkInk, TextAnchor.MiddleLeft);
            gHint.rectTransform.anchorMin = new Vector2(0, 1); gHint.rectTransform.anchorMax = new Vector2(1, 1); gHint.rectTransform.pivot = new Vector2(0.5f, 1);
            gHint.rectTransform.anchoredPosition = new Vector2(0, -10); gHint.rectTransform.sizeDelta = new Vector2(-40, 26);

            var inpBox = MakeSlicedBox("GiftInpBox", giftBar, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(22, 16), new Vector2(618, 66), "ui_card_stat_ivory");
            var inp = inpBox.gameObject.AddComponent<InputField>();
            var inpTxt = MakeText("Text", inpBox, "", _heavyFont, 26, ColDarkInk, TextAnchor.MiddleLeft);
            StretchFull(inpTxt.rectTransform, 14f);
            var inpPh = MakeText("Placeholder", inpBox, "输入密令如 SGZC666", _boldFont, 24, new Color(0.52f, 0.48f, 0.42f, 0.85f), TextAnchor.MiddleLeft);
            StretchFull(inpPh.rectTransform, 14f);
            inp.textComponent = inpTxt;
            inp.placeholder = inpPh;
            _qv10GiftInput = inp;

            var redeemBtn = MakeArtButton("RedeemBtn", giftBar, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-22, 16), new Vector2(228, 66), UiBtnStyle.Gold, "立即兑换", 26, out _);
            redeemBtn.onClick.AddListener(() =>
            {
                string code = _qv10GiftInput != null ? _qv10GiftInput.text : "";
                if (string.IsNullOrWhiteSpace(code)) code = "SGZC666";
                OnRedeemGiftCode?.Invoke(code);
            });

            // -------- 页签 3：14 日纯 IAA 赛季演武战令 --------
            _qv10PassPane = new GameObject("SeasonPassPane");
            _qv10PassPane.transform.SetParent(box, false);
            var ppRt = _qv10PassPane.AddComponent<RectTransform>();
            ppRt.anchorMin = Vector2.zero; ppRt.anchorMax = Vector2.one;
            ppRt.offsetMin = new Vector2(28, 28); ppRt.offsetMax = new Vector2(-28, -182);

            var pBanner = MakeSlicedBox("SeasonPassBanner", ppRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -6), new Vector2(912, 174), "ui_card_gold");
            _qv10PassTitleTxt = MakeText("PTitle", pBanner, "S1 · 赤壁烽火 · 14日演武战令", _heavyFont, 25, ColCreamText, TextAnchor.MiddleLeft);
            _qv10PassTitleTxt.rectTransform.anchorMin = new Vector2(0, 1); _qv10PassTitleTxt.rectTransform.anchorMax = new Vector2(1, 1); _qv10PassTitleTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _qv10PassTitleTxt.rectTransform.anchoredPosition = new Vector2(0, -14); _qv10PassTitleTxt.rectTransform.sizeDelta = new Vector2(-280, 36);
            AddShadowOutline(_qv10PassTitleTxt.gameObject, new Color(0.06f, 0.03f, 0.01f, 0.94f));

            _qv10PassExpTxt = MakeText("PExp", pBanner, "当前第 0/10 阶 · 军功 0/1000", _boldFont, 21, ColGoldTrim, TextAnchor.MiddleLeft);
            _qv10PassExpTxt.rectTransform.anchorMin = new Vector2(0, 1); _qv10PassExpTxt.rectTransform.anchorMax = new Vector2(1, 1); _qv10PassExpTxt.rectTransform.pivot = new Vector2(0.5f, 1);
            _qv10PassExpTxt.rectTransform.anchoredPosition = new Vector2(0, -54); _qv10PassExpTxt.rectTransform.sizeDelta = new Vector2(-280, 30);
            AddShadowOutline(_qv10PassExpTxt.gameObject, new Color(0.06f, 0.03f, 0.01f, 0.92f));

            var pTrk = MakeSlicedBox("PTrk", pBanner, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 26), new Vector2(610, 24), "ui_bar_track");
            var pfGo = new GameObject("PF"); pfGo.transform.SetParent(pTrk, false); StretchFull(pfGo.AddComponent<RectTransform>(), 2f);
            _qv10PassExpFill = pfGo.AddComponent<Image>();
            _qv10PassExpFill.sprite = GetUiSprite("ui_bar_fill_jade");
            _qv10PassExpFill.type = Image.Type.Filled; _qv10PassExpFill.fillMethod = Image.FillMethod.Horizontal;

            _qv10PassUnlockBtn = MakeArtButton("UnlockPassAdvBtn", pBanner, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(-18, 0), new Vector2(236, 72), UiBtnStyle.Jade, "观礼激活进阶", 22, out _qv10PassUnlockBtnTxt);
            _qv10PassUnlockBtn.onClick.AddListener(() => OnUnlockSeasonPassAd?.Invoke());

            var passContent = CreateVerticalScrollList(ppRt, "SeasonPassList", 8, 192);
            _qv10PassRows.Clear();
            for (int i = 0; i < SeasonPassService.Tiers.Length; i++)
            {
                int tierNum = i + 1;
                var row = MakeSlicedBox($"PassTier_{tierNum}", passContent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(884, 118), "ui_card_stat_ivory");
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 118f;

                var badge = MakeSlicedBox("TierBadge", row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                    new Vector2(14, 0), new Vector2(76, 76), "ui_card_gold");
                var tTxt = MakeText("TT", badge, $"{tierNum}阶", _heavyFont, 24, ColCreamText, TextAnchor.MiddleCenter);
                StretchFull(tTxt.rectTransform, 2f);
                AddShadowOutline(tTxt.gameObject, new Color(0.06f, 0.03f, 0.01f, 0.94f));

                var fTxt = MakeText("FT", row, "", _boldFont, 20, ColDarkInk, TextAnchor.MiddleLeft);
                fTxt.rectTransform.anchorMin = new Vector2(0, 0.52f); fTxt.rectTransform.anchorMax = new Vector2(0.60f, 0.96f);
                fTxt.rectTransform.offsetMin = new Vector2(104, 0); fTxt.rectTransform.offsetMax = Vector2.zero;

                var aTxt = MakeText("AT", row, "", _heavyFont, 20, new Color(0.58f, 0.28f, 0.04f, 1f), TextAnchor.MiddleLeft);
                aTxt.rectTransform.anchorMin = new Vector2(0, 0.06f); aTxt.rectTransform.anchorMax = new Vector2(0.60f, 0.50f);
                aTxt.rectTransform.offsetMin = new Vector2(104, 0); aTxt.rectTransform.offsetMax = Vector2.zero;

                var fBtn = MakeArtButton("FBtn", row, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                    new Vector2(-180, 0), new Vector2(148, 66), UiBtnStyle.Jade, "未达", 21, out var fbTxt);
                fBtn.onClick.AddListener(() => OnClaimSeasonPassTier?.Invoke(tierNum, false));

                var aBtn = MakeArtButton("ABtn", row, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                    new Vector2(-16, 0), new Vector2(148, 66), UiBtnStyle.Gold, "观礼开", 21, out var abTxt);
                aBtn.onClick.AddListener(() =>
                {
                    if (_tv10LastSession != null && !_tv10LastSession.Progress.SeasonPassAdvUnlocked)
                        OnUnlockSeasonPassAd?.Invoke();
                    else
                        OnClaimSeasonPassTier?.Invoke(tierNum, true);
                });

                _qv10PassRows.Add(new SeasonPassRowUi
                {
                    TierTxt = tTxt, FreeTxt = fTxt, AdvTxt = aTxt,
                    FreeBtn = fBtn, AdvBtn = aBtn,
                    FreeBtnBg = fBtn.GetComponent<Image>(), AdvBtnBg = aBtn.GetComponent<Image>(),
                    FreeBtnTxt = fbTxt, AdvBtnTxt = abTxt
                });
            }

            _questV10Modal.SetActive(false);
        }

        RectTransform CreateVerticalScrollList(RectTransform parent, string name, float bottomInset, float topInset)
        {
            var scrollGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            scrollGo.transform.SetParent(parent, false);
            var sRt = (RectTransform)scrollGo.transform;
            sRt.anchorMin = Vector2.zero; sRt.anchorMax = Vector2.one;
            sRt.offsetMin = new Vector2(4, bottomInset); sRt.offsetMax = new Vector2(-4, -topInset);
            scrollGo.GetComponent<Image>().color = new Color(0.04f, 0.08f, 0.08f, 0.34f);
            scrollGo.GetComponent<Mask>().showMaskGraphic = true;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var cRt = (RectTransform)contentGo.transform;
            cRt.anchorMin = new Vector2(0, 1); cRt.anchorMax = new Vector2(1, 1); cRt.pivot = new Vector2(0.5f, 1);
            cRt.anchoredPosition = Vector2.zero; cRt.sizeDelta = new Vector2(0, 1200);
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = cRt; sr.horizontal = false; sr.vertical = true; sr.scrollSensitivity = 36f;
            return cRt;
        }

        QuestRowUi BuildQuestRowItem(RectTransform parent, string name, Action onClick)
        {
            var row = MakeSlicedBox(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(884, 118), "ui_card_stat_ivory");
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 118f;

            var title = MakeText("T", row, "", _heavyFont, 24, ColDarkInk, TextAnchor.MiddleLeft);
            title.rectTransform.anchorMin = new Vector2(0, 0.52f); title.rectTransform.anchorMax = new Vector2(0.76f, 0.96f);
            title.rectTransform.offsetMin = new Vector2(24, 0); title.rectTransform.offsetMax = Vector2.zero;

            var ico = MakeIcon("RewIco", row, new Vector2(0, 0.28f), new Vector2(0, 0.28f), new Vector2(0, 0.5f),
                new Vector2(22, 0), new Vector2(30, 30), "icon_coin");

            var sub = MakeText("S", row, "", _boldFont, 20, new Color(0.32f, 0.28f, 0.20f, 1f), TextAnchor.MiddleLeft);
            sub.rectTransform.anchorMin = new Vector2(0, 0.08f); sub.rectTransform.anchorMax = new Vector2(0.76f, 0.50f);
            sub.rectTransform.offsetMin = new Vector2(58, 0); sub.rectTransform.offsetMax = Vector2.zero;

            var prog = MakeText("P", row, "0/1", _heavyFont, 22, new Color(0.10f, 0.42f, 0.30f, 1f), TextAnchor.MiddleCenter);
            prog.rectTransform.anchorMin = new Vector2(0.68f, 0.1f); prog.rectTransform.anchorMax = new Vector2(0.80f, 0.9f);
            prog.rectTransform.offsetMin = Vector2.zero; prog.rectTransform.offsetMax = Vector2.zero;

            var btn = MakeArtButton("Act", row, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(-16, 0), new Vector2(162, 68), UiBtnStyle.Jade, "前 往", 24, out var bTxt);
            btn.onClick.AddListener(() => onClick?.Invoke());

            return new QuestRowUi
            {
                Bg = row.GetComponent<Image>(),
                RewardIcon = ico,
                TitleTxt = title, SubTxt = sub, ProgTxt = prog,
                ActionBtn = btn, ActionBtnBg = btn.GetComponent<Image>(), BtnTxt = bTxt
            };
        }
    }
}
