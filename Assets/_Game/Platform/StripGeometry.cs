using System;
using System.Collections.Generic;

namespace TaskbarMonster.Platform
{
    /// <summary>Khung chữ nhật toạ độ màn hình (pixel vật lý), không phụ thuộc Win32 để test được.</summary>
    public struct ScreenRect
    {
        public int Left, Top, Right, Bottom;
        public ScreenRect(int left, int top, int right, int bottom) { Left = left; Top = top; Right = right; Bottom = bottom; }
        public int Width => Right - Left;
        public int Height => Bottom - Top;
        public int CenterX => (Left + Right) / 2;
        public int CenterY => (Top + Bottom) / 2;
        public override string ToString() => $"({Left},{Top})-({Right},{Bottom})";
    }

    /// <summary>Một màn hình: toàn bộ và vùng làm việc (trừ taskbar không tự ẩn).</summary>
    public struct ScreenMonitor
    {
        public ScreenRect Bounds, Work;
        public bool Primary;
    }

    /// <summary>
    /// Phần tính toán thuần của việc đặt dải (TaskbarLocator lo đọc dữ liệu từ Windows):
    ///   - Tự động, taskbar ở đáy: dải nằm ngay trên mép trên của taskbar — taskbar tự ẩn đang trượt
    ///     thì mép này trượt theo, ẩn hẳn thì dải xuống sát đáy màn hình.
    ///   - Tự động, taskbar ở đỉnh: dải nằm ngay dưới taskbar, các bảng mở xuống.
    ///   - Tự động, taskbar dọc: dải nằm ngang ở đáy màn hình, chừa phần taskbar.
    ///   - Màn hình không có taskbar, hoặc người chơi ép "Đáy" / "Đỉnh": theo vùng làm việc.
    /// </summary>
    public static class StripGeometry
    {
        public struct Result
        {
            public ScreenRect Window;
            public bool OpensDown;
            public int MonitorIndex;
            public string Reason;
        }

        /// <param name="taskbars">Taskbar chính trước, rồi taskbar màn hình phụ (khung thật lúc này).</param>
        public static Result Compute(IList<ScreenMonitor> monitors, IList<ScreenRect> taskbars, bool autoHide,
                                     int windowHeight, StripPlacement placement, int monitorIndex)
        {
            int mi = -1;
            if (monitorIndex >= 0 && monitorIndex < monitors.Count) mi = monitorIndex;
            else if (taskbars.Count > 0) mi = MonitorOf(monitors, taskbars[0]);
            if (mi < 0)
            {
                mi = 0;
                for (int i = 0; i < monitors.Count; i++) if (monitors[i].Primary) { mi = i; break; }
            }
            var mon = monitors[mi];

            ScreenRect? tb = null;
            foreach (var t in taskbars)
                if (MonitorOf(monitors, t) == mi) { tb = t; break; }

            int left = mon.Bounds.Left, right = mon.Bounds.Right, edgeY;
            bool down = false;
            string reason;
            if (placement == StripPlacement.Bottom || (placement == StripPlacement.Auto && tb == null))
            {
                left = mon.Work.Left; right = mon.Work.Right;
                edgeY = mon.Work.Bottom;
                reason = placement == StripPlacement.Bottom ? "ép đáy vùng làm việc" : "màn hình không có taskbar: đáy vùng làm việc";
            }
            else if (placement == StripPlacement.Top)
            {
                left = mon.Work.Left; right = mon.Work.Right;
                edgeY = mon.Work.Top;
                down = true;
                reason = "ép đỉnh vùng làm việc";
            }
            else
            {
                var t = tb.Value;
                bool horizontal = t.Width >= t.Height;
                string hide = autoHide ? ", tự ẩn" : "";
                if (horizontal && t.CenterY >= mon.Bounds.CenterY)
                {
                    edgeY = Clamp(t.Top, mon.Bounds.Top + windowHeight, mon.Bounds.Bottom);
                    reason = $"taskbar ở đáy {t}{hide}";
                }
                else if (horizontal)
                {
                    edgeY = Clamp(t.Bottom, mon.Bounds.Top, mon.Bounds.Bottom - windowHeight);
                    down = true;
                    reason = $"taskbar ở đỉnh {t}{hide}";
                }
                else
                {
                    bool onLeft = t.CenterX < mon.Bounds.CenterX;
                    if (onLeft) left = Clamp(t.Right, mon.Bounds.Left, mon.Bounds.Right);
                    else right = Clamp(t.Left, mon.Bounds.Left, mon.Bounds.Right);
                    edgeY = mon.Bounds.Bottom;
                    reason = $"taskbar dọc {(onLeft ? "bên trái" : "bên phải")} {t}{hide}";
                }
            }

            var win = down
                ? new ScreenRect(left, edgeY, right, edgeY + windowHeight)
                : new ScreenRect(left, edgeY - windowHeight, right, edgeY);
            if (monitors.Count > 1) reason += $", màn hình {mi + 1}/{monitors.Count}";
            return new Result { Window = win, OpensDown = down, MonitorIndex = mi, Reason = reason };
        }

        /// <summary>Màn hình chứa tâm khung; taskbar tự ẩn lệch ra ngoài thì lấy màn hình gần nhất cùng cột.</summary>
        public static int MonitorOf(IList<ScreenMonitor> monitors, ScreenRect r)
        {
            int cx = r.CenterX, cy = r.CenterY;
            for (int i = 0; i < monitors.Count; i++)
            {
                var b = monitors[i].Bounds;
                if (cx >= b.Left && cx < b.Right && cy >= b.Top && cy < b.Bottom) return i;
            }
            int best = -1, bestD = int.MaxValue;
            for (int i = 0; i < monitors.Count; i++)
            {
                var b = monitors[i].Bounds;
                int dx = cx < b.Left ? b.Left - cx : cx >= b.Right ? cx - b.Right + 1 : 0;
                int dy = cy < b.Top ? b.Top - cy : cy >= b.Bottom ? cy - b.Bottom + 1 : 0;
                int d = dx + dy;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? (hi < lo ? lo : hi) : v;
    }
}
