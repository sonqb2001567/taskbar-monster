using TaskbarMonster.Platform;
using TaskbarMonster.View;
using UnityEngine;

namespace TaskbarMonster
{
    /// <summary>Dựng toàn bộ game bằng code sau khi scene load, nên không phụ thuộc nội dung scene.</summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<GameController>() != null) return;

            Application.runInBackground = true;

            // Tắt camera có sẵn trong scene (nếu có) để chỉ còn StripCamera
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                c.gameObject.SetActive(false);

            var root = new GameObject("GameRoot");
            Object.DontDestroyOnLoad(root);
            root.AddComponent<InputBridge>();
            root.AddComponent<WindowService>();
            root.AddComponent<FramePacer>();

            var camGo = new GameObject("StripCamera", typeof(Camera), typeof(StripCamera));
            camGo.transform.SetParent(root.transform, false);

            root.AddComponent<GameController>();
            Debug.Log("[Boot] Taskbar Monster khởi động");
        }
    }
}
