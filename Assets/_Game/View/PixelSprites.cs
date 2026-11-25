using System.Collections.Generic;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Sprite tạm cho M1, vẽ bằng code. Mỗi sprite là một "bản vẽ chữ": mỗi ký tự là một pixel,
    /// tra màu trong bảng Colors. Sau này thay bằng file pixel art thật (Aseprite) mà không phải
    /// sửa code nơi khác, vì mọi nơi đều lấy sprite qua các hàm ở đây.
    ///
    /// Quy ước: 1 pixel ảnh = 1 đơn vị world; view nhân localScale với PixelGrid.Scale.
    /// Pivot ở giữa đáy, trừ khi ghi khác.
    /// </summary>
    public static class PixelSprites
    {
        static readonly Dictionary<char, Color32> Colors = new Dictionary<char, Color32>
        {
            { '.', new Color32(0, 0, 0, 0) },
            { '#', new Color32(31, 36, 46, 255) },     // viền
            { 'i', new Color32(74, 52, 42, 255) },     // lòng bát
            { 'f', new Color32(214, 150, 72, 255) },   // hạt thức ăn
            { 'w', new Color32(240, 244, 248, 255) },  // trắng
            { 'q', new Color32(196, 204, 216, 255) },  // men bồn tắm
            { 'W', new Color32(110, 182, 232, 255) },  // nước
            { 'b', new Color32(122, 82, 48, 255) },    // phân
            { 'e', new Color32(246, 236, 210, 255) },  // vỏ trứng
            { 's', new Color32(120, 196, 172, 255) },  // đốm trứng
            { 'g', new Color32(150, 156, 168, 255) },  // đá mộ
            { 'm', new Color32(228, 122, 72, 255) },   // thịt
            { 'd', new Color32(80, 160, 232, 255) },   // giọt nước
            { 'h', new Color32(240, 88, 120, 255) },   // tim
            { 'H', new Color32(140, 140, 150, 255) },  // tim xám (buồn)
            { 'y', new Color32(250, 208, 60, 255) },   // vàng
            { 'r', new Color32(222, 60, 60, 255) },    // đỏ
            { 'z', new Color32(96, 112, 208, 255) },   // chữ z
            { 'p', new Color32(252, 252, 252, 255) },  // nền bong bóng
            { 'n', new Color32(28, 33, 42, 255) },     // nền bảng chỉ số
            { 'l', new Color32(70, 78, 92, 255) },     // rãnh thanh chỉ số
            { 'k', new Color32(204, 168, 116, 255) },  // vải bố túi đồ ăn
            { 'o', new Color32(118, 140, 56, 255) },   // mùi hôi
        };

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Color Palette(char key) => Colors.TryGetValue(key, out var c) ? (Color)c : Color.magenta;

        // ------------------------------------------------------------------ đồ trong nhà

        /// <summary>
        /// Bát hiện đúng lượng đồ ăn còn lại: hạt lấp dần từ đáy lòng bát lên miệng bát rồi
        /// thành ngọn. 6/6 = đầy có ngọn, 3/6 = lưng nửa bát, 0/6 = bát rỗng.
        /// </summary>
        public static Sprite Bowl(int food, int capacity)
        {
            int cap = Mathf.Max(1, capacity);
            food = Mathf.Clamp(food, 0, cap);
            string key = $"bowl{food}of{cap}";
            if (Cache.TryGetValue(key, out var cached)) return cached;

            char[] mound = "............".ToCharArray();  // ngọn, cột 3..8
            char[] top = "#iiiiiiiiii#".ToCharArray();    // miệng bát, cột 1..10
            char[] bottom = ".#iiiiiiii#.".ToCharArray(); // đáy lòng bát, cột 2..9
            int[] bottomOrder = { 5, 6, 4, 7, 3, 8, 2, 9 };
            int[] topOrder = { 5, 6, 4, 7, 3, 8, 2, 9, 1, 10 };
            int[] moundOrder = { 5, 6, 4, 7, 3, 8 };
            int total = bottomOrder.Length + topOrder.Length + moundOrder.Length; // 24 hạt
            int grains = Mathf.RoundToInt(total * food / (float)cap);
            for (int g = 0; g < grains; g++)
            {
                if (g < bottomOrder.Length) bottom[bottomOrder[g]] = 'f';
                else if (g < bottomOrder.Length + topOrder.Length) top[topOrder[g - bottomOrder.Length]] = 'f';
                else mound[moundOrder[g - bottomOrder.Length - topOrder.Length]] = 'f';
            }
            return Get(key, new[] { new string(mound), new string(top), new string(bottom), "..########.." });
        }

        public static Sprite Sack => Get("sack", new[]
        {
            "..#..#..",
            "...##...",
            "..#kk#..",
            ".#kkkk#.",
            "#kkkkkk#",
            "#kkffkk#",
            "#kfffkk#",
            "#kkkkkk#",
            "#kkkkkk#",
            ".######.",
        });

        public static Sprite Bath => Get("bath", new[]
        {
            "..w.....w......w....",
            "#qqqqqqqqqqqqqqqqqq#",
            "#WWWWWWWWWWWWWWWWWW#",
            "#qWWWWWWWWWWWWWWWWq#",
            ".#qqqqqqqqqqqqqqqq#.",
            "..################..",
            "..#..............#..",
        });

        public static Sprite Poop => Get("poop", new[]
        {
            "...#...",
            "..#b#..",
            ".#bbb#.",
            "#bbbbb#",
            "#######",
        });

        /// <summary>
        /// Quả bóng đỏ có sọc trắng. 4 khung hình: sọc trượt ngang để trông như đang lăn
        /// (xoay sprite pixel theo góc lẻ sẽ bị nhoè, nên đổi khung thay vì xoay).
        /// </summary>
        public static Sprite Ball(int frame)
        {
            frame = ((frame % 4) + 4) % 4;
            string key = "ball" + frame;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var rows = new[] { ".####.", "#rrrr#", "#rrrr#", "#rrrr#", "#rrrr#", ".####." };
            for (int r = 1; r <= 4; r++)
            {
                var c = rows[r].ToCharArray();
                c[1 + frame] = 'w';
                rows[r] = new string(c);
            }
            return Get(key, rows);
        }

        /// <summary>Mũi tên chỉ xuống, đánh dấu con thú đang được chọn.</summary>
        public static Sprite SelectArrow => Get("select_arrow", new[]
        {
            "#####",
            "#yyy#",
            ".#y#.",
            "..#..",
        });

        /// <summary>Làn khói "phụt" khi dọn phân.</summary>
        public static Sprite Puff => Get("puff", new[]
        {
            "..qqq..",
            ".qpppq.",
            "qpppppq",
            ".qpppq.",
            "..q.q..",
        });

        /// <summary>Tia lấp lánh 3x3.</summary>
        public static Sprite Sparkle => Get("sparkle", new[] { ".y.", "yyy", ".y." });

        // ------------------------------------------------------------------ thú

        public static Sprite Egg => Get("egg", new[]
        {
            "..####..",
            ".#eeee#.",
            "#eeesse#",
            "#eeeeee#",
            "#esseee#",
            "#eeeeee#",
            "#eeeese#",
            "#eeeeee#",
            ".#eeee#.",
            "..####..",
        });

        public static Sprite Grave => Get("grave", new[]
        {
            "..####..",
            ".#gggg#.",
            "#gg##gg#",
            "#g####g#",
            "#gg##gg#",
            "#gg##gg#",
            "#gggggg#",
            "#gggggg#",
            "########",
        });

        /// <summary>Slime theo kích thước giai đoạn. Baby 10x8, Teen 13x11, Adult 16x14.</summary>
        public static Sprite Slime(int w, int h, bool eyesClosed)
        {
            string key = $"slime{w}x{h}{(eyesClosed ? "z" : "")}";
            if (Cache.TryGetValue(key, out var cached)) return cached;

            var body = new Color(0.36f, 0.81f, 0.69f);
            var outline = new Color(0.12f, 0.29f, 0.25f);
            int flatTop = Mathf.Max(1, Mathf.RoundToInt(h * 0.3f));

            bool Inside(int x, int y)
            {
                if (x < 0 || x >= w || y < 0 || y >= h) return false;
                float half = y <= flatTop
                    ? (y == 0 ? w / 2f - 1f : w / 2f - 0.5f)
                    : (w / 2f - 0.5f) * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((y - flatTop) / (h - flatTop + 0.5f), 2)));
                return Mathf.Abs(x + 0.5f - w / 2f) <= half;
            }

            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                if (Inside(x, y))
                    c = Inside(x - 1, y) && Inside(x + 1, y) && Inside(x, y - 1) && Inside(x, y + 1) ? body : outline;
                px[y * w + x] = c;
            }

            var eye = new Color(0.08f, 0.1f, 0.12f);
            int ey = Mathf.RoundToInt(h * 0.42f);
            int ex1 = Mathf.RoundToInt(w * 0.3f), ex2 = w - 1 - ex1;
            void Set(int x, int y, Color c)
            {
                if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c;
            }
            if (eyesClosed)
            {
                Set(ex1 - 1, ey, eye); Set(ex1, ey, eye);
                Set(ex2, ey, eye); Set(ex2 + 1, ey, eye);
            }
            else
            {
                Set(ex1, ey, eye); Set(ex1, ey + 1, eye);
                Set(ex2, ey, eye); Set(ex2, ey + 1, eye);
            }
            Set(ex1 - 1, Mathf.RoundToInt(h * 0.72f), Color.white);
            Set(ex1, Mathf.RoundToInt(h * 0.8f), Color.white);

            var sprite = Make(key, w, h, px, new Vector2(0.5f, 0f));
            Cache[key] = sprite;
            return sprite;
        }

        // ------------------------------------------------------------------ biểu tượng 5x5

        public static Sprite IconHunger => Get("i_hunger", new[] { ".mm..", "mmmm.", "mmmm.", ".mm#.", "...##" });
        public static Sprite IconHygiene => Get("i_hygiene", new[] { "..d..", ".ddd.", "ddddd", "ddddd", ".ddd." });
        public static Sprite IconHappy => Get("i_happy", new[] { "hh.hh", "hhhhh", "hhhhh", ".hhh.", "..h.." });
        public static Sprite IconSad => Get("i_sad", new[] { "HH.HH", "HHHHH", "HHHHH", ".HHH.", "..H.." });
        public static Sprite IconEnergy => Get("i_energy", new[] { "..yy.", ".yy..", "yyyy.", "..yy.", ".yy.." });
        public static Sprite IconHealth => Get("i_health", new[] { "..r..", "..r..", "rrrrr", "..r..", "..r.." });
        public static Sprite IconDirty => Get("i_dirty", new[] { ".o..o", "o..o.", ".o..o", "o..o.", ".o..o" });
        public static Sprite IconEating => Get("i_eating", new[] { ".....", ".f.f.", "fffff", "#iii#", ".###." });
        public static Sprite IconBathing => Get("i_bathing", new[] { "d.d.d", ".....", ".d.d.", ".....", "d.d.d" });
        public static Sprite IconPooping => Get("i_pooping", new[] { "..b..", ".bbb.", ".bbb.", "bbbbb", "bbbbb" });
        public static Sprite IconWarning => Get("i_warn", new[] { "..r..", "..r..", "..r..", ".....", "..r.." });
        public static Sprite IconSleep => Get("i_sleep", new[] { "zzzzz", "...z.", "..z..", ".z...", "zzzzz" });
        public static Sprite IconSurprise => Get("i_surprise", new[] { ".y.y.", ".y.y.", ".y.y.", ".....", ".y.y." });
        public static Sprite IconAngry => Get("i_angry", new[] { "rr.rr", "r...r", ".....", "r...r", "rr.rr" });
        public static Sprite IconFast => Get("i_fast", new[] { "r...r..", "rr..rr.", "rrr.rrr", "rr..rr.", "r...r.." });

        /// <summary>Bong bóng 9x9 (đuôi chỉ xuống), biểu tượng 5x5 đặt ở ô (2,2).</summary>
        public static Sprite Bubble => Get("bubble", new[]
        {
            ".#######.",
            "#ppppppp#",
            "#ppppppp#",
            "#ppppppp#",
            "#ppppppp#",
            "#ppppppp#",
            ".#######.",
            "...#p#...",
            "....#....",
        });

        /// <summary>Ô vuông 1x1 trắng, pivot góc dưới-trái: tô màu + kéo giãn để vẽ thanh, nền.</summary>
        public static Sprite White
        {
            get
            {
                if (Cache.TryGetValue("white", out var s)) return s;
                s = Make("white", 1, 1, new[] { new Color32(255, 255, 255, 255) }, Vector2.zero);
                Cache["white"] = s;
                return s;
            }
        }

        // ------------------------------------------------------------------ dựng sprite

        static Sprite Get(string key, string[] rows)
        {
            if (Cache.TryGetValue(key, out var cached)) return cached;
            int h = rows.Length, w = 0;
            foreach (var r in rows) w = Mathf.Max(w, r.Length);

            var px = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                if (rows[row].Length != w) Debug.LogWarning($"[PixelSprites] '{key}' dòng {row} dài {rows[row].Length}, cần {w}");
                for (int x = 0; x < w; x++)
                {
                    char ch = x < rows[row].Length ? rows[row][x] : '.';
                    if (!Colors.TryGetValue(ch, out var c))
                    {
                        Debug.LogWarning($"[PixelSprites] '{key}' có ký tự lạ '{ch}'");
                        c = new Color32(255, 0, 255, 255);
                    }
                    px[(h - 1 - row) * w + x] = c; // dòng đầu tiên của bản vẽ là đỉnh ảnh
                }
            }

            var sprite = Make(key, w, h, px, new Vector2(0.5f, 0f));
            Cache[key] = sprite;
            return sprite;
        }

        static Sprite Make(string name, int w, int h, Color32[] px, Vector2 pivot)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = name
            };
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, 1f);
        }
    }
}
