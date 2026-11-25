using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Font pixel nhỏ có đủ dấu tiếng Việt, C# thuần (không phụ thuộc Unity) để test được.
    ///
    /// Lưới mỗi dòng chữ cao 12 điểm, tính từ trên xuống:
    ///   5 hàng cho dấu (tối đa 2 dấu chồng nhau: mũ/trăng + thanh), 5 hàng thân chữ hoa,
    ///   2 hàng phần dưới chân (g, p, y, dấu nặng). Chữ thường cao 4 hàng.
    ///
    /// Chữ có dấu được tách bằng Unicode FormD thành chữ gốc + các dấu kết hợp, rồi ghép lại:
    /// dấu trên đặt chồng lên đầu chữ, dấu nặng đặt dưới chân, dấu móc (ơ, ư) gắn bên phải.
    /// Riêng đ/Đ không tách được nên có hình riêng.
    /// </summary>
    public static class PixelFontRaster
    {
        public const int MarkRows = 5;
        public const int BodyRows = 7;               // 5 hàng thân + 2 hàng dưới chân
        public const int LineHeight = MarkRows + BodyRows;
        public const int BaselineFromBottom = 2;     // đáy chữ (không tính phần dưới chân)
        const int Spacing = 1;

        // Hàng 0..4: thân chữ hoa (chữ thường dùng hàng 1..4), hàng 5..6: dưới chân.
        static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            ['A'] = G(".#.", "#.#", "###", "#.#", "#.#"),
            ['B'] = G("##.", "#.#", "##.", "#.#", "##."),
            ['C'] = G(".##", "#..", "#..", "#..", ".##"),
            ['D'] = G("##.", "#.#", "#.#", "#.#", "##."),
            ['E'] = G("###", "#..", "##.", "#..", "###"),
            ['F'] = G("###", "#..", "##.", "#..", "#.."),
            ['G'] = G(".##", "#..", "#.#", "#.#", ".##"),
            ['H'] = G("#.#", "#.#", "###", "#.#", "#.#"),
            ['I'] = G("###", ".#.", ".#.", ".#.", "###"),
            ['J'] = G("..#", "..#", "..#", "#.#", ".#."),
            ['K'] = G("#.#", "#.#", "##.", "#.#", "#.#"),
            ['L'] = G("#..", "#..", "#..", "#..", "###"),
            ['M'] = G("#...#", "##.##", "#.#.#", "#...#", "#...#"),
            ['N'] = G("#..#", "##.#", "#.##", "#..#", "#..#"),
            ['O'] = G(".#.", "#.#", "#.#", "#.#", ".#."),
            ['P'] = G("##.", "#.#", "##.", "#..", "#.."),
            ['Q'] = G(".#.", "#.#", "#.#", "#.#", ".##"),
            ['R'] = G("##.", "#.#", "##.", "#.#", "#.#"),
            ['S'] = G(".##", "#..", ".#.", "..#", "##."),
            ['T'] = G("###", ".#.", ".#.", ".#.", ".#."),
            ['U'] = G("#.#", "#.#", "#.#", "#.#", ".#."),
            ['V'] = G("#.#", "#.#", "#.#", ".#.", ".#."),
            ['W'] = G("#...#", "#...#", "#.#.#", "##.##", "#...#"),
            ['X'] = G("#.#", "#.#", ".#.", "#.#", "#.#"),
            ['Y'] = G("#.#", "#.#", ".#.", ".#.", ".#."),
            ['Z'] = G("###", "..#", ".#.", "#..", "###"),
            ['Đ'] = G(".##.", ".#.#", "####", ".#.#", ".##."),

            ['a'] = G("...", ".##", "#.#", "#.#", ".##"),
            ['b'] = G("#..", "##.", "#.#", "#.#", "##."),
            ['c'] = G("...", ".##", "#..", "#..", ".##"),
            ['d'] = G("..#", ".##", "#.#", "#.#", ".##"),
            ['đ'] = G(".###", ".##.", "#.#.", "#.#.", ".##."),
            ['e'] = G("...", ".#.", "###", "#..", ".##"),
            ['f'] = G(".##", "#..", "##.", "#..", "#.."),
            ['g'] = G("...", ".##", "#.#", "#.#", ".##", "..#", ".#."),
            ['h'] = G("#..", "##.", "#.#", "#.#", "#.#"),
            ['i'] = G("#", ".", "#", "#", "#"),
            ['ı'] = G(".", "#", "#", "#", "#"),               // i không chấm, dùng khi có dấu
            ['j'] = G(".#", "..", ".#", ".#", ".#", ".#", "#."),
            ['k'] = G("#..", "#.#", "##.", "#.#", "#.#"),
            ['l'] = G("#.", "#.", "#.", "#.", ".#"),
            ['m'] = G(".....", "##.#.", "#.#.#", "#.#.#", "#.#.#"),
            ['n'] = G("...", "##.", "#.#", "#.#", "#.#"),
            ['o'] = G("...", ".#.", "#.#", "#.#", ".#."),
            ['p'] = G("...", "##.", "#.#", "#.#", "##.", "#..", "#.."),
            ['q'] = G("...", ".##", "#.#", "#.#", ".##", "..#", "..#"),
            ['r'] = G("...", "#.#", "##.", "#..", "#.."),
            ['s'] = G("...", ".##", "#..", "..#", "##."),
            ['t'] = G(".#.", "###", ".#.", ".#.", "..#"),
            ['u'] = G("...", "#.#", "#.#", "#.#", ".##"),
            ['v'] = G("...", "#.#", "#.#", "#.#", ".#."),
            ['w'] = G(".....", "#...#", "#.#.#", "#.#.#", ".#.#."),
            ['x'] = G("...", "#.#", ".#.", ".#.", "#.#"),
            ['y'] = G("...", "#.#", "#.#", "#.#", ".##", "..#", ".#."),
            ['z'] = G("...", "###", ".#.", "#..", "###"),

            ['0'] = G("###", "#.#", "#.#", "#.#", "###"),
            ['1'] = G(".#.", "##.", ".#.", ".#.", "###"),
            ['2'] = G("##.", "..#", ".#.", "#..", "###"),
            ['3'] = G("##.", "..#", ".#.", "..#", "##."),
            ['4'] = G("#.#", "#.#", "###", "..#", "..#"),
            ['5'] = G("###", "#..", "##.", "..#", "##."),
            ['6'] = G(".##", "#..", "###", "#.#", "###"),
            ['7'] = G("###", "..#", ".#.", ".#.", ".#."),
            ['8'] = G("###", "#.#", "###", "#.#", "###"),
            ['9'] = G("###", "#.#", "###", "..#", "##."),

            [' '] = G("..", "..", "..", "..", ".."),
            ['.'] = G(".", ".", ".", ".", "#"),
            [','] = G(".", ".", ".", ".", "#", "#"),
            [':'] = G(".", "#", ".", "#", "."),
            [';'] = G(".", "#", ".", "#", "#", "#"),
            ['!'] = G("#", "#", "#", ".", "#"),
            ['?'] = G("##.", "..#", ".#.", "...", ".#."),
            ['-'] = G("...", "...", "###", "...", "..."),
            ['+'] = G("...", ".#.", "###", ".#.", "..."),
            ['/'] = G("..#", "..#", ".#.", "#..", "#.."),
            ['%'] = G("#.#", "..#", ".#.", "#..", "#.#"),
            ['('] = G(".#", "#.", "#.", "#.", ".#"),
            [')'] = G("#.", ".#", ".#", ".#", "#."),
            ['<'] = G("..#", ".#.", "#..", ".#.", "..#"),
            ['>'] = G("#..", ".#.", "..#", ".#.", "#.."),
            ['\''] = G("#", "#", ".", ".", "."),
            ['"'] = G("#.#", "#.#", "...", "...", "..."),
            ['_'] = G("...", "...", "...", "...", "###"),
            ['×'] = G("...", "#.#", ".#.", "#.#", "..."),
            ['·'] = G(".", ".", "#", ".", "."),
        };

        // Dấu kết hợp (Unicode combining marks)
        const char Grave = '̀', Acute = '́', Circumflex = '̂', Tilde = '̃';
        const char Breve = '̆', Hook = '̉', Horn = '̛', DotBelow = '̣';

        static readonly Dictionary<char, string[]> AboveMarks = new Dictionary<char, string[]>
        {
            [Grave] = new[] { "#.", ".#" },
            [Acute] = new[] { ".#", "#." },
            [Circumflex] = new[] { ".#.", "#.#" },
            [Tilde] = new[] { ".#.#", "#.#." },
            [Breve] = new[] { "#.#", ".#." },
            [Hook] = new[] { "##", ".#" },
        };

        static string[] G(params string[] rows)
        {
            var r = new string[BodyRows];
            int w = rows[0].Length;
            for (int i = 0; i < BodyRows; i++) r[i] = i < rows.Length ? rows[i] : new string('.', w);
            return r;
        }

        /// <summary>Một chữ đã ghép dấu, sẵn sàng đặt vào dòng.</summary>
        struct Cluster
        {
            public string[] Body;
            public List<char> Above;
            public bool Horn, Dot;
        }

        static List<Cluster> Shape(string text)
        {
            var list = new List<Cluster>();
            if (string.IsNullOrEmpty(text)) return list;
            string d = text.Normalize(NormalizationForm.FormD);
            for (int i = 0; i < d.Length; i++)
            {
                char ch = d[i];
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark)
                {
                    if (list.Count == 0) continue;
                    var c = list[list.Count - 1];
                    if (ch == Horn) c.Horn = true;
                    else if (ch == DotBelow) c.Dot = true;
                    else if (AboveMarks.ContainsKey(ch)) c.Above.Add(ch);
                    list[list.Count - 1] = c;
                    continue;
                }
                list.Add(new Cluster { Body = GlyphFor(ch), Above = new List<char>() });
            }
            // 'i' có dấu thì bỏ chấm
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c.Above.Count > 0 && ReferenceEquals(c.Body, Glyphs['i']))
                {
                    c.Body = Glyphs['ı'];
                    list[i] = c;
                }
            }
            return list;
        }

        static string[] GlyphFor(char ch)
        {
            if (Glyphs.TryGetValue(ch, out var g)) return g;
            char up = char.ToUpperInvariant(ch), low = char.ToLowerInvariant(ch);
            if (Glyphs.TryGetValue(low, out g)) return g;
            if (Glyphs.TryGetValue(up, out g)) return g;
            return Glyphs['?'];
        }

        static int ClusterWidth(Cluster c) => c.Body[0].Length + (c.Horn ? 1 : 0);

        public static int MeasureWidth(string text)
        {
            var cl = Shape(text);
            if (cl.Count == 0) return 0;
            int w = 0;
            foreach (var c in cl) w += ClusterWidth(c) + Spacing;
            return w - Spacing;
        }

        /// <summary>
        /// Dựng chữ thành lưới điểm [cột, hàng], hàng 0 là ĐÁY (tiện tạo texture Unity).
        /// Chiều cao luôn là LineHeight, đường chân chữ ở hàng BaselineFromBottom.
        /// </summary>
        public static bool[,] Rasterize(string text)
        {
            var clusters = Shape(text);
            int width = Math.Max(1, MeasureWidth(text));
            var px = new bool[width, LineHeight];

            int x = 0;
            foreach (var c in clusters)
            {
                int w = c.Body[0].Length;
                int top = BodyRows; // hàng trên cùng có điểm của thân chữ (tính từ trên, theo lưới thân)
                for (int r = 0; r < BodyRows; r++)
                    for (int col = 0; col < w; col++)
                        if (c.Body[r][col] == '#')
                        {
                            Set(px, x + col, MarkRows + r);
                            if (r < top) top = r;
                        }
                if (top == BodyRows) top = 1;

                // Móc của ơ, ư: hai điểm bên phải, ngang đầu chữ
                if (c.Horn)
                {
                    Set(px, x + w, MarkRows + top - 1);
                    Set(px, x + w, MarkRows + top);
                }

                // Dấu trên: chồng dần lên trên, cách đầu chữ 1 hàng
                int bottomOfNext = MarkRows + top - 2; // hàng dưới cùng của dấu kế tiếp
                if (c.Horn) bottomOfNext--;             // tránh đè lên móc
                foreach (char m in c.Above)
                {
                    var rows = AboveMarks[m];
                    int mw = rows[0].Length;
                    int mx = x + (w - mw + 1) / 2;
                    for (int r = 0; r < rows.Length; r++)
                        for (int col = 0; col < mw; col++)
                            if (rows[r][col] == '#') Set(px, mx + col, bottomOfNext - (rows.Length - 1) + r);
                    bottomOfNext -= rows.Length;
                }

                // Dấu nặng: một điểm dưới chân, giữa chữ
                if (c.Dot) Set(px, x + (w - 1) / 2, MarkRows + BodyRows - 1);

                x += ClusterWidth(c) + Spacing;
            }
            return px;
        }

        static void Set(bool[,] px, int x, int rowFromTop)
        {
            int y = LineHeight - 1 - rowFromTop; // đổi sang hàng tính từ đáy
            if (x >= 0 && x < px.GetLength(0) && y >= 0 && y < LineHeight) px[x, y] = true;
        }
    }
}
