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
    /// </summary>
    [DefaultExecutionOrder(-10)] // xử lý chuột trước bát ăn, phân… nằm phía dưới
    public class PetView : MonoBehaviour
    {
        public enum Mode { Sim, Dragged, Falling }

        const float Gravity = 2400f;   // px/s² ở tỉ lệ 4
        const float JumpSpeed = 520f;

        public PetData Data { get; private set; }
        public Mode CurrentMode { get; private set; }
        public bool Hovered { get; private set; }
        public Bounds VisualBounds => sr.bounds;

        GameSim sim;
        SpriteRenderer sr;
        PetHud hud;
        Vector2 pos;               // pixel màn hình, gốc ở giữa đáy sprite
        Vector2 grabOffset, downPos;
        bool dragMoved;
        float vy, squash, pop;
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
            pos = new Vector2(PixelGrid.ToScreen(data.x), GroundView.FloorScreenY);
            hitTest = p => ContainsPadded(p, 4f);
            HitRegistry.Register(hitTest);
            hud = gameObject.AddComponent<PetHud>();
            hud.Init(this, sim);
            UpdateSprite(sim.Runtime(data));
        }

        void OnDestroy()
        {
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

            if (CurrentMode == Mode.Sim && InputBridge.Down && !InputBridge.Consumed && Hovered)
            {
                InputBridge.Consume();
                if (Data.dead)
                {
                    sim.ReplaceDead(Data); // GameController sẽ thay view này bằng view quả trứng mới
                    return;
                }
                sim.PickUp(Data);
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
                    }
                    break;

                default:
                    pos = new Vector2(PixelGrid.ToScreen(Data.x), GroundView.FloorScreenY);
                    break;
            }

            // Giữ trong dải
            float halfW = sr.sprite.rect.width * s * 0.5f;
            float floor = GroundView.FloorScreenY;
            float maxY = Mathf.Max(floor, Screen.height - sr.sprite.rect.height * s * 1.2f);
            pos.x = Mathf.Clamp(pos.x, halfW, Mathf.Max(halfW, Screen.width - halfW));
            pos.y = Mathf.Clamp(pos.y, floor, maxY);

            UpdatePetting(mouse, dt);

            // Cần khung hình cao: đang kéo/bay, có hiệu ứng, hoặc chuột đang lại gần
            if (CurrentMode != Mode.Sim || squash > 0f || pop > 0f || ContainsPadded(mouse, 120f))
                FramePacer.RequestActive();

            Animate(rt, dt, s);
        }

        void UpdateSprite(PetRuntime rt)
        {
            Sprite sprite;
            if (Data.dead) sprite = PixelSprites.Grave;
            else switch (Data.stage)
            {
                case Stage.Egg: sprite = PixelSprites.Egg; break;
                case Stage.Baby: sprite = PixelSprites.Slime(10, 8, Data.asleep); break;
                case Stage.Teen: sprite = PixelSprites.Slime(13, 11, Data.asleep); break;
                default: sprite = PixelSprites.Slime(16, 14, Data.asleep); break;
            }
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
            float t = Time.time, sx = 1f, sy = 1f, offsetY = 0f, angle = 0f;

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
                    case PetAction.Beg when !rt.Arrived:
                        sy = 1f + 0.06f * Mathf.Sin(t * 12f);
                        sx = 2f - sy;
                        break;
                    case PetAction.Beg:
                        offsetY = Mathf.Abs(Mathf.Sin(t * 6f)) * 2f * s; // nhún nhảy đòi ăn
                        break;
                    case PetAction.Eat:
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

            transform.position = new Vector3(Mathf.Round(pos.x), Mathf.Round(pos.y + offsetY), 0f);
            transform.localScale = new Vector3(sx * s, sy * s, 1f);
            transform.localEulerAngles = new Vector3(0f, 0f, angle);
            if (rt.Action != PetAction.Held) sr.flipX = rt.Dir < 0;
        }
    }
}
