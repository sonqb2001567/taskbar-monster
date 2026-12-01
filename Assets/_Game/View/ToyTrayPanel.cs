using TaskbarMonster.Core;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Khay đồ chơi: chọn đồ chơi nào để ngoài sân. Đồ cất trong khay không hiện trên sân và
    /// thú không chơi; lấy ra thì nó xuất hiện lại ở chỗ cũ (cối xay giữ nguyên đồ ăn trong máng).
    /// Ba thẻ đứng cạnh nhau: hình, tên, trạng thái, nút.
    /// </summary>
    public class ToyTrayPanel : TrayPanel
    {
        public override string Title => "Khay đồ chơi";

        static readonly (ToyKind kind, string name)[] Toys =
        {
            (ToyKind.Ball, "Quả bóng"),
            (ToyKind.Pinwheel, "Chong chóng"),
            (ToyKind.Mill, "Cối xay gió"),
        };

        const int CardW = 72, CardGap = 2;

        protected override void Draw()
        {
            // Thú chỉ chơi với đồ đang ở ngoài sân; dòng trạng thái của mỗi thẻ đã nói điều đó.
            int cardTop = ContentTop - 1, cardBottom = ContentBottom + 1;
            int cardH = cardTop - cardBottom;
            int shown = 0;
            for (int i = 0; i < Toys.Length; i++)
            {
                var (kind, name) = Toys[i];
                if (!sim.Owns(kind)) continue; // chỉ đồ chơi đã mua
                bool stored = sim.IsStored(kind);
                int x = 4 + shown++ * (CardW + CardGap), y = cardBottom;
                int cx = x + CardW / 2;
                canvas.Frame(x, y, CardW, cardH, UiCanvas.Field, UiCanvas.PanelEdge, 1);

                var home = sim.Data.home;
                Sprite sprite = kind == ToyKind.Ball ? PixelSprites.Ball(0)
                    : kind == ToyKind.Pinwheel ? PixelSprites.Pinwheel(0)
                    : PixelSprites.Mill(0, home.millFood, home.bowlCapacity);
                int scale = kind == ToyKind.Ball ? 2 : 1;
                var tint = stored ? new Color(0.5f, 0.5f, 0.55f) : Color.white;
                canvas.DrawSprite(sprite, cx, y + 46, tint, scale, 2);

                Centered(name, cx, y + 32, stored ? UiCanvas.InkDim : UiCanvas.Ink);
                Centered(stored ? "Trong khay" : "Ở ngoài sân", cx, y + 20,
                    stored ? UiCanvas.InkDim : new Color(0.45f, 0.85f, 0.5f));

                if (canvas.Button(x + 6, y + 3, CardW - 12, 14, stored ? "Lấy ra sân" : "Cất vào khay"))
                    sim.SetToyStored(kind, !stored);
            }
            if (shown == 0)
            {
                canvas.Text("Chưa có đồ chơi nào.", 6, ContentTop - 20, UiCanvas.Ink);
                canvas.Text("Mua ở Cửa hàng bằng xu.", 6, ContentTop - 32, UiCanvas.InkDim);
            }
        }

        void Centered(string text, int cx, int y, Color color) =>
            canvas.Text(text, cx - PixelText.Measure(text) / 2, y, color);
    }
}
