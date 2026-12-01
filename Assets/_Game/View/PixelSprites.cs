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
    public static partial class PixelSprites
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
            { 'o', new Color32(118, 140, 56, 255) },   // mùi hôi / lá quả mọng
            { 'G', new Color32(110, 210, 110, 255) },  // dấu tích xanh
            { 'L', new Color32(240, 176, 72, 255) },   // quai giỏ (gỗ sáng)
            { 'N', new Color32(176, 104, 40, 255) },   // quai giỏ (mặt trong, tối hơn) / gỗ ổ
            { 'P', new Color32(176, 132, 214, 255) },  // nệm ổ ngủ
            { 'Q', new Color32(214, 186, 240, 255) },  // nệm ổ ngủ (chỗ sáng)
            { 'R', new Color32(160, 40, 52, 255) },    // mái cối xay (mặt tối)
            { 'D', new Color32(60, 66, 86, 255) },     // cửa cối xay
            { 'K', new Color32(170, 130, 84, 255) },   // máng gỗ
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

        /// <summary>Chiều cao phần thân giỏ (pixel ảnh, kể cả hàng quả); phía trên là quai.</summary>
        public const int BasketBodyHeight = 5;

        /// <summary>
        /// Giỏ thức ăn hiếm có quai gỗ sáng dày 2 pixel (dễ thấy, dễ cầm), thấy được tối đa
        /// 3 quả trên miệng giỏ.
        /// </summary>
        public static Sprite Basket(int count)
        {
            int shown = Mathf.Clamp(count, 0, 3);
            string key = "basket2_" + shown;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            char[] top = ".LN.....NL.".ToCharArray();   // chân quai cắm xuống miệng giỏ
            int[][] spots = { new int[0], new[] { 5 }, new[] { 4, 6 }, new[] { 3, 5, 7 } };
            foreach (int x in spots[shown]) top[x] = 'r';
            return Get(key, new[]
            {
                "...LLLLL...", // quai: cầm vào đây để dời giỏ
                "..LNNNNNL..",
                ".LN.....NL.",
                new string(top),
                "#kkkkkkkkk#",
                "#bkbkbkbkb#",
                "#kbkbkbkbk#",
                ".#########.",
            });
        }

        /// <summary>
        /// Chong chóng: đầu 9x9 bốn cánh bốn màu trên que gỗ. Mỗi cánh là một nêm 45°; khung
        /// hình lẻ xoay thêm 45° nên 8 khung là đủ một vòng. Sinh bằng code thay vì vẽ tay để
        /// các khung khớp nhau tuyệt đối.
        /// </summary>
        public const int PinwheelFrames = 8;

        public static Sprite Pinwheel(int frame)
        {
            frame = ((frame % PinwheelFrames) + PinwheelFrames) % PinwheelFrames;
            string key = "pinwheel" + frame;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            const int size = 9, stick = 7;
            char[] blades = { 'r', 'y', 'W', 'G' };
            float offset = (frame % 2) * 45f;
            int shift = frame / 2;
            var rows = new string[size + stick];
            for (int row = 0; row < size; row++)
            {
                var line = new char[size];
                for (int x = 0; x < size; x++)
                {
                    int dx = x - 4, dy = 4 - row; // y hướng lên
                    char c = '.';
                    if (dx == 0 && dy == 0) c = '#';
                    else if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) <= 4 && Mathf.Sqrt(dx * dx + dy * dy) <= 4.6f)
                    {
                        // +1° để điểm nằm đúng trên trục / đường chéo luôn về một phía
                        float deg = Mathf.Repeat(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg - offset + 1f, 360f);
                        int wedge = (int)(deg / 45f);
                        if (wedge % 2 == 0) c = blades[((wedge / 2 - shift) % 4 + 4) % 4];
                    }
                    line[x] = c;
                }
                rows[row] = new string(line);
            }
            for (int i = 0; i < stick; i++) rows[size + i] = i == stick - 1 ? "...###..." : "....N....";
            return Get(key, rows);
        }

        /// <summary>
        /// Cối xay gió, một khối liền rộng 21 (cột giữa nằm đúng tâm): tháp trắng mái đỏ, bốn cánh buồm,
        /// máng gỗ ngay dưới chân tháp hiện lượng đồ ăn (rỗng / vơi / đầy / đầy có ngọn).
        /// Cánh có 2 khung (dấu cộng / chữ X): cánh đối xứng 4 phía nên xen kẽ 2 khung là quay đều, 8 bước một vòng.
        /// </summary>
        public const int MillBladeFrames = 2;

        public static Sprite Mill(int frame, int food, int capacity)
        {
            frame = ((frame % MillBladeFrames) + MillBladeFrames) % MillBladeFrames;
            int cap = Mathf.Max(1, capacity);
            food = Mathf.Clamp(food, 0, cap);
            int level = food == 0 ? 0 : food * 2 <= cap ? 1 : food < cap ? 2 : 3;
            string key = $"mill{frame}_{level}";
            if (Cache.TryGetValue(key, out var cached)) return cached;

            const int w = 21, h = 28, cx = 10, hubY = 19;
            var g = NewGrid(w, h);
            void Put(int x, int y, char c) { if (x >= 0 && x < w && y >= 0 && y < h) g[y, x] = c; }

            // Tháp: thon dần lên, mặt phải tối hơn, vài vệt đá
            for (int y = 0; y <= 15; y++)
            {
                int hw = Mathf.RoundToInt((13f + (9f - 13f) * y / 15f) / 2f);
                for (int x = cx - hw; x <= cx + hw; x++) Put(x, y, x >= cx + hw - 1 ? 'q' : 'w');
            }
            for (int y = 4; y <= 14; y += 5) { Put(cx - 3, y, 'q'); Put(cx + 2, y + 2, 'q'); }
            for (int y = 0; y <= 8; y++) for (int x = cx - 2; x <= cx + 2; x++) Put(x, y, 'D'); // máng che nửa dưới cửa
            // Mái chóp nhô cao sau trục cánh
            int[] roofHalf = { 6, 5, 4, 3, 1 };
            for (int i = 0; i < roofHalf.Length; i++)
                for (int x = cx - roofHalf[i]; x <= cx + roofHalf[i]; x++)
                    Put(x, 16 + i, x >= cx + roofHalf[i] - 1 && roofHalf[i] > 1 ? 'R' : 'r');

            // Cánh và máng nằm trước tháp: vẽ ở lớp trước để có viền tối tách khỏi tháp trắng phía sau
            var front = new bool[h, w];
            void Front(int x, int y, char c)
            {
                if (x < 0 || x >= w || y < 0 || y >= h) return;
                g[y, x] = c;
                front[y, x] = true;
            }
            const int len = 7;
            int[,] dirs = frame == 0
                ? new[,] { { 0, 1, 1, 0 }, { 1, 0, 0, -1 }, { 0, -1, -1, 0 }, { -1, 0, 0, 1 } }
                : new[,] { { 1, 1, 1, -1 }, { 1, -1, -1, -1 }, { -1, -1, -1, 1 }, { -1, 1, 1, 1 } };
            for (int b = 0; b < 4; b++)
            {
                int dx = dirs[b, 0], dy = dirs[b, 1], px = dirs[b, 2], py = dirs[b, 3];
                int n = frame == 0 ? len : len - 2; // cánh chéo ngắn bớt cho cân với cánh thẳng
                for (int t = 1; t <= n; t++) Front(cx + dx * t, hubY + dy * t, 'g');
                for (int t = 3; t <= n; t++)
                {
                    Front(cx + dx * t + px, hubY + dy * t + py, 'w');
                    if (frame == 0) Front(cx + dx * t + px * 2, hubY + dy * t + py * 2, 'w');
                    else
                    {
                        // cánh chéo: lấp kín dải bậc thang bên cạnh trục
                        Front(cx + dx * t + px, hubY + dy * t, 'w');
                        Front(cx + dx * t, hubY + dy * t + py, 'w');
                    }
                }
            }
            Front(cx, hubY, 'g');

            // Máng ăn ngay dưới chân tháp, rộng 15 (hơn chân tháp một chút)
            const int th = 7;
            for (int y = 0; y <= 3; y++) for (int x = cx - th; x <= cx + th; x++) Front(x, y, 'K');
            for (int x = cx - th + 2; x <= cx + th - 2; x++) Front(x, 1, 'N'); // vân ván gỗ
            for (int x = cx - th + 1; x <= cx + th - 1; x++) Front(x, 3, 'i');
            if (level >= 1) for (int x = cx - 4; x <= cx + 4; x++) Front(x, 3, 'f');
            if (level >= 2) for (int x = cx - th + 1; x <= cx + th - 1; x++) Front(x, 3, 'f');
            if (level >= 3) for (int x = cx - 4; x <= cx + 4; x++) Front(x, 4, 'f');

            OutlineFront(g, front);
            g[hubY, cx] = '#';
            return Get(key, GridRows(g));
        }

        /// <summary>Đồng xu 5x5 (thưởng nhiệm vụ, giá trong Cửa hàng).</summary>
        public static Sprite Coin => Get("coin", new[]
        {
            ".NNN.",
            "NwyyN",
            "NyLyN",
            "NyyyN",
            ".NNN.",
        });

        /// <summary>
        /// Tấm bảng thu nhỏ dải. Bình thường: cọc gỗ + bảng có con mắt mở (bấm để ẩn).
        /// Thu nhỏ: bảng bé sát taskbar, mắt nhắm (bấm để hiện lại). alert: chấm đỏ "!" ở góc
        /// khi có con cần để ý. Rộng 15, cột giữa là tâm nên đổi qua lại không bị lệch.
        /// </summary>
        public static Sprite Sign(bool mini, bool alert)
        {
            string key = $"sign{(mini ? "m" : "")}{(alert ? "!" : "")}";
            if (Cache.TryGetValue(key, out var cached)) return cached;

            const int w = 15;
            int boardTop = mini ? 5 : 11;
            int h = alert ? boardTop + 5 : boardTop + 2;
            var g = NewGrid(w, h);
            void Put(int x, int y, char c) { if (x >= 0 && x < w && y >= 0 && y < h) g[y, x] = c; }
            void Fill(int x0, int y0, int x1, int y1, char c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Put(x, y, c); }

            if (!mini)
            {
                Fill(6, 0, 8, 4, 'N');          // cọc
                Fill(2, 5, 12, 11, 'K');        // bảng
                Fill(3, 5, 11, 5, 'N');         // mép dưới tối
                // mắt mở
                Fill(5, 8, 10, 8, 'w');
                Fill(6, 7, 9, 7, 'w');
                Fill(6, 9, 9, 9, 'w');
                Fill(7, 8, 8, 8, 'D');
            }
            else
            {
                Put(7, 0, 'N');                 // chân ngắn
                Fill(4, 1, 10, 5, 'K');         // bảng bé
                Fill(5, 1, 9, 1, 'N');
                // mắt nhắm: một gạch, hai sợi mi
                Fill(5, 3, 9, 3, 'D');
                Put(6, 2, 'D'); Put(8, 2, 'D');
            }
            if (alert)
            {
                // chấm đỏ có dấu "!" chồng lên góc trên bên phải bảng
                int bx = mini ? 9 : 10, by = boardTop - 1;
                Fill(bx, by, bx + 4, by + 4, 'r');
                Put(bx, by, '.'); Put(bx + 4, by, '.'); Put(bx, by + 4, '.'); Put(bx + 4, by + 4, '.');
                Put(bx + 2, by + 3, 'w'); Put(bx + 2, by + 2, 'w'); // thân dấu chấm than
                Put(bx + 2, by, 'w');                               // chấm
            }
            return Get(key, GridRows(g));
        }

        static char[,] NewGrid(int w, int h)
        {
            var g = new char[h, w]; // g[y, x], y = 0 là đáy
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) g[y, x] = '.';
            return g;
        }

        /// <summary>Viền tối quanh các ô lớp trước, đè lên phần phía sau (không đè ô trống).</summary>
        static void OutlineFront(char[,] g, bool[,] front)
        {
            int h = g.GetLength(0), w = g.GetLength(1);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (front[y, x] || g[y, x] == '.') continue;
                    if ((x > 0 && front[y, x - 1]) || (x < w - 1 && front[y, x + 1])
                        || (y > 0 && front[y - 1, x]) || (y < h - 1 && front[y + 1, x]))
                        g[y, x] = '#';
                }
        }

        /// <summary>Viền tối quanh mọi thứ rồi đổi lưới (đáy ở y = 0) thành các dòng cho Get (dòng trên cùng trước).</summary>
        static string[] GridRows(char[,] g)
        {
            int h = g.GetLength(0), w = g.GetLength(1);
            bool Solid(int x, int y) => g[y, x] != '.' && g[y, x] != '#';
            var rows = new string[h];
            for (int y = 0; y < h; y++)
            {
                var line = new char[w];
                for (int x = 0; x < w; x++)
                {
                    char c = g[y, x];
                    if (c == '.' && ((x > 0 && Solid(x - 1, y)) || (x < w - 1 && Solid(x + 1, y))
                                     || (y > 0 && Solid(x, y - 1)) || (y < h - 1 && Solid(x, y + 1))))
                        c = '#';
                    line[x] = c;
                }
                rows[h - 1 - y] = new string(line);
            }
            return rows;
        }

        /// <summary>Ổ ngủ: khung gỗ, nệm tím, đủ chỗ cho hai con.</summary>
        public static Sprite Bed => Get("bed", new[]
        {
            ".LL........................LL.",
            "#LLQQQQQQQQQQQQQQQQQQQQQQQQLL#",
            "#LPPPPPPPPPPPPPPPPPPPPPPPPPPL#",
            "#LLLLLLLLLLLLLLLLLLLLLLLLLLLL#",
            "#NNNNNNNNNNNNNNNNNNNNNNNNNNNN#",
            ".############################.",
        });

        /// <summary>Con trỏ chuột pixel cho hình minh hoạ hướng dẫn (đầu nhọn ở góc trên-trái).</summary>
        public static Sprite Cursor => Get("cursor", new[]
        {
            "#.....",
            "##....",
            "#w#...",
            "#ww#..",
            "#www#.",
            "#wwww#",
            "#ww###",
            "#w#...",
            "##....",
        });

        /// <summary>Quả mọng (thức ăn hiếm).</summary>
        public static Sprite Berry => Get("berry", new[]
        {
            "..o..",
            ".rrr.",
            "rrwrr",
            "rrrrr",
            ".rrr.",
        });

        public static Sprite IconCheck => Get("i_check", new[] { "....G", "...GG", "G.GG.", "GGG..", ".G..." });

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
