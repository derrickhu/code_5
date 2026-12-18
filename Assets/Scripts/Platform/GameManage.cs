#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define SANGUO_WX_RUNTIME
#endif
using System;
using Gp.PublishSdk;
using UnityEngine;
#if SANGUO_WX_RUNTIME
using WeChatWASM;
#endif

namespace SanGuo.Platform
{
    /// <summary>
    /// 《三国占城令》双轨 GM 门控薄封装（委托 com.gp.publish-sdk PublishSdk.Manage）：
    /// - 仅认本地开发环境 (IsDevEnv) 或经分后台远程白名单 (RemoteEnabled)，默认 fail-closed；
    /// - 广告开发跳过严格仅看 IsDevEnv，与真机 GM 授权物理隔离。
    /// </summary>
    public static class Gm
    {
        public static bool Force;
        static bool? _wxDevtools;

        public static event Action Changed
        {
            add => PublishSdk.Manage.GmChanged += value;
            remove => PublishSdk.Manage.GmChanged -= value;
        }

        public static bool IsDevEnv
        {
            get
            {
                if (Force || Application.isEditor) return true;
#if SANGUO_WX_RUNTIME
                if (_wxDevtools.HasValue) return _wxDevtools.Value;
                try
                {
                    var info = WX.GetSystemInfoSync();
                    _wxDevtools = info != null && string.Equals(info.platform, "devtools", StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception) { _wxDevtools = false; }
                return _wxDevtools.Value;
#else
                return false;
#endif
            }
        }

        public static bool RemoteEnabled => PublishSdk.Manage.RemoteGmEnabled;
        public static string RemoteScope => PublishSdk.Manage.RemoteScope;
        public static string RemoteMatchedBy => PublishSdk.Manage.RemoteMatchedBy;
        public static string RemoteRole => PublishSdk.Manage.RemoteRole;
        public static string RemoteLabel => PublishSdk.Manage.RemoteLabel;
        public static bool Allowed => PublishSdk.Manage.GmAllowed || IsDevEnv;
        public static bool LastSyncOk => PublishSdk.Manage.LastSyncOk;
        public static string SourceSummary => PublishSdk.Manage.GmSourceSummary;
        public static bool HasPermission(string perm) => IsDevEnv || PublishSdk.Manage.HasPermission(perm);
    }

    /// <summary>
    /// 《三国占城令》旁路通用游戏管理薄封装（配置同步、版本门控、5 连点 6 位认领码均由 PublishSdk.Manage 驱动）。
    /// </summary>
    public static class GameManage
    {
        static bool _hooked;

        public static string UserId => PublishSdk.Manage.UserId;
        public static string OpenId => PublishSdk.Manage.OpenId;
        public static string UnionId => PublishSdk.Manage.UnionId;
        public static string PlayerCode => PublishSdk.Manage.PlayerCode;
        public static bool UnionReady => PublishSdk.Manage.UnionReady;
        public static ReleaseControlInfo ReleaseControl => PublishSdk.Manage.ReleaseControl;

        public static event Action IdentityChanged
        {
            add => PublishSdk.Manage.IdentityChanged += value;
            remove => PublishSdk.Manage.IdentityChanged -= value;
        }

        public static event Action<ReleaseControlInfo> ReleaseControlChanged
        {
            add => PublishSdk.Manage.ReleaseControlChanged += value;
            remove => PublishSdk.Manage.ReleaseControlChanged -= value;
        }

        public static VersionGateResult EvaluateVersionGate(string currentVersion = null) =>
            PublishSdk.Manage.EvaluateVersionGate(currentVersion);

        public static void Init()
        {
            CloudBackend.Init();
            if (_hooked) return;
            _hooked = true;
            CloudBackend.HookShow(() =>
            {
                PlatformService.OnAppShow();
                PublishSdk.Manage.OnForeground();
            });
        }

        public static void Refresh(bool force, Action<bool> done = null)
        {
            Init();
            RunRefreshAsync(force, done);
        }

        static async void RunRefreshAsync(bool force, Action<bool> done)
        {
            try
            {
                bool ok = await PublishSdk.Manage.RefreshAsync(force);
                done?.Invoke(ok);
            }
            catch (Exception)
            {
                done?.Invoke(false);
            }
        }

        public static void RequestClaimCode(Action<ClaimCodeResult> done)
        {
            Init();
            RunClaimCodeAsync(done);
        }

        static async void RunClaimCodeAsync(Action<ClaimCodeResult> done)
        {
            try
            {
                var res = await PublishSdk.Manage.RequestClaimCodeAsync();
                done?.Invoke(res);
            }
            catch (Exception ex)
            {
                done?.Invoke(new ClaimCodeResult { Ok = false, Error = ex.Message });
            }
        }
    }
}
