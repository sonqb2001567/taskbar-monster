using System;
using TaskbarMonster.Core;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Cửa hàng: tiêu xu (thưởng nhiệm vụ ngày) mua quả hiếm và đồ trong nhà. Mỗi trang 3 thẻ:
    /// hình, tên, giá, nút mua. Đồ đã có hiện "Đã có"; quả hiếm mua được nhiều lần.
    /// </summary>
    public class ShopPanel : TrayPanel
    {
        public override string Title => "Cửa hàng";

        /// <summary>Người chơi bấm mua (mã món). GameController chọn chỗ đặt rồi gọi sim.Buy.</summary>
        public event Action<string> BuyRequested;

        const int PerPage = 3, CardW = 72, CardGap = 2;
        int page;

        public override void Open()
        {
            base.Open();
            page = 0;
        }

        protected override void Draw()
        {
            var home = sim.Data.home;
            string coins = $"Xu: {home.coins}";
            canvas.DrawSprite(PixelSprites.Coin, 8, ContentTop - 10, 1, 2);
            canvas.Text(coins, 14, ContentTop - 10, UiCanvas.Ink);
            canvas.Text("Làm nhiệm vụ ngày để có xu", 24 + PixelText.Measure(coins), ContentTop - 10, UiCanvas.InkDim);

            var shop = GameSim.Shop;
            int pages = (shop.Length + PerPage - 1) / PerPage;
            page = Pager(Mathf.Clamp(page, 0, pages - 1), pages);

            int cardTop = ContentTop - 12, cardBottom = ContentBottom + 1, cardH = cardTop - cardBottom;
            for (int i = 0; i < PerPage; i++)
            {
                int idx = page * PerPage + i;
                if (idx >= shop.Length) break;
                var e = shop[idx];
                int x = 4 + i * (CardW + CardGap), y = cardBottom, cx = x + CardW / 2;
                canvas.Frame(x, y, CardW, cardH, UiCanvas.Field, UiCanvas.PanelEdge, 1);

                bool owned = !e.Consumable && sim.Owns(e.Id);
                var (sprite, scale) = Icon(e.Id, home);
                canvas.DrawSprite(sprite, cx, y + 42, owned ? new Color(0.6f, 0.6f, 0.65f) : Color.white, scale, 2);

                Centered(e.Name, cx, y + 31, owned ? UiCanvas.InkDim : UiCanvas.Ink);
                if (e.Consumable)
                    Centered($"Trong giỏ: {home.rareFood}", cx, y + 20, UiCanvas.InkDim);
                else if (owned)
                    Centered("Đã có", cx, y + 20, new Color(0.45f, 0.85f, 0.5f));
                else
                {
                    // Giá: đồng xu + số
                    string price = $"{e.Price} xu";
                    int pw = PixelText.Measure(price) + 7;
                    canvas.DrawSprite(PixelSprites.Coin, cx - pw / 2 + 2, y + 21, 1, 2);
                    canvas.Text(price, cx - pw / 2 + 7, y + 20, home.coins >= e.Price ? UiCanvas.Ink : new Color(0.9f, 0.5f, 0.45f));
                }

                if (!owned)
                {
                    bool can = sim.CanBuy(e.Id);
                    string label = can ? (e.Consumable ? $"Mua · {e.Price} xu" : "Mua") : "Thiếu xu";
                    if (canvas.Button(x + 6, y + 3, CardW - 12, 14, label, can)) BuyRequested?.Invoke(e.Id);
                }
            }
        }

        static (Sprite, int) Icon(string id, HomeData home) => id switch
        {
            ShopIds.RareFood => (PixelSprites.Berry, 3),
            ShopIds.Ball => (PixelSprites.Ball(0), 2),
            ShopIds.Pinwheel => (PixelSprites.Pinwheel(0), 1),
            ShopIds.Bed => (PixelSprites.Bed, 1),
            _ => (PixelSprites.Mill(0, 0, home.bowlCapacity), 1)
        };

        void Centered(string text, int cx, int y, Color color) =>
            canvas.Text(text, cx - PixelText.Measure(text) / 2, y, color);
    }
}
