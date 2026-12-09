using System;

namespace SanGuo.Sim
{
    [Serializable]
    public sealed class LiveOpsTuning
    {
        public float coinScale = 1f;
        public float woodScale = 1f;
        public float scrollScale = 1f;
        public int offlineMaxHours = 12;
    }

    [Serializable]
    public sealed class LiveOpsAdUnits
    {
        public bool enabled = true;
        public bool allowPreFilingFreeClaim = true;
        public string defaultRewardedUnitId = "";
        public string stratagemUnitId = "";
        public string chestUnitId = "";
        public string woodDoubleUnitId = "";
        public string revengeUnitId = "";
        public string speedPrivilegeUnitId = "";
        public string offlineDoubleUnitId = "";
        public string shopRefreshUnitId = "";
    }

    [Serializable]
    public sealed class LiveOpsEventDef
    {
        public string id = "";
        public string title = "";
        public string subtitle = "";
        public int bonusWoodPct = 0;
        public bool active = true;
    }

    [Serializable]
    public sealed class LiveOpsConfigPayload
    {
        public int schemaVersion = 1;
        public string configVersion = "sanguozc-bundled";
        public string source = "bundled_default";
        public string timezone = "Asia/Shanghai";
        public bool killSwitch = false;
        public bool iapEnabled = false;
        public bool weekendFairArenaEnabled = true;
        public long serverUtcSec = 0L;
        public string[] disabledFeatures = Array.Empty<string>();
        public LiveOpsTuning tuning = new LiveOpsTuning();
        public LiveOpsAdUnits ads = new LiveOpsAdUnits();
        public LiveOpsEventDef[] events = Array.Empty<LiveOpsEventDef>();

        public static LiveOpsConfigPayload CreateSafeDefault()
        {
            return new LiveOpsConfigPayload
            {
                schemaVersion = 1,
                configVersion = "sanguozc-bundled",
                source = "bundled_default",
                timezone = "Asia/Shanghai",
                killSwitch = false,
                iapEnabled = false,
                weekendFairArenaEnabled = true,
                disabledFeatures = Array.Empty<string>(),
                tuning = new LiveOpsTuning(),
                ads = new LiveOpsAdUnits { enabled = true, allowPreFilingFreeClaim = true },
                events = new[]
                {
                    new LiveOpsEventDef
                    {
                        id = "launch_7day_festival",
                        title = "开国七日盛典",
                        subtitle = "第五天领传奇宝物【连环美人计】· 第七天领【飞将吕布】",
                        bonusWoodPct = 15,
                        active = true
                    }
                }
            };
        }
    }

    public static class LiveOpsEvaluator
    {
        public static bool IsFeatureDisabledRemotely(LiveOpsConfigPayload cfg, string featureKey)
        {
            if (cfg == null || cfg.disabledFeatures == null || string.IsNullOrEmpty(featureKey)) return false;
            for (int i = 0; i < cfg.disabledFeatures.Length; i++)
                if (string.Equals(cfg.disabledFeatures[i], featureKey, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static string ResolveAdUnitId(LiveOpsConfigPayload cfg, string placement)
        {
            if (cfg == null || cfg.ads == null) return "";
            var a = cfg.ads;
            string picked = "";
            if (placement == "stratagem_take_all" || placement == "stratagem_reroll") picked = a.stratagemUnitId;
            else if (placement == "chest_speedup" || placement == "chest_double") picked = a.chestUnitId;
            else if (placement == "victory_double_wood" || placement == "victory_double_pack") picked = a.woodDoubleUnitId;
            else if (placement == "defeat_revenge") picked = a.revengeUnitId;
            else if (placement == "battle_speed_daily") picked = a.speedPrivilegeUnitId;
            else if (placement == "offline_territory_2x") picked = a.offlineDoubleUnitId;
            else if (placement == "shop_refresh" || placement == "arena_ticket_refill") picked = a.shopRefreshUnitId;
            return !string.IsNullOrEmpty(picked) ? picked : (a.defaultRewardedUnitId ?? "");
        }

        public static float ClampScale(float raw)
        {
            if (float.IsNaN(raw) || float.IsInfinity(raw) || raw <= 0.1f) return 1f;
            return raw > 3f ? 3f : raw;
        }
    }
}
