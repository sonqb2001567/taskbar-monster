using System;
using System.Collections.Generic;

namespace TaskbarMonster.Core
{
    public enum HomeItem { Bowl, Bath, Sack, Ball }

    public enum PetAction
    {
        Idle, Wander, GoEat, Eat, Beg, Poop, Sleep, Held, Bathe, Dead,
        Hide, PlayToy, Socialize, PlayTogether, Growl, Flee,
        Emote, WaitTurn, Tease
    }

    /// <summary>Biểu cảm lúc rảnh (PetAction.Emote), mỗi tính cách hay làm vài kiểu.</summary>
    public enum EmoteKind { Yawn, Scratch, LookAround, Bounce, Stomp }

    public enum SimEventType
    {
        Hatched, Evolved, Ate, Pooped, PoopCleaned, Bathed, Petted,
        FoodAdded, BowlRefilled, HealthLow, HealthCritical, Died, NewEgg, Renamed,
        Startled, Angry, Delighted, PlayedTogether, Growled, BallKicked,
        Shoved, Teased, Sulked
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
        public string PartnerId;     // bạn đang chơi cùng / con đang gầm gừ
        public int KicksLeft;        // số lần đá bóng còn lại trong lượt chơi
        public float SocialCooldown; // nghỉ một lúc sau khi chơi / tránh nhau
        public float PlayBudget;     // thời gian tối đa cho một lượt đuổi bóng / đi tìm bạn
        public float GrowlCooldown;  // gầm gừ xong phải chờ một lúc mới gầm gừ lại
        public EmoteKind Emote;      // kiểu biểu cảm khi Action == Emote
        public float MealLeft;       // bữa ăn dở (giây) khi bị con hung dữ đẩy khỏi bát
        public float ShoveImmune;    // vừa bị đẩy: một lúc sau không bị đẩy nữa (chờ tối đa một bữa)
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
        const float ReachDistance = 1.5f; // đứng cách bát bao xa thì ăn được
        const float DislikedBathHappiness = 5f;
        const float MaxWaitTurnSeconds = 300f;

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
                name = Names.EggName,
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
            if (relationsDirty) EnsureRelations();
            TickBall(dt);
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
            TickBehaviour(p, rt, dt);
        }

        void TickNeeds(PetData p, PetRuntime rt, float dt)
        {
            float h = dt / 3600f;
            var home = Data.home;

            p.energy += (p.asleep ? Balance.EnergyAsleepPerHour : -Balance.EnergyAwakePerHour * Pd(p).EnergyDrain) * h;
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
            var pd = Pd(p);
            if (rt.SocialCooldown > 0f) rt.SocialCooldown -= dt;
            if (rt.GrowlCooldown > 0f) rt.GrowlCooldown -= dt;
            if (rt.ShoveImmune > 0f) rt.ShoveImmune -= dt;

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
                case PetAction.Eat:
                    // Phần ăn đã lấy khỏi bát lúc bắt đầu; bát bị nhấc / dời giữa bữa thì ngừng,
                    // phần đã ăn được vẫn tính.
                    if (BowlHeld || !NearBowl(p))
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
                    // Dậy khi đủ năng lượng, hoặc khi đói lả mà đã đỡ mệt
                    if (p.energy >= Balance.WakeAtEnergy
                        || (p.hunger < Balance.BegBelow && p.energy > pd.SleepBelow))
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
            // Đứng cạnh bát chờ con hung dữ ăn xong, rồi quay lại ăn nốt phần dở
            if (rt.Action == PetAction.WaitTurn)
            {
                if (BowlHeld || !BowlBullyFor(p)) { GoTo(rt, PetAction.GoEat, Data.home.bowlX, p.x); return; }
                // Chờ quá lâu thì đi chỗ khác; phần ăn dở vẫn giữ, lần sau tới bát sẽ ăn nốt
                if ((rt.Timer += dt) > MaxWaitTurnSeconds) { Think(p, rt); return; }
                if (rt.Arrived) return; // đứng chờ; chưa tới chỗ đứng thì đi tiếp bên dưới
            }

            // Chơi có giới hạn: hết giờ (bóng bị đá đi mãi, bạn bỏ đi) thì thôi
            bool chasing = rt.Action == PetAction.PlayToy || rt.Action == PetAction.Socialize
                           || (rt.Action == PetAction.Tease && !rt.Arrived);
            if (chasing && (rt.PlayBudget -= dt) <= 0f)
            {
                Begin(rt, PetAction.Idle, Lerp(1f, 3f, (float)rng.NextDouble()));
                return;
            }
            // Bóng và bạn đều di chuyển: đuổi theo vị trí hiện tại
            if (rt.Action == PetAction.PlayToy && !rt.Arrived)
            {
                if (BallHeld) { Think(p, rt); return; }
                rt.TargetX = Data.home.ballX;
                if (Math.Abs(p.x - Data.home.ballX) <= KickReach && Math.Abs(BallVx) < KickableSpeed)
                {
                    Kick(p, rt);
                    return;
                }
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
                // Vừa đá bóng xong: nghỉ một nhịp rồi đuổi tiếp nếu còn lượt
                if (rt.Action == PetAction.PlayToy && rt.KicksLeft > 0 && !BallHeld) rt.Arrived = false;
                else Think(p, rt);
            }

            // Định kỳ xem có nhu cầu gấp nào cần bỏ dở việc đi dạo / đứng chơi không
            if ((rt.ThinkTimer -= dt) <= 0f)
            {
                rt.ThinkTimer = 2f;
                bool idleish = rt.Action == PetAction.Wander || rt.Action == PetAction.Idle
                               || rt.Action == PetAction.Hide || rt.Action == PetAction.Emote;
                bool playing = rt.Action == PetAction.PlayToy || rt.Action == PetAction.Socialize
                               || (rt.Action == PetAction.Tease && !rt.Arrived);
                bool bowlRefilledWhileBegging = rt.Action == PetAction.Beg && rt.Arrived && BowlAvailable;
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
                   || (p.hunger < Balance.HungryBelow && BowlAvailable)
                   || (p.hunger < Balance.BegBelow && !BowlAvailable);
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
            float eat = p.hunger < Balance.HungryBelow && BowlAvailable ? 0.5f + (1f - p.hunger / 100f) : 0f;
            float beg = p.hunger < Balance.BegBelow && !BowlAvailable ? 0.4f + (1f - p.hunger / 100f) * 0.6f : 0f;
            if (sleepNeed > 0f || eat > 0f || beg > 0f)
            {
                if (sleepNeed >= eat && sleepNeed >= beg) GoToSleep(p, rt);
                else if (eat >= beg) { p.lane = 0; GoTo(rt, PetAction.GoEat, home.bowlX, p.x); }
                else { p.lane = 0; GoTo(rt, PetAction.Beg, home.bowlX, p.x); }
                return;
            }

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
            if (!BallHeld && p.energy > 30f)
                Add(PetAction.PlayToy, (0.22f + R() * 0.2f) * pd.Toy * (p.happiness < 70f ? 1.2f : 1f));
            var friend = rt.SocialCooldown <= 0f ? PickFriend(p) : null;
            if (friend != null) Add(PetAction.Socialize, (0.28f + R() * 0.2f) * pd.Social);
            var victim = rt.SocialCooldown <= 0f && pd.Tease > 0f ? PickTeaseTarget(p) : null;
            if (victim != null) Add(PetAction.Tease, (0.22f + R() * 0.2f) * pd.Tease);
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
                    GoToSleep(p, rt);
                    break;
                case PetAction.PlayToy:
                    p.lane = 0;
                    rt.KicksLeft = 2 + rng.Next(3);
                    rt.PlayBudget = Lerp(20f, 35f, R());
                    GoTo(rt, PetAction.PlayToy, home.ballX, p.x);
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

        void GoToSleep(PetData p, PetRuntime rt)
        {
            p.asleep = true;
            Begin(rt, PetAction.Sleep, 0f);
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
                case PetAction.GoEat when rt.MealLeft > 0f && !BowlHeld && NearBowl(p):
                    // quay lại ăn nốt bữa dở (phần ăn đã lấy khỏi bát từ trước)
                    Begin(rt, PetAction.Eat, rt.MealLeft);
                    rt.MealLeft = 0f;
                    break;
                case PetAction.GoEat:
                case PetAction.Beg:
                    if (p.hunger < Balance.HungryBelow && StartEat(p, rt)) { }
                    else if (p.hunger < Balance.BegBelow)
                        Begin(rt, PetAction.Beg, 6f); // đứng cạnh bát trống đòi ăn
                    else
                        Begin(rt, PetAction.Idle, 1f);
                    break;
                case PetAction.PlayToy:
                    if (Math.Abs(p.x - Data.home.ballX) <= KickReach && Math.Abs(BallVx) < KickableSpeed) Kick(p, rt);
                    else rt.Arrived = false; // bóng vẫn đang lăn: đuổi tiếp
                    break;
                case PetAction.Socialize:
                    var friend = FindPet(rt.PartnerId);
                    if (IsAvailableForPlay(friend)) TryStartPlayTogether(p, rt, friend);
                    else Begin(rt, PetAction.Idle, 1f);
                    break;
                case PetAction.Hide:
                    Begin(rt, PetAction.Hide, Lerp(8f, 16f, (float)rng.NextDouble())); // ngồi nép một lúc
                    break;
                case PetAction.WaitTurn:
                    rt.Dir = Math.Sign(Data.home.bowlX - p.x); // tới chỗ chờ: quay lại nhìn bát
                    if (rt.Dir == 0) rt.Dir = 1;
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

        /// <summary>Lấy một phần khỏi bát và bắt đầu ăn (5 phút). False nếu không ăn được.</summary>
        bool StartEat(PetData p, PetRuntime rt)
        {
            if (!BowlAvailable || !NearBowl(p)) return false;
            Data.home.bowlFood--;
            rt.MealLeft = 0f;
            Begin(rt, PetAction.Eat, Balance.EatSeconds);
            if (Pd(p).HogsBowl) ShoveFromBowl(p); // hung dữ: đẩy những con không phải bạn ra khỏi bát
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

            // Còn đói thì ăn tiếp — trừ con hung dữ đang bắt con khác chờ: nhường một lượt
            bool othersWaiting = Pd(p).HogsBowl && AnyoneWaitingForBowl();
            if (!othersWaiting && p.hunger < Balance.HungryBelow && StartEat(p, rt)) return;
            Think(p, rt);
        }

        void FinishBathe(PetData p, PetRuntime rt)
        {
            p.hygiene = 100f;
            p.AddCounter("baths");
            Events.Add(new SimEvent(SimEventType.Bathed, p));
            if (Pd(p).LikesBath)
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
            // Adult -> Alpha: điều kiện đặc thù từng loài, làm ở M3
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
            var pd = Pd(p);
            p.petCooldown = Balance.PetCooldownSeconds;
            // Nhút nhát: vài lần đầu giật mình, chỉ vui một chút; quen rồi thì vui hơn bình thường
            bool startled = p.GetCounter("petted") < pd.StartleUntilPets;
            p.happiness = Clamp01x100(p.happiness + Balance.PetHappiness * (startled ? 0.3f : pd.PetHappinessMul));
            p.AddCounter("petted");
            Events.Add(new SimEvent(startled ? SimEventType.Startled : SimEventType.Petted, p));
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
                Begin(rt, PetAction.Bathe, Balance.BatheSeconds);
            else
                Begin(rt, PetAction.Idle, Lerp(0.8f, 2f, (float)rng.NextDouble()));
        }

        /// <summary>Đổ thêm đồ ăn vào bát (từ túi). False nếu bát đã đầy.</summary>
        public bool AddFood(int portions = 1)
        {
            var home = Data.home;
            if (portions <= 0 || home.bowlFood >= home.bowlCapacity) return false;
            home.bowlFood = Math.Min(home.bowlCapacity, home.bowlFood + portions);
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
            float half = item == HomeItem.Bowl ? BowlHalfWidth : item == HomeItem.Bath ? BathHalfWidth : SackHalfWidth;
            x = Clamp(x, half, Math.Max(half, RoomWidth - half));
            if (item == HomeItem.Bowl) Data.home.bowlX = x;
            else if (item == HomeItem.Bath) Data.home.bathX = x;
            else Data.home.sackX = x;
            HoldItem(item, false);
        }

        public bool CanAddEgg => Data.pets.Count < MaxPets;

        /// <summary>Lấy một quả trứng (từ quầy trứng) đặt ở vị trí x. Null nếu đã hết ô nhà.</summary>
        public PetData AddEgg(float x)
        {
            if (!CanAddEgg) return null;
            var egg = NewEgg(rng, Clamp(x, Balance.EdgeMargin, Math.Max(Balance.EdgeMargin, RoomWidth - Balance.EdgeMargin)));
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
            Events.Add(new SimEvent(SimEventType.Renamed, p));
            return true;
        }

        /// <summary>Bấm vào mộ: thay thú đã mất bằng một quả trứng mới.</summary>
        public PetData ReplaceDead(PetData dead)
        {
            int i = Data.pets.IndexOf(dead);
            if (i < 0 || !dead.dead) return null;
            var egg = NewEgg(rng, dead.x);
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
