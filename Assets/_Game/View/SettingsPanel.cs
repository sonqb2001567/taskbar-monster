using System;
using TaskbarMonster.Core;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Cài đặt: Chế độ tập trung, âm lượng, chỗ đặt dải (tự động theo taskbar / đáy / đỉnh) và màn hình
    /// (khi có nhiều màn hình). Đổi gì thì báo GameController (Changed) để áp dụng và lưu ngay.
    /// </summary>
    public class SettingsPanel : TrayPanel
    {
        public override string Title => "Cài đặt";

        /// <summary>Có thay đổi cài đặt (tham số: có cần lưu ngay không).</summary>
        public event Action<bool> Changed;

        bool dragging;

        public override void Close()
        {
            if (dragging)
            {
                dragging = false;
                Platform.HitRegistry.CaptureCount--;
                Changed?.Invoke(true);
            }
            base.Close();
        }

        protected override void Draw()
        {
            var st = sim.Data.settings;

            bool focus = canvas.Toggle(6, ContentTop - 16, "Chế độ tập trung", st.focusMode);
            if (focus != st.focusMode)
            {
                st.focusMode = focus;
                Changed?.Invoke(true);
            }
            canvas.Text("Ẩn bong bóng không gấp, tắt tiếng; cảnh báo vẫn có.", 21, ContentTop - 28, UiCanvas.InkDim);

            int vy = ContentTop - 44;
            canvas.Text("Âm lượng", 6, vy, UiCanvas.Ink);
            bool wasDragging = dragging;
            float v = canvas.Slider(56, vy - 1, 110, st.volume, ref dragging);
            if (!Mathf.Approximately(v, st.volume))
            {
                st.volume = v;
                Changed?.Invoke(false); // đang kéo: áp dụng ngay, lưu khi thả tay
            }
            if (wasDragging && !dragging) Changed?.Invoke(true);
            canvas.Text($"{Mathf.RoundToInt(st.volume * 100f)}%", 172, vy, UiCanvas.Ink);

            // Chỗ đặt dải: tự động bám taskbar, hoặc ép đáy / đỉnh khi máy đoán sai
            int py = ContentTop - 64;
            canvas.Text("Vị trí dải", 6, py + 3, UiCanvas.Ink);
            string[] places = { "Tự động", "Đáy", "Đỉnh" };
            int[] widths = { 44, 30, 30 };
            int px = 56;
            for (int i = 0; i < places.Length; i++)
            {
                if (canvas.Tab(px, py, widths[i], 13, places[i], st.stripPlacement == i))
                {
                    st.stripPlacement = i;
                    Changed?.Invoke(true);
                }
                px += widths[i] + 3;
            }

            // Màn hình: chỉ hiện khi có nhiều hơn một
            int monitors = Platform.WindowService.MonitorCount;
            int my = ContentTop - 81;
            if (monitors > 1)
            {
                canvas.Text("Màn hình", 6, my + 3, UiCanvas.Ink);
                int mx = 56;
                if (canvas.Tab(mx, my, 44, 13, "Tự động", st.monitor < 0)) { st.monitor = -1; Changed?.Invoke(true); }
                mx += 47;
                for (int i = 0; i < Mathf.Min(monitors, 4); i++)
                {
                    if (canvas.Tab(mx, my, 16, 13, (i + 1).ToString(), st.monitor == i)) { st.monitor = i; Changed?.Invoke(true); }
                    mx += 19;
                }
            }
            else
                canvas.Text("Tự động bám theo taskbar, kể cả khi taskbar tự ẩn.", 6, my + 3, UiCanvas.InkDim);
        }
    }
}
