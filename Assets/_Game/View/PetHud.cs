using System.Collections.Generic;
using TaskbarMonster.Core;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Thông tin hiện quanh một con thú:
    ///   - Bong bóng trên đầu khi có nhu cầu (đói, bẩn, buồn, buồn ngủ, Health thấp).
    ///   - Bảng 5 thanh chỉ số khi rê chuột lên thú khoảng nửa giây.
    ///   - Tim bay lên khi được xoa đầu.
    /// Mọi thứ vẽ bằng sprite đặc (alpha 0 hoặc 1) vì nền cửa sổ trong suốt
    /// không pha trộn đẹp các điểm ảnh bán trong suốt.
    /// </summary>
    public class PetHud : MonoBehaviour
    {
        const float HoverDelay = 0.4f;
        const int PanelW = 36, PanelRowH = 6, BarW = 24;

        PetView view;
        GameSim sim;
        SpriteRenderer bubble, bubbleIcon;
        Transform panel;
        SpriteRenderer[] barFills;
        float hoverTime;
        readonly List<(Transform t, float age)> hearts = new List<(Transform, float)>();

        public void Init(PetView owner, GameSim simulation)
        {
            view = owner;
            sim = simulation;
            // Gắn vào cha của thú để không bị co giãn theo hoạt ảnh của thú
            var parent = owner.transform.parent;
            bubble = NewSprite(parent, "Bubble", PixelSprites.Bubble, 10);
            bubbleIcon = NewSprite(parent, "BubbleIcon", null, 11);
            BuildPanel(parent);
        }

        void OnDestroy()
        {
            if (bubble) Destroy(bubble.gameObject);
            if (bubbleIcon) Destroy(bubbleIcon.gameObject);
            if (panel) Destroy(panel.gameObject);
            foreach (var h in hearts) if (h.t) Destroy(h.t.gameObject);
        }

        public void OnSimEvent(SimEvent e)
        {
            if (e.Type == SimEventType.Petted)
                for (int i = 0; i < 3; i++) SpawnHeart(i * 0.15f, (i - 1) * 4f);
        }

        void LateUpdate()
        {
            var d = view.Data;
            float s = PixelGrid.Scale;
            var b = view.VisualBounds;
            bool interacting = view.CurrentMode != PetView.Mode.Sim;

            // --- Bong bóng nhu cầu ---
            bool blink = false;
            Sprite icon = interacting ? null : PickIcon(d, sim.Runtime(d), out blink);
            bool showBubble = icon != null && !(blink && Mathf.Repeat(Time.time, 1f) < 0.35f);
            bubble.enabled = bubbleIcon.enabled = showBubble;
            if (showBubble)
            {
                float x = Mathf.Round(b.center.x);
                float y = Mathf.Round(b.max.y + s);
                Place(bubble.transform, x, y, s);
                bubbleIcon.sprite = icon;
                Place(bubbleIcon.transform, x, y + 3f * s, s);
            }

            // --- Bảng chỉ số khi rê chuột ---
            hoverTime = view.Hovered && !interacting && !d.dead && d.stage != Stage.Egg ? hoverTime + Time.deltaTime : 0f;
            bool showPanel = hoverTime >= HoverDelay;
            if (panel.gameObject.activeSelf != showPanel) panel.gameObject.SetActive(showPanel);
            if (showPanel) UpdatePanel(d, b, s);

            // --- Tim bay lên ---
            for (int i = hearts.Count - 1; i >= 0; i--)
            {
                var (t, age) = hearts[i];
                age += Time.deltaTime;
                if (age > 1.2f || t == null)
                {
                    if (t) Destroy(t.gameObject);
                    hearts.RemoveAt(i);
                    continue;
                }
                hearts[i] = (t, age);
                t.gameObject.SetActive(age >= 0f);
                var p = t.position;
                p.y = Mathf.Round(b.max.y + Mathf.Max(0f, age) * 14f * s);
                t.position = p;
            }
        }

        static Sprite PickIcon(PetData d, PetRuntime rt, out bool blink)
        {
            blink = false;
            if (d.dead || d.stage == Stage.Egg) return null;
            if (d.health < Balance.HealthWarn)
            {
                blink = d.health < Balance.HealthCritical;
                return PixelSprites.IconWarning;
            }
            if (d.asleep) return PixelSprites.IconSleep;
            if (rt.Action == PetAction.Beg || d.hunger < Balance.LowNeed) return PixelSprites.IconHunger;
            if (d.hygiene < Balance.LowNeed) return PixelSprites.IconHygiene;
            if (d.happiness < Balance.LowNeed) return PixelSprites.IconSad;
            return null;
        }

        // ------------------------------------------------------------------ bảng chỉ số

        void BuildPanel(Transform parent)
        {
            panel = new GameObject("StatsPanel").transform;
            panel.SetParent(parent, false);
            int h = PanelRowH * 5 + 3;
            NewRect(panel, "Bg", 0, 0, PanelW, h, PixelSprites.Palette('n'), 20);

            Sprite[] icons = { PixelSprites.IconHunger, PixelSprites.IconHygiene, PixelSprites.IconHappy, PixelSprites.IconEnergy, PixelSprites.IconHealth };
            barFills = new SpriteRenderer[5];
            for (int i = 0; i < 5; i++)
            {
                int y = h - 2 - (i + 1) * PanelRowH + 1; // từ trên xuống
                var ic = NewSprite(panel, "Icon", icons[i], 21);
                ic.transform.localPosition = new Vector3(2 + 2.5f, y, 0f);
                NewRect(panel, "Track", 9, y + 1, BarW, 3, PixelSprites.Palette('l'), 21);
                barFills[i] = NewRect(panel, "Fill", 9, y + 1, BarW, 3, Color.white, 22);
            }
            panel.gameObject.SetActive(false);
        }

        void UpdatePanel(PetData d, Bounds b, float s)
        {
            float[] values = { d.hunger, d.hygiene, d.happiness, d.energy, d.health };
            for (int i = 0; i < 5; i++)
            {
                float v = Mathf.Clamp(values[i], 0f, 100f);
                var fill = barFills[i];
                int w = Mathf.Max(v > 0f ? 1 : 0, Mathf.RoundToInt(BarW * v / 100f));
                fill.enabled = w > 0;
                var ls = fill.transform.localScale;
                fill.transform.localScale = new Vector3(w, ls.y, 1f);
                fill.color = v > 50f ? new Color(0.35f, 0.8f, 0.45f) : v > 25f ? new Color(0.95f, 0.75f, 0.25f) : new Color(0.9f, 0.3f, 0.3f);
            }

            // Đặt bên phải thú; sát mép phải thì chuyển sang trái
            float panelWpx = PanelW * s;
            float x = b.max.x + 2f * s;
            if (x + panelWpx > Screen.width) x = b.min.x - 2f * s - panelWpx;
            // Bảng cao 33 pixel ảnh: đặt trên mặt cỏ nếu đủ chỗ, không thì hạ xuống để không bị cắt đỉnh
            int panelH = PanelRowH * 5 + 3;
            float y = Mathf.Min(GroundView.FloorY, PixelGrid.StripArtHeight - panelH - 1) * s;
            panel.position = new Vector3(Mathf.Round(x), y, 0f);
            panel.localScale = new Vector3(s, s, 1f);
        }

        // ------------------------------------------------------------------ tim

        void SpawnHeart(float delay, float offsetArt)
        {
            var sr = NewSprite(view.transform.parent, "Heart", PixelSprites.IconHappy, 15);
            var b = view.VisualBounds;
            float s = PixelGrid.Scale;
            Place(sr.transform, Mathf.Round(b.center.x + offsetArt * s), Mathf.Round(b.max.y), s);
            sr.gameObject.SetActive(false);
            hearts.Add((sr.transform, -delay));
        }

        // ------------------------------------------------------------------ tiện ích

        static SpriteRenderer NewSprite(Transform parent, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>Hình chữ nhật đặc, toạ độ pixel ảnh tính từ góc dưới-trái của cha.</summary>
        static SpriteRenderer NewRect(Transform parent, string name, float x, float y, float w, float h, Color color, int order)
        {
            var sr = NewSprite(parent, name, PixelSprites.White, order);
            sr.color = color;
            sr.transform.localPosition = new Vector3(x, y, 0f);
            sr.transform.localScale = new Vector3(w, h, 1f);
            return sr;
        }

        static void Place(Transform t, float x, float y, float s)
        {
            t.position = new Vector3(x, y, 0f);
            t.localScale = new Vector3(s, s, 1f);
        }
    }
}
