using System;
using System.IO;
using TaskbarMonster.Core;
using UnityEngine;

namespace TaskbarMonster.Persistence
{
    /// <summary>
    /// Lưu / tải game dạng JSON trong thư mục persistentDataPath
    /// (%USERPROFILE%\AppData\LocalLow\SonPhan\Taskbar Monster).
    ///   - Ghi vào file .tmp rồi thay thế: tắt máy đột ngột giữa lúc ghi không làm hỏng save.
    ///   - Giữ 3 bản sao lưu, xoay vòng mỗi lần mở game; save chính hỏng thì đọc bản sao lưu.
    /// </summary>
    public sealed class SaveService
    {
        const int BackupCount = 3;
        readonly string dir;

        public SaveService(string directory = null)
        {
            dir = directory ?? Application.persistentDataPath;
            Directory.CreateDirectory(dir);
        }

        public string MainPath => Path.Combine(dir, "save.json");
        string BackupPath(int i) => Path.Combine(dir, $"save.bak{i}.json");

        /// <summary>
        /// Trả về null khi chưa có save (lần đầu chơi, hoặc người chơi đã xoá save.json để chơi lại).
        /// Bản sao lưu CHỈ được dùng khi save.json còn đó nhưng hỏng; nếu save.json không tồn tại
        /// thì bắt đầu game mới, không "hồi sinh" thú cũ từ bản sao lưu.
        /// </summary>
        public SaveData Load()
        {
            LoadedFromBackup = false;
            if (!File.Exists(MainPath)) return null;

            if (TryRead(MainPath, out var data)) return data;

            for (int i = 1; i <= BackupCount; i++)
            {
                string path = BackupPath(i);
                if (!File.Exists(path) || !TryRead(path, out data)) continue;
                Debug.LogWarning($"[Save] save.json hỏng, đã khôi phục từ {Path.GetFileName(path)}");
                LoadedFromBackup = true;
                return data;
            }

            Debug.LogError("[Save] save.json hỏng và không bản sao lưu nào đọc được, bắt đầu game mới");
            return null;
        }

        /// <summary>Lần Load gần nhất phải dùng bản sao lưu (save.json hỏng).</summary>
        public bool LoadedFromBackup { get; private set; }

        static bool TryRead(string path, out SaveData data)
        {
            data = null;
            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (data == null || data.pets == null || data.home == null) throw new InvalidDataException("thiếu dữ liệu");
                Migrate(data);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Không đọc được {Path.GetFileName(path)}: {e.Message}");
                data = null;
                return false;
            }
        }

        /// <summary>Gọi một lần sau khi load thành công: bak2->bak3, bak1->bak2, save->bak1.</summary>
        public void RotateBackups()
        {
            try
            {
                if (!File.Exists(MainPath)) return;
                for (int i = BackupCount; i > 1; i--)
                    if (File.Exists(BackupPath(i - 1))) File.Copy(BackupPath(i - 1), BackupPath(i), true);
                File.Copy(MainPath, BackupPath(1), true);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Không xoay vòng được bản sao lưu: {e.Message}");
            }
        }

        public void Save(SaveData data)
        {
            data.version = SaveData.CurrentVersion;
            data.lastSavedUtc = DateTime.UtcNow.ToString("o");
            string json = JsonUtility.ToJson(data, true);
            string tmp = MainPath + ".tmp";
            File.WriteAllText(tmp, json);
            if (File.Exists(MainPath)) File.Replace(tmp, MainPath, null);
            else File.Move(tmp, MainPath);
        }

        /// <summary>Nâng cấp save cũ khi cấu trúc thay đổi. Hiện chỉ có phiên bản 1.</summary>
        static void Migrate(SaveData data)
        {
            if (data.version > SaveData.CurrentVersion)
                Debug.LogWarning($"[Save] Save từ phiên bản mới hơn ({data.version}), có thể thiếu dữ liệu");
            if (data.home.bowlCapacity <= 0) data.home.bowlCapacity = Balance.BowlCapacity;
            // Save tạo trước khi đồ đạc kéo thả được không có toạ độ
            if (data.home.bowlX <= 0f) data.home.bowlX = HomeData.DefaultBowlX;
            if (data.home.bathX <= 0f) data.home.bathX = HomeData.DefaultBathX;
            if (data.home.sackX <= 0f) data.home.sackX = HomeData.DefaultSackX;
            if (data.home.ballX <= 0f) data.home.ballX = HomeData.DefaultBallX; // có từ M2
            if (data.home.basketX <= 0f) data.home.basketX = HomeData.DefaultBasketX; // có từ M3
            if (data.home.pinwheelX <= 0f) data.home.pinwheelX = HomeData.DefaultPinwheelX;
            if (data.home.bedX <= 0f) data.home.bedX = HomeData.DefaultBedX;
            if (data.home.millX <= 0f) data.home.millX = HomeData.DefaultMillX;
            if (data.home.signX <= 0f) data.home.signX = HomeData.DefaultSignX;
            if (data.version < 2) data.home.rareFood = Math.Max(data.home.rareFood, Balance.StarterRareFood);
            GameSim.MigrateToShop(data); // v3: xu + cửa hàng; save cũ giữ mọi đồ đã có
            data.quests ??= new QuestBoard();
            data.quests.slots ??= new System.Collections.Generic.List<QuestSlot>();
            data.catalog ??= new CatalogData();
            data.catalog.unlocked ??= new System.Collections.Generic.List<CatalogEntry>();
            data.catalog.records ??= new System.Collections.Generic.List<PetRecord>();
            data.settings ??= new SettingsData();
            if (data.home.poops == null) data.home.poops = new System.Collections.Generic.List<PoopData>();
            foreach (var p in data.pets)
            {
                if (p.counters == null) p.counters = new System.Collections.Generic.List<Counter>();
                if (p.relations == null) p.relations = new System.Collections.Generic.List<Relation>();
            }
        }
    }
}
