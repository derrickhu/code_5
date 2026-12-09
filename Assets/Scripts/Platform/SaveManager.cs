using System;
using System.IO;
using Gp.PublishSdk;
using SanGuo.Sim;
using UnityEngine;

namespace SanGuo.Platform
{
    /// <summary>
    /// 《三国占城令》本地主备双槽原子持久化 + 版本迁移 + CloudBase 云存档合并入口：
    /// - 100% 委托 com.gp.publish-sdk 的 LocalDualSlotStore 执行主备双槽轮转（_bak）与损坏自动回退；
    /// - 按渠道隔离键前缀（wx_ / dy_ / local_），兼容 v1..v3 旧档无损平滑迁移至 v4；
    /// - 支持 LiveSnapshotProvider 防运行期合并回滚活跃倒计时与最新状态。
    /// </summary>
    public static class SaveManager
    {
        sealed class DualSlotBackendStorage : IPublishStorage
        {
            public static readonly DualSlotBackendStorage Instance = new DualSlotBackendStorage();

            public string GetString(string key)
            {
                if (string.IsNullOrEmpty(key)) return null;
#if UNITY_WEBGL && !UNITY_EDITOR
                return PlayerPrefsPublishStorage.Default.GetString(key);
#else
                string filePath = Path.Combine(Application.persistentDataPath, key + ".json");
                if (File.Exists(filePath)) return File.ReadAllText(filePath);
                return PlayerPrefsPublishStorage.Default.GetString(key);
#endif
            }

            public void SetString(string key, string value)
            {
                if (string.IsNullOrEmpty(key)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
                PlayerPrefsPublishStorage.Default.SetString(key, value);
#else
                string filePath = Path.Combine(Application.persistentDataPath, key + ".json");
                AtomicWriteFile(filePath, value ?? "");
#endif
            }

            public void Remove(string key)
            {
                if (string.IsNullOrEmpty(key)) return;
                PlayerPrefsPublishStorage.Default.Remove(key);
#if !UNITY_WEBGL || UNITY_EDITOR
                string filePath = Path.Combine(Application.persistentDataPath, key + ".json");
                if (File.Exists(filePath)) File.Delete(filePath);
#endif
            }
        }

        static string ChannelPrefix
        {
            get
            {
#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
                return "wx_";
#elif MINIGAME_SUBPLATFORM_DOUYIN && !UNITY_EDITOR
                return "dy_";
#else
                return "local_";
#endif
            }
        }

        static string LegacyKey => CloudConfig.SaveSlotKey;
        static string PrefsKey => ChannelPrefix + CloudConfig.GameKey + "_save_v4";
        static string BackupKey => PrefsKey + "_bak";

        public static bool Enabled { get; set; } = true;
        public static bool Volatile { get; set; } = false;
        public static Func<PlayerProgress> LiveSnapshotProvider { get; set; }

        public static bool HasLocal => !string.IsNullOrWhiteSpace(ReadValidatedRawJson());
        public static string RawJson => ReadValidatedRawJson() ?? "";

        public static PlayerProgress Load()
        {
            if (!Enabled) return null;
            string raw = LocalDualSlotStore.ReadWithBackupFallback(
                DualSlotBackendStorage.Instance,
                PrefsKey,
                BackupKey,
                IsValidSaveJson);
            if (TryParseAndMigrate(raw, out var data)) return data;

            // 兼容旧版 sanguozc_progress_v1 (v1..v3) 平滑无损升级
            string legacy = LocalDualSlotStore.ReadWithBackupFallback(
                DualSlotBackendStorage.Instance,
                LegacyKey,
                LegacyKey + "_bak",
                IsValidSaveJson);
            if (TryParseAndMigrate(legacy, out var legacyData))
            {
                Debug.Log("[SaveManager] Migrated legacy sanguozc_progress_v1 -> v4.");
                Save(legacyData, touchCloud: false);
                return legacyData;
            }
            return null;
        }

        public static void Save(PlayerProgress data, bool touchCloud = true)
        {
            if (!Enabled || Volatile || data == null) return;
            try
            {
                SaveMigrator.MigrateToCurrent(data);
                string json = JsonUtility.ToJson(data);
                if (string.IsNullOrWhiteSpace(json)) return;

                LocalDualSlotStore.WriteWithBackupRotation(
                    DualSlotBackendStorage.Instance,
                    PrefsKey,
                    BackupKey,
                    json,
                    IsValidSaveJson);
                if (touchCloud) CloudSync.Touch();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Save failed: {ex.Message}");
            }
        }

        public static bool ApplyCloud(string cloudJson, out bool changedFromLocal)
        {
            changedFromLocal = true;
            if (!TryParseAndMigrate(cloudJson, out var cloud)) return false;
            var local = LiveSnapshotProvider != null ? LiveSnapshotProvider() : null;
            if (local == null) local = Load();
            string beforeJson = local != null ? JsonUtility.ToJson(local) : "";
            var merged = MergeCloudSave(local, cloud);
            string afterJson = merged != null ? JsonUtility.ToJson(merged) : "";
            changedFromLocal = !string.Equals(beforeJson, afterJson, StringComparison.Ordinal);
            Save(merged, touchCloud: false);
            return true;
        }

        public static bool ReplaceWithCloudAuthoritative(string cloudJson)
        {
            Clear();
            if (!TryParseAndMigrate(cloudJson, out var cloud)) return false;
            Save(cloud, touchCloud: false);
            return true;
        }

        public static void Clear()
        {
            try
            {
                DualSlotBackendStorage.Instance.SetString(PrefsKey, "");
                DualSlotBackendStorage.Instance.SetString(BackupKey, "");
                DualSlotBackendStorage.Instance.SetString(LegacyKey, "");
                DualSlotBackendStorage.Instance.SetString(LegacyKey + "_bak", "");
                LocalDualSlotStore.RemoveBoth(DualSlotBackendStorage.Instance, PrefsKey, BackupKey);
                LocalDualSlotStore.RemoveBoth(DualSlotBackendStorage.Instance, LegacyKey, LegacyKey + "_bak");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Clear failed: {ex.Message}");
            }
        }

        public static PlayerProgress MergeCloudSave(PlayerProgress local, PlayerProgress cloud)
        {
            if (local == null) return SaveMigrator.MigrateToCurrent(cloud);
            if (cloud == null) return SaveMigrator.MigrateToCurrent(local);
            return SaveMigrator.MigrateToCurrent(SaveMigrator.MergeConflict(local, cloud));
        }

        static bool IsValidSaveJson(string json) => TryParseAndMigrate(json, out _);

        static string ReadValidatedRawJson()
        {
            return LocalDualSlotStore.ReadWithBackupFallback(
                DualSlotBackendStorage.Instance,
                PrefsKey,
                BackupKey,
                IsValidSaveJson);
        }

        static bool TryParseAndMigrate(string json, out PlayerProgress data)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                var parsed = JsonUtility.FromJson<PlayerProgress>(json);
                if (parsed == null) return false;
                data = SaveMigrator.MigrateToCurrent(parsed);
                return data != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        static void AtomicWriteFile(string path, string content)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
