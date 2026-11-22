using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>Sprite tạm vẽ bằng code cho M0. Sẽ thay bằng pixel art thật ở M1.</summary>
    public static class PixelSprites
    {
        public static Sprite Slime(Color body, Color outline)
        {
            const int W = 16, H = 14;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "SlimePlaceholder"
            };
            var px = new Color32[W * H];

            // Hình vòm: đáy phẳng, đỉnh tròn
            bool Inside(int x, int y)
            {
                if (x < 0 || x >= W || y < 0 || y >= H) return false;
                float half = y <= 4
                    ? (y == 0 ? 6.5f : 7.5f)
                    : 7.5f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((y - 4) / 9.5f, 2)));
                return Mathf.Abs(x + 0.5f - W / 2f) <= half;
            }

            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = Color.clear;
                if (Inside(x, y))
                {
                    bool edge = !(Inside(x - 1, y) && Inside(x + 1, y) && Inside(x, y - 1) && Inside(x, y + 1));
                    c = edge ? outline : body;
                }
                px[y * W + x] = c;
            }

            void Set(int x, int y, Color c) => px[y * W + x] = c;
            var eye = new Color(0.08f, 0.1f, 0.12f);
            Set(5, 6, eye); Set(5, 7, eye);
            Set(10, 6, eye); Set(10, 7, eye);
            Set(4, 10, Color.white); Set(5, 11, Color.white);

            tex.SetPixels32(px);
            tex.Apply();
            // pivot ở giữa đáy: toạ độ thú = điểm chạm đất; 1 pixel ảnh = 1 đơn vị world
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 1f);
        }
    }
}
