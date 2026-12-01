#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
#define TM_NATIVE
#endif
using System;
using System.Collections;
using UnityEngine;

namespace TaskbarMonster.Platform
{
    /// <summary>Người chơi chọn chỗ đặt dải (Cài đặt). Tự động = bám theo taskbar.</summary>
    public enum StripPlacement { Auto = 0, Bottom = 1, Top = 2 }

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

        /// <summary>Lệnh từ menu khay mà WindowService không tự xử lý (các lệnh Debug).</summary>
        public static event Action<TrayCommand> TrayCommandReceived;

        static void RaiseTrayCommand(TrayCommand cmd) => TrayCommandReceived?.Invoke(cmd);

        /// <summary>Chiều cao dải bình thường (pixel màn hình).</summary>
        public static int BaseHeight => PixelGrid.StripArtHeight * PixelGrid.Scale;

        /// <summary>
        /// Chiều cao cửa sổ giao diện cần (pixel màn hình), đặt một lần lúc khởi động. Lớn hơn
        /// BaseHeight thì cửa sổ cao hơn dải, phần thêm phía trên dùng để vẽ khung (quầy trứng,
        /// thông tin thú); khi không có khung thì phần đó trong suốt và click xuyên qua.
        /// 0 = chiều cao bình thường.
        /// </summary>
        public static int RequestedHeight { get; set; }

        static WindowService instance;

        /// <summary>
        /// Dải nằm ở mép TRÊN cửa sổ và các bảng mở xuống dưới (taskbar ở đỉnh màn hình). Toạ độ
        /// world không đổi (dải vẫn ở y 0..BaseHeight); camera và chuột dịch theo WorldBottom.
        /// </summary>
        public static bool OpensDown { get; private set; }

        /// <summary>Toạ độ world của mép dưới cửa sổ: 0 khi bảng mở lên, âm khi bảng mở xuống.</summary>
        public static float WorldBottom => OpensDown ? BaseHeight - Screen.height : 0f;

        /// <summary>Số màn hình (để Cài đặt hiện lựa chọn màn hình).</summary>
        public static int MonitorCount { get; private set; } = 1;

        static StripPlacement placement;
        static int monitorIndex = -1;

        /// <summary>Đổi chỗ đặt dải / màn hình (từ Cài đặt). Áp dụng ngay ở lần kiểm tra kế tiếp.</summary>
        public static void SetPlacement(StripPlacement where, int monitor)
        {
            if (where == placement && monitor == monitorIndex) return;
            placement = where;
            monitorIndex = monitor;
            relayoutRequested = true;
        }

        static bool relayoutRequested;

        /// <summary>Báo cho menu icon khay biết Chế độ tập trung đang bật (để hiện dấu tích).</summary>
        public static void SetFocusModeMark(bool on)
        {
#if TM_NATIVE
            TrayIcon.FocusMode = on;
#endif
        }

        /// <summary>
        /// Bật khi cần gõ phím (ô đổi tên): cửa sổ tạm được nhận focus bàn phím. Tắt thì trả focus
        /// về cửa sổ đang dùng trước đó. Bình thường cửa sổ game không bao giờ lấy focus.
        /// </summary>
        public static void SetKeyboardFocus(bool on)
        {
#if TM_NATIVE
            if (instance != null) instance.ApplyKeyboardFocus(on);
#else
            if (instance == null) return; // Editor: Game view tự nhận phím khi được click
#endif
        }

        static void SetDebugSolid(bool on)
        {
            DebugSolid = on;
            DebugSolidChanged?.Invoke(on);
        }

        void Awake() => instance = this;

#if TM_NATIVE
        Win32.RECT currentStrip;
        uint baseExStyle;
        bool keyboardFocus;
        IntPtr previousForeground;
        bool clickThrough;
        bool fullscreenBusy;   // có app toàn màn hình
        bool userHidden;       // người chơi bấm "Ẩn thú" ở icon khay
        bool visible = true;
        bool busyApplying;
        bool firstApplyDone;
        int guardLogs;
        bool prevQ, prevD;
        float nextCheck;
        float nextAutoHideCheck;
        bool autoHide;         // taskbar tự ẩn: kiểm tra 10 lần/giây để trượt theo
        string lastReason;
        const float AutoHideCheckInterval = 0.1f;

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
            yield return ApplyStrip(ComputeLayout());
        }

        int WantedHeight => Mathf.Max(stripHeight > 0 ? stripHeight : BaseHeight, RequestedHeight);

        StripLayout ComputeLayout()
        {
            var lay = TaskbarLocator.Compute(WantedHeight, placement, monitorIndex);
            MonitorCount = Mathf.Max(1, TaskbarLocator.MonitorCount);
            autoHide = lay.AutoHide;
            return lay;
        }

        /// <summary>
        /// Kiểm tra lại chỗ đặt dải. Chỉ dời chỗ (cùng kích thước) thì gọi SetWindowPos ngay — đủ
        /// nhanh để trượt theo taskbar tự ẩn; đổi kích thước thì chạy lại cả quy trình ApplyStrip.
        /// </summary>
        void CheckLayout()
        {
            var lay = ComputeLayout();
            if (lay.Window.Equals(currentStrip) && lay.OpensDown == OpensDown) return;
            if (firstApplyDone && lay.Window.Width == currentStrip.Width && lay.Window.Height == currentStrip.Height)
            {
                currentStrip = lay.Window;
                OpensDown = lay.OpensDown;
                Win32.SetWindowPos(Hwnd, Win32.HWND_TOPMOST, currentStrip.Left, currentStrip.Top,
                    currentStrip.Width, currentStrip.Height, Win32.SWP_NOACTIVATE);
                if (lay.Reason != lastReason && !lay.AutoHide) Debug.Log($"[Window] Dời dải {currentStrip} ({lay.Reason})");
                lastReason = lay.Reason;
                return;
            }
            StartCoroutine(ApplyStrip(lay));
        }

        IEnumerator ApplyStrip(StripLayout lay)
        {
            var strip = lay.Window;
            busyApplying = true;
            currentStrip = strip;
            OpensDown = lay.OpensDown;
            lastReason = lay.Reason;
            Debug.Log($"[Window] Dải {strip} ({lay.Reason})");

            // 1. Lần đầu: để Unity tự đổi kích thước backbuffer (hàm này có thể đặt lại viền cửa sổ).
            //    Các lần sau KHÔNG gọi nữa: Unity áp dụng SetResolution trễ vài frame và giữ nguyên
            //    mép trên khi đổi cỡ, nên sẽ kéo cửa sổ trượt xuống trùm taskbar. Chỉ cần SetWindowPos,
            //    Unity tự theo kích thước cửa sổ mới.
            if (!firstApplyDone)
            {
                Screen.SetResolution(strip.Width, strip.Height, FullScreenMode.Windowed);
                yield return null;
                yield return null;
            }

            // 2. Bỏ viền + thanh tiêu đề
            Win32.SetStyle(Hwnd, Win32.WS_POPUP | Win32.WS_VISIBLE);

            // 3. Ẩn khỏi taskbar/Alt-Tab, không lấy focus; bắt đầu ở trạng thái click xuyên qua
            baseExStyle = ExStyleBase();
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
            firstApplyDone = true;
            Ready = true;
        }

        uint ExStyleBase() =>
            Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_TOPMOST | (keyboardFocus ? 0u : Win32.WS_EX_NOACTIVATE);

        void ApplyKeyboardFocus(bool on)
        {
            if (Hwnd == IntPtr.Zero || on == keyboardFocus) return;
            keyboardFocus = on;
            baseExStyle = ExStyleBase();
            bool through = clickThrough;
            clickThrough = !through;   // ép ghi lại kiểu cửa sổ với baseExStyle mới
            SetClickThrough(through);

            if (on)
            {
                previousForeground = Win32.GetForegroundWindow();
                Win32.SetForegroundWindow(Hwnd);
            }
            else if (Win32.GetForegroundWindow() == Hwnd   // người chơi chưa tự chuyển sang app khác
                     && previousForeground != IntPtr.Zero && previousForeground != Hwnd && Win32.IsWindow(previousForeground))
            {
                Win32.SetForegroundWindow(previousForeground);
            }
            Debug.Log($"[Window] Focus bàn phím: {(on ? "bật" : "tắt")}");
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

            bool solid = DebugSolid || keyboardFocus || HitRegistry.IsCaptured || HitRegistry.HitAny(InputBridge.Position);
            SetClickThrough(!solid);

            // Giao diện cần dải cao hơn / thấp lại, người chơi đổi chỗ đặt, hoặc Windows báo vùng làm việc /
            // màn hình / taskbar thay đổi: đặt lại ngay, không chờ lần kiểm tra định kỳ
            if (visible && (WantedHeight != currentStrip.Height || relayoutRequested || TrayIcon.LayoutChanged))
            {
                relayoutRequested = false;
                TrayIcon.LayoutChanged = false;
                CheckLayout();
                return;
            }

            // Chốt canh: có gì đó (thường là chính Unity) dời / đổi cỡ cửa sổ thì đặt lại ngay
            if (visible && Win32.GetWindowRect(Hwnd, out var actual) && !actual.Equals(currentStrip))
            {
                if (guardLogs++ < 5) Debug.Log($"[Window] Cửa sổ bị lệch {actual}, đặt lại {currentStrip}");
                Win32.SetWindowPos(Hwnd, Win32.HWND_TOPMOST, currentStrip.Left, currentStrip.Top,
                    currentStrip.Width, currentStrip.Height, Win32.SWP_NOACTIVATE);
            }

            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + recheckInterval;
                UpdateFullscreenHide();
                if (visible) CheckLayout();
            }
            else if (visible && autoHide && Time.unscaledTime >= nextAutoHideCheck)
            {
                nextAutoHideCheck = Time.unscaledTime + AutoHideCheckInterval;
                CheckLayout(); // taskbar tự ẩn đang trượt: dải trượt theo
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
                else if (cmd == TrayCommand.ToggleVisible)
                {
                    userHidden = !userHidden;
                    TrayIcon.PetsHidden = userHidden;
                    ApplyVisibility();
                }
                else
                {
                    // Mở quầy trứng khi đang ẩn thú thì hiện lại dải trước
                    if (cmd == TrayCommand.OpenEggShop && userHidden)
                    {
                        userHidden = false;
                        TrayIcon.PetsHidden = false;
                        ApplyVisibility();
                    }
                    RaiseTrayCommand(cmd);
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
