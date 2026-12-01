using System;
using System.Collections.Generic;
using System.Globalization;

namespace TaskbarMonster.Core
{
    /// <summary>Định nghĩa một loại nhiệm vụ ngày.</summary>
    public sealed class QuestKind
    {
        public string Id;
        public string Text;      // "{0}" = số lần cần làm
        public int Target;
        public int Reward = Balance.QuestCoins; // xu
        public bool NeedsTwoPets; // chỉ rút khi nhà có từ 2 con đã nở
        public string NeedsItem;  // chỉ rút khi đã mua món này (ShopIds)
    }

    /// <summary>
    /// Phần "meta" (GDD mục 6): thức ăn hiếm, nhiệm vụ ngày, sổ tay.
    ///   - Nhiệm vụ: mỗi ngày (giờ máy) 3 nhiệm vụ rút từ danh sách. Làm xong tự nhận xu (tiêu ở
    ///     Cửa hàng). Sang ngày mới thì thay bộ mới, nhiệm vụ dở bị bỏ, không dồn.
    ///   - Thức ăn hiếm: kéo từ giỏ thả vào thú. Ăn 3 giây, no và lớn nhanh hơn một bữa thường.
    ///   - Sổ tay: ô loài × giai đoạn mở dần khi có thú đạt tới; hồ sơ mọi con đã nở, giữ cả khi mất.
    /// </summary>
    public sealed partial class GameSim
    {
        public static readonly QuestKind[] QuestKinds =
        {
            new QuestKind { Id = "pet", Text = "Xoa đầu thú {0} lần", Target = 5 },
            new QuestKind { Id = "clean", Text = "Dọn {0} bãi phân", Target = 3 },
            new QuestKind { Id = "food", Text = "Đổ {0} phần ăn vào bát", Target = 6 },
            new QuestKind { Id = "bath", Text = "Tắm cho thú {0} lần", Target = 2 },
            new QuestKind { Id = "throw", Text = "Ném bóng {0} lần", Target = 3, NeedsItem = ShopIds.Ball },
            new QuestKind { Id = "friends", Text = "Thú chơi với bạn {0} lần", Target = 3, NeedsTwoPets = true },
            new QuestKind { Id = "playtime", Text = "Mở game {0} phút", Target = 30 },
        };

        public const int QuestsPerDay = 3;

        /// <summary>Đồng hồ giờ máy (test thay được). Nhiệm vụ đổi theo ngày của đồng hồ này.</summary>
        public Func<DateTime> Clock { get; set; } = () => DateTime.Now;

        float questCheckTimer, playtimeSeconds;
        bool recordsDirty = true;

        public static QuestKind FindQuestKind(string id)
        {
            foreach (var k in QuestKinds) if (k.Id == id) return k;
            return null;
        }

        public static string QuestText(QuestSlot q)
        {
            var k = FindQuestKind(q.kind);
            return k == null ? q.kind : string.Format(k.Text, q.target);
        }

        string Today => Clock().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string NowUtc => Clock().ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ nhiệm vụ ngày

        void TickQuests(float dt)
        {
            // Đọc đồng hồ vài giây một lần là đủ
            if ((questCheckTimer -= dt) <= 0f)
            {
                questCheckTimer = 5f;
                EnsureTodayQuests();
            }
            playtimeSeconds += dt;
            while (playtimeSeconds >= 60f)
            {
                playtimeSeconds -= 60f;
                QuestProgress("playtime");
            }
        }

        /// <summary>Bộ nhiệm vụ của hôm nay; sang ngày mới thì rút bộ mới (bỏ bộ cũ, không dồn).</summary>
        public QuestBoard EnsureTodayQuests() => EnsureTodayQuests(announce: true);

        QuestBoard EnsureTodayQuests(bool announce)
        {
            var board = Data.quests;
            string today = Today;
            if (board.day == today && board.slots.Count > 0) return board;

            board.day = today;
            board.slots.Clear();
            int hatched = 0;
            foreach (var p in Data.pets) if (Social(p)) hatched++;
            var pool = new List<QuestKind>();
            foreach (var k in QuestKinds)
                if ((!k.NeedsTwoPets || hatched >= 2) && (k.NeedsItem == null || Owns(k.NeedsItem))) pool.Add(k);
            for (int i = 0; i < QuestsPerDay && pool.Count > 0; i++)
            {
                int pick = rng.Next(pool.Count);
                var k = pool[pick];
                pool.RemoveAt(pick);
                board.slots.Add(new QuestSlot { kind = k.Id, target = k.Target, reward = k.Reward });
            }
            if (announce) Events.Add(new SimEvent(SimEventType.NewQuests, null));
            return board;
        }

        void QuestProgress(string kind, int amount = 1)
        {
            if (amount <= 0) return;
            EnsureTodayQuests(announce: false); // không chen sự kiện vào giữa một lệnh của người chơi
            foreach (var q in Data.quests.slots)
            {
                if (q.done || q.kind != kind) continue;
                q.progress = Math.Min(q.target, q.progress + amount);
                if (q.progress < q.target) continue;
                q.done = true;
                Data.home.coins += q.reward; // tự nhận thưởng: không có gì để "quên nhận"
                Events.Add(new SimEvent(SimEventType.QuestCompleted, null));
                Events.Add(new SimEvent(SimEventType.CoinsEarned, null, q.reward.ToString()));
            }
        }

        /// <summary>Debug: rút lại bộ nhiệm vụ hôm nay.</summary>
        public void DebugRerollQuests()
        {
            Data.quests.day = null;
            EnsureTodayQuests();
        }

        // ------------------------------------------------------------------ thức ăn hiếm

        /// <summary>Thú có ăn được thức ăn hiếm lúc này không (để view đổi con trỏ / bỏ qua).</summary>
        public bool CanFeedRare(PetData p)
        {
            if (Data.home.rareFood <= 0 || !Social(p)) return false;
            var a = Runtime(p).Action;
            return a != PetAction.Held && a != PetAction.EatRare && a != PetAction.Bathe && a != PetAction.Poop;
        }

        /// <summary>Người chơi thả một quả từ giỏ vào thú. Đang ngủ thì thức dậy ăn.</summary>
        public bool FeedRare(PetData p)
        {
            if (!CanFeedRare(p)) return false;
            var rt = Runtime(p);
            p.asleep = false;
            Data.home.rareFood--;
            Begin(rt, PetAction.EatRare, Balance.RareEatSeconds);
            return true;
        }

        void FinishEatRare(PetData p, PetRuntime rt)
        {
            p.hunger = Clamp01x100(p.hunger + Balance.RareHunger);
            p.growth += Balance.RareNutrition * NutritionFactor(p);
            p.happiness = Clamp01x100(p.happiness + Balance.RareHappiness);
            if (!p.digesting && !p.needsPoop)
            {
                p.digesting = true;
                p.digestSeconds = Lerp(Balance.DigestMinSeconds, Balance.DigestMaxSeconds, (float)rng.NextDouble());
            }
            p.AddCounter("rareMeals");
            Events.Add(new SimEvent(SimEventType.Ate, p));
            Events.Add(new SimEvent(SimEventType.Delighted, p));
            CheckEvolve(p);
            Think(p, rt);
        }

        // ------------------------------------------------------------------ sổ tay

        public PetRecord FindRecord(string id)
        {
            foreach (var r in Data.catalog.records) if (r.id == id) return r;
            return null;
        }

        public bool IsUnlocked(string speciesId, Stage stage)
        {
            foreach (var e in Data.catalog.unlocked)
                if (e.speciesId == speciesId && e.stage == stage) return true;
            return false;
        }

        void Unlock(PetData p, Stage stage)
        {
            var rec = FindRecord(p.id);
            if (rec != null && stage > rec.highestStage) rec.highestStage = stage;
            if (stage == Stage.Egg || IsUnlocked(p.speciesId, stage)) return;
            Data.catalog.unlocked.Add(new CatalogEntry { speciesId = p.speciesId, stage = stage, firstUtc = NowUtc });
            Events.Add(new SimEvent(SimEventType.CatalogUnlocked, p));
        }

        void RecordHatch(PetData p)
        {
            var rec = FindRecord(p.id);
            if (rec == null)
            {
                rec = new PetRecord { id = p.id, speciesId = p.speciesId, hatchedUtc = NowUtc };
                Data.catalog.records.Add(rec);
            }
            rec.name = p.name;
            rec.personality = p.personality;
            rec.gender = p.gender;
            if (p.stage > rec.highestStage) rec.highestStage = p.stage;
        }

        void RecordDeath(PetData p)
        {
            var rec = FindRecord(p.id);
            if (rec == null) return;
            rec.died = true;
            rec.diedUtc = NowUtc;
            rec.bestFriend = BestFriendName(p);
        }

        /// <summary>Tên con thân nhất (từ mức Bạn trở lên), hoặc null.</summary>
        public string BestFriendName(PetData p)
        {
            Relation best = null;
            foreach (var r in p.relations)
                if (r.affinity >= FriendAffinity && (best == null || r.affinity > best.affinity)) best = r;
            return best == null ? null : FindPet(best.otherId)?.name;
        }

        /// <summary>Save cũ (trước khi có sổ tay): tạo hồ sơ và mở ô cho những con đã nở sẵn.</summary>
        void EnsureRecords()
        {
            recordsDirty = false;
            foreach (var p in Data.pets)
            {
                if (p.stage == Stage.Egg) continue;
                if (FindRecord(p.id) == null)
                {
                    Data.catalog.records.Add(new PetRecord
                    {
                        id = p.id, name = p.name, speciesId = p.speciesId, personality = p.personality,
                        gender = p.gender, highestStage = p.stage, hatchedUtc = "", died = p.dead
                    });
                }
                for (var s = Stage.Baby; s <= p.stage; s++)
                {
                    if (IsUnlocked(p.speciesId, s)) continue;
                    Data.catalog.unlocked.Add(new CatalogEntry { speciesId = p.speciesId, stage = s, firstUtc = "" });
                }
            }
        }
    }
}
