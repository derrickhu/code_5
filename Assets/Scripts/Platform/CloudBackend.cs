#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define SANGUO_WX_RUNTIME
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Gp.PublishSdk;
using UnityEngine;
#if SANGUO_WX_RUNTIME
using WeChatWASM;
#endif

namespace SanGuo.Platform
{
    [Serializable]
    public sealed class CloudPayload
    {
        public string save;
    }

    [Serializable]
    public sealed class CloudRemote
    {
        public int schemaVersion;
        public long updatedAt;
        public int wipeEpoch;
        public bool wiped;
        public CloudPayload payload;
    }

    [Serializable]
    public sealed class CloudSaveData
    {
        public string userId;
        public string platform;
        public bool exists;
        public bool wiped;
        public int wipeEpoch;
        public int deletedCount;
        public int schemaVersion;
        public long updatedAt;
        public CloudPayload payload;
        public CloudRemote remote;
    }

    [Serializable]
    public sealed class CloudReply
    {
        public bool ok;
        public string code;
        public string error;
        public CloudSaveData data;
    }

    [Serializable]
    public sealed class PushBody
    {
        public int schemaVersion;
        public long updatedAt;
        public long baseRemoteUpdatedAt;
        public int wipeEpoch;
        public bool forceOverwrite;
        public string clientFingerprint;
        public CloudPayload payload;
    }

    [Serializable]
    public sealed class WipeBody
    {
        public string reason;
        public string freshSave;
        public int schemaVersion;
        public string clientFingerprint;
    }

    /// <summary>
    /// 《三国占城令》统一发行底座薄适配层（100% 委托 com.gp.publish-sdk）：
    /// - 统一登录主路径（publish-auth + UnionID 透传 + [Identity] 日志）；
    /// - CloudBase 主备双域容灾 HTTP、sanguozc-api 云存档鉴权请求、首帧转发菜单、统一剪贴板与微信生命周期钩子。
    /// </summary>
    public static class CloudBackend
    {
        static bool _inited;
        static bool _announced;
        static bool _shareInited;

        public static string UserId => PublishAuthClient.UserId;
        public static string OpenId => PublishAuthClient.OpenId;
        public static string UnionId => PublishAuthClient.UnionId;
        public static string Token => PublishAuthClient.Token;
        public static bool UnionReady => PublishAuthClient.UnionReady;
        public static bool LoggingIn => PublishAuthClient.LoggingIn;
        public static bool LoginFailed { get; private set; }
        public static string LastError { get; private set; } = "";

#if SANGUO_WX_RUNTIME
        public static bool IsWechatRuntime => true;
#else
        public static bool IsWechatRuntime => false;
#endif

        public static event Action AccountReady;
        public static event Action AccountFailed;
        public static event Action AccountCleared;

        public static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public static void Init()
        {
            if (_inited) return;
            _inited = true;

#if SANGUO_WX_RUNTIME
            // 建立显式强引用防 UnityLinker 裁剪微信驱动，保证真机拿真实 OpenID / UnionID / GM
            Gp.PublishSdk.WeChat.WxRuntimeDriver.EnsureRegistered();
#endif

            PublishSdk.Init(new PublishSdkInitOptions
            {
                GameKey = CloudConfig.GameKey,
                AppVersion = AppVersionInfo.RawVersion,
                PrimaryOrigin = CloudConfig.BaseUrl,
                FallbackOrigin = CloudConfig.AltUrl,
                ManageIdentityCacheKey = CloudConfig.ManageIdentityKey,
                IsDevtoolsProvider = () => Gm.IsDevEnv,
                IsWeChatProvider = () => IsWechatRuntime,
                PlatformNameProvider = DetectAnalyticsPlatform,
                DeviceInfoProvider = BuildDeviceInfo,
                EnsureIdentityAsync = EnsureIdentityForManageAsync,
            });
            PublishSdk.Analytics.InstallUnityErrorHook();
            if (LiveOpsClient.Current != null && !string.IsNullOrEmpty(LiveOpsClient.Current.configVersion))
                PublishSdk.Analytics.SetConfigVersion(LiveOpsClient.Current.configVersion);

            if (PublishAuthClient.Session != null && !string.IsNullOrEmpty(PublishAuthClient.UserId))
            {
                PublishAuthClient.LogIdentity("cache", PublishAuthClient.Session);
                AnnounceReady();
            }
        }

        static Task EnsureIdentityForManageAsync(bool forceRefresh)
        {
            var tcs = new TaskCompletionSource<bool>();
            PublishAuthClient.Login((s, err) =>
            {
                if (err == null && s != null && !string.IsNullOrEmpty(s.userId))
                {
                    PublishAuthClient.LogIdentity("manage-refresh", s);
                    AnnounceReady();
                }
                tcs.TrySetResult(err == null);
            }, forceRefresh);
            return tcs.Task;
        }

        public static IEnumerator EnsureToken(Action<string> done, bool forceRefresh = false)
        {
            Init();
            if (!forceRefresh && PublishAuthClient.Session != null && PublishAuthClient.Session.IsValid(NowMs()))
            {
                if (!_announced)
                {
                    PublishAuthClient.LogIdentity("cache", PublishAuthClient.Session);
                    AnnounceReady();
                }
                done?.Invoke(null);
                yield break;
            }

            bool finished = false;
            PublishSession session = null;
            string err = null;
            PublishAuthClient.Login((s, e) =>
            {
                session = s;
                err = e;
                finished = true;
            }, forceRefresh);

            while (!finished) yield return null;

            if (err == null && session != null && !string.IsNullOrEmpty(session.userId))
            {
                LoginFailed = false;
                LastError = "";
                PublishAuthClient.LogIdentity("login", session);
                AnnounceReady();
                done?.Invoke(null);
                yield break;
            }

            LastError = err ?? "login failed";
            if (string.IsNullOrEmpty(UserId))
            {
                LoginFailed = true;
                AccountFailed?.Invoke();
            }
            done?.Invoke(LastError);
        }

        public static IEnumerator ForceRelogin(Action<string> done)
        {
            yield return EnsureToken(done, true);
        }

        public static void ClearToken()
        {
            _announced = false;
            PublishAuthClient.ClearSession();
            AccountCleared?.Invoke();
        }

        public static IEnumerator CallSaveApi(string path, string json, Action<long, CloudReply, string> done)
        {
            string err = null;
            yield return EnsureToken(e => err = e);
            if (err != null)
            {
                done?.Invoke(0, null, err);
                yield break;
            }

            long status = 0;
            string text = null;
            string netErr = null;
            yield return PostJson(path, json, Token, CloudConfig.RequestTimeoutSec, (s, t, e) => { status = s; text = t; netErr = e; });

            if (status == 401)
            {
                ClearToken();
                yield return EnsureToken(e => err = e, true);
                if (err != null)
                {
                    done?.Invoke(401, null, err);
                    yield break;
                }
                yield return PostJson(path, json, Token, CloudConfig.RequestTimeoutSec, (s, t, e) => { status = s; text = t; netErr = e; });
            }

            CloudReply reply = null;
            if (!string.IsNullOrEmpty(text))
            {
                try { reply = JsonUtility.FromJson<CloudReply>(text); }
                catch (Exception) { reply = null; }
            }

            bool ok = status == 200 && reply != null && reply.ok;
            string desc = ok
                ? null
                : (reply != null && !string.IsNullOrEmpty(reply.error)
                    ? reply.error
                    : (status == 0 && !string.IsNullOrEmpty(netErr) ? netErr : "HTTP " + status));
            done?.Invoke(status, reply, desc);
        }

        public static IEnumerator PostJson(string path, string json, string bearerToken, int timeoutSec, Action<long, string, string> done)
        {
            Init();
            Dictionary<string, string> headers = null;
            if (!string.IsNullOrEmpty(bearerToken))
                headers = new Dictionary<string, string> { ["Authorization"] = "Bearer " + bearerToken };

            var task = PublishSdk.Http.PostPathAsync(path, json ?? "{}", headers, Math.Max(3, timeoutSec) * 1000);
            while (!task.IsCompleted) yield return null;

            if (task.IsFaulted || task.Result == null)
            {
                string err = task.Exception?.GetBaseException()?.Message ?? "http_faulted";
                done?.Invoke(0, null, err);
                yield break;
            }
            done?.Invoke(task.Result.StatusCode, task.Result.RawText, task.Result.Error);
        }

        static void AnnounceReady()
        {
            if (string.IsNullOrEmpty(UserId)) return;
            LoginFailed = false;
            if (_announced) return;
            _announced = true;
            PublishSdk.Manage.OnAccountResolved(UserId);
            AccountReady?.Invoke();
        }

        public static void InitShareMenu()
        {
            if (_shareInited) return;
            _shareInited = true;
#if SANGUO_WX_RUNTIME
            try
            {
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
                    PublishSdk.Analytics.Track("share_timeline", null);
                    resolve?.Invoke(new OnShareTimelineListenerResult
                    {
                        title = CloudConfig.ShareTitle,
                        imageUrl = CloudConfig.ShareImageUrl,
                        query = "from=share_timeline"
                    });
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CloudBackend] InitShareMenu failed: " + ex.Message);
            }
#endif
        }

        public static void CopyToClipboard(string text)
        {
            WxClipboard.Copy(text);
        }

        public static bool HookHide(Action onHide)
        {
#if SANGUO_WX_RUNTIME
            if (onHide == null) return false;
            WX.OnHide(_ => onHide());
            return true;
#else
            return false;
#endif
        }

        public static bool HookShow(Action onShow)
        {
#if SANGUO_WX_RUNTIME
            if (onShow == null) return false;
            WX.OnShow(_ => onShow());
            return true;
#else
            return false;
#endif
        }

        static PublishDeviceInfo BuildDeviceInfo()
        {
            var dev = PublishDeviceInfo.CollectDefault();
#if SANGUO_WX_RUNTIME
            try
            {
                var info = WX.GetDeviceInfo();
                if (info != null)
                {
                    if (!string.IsNullOrEmpty(info.brand)) dev.Brand = info.brand.Trim();
                    if (!string.IsNullOrEmpty(info.model)) dev.Model = info.model.Trim();
                    if (!string.IsNullOrEmpty(info.system)) dev.System = info.system.Trim();
                }
            }
            catch (Exception) { }
#endif
            return dev;
        }

        public static string DetectAnalyticsPlatform()
        {
#if SANGUO_WX_RUNTIME
            return "wechat";
#elif MINIGAME_SUBPLATFORM_DOUYIN
            return "douyin";
#else
            return "h5";
#endif
        }
    }
}
