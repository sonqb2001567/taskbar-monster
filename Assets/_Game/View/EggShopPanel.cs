using System;
using TaskbarMonster.Core;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Quầy trứng (mở từ menu chuột phải của icon khay). Hiện tại mọi trứng đều miễn phí;
    /// chỉ giới hạn bởi số ô nhà. Nằm ở góc phải, gần icon khay.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class EggShopPanel : MonoBehaviour
    {
        const int W = 150, H = 72;

        GameSim sim;
        UiCanvas canvas;
        Func<Vector2, bool> hitTest;

        public bool IsOpen { get; private set; }

        /// <summary>Gọi khi người chơi bấm "Lấy trứng" (loài).</summary>
        public event Action<string> EggTaken;

        /// <summary>Mép trên dải cần có (pixel màn hình) để khung mở ra không bị cắt.</summary>
        public static int TopWhenOpen => BottomY + (H + 2) * PixelText.UiScale;
        static int BottomY => WindowService.BaseHeight + 2 * PixelText.UiScale;

        public static EggShopPanel Create(Transform parent, GameSim sim)
        {
            var go = new GameObject("EggShopPanel");
            go.transform.SetParent(parent, false);
            var panel = go.AddComponent<EggShopPanel>();
            panel.sim = sim;
            panel.canvas = new UiCanvas(go.transform, "Canvas", 50);
            panel.hitTest = p => panel.canvas.Contains(p);
            HitRegistry.Register(panel.hitTest);
            return panel;
        }

        void OnDestroy() => HitRegistry.Unregister(hitTest);

        public void Open() => IsOpen = true;

        public void Close()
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

            canvas.Text("Quầy trứng", 6, H - 13, UiCanvas.Ink);
            if (canvas.Button(W - 16, H - 16, 12, 13, "×")) { Close(); return; }
            canvas.Rect(4, H - 20, W - 8, 1, UiCanvas.PanelEdge, 1);
            canvas.Text($"Ô nhà: {sim.Data.pets.Count}/{GameSim.MaxPets}", 6, H - 32, UiCanvas.InkDim);

            // Thẻ trứng (hiện chỉ có một loài)
            var species = SpeciesCatalog.Slime;
            canvas.Frame(4, 4, W - 8, 30, UiCanvas.Field, UiCanvas.PanelEdge, 1);
            canvas.DrawSprite(PixelSprites.Egg, 16, 9, 2, 2);
            canvas.Text($"Trứng {species.DisplayName}", 30, 22, UiCanvas.Ink);
            canvas.Text("Miễn phí", 30, 10, new Color(0.45f, 0.85f, 0.5f));

            bool canTake = sim.CanAddEgg;
            if (canvas.Button(W - 54, 11, 46, 15, canTake ? "Lấy trứng" : "Hết ô", canTake))
                EggTaken?.Invoke(species.Id);

            canvas.End();
            FramePacer.RequestActive();
        }
    }
}
