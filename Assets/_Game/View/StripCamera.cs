using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Camera orthographic với 1 đơn vị world = 1 pixel màn hình, gốc (0,0) ở góc dưới-trái.
    /// Nhờ vậy toạ độ chuột (InputBridge) và toạ độ thú so sánh trực tiếp được.
    /// Nền xoá bằng màu alpha = 0 -> trong suốt khi cửa sổ đã bật DWM.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class StripCamera : MonoBehaviour
    {
        static readonly Color ClearColor = new Color(0f, 0f, 0f, 0f);
        static readonly Color DebugColor = new Color(0.05f, 0.15f, 0.25f, 0.25f);

        Camera cam;
        static StripCamera instance;

        /// <summary>Layer riêng của tấm bảng: khi dải thu nhỏ, camera chỉ vẽ layer này.</summary>
        public const int MiniLayer = 30;

        /// <summary>Thu nhỏ: chỉ vẽ tấm bảng; bình thường: vẽ mọi thứ.</summary>
        public static void SetMiniMode(bool on)
        {
            if (instance != null) instance.cam.cullingMask = on ? 1 << MiniLayer : ~0;
        }

        void Awake()
        {
            instance = this;
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ClearColor;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            WindowService.DebugSolidChanged += OnDebugSolid;
        }

        void OnDestroy() => WindowService.DebugSolidChanged -= OnDebugSolid;

        void OnDebugSolid(bool on) => cam.backgroundColor = on ? DebugColor : ClearColor;

        void LateUpdate()
        {
            cam.orthographicSize = Screen.height * 0.5f;
            // Bảng mở xuống (taskbar ở đỉnh): dải ở mép trên cửa sổ, nên dời camera xuống WorldBottom
            transform.position = new Vector3(Screen.width * 0.5f, WindowService.WorldBottom + Screen.height * 0.5f, -10f);
        }
    }
}
