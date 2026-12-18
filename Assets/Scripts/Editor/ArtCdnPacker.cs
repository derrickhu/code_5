using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SanGuo.EditorTools
{
    /// <summary>
    /// 《三国占城令》长线资产分层构建工具（One Game = One CDN）：
    /// - 第一层（热启动核心）：Assets/Resources/Art/（核心 UI / 24 基础卡 / 首章战场），随首包打入 CDN 首包文件；
    /// - 第二层（长线赛季扩充）：Assets/ArtCdn/<packName>/（S2+ 新名将、赛季皮肤、高阶大地图与活动横幅），
    ///   按目录打包进 Assets/StreamingAssets/art/<packName>.ab，由唯一统一脚本 tools/upload_cdn.mjs 增量同步至同一 CDN 桶。
    /// </summary>
    public static class ArtCdnPacker
    {
        public const string ArtCdnRoot = "Assets/ArtCdn";
        public const string OutputDir = "Assets/StreamingAssets/art";

        [MenuItem("SanGuo/构建 ArtCdn 按需图包 (长线赛季资源)")]
        public static void BuildArtCdnBundles()
        {
            if (!Directory.Exists(ArtCdnRoot))
            {
                Debug.Log("[ArtCdn] Assets/ArtCdn 目录为空（当前版本全核心资产位于 Resources/Art，跳过增量图包构建）。");
                return;
            }

            string[] subDirs = Directory.GetDirectories(ArtCdnRoot);
            var builds = new List<AssetBundleBuild>();
            foreach (string dir in subDirs)
            {
                string packName = Path.GetFileName(dir).ToLowerInvariant();
                if (string.IsNullOrEmpty(packName) || packName.StartsWith(".")) continue;
                string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { dir.Replace('\\', '/') });
                if (guids.Length == 0) continue;

                var assetPaths = new List<string>(guids.Length);
                foreach (string g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (!string.IsNullOrEmpty(p)) assetPaths.Add(p);
                }
                if (assetPaths.Count == 0) continue;

                builds.Add(new AssetBundleBuild
                {
                    assetBundleName = $"{packName}.ab",
                    assetNames = assetPaths.ToArray()
                });
            }

            if (builds.Count == 0)
            {
                Debug.Log("[ArtCdn] 未检出待打包的 ArtCdn 赛季子包。");
                return;
            }

            Directory.CreateDirectory(OutputDir);
            var target = EditorUserBuildSettings.activeBuildTarget;
            var manifest = BuildPipeline.BuildAssetBundles(
                OutputDir,
                builds.ToArray(),
                BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.DeterministicAssetBundle,
                target);

            if (manifest == null)
                throw new Exception("[ArtCdn] AssetBundle 构建失败！");

            AssetDatabase.Refresh();
            Debug.Log($"[ArtCdn] 构建成功：{builds.Count} 个按需图包输出至 {OutputDir} (target={target})");
        }
    }
}
