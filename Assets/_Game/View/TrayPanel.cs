using System;
using TaskbarMonster.Core;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Các bảng mở từ menu icon khay (Hướng dẫn, Cài đặt, Quầy trứng, Nhiệm vụ ngày, Sổ tay).
    ///   - Cùng một cỡ và một chỗ (sát góc phải, phía trên dải), nên chuyển bảng không làm
    ///     khung co giãn hay nhảy chỗ.
    ///   - Chân khung có nút "&lt; bảng trước" và "bảng sau &gt;": các bảng nối thành một vòng.
    ///   - Bấm ra ngoài khung hoặc nút × thì đóng.
    /// Lớp con chỉ vẽ nội dung trong Draw(), trong vùng y ContentBottom..ContentTop.
    /// </summary>
    [DefaultExecutionOrder(-20)] // nhận chuột trước thú và đồ đạc
    public abstract class TrayPanel : MonoBehaviour
    {
        public const int W = 228, H = 124;
        protected const int ContentTop = H - 22;   // ngay dưới vạch tiêu đề
        protected const int ContentBottom = 18;    // ngay trên hàng nút chuyển bảng

        protected GameSim sim;
        protected UiCanvas canvas;
        Func<Vector2, bool> hitTest;

        public bool IsOpen { get; private set; }

        /// <summary>Tên ngắn hiện trên nút chuyển bảng.</summary>
        public abstract string Title { get; }

        /// <summary>Bảng trước / sau trong vòng (GameController nối).</summary>
        public TrayPanel Prev, Next;

        /// <summary>Mép trên cửa sổ cần có (pixel màn hình) để khung không bị cắt.</summary>
        /// <remarks>Tính theo kiểu mở lên; mở xuống cần đúng chừng ấy chỗ bên dưới dải.</remarks>
        public static int TopWhenOpen => WindowService.BaseHeight + 2 * PixelText.UiScale + (H + 2) * PixelText.UiScale;
        // Bình thường bảng nằm trên dải; taskbar ở đỉnh thì bảng mở xuống dưới dải
        protected static int BottomY => WindowService.OpensDown
            ? -(H + 2) * PixelText.UiScale
            : WindowService.BaseHeight + 2 * PixelText.UiScale;

        public static T Create<T>(Transform parent, GameSim sim, int sortingOrder) where T : TrayPanel
        {
            var go = new GameObject(typeof(T).Name);
            go.transform.SetParent(parent, false);
            var panel = go.AddComponent<T>();
            panel.sim = sim;
            panel.canvas = new UiCanvas(go.transform, "Canvas", sortingOrder);
            panel.hitTest = p => panel.canvas.Contains(p);
            HitRegistry.Register(panel.hitTest);
            return panel;
        }

        protected virtual void OnDestroy() => HitRegistry.Unregister(hitTest);

        public virtual void Open() => IsOpen = true;

        public virtual void Close()
        {
            IsOpen = false;
            canvas.Hide();
        }

        void Update()
        {
            if (!IsOpen) return;
            Vector2 m = InputBridge.Position;
            if ((InputBridge.Down || InputBridge.RightDown) && !InputBridge.Consumed && !canvas.Contains(m))
            {
                Close();
                return;
            }

            int u = PixelText.UiScale;
            canvas.Begin(new Vector2(Screen.width - W * u - 8f, BottomY), W, H);
            canvas.Frame(0, 0, W, H, UiCanvas.Panel, UiCanvas.PanelEdge);
            canvas.Text(Title, 6, H - 13, UiCanvas.Ink);
            if (canvas.Button(W - 16, H - 16, 12, 13, "×")) { Close(); return; }
            canvas.Rect(4, H - 20, W - 8, 1, UiCanvas.PanelEdge, 1);

            // Chân khung: chuyển sang bảng trước / sau
            canvas.Rect(4, ContentBottom - 2, W - 8, 1, UiCanvas.PanelEdge, 1);
            if (Prev != null)
            {
                string label = "< " + Prev.Title;
                if (canvas.Button(4, 3, PixelText.Measure(label) + 8, 12, label)) { SwitchTo(Prev); return; }
            }
            if (Next != null)
            {
                string label = Next.Title + " >";
                int w = PixelText.Measure(label) + 8;
                if (canvas.Button(W - 4 - w, 3, w, 12, label)) { SwitchTo(Next); return; }
            }

            Draw();
            canvas.End();
            FramePacer.RequestActive();
        }

        void SwitchTo(TrayPanel other)
        {
            canvas.End();
            Close();
            other.Open();
        }

        /// <summary>Vẽ nội dung, toạ độ UI tính từ góc dưới-trái, trong ContentBottom..ContentTop.</summary>
        protected abstract void Draw();

        /// <summary>Nút lật trang đặt trên hàng tiêu đề (dùng cho Sổ tay, Hướng dẫn).</summary>
        protected int Pager(int page, int pages, int x = 150)
        {
            if (pages <= 1) return page;
            if (canvas.Button(x, H - 16, 12, 13, "<", page > 0)) page--;
            string label = $"{page + 1}/{pages}";
            canvas.Text(label, x + 14 + (20 - PixelText.Measure(label)) / 2, H - 13, UiCanvas.InkDim);
            if (canvas.Button(x + 36, H - 16, 12, 13, ">", page < pages - 1)) page++;
            return page;
        }

        protected static string LocalDate(string utcIso)
        {
            if (string.IsNullOrEmpty(utcIso)) return null;
            return DateTime.TryParse(utcIso, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)
                ? t.ToLocalTime().ToString("dd/MM/yyyy")
                : null;
        }
    }
}
