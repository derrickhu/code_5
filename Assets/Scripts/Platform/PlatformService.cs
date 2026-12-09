#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define SANGUO_WX_RUNTIME
#endif
using System;
using System.Collections.Generic;
using Gp.PublishSdk;
using SanGuo.Sim;
using UnityEngine;
#if SANGUO_WX_RUNTIME
using WeChatWASM;
#endif

namespace SanGuo.Platform
{
    /// <summary>
    /// 《三国占城令》统一平台门面（100% 驱动 com.gp.publish-sdk 11/11 全量基础底座）：
    /// - 统一登录（CloudBackend + PublishAuthClient + UnionID + [Identity]）、双槽云存档（SaveManager + CloudSync）；
    /// - 微信官方隐私门（WxPrivacyGate.PrivacyAgreed + 原生按钮防穿透）、统一剪贴板（WxClipboard）；
    /// - 微信多广告位 multiton（RewardGate）、首帧转发、音频来电/切后台中断恢复与 5 大经分漏斗埋点。
    /// </summary>
    public static class PlatformService
    {
        public static bool Initialized { get; private set; }
        public static bool IsWeChatRuntime => CloudBackend.IsWechatRuntime;
        public static bool PrivacyAgreed => WxPrivacyGate.PrivacyAgreed;

        public static event Action AudioShouldPause;
        public static event Action AudioShouldResume;

        static bool _sessionTracked;
        static string _localAnonUid = "";

        public static string LocalUid
        {
            get
            {
                if (!string.IsNullOrEmpty(CloudBackend.UserId)) return CloudBackend.UserId;
                if (!string.IsNullOrEmpty(_localAnonUid)) return _localAnonUid;
                string uid = PlayerPrefs.GetString(CloudConfig.GameKey + "_local_uid", "");
                if (string.IsNullOrEmpty(uid))
                {
                    uid = "sg_" + Guid.NewGuid().ToString("N").Substring(0, 12);
                    PlayerPrefs.SetString(CloudConfig.GameKey + "_local_uid", uid);
                    PlayerPrefs.Save();
                }
                _localAnonUid = uid;
                return _localAnonUid;
            }
        }

        public static string NeutralPlayerId
        {
            get
            {
                if (!string.IsNullOrEmpty(GameManage.PlayerCode)) return GameManage.PlayerCode;
                string raw = LocalUid;
                if (raw.StartsWith("wx:") && raw.Length > 10) return "SG-" + raw.Substring(3, 8).ToUpperInvariant();
                return raw.Replace("sg_", "SG-").ToUpperInvariant();
            }
        }

        public static void Boot()
        {
            if (Initialized) return;
            Initialized = true;

            CloudBackend.Init();
            GameManage.Init();

#if SANGUO_WX_RUNTIME
            try
            {
                WX.InitSDK(_ =>
                {
                    WxLoadingPage.Hide();
                    CloudBackend.InitShareMenu();
                    WX.OnShow(_ => NotifyAudioResume());
                    WX.OnHide(_ => NotifyAudioPause());
                    WX.OnAudioInterruptionBegin(_ => NotifyAudioPause());
                    WX.OnAudioInterruptionEnd(_ => NotifyAudioResume());
                    WxPrivacyGate.EnsurePrivacy(null, true, null);
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Platform] WX.InitSDK warning: " + e.Message);
            }
#endif
            PublishSdk.Analytics.TrackBootMilestone("app_boot", 0L, null);
        }

        public static void BindAnalyticsUser(string cloudUserId)
        {
            string uid = !string.IsNullOrEmpty(cloudUserId) ? cloudUserId : LocalUid;
            PublishSdk.Analytics.SetUserId(uid, trackLogin: true, flushImmediately: false);
            if (!_sessionTracked)
            {
                _sessionTracked = true;
                PublishSdk.Analytics.TrackSessionStart("v10_boot", CloudBackend.DetectAnalyticsPlatform());
            }
        }

        public static void NotifyAudioPause() => AudioShouldPause?.Invoke();
        public static void NotifyAudioResume() => AudioShouldResume?.Invoke();

        public static PlayerProgress LoadProgress()
        {
            var loaded = SaveManager.Load();
            return loaded ?? SaveMigrator.CreateFreshProgress();
        }

        public static void SaveProgress(PlayerProgress p, bool touchCloud = true)
        {
            SaveManager.Save(p, touchCloud);
        }

        public static void CopyToClipboard(string text)
        {
            CloudBackend.CopyToClipboard(text);
        }

        public static void OpenPrivacyContract(Action onDone = null)
        {
            WxPrivacyGate.EnsurePrivacy(null, true, _ => onDone?.Invoke());
        }

        /// <summary>为微信端个人中心头像挂载防穿透原生授权按钮（自动检查 WxPrivacyGate.PrivacyAgreed）。</summary>
        public static INativeOverlayHandle AttachWxUserInfoButton(RectTransform targetRt, Action<string> onNickResolved)
        {
            var driver = WxPlatformBridge.Driver;
            if (driver == null || !driver.IsWeChatRuntime || !WxPrivacyGate.PrivacyAgreed || targetRt == null)
                return null;
            var corners = new Vector3[4];
            targetRt.GetWorldCorners(corners);
            var screenRect = new Rect(corners[0].x, corners[0].y,
                Mathf.Max(48f, corners[2].x - corners[0].x),
                Mathf.Max(48f, corners[2].y - corners[0].y));
            var handle = driver.CreateUserInfoButton(screenRect, (nick, _) =>
            {
                string clean = WxProfileNameFilter.Sanitize(nick);
                if (!string.IsNullOrEmpty(clean)) onNickResolved?.Invoke(clean);
            });
            handle?.SetVisible(true);
            return handle;
        }

        public static void TrackLevelStart(int stageIdx, string title, bool isArena = false)
        {
            if (!Initialized) return;
            PublishSdk.Analytics.TrackLevelStart((stageIdx + 1).ToString(), new Dictionary<string, object>
            {
                { "stage_name", title ?? "" },
                { "mode", isArena ? "arena" : "campaign" }
            });
        }

        public static void TrackLevelEnd(int stageIdx, bool won, float durationSec, int merges, bool isArena = false)
        {
            if (!Initialized) return;
            long ms = (long)(durationSec * 1000f);
            var extra = new Dictionary<string, object>
            {
                { "merges", merges },
                { "mode", isArena ? "arena" : "campaign" }
            };
            if (won) PublishSdk.Analytics.TrackLevelClear((stageIdx + 1).ToString(), ms, extra);
            else PublishSdk.Analytics.TrackLevelFail((stageIdx + 1).ToString(), "defeat", ms, extra);
        }

        public static void TrackFtueStep(string stepKey, int stepIndex)
        {
            if (!Initialized) return;
            PublishSdk.Analytics.Track("ftue_step", new Dictionary<string, object>
            {
                { "step_key", stepKey },
                { "step_index", stepIndex }
            });
        }

        public static void TrackMetaAction(string action, string targetId, int value = 0)
        {
            if (!Initialized) return;
            PublishSdk.Analytics.Track("meta_action", new Dictionary<string, object>
            {
                { "action", action },
                { "target", targetId ?? "" },
                { "value", value }
            });
        }

        public static bool HapticEnabled { get; set; } = true;

        public static void VibrateLight()
        {
            if (!HapticEnabled) return;
#if SANGUO_WX_RUNTIME
            try { WX.VibrateShort(new VibrateShortOption { type = "light" }); } catch { }
#endif
        }

        public static void VibrateMedium()
        {
            if (!HapticEnabled) return;
#if SANGUO_WX_RUNTIME
            try { WX.VibrateShort(new VibrateShortOption { type = "medium" }); } catch { }
#endif
        }

        public static void ShareToFriend(string customTitle = null, string query = "from=profile_share")
        {
            PublishSdk.Analytics.Track("share_friend", new Dictionary<string, object> { { "query", query ?? "" } });
#if SANGUO_WX_RUNTIME
            try
            {
                WX.ShareAppMessage(new ShareAppMessageOption
                {
                    title = string.IsNullOrEmpty(customTitle) ? CloudConfig.ShareTitle : customTitle,
                    imageUrl = CloudConfig.ShareImageUrl,
                    query = query ?? "from=profile_share"
                });
            }
            catch (Exception e) { Debug.LogWarning("[Platform] ShareAppMessage warning: " + e.Message); }
#endif
        }

        public static void ShowRewardedAd(string placement, Action onRewarded, Action onCancelled = null)
        {
            RewardGate.RequestReward(placement, onRewarded, onCancelled);
        }
    }
}
