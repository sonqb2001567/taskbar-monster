using System;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Nền cỏ nằm ngay trên taskbar, chạy suốt chiều ngang dải (kiểu Taskbar Hero), chia 3 tầng
    /// (pixel ảnh, tính từ đáy dải):
    ///
    ///   y 7+    HẬU CẢNH  mép cỏ phía xa, bụi cây, đá, hoa. Vẽ sau mọi thứ, chỉ để nhìn:
    ///                     không bấm được, phần nhô lên click xuyên qua.
    ///   y 2–6   SÂN       mặt sân nơi thú và đồ đạc đặt chân. Lớp trước đứng ở y=2, lớp sau ở
    ///                     y=5. Màu chuyển từ đậm (gần) lên sáng (xa) để đọc ra mặt phẳng nằm ngang.
    ///   y 0–1   TIỀN CẢNH cỏ dày sát taskbar, đá và hoa thấp. Vẽ trước thú và đồ đạc, cao tối đa
    ///                     tới y=4: che chút chân lớp trước, không che lớp sau.
    ///
    /// Sân và tiền cảnh là vùng đặc: click vào không xuyên xuống app phía sau, để thứ người chơi
    /// nhìn thấy cũng là thứ họ bấm được. Hoa văn sinh theo hàm băm của toạ độ x, nên nền giống
    /// hệt nhau mỗi lần mở game và không "nhảy" khi dải đổi độ rộng.
    /// </summary>
    public class GroundView : MonoBehaviour
    {
        /// <summary>Chiều cao phần nền đặc (tiền cảnh + sân), pixel ảnh.</summary>
        public const int Height = 7;

        /// <summary>Chân thú lớp trước và đồ đạc, pixel ảnh tính từ đáy dải.</summary>
        public const int FloorY = 2;

        /// <summary>Lớp sau đứng cao hơn lớp trước bao nhiêu pixel ảnh.</summary>
        public const int LaneRise = 3;

        const int ForegroundTop = 1;   // tầng tiền cảnh đặc: y 0..1
        const int ForegroundMaxY = 4;  // đá / hoa tiền cảnh không nhô quá đây
        const int FieldTop = 6;        // sân: y 2..6

        /// <summary>Chiều cao texture lớp sau: sân + mép cỏ + chỗ cho bụi cây nhô lên.</summary>
        const int BackHeight = 16;
        const int DecorCell = 14; // mỗi ô 14 pixel có thể có một món trang trí
        const int FrontHeight = ForegroundMaxY + 1;
        const int FrontCell = 26; // đá / hoa tiền cảnh thưa để không che thú và đồ đạc

        /// <summary>Màu bóng đổ: tối hơn mọi hàng của sân.</summary>
        public static readonly Color32 ShadowColor = new Color32(40, 92, 42, 255);

        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 GrassTip = new Color32(64, 136, 52, 255);
        static readonly Color32 GrassLight = new Color32(132, 204, 84, 255);
        static readonly Color32 GrassMid = new Color32(96, 172, 64, 255);
        static readonly Color32 GrassNear = new Color32(82, 156, 58, 255);   // sân phía gần
        static readonly Color32 GrassFar = new Color32(150, 214, 96, 255);   // sân phía xa
        static readonly Color32 GrassDark = new Color32(58, 124, 50, 255);
        static readonly Color32 Flower = new Color32(250, 232, 120, 255);
        static readonly Color32 BushEdge = new Color32(38, 92, 44, 255);
        static readonly Color32 BushBody = new Color32(70, 146, 60, 255);
        static readonly Color32 BushLight = new Color32(112, 186, 80, 255);
        static readonly Color32 RockEdge = new Color32(82, 86, 98, 255);
        static readonly Color32 RockBody = new Color32(148, 152, 162, 255);
        static readonly Color32 RockLight = new Color32(192, 196, 204, 255);
        static readonly Color32 Pebble = new Color32(170, 166, 156, 255);
        static readonly Color32[] Petals =
        {
            new Color32(236, 84, 96, 255), new Color32(250, 250, 250, 255),
            new Color32(166, 120, 230, 255), new Color32(250, 210, 70, 255), new Color32(246, 150, 196, 255)
        };

        SpriteRenderer back, front;
        int builtWidth;
        Func<Vector2, bool> hitTest;

        public static float FloorScreenY => FloorY * PixelGrid.Scale;

        /// <summary>Độ cao chân (pixel màn hình) của một lớp; lane 0..1, có thể lẻ khi đang chuyển lớp.</summary>
        public static float LaneScreenY(float lane) => (FloorY + lane * LaneRise) * PixelGrid.Scale;

        public static GroundView Create(Transform parent)
        {
            var go = new GameObject("Ground");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<GroundView>();
            view.back = view.NewLayer("GroundBack", -10);
            view.front = view.NewLayer("GroundFront", 8);
            view.hitTest = p => p.y >= 0f && p.y <= Height * PixelGrid.Scale && p.x >= 0f && p.x <= Screen.width;
            HitRegistry.Register(view.hitTest);
            return view;
        }

        void OnDestroy()
        {
            HitRegistry.Unregister(hitTest);
            Release(back);
            Release(front);
        }

        SpriteRenderer NewLayer(string name, int order)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            return sr;
        }

        void LateUpdate()
        {
            int w = Mathf.CeilToInt(PixelGrid.RoomWidthArt);
            if (w > 0 && w != builtWidth) Build(w);

            float s = PixelGrid.Scale;
            var scale = new Vector3(s, s, 1f);
            back.transform.position = front.transform.position = Vector3.zero;
            back.transform.localScale = front.transform.localScale = scale;
        }

        void Build(int w)
        {
            builtWidth = w;

            // ---- Lớp sau: chân cỏ dưới tiền cảnh, sân chuyển màu, mép cỏ phía xa, trang trí ----
            var px = new Color32[w * BackHeight];
            Color32[] field = { GrassNear, GrassMid, GrassMid, GrassLight, GrassFar }; // y 2..6, gần -> xa
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < FloorY; y++) px[y * w + x] = GrassDark;          // nằm dưới tiền cảnh
                for (int y = FloorY; y <= FieldTop; y++)
                {
                    Color32 c = field[y - FloorY];
                    if (Hash(x, 4 + y) < 0.07f) c = y >= 5 ? GrassLight : GrassMid; // lốm đốm cho đỡ phẳng
                    if (y == 3 && Hash(x, 50) < 0.012f) c = Flower;                   // hoa nhỏ lẫn trong sân
                    if ((y == 3 || y == 5) && Hash(x, 310 + y) < 0.015f) c = Pebble;  // sỏi
                    px[y * w + x] = c;
                }
                if (Hash(x, 2) < 0.35f) px[(FieldTop + 1) * w + x] = GrassTip;       // ngọn cỏ mép sân phía xa
            }
            DrawDecor(px, w);
            Replace(back, MakeSprite("GroundBack", w, BackHeight, px));

            // ---- Lớp trước: cỏ dày sát taskbar, vài ngọn chạm chân lớp trước, đá và hoa thấp ----
            var fpx = new Color32[w * FrontHeight];
            for (int x = 0; x < w; x++)
            {
                fpx[x] = GrassDark;                                                   // y 0: chân cỏ
                fpx[w + x] = Hash(x, 98) < 0.7f ? GrassDark : GrassTip;               // y 1: thân cỏ
                float h = Hash(x, 99);
                if (h < 0.14f) fpx[FloorY * w + x] = GrassTip;                       // ngọn chạm chân lớp trước
                if (h < 0.04f) fpx[(FloorY + 1) * w + x] = GrassTip;
            }
            DrawForegroundDecor(fpx, w);
            Replace(front, MakeSprite("GroundFront", w, FrontHeight, fpx));
        }

        // ------------------------------------------------------------------ trang trí

        static void DrawForegroundDecor(Color32[] px, int w)
        {
            int cells = w / FrontCell;
            for (int c = 0; c < cells; c++)
            {
                float kind = Hash(c, 400);
                int cx = c * FrontCell + 4 + (int)(Hash(c, 402) * (FrontCell - 8));
                if (kind < 0.22f)
                {
                    bool big = Hash(c, 401) < 0.5f;
                    DrawBlob(px, w, FrontHeight, cx, 0, big ? 5 : 4, big ? 3 : 2, RockEdge, RockBody, RockLight, 50 + c);
                }
                else if (kind < 0.48f)
                {
                    int count = 1 + (int)(Hash(c, 404) * 2f);
                    for (int i = 0; i < count; i++)
                        DrawFlower(px, w, FrontHeight, cx + i * 3, 0,
                            Petals[(int)(Hash(c, 405 + i) * Petals.Length) % Petals.Length], tall: Hash(c, 408 + i) < 0.5f);
                }
            }
        }

        void DrawDecor(Color32[] px, int w)
        {
            int cells = w / DecorCell;
            for (int c = 0; c < cells; c++)
            {
                float kind = Hash(c, 300);
                int cx = c * DecorCell + 3 + (int)(Hash(c, 302) * (DecorCell - 6));
                if (kind < 0.16f)
                {
                    bool big = Hash(c, 301) < 0.5f;
                    DrawBlob(px, w, BackHeight, cx, FieldTop, big ? 9 : 7, big ? 7 : 5, BushEdge, BushBody, BushLight, c);
                }
                else if (kind < 0.30f)
                {
                    bool big = Hash(c, 303) < 0.5f;
                    DrawBlob(px, w, BackHeight, cx, FieldTop, big ? 6 : 4, big ? 4 : 3, RockEdge, RockBody, RockLight, c);
                }
                else if (kind < 0.58f)
                {
                    int count = 1 + (int)(Hash(c, 304) * 3f);
                    for (int i = 0; i < count; i++)
                        DrawFlower(px, w, BackHeight, cx + i * 3 - count, FieldTop + 1,
                            Petals[(int)(Hash(c, 305 + i) * Petals.Length) % Petals.Length], tall: Hash(c, 308 + i) < 0.5f);
                }
            }
        }

        /// <summary>Khối tròn dẹt có viền (bụi cây, đá): sáng ở góc trên-trái, viền sẫm.</summary>
        static void DrawBlob(Color32[] px, int w, int texH, int cx, int baseY, int bw, int bh,
            Color32 edge, Color32 body, Color32 light, int seed)
        {
            float rx = bw / 2f, ry = bh;
            bool Inside(int x, int y)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y - baseY + 0.5f) / ry;
                return y >= baseY && dx * dx + dy * dy <= 1f;
            }
            for (int y = baseY; y < baseY + bh && y < texH; y++)
                for (int x = cx - bw / 2 - 1; x <= cx + bw / 2 + 1; x++)
                {
                    if (x < 0 || x >= w || !Inside(x, y)) continue;
                    bool border = !Inside(x - 1, y) || !Inside(x + 1, y) || !Inside(x, y + 1);
                    Color32 c = border ? edge : body;
                    if (!border && x < cx && y >= baseY + bh / 2 && Hash(x * 31 + y, 320 + seed) < 0.6f) c = light;
                    px[y * w + x] = c;
                }
        }

        /// <summary>Hoa: cuống mọc từ stemFrom, đầu hoa hình chữ thập với nhuỵ vàng.</summary>
        static void DrawFlower(Color32[] px, int w, int texH, int x, int stemFrom, Color32 petal, bool tall)
        {
            if (x < 1 || x >= w - 1) return;
            int top = stemFrom + (tall ? 3 : 2);
            if (top + 1 >= texH) return;
            for (int y = stemFrom; y < top; y++) px[y * w + x] = GrassTip; // cuống
            px[top * w + x] = Flower;                                       // nhuỵ
            px[top * w + x - 1] = petal;
            px[top * w + x + 1] = petal;
            px[(top + 1) * w + x] = petal;
            px[(top - 1) * w + x] = petal;
        }

        /// <summary>Băm (x, kênh) thành số 0..1, ổn định giữa các lần chạy.</summary>
        static float Hash(int x, int channel)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)channel * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        static Sprite MakeSprite(string name, int w, int h, Color32[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = name
            };
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.zero, 1f); // pivot góc dưới-trái
        }

        static void Replace(SpriteRenderer sr, Sprite sprite)
        {
            Release(sr);
            sr.sprite = sprite;
        }

        static void Release(SpriteRenderer sr)
        {
            if (sr == null || sr.sprite == null) return;
            var old = sr.sprite;
            sr.sprite = null;
            Destroy(old.texture);
            Destroy(old);
        }
    }
}
