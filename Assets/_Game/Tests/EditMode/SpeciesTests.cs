using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TaskbarMonster.Core.Tests
{
    /// <summary>Test đợt loài mới (M3): trứng theo loài, nét riêng, tiến hoá Alpha, công cụ debug.</summary>
    public class SpeciesTests
    {
        static GameSim NewHome(params (string species, string personality, Stage stage)[] pets)
        {
            var data = GameSim.NewGame(new Random(1));
            data.pets.Clear();
            data.home.bowlFood = data.home.bowlCapacity;
            var rng = new Random(2);
            for (int i = 0; i < pets.Length; i++)
            {
                var p = GameSim.NewEgg(rng, 150f + i * 5f, pets[i].species);
                p.stage = pets[i].stage;
                p.name = "Thú " + i;
                p.personality = pets[i].personality;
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

        [Test]
        public void EveryEggHatchesIntoItsOwnSpecies()
        {
            var data = GameSim.NewGame(new Random(1));
            data.pets.Clear();
            var sim = new GameSim(data, seed: 42) { RoomWidth = 400f };
            foreach (var sp in SpeciesCatalog.All) sim.AddEgg(100f, sp.Id);
            Run(sim, (float)SpeciesCatalog.Slime.HatchSeconds + 5f, 1f);
            Assert.That(sim.Data.pets.Select(p => p.speciesId), Is.EquivalentTo(SpeciesCatalog.All.Select(s => s.Id)));
            Assert.That(sim.Data.pets.All(p => p.stage == Stage.Baby));
            foreach (var sp in SpeciesCatalog.All) Assert.That(sim.IsUnlocked(sp.Id, Stage.Baby), sp.Id);
        }

        [Test]
        public void EverySpeciesHasStatsAndAnAlphaForAllFiveStages()
        {
            foreach (var sp in SpeciesCatalog.All)
            {
                Assert.That(sp.StageStats.Length, Is.EqualTo(5), sp.Id);
                Assert.That(sp.AlphaThreshold, Is.GreaterThan(0), sp.Id);
                Assert.That(string.IsNullOrEmpty(sp.AlphaName), Is.False, sp.Id);
                Assert.That(SpeciesCatalog.Get(sp.Id), Is.SameAs(sp));
            }
            Assert.That(SpeciesCatalog.Get("không-có"), Is.SameAs(SpeciesCatalog.Slime), "id lạ coi như slime");
        }

        [Test]
        public void Adult_BecomesAlpha_OnlyWhenItsCounterIsReached()
        {
            var sim = NewHome(("golden", "friendly", Stage.Adult), ("golden", "friendly", Stage.Teen));
            var adult = sim.Data.pets[0];
            var teen = sim.Data.pets[1];
            adult.AddCounter("kicks", 149);
            teen.AddCounter("kicks", 500);
            Run(sim, 2f);
            Assert.That(adult.stage, Is.EqualTo(Stage.Adult), "chưa đủ 150 cú đá");
            Assert.That(teen.stage, Is.EqualTo(Stage.Teen), "thiếu niên không lên Alpha");

            adult.AddCounter("kicks");
            var events = Run(sim, 1f);
            Assert.That(adult.stage, Is.EqualTo(Stage.Alpha));
            Assert.That(events.Any(e => e.Type == SimEventType.Evolved && e.Pet == adult));
            Assert.That(adult.strength, Is.GreaterThanOrEqualTo(SpeciesCatalog.Golden.StageStats[4].Strength));
            Assert.That(sim.IsUnlocked("golden", Stage.Alpha));
            Assert.That(GameSim.AlphaProgress(adult), Is.EqualTo((150, 150)));
        }

        [Test]
        public void EachSpeciesUsesItsOwnAlphaCounter()
        {
            var sim = NewHome(("slime", "friendly", Stage.Adult), ("cat", "friendly", Stage.Adult), ("dragon", "friendly", Stage.Adult));
            var (slime, cat, dragon) = (sim.Data.pets[0], sim.Data.pets[1], sim.Data.pets[2]);
            // Bộ đếm "sai" của loài khác không làm tiến hoá
            slime.AddCounter("kicks", 999);
            cat.AddCounter("baths", 999);
            dragon.AddCounter("petted", 999);
            Run(sim, 2f);
            Assert.That(new[] { slime.stage, cat.stage, dragon.stage }, Is.All.EqualTo(Stage.Adult));

            slime.AddCounter("baths", 30);
            cat.AddCounter("petted", 100);
            dragon.AddCounter("rareMeals", 15);
            Run(sim, 1f);
            Assert.That(new[] { slime.stage, cat.stage, dragon.stage }, Is.All.EqualTo(Stage.Alpha));
        }

        [Test]
        public void GoldenLovesBath_EvenWhenShy_AndCatHatesIt_EvenWhenFriendly()
        {
            var sim = NewHome(("golden", "shy", Stage.Baby), ("cat", "friendly", Stage.Baby));
            var dog = sim.Data.pets[0];
            var cat = sim.Data.pets[1];
            dog.hygiene = cat.hygiene = 20f;
            dog.happiness = cat.happiness = 60f;
            sim.PickUp(dog);
            sim.Drop(dog, sim.Data.home.bathX);
            sim.PickUp(cat);
            sim.Drop(cat, sim.Data.home.bathX);
            var events = Run(sim, Balance.BatheSeconds + 0.5f);
            Assert.That(dog.hygiene, Is.EqualTo(100f).Within(1f));
            Assert.That(cat.hygiene, Is.EqualTo(100f).Within(1f), "mèo ghét tắm nhưng vẫn sạch");
            Assert.That(events.Any(e => e.Type == SimEventType.Sulked && e.Pet == dog), Is.False, "chó golden nhút nhát vẫn thích tắm");
            Assert.That(events.Any(e => e.Type == SimEventType.Sulked && e.Pet == cat), "mèo dỗi");
        }

        [Test]
        public void DragonGetsHungryFaster()
        {
            var sim = NewHome(("dragon", "friendly", Stage.Adult), ("slime", "friendly", Stage.Adult));
            sim.Data.home.bowlFood = 0; // không cho ăn để so tốc độ đói
            var (dragon, slime) = (sim.Data.pets[0], sim.Data.pets[1]);
            Run(sim, 1800f, 1f);
            float dDrop = 100f - dragon.hunger, sDrop = 100f - slime.hunger;
            Assert.That(dDrop, Is.EqualTo(sDrop * 1.25f).Within(0.5f));
        }

        [Test]
        public void GoldenPrefersTheBall_CatPrefersSpinningToys()
        {
            int Plays(string species, SimEventType type)
            {
                var sim = NewHome((species, "playful", Stage.Baby));
                return Run(sim, 4 * 3600f, 0.5f).Count(e => e.Type == type);
            }
            int dogKicks = Plays("golden", SimEventType.BallKicked), slimeKicks = Plays("slime", SimEventType.BallKicked);
            int catSpins = Plays("cat", SimEventType.PinwheelSpun) + Plays("cat", SimEventType.MillSpun);
            int slimeSpins = Plays("slime", SimEventType.PinwheelSpun) + Plays("slime", SimEventType.MillSpun);
            TestContext.WriteLine($"đá bóng: golden {dogKicks} / slime {slimeKicks}; quay: mèo {catSpins} / slime {slimeSpins}");
            Assert.That(dogKicks, Is.GreaterThan(slimeKicks), "golden đá bóng nhiều hơn");
            Assert.That(catSpins, Is.GreaterThan(slimeSpins), "mèo vỗ chong chóng, cối xay nhiều hơn");
        }

        [Test]
        public void Debug_StepsThroughEveryStageAndBack_AndCyclesSpecies()
        {
            var sim = NewHome(("slime", "friendly", Stage.Egg));
            var p = sim.Data.pets[0];
            var seen = new List<Stage> { p.stage };
            while (sim.DebugNextStage(p)) { Run(sim, 0.5f); seen.Add(p.stage); }
            Assert.That(seen, Is.EqualTo(new[] { Stage.Egg, Stage.Baby, Stage.Teen, Stage.Adult, Stage.Alpha }));
            Assert.That(p.name, Is.Not.EqualTo(Names.EggName), "nở thì có tên");

            seen.Clear();
            while (sim.DebugPrevStage(p)) { Run(sim, 0.5f); seen.Add(p.stage); }
            Assert.That(seen, Is.EqualTo(new[] { Stage.Adult, Stage.Teen, Stage.Baby, Stage.Egg }));
            Assert.That(p.stage, Is.EqualTo(Stage.Egg), "lùi về trứng không tự nở ngay");

            var ids = new List<string>();
            for (int i = 0; i < SpeciesCatalog.All.Length; i++) { sim.DebugCycleSpecies(p); ids.Add(p.speciesId); }
            Assert.That(ids, Is.EqualTo(new[] { "golden", "cat", "dragon", "slime" }));
        }

        [Test]
        public void DeadPet_IsReplacedByAnEggOfTheSameSpecies()
        {
            var sim = NewHome(("cat", "friendly", Stage.Adult));
            var p = sim.Data.pets[0];
            p.health = 0f;
            p.hunger = 0f;
            Run(sim, 5f);
            Assume.That(p.dead);
            var egg = sim.ReplaceDead(p);
            Assert.That(egg.speciesId, Is.EqualTo("cat"));
        }
    }
}
