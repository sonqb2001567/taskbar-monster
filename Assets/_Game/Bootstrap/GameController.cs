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
        QuestPanel quests;
        CatalogPanel catalog;
        SettingsPanel settings;
        GuidePanel guide;
        ToyTrayPanel toyTray;
        ShopPanel shop;
        SpriteRenderer speedIcon;
        readonly Dictionary<string, PetView> petViews = new Dictionary<string, PetView>();
        readonly List<string> staleViews = new List<string>();
        float autosaveTimer;

        void Awake()
        {
            // Cửa sổ cao sẵn đủ chỗ cho khung lớn nhất NGAY TỪ ĐẦU (trước khi WindowService đặt cửa
            // sổ lần đầu). Mở/đóng khung về sau chỉ là vẽ hay không vẽ, không đổi cỡ cửa sổ — đổi cỡ
            // làm Unity tạo lại bộ đệm hình và gây giật. Phần cao thêm trong suốt, click xuyên qua.
            WindowService.RequestedHeight = Mathf.Max(
                PetInfoPanel.TopWhenOpen, TrayPanel.TopWhenOpen);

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
            SoundFx.Create(transform);

            var go = new GameObject("SpeedIcon", typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            speedIcon = go.GetComponent<SpriteRenderer>();
            speedIcon.sprite = PixelSprites.IconFast;
            speedIcon.sortingOrder = 30;

            SyncPetViews();

            infoPanel = PetInfoPanel.Create(transform, Sim);
            eggShop = TrayPanel.Create<EggShopPanel>(transform, Sim, 50);
            eggShop.EggTaken += TakeEgg;
            quests = TrayPanel.Create<QuestPanel>(transform, Sim, 50);
            catalog = TrayPanel.Create<CatalogPanel>(transform, Sim, 50);
            settings = TrayPanel.Create<SettingsPanel>(transform, Sim, 50);
            settings.Changed += OnSettingsChanged;
            guide = TrayPanel.Create<GuidePanel>(transform, Sim, 50);
            toyTray = TrayPanel.Create<ToyTrayPanel>(transform, Sim, 50);
            shop = TrayPanel.Create<ShopPanel>(transform, Sim, 50);
            shop.BuyRequested += Buy;
            // Vòng chuyển bảng: Hướng dẫn ⇄ Cài đặt ⇄ Quầy trứng ⇄ Cửa hàng ⇄ Khay đồ chơi ⇄ Nhiệm vụ ⇄ Sổ tay ⇄ (Hướng dẫn)
            TrayPanel[] ring = { guide, settings, eggShop, shop, toyTray, quests, catalog };
            for (int i = 0; i < ring.Length; i++)
            {
                ring[i].Next = ring[(i + 1) % ring.Length];
                ring[i].Prev = ring[(i + ring.Length - 1) % ring.Length];
            }
            ApplySettings();

            // Lần đầu chơi: tự mở bảng Hướng dẫn một lần
            if (!Sim.Data.settings.seenGuide)
            {
                Sim.Data.settings.seenGuide = true;
                guide.Open();
            }
            PetView.InfoRequested += OnInfoRequested;
            WindowService.TrayCommandReceived += OnTrayCommand;
            home.SignTapped += () => SetMinimized(!minimized);
            if (Sim.Data.settings.minimized) SetMinimized(true); // mở game lại vẫn đang thu nhỏ
#if !TM_DEBUG_TOOLS
            timeScale = 1f; // bản phát hành không cho tua thời gian
#endif
        }

        bool minimized;
        bool hatchedWhileMinimized; // trứng nở / thú mất trong lúc thu nhỏ: báo "!" tới khi mở lại

        /// <summary>
        /// Thu dải về tấm bảng nhỏ (hoặc mở lại). Khác "Ẩn thú" ở khay: cửa sổ vẫn hiện, camera chỉ vẽ
        /// tấm bảng, chuột chỉ còn tác dụng trên tấm bảng, phần còn lại của dải click xuyên qua.
        /// Game vẫn chạy bình thường bên dưới.
        /// </summary>
        void SetMinimized(bool on)
        {
            SoundFx.Play(on ? Sfx.Minimize : Sfx.Restore);
            minimized = on;
            Sim.Data.settings.minimized = on;
            if (on) CloseAllPanels();
            else hatchedWhileMinimized = false;
            home.Minimized = on;
            InputBridge.Muted = on;
            HitRegistry.Exclusive = on ? home.SignHit : null;
            StripCamera.SetMiniMode(on);
            FramePacer.Minimized = on;
            Debug.Log($"[Game] {(on ? "Thu nhỏ dải về tấm bảng" : "Mở lại dải")}");
        }

        void OnDestroy()
        {
            InputBridge.Muted = false;
            HitRegistry.Exclusive = null;
            PetView.InfoRequested -= OnInfoRequested;
            WindowService.TrayCommandReceived -= OnTrayCommand;
        }

        void OnInfoRequested(PetData pet)
        {
            CloseAllPanels();
            infoPanel.Open(pet);
        }

        /// <summary>Mỗi lúc chỉ mở một khung, để không khung nào che khung nào.</summary>
        void CloseAllPanels()
        {
            if (infoPanel.IsOpen) infoPanel.Close();
            if (eggShop.IsOpen) eggShop.Close();
            if (quests.IsOpen) quests.Close();
            if (catalog.IsOpen) catalog.Close();
            if (settings.IsOpen) settings.Close();
            if (guide.IsOpen) guide.Close();
            if (toyTray.IsOpen) toyTray.Close();
            if (shop.IsOpen) shop.Close();
        }

        void OnTrayCommand(TrayCommand cmd)
        {
            // Mở một bảng từ menu khay khi dải đang thu nhỏ: mở lại dải trước, kẻo bảng không thấy được
            bool opensPanel = cmd == TrayCommand.OpenEggShop || cmd == TrayCommand.OpenQuests || cmd == TrayCommand.OpenCatalog
                || cmd == TrayCommand.OpenSettings || cmd == TrayCommand.OpenGuide || cmd == TrayCommand.OpenToyTray
                || cmd == TrayCommand.OpenShop;
            if (minimized && opensPanel) SetMinimized(false);
            switch (cmd)
            {
                case TrayCommand.OpenEggShop: CloseAllPanels(); eggShop.Open(); return;
                case TrayCommand.OpenQuests: CloseAllPanels(); quests.Open(); return;
                case TrayCommand.OpenCatalog: CloseAllPanels(); catalog.Open(); return;
                case TrayCommand.OpenSettings: CloseAllPanels(); settings.Open(); return;
                case TrayCommand.OpenGuide: CloseAllPanels(); guide.Open(); return;
                case TrayCommand.OpenToyTray: CloseAllPanels(); toyTray.Open(); return;
                case TrayCommand.OpenShop: CloseAllPanels(); shop.Open(); return;
                case TrayCommand.ToggleFocus:
                    Sim.Data.settings.focusMode = !Sim.Data.settings.focusMode;
                    OnSettingsChanged(true);
                    return;
            }
#if TM_DEBUG_TOOLS
            OnDebugCommand(cmd);
#endif
        }

        void OnSettingsChanged(bool save)
        {
            ApplySettings();
            if (save) SaveNow();
        }

        /// <summary>Áp dụng cài đặt: dấu tích trong menu khay, âm lượng (tập trung = tắt tiếng).</summary>
        void ApplySettings()
        {
            var st = Sim.Data.settings;
            WindowService.SetFocusModeMark(st.focusMode);
            // Tập trung không tắt hẳn loa: tiếng cảnh báo sức khỏe vẫn kêu (SoundFx tự lọc)
            AudioListener.volume = Mathf.Clamp01(st.volume);
            SoundFx.FocusMode = st.focusMode;
            WindowService.SetPlacement((StripPlacement)Mathf.Clamp(st.stripPlacement, 0, 2), st.monitor);
        }

        [ContextMenu("Mở quầy trứng")]
        void OpenEggShopFromEditor() => OnTrayCommand(TrayCommand.OpenEggShop);

        /// <summary>Mua ở Cửa hàng: đồ mới đặt ở chỗ thoáng nhất rồi rơi từ trên xuống.</summary>
        void Buy(string id)
        {
            if (!Sim.Buy(id, FindFreeSpot())) return;
            DispatchEvents(); // cho đồ rơi xuống ngay
            SaveNow();
            Debug.Log($"[Game] Mua {id}, còn {Sim.Data.home.coins} xu");
        }

        /// <summary>Lấy trứng từ quầy: đặt ở chỗ thoáng nhất và cho rơi từ trên xuống.</summary>
        void TakeEgg(string speciesId)
        {
            var egg = Sim.AddEgg(FindFreeSpot(), speciesId);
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
            if (minimized) home.SignAlert = hatchedWhileMinimized || Sim.AnyPetNeedsHelp();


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

        /// <summary>Tiếng cho sự kiện của Core (SoundFx lo khoảng nghỉ và chế độ tắt tiếng).</summary>
        static void PlaySound(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Hatched: SoundFx.Play(Sfx.Hatch); break;
                case SimEventType.Evolved: SoundFx.Play(e.Pet != null && e.Pet.stage == Stage.Alpha ? Sfx.Alpha : Sfx.Evolve); break;
                case SimEventType.Ate: SoundFx.Play(Sfx.Eat, 0.7f); break;
                case SimEventType.PoopCleaned: SoundFx.Play(Sfx.Clean); break;
                case SimEventType.Bathed: SoundFx.Play(Sfx.Splash); break;
                case SimEventType.Petted: SoundFx.Play(Sfx.Pop, 0.7f); break;
                case SimEventType.FoodAdded: SoundFx.Play(Sfx.Pour); break;
                case SimEventType.HealthLow: SoundFx.Play(Sfx.Warn); break;
                case SimEventType.HealthCritical: SoundFx.Play(Sfx.Alert); break; // khẩn: kêu cả khi tập trung
                case SimEventType.Died: SoundFx.Play(Sfx.Died); break;
                case SimEventType.Growled: SoundFx.Play(Sfx.Growl); break;
                case SimEventType.BallKicked: SoundFx.Play(Sfx.Kick, 0.7f); break;
                case SimEventType.PinwheelSpun:
                case SimEventType.MillSpun: SoundFx.Play(Sfx.Spin); break;
                case SimEventType.QuestCompleted: SoundFx.Play(Sfx.Quest); break;
                case SimEventType.ItemBought: SoundFx.Play(Sfx.Clean); break;
                case SimEventType.Sulked: SoundFx.Play(Sfx.Hmph, 0.7f); break;
            }
        }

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
            PlaySound(e);
            if (minimized && (e.Type == SimEventType.Hatched || e.Type == SimEventType.Died))
                hatchedWhileMinimized = true;
            if (e.Type == SimEventType.QuestCompleted)
                Debug.Log($"[Game] Hoàn thành nhiệm vụ, giỏ thức ăn hiếm: {Sim.Data.home.rareFood}");
            if (e.Type == SimEventType.ItemBought) home.OnItemBought(e.Tag);
            if (e.Type == SimEventType.BallKicked || e.Type == SimEventType.QuestCompleted || e.Type == SimEventType.PinwheelSpun
                || e.Type == SimEventType.MillSpun) home.OnSimEvent(e);
            if (e.Pet != null && petViews.TryGetValue(e.Pet.id, out var view))
            {
                view.OnSimEvent(e);
                if (e.Type == SimEventType.Evolved && e.Pet.stage == Stage.Alpha)
                {
                    var b = view.VisualBounds;
                    home.CelebrateAt(new Vector2(b.center.x, b.min.y)); // lên Alpha: toả khói lấp lánh
                }
            }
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
                case TrayCommand.DebugAddCoins:
                    Sim.Data.home.coins += 100;
                    Debug.Log("[Debug] +100 xu");
                    break;
                case TrayCommand.DebugAddRareFood:
                    Sim.Data.home.rareFood += 3;
                    if (!Sim.Owns(ShopIds.Basket)) Sim.Data.home.owned.Add(ShopIds.Basket);
                    Debug.Log("[Debug] +3 thức ăn hiếm");
                    break;
                case TrayCommand.DebugRerollQuests:
                    Sim.DebugRerollQuests();
                    DispatchEvents();
                    Debug.Log("[Debug] Đã đổi bộ nhiệm vụ hôm nay");
                    break;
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
