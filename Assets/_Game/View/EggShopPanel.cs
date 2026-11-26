using System;
using TaskbarMonster.Core;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Quầy trứng: mỗi loài một thẻ (trứng có hoa văn riêng). Mọi trứng đều miễn phí,
    /// chỉ giới hạn bởi số ô nhà.
    /// </summary>
    public class EggShopPanel : TrayPanel
    {
        public override string Title => "Quầy trứng";

        /// <summary>Gọi khi người chơi bấm "Lấy trứng" (loài).</summary>
        public event Action<string> EggTaken;

        const int CardW = 53, CardGap = 2;

        protected override void Draw()
        {
            bool canTake = sim.CanAddEgg;
            string head = canTake
                ? $"Ô nhà: {sim.Data.pets.Count}/{GameSim.MaxPets}  ·  Trứng miễn phí, ấp khoảng 15 phút"
                : $"Ô nhà: {sim.Data.pets.Count}/{GameSim.MaxPets}  ·  Nhà đã đủ chỗ";
            canvas.Text(head, 6, ContentTop - 10, UiCanvas.InkDim);

            var all = SpeciesCatalog.All;
            int cardTop = ContentTop - 13, cardBottom = ContentBottom + 1, cardH = cardTop - cardBottom;
            for (int i = 0; i < all.Length; i++)
            {
                var species = all[i];
                int x = 5 + i * (CardW + CardGap), y = cardBottom, cx = x + CardW / 2;
                canvas.Frame(x, y, CardW, cardH, UiCanvas.Field, UiCanvas.PanelEdge, 1);
                canvas.DrawSprite(PixelSprites.EggOf(species.Id), cx, y + 34, 2, 2);
                string name = species.DisplayName;
                canvas.Text(name, cx - PixelText.Measure(name) / 2, y + 21, UiCanvas.Ink);
                if (canvas.Button(x + 3, y + 3, CardW - 6, 14, canTake ? "Lấy trứng" : "Hết ô", canTake))
                    EggTaken?.Invoke(species.Id);
            }
        }
    }
}
