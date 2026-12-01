using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TaskbarMonster.Core.Tests
{
    /// <summary>Test phần meta (M3): thức ăn hiếm, nhiệm vụ ngày, sổ tay.</summary>
    public class MetaTests
    {
        DateTime now = new DateTime(2026, 11, 26, 9, 0, 0);

        GameSim NewHome(params string[] personalities)
        {
            var data = GameSim.NewGame(new Random(1));
            data.pets.Clear();
            data.home.bowlFood = 0;
            var rng = new Random(2);
            for (int i = 0; i < personalities.Length; i++)
            {
                var p = GameSim.NewEgg(rng, 100f + i * 40f);
                p.stage = Stage.Baby;
                p.name = "Thú " + i;
                p.personality = personalities[i];
                p.hunger = 100f; p.hygiene = 100f; p.happiness = 70f; p.energy = 90f;
                data.pets.Add(p);
            }
            return new GameSim(data, seed: 42) { RoomWidth = 400f, Clock = () => now };
        }

        static List<SimEvent> Run(GameSim sim, float seconds, float step = 0.5f)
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
        public void NewGame_StartsWithCoins_AndOnlyTheBasics()
        {
            var data = GameSim.NewGame(new Random(1));
            var sim = new GameSim(data, seed: 1) { RoomWidth = 400f };
            Assert.That(data.home.coins, Is.EqualTo(Balance.StarterCoins));
            Assert.That(data.home.rareFood, Is.EqualTo(0));
            Assert.That(data.home.owned.Count, Is.EqualTo(0));
            foreach (var k in new[] { ToyKind.Ball, ToyKind.Pinwheel, ToyKind.Mill })
                Assert.That(sim.IsStored(k), k.ToString() + " chưa mua thì không ở ngoài sân");
            Assert.That(sim.Owns(HomeItem.Bowl) && sim.Owns(HomeItem.Bath) && sim.Owns(HomeItem.Sack) && sim.Owns(HomeItem.Sign));
            Assert.That(sim.Owns(HomeItem.Bed) || sim.Owns(HomeItem.Basket), Is.False);
        }

        [Test]
        public void RareFood_FeedsFast_AndBeatsANormalMeal()
        {
            var sim = NewHome("friendly");
            var p = sim.Data.pets[0];
            sim.Data.home.rareFood = 2;
            p.hunger = 40f;
            float growth = p.growth;

            Assert.That(sim.FeedRare(p), Is.True);
            Assert.That(sim.Data.home.rareFood, Is.EqualTo(1));
            Assert.That(sim.Runtime(p).Action, Is.EqualTo(PetAction.EatRare));
            var events = Run(sim, Balance.RareEatSeconds + 0.5f, 0.1f);

            Assert.That(p.hunger, Is.GreaterThan(40f + Balance.MealHunger));
            Assert.That(p.growth - growth, Is.GreaterThan(Balance.MealNutrition));
            Assert.That(p.digesting || p.needsPoop);
            Assert.That(events.Any(e => e.Type == SimEventType.Delighted && e.Pet == p));
        }

        [Test]
        public void RareFood_WakesSleepingPet_ButNotEggsOrEmptyBasket()
        {
            var sim = NewHome("lazy");
            var p = sim.Data.pets[0];
            p.energy = 10f;
            for (int i = 0; i < 300 && !p.asleep; i++) { sim.Tick(0.5f); sim.Events.Clear(); } // có thể đi về ổ trước
            Assert.That(p.asleep);
            sim.Data.home.rareFood = 1;
            Assert.That(sim.FeedRare(p));
            Assert.That(!p.asleep);
            Assert.That(sim.FeedRare(p), Is.False, "giỏ đã hết");

            var egg = sim.AddEgg(300f);
            sim.Data.home.rareFood = 1;
            Assert.That(sim.FeedRare(egg), Is.False, "trứng không ăn được");
        }

        [Test]
        public void ThreeDailyQuests_FromPool_FriendsQuestOnlyWithTwoPets()
        {
            for (int seed = 0; seed < 30; seed++)
            {
                var data = GameSim.NewGame(new Random(seed));
                data.pets[0].stage = Stage.Baby;
                var sim = new GameSim(data, seed) { Clock = () => now };
                var board = sim.EnsureTodayQuests();
                Assert.That(board.slots.Count, Is.EqualTo(GameSim.QuestsPerDay));
                Assert.That(board.slots.Select(q => q.kind).Distinct().Count(), Is.EqualTo(GameSim.QuestsPerDay));
                Assert.That(board.slots.All(q => q.kind != "friends"), "một con thì không có nhiệm vụ chơi với bạn");
            }
        }

        [Test]
        public void CompletingQuest_GivesCoinsAutomatically()
        {
            var sim = NewHome("friendly");
            var p = sim.Data.pets[0];
            var board = sim.EnsureTodayQuests();
            board.slots.Clear();
            board.slots.Add(new QuestSlot { kind = "pet", target = 3, reward = Balance.QuestCoins });
            sim.Data.home.coins = 0;

            var events = new List<SimEvent>();
            for (int i = 0; i < 3; i++)
            {
                Assert.That(sim.Pet(p));
                events.AddRange(sim.Events);
                sim.Events.Clear();
                Run(sim, Balance.PetCooldownSeconds + 1f, 1f);
            }
            Assert.That(board.slots[0].done);
            Assert.That(board.slots[0].progress, Is.EqualTo(3));
            Assert.That(sim.Data.home.coins, Is.EqualTo(Balance.QuestCoins));
            Assert.That(events.Count(e => e.Type == SimEventType.QuestCompleted), Is.EqualTo(1));

            sim.Pet(p); // làm thêm không thưởng thêm
            Assert.That(sim.Data.home.coins, Is.EqualTo(Balance.QuestCoins));
        }

        [Test]
        public void FoodQuest_CountsOnlyPortionsThatFit()
        {
            var sim = NewHome("friendly");
            var board = sim.EnsureTodayQuests();
            board.slots.Clear();
            board.slots.Add(new QuestSlot { kind = "food", target = 6, reward = 1 });
            sim.Data.home.bowlFood = 4;
            sim.AddFood(5); // chỉ vừa 2 phần
            Assert.That(board.slots[0].progress, Is.EqualTo(2));
        }

        [Test]
        public void NewDay_ReplacesQuests_NoCarryOver()
        {
            var sim = NewHome("friendly", "playful");
            var board = sim.EnsureTodayQuests();
            string day1 = board.day;
            board.slots[0].progress = 1;
            int coins = sim.Data.home.coins;

            now = now.AddDays(2);
            var events = Run(sim, 10f);
            Assert.That(board.day, Is.Not.EqualTo(day1));
            Assert.That(board.slots.Count, Is.EqualTo(GameSim.QuestsPerDay));
            Assert.That(board.slots.All(q => q.progress == 0 && !q.done));
            Assert.That(sim.Data.home.coins, Is.EqualTo(coins), "bỏ ngày không được bù thưởng");
            Assert.That(events.Any(e => e.Type == SimEventType.NewQuests));
        }

        [Test]
        public void PlaytimeQuest_CountsMinutesOfOpenGame()
        {
            var sim = NewHome("friendly");
            var board = sim.EnsureTodayQuests();
            board.slots.Clear();
            board.slots.Add(new QuestSlot { kind = "playtime", target = 30, reward = 1 });
            Run(sim, 10 * 60f, 1f);
            Assert.That(board.slots[0].progress, Is.EqualTo(10));
        }

        [Test]
        public void Catalog_UnlocksStagesAndKeepsRecordAfterDeath()
        {
            var data = GameSim.NewGame(new Random(1));
            var sim = new GameSim(data, 3) { Clock = () => now };
            var egg = data.pets[0];
            Run(sim, (float)SpeciesCatalog.Slime.HatchSeconds + 5f, 1f);

            Assert.That(sim.IsUnlocked("slime", Stage.Baby));
            Assert.That(!sim.IsUnlocked("slime", Stage.Teen));
            var rec = sim.FindRecord(egg.id);
            Assert.That(rec != null && rec.name == egg.name && !string.IsNullOrEmpty(rec.hatchedUtc));

            sim.Rename(egg, "Mít");
            Assert.That(rec.name, Is.EqualTo("Mít"));

            egg.health = 0.01f;
            egg.hunger = 0f;
            Run(sim, 60f, 1f);
            Assert.That(egg.dead);
            sim.ReplaceDead(egg);
            Assert.That(rec.died && !string.IsNullOrEmpty(rec.diedUtc));
            Assert.That(sim.Data.catalog.records.Count, Is.EqualTo(1), "trang kỷ niệm vẫn còn");
        }

        [Test]
        public void OldSave_GetsRecordsForPetsAlreadyHatched()
        {
            var sim = NewHome("friendly");
            sim.Data.pets[0].stage = Stage.Teen;
            sim.Data.catalog = new CatalogData();
            var s2 = new GameSim(sim.Data, 1) { Clock = () => now };
            s2.Tick(0.1f);
            Assert.That(s2.FindRecord(sim.Data.pets[0].id) != null);
            Assert.That(s2.IsUnlocked("slime", Stage.Baby) && s2.IsUnlocked("slime", Stage.Teen));
        }
        [Test]
        public void Sign_CanBeMoved_AndClampedToTheRoom()
        {
            var sim = new GameSim(GameSim.NewGame(new Random(1)), seed: 3) { RoomWidth = 300f };
            Assert.That(sim.Data.home.signX, Is.EqualTo(HomeData.DefaultSignX));
            sim.HoldItem(HomeItem.Sign, true);
            sim.PlaceItem(HomeItem.Sign, 250f);
            Assert.That(sim.Data.home.signX, Is.EqualTo(250f));
            sim.PlaceItem(HomeItem.Sign, 999f);
            Assert.That(sim.Data.home.signX, Is.EqualTo(300f - GameSim.SignHalfWidth));
        }

        [Test]
        public void NeedsHelp_WhenAPetIsStarvingSickOrDead_ButNotForEggs()
        {
            var data = GameSim.NewGame(new Random(1));
            var sim = new GameSim(data, seed: 3) { RoomWidth = 300f };
            var egg = data.pets[0];
            egg.hunger = 0f;
            Assert.That(sim.AnyPetNeedsHelp(), Is.False, "trứng không đói");

            egg.stage = Stage.Baby;
            egg.hunger = 50f; egg.health = 80f;
            Assert.That(sim.AnyPetNeedsHelp(), Is.False);
            egg.hunger = 5f;
            Assert.That(sim.AnyPetNeedsHelp(), "đói lả");
            egg.hunger = 50f; egg.health = 8f;
            Assert.That(sim.AnyPetNeedsHelp(), "sức khỏe dưới 10");
            egg.health = 0f; egg.dead = true;
            Assert.That(sim.AnyPetNeedsHelp(), "còn mộ");
        }
    }
}
