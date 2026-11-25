using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TaskbarMonster.EditorTools
{
    /// <summary>
    /// Tự cấu hình project lần đầu mở (Player Settings cho cửa sổ trong suốt + scene Main).
    /// Chạy lại bất cứ lúc nào bằng menu Taskbar Monster > Áp dụng Project Settings.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string MarkerPath = "ProjectSettings/TaskbarMonsterSetup.done";
        const string TestBuildPath = "Builds/Test/TaskbarMonster.exe";
        const string ReleaseBuildPath = "Builds/Release/TaskbarMonster.exe";

        static ProjectSetup()
        {
            if (File.Exists(MarkerPath)) return;
            EditorApplication.delayCall += () =>
            {
                ApplyPlayerSettings();
                EnsureScene();
                File.WriteAllText(MarkerPath, "Taskbar Monster setup v1\n");
                Debug.Log("[Setup] Đã cấu hình project Taskbar Monster lần đầu.");
            };
        }

        [MenuItem("Taskbar Monster/Áp dụng Project Settings")]
        static void ApplyMenu()
        {
            ApplyPlayerSettings();
            EnsureScene();
            Debug.Log("[Setup] Đã áp dụng lại Project Settings.");
        }

        /// <summary>Bản test: có menu Debug ở icon khay và phím Ctrl+Alt+T (định nghĩa TM_DEBUG).</summary>
        [MenuItem("Taskbar Monster/Build và chạy bản test (Windows)")]
        static void BuildTest() => Build(TestBuildPath, new[] { "TM_DEBUG" }, autoRun: true);

        /// <summary>Bản phát hành: không có công cụ debug, không tua được thời gian.</summary>
        [MenuItem("Taskbar Monster/Build bản phát hành (Windows)")]
        static void BuildRelease() => Build(ReleaseBuildPath, new string[0], autoRun: false);

        static void Build(string path, string[] defines, bool autoRun)
        {
            ApplyPlayerSettings();
            if (!File.Exists(ScenePath)) EnsureScene();
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = defines,
                options = autoRun ? BuildOptions.AutoRunPlayer : BuildOptions.ShowBuiltPlayer
            });
            Debug.Log($"[Build] {report.summary.result}: {report.summary.outputPath} " +
                      $"(define: {string.Join(",", defines)}; {report.summary.totalErrors} lỗi, " +
                      $"{report.summary.totalTime.TotalSeconds:F0}s)");
        }

        [MenuItem("Taskbar Monster/Mở Player.log")]
        static void OpenPlayerLog()
        {
            var log = Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
                "AppData", "LocalLow", PlayerSettings.companyName, PlayerSettings.productName, "Player.log");
            if (File.Exists(log)) EditorUtility.RevealInFinder(log);
            else Debug.LogWarning($"[Setup] Chưa có log ở {log} (chạy bản build trước).");
        }

        static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "SonPhan";
            PlayerSettings.productName = "Taskbar Monster";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 800;
            PlayerSettings.defaultScreenHeight = 160;
            // Cho Unity theo kích thước cửa sổ khi game tự đổi cỡ (giãn dải khi mở khung).
            // Người chơi vẫn không kéo giãn được vì WindowService bỏ viền cửa sổ (WS_POPUP).
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.allowFullscreenSwitch = false;
            PlayerSettings.forceSingleInstance = true;
            // Flip model swapchain làm mất kênh alpha của cửa sổ -> nền không trong suốt được
            PlayerSettings.useFlipModelSwapchain = false;
            PlayerSettings.SplashScreen.show = false;
            // Dùng Direct3D 11: cách làm trong suốt qua DWM đã được kiểm chứng trên D3D11
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            AssetDatabase.SaveAssets();
        }

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
