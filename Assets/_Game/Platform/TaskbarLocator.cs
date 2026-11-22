#if UNITY_STANDALONE_WIN
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace TaskbarMonster.Platform
{
    /// <summary>Tính khung của dải game (pixel vật lý, toạ độ màn hình) đặt sát taskbar.</summary>
    internal static class TaskbarLocator
    {
        public static Win32.RECT GetStripRect(int height, out string reason)
        {
            var data = new Win32.APPBARDATA { cbSize = (uint)Marshal.SizeOf<Win32.APPBARDATA>() };
            if (Win32.SHAppBarMessage(Win32.ABM_GETTASKBARPOS, ref data) != UIntPtr.Zero)
            {
                var tb = data.rc;
                switch (data.uEdge)
                {
                    case Win32.ABE_BOTTOM: // trường hợp phổ biến: dải nằm ngay trên taskbar
                        reason = $"taskbar ở đáy {tb}";
                        return new Win32.RECT { Left = tb.Left, Right = tb.Right, Top = tb.Top - height, Bottom = tb.Top };
                    case Win32.ABE_TOP:
                        reason = $"taskbar ở đỉnh {tb}";
                        return new Win32.RECT { Left = tb.Left, Right = tb.Right, Top = tb.Bottom, Bottom = tb.Bottom + height };
                }
                reason = $"taskbar dọc (cạnh {data.uEdge}) chưa hỗ trợ, dùng đáy màn hình";
            }
            else
            {
                reason = "không đọc được vị trí taskbar, dùng đáy màn hình";
            }

            int w = Display.main.systemWidth, h = Display.main.systemHeight;
            return new Win32.RECT { Left = 0, Right = w, Top = h - height, Bottom = h };
        }
    }
}
#endif
