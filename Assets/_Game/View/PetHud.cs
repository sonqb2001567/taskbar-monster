using System.Collections.Generic;
using TaskbarMonster.Core;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Thông tin hiện quanh một con thú:
    ///   - Bong bóng trên đầu cho biết thú ĐANG làm gì (ăn, tắm, đi vệ sinh — còn hiện thêm
    ///     vài giây sau khi xong để người chơi kịp thấy) hoặc ĐANG CẦN gì (đói, bẩn, buồn,
    ///     buồn ngủ, Health thấp).
    ///   - Tên thú khi rê chuột lên (thay chỗ bong bóng), và bảng 5 thanh chỉ số sau nửa giây.
    ///   - Tim bay lên khi được xoa đầu, chơi cùng bạn, hoặc (nghịch ngợm) được nhấc lên.
    ///   - Dấu giận khi thú hung dữ bị nhấc hoặc gầm gừ, mặt buồn khi thú nhút nhát bị tắm.
    /// Mọi thứ vẽ bằng sprite đặc (alpha 0 hoặc 1) vì nền cửa sổ trong suốt
    /// không pha trộn đẹp các điểm ảnh bán trong suốt.
    /// </summary>
    public class PetHud : MonoBehaviour
    {
        const float HoverDelay = 0.4f;
        const int PanelW = 36, PanelRowH = 6, BarW = 24;

        PetView view;
        GameSim sim;
        SpriteRenderer bubble, bubbleIcon, nameBg, nameText;
        Transform panel;
        SpriteRenderer[] barFills;
        float hoverTime;
        Sprite lingerIcon;   // bong bóng hành động vừa xong, giữ thêm một lúc
        float lingerTime;
        const float LingerSeconds = 2.5f;
        readonly List<(Transform t, float age)> hearts = new List<(Transform, float)>();

        public void Init(PetView owner, GameSim simulation)
        {
            view = owner;
            sim = simulation;
            // Gắn vào cha của thú để không bị co giãn theo hoạt ảnh của thú
            var parent = owner.transform.parent;
            bubble = NewSprite(parent, "Bubble", PixelSprites.Bubble, 10);
            bubbleIcon = NewSprite(parent, "BubbleIcon", null, 11);
            nameBg = NewSprite(parent, "NameBg", PixelSprites.White, 12);
            nameBg.color = UiCanvas.Panel;
            nameText = NewSprite(parent, "NameText", null, 13);
            nameText.color = UiCanvas.Ink;
            BuildPanel(parent);
        }

        void OnDestroy()
        {
            if (bubble) Destroy(bubble.gameObject);
            if (bubbleIcon) Destroy(bubbleIcon.gameObject);
            if (nameBg) Destroy(nameBg.gameObject);
            if (nameText) Destroy(nameText.gameObject);
            if (panel) Destroy(panel.gameObject);
            foreach (var h in hearts) if (h.t) Destroy(h.t.gameObject);
        }

        public void OnSimEvent(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Petted:
                    for (int i = 0; i < 3; i++) SpawnHeart(i * 0.15f, (i - 1) * 4f);
                    break;
                case SimEventType.PlayedTogether:
                case SimEventType.Delighted:
                    for (int i = 0; i < 2; i++) SpawnHeart(i * 0.2f, (i == 0 ? -3f : 3f));
                    break;
                case SimEventType.Angry: Linger(PixelSprites.IconAngry); break;
                case SimEventType.Teased: Linger(PixelSprites.IconAngry); break;
                case SimEventType.Sulked:
                case SimEventType.ToyGivenUp: Linger(PixelSprites.IconSad); break;
                case SimEventType.Ate: Linger(PixelSprites.IconEating); break;
                case SimEventType.Bathed: Linger(PixelSprites.IconBathing); break;
                case SimEventType.Pooped: Linger(PixelSprites.IconPooping); break;
            }
        }

        void Linger(Sprite icon)
        {
            lingerIcon = icon;
            lingerTime = LingerSeconds;
        }

        void LateUpdate()
        {
            var d = view.Data;
            float s = PixelGrid.Scale;
            var b = view.VisualBounds;
            bool interacting = view.CurrentMode != PetView.Mode.Sim;

            // --- Bong bóng nhu cầu ---
            if (lingerTime > 0f) lingerTime -= Time.deltaTime;
            bool blink = false;
            Sprite icon = interacting ? null : PickIcon(d, sim.Runtime(d), lingerTime > 0f ? lingerIcon : null, out blink);
            // Chế độ tập trung: chỉ còn cảnh báo sức khỏe
            if (sim.Data.settings.focusMode && icon != PixelSprites.IconWarning) icon = null;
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

            // --- Tên khi rê chuột (thay chỗ bong bóng) ---
            bool showName = view.Hovered && !interacting;
            nameBg.enabled = nameText.enabled = showName;
            if (showName)
            {
                bubble.enabled = bubbleIcon.enabled = false;
                string label = d.dead ? $"{d.name} (đã mất)" : d.name;
                int u = PixelText.UiScale;
                int tw = PixelText.Measure(label);
                float w = (tw + 4) * u, h = (PixelText.LineHeight + 1) * u;
                float x = Mathf.Clamp(Mathf.Round(b.center.x - w / 2f), 0f, Mathf.Max(0f, Screen.width - w));
                float y = Mathf.Round(b.max.y + s);
                nameBg.transform.position = new Vector3(x, y, 0f);
                nameBg.transform.localScale = new Vector3(w, h, 1f);
                nameText.sprite = PixelText.Get(label);
                nameText.transform.position = new Vector3(x + 2 * u, y, 0f);
                nameText.transform.localScale = new Vector3(u, u, 1f);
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

        /// <summary>
        /// Thứ tự ưu tiên: Health nguy kịch > việc đang làm (ăn/tắm/đi vệ sinh) > việc vừa xong
        /// > Health thấp > ngủ > nhu cầu.
        /// </summary>
        static Sprite PickIcon(PetData d, PetRuntime rt, Sprite linger, out bool blink)
        {
            blink = false;
            if (d.dead || d.stage == Stage.Egg) return null;
            if (d.health < Balance.HealthCritical)
            {
                blink = true;
                return PixelSprites.IconWarning;
            }
            switch (rt.Action)
            {
                case PetAction.Eat:
                case PetAction.EatRare: return PixelSprites.IconEating;
                case PetAction.Bathe: return PixelSprites.IconBathing;
                case PetAction.Poop: return PixelSprites.IconPooping;
                case PetAction.Growl: return PixelSprites.IconAngry;
                case PetAction.PlayTogether: return PixelSprites.IconHappy;
                case PetAction.GoSleep: return PixelSprites.IconSleep; // đang lững thững về ổ
            }
            if (linger != null) return linger;
            if (d.health < Balance.HealthWarn) return PixelSprites.IconWarning;
            if (d.asleep) return PixelSprites.IconSleep;
            if (rt.Action == PetAction.Beg || d.hunger < Balance.LowNeed) return PixelSprites.IconHunger;
            if (d.hygiene < Balance.LowNeed) return PixelSprites.IconDirty;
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
