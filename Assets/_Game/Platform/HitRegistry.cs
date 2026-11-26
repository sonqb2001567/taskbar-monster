using System;
using System.Collections.Generic;
using UnityEngine;

namespace TaskbarMonster.Platform
{
    /// <summary>
    /// Các vùng "đặc" của dải (thú, UI). Con trỏ nằm ngoài mọi vùng này thì cửa sổ
    /// chuyển sang click xuyên qua, để người chơi bấm được desktop / app phía sau.
    /// </summary>
    public static class HitRegistry
    {
        static readonly List<Func<Vector2, bool>> targets = new();

        /// <summary>&gt; 0 khi đang kéo thả: giữ cửa sổ đặc dù con trỏ ra khỏi thú.</summary>
        public static int CaptureCount;
        public static bool IsCaptured => CaptureCount > 0;

        public static void Register(Func<Vector2, bool> hitTest) => targets.Add(hitTest);
        public static void Unregister(Func<Vector2, bool> hitTest) => targets.Remove(hitTest);

        /// <summary>Khi khác null, chỉ vùng này được tính (dải thu về tấm bảng nhỏ).</summary>
        public static Func<Vector2, bool> Exclusive;

        public static bool HitAny(Vector2 unityScreenPos)
        {
            if (Exclusive != null) return Exclusive(unityScreenPos);
            for (int i = 0; i < targets.Count; i++)
                if (targets[i](unityScreenPos)) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            targets.Clear();
            CaptureCount = 0;
            Exclusive = null;
        }
    }
}
