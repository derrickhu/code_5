using Gp.PublishSdk;

namespace SanGuo.Platform
{
    /// <summary>
    /// 《三国占城令》（code_5 / gameKey = sanguozc）云端与发行标识配置。
    /// 复用 code_5 独立微信小游戏 AppID (wxea7d98de649f5f58) 与工作室唯一底座 com.gp.publish-sdk。
    /// </summary>
    public static class CloudConfig
    {
        public const string GameKey = "sanguozc";
        public const string GameName = "三国占城令";
        public const string WechatAppId = "wxea7d98de649f5f58";
        public const string CopyrightHolder = "深圳幸运呱科技有限公司";
        public const string ShareTitle = "三国占城令：青瓷微缩沙盘 3 分钟合营占城！";
        public const string ShareImageUrl = "images/share_card.jpg";

        public static string BaseUrl => PublishSdkConfig.DefaultCloudBaseOrigin;
        public static string AltUrl => PublishSdkConfig.FallbackCloudBaseOrigin;
        public const string AssetCdn = "https://726f-rosa-env-d7grf78r5dbd37323-1414200063.tcb.qcloud.la/" + GameKey;

        public const string SavePrefix = "/" + GameKey + "-api";
        public const string ManageIdentityKey = GameKey + "_manage_identity_v1";
        public const string SaveSlotKey = GameKey + "_progress_v1";
    }
}
