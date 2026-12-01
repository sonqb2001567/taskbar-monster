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
    ///   - Giỏ thức ăn hiếm: bấm vào thân giỏ (còn quả) là cầm một quả, thả lên thú để cho ăn
    ///     (thả trượt thì quả bay về giỏ). Cầm vào quai thì dời giỏ đi, kể cả khi giỏ còn quả;
    ///     giỏ rỗng thì cầm chỗ nào cũng là dời giỏ.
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
            public GroundShadow Shadow;
        }

        const float HopSeconds = 0.25f;
        const float RollPerFrame = 2.5f; // pixel art lăn được cho mỗi khung hình sọc bóng

        sealed class Grain
        {
            public Transform T;
            public float Vy, StopY, TargetX;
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
        Item bowl, bath, sack, ball, basket, pinwheel, bed, mill, sign;

        /// <summary>Bấm (không kéo) vào tấm bảng: GameController thu nhỏ / mở lại dải.</summary>
        public event System.Action SignTapped;

        /// <summary>Dải đang thu về tấm bảng nhỏ: chỉ tấm bảng còn nhận chuột và được vẽ.</summary>
        public bool Minimized { get; set; }

        /// <summary>Hiện dấu "!" trên tấm bảng nhỏ (có con cần để ý).</summary>
        public bool SignAlert { get; set; }

        // Khi thu nhỏ, InputBridge tắt chuột cho mọi thứ; căn nhà (chỉ tấm bảng) đọc giá trị thô
        static Vector2 PointerPos => InputBridge.Muted ? InputBridge.RawPosition : InputBridge.Position;
        static bool PointerHeld => InputBridge.Muted ? InputBridge.RawHeld : InputBridge.Held;
        static bool PointerDown => InputBridge.Muted ? InputBridge.RawDown : InputBridge.Down;

        /// <summary>Con trỏ có đang trên tấm bảng không (vùng đặc duy nhất khi thu nhỏ).</summary>
        public bool SignHit(Vector2 p) => sign.Sr.enabled && Contains(sign.Sr, p, 3f);
        float pinwheelRot;               // góc quay tích luỹ (đơn vị: khung hình)
        float millRot;                   // cối xay: 8 bước 45° một vòng, xen kẽ 2 khung
        const float PinwheelFramesPerRev = PixelSprites.PinwheelFrames;

        // Quả mọng đang cầm từ giỏ
        enum BerryState { None, Dragging, Returning }
        BerryState berryState;
        SpriteRenderer berry, basketLabelBg, basketLabelText;
        Vector2 berryPos, berryFrom;
        float berryT;
        const float BerryReturnSeconds = 0.25f;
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
            view.sack = view.NewItem(HomeItem.Sack, "FoodSack", 3);
            view.ball = view.NewItem(HomeItem.Ball, "Ball", 3);
            view.basket = view.NewItem(HomeItem.Basket, "RareBasket", 3);
            view.bed = view.NewItem(HomeItem.Bed, "Bed", 1);
            view.bed.Sr.sprite = PixelSprites.Bed;
            view.pinwheel = view.NewItem(HomeItem.Pinwheel, "Pinwheel", 2);
            view.pinwheel.Sr.sprite = PixelSprites.Pinwheel(0);
            // Đồ đạc ở dải 1–3, thú đang dùng đồ ở dải 4 (xem PetView): cối xay là một khối liền
            view.sign = view.NewItem(HomeItem.Sign, "HideSign", 3);
            view.sign.Sr.sprite = PixelSprites.Sign(false, false);
            view.sign.Sr.gameObject.layer = StripCamera.MiniLayer; // camera vẫn vẽ nó khi thu nhỏ
            view.mill = view.NewItem(HomeItem.Mill, "Windmill", 1);
            view.mill.Sr.sprite = PixelSprites.Mill(0, sim.Data.home.millFood, sim.Data.home.bowlCapacity);
            view.basket.Sr.sprite = PixelSprites.Basket(sim.Data.home.rareFood);
            view.berry = view.NewSprite("Berry", 9);
            view.berry.sprite = PixelSprites.Berry;
            view.berry.enabled = false;
            view.basketLabelBg = view.NewSprite("BasketLabelBg", 12);
            view.basketLabelBg.sprite = PixelSprites.White;
            view.basketLabelBg.color = UiCanvas.Panel;
            view.basketLabelText = view.NewSprite("BasketLabel", 13);
            view.basketLabelText.color = UiCanvas.Ink;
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
            foreach (var item in new[] { bowl, bath, sack, ball, basket, pinwheel, bed, mill, sign })
                if (item != null && item.Dragged) HitRegistry.CaptureCount--;
            if (berryState == BerryState.Dragging) HitRegistry.CaptureCount--;
        }

        Item NewItem(HomeItem kind, string name, int order) =>
            new Item { Kind = kind, Sr = NewSprite(name, order), Shadow = new GroundShadow(transform, name + "Shadow") };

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
            Vector2 m = PointerPos;

            sign.Sr.sprite = PixelSprites.Sign(Minimized, Minimized && SignAlert);
            if (Minimized)
            {
                // Chỉ còn tấm bảng: kéo được, bấm để mở lại
                if (PointerDown && !InputBridge.Consumed) TryGrab(sign, m);
                UpdateItem(sign, home.signX, m, dt, s);
                if (sign.Dragged || SignHit(m)) FramePacer.RequestActive();
                return;
            }

            bowl.Sr.sprite = PixelSprites.Bowl(home.bowlFood, home.bowlCapacity);
            basket.Sr.sprite = PixelSprites.Basket(home.rareFood);
            // Đồ chơi cất trong khay thì không hiện trên sân
            SetShown(ball, !home.ballStored);
            SetShown(pinwheel, !home.pinwheelStored);
            SetShown(bed, sim.Owns(HomeItem.Bed));       // đồ chưa mua ở Cửa hàng thì chưa có trong nhà
            SetShown(basket, sim.Owns(HomeItem.Basket));
            SetShown(mill, !home.millStored);

            // Thú (order -10) đã nhận cú bấm nếu nó đứng đè lên đồ đạc.
            // Thứ tự ưu tiên theo lớp vẽ: túi > bát > bồn > phân.
            if (InputBridge.Down && !InputBridge.Consumed)
            {
                if (TryTakeBerry(m) || TryGrab(ball, m) || TryGrab(pinwheel, m) || TryGrab(sign, m) || TryGrab(basket, m)
                    || TryGrab(sack, m) || TryGrab(bowl, m) || TryGrab(mill, m) || TryGrab(bath, m) || TryGrab(bed, m)) { }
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
            UpdateItem(basket, home.basketX, m, dt, s);
            UpdateItem(bed, home.bedX, m, dt, s);
            UpdateItem(pinwheel, home.pinwheelX, m, dt, s);
            UpdatePinwheel(dt);
            UpdateItem(mill, home.millX, m, dt, s);
            UpdateMill(dt);
            UpdateItem(sign, home.signX, m, dt, s);
            UpdateBerry(m, dt, s);
            UpdateBasketLabel(m, s);
            UpdateBallRoll();
            UpdatePouring(dt, s);
            UpdateGrains(dt, s);
            UpdateCleanFx(dt, s);
            SyncPoops(home, s);
        }

        bool TryGrab(Item item, Vector2 m)
        {
            if (!item.Sr.enabled || item.Dragged || item.Falling || !Contains(item.Sr, m, 3f)) return false;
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
            if (!item.Sr.enabled)
            {
                item.Shadow.Visible = false;
                return;
            }
            item.Shadow.Visible = true;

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
                    // Đồ chơi đang cầm: báo chỗ cho thú đang tìm nó đi theo bên dưới
                    if (item.Kind == HomeItem.Ball || item.Kind == HomeItem.Pinwheel || item.Kind == HomeItem.Mill)
                        sim.SetHeldToyX(item.Kind, PixelGrid.ToArt(item.Pos.x));
                }

                if (!PointerHeld)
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
                    else if (item.Kind == HomeItem.Pinwheel)
                    {
                        sim.SpinPinwheel(2.5f); // bấm vào chong chóng: cánh quay vù
                        item.Squash = 0.12f;
                    }
                    else if (item.Kind == HomeItem.Mill)
                    {
                        sim.SpinMill(1.2f); // cối xay nặng hơn: quay chậm, lâu dừng
                        item.Squash = 0.08f;
                    }
                    else if (item.Kind == HomeItem.Sign)
                    {
                        item.Squash = 0.15f;
                        SignTapped?.Invoke(); // thu nhỏ / mở lại dải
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
                    SoundFx.Play(Sfx.ItemDrop);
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
            if (item.Sr.sprite != null)
                item.Shadow.Place(item.Pos.x, floor, Mathf.RoundToInt(item.Sr.sprite.rect.width) + 4, item.Pos.y + hop);
            item.Sr.transform.localScale = new Vector3(sx * s, sy * s, 1f);
            item.Sr.transform.localEulerAngles = new Vector3(0f, 0f, item.Angle);
        }

        // ------------------------------------------------------------------ thức ăn hiếm

        /// <summary>Bấm vào giỏ còn quả: cầm một quả lên (giỏ rỗng thì để TryGrab kéo giỏ).</summary>
        bool TryTakeBerry(Vector2 m)
        {
            if (berryState != BerryState.None || sim.Data.home.rareFood <= 0 || !basket.Sr.enabled) return false;
            if (basket.Dragged || basket.Falling || !Contains(basket.Sr, m, 3f)) return false;
            // Bấm vào quai (phía trên thân giỏ) là dời giỏ, để TryGrab xử lý
            float bodyTop = basket.Sr.bounds.min.y + PixelSprites.BasketBodyHeight * PixelGrid.Scale;
            if (m.y >= bodyTop) return false;
            InputBridge.Consume();
            berryState = BerryState.Dragging;
            berryPos = m;
            HitRegistry.CaptureCount++;
            return true;
        }

        void UpdateBerry(Vector2 m, float dt, float s)
        {
            if (berryState == BerryState.None)
            {
                if (berry.enabled) berry.enabled = false;
                return;
            }
            FramePacer.RequestActive();
            berry.enabled = true;

            if (berryState == BerryState.Dragging)
            {
                berryPos = m + new Vector2(0f, -2f * s); // quả nằm ngay dưới mũi chuột
                if (!InputBridge.Held)
                {
                    HitRegistry.CaptureCount--;
                    var target = PetView.PickAt(m);
                    if (target != null && sim.FeedRare(target.Data))
                    {
                        SoundFx.Play(Sfx.RareEat);
                        berryState = BerryState.None; // thú đã ngoạm quả
                        berry.enabled = false;
                        return;
                    }
                    berryState = BerryState.Returning; // thả trượt: bay về giỏ
                    berryFrom = berryPos;
                    berryT = 0f;
                }
            }
            else
            {
                berryT += dt;
                float k = Mathf.Clamp01(berryT / BerryReturnSeconds);
                var to = new Vector2(basket.Pos.x, basket.Pos.y + 4f * s);
                berryPos = Vector2.Lerp(berryFrom, to, k * k);
                if (k >= 1f)
                {
                    berryState = BerryState.None;
                    berry.enabled = false;
                    basket.Squash = 0.12f;
                    return;
                }
            }
            berry.transform.position = new Vector3(Mathf.Round(berryPos.x), Mathf.Round(berryPos.y), 0f);
            berry.transform.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>Rê chuột lên giỏ: hiện số quả đang có.</summary>
        void UpdateBasketLabel(Vector2 m, float s)
        {
            bool show = berryState == BerryState.None && basket.Sr.enabled && !basket.Dragged && Contains(basket.Sr, m, 3f);
            basketLabelBg.enabled = basketLabelText.enabled = show;
            if (!show) return;
            string label = $"Thức ăn hiếm: {sim.Data.home.rareFood}";
            int u = PixelText.UiScale;
            float w = (PixelText.Measure(label) + 4) * u, h = (PixelText.LineHeight + 1) * u;
            var b = basket.Sr.bounds;
            float x = Mathf.Clamp(Mathf.Round(b.center.x - w / 2f), 0f, Mathf.Max(0f, Screen.width - w));
            float y = Mathf.Round(b.max.y + s);
            basketLabelBg.transform.position = new Vector3(x, y, 0f);
            basketLabelBg.transform.localScale = new Vector3(w, h, 1f);
            basketLabelText.sprite = PixelText.Get(label);
            basketLabelText.transform.position = new Vector3(x + 2 * u, y, 0f);
            basketLabelText.transform.localScale = new Vector3(u, u, 1f);
        }

        /// <summary>Hoàn thành nhiệm vụ: giỏ nảy lên, toả khói và tia lấp lánh (quả mới vào giỏ).</summary>
        void Celebrate(Item item)
        {
            item.HopT = HopSeconds;
            float s = PixelGrid.Scale;
            var fx = new CleanFx { Base = new Vector2(item.Pos.x, item.Pos.y + 2f * s), T = HopTime + ShrinkTime };
            SpawnPoof(fx, s);
            cleanFx.Add(fx);
        }

        /// <summary>Đồ vừa mua ở Cửa hàng: rơi từ trên xuống chỗ đã chọn (quả hiếm thì giỏ nảy lên).</summary>
        public void OnItemBought(string id)
        {
            Item item = id switch
            {
                ShopIds.Ball => ball,
                ShopIds.Pinwheel => pinwheel,
                ShopIds.Bed => bed,
                ShopIds.Mill => mill,
                _ => basket
            };
            if (id == ShopIds.RareFood && basket.Sr.enabled)
            {
                Celebrate(basket); // đã có giỏ: chỉ nảy lên báo có thêm quả
                return;
            }
            var home = sim.Data.home;
            float x = id == ShopIds.Ball ? home.ballX : id == ShopIds.Pinwheel ? home.pinwheelX
                    : id == ShopIds.Bed ? home.bedX : id == ShopIds.Mill ? home.millX : home.basketX;
            item.Sr.enabled = true; // bật trước để SetShown không coi là vừa hiện (sẽ huỷ cú rơi)
            item.Dragged = false;
            item.Falling = true;
            item.Vy = 0f;
            float height = item.Sr.sprite != null ? item.Sr.sprite.rect.height * PixelGrid.Scale : 0f;
            item.Pos = new Vector2(PixelGrid.ToScreen(x), Mathf.Max(GroundView.FloorScreenY, WindowService.BaseHeight - height));
            FramePacer.RequestActive();
        }

        /// <summary>Tiến hoá Alpha: khói và tia lấp lánh toả ra quanh con thú (điểm gốc = chân thú, pixel màn hình).</summary>
        public void CelebrateAt(Vector2 basePos)
        {
            float s = PixelGrid.Scale;
            var fx = new CleanFx { Base = basePos + new Vector2(0f, 4f * s), T = HopTime + ShrinkTime };
            SpawnPoof(fx, s);
            cleanFx.Add(fx);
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

        void SetShown(Item item, bool shown)
        {
            if (item.Sr.enabled == shown) return;
            if (!shown && item.Dragged) HitRegistry.CaptureCount--;
            item.Sr.enabled = shown;
            item.Dragged = item.Falling = false;
            if (!shown) item.Shadow.Visible = false;
        }

        /// <summary>Cánh chong chóng: đổi khung theo tốc độ quay (Core giữ tốc độ, view chỉ vẽ).</summary>
        void UpdatePinwheel(float dt)
        {
            if (!pinwheel.Sr.enabled) return;
            float spin = pinwheel.Dragged ? 0f : sim.PinwheelSpin;
            if (spin > 0f)
            {
                pinwheelRot += spin * PinwheelFramesPerRev * dt;
                FramePacer.RequestActive(); // cánh đang quay: cần khung hình mượt
            }
            pinwheel.Sr.sprite = PixelSprites.Pinwheel(Mathf.FloorToInt(pinwheelRot));
        }

        /// <summary>Cối xay: máng hiện lượng đồ ăn, cánh xen kẽ 2 khung theo tốc độ quay.</summary>
        void UpdateMill(float dt)
        {
            if (!mill.Sr.enabled) return;
            float spin = mill.Dragged ? 0f : sim.MillSpin;
            if (spin > 0f)
            {
                millRot += spin * 8f * dt;
                FramePacer.RequestActive();
            }
            var home = sim.Data.home;
            mill.Sr.sprite = PixelSprites.Mill(Mathf.FloorToInt(millRot), home.millFood, home.bowlCapacity);
        }

        /// <summary>Sự kiện của căn nhà (GameController chuyển tới).</summary>
        public void OnSimEvent(SimEvent e)
        {
            if (e.Type == SimEventType.BallKicked) ball.HopT = HopSeconds;
            if (e.Type == SimEventType.PinwheelSpun) pinwheel.Squash = 0.1f;
            if (e.Type == SimEventType.MillSpun) mill.Squash = 0.06f;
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

        const float TroughHalfWidth = 7.5f; // máng cối xay rộng 15 pixel art

        void UpdatePouring(float dt, float s)
        {
            // Đích đổ: bát nếu túi ở trên bát, không thì máng cối xay
            bool pouring = sack.Dragged && sack.Moved;
            bool overBowl = pouring && Ready(bowl) && IsAbove(bowl.Pos.x, bowl.Pos.y, GameSim.BowlHalfWidth, s);
            float troughX = mill.Pos.x + GameSim.MillTroughOffset * s;
            bool overMill = pouring && !overBowl && Ready(mill) && IsAbove(troughX, mill.Pos.y, TroughHalfWidth, s);
            float targetX = overBowl ? bowl.Pos.x : troughX;
            float targetAngle = overBowl || overMill ? (sack.Pos.x >= targetX ? PourTilt : -PourTilt) : 0f;
            sack.Angle = Mathf.MoveTowards(sack.Angle, targetAngle, 300f * dt);

            if (!(overBowl || overMill) || Mathf.Abs(sack.Angle) < PourTilt * 0.8f)
            {
                pourTimer = 0f;
                return;
            }

            FramePacer.RequestActive();
            if ((pourTimer -= dt) > 0f) return;
            pourTimer = PourInterval;
            // Đầy: túi vẫn nghiêng nhưng không rơi hạt
            if (!sim.AddFood(1, overBowl ? FoodSource.Bowl : FoodSource.Mill)) return;

            // Miệng túi: đỉnh sprite sau khi xoay quanh chân túi
            float h = sack.Sr.sprite.rect.height * s;
            Vector3 mouth = sack.Sr.transform.position + Quaternion.Euler(0f, 0f, sack.Angle) * new Vector3(0f, h, 0f);
            float stopY = (overBowl ? bowl.Pos.y : mill.Pos.y) + 3f * s;
            for (int i = 0; i < 3; i++) SpawnGrain(mouth + new Vector3((i - 1) * s, -i * s, 0f), stopY, targetX, s);
            (overBowl ? bowl : mill).Squash = overBowl ? 0.08f : 0.04f;
        }

        static bool Ready(Item item) => item.Sr.enabled && !item.Dragged && !item.Falling;

        bool IsAbove(float x, float y, float halfWidth, float s)
        {
            float reach = (halfWidth + GameSim.SackHalfWidth + 2f) * s;
            return Mathf.Abs(sack.Pos.x - x) <= reach && sack.Pos.y >= y;
        }

        void SpawnGrain(Vector3 at, float stopY, float targetX, float s)
        {
            var sr = NewSprite("Grain", 5);
            sr.sprite = PixelSprites.White;
            sr.color = GrainColor;
            sr.transform.position = new Vector3(Mathf.Round(at.x), Mathf.Round(at.y), 0f);
            sr.transform.localScale = new Vector3(s, s, 1f);
            grains.Add(new Grain { T = sr.transform, Vy = 0f, StopY = stopY, TargetX = targetX });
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
                // Hạt rơi chéo dần về phía bát / máng
                p.x = Mathf.MoveTowards(p.x, gr.TargetX, 60f * (s / 4f) * dt);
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
            foreach (var item in new[] { ball, pinwheel, sign, basket, sack, bowl, mill, bath, bed })
                if (item.Sr.enabled && Contains(item.Sr, m, 3f)) return true;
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
