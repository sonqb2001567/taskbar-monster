namespace TaskbarMonster.Core
{
    /// <summary>
    /// Mọi con số cân bằng gom về một chỗ để dễ chỉnh.
    /// Đơn vị thời gian: giờ CHƠI (game đang mở), vì game không tiến triển khi tắt.
    /// </summary>
    public static class Balance
    {
        // --- Suy giảm nhu cầu mỗi giờ chơi ---
        public const float HungerPerHour = 10f;
        public const float HygienePerHour = 5f;
        public const float HygienePerPoopPerHour = 3f;     // mỗi bãi phân chưa dọn
        public const float HappinessPerHour = 4f;
        public const float HappinessDirtyExtraPerHour = 2f; // thêm khi Hygiene < LowNeed
        public const float EnergyAwakePerHour = 8f;
        public const float EnergyAsleepPerHour = 20f;       // ngủ thì hồi

        // --- Health: chỉ giảm khi có nguyên nhân ---
        public const float HealthStarvingPerHour = 6f;      // Hunger = 0
        public const float HealthFilthyBelow = 20f;
        public const float HealthFilthyPerHour = 3f;        // Hygiene < HealthFilthyBelow
        public const float HealthRecoverPerHour = 4f;       // Hunger và Hygiene đều > 50
        public const float HealthWarn = 30f;
        public const float HealthCritical = 10f;

        // --- Ăn ---
        public const int BowlCapacity = 6;
        public const float MealHunger = 35f;
        public const float MealNutrition = 25f;
        public const float MealHappiness = 3f;
        public const float EatSeconds = 2.5f;
        public const float HungryBelow = 60f;   // bát có đồ: đói dưới mức này thì đi ăn
        public const float BegBelow = 40f;      // bát trống: đói dưới mức này thì ra bát đòi ăn
        public const float DigestMinSeconds = 300f;  // ăn xong 5–15 phút thì đi vệ sinh
        public const float DigestMaxSeconds = 900f;

        // --- Tắm, đi vệ sinh, xoa đầu ---
        public const float BatheSeconds = 3f;
        public const float BatheHappiness = -2f;
        public const float PoopSeconds = 1.5f;
        public const float PetHappiness = 12f;
        public const float PetCooldownSeconds = 30f;
        public const float PickUpWhileAsleepHappiness = -3f;

        // --- Ngủ ---
        public const float SleepBelowEnergy = 25f;
        public const float WakeAtEnergy = 95f;

        // --- Di chuyển, đơn vị pixel art ---
        public const float WalkSpeed = 7.5f;   // = 30 px màn hình/giây ở tỉ lệ 4
        public const float EdgeMargin = 6f;

        /// <summary>Dưới ngưỡng này thì hiện bong bóng báo nhu cầu.</summary>
        public const float LowNeed = 30f;
    }
}
