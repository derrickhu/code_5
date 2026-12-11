using System;
using System.IO;
using System.Reflection;
using SanGuo.Platform;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SanGuo.EditorTools
{
    /// <summary>
    /// 《三国占城令》构建、Shader 防裁剪登记、Mac 实机视觉验收构建与微信小游戏导出工具。
    /// </summary>
    public static class WxMiniGame
    {
        const string ConfigPath = "Assets/WX-WASM-SDK-V2/Editor/MiniGameConfig.asset";

        public static void EnsureAlwaysIncludedShaders()
        {
            var gfxAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gfxAssets == null || gfxAssets.Length == 0) return;
            var so = new SerializedObject(gfxAssets[0]);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null || !arr.isArray) return;

            var existing = new System.Collections.Generic.HashSet<UnityEngine.Object>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                var obj = arr.GetArrayElementAtIndex(i).objectReferenceValue;
                if (obj != null) existing.Add(obj);
            }

            string[] guids = AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Resources/Shaders" });
            int added = 0;
            foreach (string g in guids)
            {
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(g));
                if (sh != null && !existing.Contains(sh))
                {
                    int idx = arr.arraySize;
                    arr.InsertArrayElementAtIndex(idx);
                    arr.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                    existing.Add(sh);
                    added++;
                }
            }
            if (added > 0)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                Debug.Log($"[SanGuo] 已登记 {added} 个自定义 Shader 到 GraphicsSettings.m_AlwaysIncludedShaders");
            }
        }

        /// <summary>构建 macOS Standalone 实机 Demo / 视觉验收包。</summary>
        [MenuItem("SanGuo/构建 Mac 实机 Demo")]
        public static void BuildMacDemoPlayer()
        {
            EnsureAlwaysIncludedShaders();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string outPath = GetArg("-demo-out") ?? Path.Combine(ProjectRoot, "Builds", "SanGuoZhanCheng.app");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath) ?? ProjectRoot);

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.scene" },
                locationPathName = outPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log($"[SanGuo] Mac Demo Build: {report.summary.result} -> {outPath} ({report.summary.totalSize / (1024f * 1024f):F1} MB)");
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        [MenuItem("SanGuo/导出微信小游戏 (WeChat MiniGame)")]
        public static void Export()
        {
            int code = 1;
            try
            {
                ActivateWeChat();
                EnsureConfig();
                EnsureAlwaysIncludedShaders();
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.scene", true) };
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[微信] 开始转换《{CloudConfig.GameName}》AppID={CloudConfig.WechatAppId} CDN={CloudConfig.AssetCdn}");
                object result = Invoke("WeChatWASM.WXConvertCore", "DoExport", new object[] { true });
                bool ok = result != null && result.ToString() == "SUCCEED";
                Debug.Log("[微信] 转换结果：" + (result ?? "未找到 WeChatWASM.WXConvertCore"));
                bool exported = ok && Directory.Exists(Path.Combine(ProjectRoot, "wechat-minigame", "minigame"));
                if (exported)
                {
                    string miniDir = Path.Combine(ProjectRoot, "wechat-minigame", "minigame");
                    string residual = Path.Combine(miniDir, "data-package");
                    if (Directory.Exists(residual)) Directory.Delete(residual, true);

                    string gameJsonPath = Path.Combine(miniDir, "game.json");
                    if (File.Exists(gameJsonPath))
                    {
                        string raw = File.ReadAllText(gameJsonPath);
                        if (raw.Contains("data-package"))
                        {
                            raw = System.Text.RegularExpressions.Regex.Replace(
                                raw, @"\s*\{[^{}]*""name""\s*:\s*""data-package""[^{}]*\}\s*,?", "");
                            raw = System.Text.RegularExpressions.Regex.Replace(raw, @",\s*\]", "]");
                            File.WriteAllText(gameJsonPath, raw);
                        }
                    }

                    string shareSrc = Path.Combine(ProjectRoot, "tools", "wx_assets", "share_card.jpg");
                    if (File.Exists(shareSrc))
                    {
                        string imgDir = Path.Combine(miniDir, "images");
                        Directory.CreateDirectory(imgDir);
                        File.Copy(shareSrc, Path.Combine(imgDir, "share_card.jpg"), true);
                    }

                    // 保障 PC 与微信开发者工具同样至少以 2x 高清 DPR 渲染（真机维持原生 2x/3x Retina，彻底杜绝 1x 糊屏）
                    string chkVerPath = Path.Combine(miniDir, "check-version.js");
                    if (File.Exists(chkVerPath))
                    {
                        string cv = File.ReadAllText(chkVerPath);
                        if (cv.Contains("else if (isPc)") && !cv.Contains("else if (isPc || isDevtools)"))
                        {
                            cv = cv.Replace("else if (isPc)", "else if (isPc || isDevtools)");
                            File.WriteAllText(chkVerPath, cv);
                            Debug.Log("[微信] 已加固 check-version.js: PC/DevTools 最低 2x Retina DPR");
                        }
                    }
                }
                code = exported ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogError("[微信] 导出失败：" + e);
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(code);
        }

        static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        static void EnsureConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ConfigPath);
            if (config == null) throw new Exception("缺少 " + ConfigPath);
            var so = new SerializedObject(config);
            Set(so, "ProjectConf.projectName", CloudConfig.GameKey);
            Set(so, "ProjectConf.Appid", CloudConfig.WechatAppId);
            Set(so, "ProjectConf.CDN", CloudConfig.AssetCdn);
            Set(so, "ProjectConf.relativeDST", "wechat-minigame");
            Set(so, "ProjectConf.DST", Path.Combine(ProjectRoot, "wechat-minigame"));
            Set(so, "ProjectConf.assetLoadType", 0);
            Set(so, "ProjectConf.compressDataPackage", false);
            Set(so, "ProjectConf.Orientation", 0);
            Set(so, "ProjectConf.HideAfterCallMain", false);
            Set(so, "CompileOptions.showMonitorSuggestModal", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        static void ActivateWeChat()
        {
            var t = typeof(EditorUserBuildSettings);
            var p = t.GetProperty("activeMiniGameSubplatform", BindingFlags.Public | BindingFlags.Static)
                 ?? t.GetProperty("activeSubplatform", BindingFlags.Public | BindingFlags.Static);
            if (p != null && p.CanWrite)
                p.SetValue(null, Enum.ToObject(p.PropertyType, 1));
        }

        static void Set(SerializedObject so, string prop, object val)
        {
            var p = so.FindProperty(prop);
            if (p == null) return;
            if (val is string s) p.stringValue = s;
            else if (val is int iv) p.intValue = iv;
            else if (val is bool bv) p.boolValue = bv;
        }

        static object Invoke(string typeName, string methodName, object[] args)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(typeName);
                if (t == null) continue;
                var m = t.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (m != null) return m.Invoke(null, args);
            }
            return null;
        }

        static string GetArg(string key)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == key) return args[i + 1];
            return null;
        }
    }
}
