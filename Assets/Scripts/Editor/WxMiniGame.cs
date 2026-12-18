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
    /// 《三国占城令》构建、Shader 防裁剪登记、工作室统一 v2.0 Loading 封面合成与微信小游戏导出工具。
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
            ComposeLoadingCover(skipGameJs: true);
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
                ComposeLoadingCover(skipGameJs: true);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.scene", true) };
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[微信] 开始转换《{CloudConfig.GameName}》AppID={CloudConfig.WechatAppId} CDN={CloudConfig.AssetCdn}");
                object result = Invoke("WeChatWASM.WXConvertCore", "DoExport", new object[] { true });
                bool ok = result != null && result.ToString() == "SUCCEED";
                Debug.Log("[微信] 转换结果：" + (result ?? "未找到 WeChatWASM.WXConvertCore"));
                bool exported = ok && Directory.Exists(Path.Combine(ProjectRoot, "wechat-minigame", "minigame"));
                if (exported)
                {
                    CleanResidualDataPackage();
                    CopyWxAssets();
                    PatchRetinaCheckVersion();
                    ComposeLoadingCover(skipGameJs: false);
                }
                code = exported && CheckGameJs() ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogError("[微信] 导出失败：" + e);
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(code);
        }

        static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        static void CleanResidualDataPackage()
        {
            string miniDir = Path.Combine(ProjectRoot, "wechat-minigame", "minigame");
            string residual = Path.Combine(miniDir, "data-package");
            if (Directory.Exists(residual)) Directory.Delete(residual, true);

            string gameJsonPath = Path.Combine(miniDir, "game.json");
            if (!File.Exists(gameJsonPath)) return;
            string raw = File.ReadAllText(gameJsonPath);
            if (!raw.Contains("data-package")) return;
            raw = System.Text.RegularExpressions.Regex.Replace(
                raw, @"\s*\{[^{}]*""name""\s*:\s*""data-package""[^{}]*\}\s*,?", "");
            raw = System.Text.RegularExpressions.Regex.Replace(raw, @",\s*\]", "]");
            File.WriteAllText(gameJsonPath, raw);
            Debug.Log("[微信] 已清理 game.json 中残留的 data-package 声明");
        }

        static void CopyWxAssets()
        {
            string miniDir = Path.Combine(ProjectRoot, "wechat-minigame", "minigame");
            string shareSrc = Path.Combine(ProjectRoot, "tools", "wx_assets", "share_card.jpg");
            if (File.Exists(shareSrc))
            {
                string imgDir = Path.Combine(miniDir, "images");
                Directory.CreateDirectory(imgDir);
                File.Copy(shareSrc, Path.Combine(imgDir, "share_card.jpg"), true);
            }
        }

        static void PatchRetinaCheckVersion()
        {
            string miniDir = Path.Combine(ProjectRoot, "wechat-minigame", "minigame");
            string chkVerPath = Path.Combine(miniDir, "check-version.js");
            if (!File.Exists(chkVerPath)) return;
            string cv = File.ReadAllText(chkVerPath);
            if (cv.Contains("else if (isPc)") && !cv.Contains("else if (isPc || isDevtools)"))
            {
                cv = cv.Replace("else if (isPc)", "else if (isPc || isDevtools)");
                File.WriteAllText(chkVerPath, cv);
                Debug.Log("[微信] 已加固 check-version.js: PC/DevTools 最低 2x Retina DPR");
            }
        }

        static string ResolveStudioCompositor()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string envRoot = Environment.GetEnvironmentVariable("DEV_SKILL_ROOT");
            var candidates = new[]
            {
                string.IsNullOrEmpty(envRoot) ? "" : Path.Combine(envRoot, "skills", "10-dev", "02-engine", "minigame-ui-ux", "scripts", "compose_loading_cover.py"),
                Path.Combine(home, ".gemini", "config", "plugins", "game-skills", "skills", "minigame-ui-ux", "scripts", "compose_loading_cover.py"),
                Path.Combine(home, ".cursor", "skills", "minigame-ui-ux", "scripts", "compose_loading_cover.py"),
                Path.GetFullPath(Path.Combine(ProjectRoot, "..", "game-skills", "skills", "10-dev", "02-engine", "minigame-ui-ux", "scripts", "compose_loading_cover.py")),
            };
            foreach (var c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
            }
            throw new FileNotFoundException("未找到工作室统一 Loading 封面合成器 compose_loading_cover.py");
        }

        static void ComposeLoadingCover(bool skipGameJs)
        {
            string cfgPath = Path.Combine(ProjectRoot, "loading-cover.json");
            if (!File.Exists(cfgPath))
                throw new FileNotFoundException("缺少统一 Loading 配置文件: " + cfgPath);

            string script = ResolveStudioCompositor();
            string py = File.Exists("/usr/bin/python3") ? "/usr/bin/python3" : "python3";
            string args = $"\"{script}\" --config \"{cfgPath}\" --base-dir \"{ProjectRoot}\"" + (skipGameJs ? " --skip-game-js" : "");
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = py,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (var proc = System.Diagnostics.Process.Start(psi))
            {
                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit();
                if (!string.IsNullOrWhiteSpace(stdout))
                    Debug.Log("[微信-Loading] " + stdout.Trim());
                if (proc.ExitCode != 0)
                    throw new Exception($"统一 Loading 封面合成失败 (exit {proc.ExitCode}): {stderr}");
            }
            string wxBg = Path.Combine(ProjectRoot, "wechat-minigame", "minigame", "images", "background.jpg");
            string mirrorDir = Path.Combine(ProjectRoot, "tools", "wx_assets");
            if (!skipGameJs && File.Exists(wxBg))
            {
                Directory.CreateDirectory(mirrorDir);
                File.Copy(wxBg, Path.Combine(mirrorDir, "background.jpg"), true);
            }
        }

        static bool CheckGameJs()
        {
            string root = Path.Combine(ProjectRoot, "wechat-minigame");
            string gameJsPath = Path.Combine(root, "minigame", "game.js");
            string gameJsonPath = Path.Combine(root, "minigame", "game.json");
            if (!File.Exists(gameJsPath) || !File.Exists(gameJsonPath))
            {
                Debug.LogError("[微信] 缺少 game.js 或 game.json");
                return false;
            }

            string js = File.ReadAllText(gameJsPath);
            string gameJson = File.ReadAllText(gameJsonPath);
            bool sub = js.Contains("loadDataPackageFromSubpackage: true");
            bool raw = js.Contains("compressDataPackage: false");
            bool cdn = js.Contains(CloudConfig.AssetCdn);
            bool unifiedCover = js.Contains("designWidth: 720")
                && js.Contains("designHeight: 1280")
                && js.Contains("scaleMode.noBorder")
                && js.Contains("hideAfterCallmain: false");
            bool declared = gameJson.Contains("data-package");
            bool folder = Directory.Exists(Path.Combine(root, "minigame", "data-package"));

            string dataFile = "";
            long dataBytes = 0;
            string webglDir = Path.Combine(root, "webgl");
            if (Directory.Exists(webglDir))
            {
                foreach (var file in Directory.GetFiles(webglDir, "*.webgl.data.unityweb.bin.txt"))
                {
                    var info = new FileInfo(file);
                    if (info.Length > dataBytes)
                    {
                        dataBytes = info.Length;
                        dataFile = info.Name;
                    }
                }
            }

            long miniBytes = DirSize(Path.Combine(root, "minigame"));
            Debug.Log($"[微信] 校验完成：minigame代码包={miniBytes / 1048576f:0.00}MB，首包走CDN={!sub}，不压缩={raw}，资源CDN={cdn}，统一Loading对齐={unifiedCover}，首包文件={dataFile}（{dataBytes / 1048576f:0.00}MB）");
            if (sub) Debug.LogError("[微信] 首包仍在代码分包里。");
            if (declared || folder) Debug.LogError("[微信] minigame 里残留 data-package 目录。");
            if (dataFile.Length == 0) Debug.LogError("[微信] webgl 目录缺少 .bin.txt 首包文件。");
            if (!cdn) Debug.LogError("[微信] game.js 未写入资源 CDN 地址。");
            if (!unifiedCover) Debug.LogError("[微信] game.js 未对齐工作室统一 v2.0 Loading 封面规范（需 720×1280 + noBorder + hideAfterCallmain: false）。");
            return cdn && raw && !sub && !declared && !folder && unifiedCover && dataFile.Length > 0;
        }

        static long DirSize(string dir)
        {
            if (!Directory.Exists(dir)) return 0;
            long total = 0;
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                total += new FileInfo(f).Length;
            return total;
        }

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
