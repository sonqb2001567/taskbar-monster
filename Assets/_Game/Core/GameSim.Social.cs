using System;
using System.Collections.Generic;

namespace TaskbarMonster.Core
{
    public enum RelationKind { Hate, Dislike, Neutral, Friend, BestFriend }

    /// <summary>
    /// Quan hệ giữa các thú trong nhà: thiện cảm (affinity, −100..100) đối xứng giữa hai con.
    /// Bạn bè rủ nhau chơi; con không ưa nhau thì tránh mặt hoặc gầm gừ.
    /// LUẬT CỨNG: trong nhà không bao giờ đánh nhau, không ai mất máu vì quan hệ xấu.
    /// </summary>
    public sealed partial class GameSim
    {
        public const float FriendAffinity = 30f;
        public const float BestFriendAffinity = 70f;
        public const float BestFriendBondSeconds = 3f * 3600f;
        public const float DislikeAffinity = -10f;
        public const float HateAffinity = -50f;

        const float PlayDistance = 7f;       // đứng gần cỡ này thì bắt đầu chơi cùng
        const float PlayTogetherSeconds = 6f;
        const float PlayHappiness = 4f;
        const float PlayHappinessCap = 80f;   // chơi với bạn vui hơn tự chơi, nhưng vẫn cần người chơi để lên 100
        const float PlayAffinity = 3f;        // giảm dần khi đã thân: tình bạn lớn lên trong nhiều ngày
        const float AvoidCooldown = 40f;
        const float AvoidHappinessFloor = 40f; // khó chịu vì "kẻ thù" không bao giờ làm thú buồn quá mức này
        const float GrowlSeconds = 1.2f;
        const float GrowlCooldownMin = 240f;  // ~12 lần gầm gừ mỗi giờ là nhiều nhất
        const float GrowlCooldownMax = 360f;
        const float FleeDistance = 30f;

        bool relationsDirty = true;

        static PersonalityDef Pd(PetData p) => PersonalityCatalog.Get(p.personality);

        public static RelationKind KindOf(Relation r)
        {
            if (r == null) return RelationKind.Neutral;
            if (r.affinity >= BestFriendAffinity && r.bondSeconds >= BestFriendBondSeconds) return RelationKind.BestFriend;
            if (r.affinity >= FriendAffinity) return RelationKind.Friend;
            if (r.affinity <= HateAffinity) return RelationKind.Hate;
            if (r.affinity <= DislikeAffinity) return RelationKind.Dislike;
            return RelationKind.Neutral;
        }

        static bool Social(PetData p) => p != null && !p.dead && p.stage != Stage.Egg;

        PetData FindPet(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var p in Data.pets) if (p.id == id) return p;
            return null;
        }

        /// <summary>Tạo quan hệ cho mọi cặp thú đã nở chưa quen nhau; bỏ quan hệ với thú không còn trong nhà.</summary>
        void EnsureRelations()
        {
            relationsDirty = false;
            var ids = new HashSet<string>();
            foreach (var p in Data.pets) ids.Add(p.id);
            foreach (var p in Data.pets)
                p.relations.RemoveAll(r => !ids.Contains(r.otherId));

            for (int i = 0; i < Data.pets.Count; i++)
            {
                var a = Data.pets[i];
                if (!Social(a)) continue;
                for (int j = i + 1; j < Data.pets.Count; j++)
                {
                    var b = Data.pets[j];
                    if (!Social(b) || a.FindRelation(b.id) != null) continue;
                    // Ấn tượng đầu: hợp tính + tâm trạng lúc gặp + chút ngẫu nhiên
                    float aff = PersonalityCatalog.Compatibility(a.personality, b.personality)
                                + (a.happiness + b.happiness) / 10f - 10f
                                + Lerp(-15f, 15f, (float)rng.NextDouble());
                    aff = Clamp(aff, -100f, 100f);
                    a.relations.Add(new Relation { otherId = b.id, affinity = aff });
                    if (b.FindRelation(a.id) == null) b.relations.Add(new Relation { otherId = a.id, affinity = aff });
                }
            }
        }

        void RemoveRelationsTo(string id)
        {
            foreach (var p in Data.pets) p.relations.RemoveAll(r => r.otherId == id);
        }

        /// <summary>Đổi thiện cảm của cả hai phía cùng lúc để luôn đối xứng.</summary>
        void ChangeAffinity(PetData a, PetData b, float delta)
        {
            var ra = a.FindRelation(b.id);
            var rb = b.FindRelation(a.id);
            if (ra == null || rb == null) return;
            ra.affinity = rb.affinity = Clamp(ra.affinity + delta, -100f, 100f);
        }

        /// <summary>Thời gian làm bạn được cộng dồn (cần cho "bạn thân").</summary>
        void TickRelations(float dt)
        {
            foreach (var p in Data.pets)
            {
                if (!Social(p)) continue;
                foreach (var r in p.relations)
                    if (r.affinity >= FriendAffinity) r.bondSeconds += dt;
            }
        }

        /// <summary>Thú có đang rảnh để chơi cùng không.</summary>
        bool IsAvailableForPlay(PetData q)
        {
            if (!Social(q) || q.asleep || q.needsPoop || HasUrgentNeed(q)) return false;
            var a = Runtime(q).Action;
            return a == PetAction.Idle || a == PetAction.Wander || a == PetAction.Socialize || a == PetAction.Emote;
        }

        /// <summary>Chọn một con để rủ chơi: bạn càng thân càng hay được rủ; người lạ (≥ 0) vẫn có thể làm quen.</summary>
        PetData PickFriend(PetData p)
        {
            if (p.energy < 30f) return null;
            PetData best = null;
            float bestScore = 0f;
            foreach (var r in p.relations)
            {
                if (r.affinity < 0f) continue;
                var q = FindPet(r.otherId);
                if (!IsAvailableForPlay(q)) continue;
                float near = 1f / (1f + Math.Abs(q.x - p.x) / 100f); // bạn ở gần dễ được rủ hơn
                float score = (10f + r.affinity) * near * (0.5f + (float)rng.NextDouble());
                if (score > bestScore) { bestScore = score; best = q; }
            }
            return best;
        }

        /// <summary>Bạn đang đi dạo thì dừng lại, quay về phía con đang tới rủ chơi.</summary>
        void WaitForCaller(PetData friend, PetData caller)
        {
            var frt = Runtime(friend);
            if (frt.Action != PetAction.Wander) return;
            Begin(frt, PetAction.Idle, 6f);
            int dir = Math.Sign(caller.x - friend.x);
            if (dir != 0) frt.Dir = dir;
        }

        void TryStartPlayTogether(PetData p, PetRuntime rt, PetData friend)
        {
            if (!IsAvailableForPlay(friend)) { Begin(rt, PetAction.Idle, 1f); return; }
            var frt = Runtime(friend);
            Begin(rt, PetAction.PlayTogether, PlayTogetherSeconds);
            Begin(frt, PetAction.PlayTogether, PlayTogetherSeconds);
            rt.PartnerId = friend.id;
            frt.PartnerId = p.id;
            // quay mặt vào nhau
            int dir = Math.Sign(friend.x - p.x);
            if (dir == 0) dir = 1;
            rt.Dir = dir;
            frt.Dir = -dir;
        }

        void TickPlayTogether(PetData p, PetRuntime rt, float dt)
        {
            var friend = FindPet(rt.PartnerId);
            var frt = friend != null ? Runtime(friend) : null;
            if (frt == null || frt.Action != PetAction.PlayTogether || frt.PartnerId != p.id)
            {
                Begin(rt, PetAction.Idle, 1f); // bạn bị nhấc đi / bỏ chạy
                return;
            }
            if ((rt.Timer -= dt) > 0f) return;

            // Con nào hết giờ trước thì kết thúc cho cả hai
            foreach (var (pet, prt) in new[] { (p, rt), (friend, frt) })
            {
                if (pet.happiness < PlayHappinessCap)
                    pet.happiness = Math.Min(PlayHappinessCap, pet.happiness + PlayHappiness);
                pet.AddCounter("playedTogether");
                prt.SocialCooldown = Lerp(90f, 180f, (float)rng.NextDouble());
                Begin(prt, PetAction.Idle, Lerp(1f, 3f, (float)rng.NextDouble()));
                Events.Add(new SimEvent(SimEventType.PlayedTogether, pet));
            }
            var rel = p.FindRelation(friend.id);
            float gain = rel == null ? 0f : PlayAffinity * Math.Max(0.15f, 1f - Math.Max(0f, rel.affinity) / 100f);
            ChangeAffinity(p, friend, gain);
        }

        /// <summary>
        /// Con mình không ưa đứng gần: con hung dữ / ghét hẳn thì gầm gừ trước, còn lại lẳng lặng bỏ đi.
        /// Chỉ làm giảm vui vẻ một chút — không bao giờ đánh nhau trong nhà.
        /// </summary>
        void AvoidDisliked(PetData p, PetRuntime rt)
        {
            if (rt.SocialCooldown > 0f || p.stage == Stage.Egg) return;
            var pd = Pd(p);
            PetData nearest = null;
            Relation rel = null;
            float bestD = pd.AvoidRange;
            foreach (var r in p.relations)
            {
                if (r.affinity > DislikeAffinity) continue;
                var q = FindPet(r.otherId);
                if (!Social(q)) continue;
                float d = Math.Abs(q.x - p.x);
                if (d <= bestD) { bestD = d; nearest = q; rel = r; }
            }
            if (nearest == null) return;

            rt.SocialCooldown = AvoidCooldown;
            rt.PartnerId = nearest.id;
            bool wantsToGrowl = rel.affinity <= HateAffinity || pd.Growls;
            if (wantsToGrowl && rt.GrowlCooldown <= 0f)
            {
                rt.GrowlCooldown = Lerp(GrowlCooldownMin, GrowlCooldownMax, (float)rng.NextDouble());
                int dir = Math.Sign(nearest.x - p.x);
                if (dir != 0) rt.Dir = dir;
                Begin(rt, PetAction.Growl, GrowlSeconds);
                Annoy(p, 1f);
                Events.Add(new SimEvent(SimEventType.Growled, p));
            }
            else
                FleeFrom(p, rt, nearest); // vừa gầm gừ xong thì lẳng lặng bỏ đi
        }

        // ------------------------------------------------------------------ giành bát (hung dữ)

        const float ShoveAside = 9f; // bị đẩy ra cách bát bao xa

        bool Friends(PetData a, PetData b) => a.FindRelation(b.id)?.affinity >= FriendAffinity;

        /// <summary>Có con hung dữ (không phải bạn của p) đang ăn ở bát không.</summary>
        bool BowlBullyFor(PetData p)
        {
            foreach (var q in Data.pets)
            {
                if (q == p || !Social(q) || !Pd(q).HogsBowl || Friends(p, q)) continue;
                if (Runtime(q).Action == PetAction.Eat && NearBowl(q)) return true;
            }
            return false;
        }

        bool AnyoneWaitingForBowl()
        {
            foreach (var q in Data.pets)
                if (Social(q) && Runtime(q).Action == PetAction.WaitTurn) return true;
            return false;
        }

        /// <summary>
        /// Con hung dữ bắt đầu ăn: những con đang ăn mà không phải bạn bị đẩy sang bên, đứng chờ.
        /// Phần ăn dở được giữ lại (MealLeft) và ăn nốt khi con hung dữ đi. Không ai bị thương.
        /// </summary>
        void ShoveFromBowl(PetData bully)
        {
            bool shovedAny = false;
            foreach (var q in Data.pets)
            {
                if (q == bully || !Social(q) || Friends(bully, q)) continue;
                var qrt = Runtime(q);
                if (qrt.Action != PetAction.Eat || !NearBowl(q) || qrt.ShoveImmune > 0f) continue;
                qrt.ShoveImmune = 900f;
                qrt.MealLeft = Math.Max(0f, qrt.Timer);
                float side = q.x >= bully.x ? 1f : -1f;
                if (Data.home.bowlX + side * ShoveAside > RoomWidth - Balance.EdgeMargin || Data.home.bowlX + side * ShoveAside < Balance.EdgeMargin)
                    side = -side;
                // lùi sang bên (đi bộ, không dịch chuyển tức thời), rồi đứng chờ
                GoTo(qrt, PetAction.WaitTurn, Data.home.bowlX + side * ShoveAside, q.x);
                Annoy(q, 1f);
                Events.Add(new SimEvent(SimEventType.Shoved, q));
                shovedAny = true;
            }
            if (shovedAny) Events.Add(new SimEvent(SimEventType.Angry, bully));
        }

        // ------------------------------------------------------------------ trêu nhau (nghịch ngợm)

        const float TeaseSeconds = 1.6f;
        const float TeaseRange = 150f;

        /// <summary>Con bị trêu phải đang thức và rảnh; con mình đã không ưa thì không lại gần trêu.</summary>
        bool IsTeasable(PetData q)
        {
            if (!Social(q) || q.asleep) return false;
            var a = Runtime(q).Action;
            return a == PetAction.Idle || a == PetAction.Wander || a == PetAction.Emote || a == PetAction.Hide;
        }

        PetData PickTeaseTarget(PetData p)
        {
            if (p.energy < 30f) return null;
            PetData best = null;
            float bestScore = 0f;
            foreach (var r in p.relations)
            {
                if (r.affinity <= DislikeAffinity) continue;
                var q = FindPet(r.otherId);
                if (!IsTeasable(q) || Math.Abs(q.x - p.x) > TeaseRange) continue;
                float score = (float)rng.NextDouble();
                if (score > bestScore) { bestScore = score; best = q; }
            }
            return best;
        }

        /// <summary>
        /// Nhảy chọc con kia. Bạn bè hoặc con cũng nghịch ngợm thì khoái (tim bay); con khác thì
        /// bực mình một chút, con hung dữ có thể gầm gừ đáp lại. Không bao giờ thành đánh nhau.
        /// </summary>
        void DoTease(PetData p, PetRuntime rt, PetData target)
        {
            int dir = Math.Sign(target.x - p.x);
            if (dir != 0) rt.Dir = dir;
            Begin(rt, PetAction.Tease, TeaseSeconds);
            rt.SocialCooldown = Lerp(60f, 120f, (float)rng.NextDouble());
            p.AddCounter("teased");
            if (p.happiness < PlayHappinessCap) p.happiness = Math.Min(PlayHappinessCap, p.happiness + 2f);

            var trt = Runtime(target);
            var tpd = Pd(target);
            if (Friends(p, target) || tpd.Tease > 0f)
            {
                if (target.happiness < PlayHappinessCap) target.happiness = Math.Min(PlayHappinessCap, target.happiness + 3f);
                ChangeAffinity(p, target, 1f);
                Events.Add(new SimEvent(SimEventType.Delighted, target));
            }
            else
            {
                Annoy(target, 1f);
                ChangeAffinity(p, target, -2f);
                Events.Add(new SimEvent(SimEventType.Teased, target));
                if (tpd.Growls && trt.GrowlCooldown <= 0f)
                {
                    trt.GrowlCooldown = Lerp(GrowlCooldownMin, GrowlCooldownMax, (float)rng.NextDouble());
                    trt.PartnerId = p.id;
                    trt.Dir = -rt.Dir;
                    Begin(trt, PetAction.Growl, GrowlSeconds);
                    Events.Add(new SimEvent(SimEventType.Growled, target));
                }
            }
        }

        static void Annoy(PetData p, float amount)
        {
            if (p.happiness > AvoidHappinessFloor) p.happiness = Math.Max(AvoidHappinessFloor, p.happiness - amount);
        }

        void FleeFrom(PetData p, PetRuntime rt, PetData from)
        {
            if (from == null) { Begin(rt, PetAction.Idle, 1f); return; }
            float lo = Balance.EdgeMargin, hi = Math.Max(lo, RoomWidth - Balance.EdgeMargin);
            int away = p.x >= from.x ? 1 : -1;
            float target = p.x + away * FleeDistance;
            // Bị dồn vào góc thì vòng qua phía bên kia
            if (target < lo || target > hi) target = Clamp(from.x - away * FleeDistance, lo, hi);
            Annoy(p, 0.5f);
            GoTo(rt, PetAction.Flee, target, p.x);
        }
    }
}
