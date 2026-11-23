#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
#define TM_NATIVE
#endif
using System;
using System.Collections;
using UnityEngine;

namespace TaskbarMonster.Platform
{
    /// <summary>
    /// Biến cửa sổ Unity thành một dải trong suốt, luôn trên cùng, nằm sát taskbar.
    /// Chỗ có thú thì nhận chuột; chỗ trống thì click xuyên xuống desktop / app phía sau.
    /// Chỉ hoạt động trong bản build Windows; trong Editor chỉ log một dòng.
    ///
    /// Phím tắt (đọc toàn cục, không cần focus):
    ///   Ctrl + Alt + Q : thoát game (dự phòng; cách chính là icon ở khay hệ thống)
    ///   Ctrl + Alt + D : bật/tắt nền xanh mờ để nhìn thấy vùng dải (debug)
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class WindowService : MonoBehaviour
    {
        [Tooltip("Chiều cao dải game, pixel vật lý. 0 = tự tính theo DPI (40 pixel ảnh)")]
        public int stripHeight = 0;

        [Tooltip("Bao lâu kiểm tra lại vị trí taskbar và app toàn màn hình (giây)")]
        public float recheckInterval = 2f;

        public static IntPtr Hwnd { get; private set; }

        /// <summary>Dải đã có kích thước thật (lần đặt vị trí đầu tiên đã xong).</summary>
        public static bool Ready { get; private set; }
        public static bool DebugSolid { get; private set; }
        public static event Action<bool> DebugSolidChanged;

        static void SetDebugSolid(bool on)
        {
            DebugSolid = on;
            DebugSolidChanged?.Invoke(on);
        }

#if TM_NATIVE
        Win32.RECT currentStrip;
        uint baseExStyle;
        bool clickThrough;
        bool fullscreenBusy;   // có app toàn màn hình
        bool userHidden;       // người chơi bấm "Ẩn thú" ở icon khay
        bool visible = true;
        bool busyApplying;
        bool prevQ, prevD;
        float nextCheck;

        IEnumerator Start()
        {
            Hwnd = Win32.FindUnityWindow();
            if (Hwnd == IntPtr.Zero)
            {
                Debug.LogError("[Window] Không tìm thấy cửa sổ UnityWndClass của process này");
                Ready = true; // vẫn cho game chạy, chỉ là không có dải trong suốt
                yield break;
            }
            Debug.Log($"[Window] hwnd=0x{Hwnd.ToInt64():X}, Screen.dpi={Screen.dpi}");
            TrayIcon.Start("Taskbar Monster");
            yield return ApplyStrip(force: true);
        }

        IEnumerator ApplyStrip(bool force)
        {
            int height = stripHeight > 0 ? stripHeight : PixelGrid.StripArtHeight * PixelGrid.Scale;
            var strip = TaskbarLocator.GetStripRect(height, out string reason);
            if (!force && strip.Equals(currentStrip)) yield break;
            busyApplying = true;
            currentStrip = strip;
            Debug.Log($"[Window] Dải {strip} ({reason})");

            // 1. Để Unity tự đổi kích thước backbuffer trước (hàm này có thể đặt lại viền cửa sổ)
            Screen.SetResolution(strip.Width, strip.Height, FullScreenMode.Windowed);
            yield return null;
            yield return null;

            // 2. Bỏ viền + thanh tiêu đề
            Win32.SetStyle(Hwnd, Win32.WS_POPUP | Win32.WS_VISIBLE);

            // 3. Ẩn khỏi taskbar/Alt-Tab, không lấy focus; bắt đầu ở trạng thái click xuyên qua
            baseExStyle = Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TOPMOST;
            clickThrough = false;
            SetClickThrough(true);

            // 4. Nền trong suốt theo kênh alpha của camera (camera xoá nền bằng màu alpha = 0)
            var margins = new Win32.MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            Win32.DwmExtendFrameIntoClientArea(Hwnd, ref margins);

            // 5. Đặt vị trí và luôn nằm trên cùng
            Win32.SetWindowPos(Hwnd, Win32.HWND_TOPMOST, strip.Left, strip.Top, strip.Width, strip.Height,
                Win32.SWP_NOACTIVATE | Win32.SWP_FRAMECHANGED | Win32.SWP_SHOWWINDOW);

            yield return null;
            Debug.Log($"[Window] Unity Screen = {Screen.width}x{Screen.height}");
            busyApplying = false;
            Ready = true;
        }

        void SetClickThrough(bool through)
        {
            if (through == clickThrough) return;
            clickThrough = through;
            uint ex = baseExStyle | (through ? Win32.WS_EX_LAYERED | Win32.WS_EX_TRANSPARENT : 0u);
            Win32.SetExStyle(Hwnd, ex);
        }

        void Update()
        {
            HandleHotkeys();
            HandleTrayCommands();
            if (Hwnd == IntPtr.Zero || busyApplying) return;

            bool solid = DebugSolid || HitRegistry.IsCaptured || HitRegistry.HitAny(InputBridge.Position);
            SetClickThrough(!solid);

            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + recheckInterval;
                UpdateFullscreenHide();
                if (visible) StartCoroutine(ApplyStrip(force: false));
            }
        }

        /// <summary>Ẩn dải khi có game / video / trình chiếu toàn màn hình.</summary>
        void UpdateFullscreenHide()
        {
            fullscreenBusy = Win32.SHQueryUserNotificationState(out int state) == 0
                             && (state == Win32.QUNS_BUSY
                                 || state == Win32.QUNS_RUNNING_D3D_FULL_SCREEN
                                 || state == Win32.QUNS_PRESENTATION_MODE);
            ApplyVisibility();
        }

        void HandleTrayCommands()
        {
            while (TrayIcon.Commands.TryDequeue(out var cmd))
            {
                if (cmd == TrayCommand.Quit)
                {
                    Debug.Log("[Window] Thoát từ icon khay");
                    Application.Quit();
                }
                else
                {
                    userHidden = !userHidden;
                    TrayIcon.PetsHidden = userHidden;
                    ApplyVisibility();
                }
            }
        }

        /// <summary>
        /// Ẩn/hiện cửa sổ. Ẩn không có nghĩa là dừng game: thú vẫn sống, chỉ không vẽ ra màn hình,
        /// nên hạ FPS xuống thấp để tiết kiệm pin.
        /// </summary>
        void ApplyVisibility()
        {
            if (Hwnd == IntPtr.Zero) return;
            bool show = !fullscreenBusy && !userHidden;
            if (show == visible) return;
            visible = show;
            Win32.ShowWindow(Hwnd, show ? Win32.SW_SHOWNOACTIVATE : Win32.SW_HIDE);
            if (show)
                Win32.SetWindowPos(Hwnd, Win32.HWND_TOPMOST, 0, 0, 0, 0,
                    Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            FramePacer.Hidden = !show;
            Debug.Log($"[Window] {(show ? "Hiện" : "Ẩn")} dải (toàn màn hình={fullscreenBusy}, người chơi ẩn={userHidden})");
        }

        void OnApplicationQuit() => TrayIcon.Stop();

        void HandleHotkeys()
        {
            bool ctrlAlt = Win32.IsKeyDown(Win32.VK_CONTROL) && Win32.IsKeyDown(Win32.VK_MENU);
            bool q = ctrlAlt && Win32.IsKeyDown('Q');
            bool d = ctrlAlt && Win32.IsKeyDown('D');
            if (q && !prevQ)
            {
                Debug.Log("[Window] Ctrl+Alt+Q -> thoát");
                Application.Quit();
            }
            if (d && !prevD) SetDebugSolid(!DebugSolid);
            prevQ = q;
            prevD = d;
        }
#else
        void Start()
        {
            Ready = true;
            Debug.Log("[Window] Đang chạy trong Editor: bỏ qua cửa sổ trong suốt. " +
                      "Dùng menu Taskbar Monster > Build và chạy (Windows) để test M0.");
        }
#endif
    }
}
