using System.Collections.Generic;
using SanGuo.Platform;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》v0.3.0 联机 PvP 专属界面分部类（全面接入 Style A 9-Slice 美术套件 + 定制瓷玉图标）：
    /// 1. 联机匹配雷达 & VS 对手名片揭示界面（折耳缎带顶匾 + 朱砂敌卡 + 剑戟 VS 徽章 + 青瓷我卡）；
    /// 2. 4 位好友房号实时约战面板（立体 3D 触控数字键盘 + 虎符图标 + 陶瓷关闭钮）；
    /// 3. 云端实时九州战榜（瓷玉奖杯 + 鎏金前三强排位卡 + 陶瓷关闭钮）。
    /// </summary>
    public sealed partial class DioramaHudView
    {
        GameObject _matchModal;
        Text _mmTitleTxt;
        Text _mmStatusTxt;
        GameObject _mmVsGroup;
        Text _mmSelfName, _mmSelfMeta;
        Text _mmOppName, _mmOppMeta, _mmModeTag;
        Button _mmCancelBtn;

        GameObject _friendModal;
        Text _friendCodeDisplay;
        string _friendCodeBuf = "";

        GameObject _leaderboardModal;
        readonly List<Text> _lbRows = new List<Text>();

        void BuildPvpModals(RectTransform root)
        {
            BuildMatchmakingModal(root);
            BuildFriendRoomModal(root);
            BuildLeaderboardModal(root);
        }

        public void HideAllPvpModals()
        {
            if (_matchModal != null) _matchModal.SetActive(false);
            if (_friendModal != null) _friendModal.SetActive(false);
            if (_leaderboardModal != null) _leaderboardModal.SetActive(false);
        }

        public void ShowMatchmakingSearching(string statusLine, string roomCode = "")
        {
            HideAllPvpModals();
            _matchModal.SetActive(true);
            _mmVsGroup.SetActive(false);
            _mmCancelBtn.gameObject.SetActive(true);
            _mmTitleTxt.text = string.IsNullOrEmpty(roomCode) ? "联网匹配对手" : $"房号：{roomCode}";
            _mmStatusTxt.text = statusLine;
        }

        public void ShowMatchmakingVs(PlayerProgress self, PvpOpponentInfo opp, StageDef stage)
        {
            HideAllPvpModals();
            _matchModal.SetActive(true);
            _mmVsGroup.SetActive(true);
            _mmCancelBtn.gameObject.SetActive(false);
            _mmTitleTxt.text = "强敌已现 即将开战";
            _mmStatusTxt.text = $"战场：{stage.Title}（{stage.Subtitle}）";

            _mmSelfName.text = self.NickName;
            _mmSelfMeta.text = $"{self.RankName} · {self.Trophies}杯 · 战力 {self.Power}";
            _mmOppName.text = opp.nickName;
            _mmOppMeta.text = $"{opp.rankName} · {opp.trophies}杯 · 战力 {opp.power}";
            _mmModeTag.text = opp.isLivePeer ? "★ 实时双人联机同步对战"
                            : (opp.isGhost ? "★ 云端真实玩家镜像天梯战" : "★ 天梯中等难度实战对抗");
            _mmModeTag.color = opp.isLivePeer ? ColGoldTrim : ColJadeBright;
        }

        public void ShowFriendRoomModal()
        {
            HideAllPvpModals();
            _friendCodeBuf = "";
            RefreshFriendCodeText();
            _friendModal.SetActive(true);
        }

        public void ShowLeaderboardModal(List<PvpLeaderboardEntry> entries, string myUid)
        {
            HideAllPvpModals();
            _leaderboardModal.SetActive(true);
            for (int i = 0; i < _lbRows.Count; i++)
            {
                bool has = entries != null && i < entries.Count;
                _lbRows[i].transform.parent.gameObject.SetActive(has);
                if (!has) continue;
                var e = entries[i];
                bool isMe = !string.IsNullOrEmpty(myUid) && e.uid == myUid;
                string prefix = i == 0 ? "第1名" : (i == 1 ? "第2名" : (i == 2 ? "第3名" : $"第{i + 1}名"));
                _lbRows[i].text = $"{prefix}   {e.nickName}   ·   {e.rankName}   ·   {e.trophies}杯   ({e.wins}胜)";
                _lbRows[i].color = isMe ? ColGoldTrim : (i < 3 ? new Color(0.98f, 0.94f, 0.72f, 1f) : ColCreamText);
            }
        }

        void RefreshFriendCodeText()
        {
            if (_friendCodeDisplay != null)
                _friendCodeDisplay.text = string.IsNullOrEmpty(_friendCodeBuf) ? "请输入 4 位好友房号" : _friendCodeBuf;
        }

        void BuildMatchmakingModal(RectTransform root)
        {
            _matchModal = MakePanel("MatchmakingModal", root, new Color(0.04f, 0.08f, 0.08f, 0.84f));
            var mrt = _matchModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("MmBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(952, 836), "ui_panel_modal");

            var hdrRibbon = MakeSlicedBox("MmRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(812, 128), "ui_banner_ribbon");
            _mmTitleTxt = MakeText("MmTitle", hdrRibbon, "联网匹配对手", _brushFont, 58, ColGoldTrim, TextAnchor.MiddleCenter);
            _mmTitleTxt.rectTransform.anchoredPosition = new Vector2(0, 8);
            _mmTitleTxt.rectTransform.sizeDelta = new Vector2(580, 84);
            AddShadowOutline(_mmTitleTxt.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));

            _mmStatusTxt = MakeText("MmStatus", box, "正在连接云端天梯服务器…", _heavyFont, 28, ColCreamText, TextAnchor.MiddleCenter);
            _mmStatusTxt.rectTransform.anchoredPosition = new Vector2(0, 272);
            _mmStatusTxt.rectTransform.sizeDelta = new Vector2(840, 48);

            _mmVsGroup = new GameObject("VsGroup");
            _mmVsGroup.transform.SetParent(box, false);
            var vrt = _mmVsGroup.AddComponent<RectTransform>();
            StretchFull(vrt);

            var oppCard = MakeSlicedBox("OppCard", vrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(836, 160), "ui_card_crimson");
            var oppRing = MakeSlicedBox("OppRing", oppCard, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 4), new Vector2(104, 104), "ui_badge_ring");
            oppRing.GetComponent<Image>().type = Image.Type.Simple;
            oppRing.GetComponent<Image>().color = new Color(1f, 0.46f, 0.36f, 1f);
            MakeIcon("OppCrest", oppRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82, 82), "icon_avatar_wei");
            _mmOppName = MakeText("OName", oppCard, "逍遥张辽", _heavyFont, 40, ColCreamText, TextAnchor.MiddleLeft);
            _mmOppName.rectTransform.anchoredPosition = new Vector2(46, 28);
            _mmOppName.rectTransform.sizeDelta = new Vector2(500, 52);
            AddShadowOutline(_mmOppName.gameObject, new Color(0.08f, 0.02f, 0.02f, 0.92f));
            _mmOppMeta = MakeText("OMeta", oppCard, "白银校尉 · 1050杯 · 战力 1680", _boldFont, 26, new Color(1f, 0.88f, 0.78f, 1f), TextAnchor.MiddleLeft);
            _mmOppMeta.rectTransform.anchoredPosition = new Vector2(46, -28);
            _mmOppMeta.rectTransform.sizeDelta = new Vector2(520, 40);
            var oppTag = MakeText("OTag", oppCard, "敌方", _heavyFont, 32, new Color(1f, 0.72f, 0.62f, 1f), TextAnchor.MiddleRight);
            oppTag.rectTransform.anchoredPosition = new Vector2(304, 4);
            oppTag.rectTransform.sizeDelta = new Vector2(140, 48);

            // 中央交叉剑戟徽章 + VS 金字
            MakeIcon("VsSwords", vrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-84, -10), new Vector2(78, 78), "icon_swords_vs");
            var vsTxt = MakeText("VsTxt", vrt, "VS", _numFont, 62, ColGoldTrim, TextAnchor.MiddleCenter);
            vsTxt.rectTransform.anchoredPosition = new Vector2(26, -10);
            vsTxt.rectTransform.sizeDelta = new Vector2(160, 74);
            AddShadowOutline(vsTxt.gameObject, new Color(0.08f, 0.04f, 0.02f, 0.96f));

            var selfCard = MakeSlicedBox("SelfCard", vrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -142), new Vector2(836, 160), "ui_card_jade");
            var selfRing = MakeSlicedBox("SelfRing", selfCard, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 4), new Vector2(104, 104), "ui_badge_ring");
            selfRing.GetComponent<Image>().type = Image.Type.Simple;
            selfRing.GetComponent<Image>().color = ColJadeBright;
            MakeIcon("SelfCrest", selfRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82, 82), "icon_avatar_shu");
            _mmSelfName = MakeText("SName", selfCard, "蜀汉主公", _heavyFont, 40, ColCreamText, TextAnchor.MiddleLeft);
            _mmSelfName.rectTransform.anchoredPosition = new Vector2(46, 28);
            _mmSelfName.rectTransform.sizeDelta = new Vector2(500, 52);
            AddShadowOutline(_mmSelfName.gameObject, new Color(0.04f, 0.08f, 0.06f, 0.92f));
            _mmSelfMeta = MakeText("SMeta", selfCard, "白银校尉 · 1000杯 · 战力 1200", _boldFont, 26, new Color(0.80f, 0.98f, 0.88f, 1f), TextAnchor.MiddleLeft);
            _mmSelfMeta.rectTransform.anchoredPosition = new Vector2(46, -28);
            _mmSelfMeta.rectTransform.sizeDelta = new Vector2(520, 40);
            var selfTag = MakeText("STag", selfCard, "我方", _heavyFont, 32, ColJadeBright, TextAnchor.MiddleRight);
            selfTag.rectTransform.anchoredPosition = new Vector2(304, 4);
            selfTag.rectTransform.sizeDelta = new Vector2(140, 48);

            var modePill = MakeSlicedBox("ModePill", vrt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 56), new Vector2(540, 58), "ui_pill_tag");
            _mmModeTag = MakeText("ModeTag", modePill, "★ 实时双人联机同步对战", _heavyFont, 27, ColGoldTrim, TextAnchor.MiddleCenter);
            _mmModeTag.rectTransform.anchorMin = Vector2.zero; _mmModeTag.rectTransform.anchorMax = Vector2.one;
            _mmModeTag.rectTransform.offsetMin = new Vector2(6f, 5f); _mmModeTag.rectTransform.offsetMax = new Vector2(-6f, 1f);

            _mmCancelBtn = MakeArtButton("CancelMmBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(360, 88), UiBtnStyle.Crimson, "取消匹配", 30, out _);
            _mmCancelBtn.onClick.AddListener(() => OnCancelMatchmake?.Invoke());
            _matchModal.SetActive(false);
        }

        void BuildFriendRoomModal(RectTransform root)
        {
            _friendModal = MakePanel("FriendRoomModal", root, new Color(0.04f, 0.08f, 0.08f, 0.84f));
            var mrt = _friendModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("FrBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(936, 980), "ui_panel_modal");

            var hdrRibbon = MakeSlicedBox("FrRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(780, 126), "ui_banner_ribbon");
            var hdr = MakeText("FrHdr", hdrRibbon, "好友虎符约战", _brushFont, 60, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8);
            hdr.rectTransform.sizeDelta = new Vector2(540, 82);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));
            MakeCloseButton("CloseFrX", box, new Vector2(-18, -18), () => _friendModal.SetActive(false));

            var createBtn = MakeArtButton("CreateFrBtn", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 314), new Vector2(768, 98), UiBtnStyle.Jade, "    创建好友房（生成 4 位房号）", 32, out _);
            MakeIcon("HufuIcon", createBtn.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(56, 4), new Vector2(68, 52), "icon_friends");
            createBtn.onClick.AddListener(() => OnFriendRoomAction?.Invoke(""));

            var codeBox = MakeSlicedBox("CodeDisplay", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 188), new Vector2(768, 88), "ui_pill_gold");
            _friendCodeDisplay = MakeText("CodeTxt", codeBox, "请输入 4 位好友房号", _heavyFont, 34, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_friendCodeDisplay.rectTransform);

            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "清空", "0", "加入" };
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i];
                int r = i / 3, c = i % 3;
                float x = (c - 1) * 248f;
                float y = 66f - r * 102f;
                UiBtnStyle st = k == "加入" ? UiBtnStyle.Gold : (k == "清空" ? UiBtnStyle.Crimson : UiBtnStyle.Slate);
                var kb = MakeArtButton($"Key_{k}", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(228, 88), st, k, 32, out _);
                kb.onClick.AddListener(() =>
                {
                    AudioManager.Instance?.Play("sfx_click", 0.65f);
                    if (k == "清空") { _friendCodeBuf = ""; RefreshFriendCodeText(); }
                    else if (k == "加入")
                    {
                        if (_friendCodeBuf.Length == 4) OnFriendRoomAction?.Invoke(_friendCodeBuf);
                        else ShowToastBanner("请输入完整的 4 位数字房号！");
                    }
                    else if (_friendCodeBuf.Length < 4)
                    {
                        _friendCodeBuf += k;
                        RefreshFriendCodeText();
                    }
                });
            }

            var closeBtn = MakeArtButton("CloseFrBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 38), new Vector2(360, 82), UiBtnStyle.Slate, "返回大厅", 28, out _);
            closeBtn.onClick.AddListener(() => _friendModal.SetActive(false));
            _friendModal.SetActive(false);
        }

        void BuildLeaderboardModal(RectTransform root)
        {
            _leaderboardModal = MakePanel("LeaderboardModal", root, new Color(0.04f, 0.08f, 0.08f, 0.84f));
            var mrt = _leaderboardModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("LbBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(952, 1044), "ui_panel_modal");

            var hdrRibbon = MakeSlicedBox("LbRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(800, 128), "ui_banner_ribbon");
            var hdr = MakeText("LbHdr", hdrRibbon, "九州天梯战榜", _brushFont, 60, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8);
            hdr.rectTransform.sizeDelta = new Vector2(540, 84);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.95f));
            MakeCloseButton("CloseLbX", box, new Vector2(-18, -18), () => _leaderboardModal.SetActive(false));

            var sub = MakeText("LbSub", box, "20人周末演武小组赛（前5晋级领玉璧） · 胜 +28 杯", _heavyFont, 24, ColGoldTrim, TextAnchor.MiddleCenter);
            sub.rectTransform.anchoredPosition = new Vector2(0, 386);
            sub.rectTransform.sizeDelta = new Vector2(840, 40);

            _lbRows.Clear();
            for (int i = 0; i < 8; i++)
            {
                float y = 310f - i * 70f;
                string cardSkin = i == 0 ? "ui_card_legend" : (i < 3 ? "ui_card_jade" : "ui_card_mahogany");
                var rowBg = MakeSlicedBox($"LbRow_{i}", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(848, 62), cardSkin);
                if (i < 3)
                    MakeIcon("RankIcon", rowBg, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 2), new Vector2(38, 38), "icon_trophy");
                var rowTxt = MakeText("Txt", rowBg, "", _heavyFont, 24, ColCreamText, TextAnchor.MiddleLeft);
                rowTxt.rectTransform.anchorMin = Vector2.zero; rowTxt.rectTransform.anchorMax = Vector2.one;
                rowTxt.rectTransform.offsetMin = new Vector2(i < 3 ? 68 : 26, 2); rowTxt.rectTransform.offsetMax = new Vector2(-24, 2);
                _lbRows.Add(rowTxt);
            }

            // 好友助战借将协作条 + 底部返回按钮（驱动微信好友互助留存！）
            var assistBtn = MakeArtButton("FriendAssistBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-196, 40), new Vector2(390, 84), UiBtnStyle.Gold, "★ 好友借将助战 (+10%攻血)", 23, out _);
            ApplyGoldSheen(assistBtn.GetComponent<Image>());
            assistBtn.onClick.AddListener(() => OnActivateFriendAssist?.Invoke());

            var closeBtn = MakeArtButton("CloseLbBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(216, 40), new Vector2(336, 84), UiBtnStyle.Jade, "返回大厅", 28, out _);
            closeBtn.onClick.AddListener(() => _leaderboardModal.SetActive(false));
            _leaderboardModal.SetActive(false);
        }
    }
}
