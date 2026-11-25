using System;
using System.Collections.Generic;
using System.Text;

namespace TaskbarMonster.Core
{
    /// <summary>Tên thú: tên ngẫu nhiên khi nở và kiểm tra tên người chơi đặt.</summary>
    public static class Names
    {
        public const int MaxLength = 12;
        public const string EggName = "Trứng";

        static readonly string[] Pool =
        {
            "Mochi", "Bánh Bao", "Su Kem", "Bơ", "Xoài", "Mít", "Kẹo", "Bông", "Đậu", "Na",
            "Cốm", "Sữa", "Mây", "Tròn", "Lúa", "Bột", "Chè", "Thạch", "Kem", "Bắp",
            "Nấm", "Tôm", "Mứt", "Gạo", "Sương", "Bi", "Mận", "Dừa", "Gấc", "Tép"
        };

        /// <summary>Chọn một tên chưa con nào dùng; hết tên thì thêm số phía sau.</summary>
        public static string PickUnique(Random rng, IEnumerable<string> taken)
        {
            var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
            var free = new List<string>();
            foreach (var n in Pool) if (!used.Contains(n)) free.Add(n);
            if (free.Count > 0) return free[rng.Next(free.Count)];

            string baseName = Pool[rng.Next(Pool.Length)];
            for (int i = 2; ; i++)
            {
                string candidate = $"{baseName} {i}";
                if (!used.Contains(candidate)) return candidate;
            }
        }

        /// <summary>
        /// Chuẩn hoá tên người chơi nhập: bỏ ký tự điều khiển, gộp khoảng trắng, cắt độ dài.
        /// Trả về null nếu tên rỗng sau khi chuẩn hoá.
        /// </summary>
        public static string Sanitize(string raw)
        {
            if (raw == null) return null;
            var sb = new StringBuilder();
            bool lastSpace = true;
            foreach (char ch in raw.Normalize(NormalizationForm.FormC))
            {
                if (char.IsControl(ch)) continue;
                if (char.IsWhiteSpace(ch))
                {
                    if (!lastSpace) sb.Append(' ');
                    lastSpace = true;
                    continue;
                }
                sb.Append(ch);
                lastSpace = false;
            }
            string s = sb.ToString().Trim();
            if (s.Length > MaxLength) s = s.Substring(0, MaxLength).TrimEnd();
            return s.Length == 0 ? null : s;
        }
    }
}
