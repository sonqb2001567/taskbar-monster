using System;

namespace TaskbarMonster.Core
{
    /// <summary>Quả bóng đồ chơi: lăn, chậm dần, nảy ở mép phòng. Thú nghịch ngợm thích đá nhất.</summary>
    public sealed partial class GameSim
    {
        public const float BallHalfWidth = 2.5f;
        const float BallFriction = 30f;   // px/s² (pixel art)
        const float BallBounce = 0.6f;
        const float KickReach = 3f;
        const float KickableSpeed = 4f;   // bóng còn lăn nhanh hơn thì đuổi tiếp
        const float KickHappiness = 1f;
        const float SelfPlayHappinessCap = 60f; // tự chơi chỉ giữ vui ở mức khá; vui hẳn cần người chơi / bạn bè

        /// <summary>Người chơi đang cầm bóng (không lưu).</summary>
        public bool BallHeld { get; private set; }
        /// <summary>Vận tốc bóng (px pixel art / giây, có dấu). Không lưu: load lại thì bóng nằm yên.</summary>
        public float BallVx { get; private set; }

        void TickBall(float dt)
        {
            if (BallHeld || BallVx == 0f || Data.home.ballStored) return;
            var home = Data.home;
            home.ballX += BallVx * dt;
            float lo = BallHalfWidth, hi = Math.Max(lo, RoomWidth - BallHalfWidth);
            if (home.ballX < lo) { home.ballX = lo; BallVx = -BallVx * BallBounce; }
            else if (home.ballX > hi) { home.ballX = hi; BallVx = -BallVx * BallBounce; }

            float slow = BallFriction * dt;
            BallVx = Math.Abs(BallVx) <= slow ? 0f : BallVx - Math.Sign(BallVx) * slow;
        }

        /// <summary>Người chơi thả / ném bóng tại x với vận tốc vx.</summary>
        public void ThrowBall(float x, float vx)
        {
            BallHeld = false;
            heldBallX = -1f;
            Data.home.ballX = Clamp(x, BallHalfWidth, Math.Max(BallHalfWidth, RoomWidth - BallHalfWidth));
            BallVx = Clamp(vx, -120f, 120f);
            if (Math.Abs(vx) >= 20f) QuestProgress("throw"); // ném / đá khẽ, không tính thả nhẹ
        }

        void Kick(PetData p, PetRuntime rt)
        {
            var home = Data.home;
            // Đá về phía trước mặt; sát mép thì đá vào giữa phòng
            int dir = Math.Sign(home.ballX - p.x);
            if (dir == 0) dir = rt.Dir != 0 ? rt.Dir : 1;
            if (home.ballX < 30f) dir = 1;
            else if (home.ballX > RoomWidth - 30f) dir = -1;

            float power = Lerp(35f, 60f, (float)rng.NextDouble()) * (p.personality == "playful" ? 1.2f : 1f);
            BallVx = dir * power;
            rt.Dir = dir;
            rt.KicksLeft--;
            rt.SearchTime = 0f; // tìm thấy rồi: đếm lại 5 phút cho lần đuổi sau
            if (p.happiness < SelfPlayHappinessCap)
                p.happiness = Math.Min(SelfPlayHappinessCap, p.happiness + KickHappiness);
            p.AddCounter("kicks");
            Events.Add(new SimEvent(SimEventType.BallKicked, p));
            Begin(rt, PetAction.PlayToy, 0.5f); // đứng nhìn bóng lăn một nhịp
        }
    }
}
