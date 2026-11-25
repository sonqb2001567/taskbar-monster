using UnityEngine;

namespace TaskbarMonster.Platform
{
    /// <summary>
    /// Quy đổi giữa pixel art và pixel màn hình: 1 pixel ảnh = Scale pixel màn hình.
    /// Scale tính theo DPI của Windows để thú không bị bé tí trên màn 150%.
    /// </summary>
    public static class PixelGrid
    {
        /// <summary>
        /// Chiều cao dải game tính bằng pixel ảnh. Đủ cho: nền cỏ (2) + thú lớn (14) +
        /// bong bóng (1 + 9), và bảng chỉ số cao 33.
        /// </summary>
        public const int StripArtHeight = 35;

        static int scale;

        public static int Scale
        {
            get
            {
                if (scale == 0)
                {
                    float dpi = Screen.dpi > 0f ? Screen.dpi / 96f : 1f;
                    scale = Mathf.Max(2, Mathf.RoundToInt(4f * dpi));
                }
                return scale;
            }
        }

        public static float ToScreen(float art) => art * Scale;
        public static float ToArt(float screen) => screen / Scale;
        public static float RoomWidthArt => Screen.width / (float)Scale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => scale = 0;
    }
}
