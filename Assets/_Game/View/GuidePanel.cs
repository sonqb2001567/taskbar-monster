using TaskbarMonster.Core;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Hướng dẫn lật trang. Game chỉ có vài thao tác, mỗi trang là một thao tác: bên trái là
    /// hình động nhỏ (vẽ bằng chính sprite trong game và một con trỏ chuột pixel, chạy lặp lại),
    /// bên phải là vài dòng chữ ngắn. Tự mở một lần khi chơi lần đầu.
    /// </summary>
    public class GuidePanel : TrayPanel
    {
        public override string Title => "Hướng dẫn";

        const int BoxX = 6, BoxY = 22, BoxW = 120, BoxH = 78;
        const int Ground = BoxY + 11;    // mặt đất trong hình
        const int TextX = 132;

        static readonly string[][] Pages =
        {
            new[] { "1. Kéo thả", "Giữ chuột trái và kéo:", "dời thú, bát, bồn, bóng", "thả thú vào bồn để tắm",
                    "túi lên bát, máng: đổ ăn", "thả quả mọng lên thú", "vung tay thả bóng: ném" },
            new[] { "2. Nhấp", "Bấm chuột trái vào:", "phân để dọn sạch", "thú để thú nhảy lên",
                    "đồ chơi: chơi; bảng: ẩn", "Chuột phải vào thú:", "xem thông tin, đổi tên" },
            new[] { "3. Xoa đầu", "Rê chuột qua lại trên", "thú, không cần bấm.", "Tim bay lên, thú vui",
                    "hơn. Mỗi con chờ 30", "giây mới xoa tiếp." },
            new[] { "4. Mở các bảng", "Chuột phải icon game ở", "khay hệ thống (góc phải", "taskbar, có thể nằm",
                    "trong nút mũi tên).", "Dùng nút dưới cùng để", "chuyển qua lại các bảng." },
        };

        static readonly Color Grass = new Color32(96, 172, 64, 255);
        static readonly Color GrassDark = new Color32(58, 124, 50, 255);
        static readonly Color Taskbar = new Color32(24, 26, 32, 255);

        int page;
        float startTime;

        public override void Open()
        {
            base.Open();
            page = 0;
            startTime = Time.unscaledTime;
        }

        protected override void Draw()
        {
            int newPage = Pager(page, Pages.Length);
            if (newPage != page)
            {
                page = newPage;
                startTime = Time.unscaledTime; // hình chạy lại từ đầu khi lật trang
            }

            // Chữ bên phải: dòng đầu là tên thao tác
            var lines = Pages[page];
            canvas.Text(lines[0], TextX, ContentTop - 10, UiCanvas.Ink);
            for (int i = 1; i < lines.Length; i++)
                canvas.Text(lines[i], TextX, ContentTop - 12 - i * 11, UiCanvas.InkDim);

            // Hình động bên trái
            canvas.Frame(BoxX, BoxY, BoxW, BoxH, new Color32(40, 48, 62, 255), UiCanvas.PanelEdge, 1);
            float t = Time.unscaledTime - startTime;
            switch (page)
            {
                case 0: DrawDrag(t); break;
                case 1: DrawClick(t); break;
                case 2: DrawPet(t); break;
                default: DrawTray(t); break;
            }
        }

        // ------------------------------------------------------------------ hình minh hoạ

        void DrawGrass()
        {
            canvas.Rect(BoxX + 1, BoxY + 1, BoxW - 2, Ground - BoxY - 1, GrassDark, 2);
            canvas.Rect(BoxX + 1, Ground - 3, BoxW - 2, 3, Grass, 2);
        }

        /// <summary>Con trỏ với đầu nhọn tại (x, y); đang nhấn thì lún xuống 1 điểm.</summary>
        void Cursor(float x, float y, bool pressed = false)
        {
            int px = Mathf.RoundToInt(x), py = Mathf.RoundToInt(y) - (pressed ? 1 : 0);
            canvas.DrawSprite(PixelSprites.Cursor, px + 3, py - 9, 1, 10);
        }

        static float Smooth(float a, float b, float t)
        {
            float k = Mathf.Clamp01((t - a) / (b - a));
            return k * k * (3f - 2f * k);
        }

        /// <summary>Kéo thú thả vào bồn: thú được tắm.</summary>
        void DrawDrag(float t)
        {
            t %= 5f;
            DrawGrass();
            const int bathX = BoxX + 88, slimeStart = BoxX + 28;
            canvas.DrawSprite(PixelSprites.Bath, bathX, Ground, 2, 3);

            var slime = PixelSprites.Slime(13, 11, false);
            float sx = slimeStart, sy = Ground;
            float cx = BoxX + 108, cy = BoxY + 70;
            bool pressed = false;

            if (t < 1f)
            {
                float k = Smooth(0f, 1f, t);
                cx = Mathf.Lerp(BoxX + 108, slimeStart, k);
                cy = Mathf.Lerp(BoxY + 70, Ground + 16, k);
            }
            else if (t < 1.2f)
            {
                cx = slimeStart; cy = Ground + 16; pressed = true;
            }
            else if (t < 2.8f)
            {
                float k = Smooth(1.2f, 2.8f, t);
                sx = Mathf.Lerp(slimeStart, bathX, k);
                sy = Ground + 6 + Mathf.Sin(k * Mathf.PI) * 14f;
                cx = sx; cy = sy + 16; pressed = true;
            }
            else
            {
                // Thả: rơi vào bồn, bong bóng tắm; con trỏ rời đi
                float fall = Smooth(2.8f, 3.1f, t);
                sx = bathX;
                sy = Mathf.Lerp(Ground + 6, Ground + 4, fall);
                float away = Smooth(3.2f, 4.2f, t);
                cx = Mathf.Lerp(bathX, BoxX + 108, away);
                cy = Mathf.Lerp(Ground + 22, BoxY + 70, away);
                if (t > 3.1f && Mathf.Repeat(t, 0.5f) < 0.35f)
                    canvas.DrawSprite(PixelSprites.IconBathing, bathX, Ground + 30, 2, 5);
            }
            canvas.DrawSprite(slime, Mathf.RoundToInt(sx), Mathf.RoundToInt(sy), 2, 4);
            Cursor(cx, cy, pressed);
        }

        /// <summary>Bấm vào bãi phân: phân nảy lên rồi "phụt" thành khói và tia lấp lánh.</summary>
        void DrawClick(float t)
        {
            t %= 3.5f;
            DrawGrass();
            const int poopX = BoxX + 64;
            canvas.DrawSprite(PixelSprites.Slime(10, 8, false), BoxX + 26, Ground, 2, 3);

            float cx = BoxX + 108, cy = BoxY + 70;
            bool pressed = false;
            if (t < 1f)
            {
                float k = Smooth(0f, 1f, t);
                cx = Mathf.Lerp(BoxX + 108, poopX + 2, k);
                cy = Mathf.Lerp(BoxY + 70, Ground + 6, k);
            }
            else
            {
                cx = poopX + 2; cy = Ground + 6;
                pressed = t < 1.2f;
                float away = Smooth(2.2f, 3.2f, t);
                cx = Mathf.Lerp(cx, BoxX + 108, away);
                cy = Mathf.Lerp(cy, BoxY + 70, away);
            }

            if (t < 1.2f)
                canvas.DrawSprite(PixelSprites.Poop, poopX, Ground, 2, 3);
            else if (t < 1.45f)
            {
                float hop = Mathf.Sin(Smooth(1.2f, 1.45f, t) * Mathf.PI) * 6f;
                canvas.DrawSprite(PixelSprites.Poop, poopX, Ground + Mathf.RoundToInt(hop), 2, 3);
            }
            else if (t < 2.1f)
            {
                float k = Smooth(1.45f, 2.1f, t);
                canvas.DrawSprite(PixelSprites.Puff, poopX, Ground + 2, 2, 4);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2f + 0.6f;
                    int px = poopX + Mathf.RoundToInt(Mathf.Cos(a) * (6f + 14f * k));
                    int py = Ground + 6 + Mathf.RoundToInt(Mathf.Sin(a) * (6f + 12f * k));
                    canvas.DrawSprite(PixelSprites.Sparkle, px, py, 2, 5);
                }
            }
            Cursor(cx, cy, pressed);
        }

        /// <summary>Rê chuột qua lại trên thú: tim bay lên.</summary>
        void DrawPet(float t)
        {
            t %= 3.2f;
            DrawGrass();
            const int petX = BoxX + 60;
            canvas.DrawSprite(PixelSprites.Slime(16, 14, false), petX, Ground, 2, 3);

            float cx, cy = Ground + 22;
            if (t < 2f) cx = petX + Mathf.Sin(t * Mathf.PI * 2f * 1.3f) * 16f;
            else
            {
                float away = Smooth(2f, 2.8f, t);
                cx = Mathf.Lerp(petX, BoxX + 108, away);
                cy = Mathf.Lerp(cy, BoxY + 70, away);
            }

            if (t > 1.3f)
            {
                float rise = (t - 1.3f) * 14f;
                if (rise < 34f)
                {
                    canvas.DrawSprite(PixelSprites.IconHappy, petX - 8, Ground + 30 + Mathf.RoundToInt(rise), 2, 5);
                    if (rise > 6f)
                        canvas.DrawSprite(PixelSprites.IconHappy, petX + 8, Ground + 24 + Mathf.RoundToInt(rise), 2, 5);
                }
            }
            Cursor(cx, cy);
        }

        /// <summary>Chuột phải icon ở khay hệ thống: menu bật lên.</summary>
        void DrawTray(float t)
        {
            t %= 4f;
            // Taskbar giả ở đáy hình, góc phải có vài icon khay
            canvas.Rect(BoxX + 1, BoxY + 1, BoxW - 2, 12, Taskbar, 2);
            canvas.Rect(BoxX + 86, BoxY + 5, 4, 4, UiCanvas.InkDim, 3);
            canvas.Rect(BoxX + 94, BoxY + 5, 4, 4, UiCanvas.InkDim, 3);
            const int iconX = BoxX + 106;
            canvas.DrawSprite(PixelSprites.Egg, iconX, BoxY + 3, 1, 3);

            float cx = BoxX + 40, cy = BoxY + 60;
            bool pressed = false;
            if (t < 1f)
            {
                float k = Smooth(0f, 1f, t);
                cx = Mathf.Lerp(BoxX + 40, iconX, k);
                cy = Mathf.Lerp(BoxY + 60, BoxY + 8, k);
            }
            else
            {
                cx = iconX; cy = BoxY + 8;
                pressed = t < 1.2f;
            }

            if (t >= 1.2f)
            {
                // Menu bật lên phía trên icon; dòng đầu sáng lên khi con trỏ rê tới
                const int mx = BoxX + 58, my = BoxY + 16, mw = 58, mh = 56;
                canvas.Frame(mx, my, mw, mh, UiCanvas.Panel, UiCanvas.PanelEdge, 6);
                float hover = Smooth(1.6f, 2.2f, t);
                if (hover >= 1f) canvas.Rect(mx + 2, my + mh - 11, mw - 4, 9, UiCanvas.ButtonColor, 7);
                int[] lens = { 40, 26, 36, 44, 30 };
                for (int i = 0; i < lens.Length; i++)
                    canvas.Rect(mx + 5, my + mh - 8 - i * 10, lens[i], 3, i == 0 && hover >= 1f ? UiCanvas.Ink : UiCanvas.InkDim, 8);
                cx = Mathf.Lerp(iconX, mx + 30, hover);
                cy = Mathf.Lerp(BoxY + 8, my + mh - 6, hover);
            }
            Cursor(cx, cy, pressed);
        }
    }
}
