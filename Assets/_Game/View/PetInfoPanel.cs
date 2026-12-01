#if TM_DEBUG || UNITY_EDITOR
#define TM_DEBUG_TOOLS
#endif
using System;
using TaskbarMonster.Core;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Khung thông tin chi tiết của một con thú (mở bằng chuột phải vào thú).
    /// Nằm phía trên dải, ĐỨNG YÊN ở chỗ lúc mở (không chạy theo thú); con đang được chọn có
    /// mũi tên vàng nhấp nhô trên đầu, mũi tên này đi theo thú.
    /// Có ô đổi tên; trong lúc gõ tên, cửa sổ game tạm nhận focus bàn phím.
    /// </summary>
    [DefaultExecutionOrder(-20)] // nhận chuột trước thú và đồ đạc
    public class PetInfoPanel : MonoBehaviour
    {
        const int W = 220, H = 124;
        const int FieldMax = Names.MaxLength;

        GameSim sim;
        UiCanvas canvas;
        PetData pet;
        Func<Vector2, bool> hitTest;
        bool editing;
        string buffer = "";
        float panelX;          // cố định lúc mở
        SpriteRenderer arrow;

        public bool IsOpen => pet != null;

        /// <summary>Mép trên dải cần có (pixel màn hình) để khung mở ra không bị cắt.</summary>
        /// <remarks>Tính theo kiểu mở lên; mở xuống cần đúng chừng ấy chỗ bên dưới dải.</remarks>
        public static int TopWhenOpen => WindowService.BaseHeight + 2 * PixelText.UiScale + (H + 2) * PixelText.UiScale;

        // Bình thường khung nằm trên dải; taskbar ở đỉnh thì khung mở xuống dưới dải
        static int BottomY => WindowService.OpensDown
            ? -(H + 2) * PixelText.UiScale
            : WindowService.BaseHeight + 2 * PixelText.UiScale;

        public static PetInfoPanel Create(Transform parent, GameSim sim)
        {
            var go = new GameObject("PetInfoPanel");
            go.transform.SetParent(parent, false);
            var panel = go.AddComponent<PetInfoPanel>();
            panel.sim = sim;
            panel.canvas = new UiCanvas(go.transform, "Canvas", 40);
            var arrowGo = new GameObject("SelectArrow", typeof(SpriteRenderer));
            arrowGo.transform.SetParent(go.transform, false);
            panel.arrow = arrowGo.GetComponent<SpriteRenderer>();
            panel.arrow.sprite = PixelSprites.SelectArrow;
            panel.arrow.sortingOrder = 14;
            panel.arrow.enabled = false;
            panel.hitTest = p => panel.canvas.Contains(p);
            HitRegistry.Register(panel.hitTest);
            return panel;
        }

        void OnDestroy()
        {
            HitRegistry.Unregister(hitTest);
            if (editing) WindowService.SetKeyboardFocus(false);
        }

        public void Open(PetData p)
        {
            if (editing) EndEdit(commit: true);
            pet = p;
            // Đặt khung một lần, ngay phía trên chỗ con thú đứng lúc mở
            int u = PixelText.UiScale;
            float petX = PixelGrid.ToScreen(p.x);
            panelX = Mathf.Clamp(petX - W * u / 2f, 4f, Mathf.Max(4f, Screen.width - W * u - 4f));
        }

        public void Close()
        {
            if (editing) EndEdit(commit: true);
            pet = null;
            canvas.Hide();
            arrow.enabled = false;
        }

        void Update()
        {
            if (pet == null) return;
            if (!sim.Data.pets.Contains(pet)) // thú đã được thay bằng trứng mới
            {
                Close();
                return;
            }

            // Bấm ra ngoài khung: đóng (không "nuốt" cú bấm, để nó vẫn tác dụng lên chỗ được bấm)
            Vector2 m = InputBridge.Position;
            if ((InputBridge.Down || InputBridge.RightDown) && !InputBridge.Consumed && !canvas.Contains(m))
            {
                Close();
                return;
            }

            Draw();
            UpdateArrow();
        }

        /// <summary>Mũi tên nhấp nhô trên đầu con đang chọn, cao hơn bong bóng để không che nhau.</summary>
        void UpdateArrow()
        {
            var view = PetView.Find(pet);
            arrow.enabled = view != null;
            if (view == null) return;
            float s = PixelGrid.Scale;
            var b = view.VisualBounds;
            float bob = Mathf.Round(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 2f) * s;
            arrow.transform.position = new Vector3(Mathf.Round(b.center.x), Mathf.Round(b.max.y + 11f * s + bob), 0f);
            arrow.transform.localScale = new Vector3(s, s, 1f);
        }

        void Draw()
        {
            canvas.Begin(new Vector2(panelX, BottomY), W, H);
            canvas.Frame(0, 0, W, H, UiCanvas.Panel, UiCanvas.PanelEdge);

            // --- Hàng tiêu đề: tên + đổi tên + nút đóng ---
            int titleBase = H - 13;
            if (editing) DrawNameField(titleBase);
            else
            {
                int nameW = canvas.Text(pet.name, 6, titleBase, UiCanvas.Ink);
                if (pet.stage != Stage.Egg && !pet.dead && canvas.Button(6 + nameW + 6, H - 16, 40, 13, "Đổi tên"))
                    BeginEdit();
            }
            if (canvas.Button(W - 16, H - 16, 12, 13, "×")) { Close(); return; }
#if TM_DEBUG_TOOLS
            // Bản test: đổi dạng / đổi loài ngay để xem hình (lùi dạng, lên dạng, loài kế tiếp)
            if (!editing && !pet.dead)
            {
                if (canvas.Button(W - 74, H - 16, 12, 13, "<")) sim.DebugPrevStage(pet);
                if (canvas.Button(W - 60, H - 16, 12, 13, ">")) sim.DebugNextStage(pet);
                if (canvas.Button(W - 46, H - 16, 26, 13, "Loài")) sim.DebugCycleSpecies(pet);
            }
#endif
            canvas.Rect(4, H - 20, W - 8, 1, UiCanvas.PanelEdge, 1);

            // --- Cột trái: lý lịch ---
            int[] rows = { H - 32, H - 44, H - 56, H - 68, H - 80 };
            var species = SpeciesCatalog.Get(pet.speciesId);
            canvas.Text($"Loài: {species.DisplayName}", 6, rows[0], UiCanvas.Ink);
            canvas.Text($"Giai đoạn: {StageName(pet.stage)}", 6, rows[1], UiCanvas.Ink);
            if (pet.stage == Stage.Egg)
            {
                double left = Math.Max(0, species.HatchSeconds - pet.stageSeconds);
                canvas.Text($"Nở sau: {Duration(left)}", 6, rows[2], UiCanvas.Ink);
                canvas.Text("Chưa biết tính cách", 6, rows[3], UiCanvas.InkDim);
            }
            else
            {
                canvas.Text($"Giới tính: {(pet.gender == Gender.Male ? "Đực" : "Cái")}", 6, rows[2], UiCanvas.Ink);
                canvas.Text($"Tính cách: {PersonalityName(pet.personality)}", 6, rows[3], UiCanvas.Ink);
                canvas.Text($"Tuổi: {Duration(pet.ageSeconds)}", 6, rows[4], UiCanvas.Ink);
            }

            // --- Cột phải: nhu cầu ---
            if (pet.dead)
            {
                canvas.Text("Đã mất", 112, rows[0], new Color(0.9f, 0.4f, 0.4f));
                canvas.Text("Bấm vào mộ để", 112, rows[1], UiCanvas.InkDim);
                canvas.Text("nhận trứng mới", 112, rows[2], UiCanvas.InkDim);
            }
            else if (pet.stage != Stage.Egg)
            {
                string[] labels = { "No", "Sạch", "Vui", "Sức lực", "Sức khỏe" };
                float[] values = { pet.hunger, pet.hygiene, pet.happiness, pet.energy, pet.health };
                for (int i = 0; i < 5; i++)
                {
                    canvas.Text(labels[i], 112, rows[i], UiCanvas.InkDim);
                    canvas.Bar(150, rows[i] + 1, 44, 4, values[i]);
                    canvas.Text(Mathf.RoundToInt(values[i]).ToString(), 198, rows[i], UiCanvas.Ink);
                }
            }

            // --- Dòng dưới: bạn bè, chỉ số chiến đấu và kỷ lục ---
            if (pet.stage != Stage.Egg)
            {
                canvas.Rect(4, 38, W - 8, 1, UiCanvas.PanelEdge, 1);
                if (!pet.dead) canvas.Text(RelationLine(), 6, 27, UiCanvas.Ink);
                canvas.Rect(4, 26, W - 8, 1, UiCanvas.PanelEdge, 1);
                canvas.Text($"Sức mạnh {pet.strength}  ·  Phòng thủ {pet.defense}  ·  Tốc độ {pet.speed}", 6, 15, UiCanvas.Ink);
                canvas.Text(BottomLine(), 6, 4, UiCanvas.InkDim);
            }
            canvas.End();
        }

        /// <summary>Dòng cuối: tiến độ Alpha khi đã trưởng thành, không thì các bộ đếm.</summary>
        string BottomLine()
        {
            var species = SpeciesCatalog.Get(pet.speciesId);
            if (pet.stage == Stage.Alpha) return $"Đã tiến hóa Alpha: {species.AlphaName}";
            if (pet.stage == Stage.Adult && !pet.dead)
            {
                var (have, need) = GameSim.AlphaProgress(pet);
                return $"Tiến hóa Alpha: {have}/{need} {species.AlphaUnit}";
            }
            return $"Đã ăn {pet.GetCounter("meals")} bữa  ·  Tắm {pet.GetCounter("baths")} lần  ·  Được xoa {pet.GetCounter("petted")} lần";
        }

        // ------------------------------------------------------------------ bạn bè

        /// <summary>
        /// "Bạn thân: Mít · Bạn: Na, Bơ · Không ưa: Xoài" — mỗi nhóm tối đa 2 tên (+n),
        /// bỏ bớt nhóm cuối nếu dòng dài quá khung.
        /// </summary>
        string RelationLine()
        {
            var best = new System.Collections.Generic.List<string>();
            var friends = new System.Collections.Generic.List<string>();
            var foes = new System.Collections.Generic.List<string>();
            foreach (var r in pet.relations)
            {
                PetData other = null;
                foreach (var q in sim.Data.pets) if (q.id == r.otherId) { other = q; break; }
                if (other == null || other.dead) continue;
                switch (GameSim.KindOf(r))
                {
                    case RelationKind.BestFriend: best.Add(other.name); break;
                    case RelationKind.Friend: friends.Add(other.name); break;
                    case RelationKind.Dislike:
                    case RelationKind.Hate: foes.Add(other.name); break;
                }
            }

            string line = "";
            void Append(string label, System.Collections.Generic.List<string> names)
            {
                if (names.Count == 0) return;
                string list = string.Join(", ", names.GetRange(0, Math.Min(2, names.Count)));
                if (names.Count > 2) list += $" +{names.Count - 2}";
                string part = (line.Length > 0 ? "  ·  " : "") + $"{label}: {list}";
                if (PixelText.Measure(line + part) <= W - 12) line += part;
            }
            Append("Bạn thân", best);
            Append("Bạn", friends);
            Append("Không ưa", foes);
            if (line.Length == 0) line = pet.relations.Count == 0 ? "Chưa quen ai trong nhà" : "Chưa có bạn thân thiết";
            return line;
        }

        // ------------------------------------------------------------------ đổi tên

        void DrawNameField(int baseline)
        {
            canvas.Frame(4, H - 17, 116, 15, UiCanvas.Field, UiCanvas.ButtonColor, 1);
            int tw = canvas.Text(buffer, 7, baseline, UiCanvas.Ink);
            if (Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f) canvas.Rect(7 + tw + 1, baseline - 1, 1, 8, UiCanvas.Ink, 3); // con trỏ
            if (canvas.Button(124, H - 16, 30, 13, "Lưu")) EndEdit(commit: true);
            else if (canvas.Button(158, H - 16, 30, 13, "Hủy")) EndEdit(commit: false);
            FramePacer.RequestActive(); // con trỏ nhấp nháy và phản hồi phím cho mượt
        }

        void BeginEdit()
        {
            editing = true;
            buffer = pet.name;
            WindowService.SetKeyboardFocus(true);
        }

        void EndEdit(bool commit)
        {
            if (!editing) return;
            editing = false;
            WindowService.SetKeyboardFocus(false);
            if (commit && pet != null && buffer != pet.name) sim.Rename(pet, buffer); // tên rỗng thì Rename bỏ qua
        }

        /// <summary>
        /// Nhận phím qua IMGUI: chạy được với cả Input Manager lẫn Input System, và nhận đúng
        /// ký tự có dấu do bộ gõ (Unikey, EVKey…) gửi tới.
        /// </summary>
        void OnGUI()
        {
            if (!editing) return;
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;

            switch (e.keyCode)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    EndEdit(commit: true);
                    e.Use();
                    return;
                case KeyCode.Escape:
                    EndEdit(commit: false);
                    e.Use();
                    return;
                case KeyCode.Backspace:
                    if (buffer.Length > 0) buffer = buffer.Substring(0, buffer.Length - 1);
                    e.Use();
                    return;
            }

            char c = e.character;
            if (c != '\0' && !char.IsControl(c) && buffer.Length < FieldMax)
            {
                buffer = (buffer + c).Normalize(System.Text.NormalizationForm.FormC);
                e.Use();
            }
        }

        // ------------------------------------------------------------------ chữ hiển thị

        public static string StageName(Stage s) => s switch
        {
            Stage.Egg => "Trứng",
            Stage.Baby => "Con non",
            Stage.Teen => "Thiếu niên",
            Stage.Adult => "Trưởng thành",
            _ => "Alpha"
        };

        public static string PersonalityName(string id) => id switch
        {
            "shy" => "Nhút nhát",
            "playful" => "Nghịch ngợm",
            "friendly" => "Thân thiện",
            "aggressive" => "Hung dữ",
            "lazy" => "Lười biếng",
            _ => id
        };

        /// <summary>Thời lượng (giờ chơi) dạng "12 phút" hoặc "3,5 giờ".</summary>
        public static string Duration(double seconds)
        {
            if (seconds < 3600) return $"{Math.Max(0, (int)Math.Ceiling(seconds / 60))} phút";
            return (seconds / 3600).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " giờ";
        }
    }
}
