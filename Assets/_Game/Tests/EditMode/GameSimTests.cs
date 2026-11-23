using System;
using System.Linq;
using NUnit.Framework;

namespace TaskbarMonster.Core.Tests
{
    /// <summary>
    /// Test luật chơi trong Core. Chạy trong Unity: Window > General > Test Runner > EditMode.
    /// Thời gian được "tua" bằng cách gọi Tick nhiều lần, nên test 1 ngày chơi chạy trong vài mili giây.
    /// </summary>
    public class GameSimTests
    {
        const float Hour = 3600f;

        static GameSim NewSim(Stage stage = Stage.Baby, int bowlFood = 0)
        {
            var data = GameSim.NewGame(new Random(1));
            data.home.bowlFood = bowlFood;
            var pet = data.pets[0];
            pet.stage = stage;
            return new GameSim(data, seed: 42) { RoomWidth = 400f };
        }

        static PetData Pet(GameSim sim) => sim.Data.pets[0];

        static void Run(GameSim sim, float seconds, float step = 1f)
        {
            for (float t = 0; t < seconds; t += step) sim.Tick(step);
        }

        [Test]
        public void Needs_DecayAtConfiguredRates_OverOneHour()
        {
            var sim = NewSim();
            var p = Pet(sim);
            p.hunger = 80f; p.hygiene = 100f; p.happiness = 70f; p.energy = 100f;

            Run(sim, Hour);

            Assert.That(p.hunger, Is.EqualTo(80f - Balance.HungerPerHour).Within(0.1f));
            Assert.That(p.hygiene, Is.EqualTo(100f - Balance.HygienePerHour).Within(0.1f));
            Assert.That(p.happiness, Is.EqualTo(70f - Balance.HappinessPerHour).Within(0.1f));
            Assert.That(p.energy, Is.EqualTo(100f - Balance.EnergyAwakePerHour).Within(0.1f));
        }

        [Test]
        public void Poops_MakeHygieneDropFaster()
        {
            var sim = NewSim();
            sim.Data.home.poops.Add(new PoopData { id = 1, x = 100 });
            sim.Data.home.poops.Add(new PoopData { id = 2, x = 120 });
            var p = Pet(sim);
            p.hygiene = 100f;

            Run(sim, Hour);

            float expected = 100f - Balance.HygienePerHour - 2 * Balance.HygienePerPoopPerHour;
            Assert.That(p.hygiene, Is.EqualTo(expected).Within(0.1f));
        }

        [Test]
        public void Egg_HatchesAfterHatchTime_AndHasNoNeedsBefore()
        {
            var sim = NewSim(Stage.Egg);
            var p = Pet(sim);
            float hunger = p.hunger;

            Run(sim, (float)SpeciesCatalog.Slime.HatchSeconds - 5f);
            Assert.That(p.stage, Is.EqualTo(Stage.Egg));
            Assert.That(p.hunger, Is.EqualTo(hunger));

            Run(sim, 10f);
            Assert.That(p.stage, Is.EqualTo(Stage.Baby));
            Assert.That(sim.Events.Any(e => e.Type == SimEventType.Hatched));
        }

        [Test]
        public void HungryPet_WalksToBowl_EatsAndStartsDigesting()
        {
            var sim = NewSim(bowlFood: 6);
            var p = Pet(sim);
            p.hunger = 30f;
            p.x = 200f;

            Run(sim, 120f, 0.1f); // đủ thời gian đi ~190 pixel art và ăn vài bữa

            Assert.That(sim.Data.home.bowlFood, Is.LessThan(6));
            Assert.That(p.hunger, Is.GreaterThanOrEqualTo(Balance.HungryBelow));
            Assert.That(p.digesting || p.needsPoop, Is.True);
            Assert.That(p.GetCounter("meals"), Is.GreaterThan(0));
        }

        [Test]
        public void Digestion_ProducesPoop_AndCleaningRemovesIt()
        {
            var sim = NewSim(bowlFood: 6);
            var p = Pet(sim);
            p.hunger = 50f;

            Run(sim, Balance.DigestMaxSeconds + 120f, 0.1f);

            Assert.That(sim.Data.home.poops.Count, Is.GreaterThanOrEqualTo(1));
            int id = sim.Data.home.poops[0].id;
            Assert.That(sim.CleanPoop(id), Is.True);
            Assert.That(sim.Data.home.poops.Any(q => q.id == id), Is.False);
            Assert.That(sim.CleanPoop(id), Is.False);
        }

        [Test]
        public void Baby_BecomesTeen_ThenAdult_WhenFedEnough()
        {
            var sim = NewSim(bowlFood: 6);
            var p = Pet(sim);
            p.hunger = 30f;

            // Mô phỏng 3 ngày chơi, người chơi đổ bát mỗi khi trống và dọn phân
            for (int i = 0; i < 3 * 24 * 60; i++)
            {
                Run(sim, 60f, 0.5f);
                if (sim.Data.home.bowlFood == 0) sim.RefillBowl();
                foreach (var poop in sim.Data.home.poops.ToList()) sim.CleanPoop(poop.id);
                if (p.stage == Stage.Adult) break;
            }

            Assert.That(p.stage, Is.EqualTo(Stage.Adult));
            Assert.That(sim.Events.Count(e => e.Type == SimEventType.Evolved), Is.EqualTo(2));
            Assert.That(p.dead, Is.False);
        }

        [Test]
        public void Starving_WarnsTwice_ThenDies()
        {
            var sim = NewSim(bowlFood: 0);
            var p = Pet(sim);
            p.hunger = 0f;
            p.health = 100f;

            Run(sim, 24 * Hour, 2f);

            var types = sim.Events.Select(e => e.Type).ToList();
            int low = types.IndexOf(SimEventType.HealthLow);
            int critical = types.IndexOf(SimEventType.HealthCritical);
            int died = types.IndexOf(SimEventType.Died);
            Assert.That(low, Is.GreaterThanOrEqualTo(0));
            Assert.That(critical, Is.GreaterThan(low));
            Assert.That(died, Is.GreaterThan(critical));
            Assert.That(p.dead, Is.True);
        }

        [Test]
        public void DeadPet_CanBeReplacedByNewEgg()
        {
            var sim = NewSim();
            var p = Pet(sim);
            p.health = 0.0001f;
            p.hunger = 0f;
            Run(sim, 60f);
            Assert.That(p.dead, Is.True);

            var egg = sim.ReplaceDead(p);

            Assert.That(egg, Is.Not.Null);
            Assert.That(sim.Data.pets[0], Is.SameAs(egg));
            Assert.That(egg.stage, Is.EqualTo(Stage.Egg));
            Assert.That(egg.id, Is.Not.EqualTo(p.id));
        }

        [Test]
        public void Petting_RaisesHappiness_WithCooldown()
        {
            var sim = NewSim();
            var p = Pet(sim);
            p.happiness = 50f;

            Assert.That(sim.Pet(p), Is.True);
            Assert.That(p.happiness, Is.EqualTo(50f + Balance.PetHappiness).Within(0.01f));
            Assert.That(sim.Pet(p), Is.False, "đang hồi chiêu");

            Run(sim, Balance.PetCooldownSeconds + 1f);
            Assert.That(sim.Pet(p), Is.True);
        }

        [Test]
        public void DroppingIntoBath_CleansPet()
        {
            var sim = NewSim();
            var p = Pet(sim);
            p.hygiene = 10f;

            sim.PickUp(p);
            sim.Drop(p, sim.Data.home.bathX);
            Run(sim, Balance.BatheSeconds + 0.5f, 0.1f);

            Assert.That(p.hygiene, Is.GreaterThan(99f));
            Assert.That(sim.Events.Any(e => e.Type == SimEventType.Bathed));
        }

        [Test]
        public void MovedBowl_PetWalksToNewSpot_AndEatsThere()
        {
            var sim = NewSim(bowlFood: 6);
            var p = Pet(sim);
            p.hunger = 30f;
            p.x = 100f;

            sim.HoldItem(HomeItem.Bowl, true);
            sim.PlaceItem(HomeItem.Bowl, 250f);

            // Chạy tới bữa ăn đầu tiên, ghi lại chỗ thú đứng lúc ăn
            float eatenAtX = -1f;
            for (int i = 0; i < 600 && eatenAtX < 0f; i++)
            {
                sim.Tick(0.1f);
                if (sim.Events.Any(e => e.Type == SimEventType.Ate)) eatenAtX = p.x;
            }

            Assert.That(sim.Data.home.bowlX, Is.EqualTo(250f));
            Assert.That(eatenAtX, Is.GreaterThan(0f), "thú phải ăn được trong 60 giây");
            Assert.That(Math.Abs(eatenAtX - 250f), Is.LessThan(2f));
        }

        [Test]
        public void HeldBowl_CannotBeEatenFrom_PetBegsInstead()
        {
            var sim = NewSim(bowlFood: 6);
            var p = Pet(sim);
            p.hunger = 20f;

            sim.HoldItem(HomeItem.Bowl, true);
            Run(sim, 30f, 0.1f);

            Assert.That(sim.Data.home.bowlFood, Is.EqualTo(6));
            Assert.That(sim.Runtime(p).Action, Is.EqualTo(PetAction.Beg));

            sim.PlaceItem(HomeItem.Bowl, sim.Data.home.bowlX);
            Run(sim, 60f, 0.1f);
            Assert.That(sim.Data.home.bowlFood, Is.LessThan(6));
        }

        [Test]
        public void MovedBath_OnlyCleansAtNewSpot()
        {
            var sim = NewSim();
            var p = Pet(sim);
            p.hygiene = 10f;
            float oldX = sim.Data.home.bathX;
            sim.PlaceItem(HomeItem.Bath, 200f);

            sim.PickUp(p);
            sim.Drop(p, oldX);
            Run(sim, Balance.BatheSeconds + 0.5f, 0.1f);
            Assert.That(p.hygiene, Is.LessThan(20f));

            sim.PickUp(p);
            sim.Drop(p, 200f);
            Run(sim, Balance.BatheSeconds + 0.5f, 0.1f);
            Assert.That(p.hygiene, Is.GreaterThan(99f));
        }

        [Test]
        public void TiredPet_Sleeps_AndWakesRested()
        {
            var sim = NewSim(bowlFood: 6);
            var p = Pet(sim);
            p.energy = 10f;
            p.hunger = 100f;

            Run(sim, 10f);
            Assert.That(p.asleep, Is.True);

            // Từ 10 lên 95 ở tốc độ hồi 20/giờ mất ~4,25 giờ
            float sleptSeconds = 0f;
            while (p.asleep && sleptSeconds < 6 * Hour)
            {
                sim.Tick(2f);
                sleptSeconds += 2f;
            }
            Assert.That(p.asleep, Is.False);
            Assert.That(p.energy, Is.GreaterThanOrEqualTo(Balance.WakeAtEnergy - 0.5f));
            Assert.That(sleptSeconds / Hour, Is.EqualTo((Balance.WakeAtEnergy - 10f) / Balance.EnergyAsleepPerHour).Within(0.1f));
        }
    }
}
