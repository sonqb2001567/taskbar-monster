namespace TaskbarMonster.Core
{
    public readonly struct StatBlock
    {
        public readonly int Strength, Defense, Speed;
        public StatBlock(int strength, int defense, int speed)
        {
            Strength = strength;
            Defense = defense;
            Speed = speed;
        }
    }

    /// <summary>Loài quyết định thú có thích tắm không, hay theo tính cách.</summary>
    public enum BathPref { ByPersonality, Loves, Hates }

    /// <summary>Dữ liệu thiết kế của một loài (không đổi khi chơi).</summary>
    public sealed class SpeciesData
    {
        public string Id;
        public string DisplayName;
        public double HatchSeconds = 15 * 60;
        public float TeenGrowth = 40f;    // Growth tích luỹ để Baby -> Teen (~2 bữa)
        public float AdultGrowth = 160f;  // Growth tích luỹ để Teen -> Adult (~5–6 bữa nữa)
        public StatBlock[] StageStats;    // theo thứ tự Stage: Egg, Baby, Teen, Adult, Alpha

        // --- Tiến hoá Alpha: con trưởng thành có bộ đếm AlphaCounter đạt AlphaThreshold ---
        public string AlphaName;          // "Slime Vua"
        public string AlphaCounter;       // khoá trong PetData.counters: baths, kicks, petted, rareMeals
        public int AlphaThreshold;
        public string AlphaUnit;          // "lần tắm" — hiện tiến độ "12/30 lần tắm"
        public string AlphaHint;          // gợi ý mơ hồ trong Sổ tay khi chưa mở

        // --- Nét riêng của loài, chồng lên tính cách ---
        public BathPref Bath = BathPref.ByPersonality;
        public float HungerMul = 1f;        // tốc độ đói
        public float SleepMul = 1f;         // độ dài giấc ngủ
        public float PetHappinessMul = 1f;  // vui khi được xoa đầu
        public float TeaseMul = 1f, TeaseBase;  // hay trêu: Tease(tính cách) × Mul + Base
        public float BallWeight = 1f, PinwheelWeight = 1f, MillWeight = 1f; // chọn đồ chơi nào
    }

    /// <summary>
    /// Danh mục loài, khai báo bằng code (Core không dùng UnityEngine nên chưa dùng ScriptableObject).
    /// Thời gian ấp và mốc lớn như nhau cho mọi loài; cân bằng riêng sau.
    /// </summary>
    public static class SpeciesCatalog
    {
        public static readonly SpeciesData Slime = new SpeciesData
        {
            Id = "slime",
            DisplayName = "Slime",
            StageStats = new[]
            {
                new StatBlock(0, 0, 0),
                new StatBlock(5, 5, 8),
                new StatBlock(12, 10, 14),
                new StatBlock(25, 20, 24),
                new StatBlock(32, 28, 30)
            },
            AlphaName = "Slime Vua", AlphaCounter = "baths", AlphaThreshold = 30,
            AlphaUnit = "lần tắm", AlphaHint = "Mê tắm lắm..."
        };

        public static readonly SpeciesData Golden = new SpeciesData
        {
            Id = "golden",
            DisplayName = "Chó Golden",
            StageStats = new[]
            {
                new StatBlock(0, 0, 0),
                new StatBlock(6, 4, 9),
                new StatBlock(13, 9, 16),
                new StatBlock(24, 18, 28),
                new StatBlock(31, 24, 36)
            },
            AlphaName = "Golden Huyền thoại", AlphaCounter = "kicks", AlphaThreshold = 150,
            AlphaUnit = "cú đá bóng", AlphaHint = "Mê bóng lắm...",
            Bath = BathPref.Loves, PetHappinessMul = 1.25f, BallWeight = 2f
        };

        public static readonly SpeciesData Cat = new SpeciesData
        {
            Id = "cat",
            DisplayName = "Mèo mướp",
            StageStats = new[]
            {
                new StatBlock(0, 0, 0),
                new StatBlock(4, 4, 10),
                new StatBlock(10, 9, 18),
                new StatBlock(20, 17, 32),
                new StatBlock(26, 22, 40)
            },
            AlphaName = "Mèo Thần Tài", AlphaCounter = "petted", AlphaThreshold = 100,
            AlphaUnit = "lần xoa đầu", AlphaHint = "Mê được xoa...",
            Bath = BathPref.Hates, SleepMul = 1.2f, PinwheelWeight = 2f, MillWeight = 2f
        };

        public static readonly SpeciesData Dragon = new SpeciesData
        {
            Id = "dragon",
            DisplayName = "Rồng con",
            StageStats = new[]
            {
                new StatBlock(0, 0, 0),
                new StatBlock(7, 6, 6),
                new StatBlock(16, 12, 11),
                new StatBlock(32, 22, 18),
                new StatBlock(42, 30, 24)
            },
            AlphaName = "Rồng Lửa", AlphaCounter = "rareMeals", AlphaThreshold = 15,
            AlphaUnit = "quả hiếm", AlphaHint = "Ăn đồ quý...",
            HungerMul = 1.25f, TeaseMul = 1.5f, TeaseBase = 0.8f
        };

        /// <summary>Mọi loài, theo thứ tự hiện trong Quầy trứng và Sổ tay.</summary>
        public static readonly SpeciesData[] All = { Slime, Golden, Cat, Dragon };

        public static SpeciesData Get(string id)
        {
            foreach (var s in All) if (s.Id == id) return s;
            return Slime; // id lạ (save cũ hỏng): coi như slime
        }

        /// <summary>Loài kế tiếp trong danh mục (vòng lại) — dùng cho công cụ debug.</summary>
        public static SpeciesData Next(string id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].Id == id) return All[(i + 1) % All.Length];
            return All[0];
        }
    }
}
