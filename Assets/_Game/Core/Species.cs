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

    /// <summary>Dữ liệu thiết kế của một loài (không đổi khi chơi).</summary>
    public sealed class SpeciesData
    {
        public string Id;
        public string DisplayName;
        public double HatchSeconds;
        public float TeenGrowth;     // Growth tích luỹ để Baby -> Teen
        public float AdultGrowth;    // Growth tích luỹ để Teen -> Adult
        public StatBlock[] StageStats; // theo thứ tự Stage: Egg, Baby, Teen, Adult
    }

    /// <summary>
    /// Danh mục loài. M1 chỉ có một loài và khai báo bằng code; M3 chuyển sang
    /// ScriptableObject khi có nhiều loài và cần chỉnh trong Editor.
    /// </summary>
    public static class SpeciesCatalog
    {
        public static readonly SpeciesData Slime = new SpeciesData
        {
            Id = "slime",
            DisplayName = "Slime",
            HatchSeconds = 15 * 60,
            TeenGrowth = 40f,    // ~2 bữa
            AdultGrowth = 160f,  // ~5–6 bữa nữa
            StageStats = new[]
            {
                new StatBlock(0, 0, 0),
                new StatBlock(5, 5, 8),
                new StatBlock(12, 10, 14),
                new StatBlock(25, 20, 24)
            }
        };

        public static SpeciesData Get(string id) => Slime; // chỉ có một loài ở M1
    }
}
