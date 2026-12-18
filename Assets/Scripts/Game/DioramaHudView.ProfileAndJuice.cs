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
    /// 《三国占城令》v0.7.0 商业化体验补齐分部类：
    /// 1. 「主公个人中心」纯净枢纽（点击大厅左上头像直接唤起，零外挂齿轮、零云同步与 Debug 按钮，100% 符合 avatar-profile-hub-standard v1.18）；
    /// 2. 置顶战力飙升滚字横幅 PowerSurgeBanner（升级卡牌/拓土零卡顿即时滚字暴涨，对标头部 SLG/休闲爽感）；
    /// 3. 粮仓产金贝塞尔飞币弧线 + 敌兵阵亡火船聚魂星芒 + 军饷滚字与钱袋弹性回弹！
    /// </summary>
    public sealed partial class DioramaHudView
    {
        public event Action OnToggleBgm;
        public event Action OnToggleSfx;
        public event Action OnToggleHaptic;
        public event Action OnShareFriend;
        public event Action OnOpenPrivacy;
        public event Action<string> OnNickUpdated;
        public event Action<string, int> OnGmCommand;
        public event Action OnGmWipeSave;

        // 1. 主公个人中心弹窗 + 合规诊断/双轨GM
        GameObject _profileModal;
        GameObject _gmModal;
        GameObject _gmWipeConfirmModal;
        RectTransform _pfAvRingRt;
        Text _pfNameTxt, _pfIdTxt, _pfPowerVal, _pfWinsVal, _pfRankVal;
        Text _pfBgmBtnTxt, _pfSfxBtnTxt, _pfHapBtnTxt;
        Image _pfBgmBtnBg, _pfSfxBtnBg, _pfHapBtnBg;
        Button _pfGmEntryBtn;
        readonly FiveTapTrigger _verTapTrigger = new FiveTapTrigger(5, 3f);
        INativeOverlayHandle _wxUserInfoOverlay;

        // 2. 置顶战力飙升滚字横幅（PowerSurgeBanner）
        GameObject _powerSurgeGo;
        RectTransform _powerSurgeRt;
        Text _powerSurgeTxt;
        int _surgeFrom, _surgeTo, _surgeDelta;
        float _surgeAge;
        float _surgeDur;

        // 3. 贝塞尔飞行金币与聚魂火球粒子
        RectTransform _juiceLayer;
        RectTransform _goldPurseRt;
        RectTransform _ultOrbRt;
        float _goldPursePunch;
        float _ultOrbPunch;
        float _displayedGold = -1f;
        readonly List<FlyingOrbUi> _flyingOrbs = new List<FlyingOrbUi>();
        readonly List<HudDeltaPopUi> _hudDeltaPops = new List<HudDeltaPopUi>();

        sealed class FlyingOrbUi
        {
            public GameObject Go;
            public RectTransform Rt;
            public Image Img;
            public Vector2 P0;
            public Vector2 Ctrl;
            public Vector2 P2;
            public float Age;
            public float Delay;
            public float Duration;
            public bool IsSoul;
            public int GoldGain;
        }

        sealed class HudDeltaPopUi
        {
            public GameObject Go;
            public RectTransform Rt;
            public Text Label;
            public Vector2 StartPos;
            public Color BaseColor;
            public float Age;
            public float Duration;
        }

        void BuildProfileAndJuiceSystems(RectTransform phoneRoot, RectTransform floatLayer)
        {
            var jGo = new GameObject("BattleJuiceOrbs");
            jGo.transform.SetParent(floatLayer, false);
            _juiceLayer = jGo.AddComponent<RectTransform>();
            StretchFull(_juiceLayer);

            BuildProfileHubModal(phoneRoot);
            BuildPowerSurgeBanner(floatLayer);
        }

        public void HideProfileModal()
        {
            DisposeWxUserInfoOverlay();
            if (_profileModal != null) _profileModal.SetActive(false);
            if (_gmModal != null) _gmModal.SetActive(false);
            if (_gmWipeConfirmModal != null) _gmWipeConfirmModal.SetActive(false);
        }

        void DisposeWxUserInfoOverlay()
        {
            if (_wxUserInfoOverlay != null)
            {
                _wxUserInfoOverlay.SetVisible(false);
                _wxUserInfoOverlay.Dispose();
                _wxUserInfoOverlay = null;
            }
        }

        public void ShowProfileHub(PlayerProgress prog)
        {
            HideAllPvpModals();
            HideAllMetaModals();
            HideAllV10Modals();
            _profileModal.SetActive(true);
            RefreshProfileHub(prog);
            DisposeWxUserInfoOverlay();
            if (_pfAvRingRt != null)
            {
                _wxUserInfoOverlay = PlatformService.AttachWxUserInfoButton(_pfAvRingRt, cleanNick =>
                {
                    OnNickUpdated?.Invoke(cleanNick);
                    ShowToastBanner($"已同步主公名号：{cleanNick}");
                });
            }
        }

        public void RefreshProfileHub(PlayerProgress prog)
        {
            if (prog == null || _profileModal == null) return;
            prog.EnsureInitialized();
            if (_pfNameTxt != null) _pfNameTxt.text = prog.NickName;
            string shortId = PlatformService.NeutralPlayerId;
            if (_pfIdTxt != null) _pfIdTxt.text = $"玩家 ID：{shortId}";

            if (_pfPowerVal != null) _pfPowerVal.text = prog.Power.ToString("N0");
            if (_pfWinsVal != null) _pfWinsVal.text = $"{prog.MatchesWon} 胜";
            if (_pfRankVal != null) _pfRankVal.text = prog.RankName;

            SetToggleVisual(_pfBgmBtnBg, _pfBgmBtnTxt, !prog.BgmMuted);
            SetToggleVisual(_pfSfxBtnBg, _pfSfxBtnTxt, !prog.SfxMuted);
            SetToggleVisual(_pfHapBtnBg, _pfHapBtnTxt, prog.HapticEnabled);
            if (_pfGmEntryBtn != null) _pfGmEntryBtn.gameObject.SetActive(Gm.Allowed);
        }

        void SetToggleVisual(Image bg, Text txt, bool on)
        {
            if (bg != null) bg.sprite = GetUiSprite(on ? "ui_btn_jade" : "ui_btn_slate");
            if (txt != null)
            {
                txt.text = on ? "已开启" : "已关闭";
                txt.color = on ? ColCreamText : new Color(0.80f, 0.84f, 0.84f, 0.90f);
            }
        }

        public void HidePowerSurge()
        {
            _surgeAge = 0f;
            _surgeDur = 0f;
            if (_powerSurgeGo != null) _powerSurgeGo.SetActive(false);
        }

        /// <summary>触发全界面置顶「战力飙升」滚动里程表横幅（停靠弹窗上方安全带，绝不遮挡内容！）。</summary>
        public void ShowPowerSurge(int fromPower, int toPower)
        {
            if (_powerSurgeGo == null || toPower <= fromPower) return;
            _surgeFrom = fromPower;
            _surgeTo = toPower;
            _surgeDelta = toPower - fromPower;
            _surgeAge = 0f;
            _surgeDur = 2.0f;
            _powerSurgeGo.transform.SetAsLastSibling();
            _powerSurgeGo.SetActive(true);
            _powerSurgeTxt.text = $"★ 全军战力  {fromPower}  (+{_surgeDelta})";
        }

        /// <summary>从指定世界坐标的粮仓飞出 3 枚闪烁金铜钱，沿丝滑贝塞尔弧线跃入左下角军饷袋并弹出 +N 金飘字！</summary>
        public void SpawnFlyingCoinArc(Vector3 worldPos, int coinCount = 3, int totalGoldGain = 0)
        {
            if (_juiceLayer == null || _goldPurseRt == null || _flyingOrbs.Count > 28) return;
            Vector2 start = PortraitViewport.WorldToPhoneLocal(worldPos + new Vector3(0f, 0.65f, 0f));
            Vector2 end = new Vector2(-380f, -860f);
            if (PortraitViewport.PhoneRoot != null)
            {
                var r = PortraitViewport.PhoneRoot.rect;
                end = new Vector2(r.xMin + 95f, r.yMin + 56f);
            }
            for (int i = 0; i < coinCount; i++)
            {
                var go = new GameObject("FlyCoin");
                go.transform.SetParent(_juiceLayer, false);
                var rt = go.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(26f, 26f);
                rt.anchoredPosition = start;
                var img = go.AddComponent<Image>();
                img.sprite = GetUiSprite("icon_coin");
                img.preserveAspect = true;
                img.raycastTarget = false;
                Vector2 mid = Vector2.Lerp(start, end, 0.45f) + new Vector2((i - 1) * 72f - 38f, 126f + i * 24f);
                _flyingOrbs.Add(new FlyingOrbUi
                {
                    Go = go, Rt = rt, Img = img,
                    P0 = start, Ctrl = mid, P2 = end,
                    Age = 0f, Delay = i * 0.06f, Duration = 0.52f, IsSoul = false,
                    GoldGain = (i == coinCount - 1) ? totalGoldGain : 0
                });
            }
        }

        /// <summary>在左下角军饷袋正上方弹出清爽 +N / -N 收支微动效（对标顶级休闲体验手感！）。</summary>
        public void SpawnGoldPurseDelta(int delta)
        {
            if (_juiceLayer == null || PortraitViewport.PhoneRoot == null || delta == 0) return;
            while (_hudDeltaPops.Count >= 5)
            {
                if (_hudDeltaPops[0].Go != null) Destroy(_hudDeltaPops[0].Go);
                _hudDeltaPops.RemoveAt(0);
            }
            var r = PortraitViewport.PhoneRoot.rect;
            Vector2 startPos = new Vector2(r.xMin + 178f + ((_hudDeltaPops.Count % 2) * 24f - 12f), r.yMin + 92f);
            bool gain = delta > 0;
            Color col = gain ? new Color(1.0f, 0.90f, 0.30f, 1f) : new Color(1.0f, 0.54f, 0.42f, 1f);

            var go = new GameObject("GoldDeltaPop");
            go.transform.SetParent(_juiceLayer, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(140f, 38f);
            rt.anchoredPosition = startPos;
            var txt = go.AddComponent<Text>();
            txt.font = _numFont ?? _heavyFont;
            txt.fontSize = gain ? 28 : 26;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = col;
            txt.text = gain ? $"+{delta}" : $"{delta}";
            txt.raycastTarget = false;
            AddShadowOutline(go, new Color(0.05f, 0.03f, 0.02f, 0.96f));

            _goldPursePunch = Mathf.Max(_goldPursePunch, gain ? 1.0f : 0.65f);
            _hudDeltaPops.Add(new HudDeltaPopUi
            {
                Go = go, Rt = rt, Label = txt, StartPos = startPos, BaseColor = col,
                Age = 0f, Duration = 0.72f
            });
        }

        /// <summary>敌兵阵亡瞬间飞出赤金星芒，弧线汇入右下角【赤壁火船】大招勋章充能！</summary>
        public void SpawnFlyingSoulOrb(Vector3 worldPos)
        {
            if (_juiceLayer == null || _ultOrbRt == null || _flyingOrbs.Count > 28) return;
            Vector2 start = PortraitViewport.WorldToPhoneLocal(worldPos + new Vector3(0f, 0.55f, 0f));
            Vector2 end = new Vector2(420f, -850f);
            if (PortraitViewport.PhoneRoot != null)
            {
                var r = PortraitViewport.PhoneRoot.rect;
                end = new Vector2(r.xMax - 104f, r.yMin + 102f);
            }
            var go = new GameObject("SoulOrb");
            go.transform.SetParent(_juiceLayer, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(28f, 28f);
            rt.anchoredPosition = start;
            var img = go.AddComponent<Image>();
            img.sprite = GetUiSprite("icon_fireship");
            img.color = new Color(1.0f, 0.86f, 0.36f, 0.96f);
            img.preserveAspect = true;
            img.raycastTarget = false;
            Vector2 mid = Vector2.Lerp(start, end, 0.50f) + new Vector2(115f, 90f);
            _flyingOrbs.Add(new FlyingOrbUi
            {
                Go = go, Rt = rt, Img = img,
                P0 = start, Ctrl = mid, P2 = end,
                Age = 0f, Delay = 0f, Duration = 0.52f, IsSoul = true
            });
        }

        public void ClearFlyingOrbs()
        {
            for (int i = 0; i < _flyingOrbs.Count; i++)
                if (_flyingOrbs[i].Go != null) Destroy(_flyingOrbs[i].Go);
            _flyingOrbs.Clear();
            for (int i = 0; i < _hudDeltaPops.Count; i++)
                if (_hudDeltaPops[i].Go != null) Destroy(_hudDeltaPops[i].Go);
            _hudDeltaPops.Clear();
            _displayedGold = -1f;
        }

        void UpdateJuiceEffects(float dt)
        {
            // 1. 战力飙升滚字横幅
            if (_powerSurgeGo != null && _powerSurgeGo.activeSelf)
            {
                _surgeAge += dt;
                if (_surgeAge >= _surgeDur)
                {
                    _powerSurgeGo.SetActive(false);
                }
                else
                {
                    float rollT = Mathf.Clamp01(_surgeAge / 0.55f);
                    float ease = 1f - (1f - rollT) * (1f - rollT);
                    int cur = Mathf.RoundToInt(Mathf.Lerp(_surgeFrom, _surgeTo, ease));
                    _powerSurgeTxt.text = $"★ 全军战力  {cur}   (+{_surgeDelta})";
                    float sc = _surgeAge < 0.16f ? Mathf.Lerp(0.75f, 1.08f, _surgeAge / 0.16f)
                             : (_surgeAge < 0.28f ? Mathf.Lerp(1.08f, 1.0f, (_surgeAge - 0.16f) / 0.12f) : 1.0f);
                    _powerSurgeRt.localScale = new Vector3(sc, sc, 1f);
                }
            }

            // 2. 飞币与聚魂星芒贝塞尔弧线推进
            for (int i = _flyingOrbs.Count - 1; i >= 0; i--)
            {
                var o = _flyingOrbs[i];
                if (o.Delay > 0f)
                {
                    o.Delay -= dt;
                    continue;
                }
                o.Age += dt;
                float t = Mathf.Clamp01(o.Age / o.Duration);
                if (t >= 1f)
                {
                    if (o.IsSoul) _ultOrbPunch = 1.0f;
                    else
                    {
                        _goldPursePunch = 1.0f;
                        if (o.GoldGain > 0) SpawnGoldPurseDelta(o.GoldGain);
                    }
                    if (o.Go != null) Destroy(o.Go);
                    _flyingOrbs.RemoveAt(i);
                    continue;
                }
                float e = t * t * (3f - 2f * t);
                float inv = 1f - e;
                Vector2 pos = inv * inv * o.P0 + 2f * inv * e * o.Ctrl + e * e * o.P2;
                o.Rt.anchoredPosition = pos;
                float sc = Mathf.Lerp(0.75f, 1.15f, Mathf.Sin(t * Mathf.PI)) * (1f - 0.22f * t);
                o.Rt.localScale = new Vector3(sc, sc, 1f);
            }

            // 3. 军饷袋与火船勋章受击弹性回弹
            if (_goldPursePunch > 0f)
            {
                _goldPursePunch = Mathf.Max(0f, _goldPursePunch - dt * 5.5f);
                if (_goldPurseRt != null)
                {
                    float s = 1f + Mathf.Sin(_goldPursePunch * Mathf.PI) * 0.13f;
                    _goldPurseRt.localScale = new Vector3(s, s, 1f);
                }
            }
            if (_ultOrbPunch > 0f)
            {
                _ultOrbPunch = Mathf.Max(0f, _ultOrbPunch - dt * 5.0f);
            }

            // 4. 军饷袋收支 +N / -N 轻盈上浮微动效
            for (int i = _hudDeltaPops.Count - 1; i >= 0; i--)
            {
                var p = _hudDeltaPops[i];
                p.Age += dt;
                float t = Mathf.Clamp01(p.Age / p.Duration);
                if (t >= 1f)
                {
                    if (p.Go != null) Destroy(p.Go);
                    _hudDeltaPops.RemoveAt(i);
                    continue;
                }
                float ease = 1f - (1f - t) * (1f - t);
                p.Rt.anchoredPosition = p.StartPos + new Vector2(0f, ease * 54f);
                float sc = t < 0.16f ? Mathf.Lerp(0.65f, 1.18f, t / 0.16f) : Mathf.Lerp(1.18f, 0.96f, (t - 0.16f) / 0.84f);
                p.Rt.localScale = new Vector3(sc, sc, 1f);
                var c = p.BaseColor;
                c.a = t < 0.62f ? 1f : Mathf.Clamp01((1f - t) / 0.38f);
                p.Label.color = c;
            }
        }

        void BuildPowerSurgeBanner(RectTransform floatLayer)
        {
            // 专属翡翠鎏金仪式缎带（告别按钮复用感，带交叉剑戟徽章与金色立体描边！）
            var rt = MakeSlicedBox("PowerSurgeBanner", floatLayer, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -138), new Vector2(844, 92), "ui_banner_power_surge");
            rt.GetComponent<Image>().raycastTarget = false;
            _powerSurgeRt = rt;
            MakeIcon("SurgeCrest", rt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(102, 0), new Vector2(54, 54), "icon_swords_vs");
            _powerSurgeTxt = MakeText("SurgeTxt", rt, "★ 全军战力  1265   (+65)", _heavyFont, 36, ColGoldTrim, TextAnchor.MiddleCenter);
            _powerSurgeTxt.rectTransform.anchorMin = Vector2.zero;
            _powerSurgeTxt.rectTransform.anchorMax = Vector2.one;
            _powerSurgeTxt.rectTransform.offsetMin = new Vector2(138f, 4f);
            _powerSurgeTxt.rectTransform.offsetMax = new Vector2(-92f, 0f);
            AddShadowOutline(_powerSurgeTxt.gameObject, new Color(0.03f, 0.08f, 0.06f, 0.96f));
            _powerSurgeGo = rt.gameObject;
            _powerSurgeGo.SetActive(false);
        }

        void BuildProfileHubModal(RectTransform root)
        {
            _profileModal = MakePanel("ProfileHubModal", root, new Color(0.03f, 0.06f, 0.06f, 0.86f));
            var mrt = _profileModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("ProfileBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(952, 1068), "ui_panel_modal");

            var ribbon = MakeSlicedBox("ProfileRibbon", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 34), new Vector2(780, 126), "ui_banner_ribbon");
            var hdr = MakeText("Hdr", ribbon, "主公个人中心", _brushFont, 60, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchoredPosition = new Vector2(0, 8);
            hdr.rectTransform.sizeDelta = new Vector2(540, 82);
            AddShadowOutline(hdr.gameObject, new Color(0.08f, 0.03f, 0.02f, 0.96f));
            MakeCloseButton("CloseProfileX", box, new Vector2(-18, -18), HideProfileModal);

            // Zone 1: 主公名片与三格战绩卡（亮暖象牙内底 + 玩家ID一键复制！）
            var cardZone = MakeSlicedBox("ProfileHeaderCard", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(856, 286), "ui_panel_parchment_inner");
            var avRing = MakeSlicedBox("PfAvRing", cardZone, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -28), new Vector2(106, 106), "ui_badge_ring");
            _pfAvRingRt = avRing;
            avRing.GetComponent<Image>().type = Image.Type.Simple; avRing.GetComponent<Image>().color = ColGoldTrim;
            MakeIcon("PfAv", avRing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(86, 86), "icon_avatar_shu");

            _pfNameTxt = MakeText("PfName", cardZone, "蜀汉主公", _heavyFont, 38, ColDarkInk, TextAnchor.MiddleLeft);
            _pfNameTxt.rectTransform.anchorMin = _pfNameTxt.rectTransform.anchorMax = _pfNameTxt.rectTransform.pivot = new Vector2(0, 1);
            _pfNameTxt.rectTransform.anchoredPosition = new Vector2(160, -34);
            _pfNameTxt.rectTransform.sizeDelta = new Vector2(460, 48);

            _pfIdTxt = MakeText("PfId", cardZone, "玩家 ID：SG-0001", _boldFont, 24, new Color(0.36f, 0.28f, 0.18f, 1f), TextAnchor.MiddleLeft);
            _pfIdTxt.rectTransform.anchorMin = _pfIdTxt.rectTransform.anchorMax = _pfIdTxt.rectTransform.pivot = new Vector2(0, 1);
            _pfIdTxt.rectTransform.anchoredPosition = new Vector2(160, -88);
            _pfIdTxt.rectTransform.sizeDelta = new Vector2(460, 36);

            var copyIdBtn = MakeArtButton("PfCopyIdBtn", cardZone, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -44), new Vector2(178, 66), UiBtnStyle.Gold, "复制 ID", 24, out _);
            copyIdBtn.onClick.AddListener(() =>
            {
                string pid = PlatformService.NeutralPlayerId;
                PlatformService.CopyToClipboard(pid);
                ShowToastBanner($"已复制玩家 ID：{pid}");
            });

            // 3 格战绩速览卡
            Text MakeSummaryTile(string n, float x, string label)
            {
                var tCard = MakeSlicedBox(n, cardZone, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x, 26), new Vector2(252, 108), "ui_card_stat_ivory");
                var lTxt = MakeText("L", tCard, label, _boldFont, 22, new Color(0.45f, 0.34f, 0.20f, 1f), TextAnchor.MiddleCenter);
                lTxt.rectTransform.anchoredPosition = new Vector2(0, 24); lTxt.rectTransform.sizeDelta = new Vector2(230, 30);
                var vTxt = MakeText("V", tCard, "--", _heavyFont, 32, new Color(0.10f, 0.36f, 0.28f, 1f), TextAnchor.MiddleCenter);
                vTxt.rectTransform.anchoredPosition = new Vector2(0, -18); vTxt.rectTransform.sizeDelta = new Vector2(236, 40);
                return vTxt;
            }
            _pfPowerVal = MakeSummaryTile("PfPowTile", -268f, "全军战力");
            _pfWinsVal  = MakeSummaryTile("PfWinTile",    0f, "累计胜场");
            _pfRankVal  = MakeSummaryTile("PfRnkTile",  268f, "当前段位");

            // Zone 2: 声音与触感震动设置卡（3 行宽敞暖象牙开关，每行高 96px，副标题充裕留白！）
            var audioZone = MakeSlicedBox("AudioSettingsZone", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -58), new Vector2(856, 360), "ui_panel_parchment_inner");

            void BuildSettingRow(float y, string title, string sub, out Image btnBg, out Text btnTxt, Action onClick)
            {
                var row = MakeSlicedBox("Row_" + title, audioZone, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(788, 96), "ui_card_stat_ivory");
                var t1 = MakeText("T1", row, title, _heavyFont, 28, ColDarkInk, TextAnchor.MiddleLeft);
                t1.rectTransform.anchorMin = t1.rectTransform.anchorMax = t1.rectTransform.pivot = new Vector2(0, 0.5f);
                t1.rectTransform.anchoredPosition = new Vector2(36, 20); t1.rectTransform.sizeDelta = new Vector2(460, 36);
                var t2 = MakeText("T2", row, sub, _boldFont, 21, new Color(0.42f, 0.34f, 0.24f, 1f), TextAnchor.MiddleLeft);
                t2.rectTransform.anchorMin = t2.rectTransform.anchorMax = t2.rectTransform.pivot = new Vector2(0, 0.5f);
                t2.rectTransform.anchoredPosition = new Vector2(36, -14); t2.rectTransform.sizeDelta = new Vector2(510, 30);
                var btn = MakeArtButton("Btn_" + title, row, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 2), new Vector2(182, 68), UiBtnStyle.Jade, "已开启", 26, out btnTxt);
                btnBg = btn.GetComponent<Image>();
                btn.onClick.AddListener(() => onClick?.Invoke());
            }

            BuildSettingRow( 106f, "背景配乐", "战场古风交响与节奏氛围", out _pfBgmBtnBg, out _pfBgmBtnTxt, () => OnToggleBgm?.Invoke());
            BuildSettingRow(   0f, "战斗音效", "刀枪交锋、落城与合营音效", out _pfSfxBtnBg, out _pfSfxBtnTxt, () => OnToggleSfx?.Invoke());
            BuildSettingRow(-106f, "触感震动", "建营、2★合营与赤壁火船微震反馈", out _pfHapBtnBg, out _pfHapBtnTxt, () => OnToggleHaptic?.Invoke());

            // Zone 3: 合规与社交互动行（分享给好友 + 隐私保护，零云同步/Debug 杂钮！）
            var shareBtn = MakeArtButton("PfShareBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-216, 126), new Vector2(404, 86), UiBtnStyle.Gold, "分享给好友", 30, out _);
            shareBtn.onClick.AddListener(() => OnShareFriend?.Invoke());

            var privBtn = MakeArtButton("PfPrivacyBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(216, 126), new Vector2(404, 86), UiBtnStyle.Slate, "隐私保护协议", 28, out _);
            privBtn.onClick.AddListener(() => OnOpenPrivacy?.Invoke());

            // Zone 4: 整行纯净动态版本号（FiveTapTrigger 静默 5 连点唤起统一包 PublishDiagnosticDialog 6位认领码！）
            var verGo = new GameObject("VersionFooter");
            verGo.transform.SetParent(box, false);
            var vRt = verGo.AddComponent<RectTransform>();
            vRt.anchorMin = vRt.anchorMax = vRt.pivot = new Vector2(0.5f, 0);
            vRt.anchoredPosition = new Vector2(0, 38);
            vRt.sizeDelta = new Vector2(820, 58);
            var vBtn = verGo.AddComponent<Button>();
            ApplyCrispButtonColors(vBtn);
            verGo.AddComponent<UiButtonPressFeel>();
            vBtn.onClick.AddListener(() =>
            {
                if (_verTapTrigger.RecordTap(Time.unscaledTime))
                {
                    _wxUserInfoOverlay?.SetVisible(false);
                    PublishDiagnosticDialog.Show(new PublishDiagnosticOptions
                    {
                        GameName = CloudConfig.GameName,
                        PlayerId = PlatformService.NeutralPlayerId,
                        CloudSyncStatus = CloudSync.StatusSummary,
                        Font = _boldFont,
                        ParentRoot = root,
                        OnToast = msg => ShowToastBanner(msg),
                        OnClosed = () =>
                        {
                            if (_profileModal != null && _profileModal.activeSelf)
                                _wxUserInfoOverlay?.SetVisible(true);
                        }
                    }, root);
                }
            });
            var vTxt = MakeText("VerTxt", vRt, AppVersionInfo.FormatFooter(CloudConfig.GameName), _boldFont, 22, new Color(0.76f, 0.86f, 0.82f, 0.90f), TextAnchor.MiddleCenter);
            StretchFull(vTxt.rectTransform);

            // 双轨远程/开发态工坊按钮（默认 fail-closed，普通玩家绝对不可见！）
            _pfGmEntryBtn = MakeArtButton("PfGmEntryBtn", box, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-28, 36), new Vector2(164, 54), UiBtnStyle.Crimson, "调试工坊", 22, out _);
            _pfGmEntryBtn.onClick.AddListener(ShowGmWorkshopModal);
            _pfGmEntryBtn.gameObject.SetActive(false);

            BuildGmWorkshopModal(root);
            _profileModal.SetActive(false);
        }

        void ShowGmWorkshopModal()
        {
            if (!Gm.Allowed) return;
            _wxUserInfoOverlay?.SetVisible(false);
            if (_gmModal != null) _gmModal.SetActive(true);
        }

        void BuildGmWorkshopModal(RectTransform root)
        {
            _gmModal = MakePanel("GmWorkshopModal", root, new Color(0.03f, 0.05f, 0.06f, 0.90f));
            var mrt = _gmModal.GetComponent<RectTransform>();
            StretchModalBackdrop(mrt);

            var box = MakeSlicedBox("GmBox", mrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880, 920), "ui_panel_modal");
            var hdr = MakeText("GmHdr", box, "内部验收调试工坊", _heavyFont, 40, ColGoldTrim, TextAnchor.MiddleCenter);
            hdr.rectTransform.anchorMin = hdr.rectTransform.anchorMax = hdr.rectTransform.pivot = new Vector2(0.5f, 1);
            hdr.rectTransform.anchoredPosition = new Vector2(0, -48); hdr.rectTransform.sizeDelta = new Vector2(680, 56);
            MakeCloseButton("CloseGmX", box, new Vector2(-18, -18), () =>
            {
                _gmModal.SetActive(false);
                if (_profileModal != null && _profileModal.activeSelf) _wxUserInfoOverlay?.SetVisible(true);
            });

            void AddGmAction(float x, float y, string label, UiBtnStyle style, Action act)
            {
                var b = MakeArtButton("Gm_" + label, box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, y), new Vector2(360, 84), style, label, 26, out _);
                b.onClick.AddListener(() => { if (!Gm.Allowed) return; act?.Invoke(); });
            }

            AddGmAction(-195, -160, "发军饷+5000", UiBtnStyle.Gold, () => OnGmCommand?.Invoke("grant_coins", 5000));
            AddGmAction( 195, -160, "发木材+3000", UiBtnStyle.Jade, () => OnGmCommand?.Invoke("grant_wood", 3000));
            AddGmAction(-195, -268, "发残卷+500",  UiBtnStyle.Gold, () => OnGmCommand?.Invoke("grant_scrolls", 500));
            AddGmAction( 195, -268, "发玉璧+1000", UiBtnStyle.Jade, () => OnGmCommand?.Invoke("grant_jade", 1000));
            AddGmAction(-195, -376, "解锁全24卡",  UiBtnStyle.Gold, () => OnGmCommand?.Invoke("unlock_all_cards", 1));
            AddGmAction( 195, -376, "解锁全6宝物", UiBtnStyle.Jade, () => OnGmCommand?.Invoke("unlock_all_artifacts", 1));
            AddGmAction(-195, -484, "推进+10关",   UiBtnStyle.Slate, () => OnGmCommand?.Invoke("advance_stage", 10));
            AddGmAction( 195, -484, "跨天重置",    UiBtnStyle.Slate, () => OnGmCommand?.Invoke("force_next_day", 1));
            AddGmAction(-195, -592, "全解锁FTUE",  UiBtnStyle.Slate, () => OnGmCommand?.Invoke("unlock_all_ftue", 1));
            AddGmAction( 195, -592, "立即推云档",  UiBtnStyle.Jade, () => CloudSync.FlushNow("gm-manual"));

            // 标配红色高危钮：本地双槽 + 远程云端物理一键清档（必经二次确认）
            var wipeBtn = MakeArtButton("GmWipeBtn", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 76), new Vector2(740, 96), UiBtnStyle.Crimson, "⚠ 一键清档（本地双槽 + 云端全清回第1关）", 26, out _);
            wipeBtn.onClick.AddListener(() =>
            {
                if (!Gm.Allowed || !Gm.HasPermission("wipe")) return;
                if (_gmWipeConfirmModal != null) _gmWipeConfirmModal.SetActive(true);
            });
            _gmModal.SetActive(false);

            // 清档二次确认防误触弹窗
            _gmWipeConfirmModal = MakePanel("GmWipeConfirmModal", root, new Color(0.02f, 0.03f, 0.04f, 0.92f));
            StretchModalBackdrop(_gmWipeConfirmModal.GetComponent<RectTransform>());
            var cBox = MakeSlicedBox("WipeConfirmBox", _gmWipeConfirmModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 480), "ui_panel_modal");
            var cTitle = MakeText("CT", cBox, "确认彻底清空全部存档？", _heavyFont, 38, new Color(1f, 0.52f, 0.44f, 1f), TextAnchor.MiddleCenter);
            cTitle.rectTransform.anchoredPosition = new Vector2(0, 146); cTitle.rectTransform.sizeDelta = new Vector2(720, 52);
            var cBody = MakeText("CB", cBox, "将彻底清除本地主备双槽、同步元数据与云端存档，\n全部卡牌/领地/引导重置回第 1 关新手态且不可恢复！", _boldFont, 26, ColCreamText, TextAnchor.MiddleCenter);
            cBody.rectTransform.anchoredPosition = new Vector2(0, 26); cBody.rectTransform.sizeDelta = new Vector2(740, 120);
            var cancelBtn = MakeArtButton("WipeCancel", cBox, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-180, 56), new Vector2(310, 84), UiBtnStyle.Slate, "取 消", 28, out _);
            cancelBtn.onClick.AddListener(() => _gmWipeConfirmModal.SetActive(false));
            var okBtn = MakeArtButton("WipeOk", cBox, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(180, 56), new Vector2(310, 84), UiBtnStyle.Crimson, "确认全清", 28, out _);
            okBtn.onClick.AddListener(() =>
            {
                if (!Gm.Allowed || !Gm.HasPermission("wipe")) return;
                _gmWipeConfirmModal.SetActive(false);
                _gmModal.SetActive(false);
                HideProfileModal();
                OnGmWipeSave?.Invoke();
            });
            _gmWipeConfirmModal.SetActive(false);
        }
    }
}
