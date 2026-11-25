using System;
using System.Collections.Generic;
using TaskbarMonster.Core;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Đồ đạc trong nhà, tất cả kéo thả được (nhấc lên đi theo chuột, thả ra rơi xuống nền):
    ///   - Túi đồ ăn: kéo tới trên bát thì túi nghiêng, hạt rơi xuống, mỗi nhịp thêm 1 phần.
    ///   - Bát ăn: hiện đúng lượng đồ ăn còn lại.
    ///   - Bồn tắm: thả thú vào để tắm.
    ///   - Phân: bấm để dọn — phân nảy lên, co lại rồi "phụt" thành khói kèm tia lấp lánh.
    ///   - Quả bóng: kéo rồi vung tay thả ra là ném (bóng lăn theo đà); bấm nhẹ là đá khẽ.
    ///     Thú cũng tự đá bóng (Core quyết định), bóng nảy lên mỗi cú đá.
    /// </summary>
    public class HomeView : MonoBehaviour
    {
        const float Gravity = 2400f;        // px/s² ở tỉ lệ 4, giống thú
        const float PourInterval = 0.35f;   // giây cho mỗi phần đồ ăn khi đổ
        const float PourTilt = 40f;         // độ nghiêng của túi khi đổ

        static readonly Color GrainColor = new Color32(214, 150, 72, 255);

        /// <summary>Một món đồ kéo thả được.</summary>
        sealed class Item
        {
            public HomeItem Kind;
            public SpriteRenderer Sr;
            public Vector2 Pos;          // pixel màn hình, gốc giữa đáy
            public bool Dragged, Falling;
            public Vector2 GrabOffset, DownPos;
            public bool Moved;
            public float Vy, Squash, Angle;
            public float ThrowVx;   // vận tốc ngang lúc vung tay (pixel màn hình / giây)
            public float HopT;      // nảy lên khi bị đá
        }

        const float HopSeconds = 0.25f;
        const float RollPerFrame = 2.5f; // pixel art lăn được cho mỗi khung hình sọc bóng

        sealed class Grain
        {
            public Transform T;
            public float Vy, StopY;
        }

        /// <summary>Hiệu ứng dọn một bãi phân.</summary>
        sealed class CleanFx
        {
            public SpriteRenderer Poop, Puff;
            public Vector2 Base;   // pixel màn hình, chân bãi phân
            public float T;
            public readonly List<(SpriteRenderer sr, Vector2 dir)> Sparkles = new List<(SpriteRenderer, Vector2)>();
        }

        const float HopTime = 0.18f;      // phân nảy lên
        const float ShrinkTime = 0.12f;   // phân co lại
        const float PuffTime = 0.30f;     // khói phồng ra
        const float SparkleTime = 0.45f;  // tia bay ra

        GameSim sim;
        Item bowl, bath, sack, ball;
        float ballRoll, lastBallX;
        float pourTimer;
        readonly Dictionary<int, SpriteRenderer> poops = new Dictionary<int, SpriteRenderer>();
        readonly List<int> stale = new List<int>();
        readonly List<Grain> grains = new List<Grain>();
        readonly List<CleanFx> cleanFx = new List<CleanFx>();
        Func<Vector2, bool> hitTest;

        public static HomeView Create(Transform parent, GameSim sim)
        {
            var go = new GameObject("Home");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<HomeView>();
            view.sim = sim;
            view.bath = view.NewItem(HomeItem.Bath, "Bath", 1);
            view.bowl = view.NewItem(HomeItem.Bowl, "Bowl", 2);
            view.sack = view.NewItem(HomeItem.Sack, "FoodSack", 4);
            view.ball = view.NewItem(HomeItem.Ball, "Ball", 4);
            view.ball.Sr.sprite = PixelSprites.Ball(0);
            view.lastBallX = sim.Data.home.ballX;
            view.bath.Sr.sprite = PixelSprites.Bath;
            view.sack.Sr.sprite = PixelSprites.Sack;
            view.hitTest = view.HitAny;
            HitRegistry.Register(view.hitTest);
            return view;
        }

        void OnDestroy()
        {
            HitRegistry.Unregister(hitTest);
            foreach (var item in new[] { bowl, bath, sack, ball })
                if (item != null && item.Dragged) HitRegistry.CaptureCount--;
        }

        Item NewItem(HomeItem kind, string name, int order) => new Item { Kind = kind, Sr = NewSprite(name, order) };

        SpriteRenderer NewSprite(string name, int order)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            return sr;
        }

        void Update()
        {
            float s = PixelGrid.Scale;
            float dt = Time.deltaTime;
            var home = sim.Data.home;
            Vector2 m = InputBridge.Position;

            bowl.Sr.sprite = PixelSprites.Bowl(home.bowlFood, home.bowlCapacity);

            // Thú (order -10) đã nhận cú bấm nếu nó đứng đè lên đồ đạc.
            // Thứ tự ưu tiên theo lớp vẽ: túi > bát > bồn > phân.
            if (InputBridge.Down && !InputBridge.Consumed)
            {
                if (TryGrab(ball, m) || TryGrab(sack, m) || TryGrab(bowl, m) || TryGrab(bath, m)) { }
                else
                {
                    int cleaned = -1;
                    foreach (var kv in poops)
                    {
                        if (!Contains(kv.Value, m, 3f)) continue;
                        cleaned = kv.Key;
                        break;
                    }
                    if (cleaned >= 0)
                    {
                        InputBridge.Consume();
                        var sr = poops[cleaned];
                        poops.Remove(cleaned); // tách khỏi danh sách để hiệu ứng tự huỷ sprite
                        if (sim.CleanPoop(cleaned)) StartCleanFx(sr, s);
                        else Destroy(sr.gameObject);
                    }
                }
            }

            UpdateItem(bath, home.bathX, m, dt, s);
            UpdateItem(bowl, home.bowlX, m, dt, s);
            UpdateItem(sack, home.sackX, m, dt, s);
            UpdateItem(ball, home.ballX, m, dt, s);
            UpdateBallRoll();
            UpdatePouring(dt, s);
            UpdateGrains(dt, s);
            UpdateCleanFx(dt, s);
            SyncPoops(home, s);
        }

        bool TryGrab(Item item, Vector2 m)
        {
            if (item.Dragged || item.Falling || !Contains(item.Sr, m, 3f)) return false;
            InputBridge.Consume();
            item.Dragged = true;
            item.Moved = false;
            item.GrabOffset = item.Pos - m;
            item.DownPos = m;
            item.ThrowVx = 0f;
            HitRegistry.CaptureCount++;
            return true;
        }

        void UpdateItem(Item item, float simX, Vector2 m, float dt, float s)
        {
            float floor = GroundView.FloorScreenY;
            float k = s / 4f;

            if (item.Dragged)
            {
                if (!item.Moved && (m - item.DownPos).sqrMagnitude > 16f)
                {
                    item.Moved = true;
                    sim.HoldItem(item.Kind, true); // chỉ coi là "nhấc" khi đã thật sự kéo
                }
                if (item.Moved)
                {
                    float before = item.Pos.x;
                    item.Pos = m + item.GrabOffset;
                    if (dt > 0f) item.ThrowVx = Mathf.Lerp(item.ThrowVx, (item.Pos.x - before) / dt, 0.35f);
                }

                if (!InputBridge.Held)
                {
                    item.Dragged = false;
                    HitRegistry.CaptureCount--;
                    if (item.Moved)
                    {
                        item.Falling = true;
                        item.Vy = 0f;
                    }
                    else if (item.Kind == HomeItem.Ball)
                    {
                        // Bấm nhẹ vào bóng: đá khẽ về phía xa con trỏ
                        float dir = m.x <= item.Pos.x ? 1f : -1f;
                        sim.ThrowBall(sim.Data.home.ballX, dir * 45f);
                        item.HopT = HopSeconds;
                    }
                    else
                    {
                        item.Squash = 0.15f; // bấm không kéo: chỉ nảy nhẹ cho biết đã chạm
                    }
                }
            }
            else if (item.Falling)
            {
                item.Vy -= Gravity * k * dt;
                item.Pos.y += item.Vy * dt;
                if (item.Kind == HomeItem.Ball) item.Pos.x += item.ThrowVx * dt; // bay theo đà vung tay
                if (item.Pos.y <= floor)
                {
                    item.Pos.y = floor;
                    item.Falling = false;
                    item.Squash = 0.2f;
                    float x = PixelGrid.ToArt(item.Pos.x);
                    if (item.Kind == HomeItem.Sack) x = AvoidBowl(x);
                    if (item.Kind == HomeItem.Ball) sim.ThrowBall(x, item.ThrowVx / s); // lăn tiếp theo đà
                    else sim.PlaceItem(item.Kind, x);
                }
            }
            else
            {
                item.Pos = new Vector2(PixelGrid.ToScreen(simX), floor);
            }

            // Giữ trong dải
            float halfW = item.Sr.sprite != null ? item.Sr.sprite.rect.width * s * 0.5f : 0f;
            float height = item.Sr.sprite != null ? item.Sr.sprite.rect.height * s : 0f;
            item.Pos.x = Mathf.Clamp(item.Pos.x, halfW, Mathf.Max(halfW, Screen.width - halfW));
            item.Pos.y = Mathf.Clamp(item.Pos.y, floor, Mathf.Max(floor, WindowService.BaseHeight - height)); // chỉ trong dải gốc

            float sx = 1f, sy = 1f;
            if (item.Dragged && item.Moved) { sx = 1.05f; sy = 1.05f; }
            if (item.Squash > 0f)
            {
                item.Squash -= dt;
                float q = Mathf.Clamp01(item.Squash / 0.2f) * 0.2f;
                sy -= q;
                sx += q;
            }
            float hop = 0f;
            if (item.HopT > 0f)
            {
                item.HopT -= dt;
                hop = Mathf.Sin(Mathf.Clamp01(1f - item.HopT / HopSeconds) * Mathf.PI) * 3f * s;
            }
            if (item.Dragged || item.Falling || item.Squash > 0f || item.HopT > 0f) FramePacer.RequestActive();

            item.Sr.transform.position = new Vector3(Mathf.Round(item.Pos.x), Mathf.Round(item.Pos.y + hop), 0f);
            item.Sr.transform.localScale = new Vector3(sx * s, sy * s, 1f);
            item.Sr.transform.localEulerAngles = new Vector3(0f, 0f, item.Angle);
        }

        /// <summary>Sọc bóng trượt theo quãng đường bóng đi được, nên trông như lăn thật.</summary>
        void UpdateBallRoll()
        {
            float x = PixelGrid.ToArt(ball.Pos.x);
            ballRoll += x - lastBallX;
            lastBallX = x;
            ball.Sr.sprite = PixelSprites.Ball(Mathf.FloorToInt(ballRoll / RollPerFrame));
            if (sim.BallVx != 0f) FramePacer.RequestActive(); // bóng đang lăn: cần khung hình mượt
        }

        /// <summary>Sự kiện của căn nhà (GameController chuyển tới).</summary>
        public void OnSimEvent(SimEvent e)
        {
            if (e.Type == SimEventType.BallKicked) ball.HopT = HopSeconds;
        }

        /// <summary>Túi rơi đè lên bát thì đẩy sang bên cạnh, để bát luôn bấm/nhìn thấy được.</summary>
        float AvoidBowl(float x)
        {
            float bowlX = sim.Data.home.bowlX;
            float minGap = GameSim.BowlHalfWidth + GameSim.SackHalfWidth + 1f;
            if (Mathf.Abs(x - bowlX) >= minGap) return x;
            float side = x >= bowlX ? 1f : -1f;
            float pushed = bowlX + side * minGap;
            if (pushed < GameSim.SackHalfWidth || pushed > sim.RoomWidth - GameSim.SackHalfWidth)
                pushed = bowlX - side * minGap; // sát mép thì đẩy sang phía kia
            return pushed;
        }

        // ------------------------------------------------------------------ đổ đồ ăn

        void UpdatePouring(float dt, float s)
        {
            bool overBowl = sack.Dragged && sack.Moved && !bowl.Dragged && !bowl.Falling && IsAboveBowl(s);
            float targetAngle = overBowl ? (sack.Pos.x >= bowl.Pos.x ? PourTilt : -PourTilt) : 0f;
            sack.Angle = Mathf.MoveTowards(sack.Angle, targetAngle, 300f * dt);

            if (!overBowl || Mathf.Abs(sack.Angle) < PourTilt * 0.8f)
            {
                pourTimer = 0f;
                return;
            }

            FramePacer.RequestActive();
            if ((pourTimer -= dt) > 0f) return;
            pourTimer = PourInterval;
            if (!sim.AddFood(1)) return; // bát đầy: túi vẫn nghiêng nhưng không rơi hạt

            // Miệng túi: đỉnh sprite sau khi xoay quanh chân túi
            float h = sack.Sr.sprite.rect.height * s;
            Vector3 mouth = sack.Sr.transform.position + Quaternion.Euler(0f, 0f, sack.Angle) * new Vector3(0f, h, 0f);
            float stopY = bowl.Pos.y + 3f * s;
            for (int i = 0; i < 3; i++) SpawnGrain(mouth + new Vector3((i - 1) * s, -i * s, 0f), stopY, s);
            bowl.Squash = 0.08f;
        }

        bool IsAboveBowl(float s)
        {
            float reach = (GameSim.BowlHalfWidth + GameSim.SackHalfWidth + 2f) * s;
            return Mathf.Abs(sack.Pos.x - bowl.Pos.x) <= reach && sack.Pos.y >= bowl.Pos.y;
        }

        void SpawnGrain(Vector3 at, float stopY, float s)
        {
            var sr = NewSprite("Grain", 5);
            sr.sprite = PixelSprites.White;
            sr.color = GrainColor;
            sr.transform.position = new Vector3(Mathf.Round(at.x), Mathf.Round(at.y), 0f);
            sr.transform.localScale = new Vector3(s, s, 1f);
            grains.Add(new Grain { T = sr.transform, Vy = 0f, StopY = stopY });
        }

        void UpdateGrains(float dt, float s)
        {
            float g = Gravity * (s / 4f);
            for (int i = grains.Count - 1; i >= 0; i--)
            {
                var gr = grains[i];
                gr.Vy -= g * dt;
                var p = gr.T.position;
                p.y += gr.Vy * dt;
                // Hạt rơi chéo dần về phía bát
                p.x = Mathf.MoveTowards(p.x, bowl.Pos.x, 60f * (s / 4f) * dt);
                if (p.y <= gr.StopY)
                {
                    Destroy(gr.T.gameObject);
                    grains.RemoveAt(i);
                    continue;
                }
                gr.T.position = new Vector3(Mathf.Round(p.x), Mathf.Round(p.y), 0f);
            }
        }

        // ------------------------------------------------------------------ hiệu ứng dọn phân

        void StartCleanFx(SpriteRenderer poop, float s)
        {
            var fx = new CleanFx { Poop = poop, Base = poop.transform.position };
            poop.sortingOrder = 6;
            cleanFx.Add(fx);
        }

        void UpdateCleanFx(float dt, float s)
        {
            if (cleanFx.Count > 0) FramePacer.RequestActive();
            for (int i = cleanFx.Count - 1; i >= 0; i--)
            {
                var fx = cleanFx[i];
                fx.T += dt;
                float t = fx.T;

                // 1) Phân nảy lên, rồi co lại thành không
                if (fx.Poop != null)
                {
                    float hop = Mathf.Sin(Mathf.Clamp01(t / HopTime) * Mathf.PI * 0.5f) * 4f * s;
                    float shrink = 1f - Mathf.Clamp01((t - HopTime) / ShrinkTime);
                    float squash = t < HopTime ? 1f + 0.15f * Mathf.Sin(t / HopTime * Mathf.PI) : 1f;
                    fx.Poop.transform.position = new Vector3(Mathf.Round(fx.Base.x), Mathf.Round(fx.Base.y + hop), 0f);
                    fx.Poop.transform.localScale = new Vector3(s * shrink / squash, s * shrink * squash, 1f);
                    if (shrink <= 0f)
                    {
                        Destroy(fx.Poop.gameObject);
                        fx.Poop = null;
                        SpawnPoof(fx, s);
                    }
                }

                // 2) Khói phồng ra rồi biến mất, tia lấp lánh bay toả ra và nhỏ dần
                float since = t - HopTime - ShrinkTime;
                if (fx.Puff != null)
                {
                    float p = Mathf.Clamp01(since / PuffTime);
                    float scale = Mathf.Lerp(0.6f, 1.4f, p) * s;
                    fx.Puff.transform.localScale = new Vector3(scale, scale, 1f);
                    if (p >= 1f)
                    {
                        Destroy(fx.Puff.gameObject);
                        fx.Puff = null;
                    }
                }
                float q = Mathf.Clamp01(since / SparkleTime);
                foreach (var (sr, dir) in fx.Sparkles)
                {
                    if (sr == null) continue;
                    float dist = (1f - (1f - q) * (1f - q)) * 12f * s; // bay nhanh rồi chậm dần
                    var c = fx.Base + new Vector2(0f, 3f * s) + dir * dist;
                    sr.transform.position = new Vector3(Mathf.Round(c.x), Mathf.Round(c.y), 0f);
                    // không làm mờ được trên nền trong suốt, nên thu nhỏ: sao 3x3 -> chấm 1x1
                    float size = q < 0.6f ? s : s / 3f;
                    sr.transform.localScale = new Vector3(size, size, 1f);
                }

                if (fx.Poop == null && since >= Mathf.Max(PuffTime, SparkleTime))
                {
                    foreach (var (sr, _) in fx.Sparkles) if (sr != null) Destroy(sr.gameObject);
                    cleanFx.RemoveAt(i);
                }
            }
        }

        void SpawnPoof(CleanFx fx, float s)
        {
            fx.Puff = NewSprite("Puff", 6);
            fx.Puff.sprite = PixelSprites.Puff;
            fx.Puff.transform.position = new Vector3(Mathf.Round(fx.Base.x), Mathf.Round(fx.Base.y), 0f);

            const int count = 6;
            for (int k = 0; k < count; k++)
            {
                float a = (k / (float)count) * Mathf.PI * 2f + 0.3f;
                var sr = NewSprite("Sparkle", 7);
                sr.sprite = PixelSprites.Sparkle;
                fx.Sparkles.Add((sr, new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.7f + 0.3f)));
            }
        }

        // ------------------------------------------------------------------ phân

        void SyncPoops(HomeData home, float s)
        {
            stale.Clear();
            stale.AddRange(poops.Keys);
            foreach (var p in home.poops)
            {
                if (!poops.TryGetValue(p.id, out var sr))
                {
                    sr = NewSprite($"Poop_{p.id}", 3);
                    sr.sprite = PixelSprites.Poop;
                    poops[p.id] = sr;
                }
                sr.transform.position = new Vector3(Mathf.Round(p.x * s), GroundView.FloorScreenY, 0f);
                sr.transform.localScale = new Vector3(s, s, 1f);
                stale.Remove(p.id);
            }
            foreach (int id in stale)
            {
                Destroy(poops[id].gameObject);
                poops.Remove(id);
            }
        }

        bool HitAny(Vector2 m)
        {
            if (Contains(ball.Sr, m, 3f) || Contains(sack.Sr, m, 3f) || Contains(bowl.Sr, m, 3f) || Contains(bath.Sr, m, 3f)) return true;
            foreach (var sr in poops.Values) if (Contains(sr, m, 3f)) return true;
            return false;
        }

        static bool Contains(SpriteRenderer sr, Vector2 p, float pad)
        {
            if (sr == null || sr.sprite == null) return false;
            var b = sr.bounds;
            return p.x >= b.min.x - pad && p.x <= b.max.x + pad && p.y >= b.min.y - pad && p.y <= b.max.y + pad;
        }
    }
}
