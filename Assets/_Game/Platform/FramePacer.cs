using UnityEngine;
using UnityEngine.Rendering;

namespace TaskbarMonster.Platform
{
    /// <summary>
    /// Điều phối tốc độ khung hình theo tình huống: mượt khi tương tác, rẻ khi nhàn rỗi.
    ///
    ///   Active  (đang kéo, đang nhảy/rơi, chuột lại gần thú): vẽ mọi frame, đồng bộ VSync ~60–75 FPS
    ///   Idle    (thú tự sinh hoạt): ~30 FPS, cũng đồng bộ VSync để nhịp đều
    ///   Mini    (dải thu về tấm bảng nhỏ): 20 lần/s — đủ để không lỡ cú bấm chuột
    ///   Hidden  (ẩn từ icon khay / có app toàn màn hình): logic 5 lần/s
    ///
    /// Bất kỳ script nào cần mượt chỉ việc gọi RequestActive() mỗi frame; Active được giữ thêm
    /// một chút sau yêu cầu cuối để không bật/tắt liên tục.
    /// </summary>
    [DefaultExecutionOrder(1000)] // chạy sau mọi script khác để thấy hết yêu cầu trong frame
    public class FramePacer : MonoBehaviour
    {
        const float ActiveHoldSeconds = 0.6f;
        const int HiddenUpdateRate = 5;
        const int MiniUpdateRate = 20;

        public static bool Hidden { get; set; }
        public static bool Minimized { get; set; }

        static float activeUntil;

        enum Mode { None, Hidden, Mini, Idle, Active }
        Mode mode = Mode.None;

        public static void RequestActive() =>
            activeUntil = Mathf.Max(activeUntil, Time.unscaledTime + ActiveHoldSeconds);

        void LateUpdate()
        {
            Mode want = Hidden ? Mode.Hidden
                      : Time.unscaledTime < activeUntil ? Mode.Active
                      : Minimized ? Mode.Mini
                      : Mode.Idle;
            if (want == mode) return;
            mode = want;

            switch (want)
            {
                case Mode.Active:
                    // VSync cho nhịp frame đều tuyệt đối; targetFrameRate dựa vào timer của Windows nên lệch
                    QualitySettings.vSyncCount = VSyncCountFor(60);
                    Application.targetFrameRate = -1;
                    OnDemandRendering.renderFrameInterval = 1;
                    break;
                case Mode.Idle:
                    // 30 FPS nhưng khoá theo VSync: mỗi frame cách nhau đúng 2 lần quét (màn 60 Hz),
                    // nên thú đi 1 pixel/frame trông đều, không lúc nhanh lúc chậm
                    QualitySettings.vSyncCount = VSyncCountFor(30);
                    Application.targetFrameRate = -1;
                    OnDemandRendering.renderFrameInterval = 1;
                    break;
                case Mode.Hidden:
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = HiddenUpdateRate;
                    OnDemandRendering.renderFrameInterval = 1;
                    break;
                case Mode.Mini:
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = MiniUpdateRate;
                    OnDemandRendering.renderFrameInterval = 1;
                    break;
            }
        }

        /// <summary>
        /// Số lần quét màn hình giữa hai frame để FPS gần mức mong muốn nhất mà không vượt quá.
        /// Mục tiêu 60: 60 Hz -> 1, 144 Hz -> 2 (72 FPS). Mục tiêu 30: 60 Hz -> 2, 144 Hz -> 4 (36 FPS).
        /// </summary>
        static int VSyncCountFor(int targetFps)
        {
            double hz = Screen.currentResolution.refreshRateRatio.value;
            if (hz <= 1) hz = 60;
            return Mathf.Clamp((int)(hz / targetFps), 1, 4);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            activeUntil = 0f;
            Hidden = false;
            Minimized = false;
        }
    }
}
