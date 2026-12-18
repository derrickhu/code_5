using System;
using System.Collections;
using Gp.PublishSdk;
using SanGuo.Sim;
using UnityEngine;

namespace SanGuo.Platform
{
    /// <summary>
    /// 《三国占城令》轻量远程活服配置客户端：
    /// - 启动异步拉取 /sanguozc-api/liveops/config，本地 PlayerPrefs 缓存 + 安全内置默认值兜底，断网 0 阻塞；
    /// - 支持 1 分钟远程熔断、活动开关、数值微调及审核通过后免发包热下发正式激励视频广告位 ID。
    /// </summary>
    public static class LiveOpsClient
    {
        const string CacheKey = CloudConfig.GameKey + "_liveops_cache_v1";

        [Serializable]
        sealed class ApiEnvelope
        {
            public bool ok;
            public LiveOpsConfigPayload data;
            public string error;
        }

        static LiveOpsConfigPayload _current;
        static bool _cacheLoaded;
        static bool _fetching;
        static long _serverTimeOffsetSec;

        public static event Action<LiveOpsConfigPayload> Updated;

        public static LiveOpsConfigPayload Current
        {
            get
            {
                EnsureLoaded();
                return _current;
            }
        }

        public static bool IsLiveSynced { get; private set; }
        public static long ServerNowUtcSec => DateTimeOffset.UtcNow.ToUnixTimeSeconds() + _serverTimeOffsetSec;

        static void EnsureLoaded()
        {
            if (_cacheLoaded) return;
            _cacheLoaded = true;
            _current = LiveOpsConfigPayload.CreateSafeDefault();
            try
            {
                string raw = PlayerPrefs.GetString(CacheKey, "");
                if (!string.IsNullOrEmpty(raw))
                {
                    var cached = JsonUtility.FromJson<LiveOpsConfigPayload>(raw);
                    if (cached != null && cached.schemaVersion >= 1)
                    {
                        EnsureNonNull(cached);
                        _current = cached;
                    }
                }
            }
            catch (Exception) { }
        }

        public static void FetchAsync(MonoBehaviour host)
        {
            EnsureLoaded();
            if (host == null || _fetching || SaveManager.Volatile) return;
            host.StartCoroutine(FetchRoutine());
        }

        static IEnumerator FetchRoutine()
        {
            _fetching = true;
            long status = 0;
            string body = "";
            yield return CloudBackend.PostJson(CloudConfig.LiveOpsConfigPath, "{}", null, 6, (s, txt, _) =>
            {
                status = s;
                body = txt ?? "";
            });
            _fetching = false;

            if (status < 200 || status >= 300 || string.IsNullOrEmpty(body))
            {
                Debug.Log($"[LiveOps] Fallback to bundled/cached config ({_current.configVersion}, status={status})");
                yield break;
            }

            try
            {
                var env = JsonUtility.FromJson<ApiEnvelope>(body);
                if (env != null && env.ok && env.data != null && env.data.schemaVersion >= 1)
                {
                    EnsureNonNull(env.data);
                    _current = env.data;
                    IsLiveSynced = true;
                    if (env.data.serverUtcSec > 1_700_000_000L)
                        _serverTimeOffsetSec = env.data.serverUtcSec - DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    PlayerPrefs.SetString(CacheKey, JsonUtility.ToJson(_current));
                    PlayerPrefs.Save();
                    PublishSdk.Analytics.SetConfigVersion(_current.configVersion);
                    Debug.Log($"[LiveOps] Synced v={_current.configVersion} src={_current.source} events={_current.events.Length}");
                    Updated?.Invoke(_current);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LiveOps] Parse error: " + e.Message);
            }
        }

        static void EnsureNonNull(LiveOpsConfigPayload p)
        {
            if (p.tuning == null) p.tuning = new LiveOpsTuning();
            if (p.season == null) p.season = new LiveOpsSeasonDef();
            if (p.balanceOverrides == null) p.balanceOverrides = new LiveOpsBalanceOverrides();
            if (p.balanceOverrides.cardOverrides == null) p.balanceOverrides.cardOverrides = Array.Empty<LiveOpsCardOverride>();
            if (p.remoteGiftCodes == null) p.remoteGiftCodes = Array.Empty<LiveOpsRemoteGiftCode>();
            if (p.experiments == null) p.experiments = Array.Empty<LiveOpsExperimentDef>();
            if (p.ads == null) p.ads = new LiveOpsAdUnits { enabled = true, allowPreFilingFreeClaim = true };
            if (p.events == null) p.events = Array.Empty<LiveOpsEventDef>();
            if (p.disabledFeatures == null) p.disabledFeatures = Array.Empty<string>();
        }
    }
}
