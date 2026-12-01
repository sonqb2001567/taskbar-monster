using System;
using System.Collections.Generic;

namespace TaskbarMonster.Core
{
    public enum HomeItem { Bowl, Bath, Sack, Ball, Basket, Pinwheel, Bed, Mill, Sign }

    /// <summary>Chỗ thú ăn: bát, hoặc máng ở chân cối xay gió.</summary>
    public enum FoodSource { Bowl, Mill }

    public enum PetAction
    {
        Idle, Wander, GoEat, Eat, Beg, Poop, Sleep, Held, Bathe, Dead,
        Hide, PlayToy, Socialize, PlayTogether, Growl, Flee,
        Emote, Tease, EatRare, GoSleep
    }

    /// <summary>Biểu cảm lúc rảnh (PetAction.Emote), mỗi tính cách hay làm vài kiểu.</summary>
    public enum EmoteKind { Yawn, Scratch, LookAround, Bounce, Stomp }

    public enum SimEventType
    {
        Hatched, Evolved, Ate, Pooped, PoopCleaned, Bathed, Petted,
        FoodAdded, BowlRefilled, HealthLow, HealthCritical, Died, NewEgg, Renamed,
        Angry, Delighted, PlayedTogether, Growled, BallKicked,
        Teased, Sulked,
        QuestCompleted, NewQuests, CatalogUnlocked,
        PinwheelSpun, ToyGivenUp, MillSpun, ItemBought, CoinsEarned
    }

    public readonly struct SimEvent
    {
        public readonly SimEventType Type;
        public readonly PetData Pet; // null với sự kiện của căn nhà
        public readonly string Tag;  // thông tin thêm, ví dụ món vừa mua (ItemBought)
        public SimEvent(SimEventType type, PetData pet, string tag = null)
        {
            Type = type;
            Pet = pet;
            Tag = tag;
        }
        public override string ToString() => $"{Type}{(Pet != null ? " " + Pet.name : "")}";
    }

    /// <summary>Trạng thái tạm của AI, không cần lưu (tính lại được khi load).</summary>
    public sealed class PetRuntime
    {
        public PetAction Action = PetAction.Idle;
        public float Timer;
        public float TargetX;
        public bool Arrived = true;
        public int Dir = 1;
        public float ThinkTimer;
        public int HealthBand; // 0 bình thường, 1 dưới mức cảnh báo, 2 nguy kịch
        public string PartnerId;     // bạn đang chơi cùng / con đang gầm gừ
        public int KicksLeft;        // số lần đá bóng / vỗ chong chóng còn lại trong lượt chơi
        public ToyKind ToyTarget;    // món đồ chơi đang đi tìm
        public FoodSource Food;      // đang đi tới / đang ăn ở bát hay cối xay
        public float SearchTime;     // đã tìm bao lâu (giây) kể từ lần chơi được gần nhất
        public bool ResumeToy;       // đang trong lượt chơi: bị nhấc / tắm xong thì tìm tiếp
        public bool InBed;           // đang ngủ trong ổ
        public int BedSlot;          // chỗ trong ổ (0 trái, 1 phải)
        public float SocialCooldown; // nghỉ một lúc sau khi chơi / tránh nhau
        public float PlayBudget;     // thời gian tối đa cho một lượt đuổi bóng / đi tìm bạn
        public float GrowlCooldown;  // gầm gừ xong phải chờ một lúc mới gầm gừ lại
        public EmoteKind Emote;      // kiểu biểu cảm khi Action == Emote
        public float SleepRate;      // năng lượng hồi mỗi giây trong giấc ngủ hiện tại
        public PetAction LastLeisure = PetAction.Idle; // việc rảnh lần trước, để có "quán tính"
    }

    /// <summary>
    /// Toàn bộ luật chơi của căn nhà: nhu cầu, ăn uống, vệ sinh, tiến hoá, AI.
    /// C# thuần, không phụ thuộc Unity: test được bằng EditMode test, và sau này
    /// chạy lại được trên server công viên.
    ///
    /// Cách dùng: view gọi Tick(dt) mỗi frame, gọi các lệnh (AddFood, Pet, PickUp…)
    /// khi người chơi thao tác, rồi đọc + xoá danh sách Events để chạy hiệu ứng.
    /// </summary>
    public sealed partial class GameSim
    {
        // Kích thước đồ đạc, pixel art. Vị trí nằm trong SaveData.home vì người chơi kéo thả được.
        public const float BowlHalfWidth = 6f;
        public const float BathHalfWidth = 10f;
        public const float SackHalfWidth = 4f;
        public const float BasketHalfWidth = 5.5f;
        const float ReachDistance = 1.5f; // đứng cách bát bao xa thì ăn được
        const float DislikedBathHappiness = 5f;

        /// <summary>Người chơi đang cầm bát / bồn trên tay (không lưu).</summary>
        public bool BowlHeld { get; private set; }
        public bool BathHeld { get; private set; }

        /// <summary>Bát có đồ và đang nằm dưới đất.</summary>
        public bool BowlAvailable => Data.home.bowlFood > 0 && !BowlHeld;

        public static readonly string[] Personalities = { "shy", "playful", "friendly", "aggressive", "lazy" };

        /// <summary>Số ô nhà: thú (kể cả trứng đang ấp và mộ chưa dọn) không vượt quá số này.</summary>
        public const int MaxPets = 12;

        public SaveData Data { get; }
        public float RoomWidth { get; set; } = 400f; // view cập nhật theo độ rộng dải
        public readonly List<SimEvent> Events = new List<SimEvent>();

        readonly Random rng;
        readonly Dictionary<string, PetRuntime> runtimes = new Dictionary<string, PetRuntime>();

        public GameSim(SaveData data, int seed)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            rng = new Random(seed);
            Data.quests ??= new QuestBoard();
            Data.catalog ??= new CatalogData();
            Data.settings ??= new SettingsData();
        }

        // ------------------------------------------------------------------ tạo mới

        public static SaveData NewGame(Random rng)
        {
            var data = new SaveData();
            data.home.bowlFood = Balance.BowlCapacity;
            // Nhà mới chỉ có bát, túi đồ ăn, bồn tắm (và tấm bảng ẩn). Đồ khác mua bằng xu ở Cửa hàng:
            // đồ chơi chưa mua coi như đang cất trong khay nên thú không thấy, không chơi.
            data.home.coins = Balance.StarterCoins;
            data.home.ballStored = data.home.pinwheelStored = data.home.millStored = true;
            data.pets.Add(NewEgg(rng, 90f));
            return data;
        }

        public static PetData NewEgg(Random rng, float x, string speciesId = "slime")
        {
            var species = SpeciesCatalog.Get(speciesId);
            return new PetData
            {
                id = Guid.NewGuid().ToString("N"),
                speciesId = species.Id,
                name = Names.EggName,
                stage = Stage.Egg,
                gender = rng.Next(2) == 0 ? Gender.Male : Gender.Female,
                personality = Personalities[rng.Next(Personalities.Length)],
                x = x
            };
        }

        public bool IsInBath(float x) => !BathHeld && Math.Abs(x - Data.home.bathX) <= BathHalfWidth;


        public PetRuntime Runtime(PetData p)
        {
            if (runtimes.TryGetValue(p.id, out var rt)) return rt;
            rt = new PetRuntime { HealthBand = HealthBandOf(p.health) };
            if (p.dead) rt.Action = PetAction.Dead;
            runtimes[p.id] = rt;
            if (p.asleep && !p.dead) GoToSleep(p, rt); // mở game lúc thú đang ngủ: ngủ nốt một giấc mới (dưới đất)
            return rt;
        }

        // ------------------------------------------------------------------ vòng mô phỏng

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            Data.playSeconds += dt;
            if (relationsDirty) EnsureRelations();
            if (recordsDirty) EnsureRecords();
            UpdateBowlCapacity();
            TickQuests(dt);
            TickBall(dt);
            TickToys(dt);
            TickRelations(dt);
            for (int i = 0; i < Data.pets.Count; i++) TickPet(Data.pets[i], dt);
        }

        void TickPet(PetData p, float dt)
        {
            var rt = Runtime(p);
            p.ageSeconds += dt;
            p.stageSeconds += dt;
            if (p.petCooldown > 0f) p.petCooldown = Math.Max(0f, p.petCooldown - dt);
            p.x = Clamp(p.x, Balance.EdgeMargin, Math.Max(Balance.EdgeMargin, RoomWidth - Balance.EdgeMargin));

            if (p.dead)
            {
                rt.Action = PetAction.Dead;
                return;
            }

            if (p.stage == Stage.Egg)
            {
                if (p.stageSeconds >= SpeciesCatalog.Get(p.speciesId).HatchSeconds && rt.Action != PetAction.Held)
                    Hatch(p, rt);
                return; // trứng không có nhu cầu
            }

            TickNeeds(p, rt, dt);
            if (p.dead) return;
            // Bộ đếm Alpha tăng ở nhiều chỗ (tắm, đá bóng, xoa đầu, ăn quả hiếm): kiểm tra mỗi tick cho gọn
            if (p.stage == Stage.Adult && AlphaReady(p)) CheckEvolve(p);
            TickBehaviour(p, rt, dt);
        }

        void TickNeeds(PetData p, PetRuntime rt, float dt)
        {
            float h = dt / 3600f;
            var home = Data.home;

            if (p.asleep) p.energy += rt.SleepRate * dt; // giấc ngủ ngắn: hồi đầy trong 8–15 phút
            else p.energy -= Balance.EnergyAwakePerHour * Pd(p).EnergyDrain * h;
            p.hunger -= Balance.HungerPerHour * h * Sp(p).HungerMul;
            p.hygiene -= (Balance.HygienePerHour + Balance.HygienePerPoopPerHour * home.poops.Count) * h;
            p.happiness -= (Balance.HappinessPerHour
                            + (p.hygiene < Balance.LowNeed ? Balance.HappinessDirtyExtraPerHour : 0f)) * h;

            float healthRate = 0f;
            if (p.hunger <= 0f) healthRate -= Balance.HealthStarvingPerHour;
            if (p.hygiene < Balance.HealthFilthyBelow) healthRate -= Balance.HealthFilthyPerHour;
            if (p.hunger > 50f && p.hygiene > 50f) healthRate += Balance.HealthRecoverPerHour;
            p.health += healthRate * h;

            p.hunger = Clamp01x100(p.hunger);
            p.hygiene = Clamp01x100(p.hygiene);
            p.happiness = Clamp01x100(p.happiness);
            p.energy = Clamp01x100(p.energy);
            p.health = Clamp01x100(p.health);

            if (p.digesting)
            {
                p.digestSeconds -= dt;
                if (p.digestSeconds <= 0f)
                {
                    p.digesting = false;
                    p.needsPoop = true;
                }
            }

            // Cảnh báo Health: chỉ phát khi tụt xuống mức tệ hơn
            int band = HealthBandOf(p.health);
            if (band > rt.HealthBand)
                Events.Add(new SimEvent(band == 2 ? SimEventType.HealthCritical : SimEventType.HealthLow, p));
            rt.HealthBand = band;

            if (p.health <= 0f) Die(p, rt);
        }

        void TickBehaviour(PetData p, PetRuntime rt, float dt)
        {
            var pd = Pd(p);
            if (rt.SocialCooldown > 0f) rt.SocialCooldown -= dt;
            if (rt.GrowlCooldown > 0f) rt.GrowlCooldown -= dt;

            // Các hành động có thời lượng, không bị chen ngang
            switch (rt.Action)
            {
                case PetAction.PlayTogether:
                    TickPlayTogether(p, rt, dt);
                    return;
                case PetAction.Growl:
                    if ((rt.Timer -= dt) <= 0f) FleeFrom(p, rt, FindPet(rt.PartnerId));
                    return;
                case PetAction.Tease when rt.Arrived:
                    if ((rt.Timer -= dt) <= 0f) Begin(rt, PetAction.Idle, Lerp(1f, 2.5f, (float)rng.NextDouble()));
                    return;
                case PetAction.Held:
                    return;
                case PetAction.EatRare:
                    if ((rt.Timer -= dt) <= 0f) FinishEatRare(p, rt);
                    return;
                case PetAction.Eat:
                    // Phần ăn đã lấy khỏi bát lúc bắt đầu; bát bị nhấc / dời giữa bữa thì ngừng,
                    // phần đã ăn được vẫn tính.
                    if (!SourceUsable(rt.Food) || !NearFood(p, rt.Food))
                    {
                        Think(p, rt);
                        return;
                    }
                    float bite = Math.Min(dt, Math.Max(0f, rt.Timer)) / Balance.EatSeconds;
                    p.hunger = Clamp01x100(p.hunger + Balance.MealHunger * bite);
                    p.growth += Balance.MealNutrition * NutritionFactor(p) * bite;
                    if ((rt.Timer -= dt) <= 0f) FinishEat(p, rt);
                    return;
                case PetAction.Bathe:
                    if ((rt.Timer -= dt) <= 0f) FinishBathe(p, rt);
                    return;
                case PetAction.Poop:
                    if ((rt.Timer -= dt) <= 0f) FinishPoop(p, rt);
                    return;
                case PetAction.Sleep:
                    // Ổ bị nhấc lên thì rơi ra ngủ tiếp dưới đất; ổ bị dời thì đi theo ổ
                    if (rt.InBed)
                    {
                        if (BedHeld) rt.InBed = false;
                        else p.x = BedSlotX(rt.BedSlot);
                    }
                    // Dậy khi hết giấc (năng lượng đã đầy), hoặc khi đói lả mà đã đỡ mệt
                    bool rested = (rt.Timer -= dt) <= 0f;
                    if (rested || (p.hunger < Balance.BegBelow && p.energy > pd.SleepBelow))
                    {
                        p.asleep = false;
                        if (rested && rt.InBed) p.happiness = Clamp01x100(p.happiness + Balance.BedHappiness);
                        rt.InBed = false;
                        Think(p, rt);
                    }
                    return;
            }

            // Đi vệ sinh là bắt buộc, chen ngang mọi việc khác
            if (p.needsPoop)
            {
                Begin(rt, PetAction.Poop, Balance.PoopSeconds);
                return;
            }

            // Bát / cối xay có thể bị dời chỗ: việc liên quan tới ăn luôn nhắm vị trí hiện tại.
            // Chỗ đang tới hết đồ ăn mà chỗ kia còn thì đổi sang chỗ kia.
            if (rt.Action == PetAction.GoEat || rt.Action == PetAction.Beg)
            {
                if (rt.Action == PetAction.GoEat && !FoodAvailable(rt.Food) && AnyFoodAvailable) rt.Food = NearestFood(p);
                if (rt.Arrived && !NearFood(p, rt.Food)) rt.Arrived = false;
                rt.TargetX = FoodX(rt.Food);
            }
            // Đi tìm bạn có giới hạn: hết giờ (bạn bỏ đi) thì thôi. Đồ chơi có giới hạn riêng (5 phút).
            bool chasing = rt.Action == PetAction.Socialize || (rt.Action == PetAction.Tease && !rt.Arrived);
            if (chasing && (rt.PlayBudget -= dt) <= 0f)
            {
                Begin(rt, PetAction.Idle, Lerp(1f, 3f, (float)rng.NextDouble()));
                return;
            }
            // Đồ chơi và bạn đều di chuyển: đuổi theo vị trí hiện tại
            if (rt.Action == PetAction.PlayToy && !rt.Arrived && TickToySearch(p, rt, dt))
            {
                if (rt.Action == PetAction.PlayToy && !rt.Arrived) PeriodicCheck(p, rt, dt); // đứng chờ đồ chơi: vẫn biết đói
                return;
            }
            if (rt.Action == PetAction.Socialize && !rt.Arrived)
            {
                var friend = FindPet(rt.PartnerId);
                if (!IsAvailableForPlay(friend)) { Begin(rt, PetAction.Idle, 1f); return; }
                rt.TargetX = friend.x;
                if (Math.Abs(p.x - friend.x) <= PlayDistance) { TryStartPlayTogether(p, rt, friend); return; }
            }
            if (rt.Action == PetAction.Tease && !rt.Arrived)
            {
                var target = FindPet(rt.PartnerId);
                if (!IsTeasable(target)) { Begin(rt, PetAction.Idle, 1f); return; }
                rt.TargetX = target.x;
                if (Math.Abs(p.x - target.x) <= PlayDistance) { DoTease(p, rt, target); return; }
            }

            if (!rt.Arrived)
            {
                float d = rt.TargetX - p.x;
                bool hurry = rt.Action == PetAction.Flee || rt.Action == PetAction.PlayToy;
                float step = Balance.WalkSpeed * pd.WalkSpeed * (hurry ? 1.4f : 1f) * dt;
                if (Math.Abs(d) <= step)
                {
                    p.x = rt.TargetX;
                    rt.Arrived = true;
                    OnArrived(p, rt);
                }
                else
                {
                    rt.Dir = Math.Sign(d);
                    p.x += rt.Dir * step;
                }
            }
            else if ((rt.Timer -= dt) <= 0f)
            {
                // Vừa đá bóng / vỗ chong chóng: nghỉ một nhịp rồi chơi tiếp nếu còn lượt
                if (rt.Action == PetAction.PlayToy && rt.KicksLeft > 0 && !IsStored(rt.ToyTarget)) rt.Arrived = false;
                else
                {
                    if (rt.Action == PetAction.PlayToy) rt.ResumeToy = false; // chơi xong lượt này
                    Think(p, rt);
                }
            }

            PeriodicCheck(p, rt, dt);
        }

        /// <summary>Định kỳ xem có nhu cầu gấp nào cần bỏ dở việc đi dạo / đứng chơi không.</summary>
        void PeriodicCheck(PetData p, PetRuntime rt, float dt)
        {
            if ((rt.ThinkTimer -= dt) <= 0f)
            {
                rt.ThinkTimer = 2f;
                bool idleish = rt.Action == PetAction.Wander || rt.Action == PetAction.Idle
                               || rt.Action == PetAction.Hide || rt.Action == PetAction.Emote;
                bool playing = rt.Action == PetAction.PlayToy || rt.Action == PetAction.Socialize
                               || (rt.Action == PetAction.Tease && !rt.Arrived);
                bool bowlRefilledWhileBegging = rt.Action == PetAction.Beg && rt.Arrived && AnyFoodAvailable;
                if (((idleish || playing) && HasUrgentNeed(p)) || bowlRefilledWhileBegging)
                    Think(p, rt);
                else if (idleish)
                    AvoidDisliked(p, rt); // con mình ghét lại gần: gầm gừ / bỏ đi (không bao giờ đánh nhau)
            }
        }

        bool HasUrgentNeed(PetData p)
        {
            var home = Data.home;
            return p.energy < Pd(p).SleepBelow
                   || (p.hunger < Balance.HungryBelow && AnyFoodAvailable)
                   || (p.hunger < Balance.BegBelow && !AnyFoodAvailable);
        }

        /// <summary>
        /// Utility AI: chấm điểm từng việc có thể làm, chọn việc điểm cao nhất. Nhu cầu (ăn, ngủ)
        /// luôn thắng khi gấp; lúc rảnh thì tính cách quyết định thú thích làm gì.
        /// </summary>
        void Think(PetData p, PetRuntime rt)
        {
            var home = Data.home;
            var pd = Pd(p);
            float R() => (float)rng.NextDouble();

            // 1) Nhu cầu gấp: luôn thắng, chọn cái gấp nhất (khớp với HasUrgentNeed)
            float sleepNeed = p.energy < pd.SleepBelow ? 1.2f : 0f;
            float eat = p.hunger < Balance.HungryBelow && AnyFoodAvailable ? 0.5f + (1f - p.hunger / 100f) : 0f;
            float beg = p.hunger < Balance.BegBelow && !AnyFoodAvailable ? 0.4f + (1f - p.hunger / 100f) * 0.6f : 0f;
            if (sleepNeed > 0f || eat > 0f || beg > 0f)
            {
                rt.ResumeToy = false; // nhu cầu gấp: bỏ lượt chơi dở
                if (sleepNeed >= eat && sleepNeed >= beg) SleepNow(p, rt);
                else if (eat >= beg)
                {
                    p.lane = 0;
                    rt.Food = NearestFood(p); // bát hay cối xay, chỗ nào gần mà còn đồ ăn
                    GoTo(rt, PetAction.GoEat, FoodX(rt.Food), p.x);
                }
                else
                {
                    p.lane = 0;
                    rt.Food = FoodSource.Bowl; // hết sạch đồ ăn: ra bát đòi
                    GoTo(rt, PetAction.Beg, home.bowlX, p.x);
                }
                return;
            }

            // Đang dở lượt chơi (vừa bị nhấc lên thả xuống, vừa tắm xong): tìm tiếp món đồ đó
            if (rt.ResumeToy && !IsStored(rt.ToyTarget))
            {
                StartToySearch(p, rt, rt.ToyTarget, fresh: false);
                return;
            }
            rt.ResumeToy = false;

            // 2) Lúc rảnh: tính cách quyết định điểm từng việc
            leisure.Clear();
            void Add(PetAction a, float score)
            {
                if (score <= 0f) return;
                if (a == rt.LastLeisure) score *= 1.15f; // quán tính: hay làm tiếp việc vừa làm
                leisure.Add((a, score));
            }
            Add(PetAction.Sleep, Sq(1f - p.energy / 100f) * 0.6f * pd.Sleep); // chợp mắt
            Add(PetAction.Wander, (0.35f + R() * 0.2f) * pd.Wander);
            Add(PetAction.Idle, (0.30f + R() * 0.2f) * pd.Idle);
            if (AnyToyOut && p.energy > 30f)
                Add(PetAction.PlayToy, (0.22f + R() * 0.2f) * pd.Toy * (p.happiness < 70f ? 1.2f : 1f));
            var friend = rt.SocialCooldown <= 0f ? PickFriend(p) : null;
            if (friend != null) Add(PetAction.Socialize, (0.28f + R() * 0.2f) * pd.Social);
            float tease = TeaseOf(p);
            var victim = rt.SocialCooldown <= 0f && tease > 0f ? PickTeaseTarget(p) : null;
            if (victim != null) Add(PetAction.Tease, (0.22f + R() * 0.2f) * tease);
            if (pd.Hide > 0f) Add(PetAction.Hide, (0.25f + R() * 0.25f) * pd.Hide);

            // Chọn ngẫu nhiên có trọng số trong các việc gần điểm cao nhất, để thú không máy móc
            float best = 0f;
            foreach (var c in leisure) best = Math.Max(best, c.score);
            float total = 0f;
            foreach (var c in leisure) if (c.score >= best * LeisureBand) total += c.score * c.score;
            float pick = R() * total;
            var choice = PetAction.Idle;
            foreach (var c in leisure)
            {
                if (c.score < best * LeisureBand) continue;
                choice = c.action;
                if ((pick -= c.score * c.score) <= 0f) break;
            }
            rt.LastLeisure = choice;

            switch (choice)
            {
                case PetAction.Sleep:
                    SleepNow(p, rt);
                    break;
                case PetAction.PlayToy:
                    StartToySearch(p, rt, PickToy(p), fresh: true);
                    break;
                case PetAction.Socialize:
                    rt.PartnerId = friend.id;
                    rt.PlayBudget = 40f;
                    p.lane = friend.lane;
                    GoTo(rt, PetAction.Socialize, friend.x, p.x);
                    WaitForCaller(friend, p);
                    break;
                case PetAction.Tease:
                    rt.PartnerId = victim.id;
                    rt.PlayBudget = 20f;
                    p.lane = victim.lane;
                    GoTo(rt, PetAction.Tease, victim.x, p.x);
                    break;
                case PetAction.Hide:
                {
                    // Nép vào mép phòng gần nhất, ở lớp phía sau
                    float left = Balance.EdgeMargin, right = Math.Max(left, RoomWidth - Balance.EdgeMargin);
                    p.lane = 1;
                    GoTo(rt, PetAction.Hide, p.x - left < right - p.x ? left : right, p.x);
                    break;
                }
                case PetAction.Wander:
                {
                    float maxX = Math.Max(Balance.EdgeMargin, RoomWidth - Balance.EdgeMargin);
                    if (R() < 0.4f) p.lane = 1 - p.lane; // thỉnh thoảng đổi sang lớp kia
                    GoTo(rt, PetAction.Wander, Lerp(Balance.EdgeMargin, maxX, R()), p.x);
                    break;
                }
                default:
                    IdleOrEmote(p, rt, pd);
                    break;
            }
        }

        void IdleOrEmote(PetData p, PetRuntime rt, PersonalityDef pd)
        {
            if (rng.NextDouble() < pd.EmoteChance) StartEmote(p, rt, pd);
            else Begin(rt, PetAction.Idle, Lerp(1.5f, 5f, (float)rng.NextDouble()));
        }

        const float LeisureBand = 0.55f; // việc nào đạt từ 55% điểm cao nhất thì có cơ hội được chọn
        readonly List<(PetAction action, float score)> leisure = new List<(PetAction, float)>();

        /// <summary>
        /// Ngủ một giấc 8–15 phút (trong ổ ngắn hơn); năng lượng hồi đều để vừa đầy lúc thức dậy.
        /// </summary>
        void GoToSleep(PetData p, PetRuntime rt, bool inBed = false)
        {
            p.asleep = true;
            float seconds = Lerp(Balance.SleepMinSeconds, Balance.SleepMaxSeconds, (float)rng.NextDouble()) * Sp(p).SleepMul;
            if (inBed) seconds *= Balance.BedSleepFactor;
            Begin(rt, PetAction.Sleep, seconds);
            rt.InBed = inBed;
            rt.SleepRate = Math.Max(0f, 100f - p.energy) / seconds;
        }

        /// <summary>Ngáp, gãi, nhìn quanh…: chọn theo bảng của tính cách; buồn ngủ thì hay ngáp hơn.</summary>
        void StartEmote(PetData p, PetRuntime rt, PersonalityDef pd)
        {
            var kinds = pd.Emotes;
            float total = 0f;
            foreach (var (_, w) in kinds) total += w;
            float yawnBoost = p.energy < 50f ? 1f : 0f;
            total += yawnBoost;
            float pick = (float)rng.NextDouble() * total;
            var kind = EmoteKind.Yawn;
            if (pick >= yawnBoost)
            {
                pick -= yawnBoost;
                foreach (var (k, w) in kinds)
                {
                    kind = k;
                    if ((pick -= w) <= 0f) break;
                }
            }
            rt.Emote = kind;
            Begin(rt, PetAction.Emote, EmoteSeconds(kind));
        }

        public static float EmoteSeconds(EmoteKind k) => k switch
        {
            EmoteKind.Yawn => 2.2f,
            EmoteKind.Scratch => 1.8f,
            EmoteKind.LookAround => 2.4f,
            EmoteKind.Bounce => 1.6f,
            _ => 1.2f // Stomp
        };

        static float Max(params float[] v)
        {
            float m = v[0];
            for (int i = 1; i < v.Length; i++) if (v[i] > m) m = v[i];
            return m;
        }

        void OnArrived(PetData p, PetRuntime rt)
        {
            switch (rt.Action)
            {
                case PetAction.GoEat:
                case PetAction.Beg:
                    if (p.hunger < Balance.HungryBelow && StartEat(p, rt)) { }
                    else if (p.hunger < Balance.HungryBelow && AnyFoodAvailable)
                    {
                        rt.Food = NearestFood(p); // chỗ này vừa hết: sang chỗ còn đồ ăn
                        GoTo(rt, PetAction.GoEat, FoodX(rt.Food), p.x);
                    }
                    else if (p.hunger < Balance.BegBelow)
                        Begin(rt, PetAction.Beg, 6f); // đứng cạnh bát trống đòi ăn
                    else
                        Begin(rt, PetAction.Idle, 1f);
                    break;
                case PetAction.PlayToy:
                    rt.Arrived = false; // tới chỗ đồ chơi: tick sau TickToySearch quyết định đá / vỗ / chờ
                    break;
                case PetAction.GoSleep:
                    if (!BedHeld && Math.Abs(p.x - BedSlotX(rt.BedSlot)) <= 1.5f) GoToSleep(p, rt, inBed: true);
                    else GoToSleep(p, rt); // ổ bị nhấc đi giữa đường: ngủ luôn tại chỗ
                    break;
                case PetAction.Socialize:
                    var friend = FindPet(rt.PartnerId);
                    if (IsAvailableForPlay(friend)) TryStartPlayTogether(p, rt, friend);
                    else Begin(rt, PetAction.Idle, 1f);
                    break;
                case PetAction.Hide:
                    Begin(rt, PetAction.Hide, Lerp(8f, 16f, (float)rng.NextDouble())); // ngồi nép một lúc
                    break;
                case PetAction.Tease:
                    var target = FindPet(rt.PartnerId);
                    if (IsTeasable(target)) DoTease(p, rt, target);
                    else Begin(rt, PetAction.Idle, 1f);
                    break;
                default:
                    IdleOrEmote(p, rt, Pd(p)); // đi tới nơi: đứng nghỉ, thỉnh thoảng ngáp / dậm chân…
                    break;
            }
        }

        /// <summary>Lấy một phần khỏi bát / máng cối xay và bắt đầu ăn (5 phút). False nếu không ăn được.</summary>
        bool StartEat(PetData p, PetRuntime rt)
        {
            if (!FoodAvailable(rt.Food) || !NearFood(p, rt.Food)) return false;
            if (rt.Food == FoodSource.Mill) Data.home.millFood--;
            else Data.home.bowlFood--;
            Begin(rt, PetAction.Eat, Balance.EatSeconds);
            return true;
        }

        static float NutritionFactor(PetData p) => 0.6f + 0.2f * p.hygiene / 100f + 0.2f * p.happiness / 100f;

        void FinishEat(PetData p, PetRuntime rt)
        {
            p.happiness = Clamp01x100(p.happiness + Balance.MealHappiness);
            if (!p.digesting && !p.needsPoop)
            {
                p.digesting = true;
                p.digestSeconds = Lerp(Balance.DigestMinSeconds, Balance.DigestMaxSeconds, (float)rng.NextDouble());
            }
            p.AddCounter("meals");
            Events.Add(new SimEvent(SimEventType.Ate, p));
            CheckEvolve(p);

            if (p.hunger < Balance.HungryBelow && StartEat(p, rt)) return; // còn đói thì ăn tiếp
            Think(p, rt);
        }

        void FinishBathe(PetData p, PetRuntime rt)
        {
            p.hygiene = 100f;
            p.AddCounter("baths");
            QuestProgress("bath");
            Events.Add(new SimEvent(SimEventType.Bathed, p));
            if (LikesBath(p))
                p.happiness = Clamp01x100(p.happiness + Balance.BatheHappiness);
            else
            {
                // Sạch thì vẫn sạch, nhưng hờn dỗi một chút
                p.happiness = Clamp01x100(p.happiness - DislikedBathHappiness);
                Events.Add(new SimEvent(SimEventType.Sulked, p));
            }
            Think(p, rt);
        }

        void FinishPoop(PetData p, PetRuntime rt)
        {
            var home = Data.home;
            home.poops.Add(new PoopData { id = home.nextPoopId++, x = p.x });
            p.needsPoop = false;
            Events.Add(new SimEvent(SimEventType.Pooped, p));
            Think(p, rt);
        }

        void CheckEvolve(PetData p)
        {
            var species = SpeciesCatalog.Get(p.speciesId);
            if (p.stage == Stage.Baby && p.growth >= species.TeenGrowth) SetStage(p, Stage.Teen, SimEventType.Evolved);
            else if (p.stage == Stage.Teen && p.growth >= species.AdultGrowth) SetStage(p, Stage.Adult, SimEventType.Evolved);
            else if (p.stage == Stage.Adult && AlphaReady(p)) SetStage(p, Stage.Alpha, SimEventType.Evolved);
        }

        void Hatch(PetData p, PetRuntime rt)
        {
            relationsDirty = true;
            if (string.IsNullOrEmpty(p.name) || p.name == Names.EggName)
            {
                var taken = new List<string>();
                foreach (var other in Data.pets) if (other != p) taken.Add(other.name);
                p.name = Names.PickUnique(rng, taken);
            }
            p.hunger = 60f; // vừa nở thì hơi đói, để người chơi thấy ngay vòng cho ăn
            SetStage(p, Stage.Baby, SimEventType.Hatched);
            RecordHatch(p);
            Think(p, rt);
        }

        void SetStage(PetData p, Stage stage, SimEventType evt)
        {
            p.stage = stage;
            p.stageSeconds = 0;
            var stats = SpeciesCatalog.Get(p.speciesId).StageStats[(int)stage];
            p.strength = Math.Max(p.strength, stats.Strength);
            p.defense = Math.Max(p.defense, stats.Defense);
            p.speed = Math.Max(p.speed, stats.Speed);
            Events.Add(new SimEvent(evt, p));
            Unlock(p, stage);
        }

        void Die(PetData p, PetRuntime rt)
        {
            p.dead = true;
            p.asleep = false;
            rt.Action = PetAction.Dead;
            RecordDeath(p);
            Events.Add(new SimEvent(SimEventType.Died, p));
        }

        // ------------------------------------------------------------------ lệnh từ người chơi

        /// <summary>Đổ đầy bát. Trả về false nếu bát đã đầy.</summary>
        public bool RefillBowl()
        {
            var home = Data.home;
            if (home.bowlFood >= home.bowlCapacity) return false;
            home.bowlFood = home.bowlCapacity;
            Events.Add(new SimEvent(SimEventType.BowlRefilled, null));
            return true;
        }

        public bool CleanPoop(int poopId)
        {
            var poops = Data.home.poops;
            int i = poops.FindIndex(q => q.id == poopId);
            if (i < 0) return false;
            poops.RemoveAt(i);
            Events.Add(new SimEvent(SimEventType.PoopCleaned, null));
            QuestProgress("clean");
            return true;
        }

        /// <summary>Xoa đầu. Có hồi chiêu để không spam được Happiness.</summary>
        public bool Pet(PetData p)
        {
            if (p.dead || p.stage == Stage.Egg || p.petCooldown > 0f) return false;
            var pd = Pd(p);
            p.petCooldown = Balance.PetCooldownSeconds;
            // Thân thiện, nhút nhát thích được xoa hơn con thường (hệ số theo tính cách)
            p.happiness = Clamp01x100(p.happiness + Balance.PetHappiness * pd.PetHappinessMul * Sp(p).PetHappinessMul);
            p.AddCounter("petted");
            Events.Add(new SimEvent(SimEventType.Petted, p));
            QuestProgress("pet");
            return true;
        }

        public void PickUp(PetData p)
        {
            if (p.dead) return;
            var rt = Runtime(p);
            if (p.asleep)
            {
                p.asleep = false;
                p.happiness = Clamp01x100(p.happiness + Balance.PickUpWhileAsleepHappiness);
            }
            rt.Action = PetAction.Held;
            rt.Arrived = true;
            rt.InBed = false;
            if (p.stage == Stage.Egg) return;

            // Hung dữ ghét bị nhấc, nghịch ngợm thì khoái
            float delta = Pd(p).PickUpHappiness;
            p.happiness = Clamp01x100(p.happiness + delta);
            if (delta <= -5f) Events.Add(new SimEvent(SimEventType.Angry, p));
            else if (delta >= 3f) Events.Add(new SimEvent(SimEventType.Delighted, p));
        }

        /// <summary>Thả thú xuống vị trí x (pixel art). Thả vào bồn thì tắm.</summary>
        public void Drop(PetData p, float x)
        {
            if (p.dead) return;
            var rt = Runtime(p);
            p.x = Clamp(x, Balance.EdgeMargin, Math.Max(Balance.EdgeMargin, RoomWidth - Balance.EdgeMargin));
            p.lane = 0; // thả xuống thì đáp ở lớp trước
            if (p.stage == Stage.Egg)
                Begin(rt, PetAction.Idle, 0f);
            else if (IsInBath(p.x))
                Begin(rt, PetAction.Bathe, Balance.BatheSeconds); // tắm xong, Think sẽ cho tìm đồ chơi tiếp
            else if (rt.ResumeToy && !IsStored(rt.ToyTarget))
                StartToySearch(p, rt, rt.ToyTarget, fresh: false); // vẫn nhớ món đồ đang tìm
            else
                Begin(rt, PetAction.Idle, Lerp(0.8f, 2f, (float)rng.NextDouble()));
        }

        /// <summary>Đổ thêm đồ ăn vào bát hoặc máng cối xay (từ túi). False nếu đã đầy.</summary>
        public bool AddFood(int portions = 1, FoodSource target = FoodSource.Bowl)
        {
            var home = Data.home;
            int food = target == FoodSource.Mill ? home.millFood : home.bowlFood;
            if (portions <= 0 || food >= home.bowlCapacity) return false;
            int added = Math.Min(home.bowlCapacity, food + portions) - food;
            if (target == FoodSource.Mill) home.millFood += added;
            else home.bowlFood += added;
            QuestProgress("food", added);
            Events.Add(new SimEvent(SimEventType.FoodAdded, null));
            return true;
        }

        /// <summary>Người chơi nhấc / thả bát hoặc bồn. Đang cầm thì thú không dùng được.</summary>
        public void HoldItem(HomeItem item, bool held)
        {
            if (item == HomeItem.Bowl) BowlHeld = held;
            else if (item == HomeItem.Bath) BathHeld = held;
            else if (item == HomeItem.Ball)
            {
                BallHeld = held;
                if (held) BallVx = 0f;
                heldBallX = -1f;
            }
            else if (item == HomeItem.Pinwheel)
            {
                PinwheelHeld = held;
                heldPinwheelX = -1f;
            }
            else if (item == HomeItem.Bed) BedHeld = held;
            else if (item == HomeItem.Mill)
            {
                MillHeld = held;
                heldMillX = -1f;
            }
        }

        /// <summary>Đặt bát / bồn xuống vị trí x (pixel art), giữ trong phòng.</summary>
        public void PlaceItem(HomeItem item, float x)
        {
            if (item == HomeItem.Ball)
            {
                ThrowBall(x, 0f);
                return;
            }
            float half = item == HomeItem.Bowl ? BowlHalfWidth : item == HomeItem.Bath ? BathHalfWidth
                       : item == HomeItem.Basket ? BasketHalfWidth : item == HomeItem.Pinwheel ? PinwheelHalfWidth
                       : item == HomeItem.Bed ? BedHalfWidth : item == HomeItem.Mill ? MillHalfWidth
                       : item == HomeItem.Sign ? SignHalfWidth : SackHalfWidth;
            x = Clamp(x, half, Math.Max(half, RoomWidth - half));
            if (item == HomeItem.Bowl) Data.home.bowlX = x;
            else if (item == HomeItem.Bath) Data.home.bathX = x;
            else if (item == HomeItem.Basket) Data.home.basketX = x;
            else if (item == HomeItem.Pinwheel) Data.home.pinwheelX = x;
            else if (item == HomeItem.Bed) Data.home.bedX = x;
            else if (item == HomeItem.Mill) Data.home.millX = x;
            else if (item == HomeItem.Sign) Data.home.signX = x;
            else Data.home.sackX = x;
            HoldItem(item, false);
        }

        public bool CanAddEgg => Data.pets.Count < MaxPets;

        /// <summary>Tấm bảng thu nhỏ dải: chỉ là nút bấm, thú không đụng tới.</summary>
        public const float SignHalfWidth = 7f;

        /// <summary>
        /// Có con cần người chơi để ý ngay không: đói lả, sức khỏe dưới 10, hoặc đã mất (còn mộ).
        /// Tấm bảng nhỏ hiện dấu "!" khi dải đang thu nhỏ.
        /// </summary>
        public bool AnyPetNeedsHelp()
        {
            foreach (var p in Data.pets)
            {
                if (p.stage == Stage.Egg) continue;
                if (p.dead || p.health < 10f || p.hunger < 10f) return true;
            }
            return false;
        }

        /// <summary>Lấy một quả trứng (từ quầy trứng) đặt ở vị trí x. Null nếu đã hết ô nhà.</summary>
        public PetData AddEgg(float x, string speciesId = "slime")
        {
            if (!CanAddEgg) return null;
            var egg = NewEgg(rng, Clamp(x, Balance.EdgeMargin, Math.Max(Balance.EdgeMargin, RoomWidth - Balance.EdgeMargin)), speciesId);
            Data.pets.Add(egg);
            Events.Add(new SimEvent(SimEventType.NewEgg, egg));
            return egg;
        }

        /// <summary>Đổi tên. False nếu tên không hợp lệ hoặc là trứng chưa nở.</summary>
        public bool Rename(PetData p, string newName)
        {
            if (p.stage == Stage.Egg) return false;
            string clean = Names.Sanitize(newName);
            if (clean == null) return false;
            p.name = clean;
            var rec = FindRecord(p.id);
            if (rec != null) rec.name = clean;
            Events.Add(new SimEvent(SimEventType.Renamed, p));
            return true;
        }

        /// <summary>Bấm vào mộ: thay thú đã mất bằng một quả trứng mới.</summary>
        public PetData ReplaceDead(PetData dead)
        {
            int i = Data.pets.IndexOf(dead);
            if (i < 0 || !dead.dead) return null;
            var egg = NewEgg(rng, dead.x, dead.speciesId); // trứng mới cùng loài
            Data.pets[i] = egg;
            runtimes.Remove(dead.id);
            RemoveRelationsTo(dead.id);
            Events.Add(new SimEvent(SimEventType.NewEgg, egg));
            return egg;
        }

        // ------------------------------------------------------------------ lệnh debug (chỉ gọi từ bản test)

        /// <summary>Xoá hết thú và phân, đổ đầy bát, bắt đầu lại từ một quả trứng. Giữ chỗ đặt đồ đạc.</summary>
        public PetData DebugResetToEgg()
        {
            Data.pets.Clear();
            runtimes.Clear();
            relationsDirty = true;
            BallVx = 0f;
            Data.home.poops.Clear();
            Data.home.bowlFood = Data.home.bowlCapacity;
            var egg = NewEgg(rng, Math.Max(Balance.EdgeMargin, Math.Min(90f, RoomWidth - Balance.EdgeMargin)));
            Data.pets.Add(egg);
            Events.Add(new SimEvent(SimEventType.NewEgg, egg));
            return egg;
        }

        /// <summary>Hạ Hunger của mọi con đã nở xuống mức đòi ăn.</summary>
        public void DebugMakeHungry(float hunger = 35f)
        {
            foreach (var p in Data.pets)
            {
                if (p.dead || p.stage == Stage.Egg) continue;
                p.hunger = Math.Min(p.hunger, hunger);
                var rt = Runtime(p);
                if (rt.Action == PetAction.Wander || rt.Action == PetAction.Idle) Think(p, rt);
            }
        }

        // ------------------------------------------------------------------ tiện ích

        static void Begin(PetRuntime rt, PetAction action, float seconds)
        {
            rt.Action = action;
            rt.Timer = seconds;
            rt.Arrived = true;
        }

        static void GoTo(PetRuntime rt, PetAction action, float targetX, float fromX)
        {
            rt.Action = action;
            rt.TargetX = targetX;
            rt.Arrived = false;
            rt.Timer = 0f;
            if (Math.Abs(targetX - fromX) > 0.01f) rt.Dir = Math.Sign(targetX - fromX);
        }

        static int HealthBandOf(float health) =>
            health < Balance.HealthCritical ? 2 : health < Balance.HealthWarn ? 1 : 0;

        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
        static float Clamp01x100(float v) => Clamp(v, 0f, 100f);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float Sq(float v) => v * v;
    }
}
