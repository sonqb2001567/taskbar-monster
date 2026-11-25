#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
#define TM_NATIVE
#endif
#if TM_DEBUG || UNITY_EDITOR
#define TM_DEBUG_TOOLS
#endif
using System;
using System.Collections.Generic;
using TaskbarMonster.Core;
using TaskbarMonster.Persistence;
using TaskbarMonster.Platform;
using TaskbarMonster.View;
using UnityEngine;

namespace TaskbarMonster
{
    /// <summary>
    /// Nối Core với Unity: giữ GameSim, gọi Tick mỗi frame, chuyển sự kiện tới view,
    /// tạo/huỷ PetView theo danh sách thú, tự lưu game.
    ///
    /// Công cụ debug (reset về trứng, tua giờ, làm đói, đổi tốc độ) chỉ có trong Editor và bản
    /// build test (menu Taskbar Monster > Build và chạy bản test). Bản phát hành không có.
    /// </summary>
    [DefaultExecutionOrder(-50)] // mô phỏng chạy trước view trong cùng frame
    public class GameController : MonoBehaviour
    {
        [Tooltip("Tua nhanh thời gian để test (Editor / bản test). Bản test: Ctrl+Alt+T đổi x1 / x60 / x600")]
        public float timeScale = 1f;

        [Tooltip("Tự lưu mỗi bao nhiêu giây (thời gian thật)")]
        public float autosaveSeconds = 60f;

        public GameSim Sim { get; private set; }

        SaveService saves;
        HomeView home;
        PetInfoPanel infoPanel;
        EggShopPanel eggShop;
        SpriteRenderer speedIcon;
        readonly Dictionary<string, PetView> petViews = new Dictionary<string, PetView>();
        readonly List<string> staleViews = new List<string>();
        float autosaveTimer;

        void Awake()
        {
            // Cửa sổ cao sẵn đủ chỗ cho khung lớn nhất NGAY TỪ ĐẦU (trước khi WindowService đặt cửa
            // sổ lần đầu). Mở/đóng khung về sau chỉ là vẽ hay không vẽ, không đổi cỡ cửa sổ — đổi cỡ
            // làm Unity tạo lại bộ đệm hình và gây giật. Phần cao thêm trong suốt, click xuyên qua.
            WindowService.RequestedHeight = Mathf.Max(PetInfoPanel.TopWhenOpen, EggShopPanel.TopWhenOpen);

            saves = new SaveService();
            var data = saves.Load();
            if (data != null)
            {
                // Không xoay vòng khi vừa khôi phục từ bản sao lưu, kẻo chép save.json hỏng đè lên bản tốt
                if (!saves.LoadedFromBackup) saves.RotateBackups();
                Debug.Log($"[Game] Đã tải save: {data.pets.Count} thú, {data.playSeconds / 3600.0:F1} giờ chơi");
            }
            else
            {
                data = GameSim.NewGame(new System.Random());
                Debug.Log("[Game] Chưa có save, bắt đầu game mới với một quả trứng");
            }

            Sim = new GameSim(data, Environment.TickCount);
            GroundView.Create(transform);
            home = HomeView.Create(transform, Sim);

            var go = new GameObject("SpeedIcon", typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            speedIcon = go.GetComponent<SpriteRenderer>();
            speedIcon.sprite = PixelSprites.IconFast;
            speedIcon.sortingOrder = 30;

            SyncPetViews();

            infoPanel = PetInfoPanel.Create(transform, Sim);
            eggShop = EggShopPanel.Create(transform, Sim);
            eggShop.EggTaken += TakeEgg;
            PetView.InfoRequested += OnInfoRequested;
            WindowService.TrayCommandReceived += OnTrayCommand;
#if !TM_DEBUG_TOOLS
            timeScale = 1f; // bản phát hành không cho tua thời gian
#endif
        }

        void OnDestroy()
        {
            PetView.InfoRequested -= OnInfoRequested;
            WindowService.TrayCommandReceived -= OnTrayCommand;
        }

        void OnInfoRequested(PetData pet)
        {
            eggShop.Close();
            infoPanel.Open(pet);
        }

        void OnTrayCommand(TrayCommand cmd)
        {
            if (cmd == TrayCommand.OpenEggShop)
            {
                infoPanel.Close();
                eggShop.Open();
                return;
            }
#if TM_DEBUG_TOOLS
            OnDebugCommand(cmd);
#endif
        }

        [ContextMenu("Mở quầy trứng")]
        void OpenEggShopFromEditor() => OnTrayCommand(TrayCommand.OpenEggShop);

        /// <summary>Lấy trứng từ quầy: đặt ở chỗ thoáng nhất và cho rơi từ trên xuống.</summary>
        void TakeEgg(string speciesId)
        {
            var egg = Sim.AddEgg(FindFreeSpot());
            if (egg == null) return;
            DispatchEvents(); // tạo PetView cho quả trứng ngay
            if (petViews.TryGetValue(egg.id, out var view)) view.DropIn();
            SaveNow();
            Debug.Log($"[Game] Lấy trứng {speciesId} ({Sim.Data.pets.Count}/{GameSim.MaxPets} ô)");
        }

        /// <summary>Vị trí x (pixel art) cách xa thú và đồ đạc nhất.</summary>
        float FindFreeSpot()
        {
            var home = Sim.Data.home;
            float roomW = Sim.RoomWidth, best = roomW * 0.5f, bestScore = -1f;
            for (float x = 12f; x <= roomW - 12f; x += 4f)
            {
                float d = Mathf.Min(Mathf.Min(Mathf.Abs(x - home.bowlX), Mathf.Abs(x - home.ballX)),
                                    Mathf.Min(Mathf.Abs(x - home.bathX), Mathf.Abs(x - home.sackX)));
                foreach (var p in Sim.Data.pets) d = Mathf.Min(d, Mathf.Abs(x - p.x));
                d += UnityEngine.Random.value * 2f; // phá thế hoà
                if (d > bestScore) { bestScore = d; best = x; }
            }
            return best;
        }

        void Update()
        {
            HandleSpeedHotkey();

            // Đợi cửa sổ đặt đúng kích thước dải, kẻo thú bị kẹp vào độ rộng cửa sổ tạm lúc khởi động
            if (!WindowService.Ready) return;

            Sim.RoomWidth = PixelGrid.RoomWidthArt;
            Sim.Tick(Time.deltaTime * Mathf.Max(0f, timeScale));
            DispatchEvents();


            if ((autosaveTimer += Time.unscaledDeltaTime) >= autosaveSeconds)
            {
                autosaveTimer = 0f;
                SaveNow();
            }

            float s = PixelGrid.Scale;
            speedIcon.enabled = timeScale > 1.01f;
            speedIcon.transform.position = new Vector3(6f * s, (PixelGrid.StripArtHeight - 6) * s, 0f);
            speedIcon.transform.localScale = new Vector3(s, s, 1f);
        }

        void OnApplicationQuit() => SaveNow();

        void SaveNow()
        {
            try
            {
                saves.Save(Sim.Data);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Lưu thất bại: {e.Message}");
            }
        }

        void DispatchEvents()
        {
            if (Sim.Events.Count == 0) return;
            foreach (var e in Sim.Events) Dispatch(e);
            Sim.Events.Clear();
        }

        void Dispatch(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.NewEgg:
                    SyncPetViews();
                    break;
                case SimEventType.Died:
                case SimEventType.HealthLow:
                case SimEventType.HealthCritical:
                case SimEventType.Hatched:
                case SimEventType.Evolved:
                    Debug.Log($"[Game] {e} (stage {e.Pet?.stage}, {Sim.Data.playSeconds / 3600.0:F2} giờ chơi)");
                    break;
            }
            if (e.Type == SimEventType.BallKicked) home.OnSimEvent(e);
            if (e.Pet != null && petViews.TryGetValue(e.Pet.id, out var view)) view.OnSimEvent(e);
        }

        void SyncPetViews()
        {
            staleViews.Clear();
            staleViews.AddRange(petViews.Keys);
            foreach (var pet in Sim.Data.pets)
            {
                if (!petViews.ContainsKey(pet.id)) petViews[pet.id] = PetView.Create(transform, Sim, pet);
                staleViews.Remove(pet.id);
            }
            foreach (var id in staleViews)
            {
                Destroy(petViews[id].gameObject);
                petViews.Remove(id);
            }
        }

#if TM_DEBUG_TOOLS
        // ------------------------------------------------------------------ công cụ debug

        void OnDebugCommand(TrayCommand cmd)
        {
            switch (cmd)
            {
                case TrayCommand.DebugResetToEgg: DebugResetToEgg(); break;
                case TrayCommand.DebugSkipHour: DebugSkipHour(); break;
                case TrayCommand.DebugMakeHungry: DebugMakeHungry(); break;
                case TrayCommand.DebugSpeed1: SetSpeed(1f); break;
                case TrayCommand.DebugSpeed60: SetSpeed(60f); break;
                case TrayCommand.DebugSpeed600: SetSpeed(600f); break;
            }
        }

        [ContextMenu("Debug/Bắt đầu lại từ trứng")]
        void DebugResetToEgg()
        {
            Sim.DebugResetToEgg();
            DispatchEvents();
            SaveNow();
            Debug.Log("[Debug] Bắt đầu lại từ trứng");
        }

        [ContextMenu("Debug/Tua 1 giờ chơi")]
        void DebugSkipHour()
        {
            for (int i = 0; i < 3600; i++) Sim.Tick(1f);
            DispatchEvents();
            Debug.Log("[Debug] Đã tua 1 giờ chơi");
        }

        [ContextMenu("Debug/Làm thú đói ngay")]
        void DebugMakeHungry()
        {
            Sim.DebugMakeHungry();
            Debug.Log("[Debug] Hunger của mọi con đã nở hạ xuống 35");
        }

        void SetSpeed(float speed)
        {
            timeScale = speed;
#if TM_NATIVE
            TrayIcon.DebugSpeed = Mathf.RoundToInt(speed);
#endif
            Debug.Log($"[Debug] Tốc độ thời gian x{speed}");
        }
#endif

#if TM_NATIVE && TM_DEBUG
        static readonly float[] DebugSpeeds = { 1f, 60f, 600f };
        bool prevSpeedKey;

        void HandleSpeedHotkey()
        {
            bool down = Win32.IsKeyDown(Win32.VK_CONTROL) && Win32.IsKeyDown(Win32.VK_MENU) && Win32.IsKeyDown('T');
            if (down && !prevSpeedKey)
            {
                int current = Array.IndexOf(DebugSpeeds, timeScale); // có thể đã đổi từ menu khay
                SetSpeed(DebugSpeeds[(current + 1) % DebugSpeeds.Length]);
            }
            prevSpeedKey = down;
        }
#else
        void HandleSpeedHotkey() { } // Editor: chỉnh timeScale ở Inspector của GameRoot; bản phát hành: không có
#endif
    }
}
