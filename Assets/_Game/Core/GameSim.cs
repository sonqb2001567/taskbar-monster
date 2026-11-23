using System;
using System.Collections.Generic;

namespace TaskbarMonster.Core
{
    public enum HomeItem { Bowl, Bath }

    public enum PetAction { Idle, Wander, GoEat, Eat, Beg, Poop, Sleep, Held, Bathe, Dead }

    public enum SimEventType
    {
        Hatched, Evolved, Ate, Pooped, PoopCleaned, Bathed, Petted,
        BowlRefilled, HealthLow, HealthCritical, Died, NewEgg
    }

    public readonly struct SimEvent
    {
        public readonly SimEventType Type;
        public readonly PetData Pet; // null với sự kiện của căn nhà
        public SimEvent(SimEventType type, PetData pet)
        {
            Type = type;
            Pet = pet;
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
    }

    /// <summary>
    /// Toàn bộ luật chơi của căn nhà: nhu cầu, ăn uống, vệ sinh, tiến hoá, AI.
    /// C# thuần, không phụ thuộc Unity: test được bằng EditMode test, và sau này
    /// chạy lại được trên server công viên.
    ///
    /// Cách dùng: view gọi Tick(dt) mỗi frame, gọi các lệnh (RefillBowl, Pet, PickUp…)
    /// khi người chơi thao tác, rồi đọc + xoá danh sách Events để chạy hiệu ứng.
    /// </summary>
    public sealed class GameSim
    {
        // Kích thước đồ đạc, pixel art. Vị trí nằm trong SaveData.home vì người chơi kéo thả được.
        public const float BowlHalfWidth = 6f;
        public const float BathHalfWidth = 10f;
        const float ReachDistance = 1.5f; // đứng cách bát bao xa thì ăn được

        /// <summary>Người chơi đang cầm bát / bồn trên tay (không lưu).</summary>
        public bool BowlHeld { get; private set; }
        public bool BathHeld { get; private set; }

        /// <summary>Bát có đồ và đang nằm dưới đất.</summary>
        public bool BowlAvailable => Data.home.bowlFood > 0 && !BowlHeld;

        public static readonly string[] Personalities = { "shy", "playful", "friendly", "aggressive", "lazy" };

        public SaveData Data { get; }
        public float RoomWidth { get; set; } = 400f; // view cập nhật theo độ rộng dải
        public readonly List<SimEvent> Events = new List<SimEvent>();

        readonly Random rng;
        readonly Dictionary<string, PetRuntime> runtimes = new Dictionary<string, PetRuntime>();

        public GameSim(SaveData data, int seed)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            rng = new Random(seed);
        }

        // ------------------------------------------------------------------ tạo mới

        public static SaveData NewGame(Random rng)
        {
            var data = new SaveData();
            data.home.bowlFood = Balance.BowlCapacity;
            data.pets.Add(NewEgg(rng, 90f));
            return data;
        }

        public static PetData NewEgg(Random rng, float x)
        {
            var species = SpeciesCatalog.Slime;
            return new PetData
            {
                id = Guid.NewGuid().ToString("N"),
                speciesId = species.Id,
                name = species.DisplayName,
                stage = Stage.Egg,
                gender = rng.Next(2) == 0 ? Gender.Male : Gender.Female,
                personality = Personalities[rng.Next(Personalities.Length)],
                x = x
            };
        }

        public bool IsInBath(float x) => !BathHeld && Math.Abs(x - Data.home.bathX) <= BathHalfWidth;

        bool NearBowl(PetData p) => Math.Abs(p.x - Data.home.bowlX) <= ReachDistance;

        public PetRuntime Runtime(PetData p)
        {
            if (runtimes.TryGetValue(p.id, out var rt)) return rt;
            rt = new PetRuntime { HealthBand = HealthBandOf(p.health) };
            if (p.dead) rt.Action = PetAction.Dead;
            else if (p.asleep) rt.Action = PetAction.Sleep;
            runtimes[p.id] = rt;
            return rt;
        }

        // ------------------------------------------------------------------ vòng mô phỏng

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            Data.playSeconds += dt;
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
            TickBehaviour(p, rt, dt);
        }

        void TickNeeds(PetData p, PetRuntime rt, float dt)
        {
            float h = dt / 3600f;
            var home = Data.home;

            p.energy += (p.asleep ? Balance.EnergyAsleepPerHour : -Balance.EnergyAwakePerHour) * h;
            p.hunger -= Balance.HungerPerHour * h;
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
            // Các hành động có thời lượng, không bị chen ngang
            switch (rt.Action)
            {
                case PetAction.Held:
                    return;
                case PetAction.Eat:
                    if (!BowlAvailable || !NearBowl(p)) Think(p, rt); // bát bị nhấc đi giữa bữa
                    else if ((rt.Timer -= dt) <= 0f) FinishEat(p, rt);
                    return;
                case PetAction.Bathe:
                    if ((rt.Timer -= dt) <= 0f) FinishBathe(p, rt);
                    return;
                case PetAction.Poop:
                    if ((rt.Timer -= dt) <= 0f) FinishPoop(p, rt);
                    return;
                case PetAction.Sleep:
                    // Dậy khi đủ năng lượng, hoặc khi đói lả mà đã đỡ mệt
                    if (p.energy >= Balance.WakeAtEnergy
                        || (p.hunger < Balance.BegBelow && p.energy > Balance.SleepBelowEnergy))
                    {
                        p.asleep = false;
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

            // Bát có thể bị người chơi dời chỗ: việc liên quan tới bát luôn nhắm vị trí hiện tại
            if (rt.Action == PetAction.GoEat || rt.Action == PetAction.Beg)
            {
                if (rt.Arrived && !NearBowl(p)) rt.Arrived = false;
                rt.TargetX = Data.home.bowlX;
            }

            if (!rt.Arrived)
            {
                float d = rt.TargetX - p.x;
                float step = Balance.WalkSpeed * dt;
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
                Think(p, rt);
            }

            // Định kỳ xem có nhu cầu gấp nào cần bỏ dở việc đi dạo / đứng chơi không
            if ((rt.ThinkTimer -= dt) <= 0f)
            {
                rt.ThinkTimer = 2f;
                bool idleish = rt.Action == PetAction.Wander || rt.Action == PetAction.Idle;
                bool bowlRefilledWhileBegging = rt.Action == PetAction.Beg && rt.Arrived && BowlAvailable;
                if ((idleish && HasUrgentNeed(p)) || bowlRefilledWhileBegging)
                    Think(p, rt);
            }
        }

        bool HasUrgentNeed(PetData p)
        {
            var home = Data.home;
            return p.energy < Balance.SleepBelowEnergy
                   || (p.hunger < Balance.HungryBelow && BowlAvailable)
                   || (p.hunger < Balance.BegBelow && !BowlAvailable);
        }

        /// <summary>Utility AI: chấm điểm từng việc có thể làm, chọn việc điểm cao nhất.</summary>
        void Think(PetData p, PetRuntime rt)
        {
            var home = Data.home;
            float sleep = p.energy < Balance.SleepBelowEnergy ? 1.2f : Sq(1f - p.energy / 100f) * 0.6f;
            float eat = p.hunger < Balance.HungryBelow && BowlAvailable ? 0.5f + (1f - p.hunger / 100f) : 0f;
            float beg = p.hunger < Balance.BegBelow && !BowlAvailable ? 0.4f + (1f - p.hunger / 100f) * 0.6f : 0f;
            float wander = 0.35f + (float)rng.NextDouble() * 0.2f;
            float idle = 0.30f + (float)rng.NextDouble() * 0.2f;

            float best = Math.Max(Math.Max(sleep, eat), Math.Max(Math.Max(beg, wander), idle));
            if (best == eat)
                GoTo(rt, PetAction.GoEat, home.bowlX, p.x);
            else if (best == sleep)
            {
                p.asleep = true;
                Begin(rt, PetAction.Sleep, 0f);
            }
            else if (best == beg)
                GoTo(rt, PetAction.Beg, home.bowlX, p.x);
            else if (best == wander)
            {
                float maxX = Math.Max(Balance.EdgeMargin, RoomWidth - Balance.EdgeMargin);
                GoTo(rt, PetAction.Wander, Lerp(Balance.EdgeMargin, maxX, (float)rng.NextDouble()), p.x);
            }
            else
                Begin(rt, PetAction.Idle, Lerp(1.5f, 5f, (float)rng.NextDouble()));
        }

        void OnArrived(PetData p, PetRuntime rt)
        {
            switch (rt.Action)
            {
                case PetAction.GoEat:
                case PetAction.Beg:
                    if (BowlAvailable && p.hunger < Balance.HungryBelow)
                        Begin(rt, PetAction.Eat, Balance.EatSeconds);
                    else if (p.hunger < Balance.BegBelow)
                        Begin(rt, PetAction.Beg, 6f); // đứng cạnh bát trống đòi ăn
                    else
                        Begin(rt, PetAction.Idle, 1f);
                    break;
                default:
                    Begin(rt, PetAction.Idle, Lerp(1.5f, 5f, (float)rng.NextDouble()));
                    break;
            }
        }

        void FinishEat(PetData p, PetRuntime rt)
        {
            var home = Data.home;
            if (BowlAvailable && NearBowl(p))
            {
                home.bowlFood--;
                p.hunger = Clamp01x100(p.hunger + Balance.MealHunger);
                p.growth += Balance.MealNutrition * (0.6f + 0.2f * p.hygiene / 100f + 0.2f * p.happiness / 100f);
                p.happiness = Clamp01x100(p.happiness + Balance.MealHappiness);
                if (!p.digesting && !p.needsPoop)
                {
                    p.digesting = true;
                    p.digestSeconds = Lerp(Balance.DigestMinSeconds, Balance.DigestMaxSeconds, (float)rng.NextDouble());
                }
                p.AddCounter("meals");
                Events.Add(new SimEvent(SimEventType.Ate, p));
                CheckEvolve(p);
            }

            if (BowlAvailable && NearBowl(p) && p.hunger < Balance.HungryBelow)
                Begin(rt, PetAction.Eat, Balance.EatSeconds); // còn đói thì ăn tiếp
            else
                Think(p, rt);
        }

        void FinishBathe(PetData p, PetRuntime rt)
        {
            p.hygiene = 100f;
            p.happiness = Clamp01x100(p.happiness + Balance.BatheHappiness);
            p.AddCounter("baths");
            Events.Add(new SimEvent(SimEventType.Bathed, p));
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
            // Adult -> Alpha: điều kiện đặc thù từng loài, làm ở M3
        }

        void Hatch(PetData p, PetRuntime rt)
        {
            p.hunger = 60f; // vừa nở thì hơi đói, để người chơi thấy ngay vòng cho ăn
            SetStage(p, Stage.Baby, SimEventType.Hatched);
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
        }

        void Die(PetData p, PetRuntime rt)
        {
            p.dead = true;
            p.asleep = false;
            rt.Action = PetAction.Dead;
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
            return true;
        }

        /// <summary>Xoa đầu. Có hồi chiêu để không spam được Happiness.</summary>
        public bool Pet(PetData p)
        {
            if (p.dead || p.stage == Stage.Egg || p.petCooldown > 0f) return false;
            p.happiness = Clamp01x100(p.happiness + Balance.PetHappiness);
            p.petCooldown = Balance.PetCooldownSeconds;
            p.AddCounter("petted");
            Events.Add(new SimEvent(SimEventType.Petted, p));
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
        }

        /// <summary>Thả thú xuống vị trí x (pixel art). Thả vào bồn thì tắm.</summary>
        public void Drop(PetData p, float x)
        {
            if (p.dead) return;
            var rt = Runtime(p);
            p.x = Clamp(x, Balance.EdgeMargin, Math.Max(Balance.EdgeMargin, RoomWidth - Balance.EdgeMargin));
            if (p.stage == Stage.Egg)
                Begin(rt, PetAction.Idle, 0f);
            else if (IsInBath(p.x))
                Begin(rt, PetAction.Bathe, Balance.BatheSeconds);
            else
                Begin(rt, PetAction.Idle, Lerp(0.8f, 2f, (float)rng.NextDouble()));
        }

        /// <summary>Người chơi nhấc / thả bát hoặc bồn. Đang cầm thì thú không dùng được.</summary>
        public void HoldItem(HomeItem item, bool held)
        {
            if (item == HomeItem.Bowl) BowlHeld = held;
            else BathHeld = held;
        }

        /// <summary>Đặt bát / bồn xuống vị trí x (pixel art), giữ trong phòng.</summary>
        public void PlaceItem(HomeItem item, float x)
        {
            float half = item == HomeItem.Bowl ? BowlHalfWidth : BathHalfWidth;
            x = Clamp(x, half, Math.Max(half, RoomWidth - half));
            if (item == HomeItem.Bowl) Data.home.bowlX = x;
            else Data.home.bathX = x;
            HoldItem(item, false);
        }

        /// <summary>Bấm vào mộ: thay thú đã mất bằng một quả trứng mới.</summary>
        public PetData ReplaceDead(PetData dead)
        {
            int i = Data.pets.IndexOf(dead);
            if (i < 0 || !dead.dead) return null;
            var egg = NewEgg(rng, dead.x);
            Data.pets[i] = egg;
            runtimes.Remove(dead.id);
            Events.Add(new SimEvent(SimEventType.NewEgg, egg));
            return egg;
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
