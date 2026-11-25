using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TaskbarMonster.Core.Tests
{
    /// <summary>Test tính cách, quan hệ giữa các thú và quả bóng (M2).</summary>
    public class SocialTests
    {
        const float Hour = 3600f;

        static GameSim NewHome(params string[] personalities)
        {
            var data = GameSim.NewGame(new Random(1));
            data.pets.Clear();
            data.home.bowlFood = data.home.bowlCapacity;
            data.home.ballX = 300f;
            var rng = new Random(2);
            for (int i = 0; i < personalities.Length; i++)
            {
                var p = GameSim.NewEgg(rng, 100f + i * 5f);
                p.stage = Stage.Baby;
                p.name = "Thú " + i;
                p.personality = personalities[i];
                p.hunger = 100f; p.hygiene = 100f; p.happiness = 70f; p.energy = 90f;
                data.pets.Add(p);
            }
            return new GameSim(data, seed: 42) { RoomWidth = 400f };
        }

        static List<SimEvent> Run(GameSim sim, float seconds, float step = 0.1f)
        {
            var all = new List<SimEvent>();
            for (float t = 0; t < seconds; t += step)
            {
                sim.Tick(step);
                all.AddRange(sim.Events);
                sim.Events.Clear();
            }
            return all;
        }

        static void SetAffinity(PetData a, PetData b, float v)
        {
            a.FindRelation(b.id).affinity = v;
            b.FindRelation(a.id).affinity = v;
        }

        [Test]
        public void LazyPet_GoesToSleepEarlierThanOthers()
        {
            var lazy = NewHome("lazy");
            var friendly = NewHome("friendly");
            lazy.Data.pets[0].energy = 38f;
            friendly.Data.pets[0].energy = 38f;

            Run(lazy, 3f);
            Run(friendly, 3f);

            Assert.That(lazy.Data.pets[0].asleep, "lười biếng phải đi ngủ ở 38 năng lượng");
            Assert.That(!friendly.Data.pets[0].asleep, "thân thiện còn thức ở 38 năng lượng");
        }

        [Test]
        public void AggressivePet_HatesBeingPickedUp_PlayfulLovesIt()
        {
            var sim = NewHome("aggressive", "playful");
            var angry = sim.Data.pets[0];
            var happy = sim.Data.pets[1];

            sim.PickUp(angry);
            sim.PickUp(happy);

            Assert.That(angry.happiness, Is.LessThan(70f));
            Assert.That(happy.happiness, Is.GreaterThan(70f));
            Assert.That(sim.Events.Any(e => e.Type == SimEventType.Angry && e.Pet == angry));
            Assert.That(sim.Events.Any(e => e.Type == SimEventType.Delighted && e.Pet == happy));
        }

        [Test]
        public void ShyPet_IsStartledAtFirst_ThenEnjoysPettingMoreThanUsual()
        {
            var sim = NewHome("shy");
            var p = sim.Data.pets[0];
            var shy = PersonalityCatalog.Get("shy");

            for (int i = 0; i < shy.StartleUntilPets; i++)
            {
                float before = p.happiness;
                sim.Pet(p);
                Assert.That(sim.Events.Last().Type, Is.EqualTo(SimEventType.Startled));
                Assert.That(p.happiness - before, Is.LessThan(Balance.PetHappiness));
                Run(sim, Balance.PetCooldownSeconds + 1f, 1f);
            }
            p.happiness = 50f;
            sim.Pet(p);
            Assert.That(sim.Events.Last().Type, Is.EqualTo(SimEventType.Petted));
            Assert.That(p.happiness - 50f, Is.GreaterThan(Balance.PetHappiness));
        }

        [Test]
        public void Relations_ExistForEveryPair_AndAreSymmetric()
        {
            var sim = NewHome("shy", "playful", "friendly", "aggressive", "lazy");
            Run(sim, 1f);
            var pets = sim.Data.pets;
            foreach (var a in pets)
            foreach (var b in pets)
            {
                if (a == b) continue;
                var ab = a.FindRelation(b.id);
                var ba = b.FindRelation(a.id);
                Assert.That(ab != null && ba != null, "thiếu quan hệ");
                Assert.That(ab.affinity, Is.EqualTo(ba.affinity).Within(0.001f));
            }
        }

        [Test]
        public void EggsHaveNoRelations_UntilTheyHatch()
        {
            var sim = NewHome("friendly");
            var egg = sim.AddEgg(200f);
            Run(sim, 1f);
            Assert.That(egg.relations.Count, Is.EqualTo(0));
            Run(sim, (float)SpeciesCatalog.Slime.HatchSeconds + 5f, 1f);
            Assert.That(egg.FindRelation(sim.Data.pets[0].id) != null);
        }

        [Test]
        public void Friends_PlayTogether_GainHappinessAndAffinity()
        {
            var sim = NewHome("friendly", "friendly");
            var a = sim.Data.pets[0];
            var b = sim.Data.pets[1];
            Run(sim, 0.1f);
            SetAffinity(a, b, 40f);

            var events = Run(sim, 180f);

            Assert.That(events.Count(e => e.Type == SimEventType.PlayedTogether), Is.GreaterThan(0));
            Assert.That(a.FindRelation(b.id).affinity, Is.GreaterThan(40f));
            Assert.That(a.FindRelation(b.id).affinity, Is.EqualTo(b.FindRelation(a.id).affinity).Within(0.001f));
        }

        [Test]
        public void BestFriend_NeedsHighAffinityAndTimeTogether()
        {
            var r = new Relation { affinity = 80f, bondSeconds = 0f };
            Assert.That(GameSim.KindOf(r), Is.EqualTo(RelationKind.Friend));
            r.bondSeconds = GameSim.BestFriendBondSeconds;
            Assert.That(GameSim.KindOf(r), Is.EqualTo(RelationKind.BestFriend));
            Assert.That(GameSim.KindOf(new Relation { affinity = -20f }), Is.EqualTo(RelationKind.Dislike));
            Assert.That(GameSim.KindOf(new Relation { affinity = -60f }), Is.EqualTo(RelationKind.Hate));
        }

        [Test]
        public void Enemies_GrowlOrWalkAway_ButNeverFight()
        {
            var sim = NewHome("aggressive", "shy");
            var a = sim.Data.pets[0];
            var b = sim.Data.pets[1];
            Run(sim, 0.1f);
            SetAffinity(a, b, -80f);
            a.health = b.health = 100f;

            var events = Run(sim, 900f);

            Assert.That(events.Any(e => e.Type == SimEventType.Growled && e.Pet == a), "con hung dữ phải gầm gừ");
            Assert.That(!events.Any(e => e.Type == SimEventType.PlayedTogether), "kẻ thù không chơi cùng nhau");
            Assert.That(sim.Runtime(b).Action != PetAction.PlayTogether);
            Assert.That(a.health, Is.EqualTo(100f).Within(0.01f));
            Assert.That(b.health, Is.EqualTo(100f).Within(0.01f));
        }

        [Test]
        public void AggressivePet_GrowlsAtMostAboutTwelveTimesPerHour()
        {
            var sim = NewHome("aggressive", "shy", "playful", "friendly", "lazy", "aggressive");
            Run(sim, 0.1f);
            foreach (var a in sim.Data.pets)
            foreach (var b in sim.Data.pets)
                if (a != b) a.FindRelation(b.id).affinity = -90f;

            var events = new List<SimEvent>();
            for (int minute = 0; minute < 120; minute++)
            {
                events.AddRange(Run(sim, 60f, 0.25f));
                if (sim.Data.home.bowlFood == 0) sim.AddFood(sim.Data.home.bowlCapacity);
                foreach (var poop in sim.Data.home.poops.ToArray()) sim.CleanPoop(poop.id);
            }

            foreach (var p in sim.Data.pets)
            {
                int growls = events.Count(e => e.Type == SimEventType.Growled && e.Pet == p);
                Assert.That(growls / 2f, Is.LessThanOrEqualTo(15f), p.name + " gầm gừ quá nhiều");
            }
            var first = sim.Data.pets[0];
            Assert.That(events.Count(e => e.Type == SimEventType.Growled && e.Pet == first), Is.GreaterThan(0));
        }

        [Test]
        public void ReplacingDeadPet_RemovesItsRelations()
        {
            var sim = NewHome("friendly", "lazy");
            var a = sim.Data.pets[0];
            var b = sim.Data.pets[1];
            Run(sim, 0.1f);
            b.health = 0.01f;
            b.hunger = 0f;
            Run(sim, 60f);
            Assert.That(b.dead);
            sim.ReplaceDead(b);
            Assert.That(a.FindRelation(b.id) == null);
        }

        [Test]
        public void ThrownBall_RollsSlowsDownAndBouncesOffWalls()
        {
            var sim = NewHome();
            sim.ThrowBall(380f, 80f);
            Run(sim, 0.5f, 0.05f);
            Assert.That(sim.BallVx, Is.LessThan(0f), "bóng phải nảy lại từ mép phải");
            Run(sim, 10f, 0.05f);
            Assert.That(sim.BallVx, Is.EqualTo(0f));
            Assert.That(sim.Data.home.ballX, Is.LessThan(400f - GameSim.BallHalfWidth + 0.01f));
        }

        [Test]
        public void HeldBall_IsIgnored_PlayfulPetKicksItWhenDown()
        {
            var sim = NewHome("playful");
            var p = sim.Data.pets[0];
            sim.HoldItem(HomeItem.Ball, true);
            var events = Run(sim, 60f);
            Assert.That(!events.Any(e => e.Type == SimEventType.BallKicked));

            sim.PlaceItem(HomeItem.Ball, 140f);
            events = Run(sim, 300f);
            Assert.That(events.Count(e => e.Type == SimEventType.BallKicked && e.Pet == p), Is.GreaterThan(0));
        }

        [Test]
        public void CrowdedHomeOfEnemies_RunsForHours_WithoutAnyoneGettingHurt()
        {
            var names = new[] { "aggressive", "aggressive", "shy", "playful", "lazy", "friendly" };
            var sim = NewHome(names.Concat(names).ToArray());
            Run(sim, 0.1f);
            foreach (var a in sim.Data.pets)
            foreach (var b in sim.Data.pets)
                if (a != b) a.FindRelation(b.id).affinity = -90f;

            for (int minute = 0; minute < 180; minute++)
            {
                Run(sim, 60f, 0.25f);
                if (sim.Data.home.bowlFood == 0) sim.AddFood(sim.Data.home.bowlCapacity);
                foreach (var poop in sim.Data.home.poops.ToArray()) sim.CleanPoop(poop.id);
            }

            foreach (var p in sim.Data.pets)
            {
                Assert.That(!p.dead);
                Assert.That(p.health, Is.GreaterThan(95f));
            }
        }
    }
}
