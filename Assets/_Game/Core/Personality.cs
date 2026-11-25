namespace TaskbarMonster.Core
{
    /// <summary>
    /// Một tính cách = một bộ hệ số nhân vào AI và phản ứng. Thêm tính cách mới chỉ là thêm dữ liệu.
    /// Hệ số 1 = bình thường.
    /// </summary>
    public sealed class PersonalityDef
    {
        public string Id;

        // Trọng số điểm cho các việc tự làm (Utility AI)
        public float Wander = 1f, Idle = 1f, Sleep = 1f, Toy = 1f, Social = 1f, Hide = 0f, Tease = 0f;

        // Biểu cảm lúc rảnh: xác suất đứng rảnh thì làm biểu cảm, và kiểu nào hay làm
        public float EmoteChance = 0.35f;
        public (EmoteKind kind, float weight)[] Emotes =
            { (EmoteKind.LookAround, 1f), (EmoteKind.Scratch, 1f), (EmoteKind.Bounce, 1f), (EmoteKind.Yawn, 0.5f) };

        public float WalkSpeed = 1f;           // nhân vào Balance.WalkSpeed
        public float EnergyDrain = 1f;         // nhân vào tốc độ mất năng lượng khi thức
        public float SleepBelow = Balance.SleepBelowEnergy;

        // Phản ứng với người chơi
        public float PetHappinessMul = 1f;     // xoa đầu
        public float PickUpHappiness;          // bị nhấc lên (âm = khó chịu)
        public int StartleUntilPets;           // giật mình trong N lần xoa đầu đầu tiên
        public bool LikesBath = true;          // false: tắm vẫn sạch nhưng hờn dỗi

        // Với thú khác
        public float AvoidRange = 18f;         // ghét con nào thì tránh khi nó lại gần trong tầm này (pixel ảnh)
        public bool Growls;                    // gầm gừ trước khi bỏ đi, kể cả khi chỉ "không ưa"
        public bool HogsBowl;                  // ăn thì đẩy những con không phải bạn ra khỏi bát
    }

    /// <summary>Bảng tính cách (theo mục 3.3 của tài liệu thiết kế) và độ hợp nhau giữa các tính cách.</summary>
    public static class PersonalityCatalog
    {
        public static readonly PersonalityDef Shy = new PersonalityDef
        {
            Id = "shy", Wander = 0.6f, Idle = 1.2f, Toy = 0.6f, Social = 0.6f, Hide = 1f, WalkSpeed = 0.9f,
            PetHappinessMul = 1.15f, PickUpHappiness = -2f, StartleUntilPets = 3, AvoidRange = 28f,
            LikesBath = false, EmoteChance = 0.4f,
            Emotes = new[] { (EmoteKind.LookAround, 3f), (EmoteKind.Scratch, 1f) }
        };

        public static readonly PersonalityDef Playful = new PersonalityDef
        {
            Id = "playful", Wander = 1.3f, Idle = 0.7f, Toy = 2.2f, Social = 1.3f, WalkSpeed = 1.25f,
            EnergyDrain = 1.2f, PickUpHappiness = 4f, Tease = 1.8f, EmoteChance = 0.45f,
            Emotes = new[] { (EmoteKind.Bounce, 3f), (EmoteKind.LookAround, 1f) }
        };

        public static readonly PersonalityDef Friendly = new PersonalityDef
        {
            Id = "friendly", Social = 1.8f, PetHappinessMul = 1.4f, PickUpHappiness = 1f, AvoidRange = 12f
        };

        public static readonly PersonalityDef Aggressive = new PersonalityDef
        {
            Id = "aggressive", Wander = 1.4f, Idle = 0.8f, Toy = 0.8f, Social = 0.6f, WalkSpeed = 1.1f,
            PickUpHappiness = -6f, AvoidRange = 22f, Growls = true, HogsBowl = true,
            Emotes = new[] { (EmoteKind.Stomp, 3f), (EmoteKind.LookAround, 1f) }
        };

        public static readonly PersonalityDef Lazy = new PersonalityDef
        {
            Id = "lazy", Wander = 0.5f, Idle = 1.4f, Sleep = 1.6f, Toy = 0.5f, Social = 0.8f, WalkSpeed = 0.75f,
            EnergyDrain = 0.7f, SleepBelow = 40f, EmoteChance = 0.4f,
            Emotes = new[] { (EmoteKind.Yawn, 3f), (EmoteKind.Scratch, 1f) }
        };

        public static PersonalityDef Get(string id)
        {
            switch (id)
            {
                case "shy": return Shy;
                case "playful": return Playful;
                case "aggressive": return Aggressive;
                case "lazy": return Lazy;
                default: return Friendly;
            }
        }

        static readonly string[] Order = { "shy", "playful", "friendly", "aggressive", "lazy" };

        // Độ hợp nhau khi gặp lần đầu (mục 5.2): hàng/cột theo Order
        static readonly int[,] Compat =
        {
            //            shy  playful friendly aggr  lazy
            /* shy */   {  10,  -10,     20,    -30,   10 },
            /* playful*/{ -10,   20,     20,    -10,   -5 },
            /* friendly*/{ 20,   20,     30,    -10,   15 },
            /* aggr */  { -30,  -10,    -10,    -30,    0 },
            /* lazy */  {  10,   -5,     15,      0,   20 },
        };

        public static int Compatibility(string a, string b)
        {
            int i = System.Array.IndexOf(Order, a), j = System.Array.IndexOf(Order, b);
            return i < 0 || j < 0 ? 0 : Compat[i, j];
        }
    }
}
