#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
#define TM_NATIVE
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
    /// </summary>
    [DefaultExecutionOrder(-50)] // mô phỏng chạy trước view trong cùng frame
    public class GameController : MonoBehaviour
    {
        [Tooltip("Tua nhanh thời gian để test. Bản build: Ctrl+Alt+T đổi x1 / x60 / x600")]
        public float timeScale = 1f;

        [Tooltip("Tự lưu mỗi bao nhiêu giây (thời gian thật)")]
        public float autosaveSeconds = 60f;

        public GameSim Sim { get; private set; }

        SaveService saves;
        HomeView home;
        SpriteRenderer speedIcon;
        readonly Dictionary<string, PetView> petViews = new Dictionary<string, PetView>();
        readonly List<string> staleViews = new List<string>();
        float autosaveTimer;

        void Awake()
        {
            saves = new SaveService();
            var data = saves.Load();
            if (data != null)
            {
                saves.RotateBackups();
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
        }

        void Update()
        {
            HandleSpeedHotkey();

            // Đợi cửa sổ đặt đúng kích thước dải, kẻo thú bị kẹp vào độ rộng cửa sổ tạm lúc khởi động
            if (!WindowService.Ready) return;

            Sim.RoomWidth = PixelGrid.RoomWidthArt;
            Sim.Tick(Time.deltaTime * Mathf.Max(0f, timeScale));

            if (Sim.Events.Count > 0)
            {
                foreach (var e in Sim.Events) Dispatch(e);
                Sim.Events.Clear();
            }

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

#if TM_NATIVE
        static readonly float[] DebugSpeeds = { 1f, 60f, 600f };
        int speedIndex;
        bool prevSpeedKey;

        void HandleSpeedHotkey()
        {
            bool down = Win32.IsKeyDown(Win32.VK_CONTROL) && Win32.IsKeyDown(Win32.VK_MENU) && Win32.IsKeyDown('T');
            if (down && !prevSpeedKey)
            {
                speedIndex = (speedIndex + 1) % DebugSpeeds.Length;
                timeScale = DebugSpeeds[speedIndex];
                Debug.Log($"[Game] Tốc độ thời gian x{timeScale}");
            }
            prevSpeedKey = down;
        }
#else
        void HandleSpeedHotkey() { } // trong Editor: chỉnh timeScale ở Inspector của GameRoot
#endif
    }
}
