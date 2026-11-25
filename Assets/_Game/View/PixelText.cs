using System.Collections.Generic;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Biến chữ thành sprite bằng PixelFontRaster. Chữ trắng, tô màu bằng SpriteRenderer.color.
    /// Pivot góc dưới-trái; đáy sprite thấp hơn đường chân chữ BaselineFromBottom điểm.
    /// </summary>
    public static class PixelText
    {
        const int MaxCache = 256;
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>
        /// Tỉ lệ điểm ảnh của giao diện (chữ, khung). Nhỏ hơn tỉ lệ của thú để chữ không quá to,
        /// nhưng không dưới 3 để vẫn dễ đọc.
        /// </summary>
        public static int UiScale => Mathf.Max(3, Mathf.RoundToInt(PixelGrid.Scale * 0.6f));

        public static int LineHeight => PixelFontRaster.LineHeight;

        public static int Measure(string text) => PixelFontRaster.MeasureWidth(text ?? "");

        public static Sprite Get(string text)
        {
            text ??= "";
            if (Cache.TryGetValue(text, out var cached)) return cached;
            if (Cache.Count >= MaxCache) Clear();

            var px = PixelFontRaster.Rasterize(text);
            int w = px.GetLength(0), h = px.GetLength(1);
            var colors = new Color32[w * h];
            var on = new Color32(255, 255, 255, 255);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    colors[y * w + x] = px[x, y] ? on : default;

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Text"
            };
            tex.SetPixels32(colors);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.zero, 1f);
            Cache[text] = sprite;
            return sprite;
        }

        static void Clear()
        {
            foreach (var s in Cache.Values)
            {
                if (s == null) continue;
                Object.Destroy(s.texture);
                Object.Destroy(s);
            }
            Cache.Clear();
        }
    }
}
