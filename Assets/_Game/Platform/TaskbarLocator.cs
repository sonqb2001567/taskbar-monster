#if UNITY_STANDALONE_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AOT;
using UnityEngine;

namespace TaskbarMonster.Platform
{
    /// <summary>Kết quả định vị: khung cửa sổ (pixel vật lý, toạ độ màn hình) và hướng mở các bảng.</summary>
    internal struct StripLayout
    {
        public Win32.RECT Window;  // cả cửa sổ: dải + chỗ để mở bảng
        public bool OpensDown;     // dải nằm ở mép trên cửa sổ, bảng mở xuống dưới (taskbar ở đỉnh)
        public bool AutoHide;      // taskbar tự ẩn: cần kiểm tra thường xuyên để trượt theo
        public string Reason;
    }

    /// <summary>
    /// Tính chỗ đặt dải game theo taskbar THẬT (khung cửa sổ Shell_TrayWnd lúc này), nên bám được cả
    /// taskbar tự ẩn đang trượt lên xuống, taskbar ở đỉnh / hai bên, và taskbar của màn hình phụ.
    ///   - Taskbar ở đáy: dải nằm ngay trên taskbar (taskbar ẩn thì sát đáy màn hình).
    ///   - Taskbar ở đỉnh: dải nằm ngay dưới taskbar, các bảng mở xuống dưới.
    ///   - Taskbar dọc: dải nằm ngang ở đáy màn hình, chừa phần taskbar.
    /// Người chơi có thể ép "Đáy" / "Đỉnh" vùng làm việc và chọn màn hình (Cài đặt).
    /// </summary>
    internal static class TaskbarLocator
    {
        struct Monitor
        {
            public Win32.RECT Bounds, Work;
            public bool Primary;
        }

        static readonly List<Monitor> monitors = new List<Monitor>();
        static readonly Win32.MonitorEnumProc s_monitorCallback = OnMonitor; // giữ delegate sống

        [MonoPInvokeCallback(typeof(Win32.MonitorEnumProc))] // cần cho IL2CPP
        static bool OnMonitor(IntPtr hMonitor, IntPtr hdc, ref Win32.RECT rect, IntPtr data)
        {
            var info = new Win32.MONITORINFO { cbSize = (uint)Marshal.SizeOf<Win32.MONITORINFO>() };
            if (Win32.GetMonitorInfo(hMonitor, ref info))
                monitors.Add(new Monitor
                {
                    Bounds = info.rcMonitor,
                    Work = info.rcWork,
                    Primary = (info.dwFlags & Win32.MONITORINFOF_PRIMARY) != 0
                });
            return true;
        }

        /// <summary>Số màn hình đang cắm (lần tính gần nhất).</summary>
        public static int MonitorCount => monitors.Count;

        public static StripLayout Compute(int windowHeight, StripPlacement placement, int monitorIndex)
        {
            monitors.Clear();
            Win32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, s_monitorCallback, IntPtr.Zero);
            var mons = new List<ScreenMonitor>(monitors.Count);
            foreach (var m in monitors) mons.Add(new ScreenMonitor { Bounds = S(m.Bounds), Work = S(m.Work), Primary = m.Primary });
            if (mons.Count == 0)
            {
                var full = new ScreenRect(0, 0, Display.main.systemWidth, Display.main.systemHeight);
                mons.Add(new ScreenMonitor { Bounds = full, Work = full, Primary = true });
            }

            // Mọi taskbar: chính (Shell_TrayWnd) trước, rồi của màn hình phụ (Shell_SecondaryTrayWnd)
            var taskbars = new List<ScreenRect>();
            IntPtr main = Win32.FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero && Win32.GetWindowRect(main, out var mainRect)) taskbars.Add(S(mainRect));
            IntPtr sec = IntPtr.Zero;
            while ((sec = Win32.FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                if (Win32.GetWindowRect(sec, out var r)) taskbars.Add(S(r));

            var abd = new Win32.APPBARDATA { cbSize = (uint)Marshal.SizeOf<Win32.APPBARDATA>() };
            bool autoHide = ((long)Win32.SHAppBarMessage(Win32.ABM_GETSTATE, ref abd).ToUInt64() & Win32.ABS_AUTOHIDE) != 0;

            var res = StripGeometry.Compute(mons, taskbars, autoHide, windowHeight, placement, monitorIndex);
            var w = res.Window;
            return new StripLayout
            {
                Window = new Win32.RECT { Left = w.Left, Top = w.Top, Right = w.Right, Bottom = w.Bottom },
                OpensDown = res.OpensDown,
                AutoHide = autoHide,
                Reason = res.Reason
            };
        }

        static ScreenRect S(Win32.RECT r) => new ScreenRect(r.Left, r.Top, r.Right, r.Bottom);
    }
}
#endif
