using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TaskbarMonster.Core.Tests
{
    /// <summary>Test xu và Cửa hàng: mua đồ, đồ chưa mua không dùng được, nâng save cũ.</summary>
    public class ShopTests
    {
        static GameSim NewHome(int coins)
        {
            var data = GameSim.NewGame(new Random(1));
            data.pets.Clear();
            var rng = new Random(2);
            var p = GameSim.NewEgg(rng, 150f);
            p.stage = Stage.Baby;
            p.name = "Mít";
            p.personality = "playful";
            p.hunger = 100f; p.hygiene = 100f; p.happiness = 50f; p.energy = 90f;
            data.pets.Add(p);
            data.home.coins = coins;
            data.home.bowlFood = data.home.bowlCapacity;
            return new GameSim(data, seed: 42) { RoomWidth = 400f };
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
        public void ToysThatWereNotBought_AreNeverPlayedWith()
        {
            var sim = NewHome(0);
            var events = Run(sim, 2 * 3600f);
            Assert.That(events.Any(e => e.Type == SimEventType.BallKicked || e.Type == SimEventType.PinwheelSpun
                                        || e.Type == SimEventType.MillSpun), Is.False);
            var rt = sim.Runtime(sim.Data.pets[0]);
            Assert.That(rt.Action, Is.Not.EqualTo(PetAction.PlayToy));
        }

        [Test]
        public void BuyingABall_TakesCoins_PutsItOnTheFloor_AndPetsPlayWithIt()
        {
            var sim = NewHome(50);
            Assert.That(sim.CanBuy(ShopIds.Ball));
            Assert.That(sim.Buy(ShopIds.Ball, 200f));
            Assert.That(sim.Data.home.coins, Is.EqualTo(10));
            Assert.That(sim.Owns(ShopIds.Ball));
            Assert.That(sim.IsStored(ToyKind.Ball), Is.False);
            Assert.That(sim.Data.home.ballX, Is.EqualTo(200f).Within(0.01f));
            Assert.That(sim.Events.Any(e => e.Type == SimEventType.ItemBought && e.Tag == ShopIds.Ball));

            Assert.That(sim.CanBuy(ShopIds.Ball), Is.False, "đồ không tiêu hao chỉ mua một lần");
            Assert.That(sim.Buy(ShopIds.Pinwheel), Is.False, "không đủ xu");
            Assert.That(sim.Data.home.coins, Is.EqualTo(10));

            var events = Run(sim, 2 * 3600f);
            Assert.That(events.Any(e => e.Type == SimEventType.BallKicked), "con nghịch ngợm chơi bóng mới mua");
        }

        [Test]
        public void RareFood_CanBeBoughtManyTimes_AndBringsTheBasket()
        {
            var sim = NewHome(25);
            Assert.That(sim.Owns(HomeItem.Basket), Is.False);
            Assert.That(sim.Buy(ShopIds.RareFood));
            Assert.That(sim.Buy(ShopIds.RareFood));
            Assert.That(sim.Buy(ShopIds.RareFood), Is.False, "còn 5 xu");
            Assert.That(sim.Data.home.rareFood, Is.EqualTo(2));
            Assert.That(sim.Owns(HomeItem.Basket));
            Assert.That(sim.Data.home.owned.Count(id => id == ShopIds.Basket), Is.EqualTo(1));
        }

        [Test]
        public void WithoutABed_TiredPetsSleepOnTheGround()
        {
            var sim = NewHome(0);
            var p = sim.Data.pets[0];
            p.energy = 10f;
            Run(sim, 120f);
            var rt = sim.Runtime(p);
            Assert.That(p.asleep);
            Assert.That(rt.InBed, Is.False);
        }

        [Test]
        public void UnownedToy_CannotBeTakenOutOfTheTray()
        {
            var sim = NewHome(0);
            sim.SetToyStored(ToyKind.Pinwheel, false);
            Assert.That(sim.IsStored(ToyKind.Pinwheel));
        }

        [Test]
        public void ThrowQuest_IsOnlyDrawnOnceTheBallIsOwned()
        {
            var now = new DateTime(2026, 12, 1, 9, 0, 0);
            for (int seed = 0; seed < 40; seed++)
            {
                var data = GameSim.NewGame(new Random(seed));
                var sim = new GameSim(data, seed) { Clock = () => now };
                Assert.That(sim.EnsureTodayQuests().slots.Any(q => q.kind == "throw"), Is.False, $"seed {seed}");
            }
            bool seen = false;
            for (int seed = 0; seed < 40 && !seen; seed++)
            {
                var data = GameSim.NewGame(new Random(seed));
                data.home.owned.Add(ShopIds.Ball);
                var sim = new GameSim(data, seed) { Clock = () => now };
                seen = sim.EnsureTodayQuests().slots.Any(q => q.kind == "throw");
            }
            Assert.That(seen, "có bóng thì nhiệm vụ ném bóng xuất hiện được");
        }

        [Test]
        public void OldSave_KeepsEverythingItHad_AndQuestRewardsBecomeCoins()
        {
            var data = GameSim.NewGame(new Random(1));
            data.version = 2;
            data.home.owned.Clear();
            data.home.ballStored = data.home.pinwheelStored = data.home.millStored = false; // save cũ: đồ đang ở ngoài
            data.home.coins = 0;
            data.quests.slots.Add(new QuestSlot { kind = "pet", target = 5, reward = 1 });
            GameSim.MigrateToShop(data);
            Assert.That(data.version, Is.EqualTo(SaveData.CurrentVersion));
            foreach (var id in new[] { ShopIds.Ball, ShopIds.Pinwheel, ShopIds.Mill, ShopIds.Bed, ShopIds.Basket })
                Assert.That(data.home.owned.Contains(id), id);
            Assert.That(data.quests.slots[0].reward, Is.EqualTo(Balance.QuestCoins));
            Assert.That(data.home.coins, Is.EqualTo(0));

            var sim = new GameSim(data, 1);
            Assert.That(sim.IsStored(ToyKind.Ball), Is.False, "đồ cũ vẫn ở ngoài sân");

            // Save đã là v3 thì không đụng tới
            data.home.owned.Remove(ShopIds.Bed);
            GameSim.MigrateToShop(data);
            Assert.That(data.home.owned.Contains(ShopIds.Bed), Is.False);
        }
    }
}
