#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GPBikesLite.EditorTools
{
    /// <summary>
    /// One-click project setup + Android APK pipeline.
    /// Menu: GP Bikes Lite / 1. Setup Scene   -> creates Portimao.unity with a GameManager
    ///       GP Bikes Lite / 2. Configure Android (APK)
    ///       GP Bikes Lite / 3. Build APK
    /// The game builds its track/bike/UI at runtime, so no prefabs/assets are needed.
    /// </summary>
    public static class BuildHelper
    {
        const string ScenePath = "Assets/GPBikesLite/Scenes/Portimao.unity";
        const string BundleId = "com.gpbikeslite.portimao";
        const string ApkPath = "build/GPBikesLite.apk"; // lowercase: game-ci artifact path on Linux

        [MenuItem("GP Bikes Lite/1. Setup Scene (Portimao)")]
        public static void SetupScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "Portimao";

            var mgrGO = new GameObject("GPBikesLite");
            mgrGO.AddComponent<GameManager>();

            // camera + event system placeholders (GameManager also safeguards these at runtime)
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.45f, 0.62f, 0.85f);
            camGO.AddComponent<AudioListener>();

            var esGO = new GameObject("EventSystem");
            esGO.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esGO.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GP Bikes Lite] Scene saved: " + ScenePath + " — press Play to test, or use menu 3 to build the APK.");
            EditorUtility.DisplayDialog("GP Bikes Lite",
                "Scene created:\n" + ScenePath + "\n\nPress Play to test the game (track builds on the first frame).\n\nNext: GP Bikes Lite → 3. Build APK", "OK");
        }

        [MenuItem("GP Bikes Lite/2. Configure Android (APK)")]
        public static void ConfigureAndroid()
        {
            PlayerSettings.companyName = "GP Bikes Lite";
            PlayerSettings.productName = "GP Bikes Lite";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, BundleId);
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.bundleVersion = "1.0";

            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            EditorUserBuildSettings.buildAppBundle = false; // APK (not AAB)

            // IL2CPP + ARM64 for a real release-quality APK
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);

            // landscape game
            PlayerSettings.defaultOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.usePlayerLog = false;

            // legacy Input (keyboard/gamepad/touch buttons) + new UI both handled
            try { PlayerSettings.activeInputHandler = ActiveInputHandler.Both; } catch { /* older/newer API differences */ }

            // graphics: OpenGLES3 is the safest broad-device choice for this title
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            AssetDatabase.SaveAssets();
            Debug.Log("[GP Bikes Lite] Android configured: " + BundleId + " (IL2CPP, ARM64, landscape, GLES3).");
        }

        [MenuItem("GP Bikes Lite/3. Build APK")]
        public static void BuildApkMenu()
        {
            BuildApkInternal(openFolderWhenDone: true);
        }

        /// <summary>CI entry point (GitHub Actions game-ci calls this).</summary>
        public static void BuildAndroidCLI()
        {
            BuildApkInternal(openFolderWhenDone: false);
        }

        static void BuildApkInternal(bool openFolderWhenDone)
        {
            if (EditorBuildSettings.scenes == null || EditorBuildSettings.scenes.Length == 0 || !File.Exists(ScenePath))
            {
                Debug.Log("[GP Bikes Lite] No scene in build settings - running Setup Scene first…");
                SetupScene();
            }
            ConfigureAndroid();

            Directory.CreateDirectory("build");
            string outPath = Path.Combine(Directory.GetCurrentDirectory(), ApkPath);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.Log("[GP Bikes Lite] APK built: " + outPath + " (" + (new FileInfo(outPath).Length / (1024f * 1024f)).ToString("F1") + " MB)");
                if (openFolderWhenDone)
                {
                    EditorUtility.DisplayDialog("GP Bikes Lite", "APK berhasil dibuat:\n" + outPath + "\n\nSalin APK ini ke HP Android (min. Android 7.0 / ARM64) lalu install.", "OK");
                    EditorUtility.RevealInFinder(outPath);
                }
            }
            else
            {
                Debug.LogError("[GP Bikes Lite] APK build FAILED: " + report.summary.result);
                EditorUtility.DisplayDialog("GP Bikes Lite",
                    "Build APK gagal. Pastikan di Unity Hub kamu sudah install:\n• Android Build Support\n• Android SDK & NDK Tools\n• OpenJDK\n\nDetail error ada di Console.", "OK");
            }
        }
    }
}
#endif
