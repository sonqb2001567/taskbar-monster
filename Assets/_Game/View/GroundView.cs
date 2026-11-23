using System;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Nền đất + cỏ chạy suốt chiều ngang dải, kiểu Taskbar Hero.
    ///
    /// Tạo chiều sâu bằng hai lớp:
    ///   - Lớp sau (sau mọi thứ): mép cỏ phía trên + thân đất. Thú đứng ở FloorY, tức là
    ///     trên mặt cỏ chứ không phải ở mép trên cùng, nên mép cỏ "phía xa" lộ ra sau chân thú.
    ///   - Lớp trước (trước thú và đồ đạc): vài ngọn cỏ lác đác ngay tại chân, che một chút
    ///     chân thú như thể thú đứng lẫn trong cỏ.
    ///
    /// Hoa văn sinh theo hàm băm của toạ độ x, nên nền giống hệt nhau mỗi lần mở game và
    /// không "nhảy" hoa văn khi dải đổi độ rộng. Vùng nền là vùng đặc: click vào không xuyên
    /// xuống app phía sau, để thứ người chơi nhìn thấy cũng là thứ họ bấm được.
    /// </summary>
    public class GroundView : MonoBehaviour
    {
        /// <summary>Chiều cao nền, pixel ảnh.</summary>
        public const int Height = 10;

        /// <summary>Độ cao chân thú và đồ đạc, pixel ảnh tính từ đáy dải.</summary>
        public const int FloorY = 7;

        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 GrassTip = new Color32(64, 136, 52, 255);
        static readonly Color32 GrassLight = new Color32(132, 204, 84, 255);
        static readonly Color32 GrassMid = new Color32(96, 172, 64, 255);
        static readonly Color32 GrassDark = new Color32(58, 124, 50, 255);
        static readonly Color32 Dirt = new Color32(138, 94, 58, 255);
        static readonly Color32 DirtDark = new Color32(106, 70, 44, 255);
        static readonly Color32 Pebble = new Color32(176, 138, 100, 255);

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

            // ---- Lớp sau: cỏ + đất ----
            var px = new Color32[w * Height];
            for (int x = 0; x < w; x++)
            {
                bool drip = Hash(x, 1) < 0.25f;         // cỏ rủ xuống đất thêm 1 pixel
                for (int y = 0; y < Height; y++)
                {
                    Color32 c;
                    if (y == 9) c = Hash(x, 2) < 0.3f ? GrassTip : Clear;          // ngọn cỏ lởm chởm
                    else if (y == 8) c = Hash(x, 3) < 0.15f ? GrassMid : GrassLight; // mép cỏ sáng
                    else if (y >= 6) c = Hash(x, 4 + y) < 0.08f ? GrassLight : GrassMid;
                    else if (y == 5) c = GrassDark;
                    else if (y == 4 && drip) c = GrassDark;
                    else if (y == 0) c = DirtDark;
                    else
                    {
                        float h = Hash(x, 10 + y);
                        c = h < 0.05f ? Pebble : h < 0.12f ? DirtDark : Dirt;
                    }
                    px[y * w + x] = c;
                }
            }
            Replace(back, MakeSprite("GroundBack", w, Height, px));

            // ---- Lớp trước: ngọn cỏ lác đác tại chân ----
            int fh = FloorY + 2;
            var fpx = new Color32[w * fh];
            for (int x = 0; x < w; x++)
            {
                float h = Hash(x, 99);
                if (h < 0.10f)
                {
                    fpx[(FloorY) * w + x] = GrassDark;      // ngọn cao 2 pixel
                    fpx[(FloorY + 1) * w + x] = GrassTip;
                }
                else if (h < 0.22f)
                {
                    fpx[(FloorY) * w + x] = GrassDark;      // ngọn thấp 1 pixel
                }
            }
            Replace(front, MakeSprite("GroundFront", w, fh, fpx));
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
