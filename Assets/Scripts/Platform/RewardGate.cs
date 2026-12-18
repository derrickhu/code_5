#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define SANGUO_WX_AD
#endif
using System;
using System.Collections.Generic;
using Gp.PublishSdk;
using SanGuo.Sim;
using UnityEngine;
#if SANGUO_WX_AD
using WeChatWASM;
#endif

namespace SanGuo.Platform
{
    /// <summary>
    /// 《三国占城令》全 IAA 激励视频广告位与统一权益网关：
    /// 1. 微信多广告位铁律：按 adUnitId 缓存实例且必传 multiton = true（首建先 Load 再 Show 防双倍请求浪费）；
    /// 2. IsAdShowing 全局互斥锁防重入 + 播放期间自动静音并在关闭恢复 + 严格校验 res.isEnded == true 才发奖；
    /// 3. 审核通过拿到正式广告位 ID 后可直接经 LiveOps 远程热下发或填入下方常量，零重构上线；
    /// 4. 审核前/本地开发态受控走预留直通并完整上报经分广告漏斗；预留 HasAdFreePass 版号混变扩展口。
    /// </summary>
    public static class RewardGate
    {
        public const string DefaultRewardedUnitId = "";
        public const string UnitStratagem = "";
        public const string UnitChest = "";
        public const string UnitWoodDouble = "";
        public const string UnitRevenge = "";
        public const string UnitSpeedPrivilege = "";
        public const string UnitOfflineDouble = "";
        public const string UnitShopRefresh = "";

        public static bool HasAdFreePass { get; set; }
        public static bool IsAdShowing { get; private set; }

#if SANGUO_WX_AD
        static readonly Dictionary<string, WXRewardedVideoAd> _adPool = new Dictionary<string, WXRewardedVideoAd>();
        static Action _pendingGrant;
        static Action _pendingCancel;
        static string _pendingScene;
        static string _pendingUnit;
#endif

        public static string ResolveAdUnitId(string placement)
        {
            string remote = LiveOpsEvaluator.ResolveAdUnitId(LiveOpsClient.Current, placement);
            if (!string.IsNullOrEmpty(remote)) return remote;

            string id = "";
            if (placement == "stratagem_take_all" || placement == "stratagem_reroll") id = UnitStratagem;
            else if (placement == "chest_speedup" || placement == "chest_double") id = UnitChest;
            else if (placement == "victory_double_wood" || placement == "victory_double_pack") id = UnitWoodDouble;
            else if (placement == "defeat_revenge") id = UnitRevenge;
            else if (placement == "battle_speed_daily") id = UnitSpeedPrivilege;
            else if (placement == "offline_territory_2x") id = UnitOfflineDouble;
            else if (placement == "shop_refresh" || placement == "arena_ticket_refill") id = UnitShopRefresh;
            return !string.IsNullOrEmpty(id) ? id : DefaultRewardedUnitId;
        }

        public static void RequestReward(string placement, Action onGranted, Action onCancelled = null)
        {
            var liveAds = LiveOpsClient.Current != null ? LiveOpsClient.Current.ads : null;
            if (liveAds != null && !liveAds.enabled)
            {
                TrackAd("ad_error", placement, "disabled", false, "liveops_killswitch");
                onCancelled?.Invoke();
                return;
            }
            if (IsAdShowing)
            {
                onCancelled?.Invoke();
                return;
            }
            if (HasAdFreePass)
            {
                TrackAd("ad_reward_granted", placement, "ad_free_pass", true, null);
                onGranted?.Invoke();
                return;
            }

            string unitId = ResolveAdUnitId(placement);
            TrackAd("ad_request", placement, string.IsNullOrEmpty(unitId) ? "reward_reserved" : unitId, false, null);

#if SANGUO_WX_AD
            if (!string.IsNullOrEmpty(unitId))
            {
                ShowWechatRewarded(placement, unitId, onGranted, onCancelled);
                return;
            }
            bool preFilingAllow = liveAds == null || liveAds.allowPreFilingFreeClaim;
            if (!Gm.IsDevEnv && !preFilingAllow)
            {
                TrackAd("ad_error", placement, "reward_reserved", false, "ad_unit_not_configured");
                onCancelled?.Invoke();
                return;
            }
#endif
            string mode = Gm.IsDevEnv ? "dev_mock" : "pre_filing_reserved";
            TrackAd("ad_show", placement, mode, false, null);
            TrackAd("ad_close", placement, mode, true, null);
            TrackAd("ad_reward_granted", placement, mode, true, null);
            onGranted?.Invoke();
        }

#if SANGUO_WX_AD
        static void ShowWechatRewarded(string placement, string unitId, Action onGranted, Action onCancelled)
        {
            IsAdShowing = true;
            _pendingScene = placement;
            _pendingUnit = unitId;
            _pendingGrant = onGranted;
            _pendingCancel = onCancelled;
            AudioListener.pause = true;
            PlatformService.NotifyAudioPause();

            bool createdNow = false;
            if (!_adPool.TryGetValue(unitId, out var ad) || ad == null)
            {
                createdNow = true;
                ad = WX.CreateRewardedVideoAd(new WXCreateRewardedVideoAdParam
                {
                    adUnitId = unitId,
                    multiton = true
                });
                ad.OnClose(res =>
                {
                    AudioListener.pause = false;
                    PlatformService.NotifyAudioResume();
                    IsAdShowing = false;
                    bool ended = res != null && res.isEnded;
                    TrackAd("ad_close", _pendingScene, _pendingUnit, ended, null);
                    var grant = _pendingGrant;
                    var cancel = _pendingCancel;
                    _pendingGrant = null;
                    _pendingCancel = null;
                    if (ended)
                    {
                        TrackAd("ad_reward_granted", _pendingScene, _pendingUnit, true, null);
                        grant?.Invoke();
                    }
                    else
                    {
                        cancel?.Invoke();
                    }
                });
                ad.OnError(err =>
                {
                    AudioListener.pause = false;
                    PlatformService.NotifyAudioResume();
                    IsAdShowing = false;
                    TrackAd("ad_error", _pendingScene, _pendingUnit, false, err != null ? err.errMsg : "ad_error");
                    var cancel = _pendingCancel;
                    _pendingGrant = null;
                    _pendingCancel = null;
                    cancel?.Invoke();
                });
                _adPool[unitId] = ad;
            }

            if (createdNow)
            {
                ad.Load(
                    _ => ad.Show(__ => TrackAd("ad_show", placement, unitId, false, null), err => FailShow(placement, unitId, err != null ? err.errMsg : "show_failed")),
                    err => FailShow(placement, unitId, err != null ? err.errMsg : "load_failed"));
                return;
            }

            ad.Show(
                _ => TrackAd("ad_show", placement, unitId, false, null),
                _ => ad.Load(
                    __ => ad.Show(___ => TrackAd("ad_show", placement, unitId, false, null), err => FailShow(placement, unitId, err != null ? err.errMsg : "show_fail")),
                    err => FailShow(placement, unitId, err != null ? err.errMsg : "load_fail")));
        }

        static void FailShow(string placement, string unitId, string errMsg)
        {
            AudioListener.pause = false;
            PlatformService.NotifyAudioResume();
            IsAdShowing = false;
            TrackAd("ad_error", placement, unitId, false, errMsg);
            var cancel = _pendingCancel;
            _pendingGrant = null;
            _pendingCancel = null;
            cancel?.Invoke();
        }
#endif

        static void TrackAd(string ev, string placement, string unitId, bool isEnded, string errMsg)
        {
            if (SaveManager.Volatile) return;
            string scene = placement ?? "default";
            string unit = unitId ?? "";
            switch (ev)
            {
                case "ad_request":
                    PublishSdk.Analytics.TrackAdRequest(scene, "rewarded", unit, null);
                    break;
                case "ad_show":
                    PublishSdk.Analytics.TrackAdShow(scene, "rewarded", unit, null);
                    break;
                case "ad_close":
                    PublishSdk.Analytics.TrackAdClose(scene, isEnded, "rewarded", unit, null);
                    break;
                case "ad_error":
                    PublishSdk.Analytics.TrackAdError(scene, -1, errMsg ?? "ad_error", "rewarded", unit, null);
                    break;
                default:
                {
                    var props = new Dictionary<string, object>
                    {
                        { "placement", scene },
                        { "ad_unit_id", unit },
                        { "is_ended", isEnded }
                    };
                    if (!string.IsNullOrEmpty(errMsg)) props["error"] = errMsg;
                    PublishSdk.Analytics.Track(ev, props);
                    break;
                }
            }
        }
    }
}
