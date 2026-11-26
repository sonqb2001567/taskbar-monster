using System;
using TaskbarMonster.Core;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Hiển thị một con thú và nhận thao tác của người chơi lên nó.
    /// Mọi luật chơi nằm trong GameSim (Core); lớp này chỉ vẽ trạng thái và chuyển thao tác thành lệnh:
    ///   - Bấm giữ rồi kéo: nhấc thú (sim.PickUp), thả ra thì rơi xuống (sim.Drop). Thả vào bồn = tắm.
    ///   - Bấm rồi thả ngay: thú nhảy lên.
    ///   - Rê chuột qua lại trên thú (không bấm): xoa đầu (sim.Pet).
    ///   - Bấm vào mộ: nhận trứng mới (sim.ReplaceDead).
    ///   - Chuột phải: mở khung thông tin chi tiết (sự kiện InfoRequested).
    /// </summary>
    [DefaultExecutionOrder(-10)] // xử lý chuột trước bát ăn, phân… nằm phía dưới
    public class PetView : MonoBehaviour
    {
        public enum Mode { Sim, Dragged, Falling }

        const float Gravity = 2400f;   // px/s² ở tỉ lệ 4
        const float JumpSpeed = 520f;
        // Thứ tự vẽ theo dải, từ sau ra trước:
        //   0  thú lớp sau (đi ngang sau mọi đồ đạc)
        //   1–3 đồ đạc (bồn, ổ, cối xay = 1; bát, chong chóng = 2; giỏ, bóng, túi = 3)
        //   4  thú đang dùng một món đồ (ăn, tắm, ngủ trong ổ, chơi) — đè lên món đồ của nó
        //   5  thú lớp trước (đi ngang trước cả đồ lẫn thú đang dùng đồ)
        // Nhờ vậy món đồ và con đang dùng nó luôn là một khối: con đi ngang không chen vào giữa.
        const int FrontOrder = 5, UseOrder = 4, BackOrder = 0;
        static readonly Color BackTint = new Color(0.86f, 0.86f, 0.9f, 1f); // lớp sau tối đi chút cho có chiều sâu

        public PetData Data { get; private set; }
        public Mode CurrentMode { get; private set; }
        public bool Hovered { get; private set; }
        public Bounds VisualBounds => sr.bounds;

        /// <summary>Người chơi chuột phải vào một con thú.</summary>
        public static event Action<PetData> InfoRequested;

        static readonly System.Collections.Generic.Dictionary<string, PetView> Views =
            new System.Collections.Generic.Dictionary<string, PetView>();

        /// <summary>Con thú dưới điểm p (pixel màn hình), ưu tiên con được vẽ trên cùng. Null nếu không có.</summary>
        public static PetView PickAt(Vector2 p)
        {
            PetView best = null;
            foreach (var v in Views.Values)
            {
                if (v == null || v.CurrentMode != Mode.Sim || !v.ContainsPadded(p, 2f)) continue;
                if (best == null || v.sr.sortingOrder > best.sr.sortingOrder) best = v;
            }
            return best;
        }

        /// <summary>Thú đang dùng một món đồ tại chỗ: vẽ ngay trên món đồ đó (dải UseOrder).</summary>
        static bool UsingItem(PetRuntime rt)
        {
            switch (rt.Action)
            {
                case PetAction.Eat:
                case PetAction.EatRare:
                case PetAction.Bathe:
                    return true;
                case PetAction.Sleep:
                    return rt.InBed;
                case PetAction.Beg:
                case PetAction.PlayToy:
                    return rt.Arrived; // đứng ở bát đòi ăn / đang vỗ, đá đồ chơi
                default:
                    return false;
            }
        }

        /// <summary>View đang hiển thị một con thú (null nếu không có).</summary>
        public static PetView Find(PetData pet) =>
            pet != null && Views.TryGetValue(pet.id, out var v) && v != null ? v : null;

        GameSim sim;
        SpriteRenderer sr;
        PetHud hud;
        Vector2 pos;               // pixel màn hình, gốc ở giữa đáy sprite
        Vector2 grabOffset, downPos;
        bool dragMoved;
        float vy, squash, pop;
        float lane;                // 0..1, trượt dần khi thú đổi lớp
        GroundShadow shadow;
        static int nextIndex;
        int index;                 // thứ tự cố định để các con cùng lớp không nhấp nháy đè nhau
        Func<Vector2, bool> hitTest;

        // Nhận diện "xoa đầu": số lần đổi hướng rê chuột trong một khoảng thời gian
        float rubLastX, rubTimer;
        int rubDir, rubReversals;

        float K => PixelGrid.Scale / 4f;

        public static PetView Create(Transform parent, GameSim sim, PetData data)
        {
            var go = new GameObject($"Pet_{data.name}_{data.id.Substring(0, 6)}", typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<PetView>();
            view.Init(sim, data);
            return view;
        }

        void Init(GameSim simulation, PetData data)
        {
            sim = simulation;
            Data = data;
            sr = GetComponent<SpriteRenderer>();
            sr.sortingOrder = 5;
            lane = data.lane;
            index = nextIndex++;
            pos = new Vector2(PixelGrid.ToScreen(data.x), GroundView.LaneScreenY(lane));
            shadow = new GroundShadow(transform.parent, "Shadow_" + data.id.Substring(0, 6));
            hitTest = p => ContainsPadded(p, 4f);
            HitRegistry.Register(hitTest);
            Views[data.id] = this;
            hud = gameObject.AddComponent<PetHud>();
            hud.Init(this, sim);
            UpdateSprite(sim.Runtime(data));
        }

        void OnDestroy()
        {
            shadow?.Destroy();
            if (Data != null && Views.TryGetValue(Data.id, out var v) && v == this) Views.Remove(Data.id);
            HitRegistry.Unregister(hitTest);
            if (CurrentMode == Mode.Dragged) HitRegistry.CaptureCount--;
        }

        public bool ContainsPadded(Vector2 p, float pad)
        {
            var b = sr.bounds; // world = pixel màn hình (xem StripCamera)
            return p.x >= b.min.x - pad && p.x <= b.max.x + pad && p.y >= b.min.y - pad && p.y <= b.max.y + pad;
        }

        /// <summary>Hiệu ứng theo sự kiện của Core (GameController chuyển tới).</summary>
        public void OnSimEvent(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Hatched:
                case SimEventType.Evolved:
                    pop = 0.5f;
                    break;
                case SimEventType.Bathed:
                case SimEventType.Ate:
                case SimEventType.BallKicked:
                    squash = 0.15f;
                    break;
            }
            hud.OnSimEvent(e);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float s = PixelGrid.Scale;
            var rt = sim.Runtime(Data);
            Vector2 mouse = InputBridge.Position;

            UpdateSprite(rt);
            Hovered = ContainsPadded(mouse, 2f);

            if (CurrentMode == Mode.Sim && InputBridge.RightDown && !InputBridge.Consumed && Hovered)
            {
                InputBridge.Consume();
                InfoRequested?.Invoke(Data);
            }

            if (CurrentMode == Mode.Sim && InputBridge.Down && !InputBridge.Consumed && Hovered)
            {
                InputBridge.Consume();
                if (Data.dead)
                {
                    sim.ReplaceDead(Data); // GameController sẽ thay view này bằng view quả trứng mới
                    return;
                }
                sim.PickUp(Data);
                SoundFx.Play(Sfx.PickUp);
                CurrentMode = Mode.Dragged;
                grabOffset = pos - mouse;
                downPos = mouse;
                dragMoved = false;
                HitRegistry.CaptureCount++;
            }

            switch (CurrentMode)
            {
                case Mode.Dragged:
                    pos = mouse + grabOffset;
                    if ((mouse - downPos).sqrMagnitude > 16f) dragMoved = true;
                    if (!InputBridge.Held)
                    {
                        HitRegistry.CaptureCount--;
                        vy = dragMoved ? 0f : JumpSpeed * K; // bấm không kéo = nhảy
                        if (!dragMoved) SoundFx.Play(Sfx.Hop);
                        CurrentMode = Mode.Falling;
                    }
                    break;

                case Mode.Falling:
                    vy -= Gravity * K * dt;
                    pos.y += vy * dt;
                    if (pos.y <= GroundView.FloorScreenY)
                    {
                        pos.y = GroundView.FloorScreenY;
                        squash = 0.25f;
                        CurrentMode = Mode.Sim;
                        sim.Drop(Data, PixelGrid.ToArt(pos.x));
                        if (dragMoved) SoundFx.Play(Sfx.Drop);
                    }
                    break;

                default:
                    lane = Mathf.MoveTowards(lane, Data.lane, dt * 2f); // đổi lớp trong nửa giây
                    pos = new Vector2(PixelGrid.ToScreen(Data.x), GroundView.LaneScreenY(lane));
                    break;
            }
            if (CurrentMode != Mode.Sim) lane = 0f; // đang cầm / rơi: luôn ở trước
            sr.sortingOrder = CurrentMode != Mode.Sim ? FrontOrder
                : UsingItem(rt) ? UseOrder
                : lane > 0.5f ? BackOrder : FrontOrder;
            sr.color = Color.Lerp(Color.white, BackTint, lane);

            // Giữ trong dải
            float halfW = sr.sprite.rect.width * s * 0.5f;
            float floor = CurrentMode == Mode.Sim ? GroundView.LaneScreenY(lane) : GroundView.FloorScreenY;
            // Chỉ trong dải gốc: phần cửa sổ phía trên dành cho khung giao diện
            float maxY = Mathf.Max(floor, WindowService.BaseHeight - sr.sprite.rect.height * s * 1.2f);
            pos.x = Mathf.Clamp(pos.x, halfW, Mathf.Max(halfW, Screen.width - halfW));
            pos.y = Mathf.Clamp(pos.y, floor, maxY);

            UpdatePetting(mouse, dt);

            // Cần khung hình cao: đang kéo/bay, có hiệu ứng, hoặc chuột đang lại gần
            if (CurrentMode != Mode.Sim || squash > 0f || pop > 0f || ContainsPadded(mouse, 120f))
                FramePacer.RequestActive();

            Animate(rt, dt, s);
        }

        /// <summary>Cho thú (thường là trứng mới lấy) rơi từ trên xuống thay vì hiện ra tại chỗ.</summary>
        public void DropIn()
        {
            if (CurrentMode == Mode.Dragged) return;
            pos = new Vector2(PixelGrid.ToScreen(Data.x), WindowService.BaseHeight);
            vy = 0f;
            CurrentMode = Mode.Falling;
            sim.PickUp(Data);
        }

        void UpdateSprite(PetRuntime rt)
        {
            Sprite sprite;
            // Ngáp: nhắm mắt ở đoạn giữa cái ngáp
            bool closed = Data.asleep || (rt.Action == PetAction.Emote && rt.Emote == EmoteKind.Yawn
                                          && rt.Timer < GameSim.EmoteSeconds(EmoteKind.Yawn) - 0.4f && rt.Timer > 0.5f);
            sprite = Data.dead ? PixelSprites.Grave : PixelSprites.Pet(Data.speciesId, Data.stage, closed);
            if (sr.sprite != sprite) sr.sprite = sprite;
        }

        void UpdatePetting(Vector2 mouse, float dt)
        {
            bool canRub = Hovered && CurrentMode == Mode.Sim && !InputBridge.Held && !Data.dead && Data.stage != Stage.Egg;
            if (!canRub)
            {
                rubReversals = 0;
                rubTimer = 0f;
                rubDir = 0;
                rubLastX = mouse.x;
                return;
            }

            rubTimer += dt;
            float dx = mouse.x - rubLastX;
            if (Mathf.Abs(dx) >= 2f * K)
            {
                int d = dx > 0f ? 1 : -1;
                if (rubDir != 0 && d != rubDir) rubReversals++;
                rubDir = d;
                rubLastX = mouse.x;
            }
            if (rubTimer > 1.5f)
            {
                rubTimer = 0f;
                rubReversals = 0;
            }
            if (rubReversals >= 3)
            {
                rubReversals = 0;
                rubTimer = 0f;
                sim.Pet(Data);
            }
        }

        void Animate(PetRuntime rt, float dt, float s)
        {
            float t = Time.time, sx = 1f, sy = 1f, offsetX = 0f, offsetY = 0f, angle = 0f;

            if (CurrentMode == Mode.Dragged) { sy = 1.15f; sx = 0.88f; }
            else if (CurrentMode == Mode.Falling) { sy = 1.08f; sx = 0.94f; }
            else if (!Data.dead && Data.stage == Stage.Egg)
            {
                // Sắp nở thì lắc từng đợt
                double hatch = SpeciesCatalog.Get(Data.speciesId).HatchSeconds;
                if (Data.stageSeconds > hatch * 0.8 && Mathf.Repeat(t, 2f) < 0.5f) angle = Mathf.Sin(t * 30f) * 8f;
            }
            else if (!Data.dead)
            {
                switch (rt.Action)
                {
                    case PetAction.Wander:
                    case PetAction.GoEat:
                    case PetAction.GoSleep:
                    case PetAction.Beg when !rt.Arrived:
                    case PetAction.Hide when !rt.Arrived:
                        sy = 1f + 0.06f * Mathf.Sin(t * 12f);
                        sx = 2f - sy;
                        break;
                    case PetAction.Beg:
                        offsetY = Mathf.Abs(Mathf.Sin(t * 6f)) * 2f * s; // nhún nhảy đòi ăn
                        break;
                    case PetAction.PlayToy when !rt.Arrived && Mathf.Abs(rt.TargetX - Data.x) <= 1.6f:
                        // đứng dưới món đồ chơi đang bị cầm: vươn người ngóng lên
                        sy = 1.08f + 0.04f * Mathf.Sin(t * 4f);
                        sx = 2f - sy;
                        break;
                    case PetAction.PlayToy when rt.Arrived:
                        // vừa đá bóng / vỗ chong chóng: nhảy lên khoái chí
                        offsetY = Mathf.Abs(Mathf.Sin(t * 8f)) * 2f * s;
                        break;
                    case PetAction.PlayToy when !rt.Arrived:
                    case PetAction.Socialize when !rt.Arrived:
                    case PetAction.Flee when !rt.Arrived:
                        // chạy: nhún nhanh và nảy nhẹ
                        sy = 1f + 0.08f * Mathf.Sin(t * 18f);
                        sx = 2f - sy;
                        offsetY = Mathf.Abs(Mathf.Sin(t * 9f)) * 1f * s;
                        break;
                    case PetAction.PlayTogether:
                    {
                        // hai con nhảy lệch nhịp nhau
                        float phase = (Data.id.GetHashCode() & 1) * Mathf.PI * 0.5f;
                        float j = Mathf.Abs(Mathf.Sin(t * 7f + phase));
                        offsetY = j * 3f * s;
                        sy = 1f + 0.1f * (j - 0.5f);
                        sx = 2f - sy;
                        break;
                    }
                    case PetAction.Growl:
                        // xù lên và rung
                        sx = 1.1f;
                        sy = 0.92f;
                        offsetX = Mathf.Sign(Mathf.Sin(t * 60f)) * 0.5f * s;
                        break;
                    case PetAction.Tease when !rt.Arrived:
                        sy = 1f + 0.08f * Mathf.Sin(t * 18f);
                        sx = 2f - sy;
                        offsetY = Mathf.Abs(Mathf.Sin(t * 9f)) * 1f * s;
                        break;
                    case PetAction.Tease:
                    {
                        // nhảy chồm tới chọc rồi lùi lại
                        float k = Mathf.Abs(Mathf.Sin(t * 10f));
                        offsetY = k * 2f * s;
                        offsetX = rt.Dir * k * 1.5f * s;
                        break;
                    }
                    case PetAction.Emote:
                        AnimateEmote(rt, t, s, ref sx, ref sy, ref offsetX, ref offsetY, ref angle);
                        break;
                    case PetAction.Hide when rt.Arrived:
                        // nép mình, run nhẹ
                        sy = 0.8f;
                        sx = 1.12f + 0.02f * Mathf.Sin(t * 25f);
                        break;
                    case PetAction.Eat:
                    case PetAction.EatRare:
                        sy = 1f - 0.12f * Mathf.Abs(Mathf.Sin(t * 10f));
                        sx = 2f - sy;
                        break;
                    case PetAction.Poop:
                        sy = 0.86f;
                        sx = 1.1f + 0.03f * Mathf.Sin(t * 40f);
                        break;
                    case PetAction.Bathe:
                        sx = 1f + 0.05f * Mathf.Sin(t * 30f);
                        break;
                    case PetAction.Sleep:
                        sy = 1f + 0.04f * Mathf.Sin(t * 2f);
                        sx = 2f - sy;
                        if (rt.InBed) offsetY = 3f * s; // nằm trên nệm ổ
                        break;
                    default:
                        sy = 1f + 0.03f * Mathf.Sin(t * 3f);
                        sx = 2f - sy;
                        break;
                }
            }

            if (squash > 0f)
            {
                squash -= dt;
                float k = Mathf.Clamp01(squash / 0.25f) * 0.25f;
                sy -= k;
                sx += k;
            }
            if (pop > 0f)
            {
                pop -= dt;
                float k = Mathf.Sin(Mathf.Clamp01(pop / 0.5f) * Mathf.PI) * 0.3f;
                sx += k;
                sy += k;
            }

            // z cố định theo thứ tự tạo: các con cùng lớp luôn đè nhau theo một thứ tự, không nhấp nháy
            transform.position = new Vector3(Mathf.Round(pos.x + offsetX), Mathf.Round(pos.y + offsetY), -0.001f * (index % 1000));
            transform.localScale = new Vector3(sx * s, sy * s, 1f);
            transform.localEulerAngles = new Vector3(0f, 0f, angle);
            // Bóng nằm ở hàng chân của lớp đang đứng; đang cầm / rơi thì ở chỗ sẽ đáp (lớp trước)
            float foot = CurrentMode == Mode.Sim ? GroundView.LaneScreenY(lane) : GroundView.FloorScreenY;
            shadow.Place(pos.x, foot, Mathf.RoundToInt(sr.sprite.rect.width) + 4, transform.position.y);

            if (rt.Action == PetAction.Emote && rt.Emote == EmoteKind.LookAround)
                sr.flipX = Mathf.Repeat(rt.Timer, 1.2f) < 0.6f; // ngó trái, ngó phải
            else if (rt.Action != PetAction.Held)
                sr.flipX = rt.Dir < 0;
        }

        /// <summary>Hoạt ảnh biểu cảm lúc rảnh. Thời gian lấy theo rt.Timer (đếm ngược) để mỗi lần diễn giống nhau.</summary>
        static void AnimateEmote(PetRuntime rt, float t, float s, ref float sx, ref float sy, ref float offsetX, ref float offsetY, ref float angle)
        {
            float dur = GameSim.EmoteSeconds(rt.Emote);
            float u = Mathf.Clamp01(1f - rt.Timer / dur); // 0 -> 1 trong suốt biểu cảm
            switch (rt.Emote)
            {
                case EmoteKind.Yawn:
                    // vươn cao lên từ từ rồi xẹp xuống
                    float stretch = Mathf.Sin(u * Mathf.PI);
                    sy = 1f + 0.18f * stretch;
                    sx = 1f - 0.08f * stretch;
                    break;
                case EmoteKind.Scratch:
                    // nghiêng người gãi lia lịa
                    angle = 8f + 5f * Mathf.Sin(t * 28f);
                    sy = 0.95f;
                    sx = 1.04f;
                    break;
                case EmoteKind.LookAround:
                    sy = 1f + 0.03f * Mathf.Sin(t * 3f);
                    sx = 2f - sy;
                    break;
                case EmoteKind.Bounce:
                    // ba cú nhún nhảy vui vẻ
                    float hop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f));
                    offsetY = hop * 3f * s;
                    sy = 1f + 0.1f * (hop - 0.5f);
                    sx = 2f - sy;
                    break;
                case EmoteKind.Stomp:
                    // dậm chân hai cái, rung nhẹ
                    float pulse = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f));
                    sy = 1f - 0.14f * pulse;
                    sx = 1f + 0.12f * pulse;
                    offsetX = Mathf.Sign(Mathf.Sin(t * 50f)) * 0.5f * s * pulse;
                    break;
            }
        }
    }
}
