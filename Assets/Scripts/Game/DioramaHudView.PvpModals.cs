using System.Collections.Generic;
using SanGuo.Platform;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》v0.2.0 联机 PvP 专属界面分部类（保持主 HUD 单文件精炼）：
    /// 1. 联机匹配雷达 & VS 对手名片揭示界面（1:1 复刻《占城大师》PVP 仪式感）；
    /// 2. 4 位好友房号实时约战面板（纯触控数字键盘，微信真机免弹输入法）；
    /// 3. 云端实时天下战榜（CloudBase 天梯奖杯前 10 强）。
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
            _mmTitleTxt.text = string.IsNullOrEmpty(roomCode) ? "联网匹配对手" : $"好友房号：{roomCode}";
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
                _lbRows[i].gameObject.SetActive(has);
                if (!has) continue;
                var e = entries[i];
                bool isMe = !string.IsNullOrEmpty(myUid) && e.uid == myUid;
                string prefix = i == 0 ? "第1名" : (i == 1 ? "第2名" : (i == 2 ? "第3名" : $"第{i + 1}名"));
                _lbRows[i].text = $"{prefix}   {e.nickName}   ·   {e.rankName}   ·   {e.trophies}杯   ({e.wins}胜)";
                _lbRows[i].color = isMe ? ColGoldTrim : (i < 3 ? new Color(0.62f, 0.96f, 0.80f, 1f) : ColCreamText);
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

            var box = MakeRoundedBox("MmBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940, 820), ColMahogany);
            AddBorderOutline(box.gameObject, ColGoldTrim);

            _mmTitleTxt = MakeText("MmTitle", box, "联网匹配对手", _brushFont, 68, ColGoldTrim, TextAnchor.MiddleCenter);
            _mmTitleTxt.rectTransform.anchoredPosition = new Vector2(0, 316);
            _mmTitleTxt.rectTransform.sizeDelta = new Vector2(860, 92);

            _mmStatusTxt = MakeText("MmStatus", box, "正在连接云端天梯服务器…", _heavyFont, 28, ColCreamText, TextAnchor.MiddleCenter);
            _mmStatusTxt.rectTransform.anchoredPosition = new Vector2(0, 224);
            _mmStatusTxt.rectTransform.sizeDelta = new Vector2(860, 48);

            // VS 对手名片揭示层
            _mmVsGroup = new GameObject("VsGroup");
            _mmVsGroup.transform.SetParent(box, false);
            var vrt = _mmVsGroup.AddComponent<RectTransform>();
            StretchFull(vrt);

            var oppCard = MakeRoundedBox("OppCard", vrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 96), new Vector2(820, 152), new Color(0.32f, 0.13f, 0.10f, 0.96f));
            AddBorderOutline(oppCard.gameObject, ColCinnabar);
            _mmOppName = MakeText("OName", oppCard, "逍遥张辽", _heavyFont, 40, ColCreamText, TextAnchor.MiddleLeft);
            _mmOppName.rectTransform.anchoredPosition = new Vector2(-80, 24);
            _mmOppName.rectTransform.sizeDelta = new Vector2(580, 52);
            _mmOppMeta = MakeText("OMeta", oppCard, "白银校尉 · 1050杯 · 战力 1680", _boldFont, 26, new Color(1f, 0.84f, 0.72f, 1f), TextAnchor.MiddleLeft);
            _mmOppMeta.rectTransform.anchoredPosition = new Vector2(-80, -32);
            _mmOppMeta.rectTransform.sizeDelta = new Vector2(580, 40);
            var oppTag = MakeText("OTag", oppCard, "敌方", _heavyFont, 30, new Color(1f, 0.54f, 0.44f, 1f), TextAnchor.MiddleRight);
            oppTag.rectTransform.anchoredPosition = new Vector2(290, 0);
            oppTag.rectTransform.sizeDelta = new Vector2(140, 48);

            var vsTxt = MakeText("VsTxt", vrt, "VS", _numFont, 64, ColGoldTrim, TextAnchor.MiddleCenter);
            vsTxt.rectTransform.anchoredPosition = new Vector2(0, -16);
            vsTxt.rectTransform.sizeDelta = new Vector2(220, 74);
            AddShadowOutline(vsTxt.gameObject, new Color(0.08f, 0.04f, 0.02f, 0.95f));

            var selfCard = MakeRoundedBox("SelfCard", vrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -128), new Vector2(820, 152), ColCeladonDeep);
            AddBorderOutline(selfCard.gameObject, ColJadeBright);
            _mmSelfName = MakeText("SName", selfCard, "蜀汉主公", _heavyFont, 40, ColCreamText, TextAnchor.MiddleLeft);
            _mmSelfName.rectTransform.anchoredPosition = new Vector2(-80, 24);
            _mmSelfName.rectTransform.sizeDelta = new Vector2(580, 52);
            _mmSelfMeta = MakeText("SMeta", selfCard, "白银校尉 · 1000杯 · 战力 1200", _boldFont, 26, new Color(0.76f, 0.96f, 0.86f, 1f), TextAnchor.MiddleLeft);
            _mmSelfMeta.rectTransform.anchoredPosition = new Vector2(-80, -32);
            _mmSelfMeta.rectTransform.sizeDelta = new Vector2(580, 40);
            var selfTag = MakeText("STag", selfCard, "我方", _heavyFont, 30, ColJadeBright, TextAnchor.MiddleRight);
            selfTag.rectTransform.anchoredPosition = new Vector2(290, 0);
            selfTag.rectTransform.sizeDelta = new Vector2(140, 48);

            _mmModeTag = MakeText("ModeTag", vrt, "★ 实时双人联机同步对战", _heavyFont, 28, ColGoldTrim, TextAnchor.MiddleCenter);
            _mmModeTag.rectTransform.anchoredPosition = new Vector2(0, -276);
            _mmModeTag.rectTransform.sizeDelta = new Vector2(820, 48);

            _mmCancelBtn = MakeButton("CancelMmBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(360, 82), ColCeladonDeep, "取消匹配", _heavyFont, 30, ColCreamText, out _);
            _mmCancelBtn.onClick.AddListener(() => OnCancelMatchmake?.Invoke());
            _matchModal.SetActive(false);
        }

        void BuildFriendRoomModal(RectTransform root)
        {
            _friendModal = MakePanel("FriendRoomModal", root, new Color(0.04f, 0.08f, 0.08f, 0.84f));
            var mrt = _friendModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeRoundedBox("FrBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920, 960), ColMahogany);
            AddBorderOutline(box.gameObject, ColGoldTrim);

            var hdr = MakeText("FrHdr", box, "好友联机约战", _brushFont, 66, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 400);
            hdr.rectTransform.sizeDelta = new Vector2(820, 84);

            var createBtn = MakeButton("CreateFrBtn", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 290), new Vector2(760, 94), new Color(0.18f, 0.62f, 0.42f, 1f), "创建好友房（生成 4 位房号）", _heavyFont, 32, ColCreamText, out _);
            AddBorderOutline(createBtn.gameObject, ColGoldTrim);
            createBtn.onClick.AddListener(() => OnFriendRoomAction?.Invoke(""));

            var codeBox = MakeRoundedBox("CodeDisplay", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 168), new Vector2(760, 84), ColCeladonDeep);
            _friendCodeDisplay = MakeText("CodeTxt", codeBox, "请输入 4 位好友房号", _heavyFont, 34, ColGoldTrim, TextAnchor.MiddleCenter);
            StretchFull(_friendCodeDisplay.rectTransform);

            // 触控数字键盘 1..9 / 清空 / 0 / 加入
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "清空", "0", "加入" };
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i];
                int r = i / 3, c = i % 3;
                float x = (c - 1) * 246f;
                float y = 52f - r * 102f;
                Color bg = k == "加入" ? new Color(0.86f, 0.58f, 0.14f, 1f) : (k == "清空" ? new Color(0.42f, 0.18f, 0.15f, 1f) : ColMahoganyCard);
                Color tc = k == "加入" ? new Color(0.14f, 0.06f, 0.02f, 1f) : ColCreamText;
                var kb = MakeButton($"Key_{k}", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(226, 84), bg, k, _heavyFont, 32, tc, out _);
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

            var closeBtn = MakeButton("CloseFrBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 38), new Vector2(340, 76), ColCeladonDeep, "返回大厅", _heavyFont, 28, ColCreamText, out _);
            closeBtn.onClick.AddListener(() => _friendModal.SetActive(false));
            _friendModal.SetActive(false);
        }

        void BuildLeaderboardModal(RectTransform root)
        {
            _leaderboardModal = MakePanel("LeaderboardModal", root, new Color(0.04f, 0.08f, 0.08f, 0.84f));
            var mrt = _leaderboardModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeRoundedBox("LbBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940, 1020), ColMahogany);
            AddBorderOutline(box.gameObject, ColGoldTrim);

            var hdr = MakeText("LbHdr", box, "九州天梯战榜", _brushFont, 66, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 428);
            hdr.rectTransform.sizeDelta = new Vector2(840, 86);

            var sub = MakeText("LbSub", box, "云端实时联机段位排行 · 胜 +28 杯", _heavyFont, 26, ColCreamText, TextAnchor.MiddleCenter);
            sub.rectTransform.anchoredPosition = new Vector2(0, 362);
            sub.rectTransform.sizeDelta = new Vector2(820, 42);

            _lbRows.Clear();
            for (int i = 0; i < 8; i++)
            {
                float y = 276f - i * 74f;
                var rowBg = MakeRoundedBox($"LbRow_{i}", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(848, 62), i % 2 == 0 ? ColCeladonDeep : ColMahoganyCard);
                var rowTxt = MakeText("Txt", rowBg, "", _heavyFont, 25, ColCreamText, TextAnchor.MiddleLeft);
                rowTxt.rectTransform.anchorMin = Vector2.zero; rowTxt.rectTransform.anchorMax = Vector2.one;
                rowTxt.rectTransform.offsetMin = new Vector2(24, 0); rowTxt.rectTransform.offsetMax = new Vector2(-24, 0);
                _lbRows.Add(rowTxt);
            }

            var closeBtn = MakeButton("CloseLbBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 42), new Vector2(360, 82), new Color(0.18f, 0.62f, 0.42f, 1f), "返回大厅", _heavyFont, 30, ColCreamText, out _);
            AddBorderOutline(closeBtn.gameObject, ColGoldTrim);
            closeBtn.onClick.AddListener(() => _leaderboardModal.SetActive(false));
            _leaderboardModal.SetActive(false);
        }
    }
}
