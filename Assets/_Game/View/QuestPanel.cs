using System;
using TaskbarMonster.Core;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Nhiệm vụ ngày: 3 dòng, mỗi dòng có mô tả, thanh tiến độ, phần thưởng. Làm xong là tự nhận
    /// thưởng vào giỏ thức ăn hiếm (không có nút "nhận" để khỏi lỡ). Dưới cùng: còn bao lâu tới
    /// bộ mới và số quả đang có trong giỏ.
    /// </summary>
    public class QuestPanel : TrayPanel
    {
        const int RowH = 24;

        public override string Title => "Nhiệm vụ";

        protected override void Draw()
        {
            var board = sim.EnsureTodayQuests();
            var done = new Color(0.45f, 0.85f, 0.5f);

            for (int i = 0; i < board.slots.Count; i++)
            {
                var q = board.slots[i];
                int y = ContentTop - (i + 1) * RowH; // đáy dòng
                canvas.Frame(4, y, W - 8, RowH - 2, UiCanvas.Field, UiCanvas.PanelEdge, 1);
                canvas.Text(GameSim.QuestText(q), 8, y + 11, q.done ? UiCanvas.InkDim : UiCanvas.Ink, 3);
                canvas.Bar(8, y + 4, 130, 3, 100f * q.progress / Mathf.Max(1, q.target));

                // Bên phải: tiến độ và phần thưởng
                if (q.done)
                {
                    canvas.DrawSprite(PixelSprites.IconCheck, W - 44, y + 7, 2, 3);
                    canvas.Text("Xong", W - 34, y + 9, done, 3);
                }
                else
                {
                    canvas.Text($"{q.progress}/{q.target}", 144, y + 4, UiCanvas.InkDim, 3);
                    canvas.DrawSprite(PixelSprites.Berry, W - 30, y + 6, 2, 3);
                    canvas.Text($"+{q.reward}", W - 22, y + 9, UiCanvas.Ink, 3);
                }
            }

            // Thời gian tới bộ mới và số quả trong giỏ
            var now = sim.Clock();
            var left = now.Date.AddDays(1) - now;
            string reset = left.TotalHours >= 1
                ? $"Bộ mới sau {(int)left.TotalHours} giờ {left.Minutes} phút"
                : $"Bộ mới sau {Math.Max(1, left.Minutes)} phút";
            canvas.Text(reset, 6, ContentBottom + 1, UiCanvas.InkDim);
            string basket = $"Giỏ: {sim.Data.home.rareFood}";
            int bw = PixelText.Measure(basket);
            canvas.Text(basket, W - 6 - bw, ContentBottom + 1, UiCanvas.Ink);
            canvas.DrawSprite(PixelSprites.Berry, W - 12 - bw, ContentBottom, 1, 3);
        }
    }
}
