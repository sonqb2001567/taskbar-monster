using System.Collections.Generic;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Vẽ giao diện kiểu "immediate mode": mỗi frame gọi Begin, các lệnh vẽ (Rect, Text, Button…),
    /// rồi End. Bên dưới là một kho SpriteRenderer dùng lại, nên không tạo/huỷ đối tượng mỗi frame.
    /// Toạ độ tính bằng điểm giao diện (UI px), gốc ở góc dưới-trái của khung.
    /// </summary>
    public sealed class UiCanvas
    {
        public static readonly Color Panel = new Color32(28, 33, 42, 255);
        public static readonly Color PanelEdge = new Color32(92, 104, 124, 255);
        public static readonly Color Ink = new Color32(240, 244, 248, 255);
        public static readonly Color InkDim = new Color32(150, 160, 176, 255);
        public static readonly Color ButtonColor = new Color32(64, 120, 200, 255);
        public static readonly Color ButtonHoverColor = new Color32(84, 146, 232, 255);
        public static readonly Color ButtonDisabledColor = new Color32(70, 78, 92, 255);
        public static readonly Color Field = new Color32(14, 17, 22, 255);

        readonly Transform root;
        readonly int baseOrder;
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        int used;
        Vector2 origin;
        int u;

        /// <summary>Khung đang vẽ, toạ độ màn hình. Dùng cho hit test (chặn click xuyên qua).</summary>
        public Rect ScreenRect { get; private set; }
        public bool Visible { get; private set; }

        public UiCanvas(Transform parent, string name, int sortingOrder)
        {
            root = new GameObject(name).transform;
            root.SetParent(parent, false);
            baseOrder = sortingOrder;
        }

        public int U => u;

        public void Begin(Vector2 screenOrigin, int widthU, int heightU)
        {
            u = PixelText.UiScale;
            origin = new Vector2(Mathf.Round(screenOrigin.x), Mathf.Round(screenOrigin.y));
            used = 0;
            Visible = true;
            ScreenRect = new Rect(origin.x, origin.y, widthU * u, heightU * u);
        }

        public void End()
        {
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }

        public void Hide()
        {
            used = 0;
            End();
            Visible = false;
        }

        public bool Contains(Vector2 screen) => Visible && ScreenRect.Contains(screen);

        /// <summary>Chuyển điểm màn hình sang toạ độ giao diện của khung.</summary>
        public Vector2 ToUi(Vector2 screen) => (screen - origin) / Mathf.Max(1, u);

        // ------------------------------------------------------------------ vẽ

        SpriteRenderer Next(int layer)
        {
            if (used == pool.Count)
            {
                var go = new GameObject("ui", typeof(SpriteRenderer));
                go.transform.SetParent(root, false);
                pool.Add(go.GetComponent<SpriteRenderer>());
            }
            var sr = pool[used++];
            sr.enabled = true;
            sr.sortingOrder = baseOrder + layer;
            sr.transform.localEulerAngles = Vector3.zero;
            return sr;
        }

        public void Rect(int x, int y, int w, int h, Color color, int layer = 0)
        {
            if (w <= 0 || h <= 0) return;
            var sr = Next(layer);
            sr.sprite = PixelSprites.White;
            sr.color = color;
            sr.transform.position = new Vector3(origin.x + x * u, origin.y + y * u, 0f);
            sr.transform.localScale = new Vector3(w * u, h * u, 1f);
        }

        /// <summary>Khung có viền 1 điểm.</summary>
        public void Frame(int x, int y, int w, int h, Color fill, Color edge, int layer = 0)
        {
            Rect(x, y, w, h, edge, layer);
            Rect(x + 1, y + 1, w - 2, h - 2, fill, layer);
        }

        /// <summary>Viết chữ, y là đường chân chữ. Trả về độ rộng (UI px).</summary>
        public int Text(string text, int x, int baselineY, Color color, int layer = 2)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            var sr = Next(layer);
            sr.sprite = PixelText.Get(text);
            sr.color = color;
            int bottom = baselineY - PixelFontRaster.BaselineFromBottom;
            sr.transform.position = new Vector3(origin.x + x * u, origin.y + bottom * u, 0f);
            sr.transform.localScale = new Vector3(u, u, 1f);
            return PixelText.Measure(text);
        }

        /// <summary>Vẽ sprite pixel art (pivot giữa đáy) với hệ số phóng theo điểm giao diện.</summary>
        public void DrawSprite(Sprite sprite, int centerX, int bottomY, int scale = 1, int layer = 1) =>
            DrawSprite(sprite, centerX, bottomY, Color.white, scale, layer);

        /// <summary>Như trên, nhân màu (màu đen = bóng đen cho ô chưa mở).</summary>
        public void DrawSprite(Sprite sprite, int centerX, int bottomY, Color tint, int scale = 1, int layer = 1)
        {
            var sr = Next(layer);
            sr.sprite = sprite;
            sr.color = tint;
            sr.transform.position = new Vector3(origin.x + centerX * u, origin.y + bottomY * u, 0f);
            sr.transform.localScale = new Vector3(u * scale, u * scale, 1f);
        }

        /// <summary>Nút bấm. Trả về true đúng frame được bấm (và nhận luôn cú bấm đó).</summary>
        public bool Button(int x, int y, int w, int h, string label, bool enabled = true, int layer = 1)
        {
            var r = new Rect(origin.x + x * u, origin.y + y * u, w * u, h * u);
            bool hover = enabled && r.Contains(InputBridge.Position);
            Rect(x, y, w, h, enabled ? (hover ? ButtonHoverColor : ButtonColor) : ButtonDisabledColor, layer);
            int tw = PixelText.Measure(label);
            Text(label, x + (w - tw) / 2, y + (h - 7) / 2 + PixelFontRaster.BaselineFromBottom, enabled ? Ink : InkDim, layer + 1);

            if (!enabled || !InputBridge.Down || InputBridge.Consumed || !r.Contains(InputBridge.Position)) return false;
            InputBridge.Consume();
            SoundFx.Play(Sfx.Click);
            return true;
        }

        /// <summary>Thẻ trang: thẻ đang mở tô xanh, không bấm được; thẻ khác tối, bấm để chuyển.</summary>
        public bool Tab(int x, int y, int w, int h, string label, bool active, int layer = 1)
        {
            var r = new Rect(origin.x + x * u, origin.y + y * u, w * u, h * u);
            bool hover = !active && r.Contains(InputBridge.Position);
            if (active) Rect(x, y, w, h, ButtonColor, layer);
            else Frame(x, y, w, h, hover ? ButtonDisabledColor : Field, PanelEdge, layer);
            int tw = PixelText.Measure(label);
            Text(label, x + (w - tw) / 2, y + (h - 7) / 2 + PixelFontRaster.BaselineFromBottom, active || hover ? Ink : InkDim, layer + 1);
            if (active || !InputBridge.Down || InputBridge.Consumed || !r.Contains(InputBridge.Position)) return false;
            InputBridge.Consume();
            SoundFx.Play(Sfx.Click);
            return true;
        }

        /// <summary>Ô tích + nhãn; bấm vào ô hoặc nhãn để đổi. Trả về giá trị mới.</summary>
        public bool Toggle(int x, int y, string label, bool value, int layer = 1)
        {
            int tw = PixelText.Measure(label);
            var r = new Rect(origin.x + x * u, origin.y + y * u, (11 + 4 + tw) * u, 11 * u);
            bool hover = r.Contains(InputBridge.Position);
            Frame(x, y, 11, 11, Field, hover ? ButtonHoverColor : PanelEdge, layer);
            if (value) Rect(x + 3, y + 3, 5, 5, ButtonHoverColor, layer + 1);
            Text(label, x + 15, y + PixelFontRaster.BaselineFromBottom + 1, Ink, layer + 1);
            if (!InputBridge.Down || InputBridge.Consumed || !r.Contains(InputBridge.Position)) return value;
            InputBridge.Consume();
            SoundFx.Play(Sfx.Click);
            return !value;
        }

        /// <summary>
        /// Thanh trượt 0..1. Bấm vào thanh rồi kéo; dragging do nơi gọi giữ giữa các frame.
        /// Trả về giá trị mới.
        /// </summary>
        public float Slider(int x, int y, int w, float value, ref bool dragging, int layer = 1)
        {
            var r = new Rect(origin.x + (x - 2) * u, origin.y + (y - 3) * u, (w + 4) * u, 11 * u);
            if (InputBridge.Down && !InputBridge.Consumed && r.Contains(InputBridge.Position))
            {
                InputBridge.Consume();
                dragging = true;
                HitRegistry.CaptureCount++;
            }
            if (dragging)
            {
                value = Mathf.Clamp01((ToUi(InputBridge.Position).x - x) / w);
                if (!InputBridge.Held)
                {
                    dragging = false;
                    HitRegistry.CaptureCount--;
                }
            }
            Rect(x, y + 1, w, 3, new Color32(70, 78, 92, 255), layer);
            int fw = Mathf.RoundToInt(w * value);
            Rect(x, y + 1, fw, 3, ButtonColor, layer + 1);
            Rect(x + fw - 2, y - 1, 4, 7, dragging ? ButtonHoverColor : Ink, layer + 2); // núm kéo
            return value;
        }

        /// <summary>Thanh chỉ số 0..100.</summary>
        public void Bar(int x, int y, int w, int h, float value)
        {
            float v = Mathf.Clamp(value, 0f, 100f);
            Rect(x, y, w, h, new Color32(70, 78, 92, 255), 1);
            int fw = Mathf.RoundToInt(w * v / 100f);
            if (v > 0f && fw == 0) fw = 1;
            var c = v > 50f ? new Color(0.35f, 0.8f, 0.45f) : v > 25f ? new Color(0.95f, 0.75f, 0.25f) : new Color(0.9f, 0.3f, 0.3f);
            Rect(x, y, fw, h, c, 2);
        }
    }
}
