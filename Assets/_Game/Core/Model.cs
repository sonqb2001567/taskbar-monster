using System;
using System.Collections.Generic;

namespace TaskbarMonster.Core
{
    // Các lớp dữ liệu dưới đây là dữ liệu LƯU GAME: chỉ dùng field public + [Serializable]
    // để JsonUtility của Unity đọc/ghi được. Không dùng property hay Dictionary.

    public enum Stage { Egg = 0, Baby = 1, Teen = 2, Adult = 3 }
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

        public float bowlX = DefaultBowlX;   // người chơi kéo thả được, pixel art
        public float sackX = DefaultSackX;
        public float bathX = DefaultBathX;
        public float ballX = DefaultBallX;
        public int bowlFood;
        public int bowlCapacity = Balance.BowlCapacity;
        public List<PoopData> poops = new List<PoopData>();
        public int nextPoopId = 1;
    }

    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public double playSeconds;
        public string lastSavedUtc;
        public HomeData home = new HomeData();
        public List<PetData> pets = new List<PetData>();
    }
}
