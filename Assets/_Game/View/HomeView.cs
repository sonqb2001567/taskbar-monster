using System;
using System.Collections.Generic;
using TaskbarMonster.Core;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Đồ đạc trong nhà:
    ///   - Bát ăn: bấm nhanh để đổ đầy; bấm giữ rồi kéo để dời chỗ.
    ///   - Bồn tắm: bấm giữ rồi kéo để dời chỗ; thả thú vào bồn để tắm.
    ///   - Phân: bấm để dọn.
    /// Đồ đạc nhấc lên thì đi theo chuột, thả ra thì rơi xuống nền giống thú.
    /// </summary>
    public class HomeView : MonoBehaviour
    {
        const float Gravity = 2400f; // px/s² ở tỉ lệ 4, giống thú

        /// <summary>Một món đồ kéo thả được.</summary>
        sealed class Item
        {
            public HomeItem Kind;
            public SpriteRenderer Sr;
            public Vector2 Pos;          // pixel màn hình, gốc giữa đáy
            public bool Dragged, Falling;
            public Vector2 GrabOffset, DownPos;
            public bool Moved;
            public float Vy, Squash;
        }

        GameSim sim;
        Item bowl, bath;
        readonly Dictionary<int, SpriteRenderer> poops = new Dictionary<int, SpriteRenderer>();
        readonly List<int> stale = new List<int>();
        Func<Vector2, bool> hitTest;

        public static HomeView Create(Transform parent, GameSim sim)
        {
            var go = new GameObject("Home");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<HomeView>();
            view.sim = sim;
            view.bath = view.NewItem(HomeItem.Bath, "Bath", 1);
            view.bowl = view.NewItem(HomeItem.Bowl, "Bowl", 2);
            view.bath.Sr.sprite = PixelSprites.Bath;
            view.hitTest = view.HitAny;
            HitRegistry.Register(view.hitTest);
            return view;
        }

        void OnDestroy()
        {
            HitRegistry.Unregister(hitTest);
            foreach (var item in new[] { bowl, bath })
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

            // Bắt đầu nhấc: thú (order -10) đã nhận cú bấm nếu nó đứng đè lên đồ đạc.
            // Bát vẽ trên bồn nên được ưu tiên khi chồng lên nhau.
            if (InputBridge.Down && !InputBridge.Consumed)
            {
                if (TryGrab(bowl, m) || TryGrab(bath, m)) { }
                else
                {
                    foreach (var kv in poops)
                    {
                        if (!Contains(kv.Value, m, 3f)) continue;
                        InputBridge.Consume();
                        sim.CleanPoop(kv.Key);
                        break;
                    }
                }
            }

            UpdateItem(bowl, home.bowlX, m, dt, s);
            UpdateItem(bath, home.bathX, m, dt, s);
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
                if (item.Moved) item.Pos = m + item.GrabOffset;

                if (!InputBridge.Held)
                {
                    item.Dragged = false;
                    HitRegistry.CaptureCount--;
                    if (item.Moved)
                    {
                        item.Falling = true;
                        item.Vy = 0f;
                    }
                    else if (item.Kind == HomeItem.Bowl)
                    {
                        sim.RefillBowl(); // bấm nhanh vào bát = đổ đầy
                        item.Squash = 0.15f;
                    }
                }
            }
            else if (item.Falling)
            {
                item.Vy -= Gravity * k * dt;
                item.Pos.y += item.Vy * dt;
                if (item.Pos.y <= floor)
                {
                    item.Pos.y = floor;
                    item.Falling = false;
                    item.Squash = 0.2f;
                    sim.PlaceItem(item.Kind, PixelGrid.ToArt(item.Pos.x));
                }
            }
            else
            {
                item.Pos = new Vector2(PixelGrid.ToScreen(simX), floor);
            }

            // Giữ trong dải
            float halfW = item.Sr.sprite != null ? item.Sr.sprite.rect.width * s * 0.5f : 0f;
            float halfH = item.Sr.sprite != null ? item.Sr.sprite.rect.height * s : 0f;
            item.Pos.x = Mathf.Clamp(item.Pos.x, halfW, Mathf.Max(halfW, Screen.width - halfW));
            item.Pos.y = Mathf.Clamp(item.Pos.y, floor, Mathf.Max(floor, Screen.height - halfH));

            float sx = 1f, sy = 1f;
            if (item.Dragged && item.Moved) { sx = 1.05f; sy = 1.05f; }
            if (item.Squash > 0f)
            {
                item.Squash -= dt;
                float q = Mathf.Clamp01(item.Squash / 0.2f) * 0.2f;
                sy -= q;
                sx += q;
            }
            if (item.Dragged || item.Falling || item.Squash > 0f) FramePacer.RequestActive();

            item.Sr.transform.position = new Vector3(Mathf.Round(item.Pos.x), Mathf.Round(item.Pos.y), 0f);
            item.Sr.transform.localScale = new Vector3(sx * s, sy * s, 1f);
        }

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
            if (Contains(bowl.Sr, m, 3f) || Contains(bath.Sr, m, 3f)) return true;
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
