using Gp.PublishSdk;

namespace SanGuo.Platform
{
    /// <summary>
    /// 《三国占城令》（code_5 / gameKey = sanguozc）云端与发行标识配置。
    /// 使用《三国占城令》独立正式微信小游戏 AppID (wxd2971652f7d2f1ea) 与工作室唯一底座 com.gp.publish-sdk。
    /// </summary>
    public static class CloudConfig
    {
        public const string GameKey = "sanguozc";
        public const string GameName = "三国占城令";
        public const string WechatAppId = "wxd2971652f7d2f1ea";
        public const string CopyrightHolder = "深圳幸运呱科技有限公司";
        public const string ShareTitle = "三国占城令：3分钟开六边形盲盒合营占城！";
        public const string ShareImageUrl = "images/share_card.jpg";
        public const int SchemaVersion = 4;

        public static string BaseUrl => PublishSdkConfig.DefaultCloudBaseOrigin;
        public static string AltUrl => PublishSdkConfig.FallbackCloudBaseOrigin;
        public const string AssetCdn = "https://726f-rosa-env-d7grf78r5dbd37323-1414200063.tcb.qcloud.la/" + GameKey;

        public const string SavePrefix = "/" + GameKey + "-api";
        public const string PullPath = SavePrefix + "/save/pull";
        public const string PushPath = SavePrefix + "/save/push";
        public const string WipePath = SavePrefix + "/save/wipe";
        public const string LiveOpsConfigPath = SavePrefix + "/liveops/config";

        public const string ManageIdentityKey = GameKey + "_manage_identity_v1";
        public const string SaveSlotKey = GameKey + "_progress_v1";
        public const string SyncMetaKey = GameKey + "_sync_meta_v2";

        public const int RequestTimeoutSec = 8;
        public const float StartupTimeout = 6.5f;
        public const float DebounceSec = 2.0f;
        public const float BaseBackoffSec = 3.0f;
        public const float MaxBackoffSec = 30.0f;
        public const float RetryIntervalSec = 45.0f;
        public const int MaxFail = 5;
    }
}
