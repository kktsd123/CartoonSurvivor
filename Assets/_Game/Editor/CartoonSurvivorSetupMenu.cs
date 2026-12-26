using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CartoonSurvivor.Editor
{
    public static class CartoonSurvivorSetupMenu
    {
        private const string DataRoot = "Assets/_Game/Data", EnemiesDir = DataRoot + "/Enemies";
        private const string WeaponsDir = DataRoot + "/Weapons", StagesDir = DataRoot + "/Stages";
        private const string ScenesDir = "Assets/_Game/Scenes", CatalogAssetPath = DataRoot + "/GameCatalog.asset", MainScenePath = ScenesDir + "/Main.unity";

        [MenuItem("CartoonSurvivor/1. 一键生成5关配置资产与主场景", false, 10)]
        public static void GenerateAssetsAndMainScene()
        {
            foreach (string dir in new[] { "Assets/_Game", DataRoot, EnemiesDir, WeaponsDir, StagesDir, ScenesDir }) EnsureFolder(dir);
            AssetDatabase.Refresh();
            GameCatalog catalog = GameManager.BuildDefaultUrbanCatalog();
            if (catalog == null) { Debug.LogError("[CartoonSurvivor] GameManager.BuildDefaultUrbanCatalog() 返回为空，无法生成资产。"); return; }

            var persisted = new HashSet<EnemyConfig>();
            if (catalog.enemies != null) foreach (var e in catalog.enemies) PersistEnemy(e, persisted);
            if (catalog.stages != null)
            {
                foreach (var st in catalog.stages)
                {
                    if (st == null) continue;
                    PersistEnemy(st.midEliteEnemy, persisted);
                    PersistEnemy(st.bossEnemy, persisted);
                    PersistEnemy(st.bossMinionEnemy, persisted);
                    if (st.waves != null)
                        foreach (var w in st.waves)
                            if (w?.entries != null)
                                foreach (var entry in w.entries) PersistEnemy(entry?.enemy, persisted);
                }
            }

            if (catalog.weapons != null)
                foreach (var w in catalog.weapons)
                    if (w != null) SaveAsset(w, $"{WeaponsDir}/Weapon_{Sanitize(string.IsNullOrEmpty(w.id) ? w.weaponType.ToString() : w.id)}.asset");

            if (catalog.stages != null)
                for (int i = 0; i < catalog.stages.Count; i++)
                    if (catalog.stages[i] != null)
                        SaveAsset(catalog.stages[i], $"{StagesDir}/Stage_{(catalog.stages[i].stageIndex > 0 ? catalog.stages[i].stageIndex : i + 1)}.asset");

            SaveAsset(catalog, CatalogAssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            GameCatalog savedCatalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogAssetPath);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = false; cam.fieldOfView = 34f; cam.nearClipPlane = 0.5f; cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.11f, 0.14f, 0.28f, 1f);
            camGo.transform.SetPositionAndRotation(new Vector3(0f, -7.65f, -14.8f), Quaternion.Euler(CameraFollow2D.StandeeTiltX, 0f, 0f));
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CameraFollow2D>();

            var boot = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            var so = new SerializedObject(boot);
            var prop = so.FindProperty("gameCatalog");
            if (prop != null) { prop.objectReferenceValue = savedCatalog; so.ApplyModifiedPropertiesWithoutUndo(); }

            EditorSceneManager.SaveScene(scene, MainScenePath);
            AddSceneToBuildSettings(MainScenePath);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(savedCatalog);
            Debug.Log($"[CartoonSurvivor] 已生成 {persisted.Count} 个敌人配置、{catalog.weapons?.Count ?? 0} 把武器、{catalog.stages?.Count ?? 0} 个关卡配置与主场景 {MainScenePath}，可直接点击 Play 运行!");
        }

        [MenuItem("CartoonSurvivor/2. 应用微信小游戏横屏与裁剪设置", false, 20)]
        public static void ApplyWeChatMiniGameSettings()
        {
            PlayerSettings.MiniGame.SetActiveSubplatform("WeChat", true);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.defaultWebScreenWidth = 1280; PlayerSettings.defaultWebScreenHeight = 720; PlayerSettings.runInBackground = true;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetIl2CppCompilerConfiguration(BuildTargetGroup.WebGL, Il2CppCompilerConfiguration.Master);
            PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            AssetDatabase.SaveAssets();
            Debug.Log("[CartoonSurvivor] 已应用微信小游戏 16:9 横屏与 WebGL 极限瘦身设置。");
        }

        [MenuItem("CartoonSurvivor/3. 构建 WebGL 本地试玩包", false, 30)]
        public static void BuildWebGLPreview()
        {
            var cat = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogAssetPath);
            bool needRegen = !File.Exists(MainScenePath) || cat == null || cat.stages == null || cat.stages.Count < SaveData.MaxStageCount;
            for (int i = 0; !needRegen && i < cat.stages.Count; i++)
                if (cat.stages[i] == null || cat.stages[i].waves == null || cat.stages[i].waves.Count < 15 || (i == 0 && cat.stages[i].clearGoldReward != 110))
                    needRegen = true;
            if (needRegen) GenerateAssetsAndMainScene();

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory();
            string outputPath = Path.Combine(projectRoot, "Builds", "WebGL");
            Directory.CreateDirectory(outputPath);

            BuildReport report = null;
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { MainScenePath }, locationPathName = outputPath, target = BuildTarget.WebGL, options = BuildOptions.None });
            }
            finally
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.decompressionFallback = false;
                AssetDatabase.SaveAssets();
            }

            BuildSummary s = report != null ? report.summary : default;
            Debug.Log($"[CartoonSurvivor] WebGL 本地试玩包构建结果: {s.result} | 输出目录: {outputPath} | 总大小: {s.totalSize / 1048576.0:F2} MB ({s.totalSize} bytes) | 错误: {s.totalErrors} | 警告: {s.totalWarnings} | 耗时: {s.totalTime}");
            if (report == null || s.result != BuildResult.Succeeded)
            {
                string err = $"[CartoonSurvivor] WebGL 构建失败: result={s.result}, errors={s.totalErrors}";
                Debug.LogError(err);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw new InvalidOperationException(err);
            }
        }

        [MenuItem("CartoonSurvivor/4. 导出微信小游戏原生工程 (双分包Brotli)", false, 40)]
        public static void BuildWeChatMiniGame()
        {
            var cat = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogAssetPath);
            if (!File.Exists(MainScenePath) || cat?.stages == null || cat.stages.Count < SaveData.MaxStageCount)
                GenerateAssetsAndMainScene();
            AddSceneToBuildSettings(MainScenePath);

            if (AssetImporter.GetAtPath("Assets/_Game/Plugins/WeChatBridge.jslib") is PluginImporter pi)
            {
                pi.SetCompatibleWithPlatform(BuildTarget.WebGL, true);
                pi.SetCompatibleWithPlatform(BuildTarget.WeixinMiniGame, true);
                pi.SaveAndReimport();
            }

            ApplyWeChatMiniGameSettings();
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WeixinMiniGame, "WEIXINMINIGAME");
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WeixinMiniGame, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WeixinMiniGame, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetIl2CppCompilerConfiguration(BuildTargetGroup.WeixinMiniGame, Il2CppCompilerConfiguration.Master);

            Type utilType = Type.GetType("WeChatWASM.UnityUtil, wx-editor") ?? Type.GetType("WeChatWASM.UnityUtil, Assembly-CSharp-Editor");
            Type coreType = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                utilType ??= asm.GetType("WeChatWASM.UnityUtil");
                coreType ??= asm.GetType("WeChatWASM.WXConvertCore");
            }
            if (utilType == null || coreType == null)
                FailBuild("[CartoonSurvivor] 未找到 com.qq.weixin.minigame (WeChatWASM)，请先通过 Package Manager 解析包依赖。");

            object conf = utilType.GetMethod("GetEditorConf")?.Invoke(null, null);
            if (conf == null) FailBuild("[CartoonSurvivor] 获取 MiniGameConfig 失败。");

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory();
            string outRoot = Path.Combine(projectRoot, "Builds", "WeChatMiniGame");
            Directory.CreateDirectory(outRoot);

            object projConf = conf.GetType().GetField("ProjectConf")?.GetValue(conf);
            object compOpts = conf.GetType().GetField("CompileOptions")?.GetValue(conf);
            SetField(projConf, "projectName", "CartoonSurvivor");
            string curAppId = GetField<string>(projConf, "Appid");
            if (string.IsNullOrWhiteSpace(curAppId)) SetField(projConf, "Appid", "touristappid");
            SetEnumField(projConf, "Orientation", 1); // 1 = Landscape
            SetField(projConf, "assetLoadType", 1);   // 1 = WeChat subpackage (data-package), 0 external CDN required
            SetField(projConf, "compressDataPackage", true);
            SetField(projConf, "relativeDST", "Builds/WeChatMiniGame");
            SetField(projConf, "DST", outRoot);
            SetField(projConf, "MemorySize", 256);
            SetField(projConf, "HideAfterCallMain", true);
            Texture bgTex = AssetDatabase.LoadAssetAtPath<Texture>("Assets/_Game/Resources/Art/bg_stage1.jpg");
            if (bgTex != null && bgTex.width <= 2048 && bgTex.height <= 2048)
                SetField(projConf, "bgImageSrc", "Assets/_Game/Resources/Art/bg_stage1.jpg");

            SetField(compOpts, "DevelopBuild", false);
            SetField(compOpts, "Il2CppOptimizeSize", true);
            SetField(compOpts, "showMonitorSuggestModal", false);
            SetField(compOpts, "DeleteStreamingAssets", true);
            if (conf is UnityEngine.Object uo) EditorUtility.SetDirty(uo);
            AssetDatabase.SaveAssets();

            object exportRet = coreType.GetMethod("DoExport")?.Invoke(null, new object[] { true });
            int code = exportRet != null ? Convert.ToInt32(exportRet) : -1;
            string miniDir = Path.Combine(outRoot, "minigame");
            if (code != 0 || !File.Exists(Path.Combine(miniDir, "game.json")))
                FailBuild($"[CartoonSurvivor] 微信小游戏导出失败: WXExportError={exportRet} ({code})");

            Debug.Log($"[CartoonSurvivor] 微信小游戏原生工程导出成功! 目录: {miniDir} (可直接用微信开发者工具导入运行)");
        }

        private static T GetField<T>(object obj, string name) =>
            obj?.GetType().GetField(name)?.GetValue(obj) is T v ? v : default;

        private static void SetField(object obj, string name, object val)
        {
            var f = obj?.GetType().GetField(name);
            if (f != null && (val == null || f.FieldType.IsAssignableFrom(val.GetType()))) f.SetValue(obj, val);
        }

        private static void SetEnumField(object obj, string name, int enumVal)
        {
            var f = obj?.GetType().GetField(name);
            if (f != null && f.FieldType.IsEnum) f.SetValue(obj, Enum.ToObject(f.FieldType, enumVal));
        }

        private static void FailBuild(string err)
        {
            Debug.LogError(err);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            throw new InvalidOperationException(err);
        }

        private static void PersistEnemy(EnemyConfig e, HashSet<EnemyConfig> persisted)
        {
            if (e == null || !persisted.Add(e)) return;
            string name = Sanitize(string.IsNullOrEmpty(e.id) ? e.name : e.id);
            SaveAsset(e, $"{EnemiesDir}/Enemy_{(string.IsNullOrEmpty(name) ? $"Enemy_{persisted.Count}" : name)}.asset");
        }

        private static void SaveAsset(ScriptableObject asset, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/'), leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(leaf)) AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(scenePath, true) };
            foreach (var ex in EditorBuildSettings.scenes) if (ex != null && ex.path != scenePath) scenes.Add(ex);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static string Sanitize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Asset";
            string s = raw.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }
    }
}
