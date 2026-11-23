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

        /// <summary>Trả về null nếu chưa có save nào đọc được (lần đầu chơi).</summary>
        public SaveData Load()
        {
            for (int i = 0; i <= BackupCount; i++)
            {
                string path = i == 0 ? MainPath : BackupPath(i);
                if (!File.Exists(path)) continue;
                try
                {
                    var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                    if (data == null || data.pets == null || data.home == null) throw new InvalidDataException("thiếu dữ liệu");
                    if (i > 0) Debug.LogWarning($"[Save] Save chính hỏng, đã khôi phục từ {Path.GetFileName(path)}");
                    Migrate(data);
                    return data;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Save] Không đọc được {Path.GetFileName(path)}: {e.Message}");
                }
            }
            return null;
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
        }
    }
}
