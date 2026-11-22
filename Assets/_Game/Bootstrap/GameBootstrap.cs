using TaskbarMonster.Platform;
using TaskbarMonster.View;
using UnityEngine;

namespace TaskbarMonster
{
    /// <summary>Dựng toàn bộ M0 bằng code sau khi scene load, nên không phụ thuộc nội dung scene.</summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<WindowService>() != null) return;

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

            var pet = new GameObject("Pet_Placeholder", typeof(SpriteRenderer));
            pet.transform.SetParent(root.transform, false);
            pet.GetComponent<SpriteRenderer>().sprite =
                PixelSprites.Slime(new Color(0.36f, 0.81f, 0.69f), new Color(0.12f, 0.29f, 0.25f));
            pet.transform.position = new Vector3(Screen.width * 0.5f, 2f, 0f);
            pet.AddComponent<PetView>();

            Debug.Log("[Boot] Taskbar Monster M0 khởi động");
        }
    }
}
