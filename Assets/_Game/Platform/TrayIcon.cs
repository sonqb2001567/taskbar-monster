#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;
using AOT;
using UnityEngine;

namespace TaskbarMonster.Platform
{
    /// <summary>
    /// Icon ở khay hệ thống (vùng "hidden icons" cạnh đồng hồ).
    /// Click trái: ẩn/hiện thú. Click phải: menu Ẩn/Hiện + Thoát.
    /// Bản build test (TM_DEBUG) có thêm menu con "Debug".
    ///
    /// Vì sao cần thread riêng: icon khay báo sự kiện chuột bằng window message, mà Unity không
    /// cho mình can thiệp vào vòng xử lý message của cửa sổ chính. Nên mình tạo một cửa sổ ẩn
    /// trên thread riêng, có message loop riêng. Thread này KHÔNG gọi API Unity (trừ Debug.Log,
    /// vốn an toàn đa luồng); nó chỉ đẩy lệnh vào hàng đợi để main thread (WindowService) xử lý.
    /// </summary>
    internal static class TrayIcon
    {
        public static readonly ConcurrentQueue<TrayCommand> Commands = new();
        /// <summary>Main thread ghi, thread tray đọc để đặt nhãn menu.</summary>
        public static volatile bool PetsHidden;
        /// <summary>Tốc độ thời gian hiện tại, để đánh dấu trong menu Debug.</summary>
        public static volatile int DebugSpeed = 1;
        /// <summary>Chế độ tập trung đang bật (để đánh dấu tích trong menu).</summary>
        public static volatile bool FocusMode;
        /// <summary>
        /// Windows báo vùng làm việc / độ phân giải / taskbar thay đổi (WM_SETTINGCHANGE, WM_DISPLAYCHANGE,
        /// Explorer khởi động lại). Thread tray bật, WindowService đọc rồi tắt và đặt lại dải ngay.
        /// </summary>
        public static volatile bool LayoutChanged;

        const string ClassName = "TaskbarMonsterTrayWnd";
        const uint WM_NULL = 0x0000, WM_DESTROY = 0x0002, WM_CLOSE = 0x0010;
        const uint WM_SETTINGCHANGE = 0x001A, WM_DISPLAYCHANGE = 0x007E;
        const uint WM_LBUTTONUP = 0x0202, WM_RBUTTONUP = 0x0205;
        const uint WM_APP_TRAY = 0x8001; // WM_APP + 1: message icon khay gửi về
        const uint NIM_ADD = 0, NIM_DELETE = 2;
        const uint NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4;
        const uint MF_STRING = 0x0, MF_CHECKED = 0x8, MF_POPUP = 0x10, MF_SEPARATOR = 0x800;
        const uint MB_YESNO = 0x4, MB_ICONWARNING = 0x30, MB_SETFOREGROUND = 0x10000, MB_TOPMOST = 0x40000;
        const int IDYES = 6;
        const uint TPM_RIGHTBUTTON = 0x2, TPM_BOTTOMALIGN = 0x20, TPM_NONOTIFY = 0x80, TPM_RETURNCMD = 0x100;
        const uint ID_TOGGLE = 1, ID_QUIT = 2, ID_EGG_SHOP = 3, ID_QUESTS = 4, ID_CATALOG = 5, ID_SETTINGS = 6, ID_FOCUS = 7, ID_GUIDE = 8, ID_TOYS = 9;
        const uint ID_ADD_RARE = 16, ID_REROLL = 17, ID_SHOP = 18, ID_ADD_COINS = 19;
        const uint ID_RESET = 10, ID_SKIP_HOUR = 11, ID_HUNGRY = 12, ID_SPEED1 = 13, ID_SPEED60 = 14, ID_SPEED600 = 15;
        static readonly IntPtr IDI_APPLICATION = new IntPtr(32512);

        static Thread thread;
        static volatile IntPtr trayHwnd;
        static IntPtr icon;
        static uint taskbarCreatedMsg;
        static string tooltip;
        static readonly WndProcDelegate s_wndProc = WndProc; // giữ delegate sống suốt vòng đời

        public static void Start(string tip)
        {
            if (thread != null) return;
            tooltip = tip;
            string exe = null;
            try { exe = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName; }
            catch (Exception e) { Debug.LogWarning($"[Tray] Không lấy được đường dẫn exe: {e.Message}"); }

            thread = new Thread(() => Run(exe)) { IsBackground = true, Name = "TrayIcon" };
            thread.Start();
        }

        /// <summary>Gỡ icon khi thoát; nếu không, icon "ma" còn nằm trong khay tới khi rê chuột qua.</summary>
        public static void Stop()
        {
            if (thread == null) return;
            if (trayHwnd != IntPtr.Zero) PostMessage(trayHwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            thread.Join(500);
            thread = null;
        }

        static void Run(string exePath)
        {
            try
            {
                IntPtr hInst = GetModuleHandle(null);
                var wc = new WNDCLASSEX
                {
                    cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                    lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProc),
                    hInstance = hInst,
                    lpszClassName = ClassName
                };
                RegisterClassEx(ref wc);

                // Cửa sổ top-level không bao giờ hiện (không có WS_VISIBLE): chỉ để nhận message.
                // Không dùng message-only window vì loại đó không nhận được "TaskbarCreated".
                trayHwnd = CreateWindowEx(0, ClassName, "Taskbar Monster Tray", 0, 0, 0, 0, 0,
                    IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
                if (trayHwnd == IntPtr.Zero)
                {
                    Debug.LogError($"[Tray] CreateWindowEx lỗi {Marshal.GetLastWin32Error()}");
                    return;
                }

                // Explorer khởi động lại sẽ broadcast message này -> phải thêm lại icon
                taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");

                // Dùng icon của file exe (đổi trong Player Settings > Icon); lỗi thì dùng icon mặc định
                icon = exePath != null ? ExtractIcon(hInst, exePath, 0) : IntPtr.Zero;
                if (icon == IntPtr.Zero || icon == new IntPtr(1)) icon = LoadIcon(IntPtr.Zero, IDI_APPLICATION);

                bool added = AddIcon();
                Debug.Log($"[Tray] Icon khay: {(added ? "đã thêm" : "thêm thất bại")}");

                while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
                {
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                trayHwnd = IntPtr.Zero;
            }
        }

        [MonoPInvokeCallback(typeof(WndProcDelegate))] // cần cho IL2CPP
        static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_APP_TRAY)
            {
                uint mouse = (uint)(lParam.ToInt64() & 0xFFFF);
                if (mouse == WM_LBUTTONUP) Commands.Enqueue(TrayCommand.ToggleVisible);
                else if (mouse == WM_RBUTTONUP) ShowMenu(hWnd);
                return IntPtr.Zero;
            }
            if (taskbarCreatedMsg != 0 && msg == taskbarCreatedMsg)
            {
                AddIcon();            // Explorer khởi động lại: gắn lại icon khay
                LayoutChanged = true; // taskbar mới có thể nằm chỗ khác
                return IntPtr.Zero;
            }
            if (msg == WM_SETTINGCHANGE || msg == WM_DISPLAYCHANGE)
                LayoutChanged = true; // vẫn để DefWindowProc xử lý tiếp
            if (msg == WM_CLOSE)
            {
                RemoveIcon();
                DestroyWindow(hWnd);
                return IntPtr.Zero;
            }
            if (msg == WM_DESTROY)
            {
                PostQuitMessage(0);
                return IntPtr.Zero;
            }
            return DefWindowProc(hWnd, msg, wParam, lParam);
        }

        static void ShowMenu(IntPtr hWnd)
        {
            IntPtr menu = CreatePopupMenu();
            AppendMenu(menu, MF_STRING, new UIntPtr(ID_QUESTS), "Nhiệm vụ ngày");
            AppendMenu(menu, MF_STRING, new UIntPtr(ID_CATALOG), "Sổ tay");
            AppendMenu(menu, MF_STRING, new UIntPtr(ID_EGG_SHOP), "Quầy trứng");
            AppendMenu(menu, MF_STRING, new UIntPtr(ID_SHOP), "Cửa hàng");
            AppendMenu(menu, MF_STRING, new UIntPtr(ID_TOYS), "Khay đồ chơi");
            AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
            AppendMenu(menu, MF_STRING | (FocusMode ? MF_CHECKED : 0u), new UIntPtr(ID_FOCUS), "Chế độ tập trung");
            AppendMenu(menu, MF_STRING, new UIntPtr(ID_SETTINGS), "Cài đặt");
            AppendMenu(menu, MF_STRING, new UIntPtr(ID_GUIDE), "Hướng dẫn");
            AppendMenu(menu, MF_STRING, new UIntPtr(ID_TOGGLE), PetsHidden ? "Hiện thú" : "Ẩn thú");
#if TM_DEBUG
            IntPtr debug = CreatePopupMenu();
            AppendMenu(debug, MF_STRING, new UIntPtr(ID_RESET), "Bắt đầu lại từ trứng…");
            AppendMenu(debug, MF_STRING, new UIntPtr(ID_SKIP_HOUR), "Tua 1 giờ chơi");
            AppendMenu(debug, MF_STRING, new UIntPtr(ID_HUNGRY), "Làm thú đói ngay");
            AppendMenu(debug, MF_STRING, new UIntPtr(ID_ADD_RARE), "Thêm 3 thức ăn hiếm");
            AppendMenu(debug, MF_STRING, new UIntPtr(ID_ADD_COINS), "Thêm 100 xu");
            AppendMenu(debug, MF_STRING, new UIntPtr(ID_REROLL), "Đổi bộ nhiệm vụ hôm nay");
            AppendMenu(debug, MF_SEPARATOR, UIntPtr.Zero, null);
            int speed = DebugSpeed;
            AppendMenu(debug, MF_STRING | (speed == 1 ? MF_CHECKED : 0u), new UIntPtr(ID_SPEED1), "Tốc độ x1");
            AppendMenu(debug, MF_STRING | (speed == 60 ? MF_CHECKED : 0u), new UIntPtr(ID_SPEED60), "Tốc độ x60");
            AppendMenu(debug, MF_STRING | (speed == 600 ? MF_CHECKED : 0u), new UIntPtr(ID_SPEED600), "Tốc độ x600");
            AppendMenu(menu, MF_POPUP, new UIntPtr((ulong)debug.ToInt64()), "Debug"); // menu cha sẽ huỷ luôn menu con
#endif
            AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
            AppendMenu(menu, MF_STRING, new UIntPtr(ID_QUIT), "Thoát Taskbar Monster");

            Win32.GetCursorPos(out var p);
            // Bắt buộc theo tài liệu Win32: thiếu dòng này thì menu không tự đóng khi click ra ngoài
            SetForegroundWindow(hWnd);
            uint cmd = (uint)TrackPopupMenu(menu, TPM_RIGHTBUTTON | TPM_BOTTOMALIGN | TPM_NONOTIFY | TPM_RETURNCMD,
                p.X, p.Y, 0, hWnd, IntPtr.Zero);
            PostMessage(hWnd, WM_NULL, IntPtr.Zero, IntPtr.Zero);
            DestroyMenu(menu);

            switch (cmd)
            {
                case ID_TOGGLE: Commands.Enqueue(TrayCommand.ToggleVisible); break;
                case ID_QUIT: Commands.Enqueue(TrayCommand.Quit); break;
                case ID_EGG_SHOP: Commands.Enqueue(TrayCommand.OpenEggShop); break;
                case ID_QUESTS: Commands.Enqueue(TrayCommand.OpenQuests); break;
                case ID_CATALOG: Commands.Enqueue(TrayCommand.OpenCatalog); break;
                case ID_SETTINGS: Commands.Enqueue(TrayCommand.OpenSettings); break;
                case ID_GUIDE: Commands.Enqueue(TrayCommand.OpenGuide); break;
                case ID_TOYS: Commands.Enqueue(TrayCommand.OpenToyTray); break;
                case ID_SHOP: Commands.Enqueue(TrayCommand.OpenShop); break;
                case ID_FOCUS: Commands.Enqueue(TrayCommand.ToggleFocus); break;
                case ID_ADD_RARE: Commands.Enqueue(TrayCommand.DebugAddRareFood); break;
                case ID_ADD_COINS: Commands.Enqueue(TrayCommand.DebugAddCoins); break;
                case ID_REROLL: Commands.Enqueue(TrayCommand.DebugRerollQuests); break;
                case ID_RESET:
                    if (MessageBox(hWnd, "Xoá thú hiện tại và bắt đầu lại từ một quả trứng?",
                            "Taskbar Monster (debug)", MB_YESNO | MB_ICONWARNING | MB_SETFOREGROUND | MB_TOPMOST) == IDYES)
                        Commands.Enqueue(TrayCommand.DebugResetToEgg);
                    break;
                case ID_SKIP_HOUR: Commands.Enqueue(TrayCommand.DebugSkipHour); break;
                case ID_HUNGRY: Commands.Enqueue(TrayCommand.DebugMakeHungry); break;
                case ID_SPEED1: Commands.Enqueue(TrayCommand.DebugSpeed1); break;
                case ID_SPEED60: Commands.Enqueue(TrayCommand.DebugSpeed60); break;
                case ID_SPEED600: Commands.Enqueue(TrayCommand.DebugSpeed600); break;
            }
        }

        static NOTIFYICONDATA MakeData(uint flags) => new NOTIFYICONDATA
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = trayHwnd,
            uID = 1,
            uFlags = flags,
            uCallbackMessage = WM_APP_TRAY,
            hIcon = icon,
            szTip = tooltip ?? "",
            szInfo = "",
            szInfoTitle = ""
        };

        static bool AddIcon()
        {
            var data = MakeData(NIF_MESSAGE | NIF_ICON | NIF_TIP);
            return Shell_NotifyIcon(NIM_ADD, ref data);
        }

        static void RemoveIcon()
        {
            var data = MakeData(0);
            Shell_NotifyIcon(NIM_DELETE, ref data);
        }

        // ---------------- Win32 ----------------
        delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WNDCLASSEX
        {
            public uint cbSize, style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground;
            public string lpszMenuName, lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam, lParam;
            public uint time;
            public Win32.POINT pt;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NOTIFYICONDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uID, uFlags, uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public uint dwState, dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public uint uVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetModuleHandleW")] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterClassExW")] static extern ushort RegisterClassEx(ref WNDCLASSEX wc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW", SetLastError = true)]
        static extern IntPtr CreateWindowEx(uint exStyle, string className, string windowName, uint style,
            int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", EntryPoint = "GetMessageW")] static extern int GetMessage(out MSG msg, IntPtr hWnd, uint min, uint max);
        [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG msg);
        [DllImport("user32.dll", EntryPoint = "DispatchMessageW")] static extern IntPtr DispatchMessage(ref MSG msg);
        [DllImport("user32.dll", EntryPoint = "PostMessageW")] static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern void PostQuitMessage(int exitCode);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterWindowMessageW")] static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "AppendMenuW")] static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string text);
        [DllImport("user32.dll")] static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr hWnd, IntPtr rect);
        [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr menu);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")] static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type);
        [DllImport("user32.dll", EntryPoint = "LoadIconW")] static extern IntPtr LoadIcon(IntPtr instance, IntPtr name);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "ExtractIconW")] static extern IntPtr ExtractIcon(IntPtr instance, string exePath, uint index);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "Shell_NotifyIconW")] static extern bool Shell_NotifyIcon(uint message, ref NOTIFYICONDATA data);
    }
}
#endif
