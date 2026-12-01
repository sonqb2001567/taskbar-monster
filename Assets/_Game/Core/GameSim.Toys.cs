using System;
using System.Collections.Generic;

namespace TaskbarMonster.Core
{
    public enum ToyKind { Ball, Pinwheel, Mill }

    /// <summary>
    /// Đồ chơi và đồ trong nhà (M3):
    ///   - Đi tìm đồ chơi: thú chọn "chơi" thì bốc ngẫu nhiên một món đang ở sân rồi bám theo nó.
    ///     Đồ đang bị cầm: đi theo bên dưới, đứng chờ. Thú bị nhấc rồi thả / tắm xong: tìm tiếp.
    ///     Tìm quá 5 phút mà chưa chơi được thì bỏ cuộc. Nhu cầu gấp vẫn chen ngang.
    ///   - Chong chóng: bấm (hoặc thú vỗ) thì cánh quay rồi chậm dần.
    ///   - Khay đồ chơi: đồ cất trong khay không hiện trên sân, thú không chơi.
    ///   - Ổ ngủ: thú buồn ngủ đi về ổ (2 chỗ), giấc ngắn hơn, dậy vui hơn; hết chỗ thì ngủ tại chỗ.
    ///   - Bát to dần theo số thú.
    ///   - Cối xay gió: vừa là đồ chơi (bấm / thú vỗ thì cánh quay) vừa là máng ăn thứ hai — đưa
    ///     túi lên máng để đổ, thú đói tới chỗ có đồ ăn gần nhất (bát hoặc cối xay).
    /// </summary>
    public sealed partial class GameSim
    {
        public const float PinwheelHalfWidth = 4.5f;
        public const float BedHalfWidth = 15f;
        const float TapReach = 4f;          // đứng cách chong chóng bao xa thì vỗ được
        const float BedSlotOffset = 7f;     // hai chỗ trong ổ, lệch trái / phải so với tâm
        const float PinwheelDrag = 0.7f;    // cánh chậm dần (hệ số mũ mỗi giây)

        public const float MillHalfWidth = 10f;
        public const float MillTroughOffset = 0f;  // máng ăn ngay dưới chân tháp
        const float MillTowerOffset = 0f;   // tháp (chỗ vỗ cánh) ở giữa hình

        public bool PinwheelHeld { get; private set; }
        public bool MillHeld { get; private set; }
        /// <summary>Tốc độ quay cánh cối xay (vòng / giây). Không lưu.</summary>
        public float MillSpin { get; private set; }
        public bool BedHeld { get; private set; }
        /// <summary>Tốc độ quay của chong chóng (vòng / giây). Không lưu.</summary>
        public float PinwheelSpin { get; private set; }

        float heldBallX = -1f, heldPinwheelX = -1f, heldMillX = -1f;

        // ------------------------------------------------------------------ đồ chơi

        public bool IsStored(ToyKind k) => k == ToyKind.Ball ? Data.home.ballStored
                                         : k == ToyKind.Pinwheel ? Data.home.pinwheelStored : Data.home.millStored;
        bool IsToyHeld(ToyKind k) => k == ToyKind.Ball ? BallHeld : k == ToyKind.Pinwheel ? PinwheelHeld : MillHeld;
        bool AnyToyOut => !Data.home.ballStored || !Data.home.pinwheelStored || !Data.home.millStored;

        /// <summary>Vị trí đồ chơi: đang bị cầm thì lấy chỗ người chơi đang cầm (view báo).</summary>
        float ToyX(ToyKind k)
        {
            if (k == ToyKind.Ball) return BallHeld && heldBallX >= 0f ? heldBallX : Data.home.ballX;
            if (k == ToyKind.Mill) return (MillHeld && heldMillX >= 0f ? heldMillX : Data.home.millX) + MillTowerOffset;
            return PinwheelHeld && heldPinwheelX >= 0f ? heldPinwheelX : Data.home.pinwheelX;
        }

        /// <summary>View báo vị trí ngang (pixel ảnh) của đồ chơi đang bị cầm, để thú đi theo.</summary>
        public void SetHeldToyX(HomeItem item, float x)
        {
            x = Clamp(x, Balance.EdgeMargin, Math.Max(Balance.EdgeMargin, RoomWidth - Balance.EdgeMargin));
            if (item == HomeItem.Ball && BallHeld) heldBallX = x;
            else if (item == HomeItem.Pinwheel && PinwheelHeld) heldPinwheelX = x;
            else if (item == HomeItem.Mill && MillHeld) heldMillX = x;
        }

        /// <summary>Bốc một món đồ chơi đang ở ngoài sân, theo trọng số sở thích của loài.</summary>
        ToyKind PickToy(PetData p)
        {
            var sp = Sp(p);
            float ball = Data.home.ballStored ? 0f : sp.BallWeight;
            float pin = Data.home.pinwheelStored ? 0f : sp.PinwheelWeight;
            float mill = Data.home.millStored ? 0f : sp.MillWeight;
            float total = ball + pin + mill;
            if (total <= 0f) return ToyKind.Ball;
            float r = (float)rng.NextDouble() * total;
            if (r < ball) return ToyKind.Ball;
            return r < ball + pin ? ToyKind.Pinwheel : ToyKind.Mill;
        }

        /// <summary>Cất đồ chơi vào khay (hoặc lấy ra sân). Thú đang tìm món đó thì thôi.</summary>
        public void SetToyStored(ToyKind k, bool stored)
        {
            if (!stored && !Owns(k)) return; // chưa mua thì không lấy ra sân được
            if (k == ToyKind.Ball)
            {
                Data.home.ballStored = stored;
                BallVx = 0f;
                BallHeld = false;
            }
            else if (k == ToyKind.Pinwheel)
            {
                Data.home.pinwheelStored = stored;
                PinwheelSpin = 0f;
                PinwheelHeld = false;
            }
            else
            {
                // Cất cối xay: đồ ăn trong máng vẫn còn nguyên, lấy ra là có lại
                Data.home.millStored = stored;
                MillSpin = 0f;
                MillHeld = false;
            }
            if (!stored) return;
            foreach (var p in Data.pets)
            {
                if (!runtimes.TryGetValue(p.id, out var rt) || rt.ToyTarget != k) continue;
                rt.ResumeToy = false;
                if (rt.Action == PetAction.PlayToy) Begin(rt, PetAction.Idle, 1f);
            }
        }

        /// <summary>Làm chong chóng quay thêm (người chơi bấm hoặc thú vỗ).</summary>
        public void SpinPinwheel(float revsPerSecond)
        {
            if (Data.home.pinwheelStored || PinwheelHeld) return;
            PinwheelSpin = Math.Min(4f, PinwheelSpin + revsPerSecond);
        }

        /// <summary>Làm cánh cối xay quay thêm (người chơi bấm hoặc thú vỗ).</summary>
        public void SpinMill(float revsPerSecond)
        {
            if (Data.home.millStored || MillHeld) return;
            MillSpin = Math.Min(2f, MillSpin + revsPerSecond);
        }

        void TickToys(float dt)
        {
            float decay = (float)Math.Exp(-PinwheelDrag * dt);
            if (PinwheelSpin > 0f && (PinwheelSpin *= decay) < 0.05f) PinwheelSpin = 0f;
            if (MillSpin > 0f && (MillSpin *= decay) < 0.05f) MillSpin = 0f;
        }

        void StartToySearch(PetData p, PetRuntime rt, ToyKind k, bool fresh)
        {
            if (fresh)
            {
                rt.SearchTime = 0f;
                rt.KicksLeft = 2 + rng.Next(3);
            }
            rt.ToyTarget = k;
            rt.ResumeToy = true;
            p.lane = 0;
            GoTo(rt, PetAction.PlayToy, ToyX(k), p.x);
        }

        /// <summary>
        /// Một nhịp đi tìm đồ chơi. True nếu đã xử lý xong nhịp này (không cần đi bộ nữa).
        /// </summary>
        bool TickToySearch(PetData p, PetRuntime rt, float dt)
        {
            var k = rt.ToyTarget;
            if (IsStored(k))
            {
                rt.ResumeToy = false;
                Begin(rt, PetAction.Idle, 1f);
                return true;
            }
            if ((rt.SearchTime += dt) > Balance.ToySearchGiveUpSeconds)
            {
                // Tìm mãi không chơi được: bỏ cuộc
                rt.ResumeToy = false;
                Events.Add(new SimEvent(SimEventType.ToyGivenUp, p));
                Begin(rt, PetAction.Idle, Lerp(1f, 3f, (float)rng.NextDouble()));
                return true;
            }

            // Thú không ra sát mép phòng được (EdgeMargin): bóng nằm sát tường thì đứng ở mép là chạm được
            float tx = Clamp(ToyX(k), Balance.EdgeMargin, Math.Max(Balance.EdgeMargin, RoomWidth - Balance.EdgeMargin));
            rt.TargetX = tx;
            if (IsToyHeld(k))
            {
                // Đồ đang trên tay người chơi: đi tới ngay bên dưới rồi đứng ngóng
                return Math.Abs(p.x - tx) <= 1.5f;
            }
            if (k == ToyKind.Ball)
            {
                if (Math.Abs(p.x - tx) <= KickReach && Math.Abs(BallVx) < KickableSpeed)
                {
                    Kick(p, rt);
                    return true;
                }
                return false;
            }
            if (Math.Abs(p.x - tx) <= TapReach)
            {
                TapSpinner(p, rt, k, tx);
                return true;
            }
            return false;
        }

        /// <summary>Vỗ cánh chong chóng / cối xay.</summary>
        void TapSpinner(PetData p, PetRuntime rt, ToyKind k, float tx)
        {
            int dir = Math.Sign(tx - p.x);
            if (dir != 0) rt.Dir = dir;
            float push = Lerp(1.5f, 3f, (float)rng.NextDouble());
            if (k == ToyKind.Mill) SpinMill(push * 0.5f); // cánh cối xay to, quay chậm hơn
            else SpinPinwheel(push);
            rt.KicksLeft--;
            rt.SearchTime = 0f;
            if (p.happiness < SelfPlayHappinessCap)
                p.happiness = Math.Min(SelfPlayHappinessCap, p.happiness + KickHappiness);
            p.AddCounter(k == ToyKind.Mill ? "millTaps" : "pinwheelTaps");
            Events.Add(new SimEvent(k == ToyKind.Mill ? SimEventType.MillSpun : SimEventType.PinwheelSpun, p));
            Begin(rt, PetAction.PlayToy, 0.8f); // ngắm cánh quay một nhịp
        }

        // ------------------------------------------------------------------ chỗ ăn (bát / cối xay)

        /// <summary>Chỗ ăn có đang dùng được không (không bị cầm, cối xay không bị cất).</summary>
        bool SourceUsable(FoodSource s) => s == FoodSource.Bowl ? !BowlHeld : !MillHeld && !Data.home.millStored;

        public bool FoodAvailable(FoodSource s) =>
            SourceUsable(s) && (s == FoodSource.Bowl ? Data.home.bowlFood : Data.home.millFood) > 0;

        public bool AnyFoodAvailable => FoodAvailable(FoodSource.Bowl) || FoodAvailable(FoodSource.Mill);

        /// <summary>Chỗ thú đứng ăn (pixel ảnh): bát, hoặc máng bên phải tháp cối xay.</summary>
        public float FoodX(FoodSource s) => s == FoodSource.Bowl
            ? Data.home.bowlX
            : Clamp(Data.home.millX + MillTroughOffset, Balance.EdgeMargin, Math.Max(Balance.EdgeMargin, RoomWidth - Balance.EdgeMargin));

        bool NearFood(PetData p, FoodSource s) => Math.Abs(p.x - FoodX(s)) <= ReachDistance;

        /// <summary>Chỗ còn đồ ăn gần nhất; không chỗ nào còn thì trả về bát.</summary>
        FoodSource NearestFood(PetData p)
        {
            bool bowl = FoodAvailable(FoodSource.Bowl), mill = FoodAvailable(FoodSource.Mill);
            if (bowl && mill)
                return Math.Abs(p.x - FoodX(FoodSource.Bowl)) <= Math.Abs(p.x - FoodX(FoodSource.Mill)) ? FoodSource.Bowl : FoodSource.Mill;
            return mill ? FoodSource.Mill : FoodSource.Bowl;
        }

        // ------------------------------------------------------------------ ổ ngủ

        float BedSlotX(int slot) => Data.home.bedX + (slot == 0 ? -BedSlotOffset : BedSlotOffset);

        /// <summary>Buồn ngủ: về ổ nếu ổ còn chỗ, không thì ngủ tại chỗ.</summary>
        void SleepNow(PetData p, PetRuntime rt)
        {
            int slot = FreeBedSlot(p);
            if (slot < 0)
            {
                GoToSleep(p, rt);
                return;
            }
            rt.BedSlot = slot;
            p.lane = 0;
            GoTo(rt, PetAction.GoSleep, BedSlotX(slot), p.x);
        }

        int FreeBedSlot(PetData self)
        {
            if (BedHeld || !Owns(ShopIds.Bed)) return -1; // chưa mua ổ: ngủ tại chỗ
            bool left = false, right = false;
            foreach (var q in Data.pets)
            {
                if (q == self || !runtimes.TryGetValue(q.id, out var qrt)) continue;
                bool uses = qrt.Action == PetAction.GoSleep || (qrt.Action == PetAction.Sleep && qrt.InBed);
                if (!uses) continue;
                if (qrt.BedSlot == 0) left = true;
                else right = true;
            }
            // Chỗ gần hơn trước
            int near = self.x <= Data.home.bedX ? 0 : 1;
            bool nearTaken = near == 0 ? left : right, farTaken = near == 0 ? right : left;
            if (!nearTaken) return near;
            if (!farTaken) return 1 - near;
            return -1;
        }

        // ------------------------------------------------------------------ bát

        /// <summary>Bát chứa thêm một phần cho mỗi con đã nở (từ 6 tới 12), để nhà đông không cạn bát liên tục.</summary>
        void UpdateBowlCapacity()
        {
            int hatched = 0;
            foreach (var p in Data.pets) if (p.stage != Stage.Egg && !p.dead) hatched++;
            int cap = Math.Max(Balance.BowlCapacity, Math.Min(Balance.BowlCapacityMax, hatched));
            var home = Data.home;
            if (home.bowlCapacity == cap) return;
            home.bowlCapacity = cap;
            if (home.bowlFood > cap) home.bowlFood = cap;
            if (home.millFood > cap) home.millFood = cap;
        }
    }
}
