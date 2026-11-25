using System;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Thảm cỏ mỏng nằm ngay trên taskbar, chạy suốt chiều ngang dải (kiểu Taskbar Hero).
    /// Không có lớp đất: taskbar đóng vai "mặt đất", tiết kiệm chiều cao màn hình.
    ///
    /// Tạo chiều sâu bằng hai lớp:
    ///   - Lớp sau (sau mọi thứ): thảm cỏ dày 4 pixel + ngọn cỏ lởm chởm. Thú đứng ở FloorY,
    ///     tức là giữa thảm cỏ chứ không phải ở mép trên, nên mép cỏ "phía xa" lộ ra sau chân thú.
    ///   - Lớp trước (trước thú và đồ đạc): vài ngọn cỏ lác đác ngay tại chân, cùng ít đá nhỏ
    ///     và hoa thấp sát mép dưới. Chúng che một chút chân thú, như thể thú đứng lẫn trong cỏ
    ///     và người xem nhìn từ phía trước bãi cỏ.
    ///
    /// Trang trí (bụi cây, đá, cụm hoa, sỏi) nằm ở lớp sau, chỉ để nhìn: không bấm được,
    /// không chặn đường thú, phần nhô lên khỏi thảm cỏ vẫn click xuyên qua.
    ///
    /// Hoa văn sinh theo hàm băm của toạ độ x, nên nền giống hệt nhau mỗi lần mở game và
    /// không "nhảy" hoa văn khi dải đổi độ rộng. Vùng nền là vùng đặc: click vào không xuyên
    /// xuống app phía sau, để thứ người chơi nhìn thấy cũng là thứ họ bấm được.
    /// </summary>
    public class GroundView : MonoBehaviour
    {
        /// <summary>Chiều cao nền, pixel ảnh.</summary>
        public const int Height = 5;

        /// <summary>Độ cao chân thú và đồ đạc, pixel ảnh tính từ đáy dải.</summary>
        public const int FloorY = 2;

        /// <summary>Chiều cao texture lớp sau: thảm cỏ + chỗ cho bụi cây nhô lên.</summary>
        const int BackHeight = 12;
        const int DecorCell = 14; // mỗi ô 14 pixel có thể có một món trang trí
        const int FrontHeight = 8;
        const int FrontCell = 26; // tiền cảnh thưa hơn để không che thú và đồ đạc

        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 GrassTip = new Color32(64, 136, 52, 255);
        static readonly Color32 GrassLight = new Color32(132, 204, 84, 255);
        static readonly Color32 GrassMid = new Color32(96, 172, 64, 255);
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

            // ---- Lớp sau: thảm cỏ (từ dưới lên: chân cỏ sẫm, thân cỏ, mép sáng, ngọn lởm chởm) ----
            var px = new Color32[w * BackHeight];
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    Color32 c;
                    if (y == 4) c = Hash(x, 2) < 0.3f ? GrassTip : Clear;              // ngọn cỏ
                    else if (y == 3) c = Hash(x, 3) < 0.15f ? GrassMid : GrassLight;   // mép cỏ sáng
                    else if (y >= 1) c = Hash(x, 4 + y) < 0.08f ? GrassLight : GrassMid;
                    else c = GrassDark;                                                 // chân cỏ sát taskbar
                    if (y == 2 && Hash(x, 50) < 0.015f) c = Flower;                     // vài bông hoa nhỏ
                    if ((y == 1 || y == 2) && Hash(x, 310 + y) < 0.02f) c = Pebble;     // sỏi lẫn trong cỏ
                    px[y * w + x] = c;
                }
            }
            DrawDecor(px, w);
            Replace(back, MakeSprite("GroundBack", w, BackHeight, px));

            // ---- Lớp trước: ngọn cỏ lác đác tại chân + đá nhỏ, hoa thấp ở tiền cảnh ----
            var fpx = new Color32[w * FrontHeight];
            for (int x = 0; x < w; x++)
            {
                float h = Hash(x, 99);
                if (h < 0.10f)
                {
                    fpx[FloorY * w + x] = GrassDark;       // ngọn cao 2 pixel
                    fpx[(FloorY + 1) * w + x] = GrassTip;
                }
                else if (h < 0.22f)
                {
                    fpx[FloorY * w + x] = GrassDark;       // ngọn thấp 1 pixel
                }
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
                    DrawBlob(px, w, BackHeight, cx, 1, big ? 9 : 7, big ? 7 : 5, BushEdge, BushBody, BushLight, c);
                }
                else if (kind < 0.30f)
                {
                    bool big = Hash(c, 303) < 0.5f;
                    DrawBlob(px, w, BackHeight, cx, 1, big ? 6 : 4, big ? 4 : 3, RockEdge, RockBody, RockLight, c);
                }
                else if (kind < 0.58f)
                {
                    int count = 1 + (int)(Hash(c, 304) * 3f);
                    for (int i = 0; i < count; i++)
                        DrawFlower(px, w, BackHeight, cx + i * 3 - count, 3,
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
