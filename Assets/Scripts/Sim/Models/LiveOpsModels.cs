using System;
using System.Collections.Generic;
using System.Globalization;

namespace SanGuo.Sim
{
    [Serializable]
    public sealed class LiveOpsTuning
    {
        public float coinScale = 1f;
        public float woodScale = 1f;
        public float scrollScale = 1f;
        public int offlineMaxHours = 12;
        public float enemyHpScale = 1f;
        public float battlePassExpScale = 1f;
    }

    [Serializable]
    public sealed class LiveOpsSeasonDef
    {
        public string seasonId = "S1_CHIBI_2026";
        public int seasonIndex = 1;
        public string title = "S1 · 赤壁烽火";
        public string themeTag = "东风烈焰";
        public string startAt = "2026-12-01T00:00:00+08:00";
        public string endAt = "2027-02-28T23:59:59+08:00";
        public int passCycleDays = 14;
        public int maxTier = 10;
        public int expPerTier = 100;
    }

    [Serializable]
    public sealed class LiveOpsCardOverride
    {
        public int cardId = -1;
        public float atkMult = 1f;
        public float hpMult = 1f;
        public float spawnIntervalMult = 1f;
    }

    [Serializable]
    public sealed class LiveOpsBalanceOverrides
    {
        public float starterBaseHpScale = 1f;
        public float feverSiegeMult = 1.9f;
        public bool mysteryFirstEpicGuaranteed = true;
        public LiveOpsCardOverride[] cardOverrides = Array.Empty<LiveOpsCardOverride>();
    }

    [Serializable]
    public sealed class LiveOpsRemoteGiftCode
    {
        public string code = "";
        public string title = "";
        public int coins = 0;
        public int wood = 0;
        public int jade = 0;
        public int scrolls = 0;
        public string startAt = "";
        public string endAt = "";
    }

    [Serializable]
    public sealed class LiveOpsExperimentBucket
    {
        public string name = "control";
        public int weight = 50;
    }

    [Serializable]
    public sealed class LiveOpsExperimentDef
    {
        public string id = "";
        public bool enabled = true;
        public string salt = "v1";
        public LiveOpsExperimentBucket[] buckets = Array.Empty<LiveOpsExperimentBucket>();
    }

    [Serializable]
    public sealed class LiveOpsRewardItem
    {
        public string itemId = "";
        public int qty = 0;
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
        public string seasonPassUnitId = "";
    }

    [Serializable]
    public sealed class LiveOpsEventDef
    {
        public string id = "";
        public string type = "";
        public string title = "";
        public string subtitle = "";
        public string minClientVersion = "1.0.0";
        public string exclusiveGroup = "";
        public string startAt = "";
        public string endAt = "";
        public int bonusCoinPct = 0;
        public int bonusWoodPct = 0;
        public int bonusScrollPct = 0;
        public bool active = true;
        public LiveOpsRewardItem[] rewards = Array.Empty<LiveOpsRewardItem>();
    }

    [Serializable]
    public sealed class LiveOpsConfigPayload
    {
        public int schemaVersion = 2;
        public string configVersion = "sanguozc-v2-bundled";
        public string source = "bundled_default";
        public string timezone = "Asia/Shanghai";
        public bool killSwitch = false;
        public bool iapEnabled = false;
        public bool weekendFairArenaEnabled = true;
        public string notice = "";
        public long serverUtcSec = 0L;
        public string[] disabledFeatures = Array.Empty<string>();
        public LiveOpsTuning tuning = new LiveOpsTuning();
        public LiveOpsSeasonDef season = new LiveOpsSeasonDef();
        public LiveOpsBalanceOverrides balanceOverrides = new LiveOpsBalanceOverrides();
        public LiveOpsRemoteGiftCode[] remoteGiftCodes = Array.Empty<LiveOpsRemoteGiftCode>();
        public LiveOpsExperimentDef[] experiments = Array.Empty<LiveOpsExperimentDef>();
        public LiveOpsAdUnits ads = new LiveOpsAdUnits();
        public LiveOpsEventDef[] events = Array.Empty<LiveOpsEventDef>();

        public static LiveOpsConfigPayload CreateSafeDefault()
        {
            return new LiveOpsConfigPayload
            {
                schemaVersion = 2,
                configVersion = "sanguozc-v2-bundled",
                source = "bundled_default",
                timezone = "Asia/Shanghai",
                killSwitch = false,
                iapEnabled = false,
                weekendFairArenaEnabled = true,
                notice = "S1赛季【赤壁烽火】开启：完成14日演武战令领名将碎片与玉璧！",
                disabledFeatures = Array.Empty<string>(),
                tuning = new LiveOpsTuning(),
                season = new LiveOpsSeasonDef(),
                balanceOverrides = new LiveOpsBalanceOverrides(),
                remoteGiftCodes = new[]
                {
                    new LiveOpsRemoteGiftCode
                    {
                        code = "S1CHIBI",
                        title = "S1赤壁开服礼",
                        coins = 800,
                        wood = 400,
                        jade = 180,
                        scrolls = 50,
                        startAt = "2026-12-01T00:00:00+08:00",
                        endAt = "2027-03-31T23:59:59+08:00"
                    }
                },
                experiments = Array.Empty<LiveOpsExperimentDef>(),
                ads = new LiveOpsAdUnits { enabled = true, allowPreFilingFreeClaim = true },
                events = new[]
                {
                    new LiveOpsEventDef
                    {
                        id = "launch_7day_festival",
                        type = "double_wood_festival",
                        title = "开国七日盛典",
                        subtitle = "第五天领传奇宝物【连环美人计】· 第七天领【飞将吕布】",
                        minClientVersion = "1.0.0",
                        exclusiveGroup = "main_festival",
                        startAt = "2026-12-01T00:00:00+08:00",
                        endAt = "2027-01-31T23:59:59+08:00",
                        bonusCoinPct = 10,
                        bonusWoodPct = 15,
                        bonusScrollPct = 0,
                        active = true
                    }
                }
            };
        }
    }

    /// <summary>
    /// 工业级 LiveOps v2 确定性求值器（纯 C#，零 UnityEngine 依赖）：
    /// - 强制显式时区 ISO-8601 校验，未知活动 type 静默跳过确保旧客户端零崩溃；
    /// - killSwitch=true 时 1 分钟熔断全部远程倍率与活动；
    /// - 支持远程兑换码、远程数值微调覆写与确定性 FNV-1a A/B 分桶。
    /// </summary>
    public static class LiveOpsEvaluator
    {
        public const int MaxSafeRewardQty = 50000;

        static readonly HashSet<string> SupportedEventTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "double_wood_festival",
            "double_coin_festival",
            "weekend_sprint",
            "festival_gift",
            "season_pass_boost"
        };

        public static bool IsFeatureDisabledRemotely(LiveOpsConfigPayload cfg, string featureKey)
        {
            if (cfg == null || cfg.disabledFeatures == null || string.IsNullOrEmpty(featureKey)) return false;
            for (int i = 0; i < cfg.disabledFeatures.Length; i++)
                if (string.Equals(cfg.disabledFeatures[i], featureKey, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static bool IsEventActive(LiveOpsEventDef ev, long nowUtcSec, string clientVersion = "1.0.8")
        {
            if (ev == null || !ev.active || string.IsNullOrEmpty(ev.id)) return false;
            // 向下兼容：若旧版 v1 事件未填 type 允许放行；若填了未知未来 type 则静默忽略
            if (!string.IsNullOrEmpty(ev.type) && !SupportedEventTypes.Contains(ev.type)) return false;
            if (!MeetsMinVersion(clientVersion, ev.minClientVersion)) return false;
            if (!string.IsNullOrEmpty(ev.startAt) || !string.IsNullOrEmpty(ev.endAt))
            {
                if (!TryParseIsoUtcSec(ev.startAt, out long startUtc) || !TryParseIsoUtcSec(ev.endAt, out long endUtc))
                    return false;
                if (startUtc >= endUtc) return false;
                if (nowUtcSec < startUtc || nowUtcSec > endUtc) return false;
            }
            return true;
        }

        public static LiveOpsEventDef GetPrimaryActiveEvent(LiveOpsConfigPayload cfg, long nowUtcSec, string clientVersion = "1.0.8")
        {
            if (cfg == null || cfg.killSwitch || cfg.events == null) return null;
            for (int i = 0; i < cfg.events.Length; i++)
            {
                if (IsEventActive(cfg.events[i], nowUtcSec, clientVersion))
                    return cfg.events[i];
            }
            return null;
        }

        public static float GetEffectiveCoinScale(LiveOpsConfigPayload cfg, long nowUtcSec, string clientVersion = "1.0.8")
        {
            if (cfg == null || cfg.killSwitch) return 1f;
            float s = cfg.tuning != null ? ClampScale(cfg.tuning.coinScale) : 1f;
            int bonusPct = 0;
            if (cfg.events != null)
            {
                for (int i = 0; i < cfg.events.Length; i++)
                    if (IsEventActive(cfg.events[i], nowUtcSec, clientVersion))
                        bonusPct += Math.Max(0, Math.Min(100, cfg.events[i].bonusCoinPct));
            }
            return Math.Min(3f, s * (1f + Math.Min(100, bonusPct) * 0.01f));
        }

        public static float GetEffectiveWoodScale(LiveOpsConfigPayload cfg, long nowUtcSec, string clientVersion = "1.0.8")
        {
            if (cfg == null || cfg.killSwitch) return 1f;
            float s = cfg.tuning != null ? ClampScale(cfg.tuning.woodScale) : 1f;
            int bonusPct = 0;
            if (cfg.events != null)
            {
                for (int i = 0; i < cfg.events.Length; i++)
                    if (IsEventActive(cfg.events[i], nowUtcSec, clientVersion))
                        bonusPct += Math.Max(0, Math.Min(100, cfg.events[i].bonusWoodPct));
            }
            return Math.Min(3f, s * (1f + Math.Min(100, bonusPct) * 0.01f));
        }

        public static float GetEffectiveScrollScale(LiveOpsConfigPayload cfg, long nowUtcSec, string clientVersion = "1.0.8")
        {
            if (cfg == null || cfg.killSwitch) return 1f;
            float s = cfg.tuning != null ? ClampScale(cfg.tuning.scrollScale) : 1f;
            int bonusPct = 0;
            if (cfg.events != null)
            {
                for (int i = 0; i < cfg.events.Length; i++)
                    if (IsEventActive(cfg.events[i], nowUtcSec, clientVersion))
                        bonusPct += Math.Max(0, Math.Min(100, cfg.events[i].bonusScrollPct));
            }
            return Math.Min(3f, s * (1f + Math.Min(100, bonusPct) * 0.01f));
        }

        public static float GetEffectiveBattlePassExpScale(LiveOpsConfigPayload cfg)
        {
            if (cfg == null || cfg.killSwitch || cfg.tuning == null) return 1f;
            return ClampRange(cfg.tuning.battlePassExpScale, 0.5f, 3f, 1f);
        }

        public static bool TryFindRemoteGiftCode(LiveOpsConfigPayload cfg, string upperCode, long nowUtcSec, out LiveOpsRemoteGiftCode gift)
        {
            gift = null;
            if (cfg == null || cfg.killSwitch || cfg.remoteGiftCodes == null || string.IsNullOrEmpty(upperCode)) return false;
            for (int i = 0; i < cfg.remoteGiftCodes.Length; i++)
            {
                var g = cfg.remoteGiftCodes[i];
                if (g == null || string.IsNullOrEmpty(g.code)) continue;
                if (!string.Equals(g.code.Trim(), upperCode, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(g.startAt) && TryParseIsoUtcSec(g.startAt, out long st) && nowUtcSec < st) continue;
                if (!string.IsNullOrEmpty(g.endAt) && TryParseIsoUtcSec(g.endAt, out long ed) && nowUtcSec > ed) continue;
                gift = g;
                return true;
            }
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
            else if (placement == "season_pass_unlock") picked = a.seasonPassUnitId;
            return !string.IsNullOrEmpty(picked) ? picked : (a.defaultRewardedUnitId ?? "");
        }

        public static string AssignExperimentBucket(LiveOpsConfigPayload cfg, string userId, string experimentId)
        {
            if (cfg == null || cfg.killSwitch || cfg.experiments == null || string.IsNullOrEmpty(experimentId))
                return "control";
            for (int i = 0; i < cfg.experiments.Length; i++)
            {
                var exp = cfg.experiments[i];
                if (exp == null || !exp.enabled || !string.Equals(exp.id, experimentId, StringComparison.Ordinal))
                    continue;
                if (exp.buckets == null || exp.buckets.Length == 0) return "control";
                int totalWeight = 0;
                for (int b = 0; b < exp.buckets.Length; b++)
                    totalWeight += Math.Max(0, exp.buckets[b].weight);
                if (totalWeight <= 0) return "control";

                ulong hash = Fnv1a64($"{exp.salt}:{exp.id}:{userId ?? "anon"}");
                int slot = (int)(hash % (ulong)totalWeight);
                int acc = 0;
                for (int b = 0; b < exp.buckets.Length; b++)
                {
                    acc += Math.Max(0, exp.buckets[b].weight);
                    if (slot < acc)
                        return string.IsNullOrEmpty(exp.buckets[b].name) ? "control" : exp.buckets[b].name;
                }
            }
            return "control";
        }

        public static bool TryParseIsoUtcSec(string iso, out long utcSec)
        {
            utcSec = 0;
            if (string.IsNullOrEmpty(iso)) return false;
            bool hasTz = iso.EndsWith("Z", StringComparison.OrdinalIgnoreCase)
                      || (iso.Length >= 6 && (iso[iso.Length - 6] == '+' || iso[iso.Length - 6] == '-') && iso[iso.Length - 3] == ':');
            if (!hasTz) return false;
            if (!DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
                return false;
            utcSec = dto.ToUnixTimeSeconds();
            return true;
        }

        public static bool MeetsMinVersion(string clientVer, string minVer)
        {
            if (string.IsNullOrEmpty(minVer) || string.IsNullOrEmpty(clientVer)) return true;
            int[] c = ParseSemver(clientVer);
            int[] m = ParseSemver(minVer);
            for (int i = 0; i < 3; i++)
                if (c[i] != m[i]) return c[i] > m[i];
            return true;
        }

        static int[] ParseSemver(string v)
        {
            var res = new int[3];
            var parts = v.Split('.');
            for (int i = 0; i < 3 && i < parts.Length; i++)
            {
                int dash = parts[i].IndexOf('-');
                string num = dash >= 0 ? parts[i].Substring(0, dash) : parts[i];
                int.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out res[i]);
            }
            return res;
        }

        static ulong Fnv1a64(string text)
        {
            ulong hash = 14695981039346656037UL;
            if (string.IsNullOrEmpty(text)) return hash;
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash *= 1099511628211UL;
            }
            return hash;
        }

        public static float ClampScale(float raw) => ClampRange(raw, 0.5f, 3f, 1f);

        public static float ClampRange(float val, float min, float max, float fallback)
        {
            if (float.IsNaN(val) || float.IsInfinity(val) || val <= 0f) return fallback;
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }
    }
}
