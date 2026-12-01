using System;
using System.Collections.Generic;

namespace TaskbarMonster.Core
{
    /// <summary>Mã các món trong Cửa hàng (cũng là khoá trong HomeData.owned).</summary>
    public static class ShopIds
    {
        public const string RareFood = "rare";   // hàng tiêu hao: mua bao nhiêu cũng được
        public const string Ball = "ball";
        public const string Pinwheel = "pinwheel";
        public const string Bed = "bed";
        public const string Mill = "mill";
        public const string Basket = "basket";   // không bán riêng: có khi mua quả hiếm lần đầu
    }

    /// <summary>Một món trong Cửa hàng.</summary>
    public sealed class ShopEntry
    {
        public string Id;
        public string Name;
        public int Price;
        public bool Consumable; // quả hiếm: mua nhiều lần
    }

    /// <summary>
    /// Xu và Cửa hàng. Nhà mới chỉ có bát, túi đồ ăn, bồn tắm; nhiệm vụ ngày trả xu, xu mua quả hiếm
    /// và đồ trong nhà. Đồ chưa mua coi như không có: không hiện, thú không dùng, nhiệm vụ cần nó không
    /// được rút. Đồ chơi chưa mua được giữ ở trạng thái "cất trong khay" nên AI không thấy chúng.
    /// </summary>
    public sealed partial class GameSim
    {
        public static readonly ShopEntry[] Shop =
        {
            new ShopEntry { Id = ShopIds.RareFood, Name = "Quả hiếm", Price = 10, Consumable = true },
            new ShopEntry { Id = ShopIds.Ball, Name = "Quả bóng", Price = 40 },
            new ShopEntry { Id = ShopIds.Pinwheel, Name = "Chong chóng", Price = 60 },
            new ShopEntry { Id = ShopIds.Bed, Name = "Ổ ngủ", Price = 120 },
            new ShopEntry { Id = ShopIds.Mill, Name = "Cối xay gió", Price = 150 },
        };

        public static ShopEntry FindShopEntry(string id)
        {
            foreach (var e in Shop) if (e.Id == id) return e;
            return null;
        }

        public bool Owns(string id) => Data.home.owned.Contains(id);

        public bool Owns(ToyKind k) => Owns(k == ToyKind.Ball ? ShopIds.Ball : k == ToyKind.Pinwheel ? ShopIds.Pinwheel : ShopIds.Mill);

        /// <summary>Đồ trong nhà đã có chưa (bát, túi, bồn, tấm bảng luôn có).</summary>
        public bool Owns(HomeItem item) => item switch
        {
            HomeItem.Ball => Owns(ShopIds.Ball),
            HomeItem.Pinwheel => Owns(ShopIds.Pinwheel),
            HomeItem.Mill => Owns(ShopIds.Mill),
            HomeItem.Bed => Owns(ShopIds.Bed),
            HomeItem.Basket => Owns(ShopIds.Basket),
            _ => true
        };

        public bool CanBuy(string id)
        {
            var e = FindShopEntry(id);
            return e != null && Data.home.coins >= e.Price && (e.Consumable || !Owns(id));
        }

        /// <summary>
        /// Mua một món. Đồ mới đặt ở x (pixel art, view chọn chỗ trống) và hiện ra sân ngay; quả hiếm vào
        /// giỏ (lần đầu thì có luôn giỏ). Phát ItemBought với Tag = mã món.
        /// </summary>
        public bool Buy(string id, float x = -1f)
        {
            if (!CanBuy(id)) return false;
            var e = FindShopEntry(id);
            var home = Data.home;
            home.coins -= e.Price;
            if (e.Consumable)
            {
                home.rareFood++;
                if (!Owns(ShopIds.Basket)) home.owned.Add(ShopIds.Basket);
            }
            else
            {
                home.owned.Add(id);
                if (x >= 0f) PlaceItem(ItemOf(id), x);
                if (id == ShopIds.Ball) SetToyStored(ToyKind.Ball, false);
                else if (id == ShopIds.Pinwheel) SetToyStored(ToyKind.Pinwheel, false);
                else if (id == ShopIds.Mill) SetToyStored(ToyKind.Mill, false);
            }
            Events.Add(new SimEvent(SimEventType.ItemBought, null, id));
            return true;
        }

        static HomeItem ItemOf(string id) => id switch
        {
            ShopIds.Ball => HomeItem.Ball,
            ShopIds.Pinwheel => HomeItem.Pinwheel,
            ShopIds.Mill => HomeItem.Mill,
            ShopIds.Bed => HomeItem.Bed,
            _ => HomeItem.Basket
        };

        /// <summary>
        /// Nâng save cũ (trước v3, khi chưa có xu): mọi đồ đang có được tính là đã mua, phần thưởng của bộ
        /// nhiệm vụ hôm nay đổi sang xu. Xu bắt đầu từ 0.
        /// </summary>
        public static void MigrateToShop(SaveData data)
        {
            data.home.owned ??= new List<string>();
            if (data.version >= 3) return;
            foreach (var id in new[] { ShopIds.Ball, ShopIds.Pinwheel, ShopIds.Mill, ShopIds.Bed, ShopIds.Basket })
                if (!data.home.owned.Contains(id)) data.home.owned.Add(id);
            if (data.quests?.slots != null)
                foreach (var q in data.quests.slots) q.reward = Balance.QuestCoins;
            data.version = SaveData.CurrentVersion;
        }

        /// <summary>Debug / test: có sẵn mọi món và lấy hết đồ chơi ra sân.</summary>
        public void DebugOwnEverything()
        {
            foreach (var id in new[] { ShopIds.Ball, ShopIds.Pinwheel, ShopIds.Mill, ShopIds.Bed, ShopIds.Basket })
                if (!Owns(id)) Data.home.owned.Add(id);
            SetToyStored(ToyKind.Ball, false);
            SetToyStored(ToyKind.Pinwheel, false);
            SetToyStored(ToyKind.Mill, false);
        }
    }
}
