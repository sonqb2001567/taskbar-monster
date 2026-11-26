using System;
using System.Collections.Generic;
using TaskbarMonster.Core;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>
    /// Sổ tay, hai thẻ:
    ///   - Loài: mỗi loài một trang, 4 ô Con non / Thiếu niên / Trưởng thành / Alpha. Ô chưa mở là
    ///     bóng tối kèm gợi ý (ô Alpha gợi ý mơ hồ cách tiến hoá).
    ///   - Kỷ niệm: hồ sơ mọi con đã nở, con còn sống trước, con đã mất vẫn ở lại.
    /// </summary>
    public class CatalogPanel : TrayPanel
    {
        const int PerPage = 3;
        static readonly Stage[] Slots = { Stage.Baby, Stage.Teen, Stage.Adult, Stage.Alpha };

        public override string Title => "Sổ tay";

        bool memories;
        int page, speciesPage;
        readonly List<PetRecord> sorted = new List<PetRecord>();

        public override void Open()
        {
            base.Open();
            page = 0;
        }

        protected override void Draw()
        {
            // Hai thẻ trang, cạnh tiêu đề
            if (canvas.Tab(40, H - 16, 34, 13, "Loài", !memories)) memories = false;
            if (canvas.Tab(78, H - 16, 46, 13, "Kỷ niệm", memories)) { memories = true; page = 0; }

            if (memories) DrawMemories();
            else DrawSpecies();
        }

        // ------------------------------------------------------------------ trang loài

        void DrawSpecies()
        {
            var all = SpeciesCatalog.All;
            speciesPage = Pager(Mathf.Clamp(speciesPage, 0, all.Length - 1), all.Length);
            var species = all[speciesPage];
            const int slotW = 53, slotH = 64, top = ContentTop - 14;

            int opened = 0;
            foreach (var s in Slots) if (sim.IsUnlocked(species.Id, s)) opened++;
            string head = $"{species.DisplayName}  ·  đã mở {opened}/4 ô";
            if (sim.IsUnlocked(species.Id, Stage.Alpha)) head += $"  ·  Alpha: {species.AlphaName}";
            canvas.Text(head, 6, ContentTop - 10, UiCanvas.Ink);

            for (int i = 0; i < Slots.Length; i++)
            {
                int x = 5 + i * (slotW + 2), y = top - slotH;
                canvas.Frame(x, y, slotW, slotH, UiCanvas.Field, UiCanvas.PanelEdge, 1);
                Stage stage = Slots[i];
                bool open = sim.IsUnlocked(species.Id, stage);

                // Hình: thú thật nếu đã mở, bóng tối nếu chưa
                Color tint = open ? Color.white : (Color)new Color32(52, 60, 74, 255);
                canvas.DrawSprite(PixelSprites.Pet(species.Id, stage, false), x + slotW / 2, y + 24, tint, 2, 2);
                if (!open) canvas.Text("?", x + slotW / 2 - 2, y + 32, UiCanvas.InkDim, 4);

                string name = PetInfoPanel.StageName(stage);
                string hint = open ? "" : stage == Stage.Alpha ? species.AlphaHint
                    : stage == Stage.Baby ? "Ấp trứng" : "Nuôi lớn";
                canvas.Text(name, x + (slotW - PixelText.Measure(name)) / 2, y + 13, open ? UiCanvas.Ink : UiCanvas.InkDim, 3);
                if (hint.Length > 0) canvas.Text(hint, x + (slotW - PixelText.Measure(hint)) / 2, y + 2, UiCanvas.InkDim, 3);
            }
        }

        // ------------------------------------------------------------------ trang kỷ niệm

        void DrawMemories()
        {
            sorted.Clear();
            foreach (var r in sim.Data.catalog.records) if (!r.died) sorted.Add(r);
            foreach (var r in sim.Data.catalog.records) if (r.died) sorted.Add(r);

            if (sorted.Count == 0)
            {
                canvas.Text("Chưa có con nào nở.", 6, ContentTop - 12, UiCanvas.InkDim);
                return;
            }

            int pages = (sorted.Count + PerPage - 1) / PerPage;
            page = Pager(Mathf.Clamp(page, 0, pages - 1), pages);
            const int rowH = 27;
            for (int i = 0; i < PerPage; i++)
            {
                int idx = page * PerPage + i;
                if (idx >= sorted.Count) break;
                var r = sorted[idx];
                int y = ContentTop - (i + 1) * rowH;

                var species = SpeciesCatalog.Get(r.speciesId);
                canvas.Text($"{r.name}  ·  {species.DisplayName} {PetInfoPanel.StageName(r.highestStage).ToLowerInvariant()}",
                    6, y + 15, r.died ? UiCanvas.InkDim : UiCanvas.Ink);
                string status = r.died ? "Đã mất" : "Đang sống";
                var statusColor = r.died ? new Color(0.9f, 0.45f, 0.45f) : new Color(0.45f, 0.85f, 0.5f);
                canvas.Text(status, W - 6 - PixelText.Measure(status), y + 15, statusColor);

                var parts = new List<string>();
                string hatched = LocalDate(r.hatchedUtc);
                parts.Add(hatched != null ? $"Nở {hatched}" : "Nở trước khi có sổ tay");
                if (r.died && LocalDate(r.diedUtc) is string died) parts.Add($"mất {died}");
                parts.Add(PetInfoPanel.PersonalityName(r.personality));
                string friend = r.died ? r.bestFriend : LiveBestFriend(r.id);
                if (!string.IsNullOrEmpty(friend)) parts.Add($"Bạn: {friend}");
                canvas.Text(string.Join("  ·  ", parts), 6, y + 4, UiCanvas.InkDim);
            }
        }

        string LiveBestFriend(string id)
        {
            foreach (var p in sim.Data.pets) if (p.id == id) return sim.BestFriendName(p);
            return null;
        }
    }
}
