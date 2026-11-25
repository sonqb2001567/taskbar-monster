using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TaskbarMonster.Core.Tests
{
    /// <summary>Test đợt 3 của M2: lớp chiều sâu, chọn việc, biểu cảm, giành bát, trêu nhau, ghét tắm.</summary>
    public class BehaviourTests
    {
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

        [Test]
        public void PetsUseBothLanes_AndEatOnTheFrontLane()
        {
            var sim = NewHome("friendly", "playful", "aggressive");
            var lanes = new HashSet<int>();
            for (int i = 0; i < 1200; i++)
            {
                sim.Tick(0.5f);
                sim.Events.Clear();
                foreach (var p in sim.Data.pets)
                {
                    lanes.Add(p.lane);
                    if (sim.Runtime(p).Action == PetAction.Eat) Assert.That(p.lane, Is.EqualTo(0));
                }
            }
            Assert.That(lanes.Count, Is.EqualTo(2));
        }

        [Test]
        public void IdlePets_ShowPersonalityEmotes()
        {
            var lazy = NewHome("lazy");
            var aggressive = NewHome("aggressive");
            var seenLazy = new List<EmoteKind>();
            var seenAggr = new List<EmoteKind>();
            for (int i = 0; i < 6000; i++)
            {
                lazy.Tick(0.25f);
                aggressive.Tick(0.25f);
                lazy.Events.Clear();
                aggressive.Events.Clear();
                var a = lazy.Runtime(lazy.Data.pets[0]);
                var b = aggressive.Runtime(aggressive.Data.pets[0]);
                if (a.Action == PetAction.Emote && a.Timer > GameSim.EmoteSeconds(a.Emote) - 0.3f) seenLazy.Add(a.Emote);
                if (b.Action == PetAction.Emote && b.Timer > GameSim.EmoteSeconds(b.Emote) - 0.3f) seenAggr.Add(b.Emote);
            }
            Assert.That(seenLazy.Count, Is.GreaterThan(0));
            Assert.That(seenAggr.Count, Is.GreaterThan(0));
            Assert.That(seenLazy.Count(e => e == EmoteKind.Yawn), Is.GreaterThan(seenLazy.Count / 2), "lười biếng chủ yếu ngáp");
            Assert.That(seenAggr.Count(e => e == EmoteKind.Stomp), Is.GreaterThan(seenAggr.Count / 2), "hung dữ chủ yếu dậm chân");
            Assert.That(!seenAggr.Contains(EmoteKind.Bounce));
        }

        [Test]
        public void IdleChoices_Vary_ButHungerStillWins()
        {
            var sim = NewHome("friendly");
            var p = sim.Data.pets[0];
            var seen = new HashSet<PetAction>();
            for (int i = 0; i < 7200; i++)
            {
                sim.Tick(0.25f);
                sim.Events.Clear();
                seen.Add(sim.Runtime(p).Action);
            }
            int leisureKinds = seen.Count(k => k == PetAction.Wander || k == PetAction.Idle || k == PetAction.Emote || k == PetAction.PlayToy);
            Assert.That(leisureKinds, Is.GreaterThanOrEqualTo(3), "rảnh thì làm nhiều việc khác nhau");

            p.hunger = 50f;
            Run(sim, 120f);
            var a = sim.Runtime(p).Action;
            Assert.That(a == PetAction.Eat || a == PetAction.GoEat || p.hunger > 50f, "đói thì đi ăn, không mải chơi");
        }

        [Test]
        public void AggressivePet_ShovesNonFriendFromBowl_WhoFinishesMealLater()
        {
            var sim = NewHome("friendly", "aggressive");
            var victim = sim.Data.pets[0];
            var bully = sim.Data.pets[1];
            Run(sim, 0.1f);
            victim.FindRelation(bully.id).affinity = bully.FindRelation(victim.id).affinity = 0f;

            // con thân thiện đang ăn dở
            victim.hunger = 50f;
            victim.x = sim.Data.home.bowlX;
            var vrt = sim.Runtime(victim);
            for (int i = 0; i < 300 && vrt.Action != PetAction.Eat; i++) { sim.Tick(0.1f); sim.Events.Clear(); }
            Assert.That(vrt.Action, Is.EqualTo(PetAction.Eat));
            Run(sim, 60f);

            // con hung dữ tới ăn
            bully.hunger = 50f;
            bully.x = sim.Data.home.bowlX;
            var events = new List<SimEvent>();
            var brt = sim.Runtime(bully);
            for (int i = 0; i < 300 && brt.Action != PetAction.Eat; i++) { sim.Tick(0.1f); events.AddRange(sim.Events); sim.Events.Clear(); }
            events.AddRange(Run(sim, 5f));

            Assert.That(events.Any(e => e.Type == SimEventType.Shoved && e.Pet == victim), "bị đẩy khỏi bát");
            Assert.That(vrt.MealLeft, Is.GreaterThan(0f));
            Assert.That(vrt.Action, Is.EqualTo(PetAction.WaitTurn));

            // con hung dữ ăn xong rồi đi; con kia quay lại ăn nốt phần dở
            events = Run(sim, 3 * Balance.EatSeconds, 0.5f);
            Assert.That(events.Any(e => e.Type == SimEventType.Ate && e.Pet == victim), "ăn nốt bữa dở");
            Assert.That(victim.health, Is.EqualTo(100f).Within(0.01f));
        }

        [Test]
        public void AggressivePet_SharesBowlWithFriends()
        {
            var sim = NewHome("friendly", "aggressive");
            var friend = sim.Data.pets[0];
            var bully = sim.Data.pets[1];
            Run(sim, 0.1f);
            friend.FindRelation(bully.id).affinity = bully.FindRelation(friend.id).affinity = 60f;
            friend.hunger = bully.hunger = 50f;
            friend.x = bully.x = sim.Data.home.bowlX;
            var events = Run(sim, 20f);
            Assert.That(!events.Any(e => e.Type == SimEventType.Shoved));
        }

        [Test]
        public void PlayfulPet_TeasesOthers_FriendsEnjoyIt_NobodyGetsHurt()
        {
            var sim = NewHome("playful", "friendly", "lazy");
            var joker = sim.Data.pets[0];
            var friend = sim.Data.pets[1];
            var other = sim.Data.pets[2];
            Run(sim, 0.1f);
            joker.FindRelation(friend.id).affinity = friend.FindRelation(joker.id).affinity = 50f;
            joker.FindRelation(other.id).affinity = other.FindRelation(joker.id).affinity = 0f;
            sim.HoldItem(HomeItem.Ball, true); // không có bóng để chơi: dễ thấy trêu nhau hơn

            var events = Run(sim, 3600f, 0.25f);
            Assert.That(joker.GetCounter("teased"), Is.GreaterThan(0));
            Assert.That(!events.Any(e => e.Type == SimEventType.Teased && e.Pet == friend), "bạn bè không bực");
            Assert.That(friend.health, Is.EqualTo(100f).Within(0.01f));
            Assert.That(other.health, Is.EqualTo(100f).Within(0.01f));
        }

        [Test]
        public void ShyPet_GetsCleanButSulksInBath()
        {
            var sim = NewHome("shy", "friendly");
            var shy = sim.Data.pets[0];
            var ok = sim.Data.pets[1];
            shy.hygiene = ok.hygiene = 20f;
            shy.happiness = ok.happiness = 60f;
            sim.PickUp(shy);
            sim.Drop(shy, sim.Data.home.bathX);
            sim.PickUp(ok);
            sim.Drop(ok, sim.Data.home.bathX);
            var events = Run(sim, Balance.BatheSeconds + 0.5f);
            Assert.That(shy.hygiene, Is.EqualTo(100f).Within(1f));
            Assert.That(ok.hygiene, Is.EqualTo(100f).Within(1f));
            Assert.That(shy.happiness, Is.LessThan(ok.happiness - 2f), "nhút nhát dỗi hơn hẳn con thường");
            Assert.That(events.Any(e => e.Type == SimEventType.Sulked && e.Pet == shy));
        }
    }
}
