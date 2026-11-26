using UnityEngine;
using TaskbarMonster.Platform;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Bóng đổ dẹt 1 pixel ảnh dưới chân thú và đồ vật: tín hiệu chiều sâu rẻ nhất.
    ///   - Luôn nằm trên mặt sân, ở hàng chân của lớp mà vật đang (hoặc sắp) đứng.
    ///   - Vật bị nhấc lên cao thì bóng co lại (tối đa còn một nửa), nhìn là biết sẽ rơi xuống đâu.
    /// Màu đặc, không bán trong suốt, vì nền cửa sổ trong suốt không hoà màu đẹp.
    /// Vẽ trên nền (-10) nhưng dưới mọi thú và đồ đạc (0 trở lên).
    /// </summary>
    public sealed class GroundShadow
    {
        const int Order = -5;
        const float ShrinkHeight = 20f; // pixel ảnh: cao cỡ này thì bóng nhỏ nhất

        readonly SpriteRenderer sr;

        public GroundShadow(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = PixelSprites.White; // ô 1x1, pivot góc dưới-trái
            sr.color = GroundView.ShadowColor;
            sr.sortingOrder = Order;
        }

        public void Destroy()
        {
            if (sr != null) Object.Destroy(sr.gameObject);
        }

        public bool Visible
        {
            set { if (sr.enabled != value) sr.enabled = value; }
        }

        /// <summary>
        /// centerX: tâm vật (pixel màn hình). footY: hàng chân trên mặt sân (pixel màn hình).
        /// widthArt: bề ngang vật (pixel ảnh). objectY: đáy vật hiện tại (pixel màn hình).
        /// </summary>
        public void Place(float centerX, float footY, int widthArt, float objectY)
        {
            float s = PixelGrid.Scale;
            float heightArt = Mathf.Max(0f, (objectY - footY) / s);
            float k = 1f - 0.5f * Mathf.Clamp01(heightArt / ShrinkHeight);
            int w = Mathf.Max(2, Mathf.RoundToInt(widthArt * k));
            // Bám lưới pixel ảnh để bóng không bị nhoè giữa hai pixel
            float left = Mathf.Round((centerX - w * s * 0.5f) / s) * s;
            sr.transform.position = new Vector3(left, Mathf.Round(footY), 0f);
            sr.transform.localScale = new Vector3(w * s, s, 1f);
        }
    }
}
