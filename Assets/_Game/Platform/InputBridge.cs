#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
#define TM_NATIVE
#endif
using UnityEngine;

namespace TaskbarMonster.Platform
{
    /// <summary>
    /// Chuột toàn cục. Đọc được cả khi cửa sổ game không có focus hoặc đang click xuyên qua,
    /// nên không dùng Input Manager / Input System của Unity (chúng chỉ nhận khi cửa sổ có focus).
    /// Toạ độ theo kiểu Unity: pixel, gốc (0,0) ở góc dưới-trái của dải.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class InputBridge : MonoBehaviour
    {
        public static Vector2 Position { get; private set; }
        public static bool Held { get; private set; }
        public static bool Down { get; private set; }
        public static bool Up { get; private set; }

        /// <summary>
        /// Tắt chuột cho mọi thứ trên dải (thú, đồ đạc, bảng): con trỏ coi như ở rất xa, nút không bấm.
        /// Dùng khi dải thu về tấm bảng nhỏ — chỉ tấm bảng đọc chuột qua các giá trị Raw*.
        /// </summary>
        public static bool Muted { get; set; }
        public static Vector2 RawPosition { get; private set; }
        public static bool RawHeld { get; private set; }
        public static bool RawDown { get; private set; }
        public static bool RawUp { get; private set; }
        static readonly Vector2 Far = new Vector2(-9999f, -9999f);

        /// <summary>Chuột phải vừa được bấm trong frame này.</summary>
        public static bool RightDown { get; private set; }
        static bool rightHeld;

        /// <summary>
        /// Một cú bấm chỉ được một đối tượng xử lý: đối tượng nào nhận thì gọi Consume().
        /// Thú chạy trước (execution order -10) nên được ưu tiên hơn bát ăn, phân… nằm dưới nó.
        /// </summary>
        public static bool Consumed { get; private set; }
        public static void Consume() => Consumed = true;

        void Update()
        {
            bool held = ReadButton(out Vector2 pos);
            bool right = ReadRightButton();
            RawDown = held && !RawHeld;
            RawUp = !held && RawHeld;
            RawHeld = held;
            RawPosition = pos;
            bool rightNow = right && !rightHeld;
            rightHeld = right;
            Consumed = false;
            if (Muted)
            {
                Position = Far;
                Down = Up = Held = RightDown = false;
                return;
            }
            RightDown = rightNow;
            Position = pos;
            Down = held && !Held;
            Up = !held && Held;
            Held = held;
        }

#if TM_NATIVE
        static bool ReadButton(out Vector2 pos)
        {
            pos = new Vector2(-9999f, -9999f);
            var hwnd = WindowService.Hwnd;
            if (hwnd != System.IntPtr.Zero
                && Win32.GetCursorPos(out var p)
                && Win32.ScreenToClient(hwnd, ref p)
                && Win32.GetClientRect(hwnd, out var rc)
                && rc.Width > 0 && rc.Height > 0)
            {
                // Quy đổi pixel cửa sổ -> pixel Unity (khác nhau nếu Windows đang scale DPI)
                float sx = Screen.width / (float)rc.Width;
                float sy = Screen.height / (float)rc.Height;
                // WorldBottom: bảng mở xuống thì dải ở mép trên cửa sổ, world dời theo camera
                pos = new Vector2(p.X * sx, (rc.Height - p.Y) * sy + WindowService.WorldBottom);
            }
            return Win32.IsKeyDown(Win32.VK_LBUTTON);
        }

        static bool ReadRightButton() => Win32.IsKeyDown(Win32.VK_RBUTTON);
#else
        // Trong Editor: dùng sự kiện IMGUI của Game view, chỉ để thử nhanh logic kéo thả.
        bool editorHeld, editorRightHeld;
        Vector2 editorPos;

        bool ReadRightButton() => editorRightHeld;

        bool ReadButton(out Vector2 pos)
        {
            pos = editorPos;
            return editorHeld;
        }

        void OnGUI()
        {
            var e = Event.current;
            editorPos = new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y + WindowService.WorldBottom);
            if (e.button == 1)
            {
                if (e.type == EventType.MouseDown) editorRightHeld = true;
                else if (e.type == EventType.MouseUp) editorRightHeld = false;
                return;
            }
            if (e.button != 0) return;
            if (e.type == EventType.MouseDown) editorHeld = true;
            else if (e.type == EventType.MouseUp) editorHeld = false;
        }
#endif
    }
}
