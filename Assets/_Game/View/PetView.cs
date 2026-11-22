using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Thú tạm cho M0: đi qua lại, đứng nghỉ, kéo thả được, click (không kéo) thì nhảy.
    /// M1 sẽ tách logic sang Core (PetSimulation/PetBrain); lớp này chỉ còn phần hiển thị.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class PetView : MonoBehaviour
    {
        enum State { Idle, Walk, Dragged, Airborne }

        [Header("Tính theo pixelScale = 4, tự nhân theo DPI")]
        public float walkSpeed = 30f;   // 30 px/s ở 30 FPS = đúng 1 pixel mỗi frame
        public float gravity = 2400f;
        public float jumpSpeed = 520f;
        public float groundY = 2f;

        SpriteRenderer sr;
        State state;
        float stateTimer, dir = 1f, vy, squash, pixelScale = 4f;
        Vector2 simPos;            // vị trí thật (số thực) dùng cho mô phỏng
        Vector2 grabOffset, downPos;
        bool dragMoved;
        System.Func<Vector2, bool> hitTest;

        float K => pixelScale / 4f; // hệ số quy đổi tốc độ theo kích thước hiển thị

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            float dpiScale = Screen.dpi > 0f ? Screen.dpi / 96f : 1f;
            pixelScale = Mathf.Max(2f, Mathf.Round(4f * dpiScale));
            simPos = transform.position;
            hitTest = Contains;
            HitRegistry.Register(hitTest);
            ChangeState(State.Idle, 1f);
        }

        void OnDestroy()
        {
            HitRegistry.Unregister(hitTest);
            if (state == State.Dragged) HitRegistry.CaptureCount--;
        }

        bool Contains(Vector2 p) => ContainsPadded(p, 4f);

        bool ContainsPadded(Vector2 p, float pad)
        {
            var b = sr.bounds; // world = pixel màn hình (xem StripCamera)
            return p.x >= b.min.x - pad && p.x <= b.max.x + pad
                && p.y >= b.min.y - pad && p.y <= b.max.y + pad;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 pos = simPos;
            Vector2 mouse = InputBridge.Position;

            if (state != State.Dragged && InputBridge.Down && Contains(mouse))
            {
                grabOffset = pos - mouse;
                downPos = mouse;
                dragMoved = false;
                HitRegistry.CaptureCount++;
                ChangeState(State.Dragged, 0f);
            }

            switch (state)
            {
                case State.Dragged:
                    pos = mouse + grabOffset;
                    if ((mouse - downPos).sqrMagnitude > 16f) dragMoved = true;
                    if (!InputBridge.Held)
                    {
                        HitRegistry.CaptureCount--;
                        vy = dragMoved ? 0f : jumpSpeed * K; // click không kéo => nhảy
                        ChangeState(State.Airborne, 0f);
                    }
                    break;

                case State.Airborne:
                    vy -= gravity * K * dt;
                    pos.y += vy * dt;
                    if (pos.y <= groundY)
                    {
                        pos.y = groundY;
                        squash = 0.25f;
                        ChangeState(State.Idle, Random.Range(0.6f, 1.5f));
                    }
                    break;

                case State.Walk:
                    pos.x += dir * walkSpeed * K * dt;
                    if (Tick(dt)) ChangeState(State.Idle, Random.Range(1f, 4f));
                    break;

                case State.Idle:
                    if (Tick(dt))
                    {
                        if (Random.value < 0.4f) dir = -dir;
                        ChangeState(State.Walk, Random.Range(2f, 6f));
                    }
                    break;
            }

            // Cần mượt: đang kéo, đang bay, vừa đáp đất, hoặc chuột đang lại gần (sắp tương tác)
            if (state == State.Dragged || state == State.Airborne || squash > 0f || ContainsPadded(mouse, 120f))
                FramePacer.RequestActive();

            // Giữ thú trong dải (dải có thể đổi kích thước khi taskbar đổi)
            float half = sr.sprite.rect.width * pixelScale * 0.5f;
            float maxY = Mathf.Max(groundY, Screen.height - sr.sprite.rect.height * pixelScale * 1.2f);
            if (pos.x < half) { pos.x = half; dir = 1f; }
            if (pos.x > Screen.width - half) { pos.x = Screen.width - half; dir = -1f; }
            pos.y = Mathf.Clamp(pos.y, groundY, maxY);
            simPos = pos;
            transform.position = RenderPosition(pos);

            Animate(dt);
        }

        void Animate(float dt)
        {
            float sx = 1f, sy = 1f, t = Time.time;
            switch (state)
            {
                case State.Walk: sy = 1f + 0.06f * Mathf.Sin(t * 12f); sx = 2f - sy; break;
                case State.Idle: sy = 1f + 0.03f * Mathf.Sin(t * 3f); sx = 2f - sy; break;
                case State.Dragged: sy = 1.15f; sx = 0.88f; break;
                case State.Airborne: sy = 1.08f; sx = 0.94f; break;
            }
            if (squash > 0f)
            {
                squash -= dt;
                float k = Mathf.Clamp01(squash / 0.25f) * 0.25f;
                sy -= k;
                sx += k;
            }
            transform.localScale = new Vector3(sx * pixelScale, sy * pixelScale, 1f);
            sr.flipX = dir < 0f;
        }

        /// <summary>Làm tròn về pixel màn hình nguyên để sprite lọc Point không bị rung cạnh.</summary>
        static Vector3 RenderPosition(Vector2 p) => new Vector3(Mathf.Round(p.x), Mathf.Round(p.y), 0f);

        bool Tick(float dt)
        {
            stateTimer -= dt;
            return stateTimer <= 0f;
        }

        void ChangeState(State s, float duration)
        {
            state = s;
            stateTimer = duration;
        }
    }
}
