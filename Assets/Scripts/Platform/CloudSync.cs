using System;
using System.Collections;
using Gp.PublishSdk;
using UnityEngine;

namespace SanGuo.Platform
{
    /// <summary>
    /// 《三国占城令》CloudBase 双向云存档同步引擎（对接 sanguozc-api + publish-auth JWT）：
    /// 1. 启动序：PublishAuthClient 登录 -> Analytics.SetUserId -> PullOnStartup（超时 6.5s 降级 cacheOnly 禁上行）；
    /// 2. 空云档保留本地标脏上行，绝不覆盖已有进度；
    /// 3. 乐观并发冲突（409 STALE_UPDATE）无破坏择优合并；跨端清档（409 WIPED_BY_OTHER_CLIENT / wipeEpoch）原子服从防复活；
    /// 4. 2.0s 本地防抖 + 指数退避 + WX.OnHide / OnApplicationPause 立刻落盘冲刷。
    /// </summary>
    public sealed class CloudSync : MonoBehaviour
    {
        enum Authority { Unknown, Confirmed, CacheOnly }

        [Serializable]
        sealed class SyncMeta
        {
            public long updatedAt;
            public long baseRemote;
            public int wipeEpoch;
            public bool dirty;
            public bool forceOverwrite;
        }

        public static event Action Imported;
        public static event Action WipedRemotely;
        public static event Action StateChanged;
        public static bool IsWiping => _it != null && _it._wiping;
        public static bool IsFrozenForReload => _it != null && _it._cloudReloading;
        public static bool IsReady => _it != null && _it._ready;
        public static bool LastStartupImported => _it != null && _it._startupImported;
        public static bool LastStartupWiped => _it != null && _it._startupWiped;

        static CloudSync _it;
        static bool _armed;

        Authority _auth = Authority.Unknown;
        SyncMeta _m;
        bool _booted;
        bool _initDone;
        bool _ready;
        bool _startupImported;
        bool _startupWiped;
        bool _syncing;
        bool _wiping;
        bool _cloudReloading;
        bool _pending;
        bool _pendingForceOverwrite;
        bool _disabled;
        bool _hideHooked;
        int _fail;
        float _pushAt = -1f;
        float _retryAt = -1f;

        public static string StatusSummary
        {
            get
            {
                if (!_armed || _it == null) return "本地模式";
                if (_it._syncing) return "云端同步中...";
                if (_it._auth == Authority.CacheOnly) return "离线缓存（保护云档）";
                if (_it._auth == Authority.Confirmed) return _it._m.dirty ? "待上行同步" : "云端已同步";
                return "连接中...";
            }
        }

        static CloudSync It
        {
            get
            {
                if (_it != null) return _it;
                var go = new GameObject("SanGuoCloudSync");
                DontDestroyOnLoad(go);
                _it = go.AddComponent<CloudSync>();
                _it.LoadMeta();
                return _it;
            }
        }

        public static void Startup(Action ready)
        {
            if (SaveManager.Volatile || !SaveManager.Enabled)
            {
                ready?.Invoke();
                return;
            }
            _armed = true;
            It.StartCoroutine(It.RunStartup(ready));
        }

        /// <summary>四层防回档铁律 #1：重进/切换账号重载前冻结全部本地写盘与云上行，防止安卓微信 onHide 反写内存旧空档。</summary>
        public static void FreezeWritesForReload()
        {
            if (_it == null) return;
            _it._cloudReloading = true;
            _it._pushAt = -1f;
            _it._pending = false;
        }

        public static void Touch()
        {
            if (!_armed || SaveManager.Volatile || !SaveManager.Enabled) return;
            var s = It;
            if (s._wiping || s._cloudReloading) return;
            s._m.updatedAt = Math.Max(CloudBackend.NowMs(), s._m.updatedAt + 1);
            s._m.dirty = true;
            s.WriteMeta();
            s.Schedule("dirty");
            StateChanged?.Invoke();
        }

        public static void FlushNow(string reason)
        {
            if (!_armed || SaveManager.Volatile) return;
            var s = It;
            if (s._wiping || s._cloudReloading || !s._ready || s._auth == Authority.CacheOnly) return;
            s._pushAt = -1f;
            s.StartCoroutine(s.Push(reason, true));
        }

        /// <summary>标配 GM 本地双槽 + 远程云端物理全量清档（带 wipeEpoch 防跨端旧档复活）。</summary>
        public static void WipeRemoteAndLocal(string freshSaveJson, Action<bool, string> done)
        {
            SaveManager.Clear();
            int prevEpoch = _it != null && _it._m != null ? _it._m.wipeEpoch : 0;
            PlayerPrefs.DeleteKey(CloudConfig.SyncMetaKey);
            PlayerPrefs.Save();

            if (!_armed || SaveManager.Volatile)
            {
                done?.Invoke(true, "本地双槽存档已清空（当前为本地/沙盒模式）");
                return;
            }

            var s = It;
            s._wiping = true;
            s._pushAt = -1f;
            s._pending = false;
            s._retryAt = -1f;
            s._fail = 0;
            s._disabled = false;
            s._m = new SyncMeta
            {
                updatedAt = CloudBackend.NowMs(),
                baseRemote = 0L,
                wipeEpoch = prevEpoch,
                dirty = false,
                forceOverwrite = true
            };
            s._pendingForceOverwrite = true;
            s.WriteMeta();
            PlayerPrefs.Save();
            StateChanged?.Invoke();
            s.StartCoroutine(s.WipeRemoteRoutine(freshSaveJson, prevEpoch, done));
        }

        IEnumerator WipeRemoteRoutine(string freshSaveJson, int prevEpoch, Action<bool, string> done)
        {
            while (_syncing) yield return null;

            if (!_ready)
            {
                string loginErr = null;
                yield return CloudBackend.EnsureToken(e => loginErr = e);
                _ready = loginErr == null && !string.IsNullOrEmpty(CloudBackend.UserId);
            }

            bool remoteOk = false;
            string remoteErr = null;
            int newEpoch = prevEpoch + 1;
            long remoteNow = CloudBackend.NowMs();
            if (_ready)
            {
                long status = 0;
                CloudReply reply = null;
                var wipeBody = new WipeBody
                {
                    reason = "gm_wipe",
                    freshSave = freshSaveJson ?? "",
                    schemaVersion = CloudConfig.SchemaVersion,
                    clientFingerprint = Fingerprint()
                };
                yield return CloudBackend.CallSaveApi(CloudConfig.WipePath, JsonUtility.ToJson(wipeBody), (st, r, e) =>
                {
                    status = st;
                    reply = r;
                    remoteErr = e;
                });

                if (remoteErr == null && reply != null && reply.ok)
                {
                    remoteOk = true;
                    if (reply.data != null)
                    {
                        if (reply.data.wipeEpoch > 0) newEpoch = reply.data.wipeEpoch;
                        if (reply.data.updatedAt > 0L) remoteNow = reply.data.updatedAt;
                    }
                }
                else if (status == 404 && !string.IsNullOrEmpty(freshSaveJson))
                {
                    var body = new PushBody
                    {
                        schemaVersion = CloudConfig.SchemaVersion,
                        updatedAt = CloudBackend.NowMs() + 5000L,
                        baseRemoteUpdatedAt = 0L,
                        wipeEpoch = newEpoch,
                        forceOverwrite = true,
                        clientFingerprint = Fingerprint(),
                        payload = new CloudPayload { save = freshSaveJson }
                    };
                    yield return CloudBackend.CallSaveApi(CloudConfig.PushPath, JsonUtility.ToJson(body), (st2, r2, e2) =>
                    {
                        remoteErr = e2;
                        if (e2 == null && r2 != null && r2.ok)
                        {
                            remoteOk = true;
                            if (r2.data != null && r2.data.updatedAt > 0L) remoteNow = r2.data.updatedAt;
                            if (r2.data != null && r2.data.wipeEpoch > 0) newEpoch = r2.data.wipeEpoch;
                        }
                    });
                }
            }
            else
            {
                remoteErr = "账号未登录云端";
            }

            _m = new SyncMeta
            {
                updatedAt = remoteNow,
                baseRemote = remoteOk ? remoteNow : 0L,
                wipeEpoch = newEpoch,
                dirty = !remoteOk,
                forceOverwrite = !remoteOk
            };
            _pendingForceOverwrite = !remoteOk;
            WriteMeta();
            PlayerPrefs.Save();

            if (remoteOk) Confirm();
            _wiping = false;
            StateChanged?.Invoke();

            string msg = remoteOk
                ? $"本地双槽 + 远程云端存档已彻底清空（代际 #{newEpoch}）！"
                : $"本地存档已清空，云端清理失败（{remoteErr ?? "网络异常"}），已标记联网强制覆写！";
            Debug.Log($"[CloudSync] WipeRemoteAndLocal ok={remoteOk} epoch={newEpoch} msg={msg}");
            done?.Invoke(remoteOk, msg);
        }

        IEnumerator RunStartup(Action ready)
        {
            HookHide();
            GameManage.Init();

            bool done = false;
            StartCoroutine(Initialize(() => done = true));
            float until = Time.realtimeSinceStartup + CloudConfig.StartupTimeout;
            while (!done && Time.realtimeSinceStartup < until) yield return null;
            if (!done) EnterCacheOnly("startup-timeout");

            PlatformService.BindAnalyticsUser(_ready ? CloudBackend.UserId : "");
            PlatformService.BootMilestone("cloud_sync_ready");
            _booted = true;
            StateChanged?.Invoke();
            if (_startupWiped) WipedRemotely?.Invoke();
            else if (_startupImported) Imported?.Invoke();
            ready?.Invoke();
        }

        IEnumerator Initialize(Action done)
        {
            string err = null;
            yield return CloudBackend.EnsureToken(e => err = e);
            _ready = err == null && !string.IsNullOrEmpty(CloudBackend.UserId);
            if (!_ready)
            {
                Debug.LogWarning("[CloudSync] login failed, keep local save: " + err);
                EnterCacheOnly("login-failed");
            }
            else
            {
                PlatformService.BindAnalyticsUser(CloudBackend.UserId);
                GameManage.Refresh(false, null);
                yield return PullOnStartup();
            }

            _initDone = true;
            done();
            if (_pending && _ready)
            {
                _pending = false;
                Schedule("pending-after-init");
            }
        }

        IEnumerator PullOnStartup()
        {
            CloudReply reply = null;
            string err = null;
            yield return CloudBackend.CallSaveApi(CloudConfig.PullPath, "{}", (s, r, e) => { reply = r; err = e; });
            if (err != null)
            {
                Debug.LogWarning("[CloudSync] startup pull failed, keep local save: " + err);
                EnterCacheOnly("startup-pull-failed");
                yield break;
            }

            CloudSaveData d = reply != null ? reply.data : null;
            bool hasLocal = SaveManager.HasLocal;
            string raw = d != null && d.payload != null ? d.payload.save : null;
            long remoteAt = d != null ? d.updatedAt : 0L;
            int remoteEpoch = d != null ? d.wipeEpoch : 0;

            if (_m.forceOverwrite && hasLocal)
            {
                _pendingForceOverwrite = true;
                _m.wipeEpoch = Math.Max(_m.wipeEpoch, remoteEpoch + 1);
                Confirm();
                Schedule("startup-pending-wipe-overwrite");
                yield break;
            }

            if (d != null && remoteEpoch > _m.wipeEpoch)
            {
                ApplyRemoteWipeEpoch(remoteEpoch, remoteAt, d.wiped ? null : raw, "startup-remote-wipe");
                yield break;
            }

            if (d == null || !d.exists || string.IsNullOrEmpty(raw))
            {
                Confirm();
                if (!hasLocal) yield break;
                if (!_m.dirty) Touch();
                else Schedule("startup-no-remote");
                yield break;
            }

            if (!hasLocal || remoteAt > _m.updatedAt)
            {
                Import(remoteAt, raw, "startup", remoteEpoch);
                yield break;
            }

            Confirm();
            if (_m.updatedAt > remoteAt && !_m.dirty) Touch();
            else if (_m.dirty) Schedule("startup-local-newer");
        }

        void Schedule(string reason)
        {
            if (_auth == Authority.CacheOnly || !_initDone)
            {
                _pending = true;
                return;
            }
            if (!_ready || _disabled) return;
            float delay = _fail > 0
                ? Mathf.Min(CloudConfig.BaseBackoffSec * Mathf.Pow(2f, _fail - 1), CloudConfig.MaxBackoffSec)
                : CloudConfig.DebounceSec;
            _pushAt = Time.realtimeSinceStartup + delay;
        }

        void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (_pushAt > 0f && now >= _pushAt)
            {
                _pushAt = -1f;
                StartCoroutine(Push("debounce", false));
            }
            if (_disabled && _retryAt > 0f && now >= _retryAt)
            {
                _retryAt = now + CloudConfig.RetryIntervalSec;
                if (!_syncing && _m.dirty) StartCoroutine(Push("retry-interval", true));
            }
        }

        IEnumerator Push(string reason, bool force)
        {
            if (_wiping || _cloudReloading) yield break;
            if (!_ready || (!force && _disabled)) yield break;
            if (_auth == Authority.CacheOnly || _syncing)
            {
                _pending = true;
                yield break;
            }
            if (!_m.dirty) yield break;
            string raw = SaveManager.RawJson;
            if (string.IsNullOrEmpty(raw)) yield break;

            _syncing = true;
            StateChanged?.Invoke();
            long sent = _m.updatedAt;
            int sentEpoch = _m.wipeEpoch;
            var body = new PushBody
            {
                schemaVersion = CloudConfig.SchemaVersion,
                updatedAt = sent,
                baseRemoteUpdatedAt = _m.baseRemote,
                wipeEpoch = sentEpoch,
                forceOverwrite = _pendingForceOverwrite || _m.forceOverwrite,
                clientFingerprint = Fingerprint(),
                payload = new CloudPayload { save = raw }
            };

            CloudReply reply = null;
            string err = null;
            yield return CloudBackend.CallSaveApi(CloudConfig.PushPath, JsonUtility.ToJson(body), (s, r, e) => { reply = r; err = e; });

            if (_wiping)
            {
                _syncing = false;
                StateChanged?.Invoke();
                yield break;
            }

            if (err == null)
            {
                _pendingForceOverwrite = false;
                _m.forceOverwrite = false;
                if (reply != null && reply.data != null && reply.data.wipeEpoch > _m.wipeEpoch)
                    _m.wipeEpoch = reply.data.wipeEpoch;
                _m.baseRemote = reply != null && reply.data != null && reply.data.updatedAt > 0L ? reply.data.updatedAt : sent;
                if (_m.updatedAt == sent) _m.dirty = false;
                WriteMeta();
                PlayerPrefs.Save();
                Confirm();
                _fail = 0;
                _disabled = false;
                _retryAt = -1f;
            }
            else if (reply != null && reply.code == "WIPED_BY_OTHER_CLIENT")
            {
                int srvEpoch = reply.data != null ? Math.Max(reply.data.wipeEpoch, reply.data.remote != null ? reply.data.remote.wipeEpoch : 0) : sentEpoch + 1;
                long srvAt = reply.data != null && reply.data.remote != null ? reply.data.remote.updatedAt : CloudBackend.NowMs();
                string srvRaw = reply.data != null && reply.data.remote != null && !reply.data.remote.wiped && reply.data.remote.payload != null
                    ? reply.data.remote.payload.save
                    : null;
                _fail = 0;
                _disabled = false;
                ApplyRemoteWipeEpoch(srvEpoch, srvAt, srvRaw, "push-wiped-by-other");
            }
            else if (reply != null && reply.code == "STALE_UPDATE" && reply.data != null && reply.data.remote != null)
            {
                var remote = reply.data.remote;
                string meta = remote.payload != null ? remote.payload.save : null;
                _fail = 0;
                _disabled = false;
                if (!_pendingForceOverwrite && !_m.forceOverwrite)
                {
                    if (remote.wipeEpoch > _m.wipeEpoch)
                        ApplyRemoteWipeEpoch(remote.wipeEpoch, remote.updatedAt, remote.wiped ? null : meta, "stale-remote-wipe");
                    else if (!string.IsNullOrEmpty(meta))
                        Import(remote.updatedAt > 0L ? remote.updatedAt : CloudBackend.NowMs(), meta, "stale-update", remote.wipeEpoch);
                }
            }
            else
            {
                _fail++;
                if (_fail >= CloudConfig.MaxFail)
                {
                    _disabled = true;
                    _retryAt = Time.realtimeSinceStartup + CloudConfig.RetryIntervalSec;
                }
                else if (_m.dirty) Schedule("retry-after-fail");
            }

            _syncing = false;
            StateChanged?.Invoke();
            if (_pending && !_disabled)
            {
                _pending = false;
                Schedule("pending-resume");
            }
        }

        void ApplyRemoteWipeEpoch(int newEpoch, long remoteAt, string authoritativeRaw, string reason)
        {
            _pushAt = -1f;
            _pending = false;
            _pendingForceOverwrite = false;
            bool applied = !string.IsNullOrEmpty(authoritativeRaw) && SaveManager.ReplaceWithCloudAuthoritative(authoritativeRaw);
            if (!applied) SaveManager.Clear();
            long ts = remoteAt > 0L ? remoteAt : CloudBackend.NowMs();
            _m = new SyncMeta
            {
                updatedAt = ts,
                baseRemote = applied ? ts : 0L,
                wipeEpoch = newEpoch,
                dirty = false,
                forceOverwrite = false
            };
            WriteMeta();
            PlayerPrefs.Save();
            Confirm();
            if (!_booted) _startupWiped = true;
            else WipedRemotely?.Invoke();
        }

        void Import(long remoteAt, string raw, string reason, int remoteEpoch = 0)
        {
            if (!SaveManager.ApplyCloud(raw, out bool changedFromLocal))
            {
                Confirm();
                return;
            }
            _m.updatedAt = Math.Max(remoteAt, _m.updatedAt);
            _m.baseRemote = remoteAt;
            if (remoteEpoch > _m.wipeEpoch) _m.wipeEpoch = remoteEpoch;
            bool isMidGameMerge = _booted && reason == "stale-update";
            _m.dirty = isMidGameMerge && !changedFromLocal;
            _m.forceOverwrite = false;
            WriteMeta();
            PlayerPrefs.Save();
            Confirm();
            if (!_booted)
            {
                if (changedFromLocal) _startupImported = true;
            }
            else if (changedFromLocal || !isMidGameMerge)
            {
                Imported?.Invoke();
            }
            if (_m.dirty) Schedule("repush-after-merge");
        }

        void Confirm()
        {
            _auth = Authority.Confirmed;
            StateChanged?.Invoke();
        }

        void EnterCacheOnly(string reason)
        {
            if (_auth == Authority.CacheOnly) return;
            _auth = Authority.CacheOnly;
            StateChanged?.Invoke();
        }

        void HookHide()
        {
            if (_hideHooked) return;
            _hideHooked = CloudBackend.HookHide(() =>
            {
                PlatformService.OnAppHide("wx_hide");
                FlushNow("hide");
            });
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && !_hideHooked)
            {
                PlatformService.OnAppHide("app_pause");
                FlushNow("pause");
            }
        }

        void LoadMeta()
        {
            string raw = PlayerPrefs.GetString(CloudConfig.SyncMetaKey, "");
            _m = null;
            if (!string.IsNullOrEmpty(raw))
            {
                try { _m = JsonUtility.FromJson<SyncMeta>(raw); }
                catch (Exception) { _m = null; }
            }
            if (_m == null) _m = new SyncMeta();
        }

        void WriteMeta() => PlayerPrefs.SetString(CloudConfig.SyncMetaKey, JsonUtility.ToJson(_m));

        static string Fingerprint()
        {
            string s = SystemInfo.deviceModel + "|" + SystemInfo.operatingSystem;
            return s.Length > 160 ? s.Substring(0, 160) : s;
        }
    }
}
