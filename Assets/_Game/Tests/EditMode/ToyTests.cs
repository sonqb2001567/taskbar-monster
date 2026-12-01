using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TaskbarMonster.Core.Tests
{
    /// <summary>Test đợt đồ chơi và đồ trong nhà (M3): tìm đồ chơi, chong chóng, khay, ổ ngủ, bát.</summary>
    public class ToyTests
    {
        static GameSim NewHome(params string[] personalities)
        {
            var data = GameSim.NewGame(new Random(1));
            data.pets.Clear();
            data.home.bowlFood = data.home.bowlCapacity;
            var rng = new Random(2);
            for (int i = 0; i < personalities.Length; i++)
            {
                var p = GameSim.NewEgg(rng, 150f + i * 5f);
                p.stage = Stage.Baby;
                p.name = "Thú " + i;
                p.personality = personalities[i];
                p.hunger = 100f; p.hygiene = 100f; p.happiness = 50f; p.energy = 90f;
                data.pets.Add(p);
            }
            var sim = new GameSim(data, seed: 42) { RoomWidth = 400f };
            sim.DebugOwnEverything(); // các test đồ chơi cần đủ đồ (nhà mới chỉ có bát, túi, bồn)
            return sim;
        }

        static List<SimEvent> Run(GameSim sim, float seconds, float step = 0.25f)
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

        /// <summary>Cho thú bắt đầu một lượt tìm đúng món đồ (qua Think, chờ tới khi nó chọn chơi món đó).</summary>
        static PetRuntime WaitUntilSearching(GameSim sim, PetData p, ToyKind k, float maxSeconds = 1800f)
        {
            var rt = sim.Runtime(p);
            for (float t = 0; t < maxSeconds; t += 0.25f)
            {
                sim.Tick(0.25f);
                sim.Events.Clear();
                if (rt.Action == PetAction.PlayToy && rt.ToyTarget == k && !rt.Arrived) return rt;
            }
            Assert.Fail("thú không chọn chơi " + k);
            return rt;
        }

        [Test]
        public void PetsPlayWithBothToys_PinwheelSpinsAndSlowsDown()
        {
            var sim = NewHome("playful");
            var events = Run(sim, 1800f);
            Assert.That(events.Any(e => e.Type == SimEventType.BallKicked), "có đá bóng");
            Assert.That(events.Any(e => e.Type == SimEventType.PinwheelSpun), "có vỗ chong chóng");

            sim.Data.home.pinwheelStored = false;
            sim.SpinPinwheel(3f);
            float before = sim.PinwheelSpin;
            sim.HoldItem(HomeItem.Ball, true); // giữ bóng để thú không chạy linh tinh ảnh hưởng
            sim.Tick(1f);
            Assert.That(sim.PinwheelSpin, Is.LessThan(before));
            Run(sim, 20f);
            Assert.That(sim.PinwheelSpin, Is.LessThan(0.3f));
        }

        [Test]
        public void StoredToys_AreNeverChosen()
        {
            var sim = NewHome("playful");
            sim.SetToyStored(ToyKind.Pinwheel, true);
            var events = Run(sim, 1800f);
            Assert.That(!events.Any(e => e.Type == SimEventType.PinwheelSpun));
            Assert.That(events.Any(e => e.Type == SimEventType.BallKicked));

            sim.SetToyStored(ToyKind.Ball, true);
            sim.SetToyStored(ToyKind.Mill, true);
            events = Run(sim, 1800f);
            Assert.That(!events.Any(e => e.Type == SimEventType.BallKicked || e.Type == SimEventType.PinwheelSpun
                                         || e.Type == SimEventType.MillSpun),
                "cất hết đồ chơi thì thú không chơi đồ chơi");
        }

        [Test]
        public void HeldToy_PetFollowsUnderneath_ThenGivesUpAfterFiveMinutes()
        {
            var sim = NewHome("playful");
            sim.SetToyStored(ToyKind.Pinwheel, true);
            var p = sim.Data.pets[0];
            var rt = WaitUntilSearching(sim, p, ToyKind.Ball);

            sim.HoldItem(HomeItem.Ball, true);
            sim.SetHeldToyX(HomeItem.Ball, 300f);
            Run(sim, 60f);
            Assert.That(rt.Action, Is.EqualTo(PetAction.PlayToy), "vẫn đang tìm, chưa bỏ");
            Assert.That(Math.Abs(p.x - 300f), Is.LessThan(2f), "đứng ngay dưới chỗ đang cầm bóng");

            var events = Run(sim, Balance.ToySearchGiveUpSeconds);
            Assert.That(events.Any(e => e.Type == SimEventType.ToyGivenUp && e.Pet == p), "quá 5 phút thì bỏ cuộc");
        }

        [Test]
        public void PickedUpPet_KeepsLookingForItsToy_EvenAfterABath()
        {
            var sim = NewHome("playful");
            sim.SetToyStored(ToyKind.Ball, true);
            var p = sim.Data.pets[0];
            var rt = WaitUntilSearching(sim, p, ToyKind.Pinwheel);
            sim.Data.home.pinwheelX = 350f; // đặt xa để chắc chắn chưa tới nơi

            sim.PickUp(p);
            sim.Drop(p, 200f);
            Assert.That(rt.Action, Is.EqualTo(PetAction.PlayToy), "thả xuống: tìm tiếp");
            Assert.That(rt.ToyTarget, Is.EqualTo(ToyKind.Pinwheel));

            sim.PickUp(p);
            sim.Drop(p, sim.Data.home.bathX);
            Assert.That(rt.Action, Is.EqualTo(PetAction.Bathe));
            Run(sim, Balance.BatheSeconds + 0.5f);
            Assert.That(rt.Action, Is.EqualTo(PetAction.PlayToy), "tắm xong: tìm tiếp");
            Assert.That(rt.ToyTarget, Is.EqualTo(ToyKind.Pinwheel));
        }

        [Test]
        public void UrgentHunger_InterruptsToySearch()
        {
            var sim = NewHome("playful");
            var p = sim.Data.pets[0];
            var rt = WaitUntilSearching(sim, p, ToyKind.Ball);
            sim.HoldItem(HomeItem.Ball, true); // giữ bóng để thú cứ đứng chờ
            p.hunger = 30f;
            Run(sim, 5f);
            Assert.That(rt.Action == PetAction.GoEat || rt.Action == PetAction.Eat, "đói thì bỏ chơi đi ăn");
            Assert.That(!rt.ResumeToy);
        }

        [Test]
        public void TiredPets_SleepInBed_ShorterAndHappier_ThirdOneSleepsOnTheGround()
        {
            var sim = NewHome("friendly", "friendly", "friendly");
            sim.SetToyStored(ToyKind.Ball, true);
            sim.SetToyStored(ToyKind.Pinwheel, true);
            foreach (var p in sim.Data.pets) { p.energy = 10f; p.happiness = 50f; }
            for (int i = 0; i < 400; i++)
            {
                sim.Tick(0.5f);
                sim.Events.Clear();
                if (sim.Data.pets.All(p => p.asleep)) break;
            }
            Assert.That(sim.Data.pets.All(p => p.asleep));
            int inBed = sim.Data.pets.Count(p => sim.Runtime(p).InBed);
            Assert.That(inBed, Is.EqualTo(Balance.BedSlots));

            var bedPet = sim.Data.pets.First(p => sim.Runtime(p).InBed);
            var groundPet = sim.Data.pets.First(p => !sim.Runtime(p).InBed);
            Assert.That(sim.Runtime(bedPet).Timer, Is.LessThanOrEqualTo(Balance.SleepMaxSeconds * Balance.BedSleepFactor + 1f));
            float t = 0f;
            while (bedPet.asleep && t < Balance.SleepMaxSeconds) { sim.Tick(1f); sim.Events.Clear(); t += 1f; }
            Assert.That(!bedPet.asleep);
            Assert.That(bedPet.happiness, Is.GreaterThan(50f), "ngủ ổ dậy vui hơn");
            Assert.That(groundPet.x, Is.Not.EqualTo(bedPet.x));
        }

        [Test]
        public void LiftingBed_DropsSleepersOut_ButTheyKeepSleeping()
        {
            var sim = NewHome("friendly");
            var p = sim.Data.pets[0];
            p.energy = 10f;
            for (int i = 0; i < 400 && !p.asleep; i++) { sim.Tick(0.5f); sim.Events.Clear(); }
            Assert.That(sim.Runtime(p).InBed);
            sim.HoldItem(HomeItem.Bed, true);
            sim.Tick(0.5f);
            Assert.That(p.asleep && !sim.Runtime(p).InBed);
        }

        [Test]
        public void Mill_IsASecondFeeder_PetsGoToTheNearestFood()
        {
            var sim = NewHome("friendly");
            var p = sim.Data.pets[0];
            var home = sim.Data.home;
            home.bowlFood = 0;
            home.bowlX = 20f;
            home.millX = 200f;
            Assert.That(sim.AddFood(3, FoodSource.Mill));
            Assert.That(home.millFood, Is.EqualTo(3));

            p.x = 100f;
            p.hunger = 50f;
            Run(sim, 60f);
            Assert.That(home.millFood, Is.EqualTo(2), "bát rỗng: ăn ở máng cối xay");
            Assert.That(Math.Abs(p.x - sim.FoodX(FoodSource.Mill)), Is.LessThan(2f));
        }

        [Test]
        public void HungryPet_PicksTheCloserFoodSource()
        {
            var sim = NewHome("friendly");
            var p = sim.Data.pets[0];
            var home = sim.Data.home;
            home.bowlX = 20f;
            home.millX = 300f;
            home.bowlFood = 3;
            sim.AddFood(3, FoodSource.Mill);
            p.x = 280f;
            p.hunger = 50f;
            Run(sim, 30f);
            Assert.That(home.millFood, Is.EqualTo(2), "cối xay gần hơn");
            Assert.That(home.bowlFood, Is.EqualTo(3));
        }

        [Test]
        public void StoredMill_KeepsItsFood_ButNobodyEatsThere()
        {
            var sim = NewHome("friendly");
            var p = sim.Data.pets[0];
            var home = sim.Data.home;
            home.bowlFood = 0;
            sim.AddFood(4, FoodSource.Mill);
            sim.SetToyStored(ToyKind.Mill, true);
            p.hunger = 30f;
            Run(sim, 60f);
            Assert.That(home.millFood, Is.EqualTo(4), "cối xay cất trong khay: không ai ăn, đồ ăn vẫn còn");
            Assert.That(sim.Runtime(p).Action, Is.EqualTo(PetAction.Beg));

            sim.SetToyStored(ToyKind.Mill, false);
            Run(sim, 120f);
            Assert.That(home.millFood, Is.EqualTo(3), "lấy ra sân: thú tới ăn");
        }

        [Test]
        public void PetsSpinTheMillWhenPlaying()
        {
            var sim = NewHome("playful");
            sim.SetToyStored(ToyKind.Ball, true);
            sim.SetToyStored(ToyKind.Pinwheel, true);
            var events = Run(sim, 1800f);
            Assert.That(events.Any(e => e.Type == SimEventType.MillSpun));
            sim.SpinMill(1f);
            float s0 = sim.MillSpin;
            sim.Tick(1f);
            Assert.That(sim.MillSpin, Is.LessThan(s0));
        }

        [Test]
        public void BowlGrowsWithNumberOfPets()
        {
            var sim = NewHome("friendly", "lazy");
            sim.Tick(0.1f);
            Assert.That(sim.Data.home.bowlCapacity, Is.EqualTo(Balance.BowlCapacity));
            var big = NewHome(Enumerable.Repeat("friendly", 10).ToArray());
            big.Tick(0.1f);
            Assert.That(big.Data.home.bowlCapacity, Is.EqualTo(10));
            var full = NewHome(Enumerable.Repeat("friendly", 12).ToArray());
            full.Tick(0.1f);
            Assert.That(full.Data.home.bowlCapacity, Is.EqualTo(Balance.BowlCapacityMax));
        }
    }
}
