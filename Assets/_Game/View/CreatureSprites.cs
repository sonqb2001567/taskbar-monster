using System;
using System.Collections.Generic;
using TaskbarMonster.Core;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Hình các loài thú, vẽ bằng code từ vài hình cơ bản (elip, chữ nhật) rồi tự viền — đổi cỡ theo
    /// giai đoạn chỉ cần đổi vài tham số. Chó, mèo, rồng nhìn nghiêng quay sang phải (PetView lật hình
    /// khi đi sang trái); slime nhìn thẳng. Mỗi hình có bản nhắm mắt cho lúc ngủ / ngáp.
    /// Bảng màu riêng (không dùng chung ký tự với PixelSprites để khỏi đụng nhau).
    /// </summary>
    public static partial class PixelSprites
    {
        static readonly Dictionary<char, Color32> CreatureColors = new Dictionary<char, Color32>
        {
            { 'E', new Color32(20, 25, 30, 255) },     // mắt
            { 'w', new Color32(255, 255, 255, 255) },  // ánh mắt / bóng sáng
            { 'r', new Color32(214, 52, 60, 255) },    // khăn, vòng cổ, ngọc vương miện
            { 'Y', new Color32(255, 214, 90, 255) },   // vàng (vương miện, chuông, sừng rồng lửa)
            { 'e', new Color32(244, 236, 214, 255) },  // vỏ trứng
            // chó golden
            { 'y', new Color32(226, 170, 84, 255) },
            { 's', new Color32(178, 118, 52, 255) },
            { 'l', new Color32(248, 220, 160, 255) },
            { 'n', new Color32(40, 30, 30, 255) },
            { 'p', new Color32(236, 120, 140, 255) },
            { 'G', new Color32(244, 200, 110, 255) },  // lông vàng óng (Alpha)
            // mèo mướp
            { 'c', new Color32(156, 162, 176, 255) },
            { 'S', new Color32(96, 102, 120, 255) },
            { 'W', new Color32(232, 234, 240, 255) },
            { 'k', new Color32(236, 140, 160, 255) },
            { 'O', new Color32(236, 150, 70, 255) },   // đốm cam (Mèo Thần Tài)
            // rồng
            { 'd', new Color32(214, 82, 62, 255) },
            { 'D', new Color32(150, 46, 44, 255) },
            { 'B', new Color32(248, 204, 102, 255) },
            { 'h', new Color32(244, 232, 200, 255) },
            { 'F', new Color32(250, 140, 46, 255) },   // thân cam (Rồng Lửa)
            // slime
            { 'm', new Color32(92, 207, 176, 255) },
            { 'M', new Color32(31, 74, 64, 255) },
        };

        static Color32 OutlineOf(string speciesId) => speciesId switch
        {
            "golden" => new Color32(74, 46, 28, 255),
            "cat" => new Color32(54, 58, 72, 255),
            "dragon" => new Color32(76, 26, 30, 255),
            _ => new Color32(31, 74, 64, 255),
        };

        /// <summary>Hình một con thú theo loài và giai đoạn (trứng có hình riêng theo loài).</summary>
        public static Sprite Pet(string speciesId, Stage stage, bool eyesClosed)
        {
            if (stage == Stage.Egg) return EggOf(speciesId);
            string id = SpeciesCatalog.Get(speciesId).Id;
            if (id == "slime" && stage != Stage.Alpha)
                return stage == Stage.Baby ? Slime(10, 8, eyesClosed)
                     : stage == Stage.Teen ? Slime(13, 11, eyesClosed)
                     : Slime(16, 14, eyesClosed);

            string key = $"pet_{id}_{(int)stage}{(eyesClosed ? "z" : "")}";
            if (Cache.TryGetValue(key, out var cached)) return cached;

            int size = Math.Min((int)stage, 3); // Alpha dùng khung trưởng thành
            bool alpha = stage == Stage.Alpha;
            CGrid g; char body;
            switch (id)
            {
                case "golden": g = Dog(size, alpha); body = alpha ? 'G' : 'y'; break;
                case "cat": g = Cat(size, alpha); body = alpha ? 'W' : 'c'; break;
                case "dragon": g = Dragon(size, alpha); body = alpha ? 'F' : 'd'; break;
                default: g = SlimeKing(); body = 'm'; break;
            }
            if (eyesClosed) g.CloseEyes(body);
            var sprite = g.ToSprite(key, OutlineOf(id));
            Cache[key] = sprite;
            return sprite;
        }

        /// <summary>Trứng theo loài: cùng dáng, đốm khác màu và kiểu.</summary>
        public static Sprite EggOf(string speciesId)
        {
            string id = SpeciesCatalog.Get(speciesId).Id;
            string key = "egg_" + id;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var g = new CGrid(9, 11);
            g.Ell(4.5, 4.6, 4.0, 4.6, 'e');
            g.Ell(4.5, 6.5, 3.6, 3.6, 'e');
            (char c, int[] xy) spots = id switch
            {
                "golden" => ('y', new[] { 2, 2, 3, 2, 6, 4, 6, 5, 3, 7, 4, 7 }),
                "cat" => ('S', new[] { 1, 3, 2, 3, 3, 3, 5, 6, 6, 6, 7, 6, 3, 8, 4, 8 }),
                "dragon" => ('d', new[] { 2, 2, 4, 2, 6, 2, 3, 4, 5, 4, 2, 6, 4, 6, 6, 6, 3, 8, 5, 8 }),
                _ => ('m', new[] { 2, 3, 3, 3, 6, 6, 5, 7, 3, 8 }),
            };
            for (int i = 0; i < spots.xy.Length; i += 2) g.Put(spots.xy[i], spots.xy[i + 1], spots.c);
            g.Outline();
            var sprite = g.ToSprite(key, new Color32(80, 70, 60, 255));
            Cache[key] = sprite;
            return sprite;
        }

        // ------------------------------------------------------------------ từng loài

        static CGrid Dog(int stage, bool alpha)
        {
            double w, h, bx, by, brx, bry, hx, hy, hr; int leg, tail;
            switch (stage)
            {
                case 1: (w, h, bx, by, brx, bry, hx, hy, hr, leg, tail) = (14, 11, 6, 4.5, 4.2, 2.6, 10, 7.2, 3.3, 2, 2); break;
                case 2: (w, h, bx, by, brx, bry, hx, hy, hr, leg, tail) = (17, 13, 7.5, 5.2, 5.6, 3.0, 12.6, 8.6, 3.5, 3, 3); break;
                default: (w, h, bx, by, brx, bry, hx, hy, hr, leg, tail) = (20, 15, 9, 6, 7.0, 3.4, 15.2, 10, 3.8, 3, 4); break;
            }
            var g = new CGrid((int)w, (int)h);
            // chân xa (tối) rồi chân gần
            int fx = (int)(bx + brx * 0.55), bkx = (int)(bx - brx * 0.6);
            g.Rect(bkx + 1, 0, bkx + 2, leg, 's'); g.Rect(fx + 1, 0, fx + 2, leg, 's');
            g.Rect(bkx, 0, bkx + 1, leg, 'y'); g.Rect(fx, 0, fx + 1, leg, 'y');
            // đuôi lông xù vẫy lên
            int t0x = (int)(bx - brx) + 1, t0y = (int)(by + bry * 0.4);
            for (int i = 0; i <= tail; i++)
            {
                g.Put(t0x - i, t0y + i, 'y');
                g.Put(t0x - i - 1, t0y + i, i > 0 ? 'l' : 'y');
                g.Put(t0x - i, t0y + i + 1, 'y');
            }
            g.Ell(bx, by, brx, bry, 'y');
            g.Ell(bx + 0.5, by - bry * 0.55, brx * 0.8, bry * 0.5, 'l', (x, y) => y < by - 0.6); // bụng sáng
            // đầu, cổ, mõm, lưỡi, tai cụp, mắt
            g.Ell(hx - 1, hy - hr * 0.8, 1.8, 1.6, 'y');
            g.Ell(hx, hy, hr, hr * 0.95, 'y');
            int mx0 = (int)(hx + hr * 0.45), my = (int)(hy - hr * 0.45);
            g.Rect(mx0, my, (int)(hx + hr + 1), my + 1, 'l');
            g.Put((int)(hx + hr + 1), my + 1, 'n');
            if (stage > 1) g.Put((int)(hx + hr * 0.4), my - 1, 'p');
            g.Ell(hx - hr * 0.45, hy - 0.2, 1.3, hr * 0.62, 's');
            int ex = (int)(hx + hr * 0.25), ey = (int)(hy + hr * 0.1);
            g.Put(ex, ey, 'E'); g.Put(ex, ey + 1, 'E');
            if (alpha)
            {
                // Golden Huyền thoại: khăn quàng đỏ, bộ lông vàng óng
                int ny = (int)(hy - hr * 0.95);
                g.Rect((int)(hx - 2), ny, (int)(hx + 1), ny + 1, 'r');
                g.Put((int)(hx - 2), ny - 1, 'r');
                g.Recolor((x, y, c) => c == 'y' ? 'G' : c == 's' ? 'y' : c);
            }
            g.Outline();
            return g;
        }

        static CGrid Cat(int stage, bool alpha)
        {
            double w, h, bx, by, brx, bry, hx, hy, hr; int leg, tail;
            switch (stage)
            {
                case 1: (w, h, bx, by, brx, bry, hx, hy, hr, leg, tail) = (13, 11, 5.6, 3.6, 3.8, 2.4, 9.2, 6.4, 3.0, 1, 3); break;
                case 2: (w, h, bx, by, brx, bry, hx, hy, hr, leg, tail) = (16, 13, 7, 4.4, 5.0, 2.8, 11.6, 7.8, 3.2, 2, 4); break;
                default: (w, h, bx, by, brx, bry, hx, hy, hr, leg, tail) = (19, 15, 8.5, 5, 6.4, 3.1, 14.2, 9, 3.5, 2, 6); break;
            }
            var g = new CGrid((int)w + (alpha ? 2 : 0), (int)h);
            int fx = (int)(bx + brx * 0.55), bkx = (int)(bx - brx * 0.6);
            g.Rect(bkx + 1, 0, bkx + 1, leg, 'S'); g.Rect(fx + 1, 0, fx + 1, leg, 'S');
            g.Rect(bkx, 0, bkx, leg, 'c'); g.Rect(fx, 0, fx, leg, 'c');
            // đuôi dựng cong
            int tx = (int)(bx - brx) + 1, ty = (int)by;
            g.Put(tx, ty, 'c'); g.Put(tx - 1, ty + 1, 'c');
            for (int i = 1; i < tail; i++) g.Put(tx - 1, ty + 1 + i, 'c');
            g.Put(tx, ty + tail, 'c');
            g.Ell(bx, by, brx, bry, 'c');
            g.Recolor((x, y, c) => c == 'c' && x % 3 == 0 && y >= by ? 'S' : c); // sọc lưng
            g.Ell(bx + 0.5, by - bry * 0.6, brx * 0.75, bry * 0.45, 'W', (x, y) => y < by - 0.6);
            g.Ell(hx, hy, hr, hr * 0.9, 'c');
            // tai nhọn
            foreach (double ox in new[] { -0.55, 0.45 })
            {
                int x0 = (int)(hx + hr * ox), y0 = (int)(hy + hr * 0.6);
                g.Put(x0, y0 + 1, 'c'); g.Put(x0 + 1, y0 + 1, 'c'); g.Put(x0, y0 + 2, 'c');
                if (ox > 0) g.Put(x0 + 1, y0 + 1, 'k');
            }
            // sọc trán, má trắng, mũi hồng, mắt
            g.Put((int)hx, (int)(hy + hr * 0.55), 'S'); g.Put((int)hx - 1, (int)(hy + hr * 0.4), 'S');
            g.Rect((int)(hx + hr * 0.3), (int)(hy - hr * 0.5), (int)(hx + hr * 0.9), (int)(hy - hr * 0.2), 'W');
            g.Put((int)(hx + hr * 0.95), (int)(hy - hr * 0.2), 'k');
            int ex = (int)(hx + hr * 0.35), ey = (int)hy;
            g.Put(ex, ey, 'E'); g.Put(ex, ey + 1, 'E');
            if (alpha)
            {
                // Mèo Thần Tài: lông trắng đốm cam, vòng cổ đỏ chuông vàng, giơ chân vẫy cạnh má
                g.Recolor((x, y, c) => c == 'c' || c == 'S' ? 'W' : c);
                g.Recolor((x, y, c) => c == 'W' && y >= by + 0.5 && x < bx + 1 ? 'O' : c);
                g.Recolor((x, y, c) => c == 'W' && y >= hy + hr * 0.5 ? 'O' : c);
                int ny = (int)(hy - hr * 0.85);
                g.Rect((int)(hx - 2), ny, (int)(hx + 1), ny, 'r');
                g.Put((int)hx, ny - 1, 'Y');
                int px = (int)(hx + hr) + 1;
                g.Rect(px, (int)(hy - hr * 0.6), px, (int)(hy + hr * 0.3), 'W');
                g.Put(px, (int)(hy + hr * 0.3) + 1, 'W');
            }
            g.Outline();
            return g;
        }

        static CGrid Dragon(int stage, bool alpha)
        {
            double w, h, bx, by, brx, bry, hx, hy, hr; int leg, wing;
            switch (stage)
            {
                case 1: (w, h, bx, by, brx, bry, hx, hy, hr, leg, wing) = (14, 11, 6, 3.8, 4.0, 2.8, 10, 6.8, 3.0, 1, 2); break;
                case 2: (w, h, bx, by, brx, bry, hx, hy, hr, leg, wing) = (17, 14, 7.5, 4.6, 5.2, 3.2, 12.4, 8.6, 3.2, 2, 3); break;
                default: (w, h, bx, by, brx, bry, hx, hy, hr, leg, wing) = (21, 17, 9.5, 5.4, 6.6, 3.6, 15.6, 10.2, 3.5, 2, 4); break;
            }
            var g = new CGrid((int)w, (int)h);
            int fx = (int)(bx + brx * 0.5), bkx = (int)(bx - brx * 0.55);
            g.Rect(bkx + 1, 0, bkx + 2, leg, 'D'); g.Rect(fx + 1, 0, fx + 1, leg, 'D');
            g.Rect(bkx, 0, bkx + 1, leg, 'd'); g.Rect(fx, 0, fx, leg, 'd');
            // đuôi nằm dài, chóp đuôi sáng
            int tx = (int)(bx - brx) + 1, ty = (int)(by - bry * 0.3);
            for (int i = 0; i < 3 + stage; i++) g.Put(tx - i, ty, 'd');
            g.Put(tx - 3 - stage + 1, ty + 1, 'h');
            g.Ell(bx, by, brx, bry, 'd');
            g.Ell(bx + 0.8, by - bry * 0.5, brx * 0.7, bry * 0.5, 'B', (x, y) => y < by - 0.5); // bụng vàng
            // cánh nhỏ trên lưng
            int wx = (int)(bx - 1), wy = (int)(by + bry * 0.6);
            for (int i = 0; i < wing; i++)
                for (int j = 0; j < wing - i; j++) g.Put(wx + j - i, wy + i, 'D');
            // cổ, đầu, mõm dài, lỗ mũi, sừng, mắt
            g.Ell(hx - 0.8, hy - hr * 0.8, 1.6, 1.8, 'd');
            g.Ell(hx, hy, hr, hr * 0.9, 'd');
            g.Rect((int)(hx + hr * 0.4), (int)(hy - hr * 0.6), (int)(hx + hr + 0.6), (int)(hy - hr * 0.1), 'd');
            g.Put((int)(hx + hr + 0.6), (int)(hy - hr * 0.1), 'D');
            int hornX = (int)(hx - hr * 0.3), hornY = (int)(hy + hr * 0.9);
            g.Put(hornX, hornY, 'h'); g.Put(hornX - 1, hornY + 1, 'h');
            int ex = (int)(hx + hr * 0.2), ey = (int)(hy + hr * 0.05);
            g.Put(ex, ey, 'E'); g.Put(ex, ey + 1, 'E');
            if (alpha)
            {
                // Rồng Lửa: thân cam, lưng đỏ sẫm, sừng vàng, chóp đuôi cháy
                g.Recolor((x, y, c) => c == 'd' ? 'F' : c == 'h' ? 'Y' : c == 'D' ? 'd' : c);
                g.Recolor((x, y, c) => c == 'F' && y >= by + bry * 0.55 && x < hx - 1 ? 'd' : c);
                int t = tx - 3 - stage;
                g.Put(t, ty + 1, 'Y'); g.Put(t, ty + 2, 'F'); g.Put(t - 1, ty + 1, 'F'); g.Put(t + 1, ty + 2, 'Y');
            }
            g.Outline();
            return g;
        }

        /// <summary>Slime Vua: slime to hơn trưởng thành một chút, đội vương miện vàng.</summary>
        static CGrid SlimeKing()
        {
            const int w = 18, h = 15;
            var g = new CGrid(w, h + 3);
            int flat = Math.Max(1, (int)Math.Round(h * 0.3, MidpointRounding.ToEven));
            bool Inside(int x, int y)
            {
                if (x < 0 || x >= w || y < 0 || y >= h) return false;
                double half = y <= flat
                    ? (y == 0 ? w / 2.0 - 1 : w / 2.0 - 0.5)
                    : (w / 2.0 - 0.5) * Math.Sqrt(Math.Max(0, 1 - Math.Pow((y - flat) / (h - flat + 0.5), 2)));
                return Math.Abs(x + 0.5 - w / 2.0) <= half;
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (Inside(x, y))
                        g.Put(x, y, Inside(x + 1, y) && Inside(x - 1, y) && Inside(x, y + 1) && Inside(x, y - 1) ? 'm' : 'M');
            int ey = (int)Math.Round(h * 0.42, MidpointRounding.ToEven);
            int e1 = (int)Math.Round(w * 0.3, MidpointRounding.ToEven), e2 = w - 1 - e1;
            foreach (int x in new[] { e1, e2 }) { g.Put(x, ey, 'E'); g.Put(x, ey + 1, 'E'); }
            g.Put(e1 - 1, (int)Math.Round(h * 0.72, MidpointRounding.ToEven), 'w');
            g.Put(e1, (int)Math.Round(h * 0.8, MidpointRounding.ToEven), 'w');
            int cx = w / 2, top = h - 1;
            for (int x = cx - 3; x < cx + 3; x++) { g.Put(x, top, 'Y'); g.Put(x, top + 1, 'Y'); }
            foreach (int x in new[] { cx - 3, cx - 1, cx + 2 }) g.Put(x, top + 2, 'Y');
            g.Put(cx - 1, top + 1, 'r');
            g.Outline('M');
            return g;
        }

        // ------------------------------------------------------------------ lưới vẽ

        /// <summary>Lưới ký tự, y = 0 là đáy. Ký tự 'o' là viền (màu theo loài khi đổi ra hình).</summary>
        sealed class CGrid
        {
            readonly char[,] g;
            public readonly int W, H;

            public CGrid(int w, int h)
            {
                W = w; H = h;
                g = new char[h, w];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) g[y, x] = '.';
            }

            public void Put(int x, int y, char c) { if (x >= 0 && x < W && y >= 0 && y < H) g[y, x] = c; }
            char Get(int x, int y) => x >= 0 && x < W && y >= 0 && y < H ? g[y, x] : '.';

            public void Ell(double cx, double cy, double rx, double ry, char c, Func<int, int, bool> cond = null)
            {
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        double dx = (x + 0.5 - cx) / rx, dy = (y + 0.5 - cy) / ry;
                        if (dx * dx + dy * dy <= 1 && (cond == null || cond(x, y))) g[y, x] = c;
                    }
            }

            public void Rect(int x0, int y0, int x1, int y1, char c)
            {
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Put(x, y, c);
            }

            public void Recolor(Func<int, int, char, char> f)
            {
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) g[y, x] = f(x, y, g[y, x]);
            }

            /// <summary>Ô trống cạnh (4 hướng) ô có màu thì thành viền.</summary>
            public void Outline(char oc = 'o')
            {
                var add = new List<(int, int)>();
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        if (g[y, x] != '.') continue;
                        bool Solid(char c) => c != '.' && c != oc;
                        if (Solid(Get(x + 1, y)) || Solid(Get(x - 1, y)) || Solid(Get(x, y + 1)) || Solid(Get(x, y - 1)))
                            add.Add((x, y));
                    }
                foreach (var (x, y) in add) g[y, x] = oc;
            }

            /// <summary>Mắt mở (2 ô dọc 'E') thành mắt nhắm: một gạch ngang 2 ô ở hàng dưới.</summary>
            public void CloseEyes(char body)
            {
                var eyes = new List<(int x, int y)>();
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (g[y, x] == 'E') eyes.Add((x, y));
                if (eyes.Count == 0) return;
                int low = int.MaxValue;
                foreach (var (x, y) in eyes)
                {
                    low = Math.Min(low, y);
                    char left = Get(x - 1, y);
                    g[y, x] = left == 'E' || left == 'o' || left == 'M' || left == '.' ? body : left;
                }
                foreach (var (x, y) in eyes)
                    if (y == low) { Put(x, y, 'E'); Put(x - 1, y, 'E'); }
            }

            public Sprite ToSprite(string key, Color32 outline)
            {
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        char c = g[y, x];
                        px[y * W + x] = c == '.' ? new Color32(0, 0, 0, 0)
                            : c == 'o' ? outline
                            : CreatureColors.TryGetValue(c, out var col) ? col : new Color32(255, 0, 255, 255);
                    }
                return Make(key, W, H, px, new Vector2(0.5f, 0f));
            }

            /// <summary>Các dòng chữ (dòng trên cùng trước) — để xem trước / kiểm tra.</summary>
            public string[] Rows()
            {
                var rows = new string[H];
                for (int y = 0; y < H; y++)
                {
                    var line = new char[W];
                    for (int x = 0; x < W; x++) line[x] = g[y, x];
                    rows[H - 1 - y] = new string(line);
                }
                return rows;
            }
        }
    }
}
