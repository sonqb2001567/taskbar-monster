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
        public const float EnergyAwakePerHour = 16f;

        // --- Health: chỉ giảm khi có nguyên nhân ---
        public const float HealthStarvingPerHour = 6f;      // Hunger = 0
        public const float HealthFilthyBelow = 20f;
        public const float HealthFilthyPerHour = 3f;        // Hygiene < HealthFilthyBelow
        public const float HealthRecoverPerHour = 4f;       // Hunger và Hygiene đều > 50
        public const float HealthWarn = 30f;
        public const float HealthCritical = 10f;

        // --- Ăn: kiểu "ăn vặt" — bữa nhỏ, ăn chậm, khoảng 1,5 giờ chơi ra bát một lần ---
        public const int BowlCapacity = 6;
        public const float MealHunger = 15f;      // mỗi phần ăn, cộng dần trong lúc ăn
        public const float MealNutrition = 11f;   // giữ tỉ lệ dinh dưỡng/no như bản cũ (25/35)
        public const float MealHappiness = 3f;
        public const float EatSeconds = 300f;     // một phần ăn kéo dài 5 phút
        public const float HungryBelow = 80f;     // bát có đồ: đói dưới mức này thì đi ăn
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
        public const float SleepMinSeconds = 8f * 60f;    // mỗi giấc ngủ dài 8–15 phút, dậy là đầy năng lượng
        public const float SleepMaxSeconds = 15f * 60f;

        // --- Di chuyển, đơn vị pixel art ---
        public const float WalkSpeed = 7.5f;   // = 30 px màn hình/giây ở tỉ lệ 4
        public const float EdgeMargin = 6f;

        /// <summary>Dưới ngưỡng này thì hiện bong bóng báo nhu cầu.</summary>
        public const float LowNeed = 30f;

        // Thức ăn hiếm (thưởng nhiệm vụ ngày): ăn nhanh, no và lớn nhanh hơn một bữa thường
        public const float RareEatSeconds = 3f;
        public const float RareHunger = 30f;
        public const float RareNutrition = 25f;   // bữa thường: 11
        public const float RareHappiness = 10f;
        public const int StarterRareFood = 1;     // save v1 cũ được tặng một quả (game mới thì không)
        public const int StarterCoins = 30;       // game mới: đủ mua ngay một món rẻ
        public const int QuestCoins = 10;         // thưởng mỗi nhiệm vụ ngày

        // Ổ ngủ: 2 chỗ; ngủ trong ổ giấc ngắn hơn (×0,75) và dậy vui hơn
        public const int BedSlots = 2;
        public const float BedSleepFactor = 0.75f;
        public const float BedHappiness = 5f;

        // Bát to dần theo số thú đã nở (mỗi con một phần), từ 6 tới 12
        public const int BowlCapacityMax = 12;

        // Đi tìm đồ chơi quá lâu mà không chơi được thì bỏ cuộc
        public const float ToySearchGiveUpSeconds = 5f * 60f;
    }
}
