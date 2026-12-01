using System;
using System.Collections.Generic;

namespace TaskbarMonster.Core
{
    // Các lớp dữ liệu dưới đây là dữ liệu LƯU GAME: chỉ dùng field public + [Serializable]
    // để JsonUtility của Unity đọc/ghi được. Không dùng property hay Dictionary.

    public enum Stage { Egg = 0, Baby = 1, Teen = 2, Adult = 3, Alpha = 4 }
    public enum Gender { Male = 0, Female = 1 }

    [Serializable]
    public class Counter
    {
        public string key;
        public int value;
    }

    /// <summary>Quan hệ của một con với một con khác (mỗi bên giữ một bản, luôn bằng nhau).</summary>
    [Serializable]
    public class Relation
    {
        public string otherId;
        public float affinity;      // -100 (thù) .. +100 (thân)
        public float bondSeconds;   // tổng thời gian đã chơi cùng nhau
    }

    [Serializable]
    public class PetData
    {
        public string id;               // GUID, dùng làm khoá quan hệ ở công viên (M4)
        public string speciesId;
        public string name;
        public Stage stage;
        public Gender gender;
        public string personality;      // hiệu ứng tính cách làm ở M2

        public float hunger = 80f, hygiene = 100f, happiness = 70f, health = 100f, energy = 100f;
        public float growth;
        public int strength, defense, speed;

        public double ageSeconds;       // giờ chơi kể từ khi đẻ trứng
        public double stageSeconds;     // giờ chơi ở giai đoạn hiện tại
        public float x;                 // vị trí trong phòng, pixel art
        public int lane;                // lớp chiều sâu: 0 = phía trước, 1 = phía sau (chỉ để vẽ)

        public bool digesting;          // trong bụng có đồ ăn đang tiêu
        public float digestSeconds;
        public bool needsPoop;
        public bool asleep;
        public bool dead;
        public float petCooldown;

        /// <summary>Bộ đếm sự kiện (meals, baths…), dùng cho điều kiện Alpha sau này.</summary>
        public List<Counter> counters = new List<Counter>();

        public List<Relation> relations = new List<Relation>();

        public Relation FindRelation(string otherId)
        {
            foreach (var r in relations) if (r.otherId == otherId) return r;
            return null;
        }

        public int GetCounter(string key)
        {
            foreach (var c in counters) if (c.key == key) return c.value;
            return 0;
        }

        public void AddCounter(string key, int delta = 1)
        {
            foreach (var c in counters)
            {
                if (c.key != key) continue;
                c.value += delta;
                return;
            }
            counters.Add(new Counter { key = key, value = delta });
        }
    }

    [Serializable]
    public class PoopData
    {
        public int id;
        public float x;
    }

    [Serializable]
    public class HomeData
    {
        public const float DefaultBowlX = 14f;
        public const float DefaultSackX = 30f;
        public const float DefaultBathX = 52f;
        public const float DefaultBallX = 80f;
        public const float DefaultBasketX = 68f;
        public const float DefaultPinwheelX = 96f;
        public const float DefaultBedX = 120f;
        public const float DefaultMillX = 158f;
        public const float DefaultSignX = 182f;

        public float bowlX = DefaultBowlX;   // người chơi kéo thả được, pixel art
        public float sackX = DefaultSackX;
        public float bathX = DefaultBathX;
        public float ballX = DefaultBallX;
        public float basketX = DefaultBasketX;
        public float pinwheelX = DefaultPinwheelX;
        public float bedX = DefaultBedX;
        public bool ballStored;              // cất trong khay đồ chơi: không hiện trên sân, thú không chơi
        public bool pinwheelStored;
        public float millX = DefaultMillX;   // cối xay gió: đồ chơi + máng ăn thứ hai
        public float signX = DefaultSignX;   // tấm bảng thu nhỏ dải (bấm để ẩn / hiện thú)
        public int millFood;                 // số phần trong máng cối xay (sức chứa như bát)
        public bool millStored;
        public int rareFood;                 // số quả trong giỏ thức ăn hiếm (mua ở Cửa hàng)
        public int coins;                    // xu: thưởng nhiệm vụ ngày, tiêu ở Cửa hàng
        public List<string> owned = new List<string>(); // đồ đã mua: ball, pinwheel, mill, bed, basket
        public int bowlFood;
        public int bowlCapacity = Balance.BowlCapacity;
        public List<PoopData> poops = new List<PoopData>();
        public int nextPoopId = 1;
    }

    /// <summary>Một nhiệm vụ trong ngày. kind là khoá trong GameSim.QuestKinds.</summary>
    [Serializable]
    public class QuestSlot
    {
        public string kind;
        public int target;
        public int progress;
        public int reward;
        public bool done;
    }

    /// <summary>3 nhiệm vụ của một ngày (theo giờ máy). Sang ngày mới thì thay bộ mới, không dồn.</summary>
    [Serializable]
    public class QuestBoard
    {
        public string day;                   // "yyyy-MM-dd" giờ địa phương
        public List<QuestSlot> slots = new List<QuestSlot>();
    }

    /// <summary>Một ô đã mở trong sổ tay: loài + giai đoạn.</summary>
    [Serializable]
    public class CatalogEntry
    {
        public string speciesId;
        public Stage stage;
        public string firstUtc;              // lần đầu có thú đạt giai đoạn này
    }

    /// <summary>Hồ sơ một con thú, giữ lại cả sau khi thú mất (trang kỷ niệm).</summary>
    [Serializable]
    public class PetRecord
    {
        public string id;
        public string name;
        public string speciesId;
        public string personality;
        public Gender gender;
        public Stage highestStage;
        public string hatchedUtc;            // rỗng nếu thú nở trước khi có sổ tay
        public bool died;
        public string diedUtc;
        public string bestFriend;            // tên bạn thân lúc mất (con còn sống thì tính lúc xem)
    }

    [Serializable]
    public class CatalogData
    {
        public List<CatalogEntry> unlocked = new List<CatalogEntry>();
        public List<PetRecord> records = new List<PetRecord>();
    }

    [Serializable]
    public class SettingsData
    {
        public bool focusMode;               // ẩn bong bóng không gấp, tắt tiếng
        public float volume = 0.8f;          // 0..1
        public bool seenGuide;               // đã tự mở bảng Hướng dẫn lần đầu
        public bool minimized;               // đang thu dải về tấm bảng nhỏ
        public int stripPlacement;           // 0 tự động theo taskbar, 1 đáy, 2 đỉnh vùng làm việc
        public int monitor = -1;             // màn hình đặt dải: -1 tự động (màn hình có taskbar chính)
    }

    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 3; // 2: thức ăn hiếm, nhiệm vụ, sổ tay, cài đặt; 3: xu, cửa hàng

        public int version = CurrentVersion;
        public double playSeconds;
        public string lastSavedUtc;
        public HomeData home = new HomeData();
        public List<PetData> pets = new List<PetData>();
        public QuestBoard quests = new QuestBoard();
        public CatalogData catalog = new CatalogData();
        public SettingsData settings = new SettingsData();
    }
}
