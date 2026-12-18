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
    /// 《三国占城令》统一平台门面（100% 对齐工作室 com.gp.publish-sdk 全量基础底座）：
    /// - 统一登录（CloudBackend + PublishAuthClient + UnionID + [Identity]）、双槽云存档（SaveManager + CloudSync）；
    /// - 微信原生封面由 PublishLoadingView 首帧落屏后无缝接管（严禁在 WX.InitSDK 过早 WxLoadingPage.Hide 导致黑闪）；
    /// - 微信官方隐私门延后至 Loading 退场后触发，绝不打断启动加载；
    /// - 完整 GameOS 经分漏斗埋点（boot_milestone / session_start / app_show / session_end / level_* / ad_* / currency_change / share）。
    /// </summary>
    public static class PlatformService
    {
        public static bool Initialized { get; private set; }
        public static bool WxSdkReady { get; private set; }
        public static bool IsWeChatRuntime => CloudBackend.IsWechatRuntime;
        public static bool PrivacyAgreed => WxPrivacyGate.PrivacyAgreed;

        public static event Action AudioShouldPause;
        public static event Action AudioShouldResume;

        static bool _sessionTracked;
        static string _localAnonUid = "";
        static long _lastHideMs;
        static float _lastSessionEndAt = -10f;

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
                    WxSdkReady = true;
                    CloudBackend.InitShareMenu();
                    WX.OnShow(_ =>
                    {
                        NotifyAudioResume();
                        OnAppShow();
                    });
                    WX.OnHide(_ =>
                    {
                        NotifyAudioPause();
                        OnAppHide("wx_hide");
                    });
                    WX.OnAudioInterruptionBegin(_ => NotifyAudioPause());
                    WX.OnAudioInterruptionEnd(_ => NotifyAudioResume());
                });
            }
            catch (Exception e)
            {
                WxSdkReady = true;
                Debug.LogWarning("[Platform] WX.InitSDK warning: " + e.Message);
            }
#else
            WxSdkReady = true;
#endif
            BootMilestone("app_boot");
        }

        public static void BootMilestone(string stage, Dictionary<string, object> extra = null)
        {
            if (SaveManager.Volatile) return;
            CloudBackend.Init();
            PublishSdk.Analytics.TrackBootMilestone(stage, -1L, extra);
        }

        public static void SetConfigVersion(string version)
        {
            if (SaveManager.Volatile || string.IsNullOrEmpty(version)) return;
            CloudBackend.Init();
            PublishSdk.Analytics.SetConfigVersion(version);
        }

        public static void BindAnalyticsUser(string cloudUserId)
        {
            if (SaveManager.Volatile) return;
            CloudBackend.Init();
            string uid = !string.IsNullOrEmpty(cloudUserId) ? cloudUserId : LocalUid;
            if (!string.IsNullOrEmpty(uid))
                PublishSdk.Analytics.SetUserId(uid, trackLogin: true, flushImmediately: true);
            if (!_sessionTracked)
            {
                _sessionTracked = true;
                PublishSdk.Analytics.TrackSessionStart("main_boot", CloudSync.StatusSummary);
                _ = PublishSdk.Analytics.FlushAsync("session-start");
            }
        }

        public static void OnAppHide(string reason = "app_hide")
        {
            if (!_sessionTracked || SaveManager.Volatile) return;
            _lastHideMs = CloudBackend.NowMs();
            if (Time.realtimeSinceStartup - _lastSessionEndAt < 1f)
            {
                _ = PublishSdk.Analytics.FlushAsync(reason ?? "hide");
                return;
            }
            _lastSessionEndAt = Time.realtimeSinceStartup;
            PublishSdk.Analytics.TrackSessionEnd(reason ?? "app_hide");
        }

        public static void OnAppShow()
        {
            if (!_sessionTracked || SaveManager.Volatile) return;
            long bgMs = _lastHideMs > 0L ? Math.Max(0L, CloudBackend.NowMs() - _lastHideMs) : 0L;
            _lastHideMs = 0L;
            PublishSdk.Analytics.TrackAppShow(bgMs);
            PublishSdk.Analytics.CaptureLaunchAttribution(null, true);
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

        public static void OpenPrivacyContract(MonoBehaviour host = null, Action onDone = null)
        {
            WxPrivacyGate.EnsurePrivacy(host, true, _ => onDone?.Invoke());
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
            if (!Initialized || SaveManager.Volatile) return;
            PublishSdk.Analytics.TrackLevelStart(Math.Max(1, stageIdx).ToString(), new Dictionary<string, object>
            {
                { "stage_name", title ?? "" },
                { "mode", isArena ? "arena" : "campaign" }
            });
        }

        public static void TrackLevelEnd(int stageIdx, bool won, float durationSec, int merges, bool isArena = false)
        {
            if (!Initialized || SaveManager.Volatile) return;
            long ms = (long)(durationSec * 1000f);
            var extra = new Dictionary<string, object>
            {
                { "merges", merges },
                { "mode", isArena ? "arena" : "campaign" }
            };
            string id = Math.Max(1, stageIdx).ToString();
            if (won) PublishSdk.Analytics.TrackLevelClear(id, ms, extra);
            else PublishSdk.Analytics.TrackLevelFail(id, "defeat", ms, extra);
        }

        public static void TrackFtueStep(string stepKey, int stepIndex)
        {
            if (!Initialized || SaveManager.Volatile) return;
            PublishSdk.Analytics.TrackTutorialStep(stepKey ?? "", new Dictionary<string, object>
            {
                { "step_index", stepIndex }
            });
        }

        public static void TrackCurrencyChange(string currency, long delta, long balanceAfter, string reason)
        {
            if (!Initialized || SaveManager.Volatile || delta == 0L) return;
            PublishSdk.Analytics.TrackCurrencyChange(currency, delta, balanceAfter, reason);
        }

        public static void TrackMetaAction(string action, string targetId, int value = 0)
        {
            if (!Initialized || SaveManager.Volatile) return;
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
            if (!SaveManager.Volatile)
                PublishSdk.Analytics.TrackShare(string.IsNullOrEmpty(query) ? "default" : query);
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
