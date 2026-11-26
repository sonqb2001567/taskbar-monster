using System;
using TaskbarMonster.Core;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Cài đặt: công tắc Chế độ tập trung và âm lượng. Đổi gì thì báo GameController (Changed)
    /// để áp dụng và lưu ngay.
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
            canvas.Text("Ẩn bong bóng không gấp, tắt tiếng.", 21, ContentTop - 28, UiCanvas.InkDim);
            canvas.Text("Cảnh báo sức khỏe vẫn hiện.", 21, ContentTop - 40, UiCanvas.InkDim);

            int vy = ContentTop - 62;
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
            canvas.Text("(âm thanh có ở bản sau)", 56, vy - 12, UiCanvas.InkDim);
        }
    }
}
