using System;
using System.Collections.Generic;
using System.IO;
using CartoonSurvivor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CartoonSurvivor.Editor
{
    /// <summary>
    /// One-click Unity Editor tooling for generating the 5-stage urban & wasteland catalog assets,
    /// main playable scene, and WeChat Mini Game 16:9 landscape WebGL settings.
    /// </summary>
    public static class CartoonSurvivorSetupMenu
    {
        private const string DataRoot = "Assets/_Game/Data";
        private const string EnemiesDir = DataRoot + "/Enemies";
        private const string WeaponsDir = DataRoot + "/Weapons";
        private const string StagesDir = DataRoot + "/Stages";
        private const string ScenesDir = "Assets/_Game/Scenes";
        private const string CatalogAssetPath = DataRoot + "/GameCatalog.asset";
        private const string MainScenePath = ScenesDir + "/Main.unity";

        [MenuItem("CartoonSurvivor/1. 一键生成5关配置资产与主场景", false, 10)]
        public static void GenerateAssetsAndMainScene()
        {
            EnsureFolder("Assets/_Game");
            EnsureFolder(DataRoot);
            EnsureFolder(EnemiesDir);
            EnsureFolder(WeaponsDir);
            EnsureFolder(StagesDir);
            EnsureFolder(ScenesDir);

            // Refresh first so any art sprites under Assets/_Game/Resources/Art/ are imported before catalog lookup.
            AssetDatabase.Refresh();

            GameCatalog catalog = GameManager.BuildDefaultUrbanCatalog();
            if (catalog == null)
            {
                Debug.LogError("[CartoonSurvivor] GameManager.BuildDefaultUrbanCatalog() 返回为空，无法生成资产。");
                return;
            }

            // Collect and persist all EnemyConfig instances first so StageConfig references stay valid.
            HashSet<EnemyConfig> persistedEnemies = new HashSet<EnemyConfig>();
            if (catalog.enemies != null)
            {
                foreach (EnemyConfig enemy in catalog.enemies)
                {
                    PersistEnemy(enemy, persistedEnemies);
                }
            }

            if (catalog.stages != null)
            {
                foreach (StageConfig stage in catalog.stages)
                {
                    if (stage == null) continue;
                    PersistEnemy(stage.midEliteEnemy, persistedEnemies);
                    PersistEnemy(stage.bossEnemy, persistedEnemies);
                    PersistEnemy(stage.bossMinionEnemy, persistedEnemies);

                    if (stage.waves != null)
                    {
                        foreach (WaveConfig wave in stage.waves)
                        {
                            if (wave == null || wave.entries == null) continue;
                            foreach (WaveEntry entry in wave.entries)
                            {
                                if (entry != null)
                                {
                                    PersistEnemy(entry.enemy, persistedEnemies);
                                }
                            }
                        }
                    }
                }
            }

            // Persist all WeaponConfig assets.
            if (catalog.weapons != null)
            {
                foreach (WeaponConfig weapon in catalog.weapons)
                {
                    if (weapon == null) continue;
                    string fileName = SanitizeFileName(string.IsNullOrEmpty(weapon.id) ? weapon.weaponType.ToString() : weapon.id);
                    SaveScriptableAsset(weapon, $"{WeaponsDir}/Weapon_{fileName}.asset");
                }
            }

            // Persist all StageConfig assets.
            if (catalog.stages != null)
            {
                for (int i = 0; i < catalog.stages.Count; i++)
                {
                    StageConfig stage = catalog.stages[i];
                    if (stage == null) continue;
                    int idx = stage.stageIndex > 0 ? stage.stageIndex : i + 1;
                    SaveScriptableAsset(stage, $"{StagesDir}/Stage_{idx}.asset");
                }
            }

            // Persist master GameCatalog asset.
            SaveScriptableAsset(catalog, CatalogAssetPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            GameCatalog savedCatalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogAssetPath);

            // Create and save Main.unity with Main Camera + GameBootstrap wired to GameCatalog.asset.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.14f, 0.28f, 1f);
            camGo.transform.position = new Vector3(0f, -7.65f, -14.8f);
            camGo.transform.rotation = Quaternion.Euler(CameraFollow2D.StandeeTiltX, 0f, 0f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CameraFollow2D>();

            GameObject bootGo = new GameObject("GameBootstrap");
            GameBootstrap bootstrap = bootGo.AddComponent<GameBootstrap>();
            SerializedObject bootSo = new SerializedObject(bootstrap);
            SerializedProperty catalogProp = bootSo.FindProperty("gameCatalog");
            if (catalogProp != null)
            {
                catalogProp.objectReferenceValue = savedCatalog;
                bootSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.SaveScene(scene, MainScenePath);
            AddSceneToBuildSettings(MainScenePath);

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(savedCatalog);

            Debug.Log($"[CartoonSurvivor] 已生成 {persistedEnemies.Count} 个敌人配置、{(catalog.weapons != null ? catalog.weapons.Count : 0)} 把武器、{(catalog.stages != null ? catalog.stages.Count : 0)} 个关卡配置与主场景 {MainScenePath}，可直接点击 Play 运行!");
        }

        [MenuItem("CartoonSurvivor/2. 应用微信小游戏横屏与裁剪设置", false, 20)]
        public static void ApplyWeChatMiniGameSettings()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = true;

            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetIl2CppCompilerConfiguration(BuildTargetGroup.WebGL, Il2CppCompilerConfiguration.Master);
            PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;

            AssetDatabase.SaveAssets();

            Debug.Log(
                "[CartoonSurvivor] 已应用微信小游戏 16:9 横屏与 WebGL 极限瘦身设置：\n" +
                "- Orientation: LandscapeLeft/Right（禁用竖屏）\n" +
                "- WebGL Resolution: 1280x720, WASM + Brotli (decompressionFallback=false), ManagedStrippingLevel.High, IL2CPP OptimizeSize + Master\n" +
                "- 导出提示：安装微信小游戏转换插件后，在 WebGL Scripting Define Symbols 添加 WEIXINMINIGAME，并参考 WeChatConfig/game.json.template 检查横屏与分包配置。");
        }

        [MenuItem("CartoonSurvivor/3. 构建 WebGL 本地试玩包", false, 30)]
        public static void BuildWebGLPreview()
        {
            GameCatalog existingCatalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogAssetPath);
            bool needRegen = !File.Exists(MainScenePath) ||
                             existingCatalog == null ||
                             existingCatalog.stages == null ||
                             existingCatalog.stages.Count < SaveData.MaxStageCount;
            if (!needRegen)
            {
                for (int i = 0; i < existingCatalog.stages.Count; i++)
                {
                    StageConfig st = existingCatalog.stages[i];
                    if (st == null || st.waves == null || st.waves.Count < 15 || (i == 0 && st.clearGoldReward != 110))
                    {
                        needRegen = true;
                        break;
                    }
                }
            }
            if (needRegen)
            {
                GenerateAssetsAndMainScene();
            }

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory();
            string outputPath = Path.Combine(projectRoot, "Builds", "WebGL");
            Directory.CreateDirectory(outputPath);

            BuildReport report = null;
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;

                BuildPlayerOptions buildOptions = new BuildPlayerOptions
                {
                    scenes = new[] { MainScenePath },
                    locationPathName = outputPath,
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None
                };

                report = BuildPipeline.BuildPlayer(buildOptions);
            }
            finally
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.decompressionFallback = false;
                AssetDatabase.SaveAssets();
            }

            BuildSummary summary = report != null ? report.summary : default;
            double totalMb = summary.totalSize / (1024.0 * 1024.0);
            Debug.Log(
                $"[CartoonSurvivor] WebGL 本地试玩包构建结果: {summary.result} | 输出目录: {outputPath} | " +
                $"总大小: {totalMb:F2} MB ({summary.totalSize} bytes) | 错误: {summary.totalErrors} | 警告: {summary.totalWarnings} | 耗时: {summary.totalTime}");

            if (report == null || summary.result != BuildResult.Succeeded)
            {
                string errMsg = $"[CartoonSurvivor] WebGL 构建失败: result={summary.result}, errors={summary.totalErrors}";
                Debug.LogError(errMsg);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
                else
                {
                    throw new InvalidOperationException(errMsg);
                }
            }
        }

        private static void PersistEnemy(EnemyConfig enemy, HashSet<EnemyConfig> persisted)
        {
            if (enemy == null || !persisted.Add(enemy))
            {
                return;
            }

            string fileName = SanitizeFileName(string.IsNullOrEmpty(enemy.id) ? enemy.name : enemy.id);
            if (string.IsNullOrEmpty(fileName))
            {
                fileName = $"Enemy_{persisted.Count}";
            }

            SaveScriptableAsset(enemy, $"{EnemiesDir}/Enemy_{fileName}.asset");
        }

        private static void SaveScriptableAsset(ScriptableObject asset, string assetPath)
        {
            if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(assetPath) != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }
            AssetDatabase.CreateAsset(asset, assetPath);
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string folderName = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }

            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(folderName))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(scenePath, true)
            };

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing != null && existing.path != scenePath)
                {
                    scenes.Add(existing);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "Asset";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            string cleaned = raw.Trim();
            foreach (char c in invalid)
            {
                cleaned = cleaned.Replace(c, '_');
            }
            return cleaned.Replace(' ', '_');
        }
    }
}
