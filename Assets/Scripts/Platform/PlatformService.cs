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
    /// 统一发行底座薄封装：接入 com.gp.publish-sdk 的登录/双槽本地防坏档/经分埋点/隐私门/分享菜单与微信音频生命周期。
    /// </summary>
    public static class PlatformService
    {
        public static bool Initialized { get; private set; }
        public static bool IsWeChatRuntime
        {
            get
            {
#if SANGUO_WX_RUNTIME
                return true;
#else
                return false;
#endif
            }
        }

        public static event Action AudioShouldPause;
        public static event Action AudioShouldResume;

        static bool _sessionTracked;
        static string SaveBackupKey => CloudConfig.SaveSlotKey + "_bak";
        public static string LocalUid { get; private set; } = "";

        public static void Boot()
        {
            if (Initialized) return;
            Initialized = true;

            PublishSdk.Init(new PublishSdkInitOptions
            {
                GameKey = CloudConfig.GameKey,
                AppVersion = AppVersionInfo.RawVersion,
                PrimaryOrigin = CloudConfig.BaseUrl,
                FallbackOrigin = CloudConfig.AltUrl,
                ManageIdentityCacheKey = CloudConfig.ManageIdentityKey,
                IsWeChatProvider = () => IsWeChatRuntime,
                IsDevtoolsProvider = IsWeChatDevtools,
                PlatformNameProvider = () => IsWeChatRuntime ? "wechat" : Application.platform.ToString().ToLowerInvariant(),
            });

#if SANGUO_WX_RUNTIME
            try
            {
                WX.InitSDK(_ =>
                {
                    WxLoadingPage.Hide();
                    WX.ShowShareMenu(new ShowShareMenuOption
                    {
                        withShareTicket = true,
                        menus = new[] { "shareAppMessage", "shareTimeline" }
                    });
                    WX.OnShareAppMessage(new WXShareAppMessageParam
                    {
                        title = CloudConfig.ShareTitle,
                        imageUrl = CloudConfig.ShareImageUrl,
                        query = "from=share_card"
                    });
                    WX.OnShareTimeline(resolve =>
                    {
                        resolve?.Invoke(new OnShareTimelineListenerResult
                        {
                            title = CloudConfig.ShareTitle,
                            imageUrl = CloudConfig.ShareImageUrl,
                            query = "from=share_timeline"
                        });
                    });
                    WX.OnShow(_ => AudioShouldResume?.Invoke());
                    WX.OnHide(_ => AudioShouldPause?.Invoke());
                    WX.OnAudioInterruptionBegin(_ => AudioShouldPause?.Invoke());
                    WX.OnAudioInterruptionEnd(_ => AudioShouldResume?.Invoke());
                    WxPrivacyGate.EnsurePrivacy(null, true, null);
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Platform] WX.InitSDK warning: " + e.Message);
            }
#endif
            PublishSdk.Analytics.TrackBootMilestone("demo_boot", 0L, null);
            EnsureLocalSession();
        }

        static void EnsureLocalSession()
        {
            if (_sessionTracked) return;
            _sessionTracked = true;
            string uid = PlayerPrefs.GetString(CloudConfig.GameKey + "_local_uid", "");
            if (string.IsNullOrEmpty(uid))
            {
                uid = "sg_" + Guid.NewGuid().ToString("N").Substring(0, 12);
                PlayerPrefs.SetString(CloudConfig.GameKey + "_local_uid", uid);
                PlayerPrefs.Save();
            }
            LocalUid = uid;
            PublishSdk.Analytics.SetUserId(uid, trackLogin: true, flushImmediately: false);
            PublishSdk.Analytics.TrackSessionStart("diorama_boot", "style_a_slice");
        }

        static bool IsWeChatDevtools()
        {
#if SANGUO_WX_RUNTIME
            try
            {
                var info = WX.GetSystemInfoSync();
                return info != null && string.Equals(info.platform, "devtools", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
#else
            return false;
#endif
        }

        public static PlayerProgress LoadProgress()
        {
            try
            {
                string raw = LocalDualSlotStore.ReadWithBackupFallback(
                    PlayerPrefsPublishStorage.Default, CloudConfig.SaveSlotKey, SaveBackupKey);
                if (!string.IsNullOrEmpty(raw))
                {
                    var p = JsonUtility.FromJson<PlayerProgress>(raw);
                    if (p != null) return p;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Platform] LoadProgress fallback: " + e.Message);
            }
            return new PlayerProgress();
        }

        public static void SaveProgress(PlayerProgress p)
        {
            if (p == null) return;
            try
            {
                LocalDualSlotStore.WriteWithBackupRotation(
                    PlayerPrefsPublishStorage.Default, CloudConfig.SaveSlotKey, SaveBackupKey, JsonUtility.ToJson(p));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Platform] SaveProgress failed: " + e.Message);
            }
        }

        public static void TrackLevelStart(int stageIdx, string title)
        {
            if (!Initialized) return;
            PublishSdk.Analytics.TrackLevelStart((stageIdx + 1).ToString(),
                new Dictionary<string, object> { { "stage_name", title } });
        }

        public static void TrackLevelEnd(int stageIdx, bool won, float durationSec, int merges)
        {
            if (!Initialized) return;
            long ms = (long)(durationSec * 1000f);
            var extra = new Dictionary<string, object> { { "merges", merges } };
            if (won) PublishSdk.Analytics.TrackLevelClear((stageIdx + 1).ToString(), ms, extra);
            else PublishSdk.Analytics.TrackLevelFail((stageIdx + 1).ToString(), "defeat", ms, extra);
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

        public static void ShareToFriend(string customTitle = null)
        {
#if SANGUO_WX_RUNTIME
            try
            {
                WX.ShareAppMessage(new ShareAppMessageOption
                {
                    title = string.IsNullOrEmpty(customTitle) ? CloudConfig.ShareTitle : customTitle,
                    imageUrl = CloudConfig.ShareImageUrl,
                    query = "from=profile_share"
                });
            }
            catch (Exception e) { Debug.LogWarning("[Platform] ShareAppMessage warning: " + e.Message); }
#endif
        }

        public static void OpenPrivacyContract(Action onDone = null)
        {
#if SANGUO_WX_RUNTIME
            try { WxPrivacyGate.EnsurePrivacy(null, true, _ => onDone?.Invoke()); return; } catch { }
#endif
            onDone?.Invoke();
        }

        public static void ShowRewardedAd(string placement, Action onRewarded)
        {
            if (Initialized)
            {
                PublishSdk.Analytics.Track("ad_entry_show", new Dictionary<string, object> { { "placement", placement } });
                PublishSdk.Analytics.Track("ad_reward_granted", new Dictionary<string, object> { { "placement", placement } });
            }
            // 垂直切片 Demo 阶段直通发放奖励（接正式微信广告位 ID 后替换为 WX.CreateRewardedVideoAd multiton）
            onRewarded?.Invoke();
        }
    }
}
