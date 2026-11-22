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
        const string BuildPath = "Builds/Windows/TaskbarMonster.exe";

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

        [MenuItem("Taskbar Monster/Build và chạy (Windows)")]
        static void BuildAndRun()
        {
            ApplyPlayerSettings();
            if (!File.Exists(ScenePath)) EnsureScene();
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.AutoRunPlayer
            });
            Debug.Log($"[Build] {report.summary.result}: {report.summary.outputPath} " +
                      $"({report.summary.totalErrors} lỗi, {report.summary.totalTime.TotalSeconds:F0}s)");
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
            PlayerSettings.resizableWindow = false;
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
