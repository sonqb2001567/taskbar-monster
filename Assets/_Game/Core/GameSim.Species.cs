using System;

namespace TaskbarMonster.Core
{
    /// <summary>
    /// Nét riêng của loài (chồng lên tính cách), tiến hoá Alpha và công cụ debug đổi dạng / đổi loài.
    /// </summary>
    public sealed partial class GameSim
    {
        static SpeciesData Sp(PetData p) => SpeciesCatalog.Get(p.speciesId);

        /// <summary>Tắm xong có vui không: loài quyết định trước, không thì theo tính cách.</summary>
        static bool LikesBath(PetData p)
        {
            var bath = Sp(p).Bath;
            if (bath == BathPref.Loves) return true;
            if (bath == BathPref.Hates) return false;
            return Pd(p).LikesBath;
        }

        /// <summary>Độ hay trêu: theo tính cách, loài nhân thêm và cộng một nền (rồng vẫn trêu dù hiền).</summary>
        static float TeaseOf(PetData p)
        {
            var sp = Sp(p);
            return Pd(p).Tease * sp.TeaseMul + sp.TeaseBase;
        }

        /// <summary>Con trưởng thành đã đủ bộ đếm của loài để tiến hoá Alpha chưa.</summary>
        static bool AlphaReady(PetData p)
        {
            var sp = Sp(p);
            return sp.AlphaThreshold > 0 && p.GetCounter(sp.AlphaCounter) >= sp.AlphaThreshold;
        }

        /// <summary>Tiến độ Alpha (đã có, cần có), để khung thông tin hiện "37/150 cú đá bóng".</summary>
        public static (int have, int need) AlphaProgress(PetData p)
        {
            var sp = Sp(p);
            return (Math.Min(p.GetCounter(sp.AlphaCounter), sp.AlphaThreshold), sp.AlphaThreshold);
        }

        // ------------------------------------------------------------------ debug (chỉ gọi từ bản test)

        /// <summary>Debug: lên ngay dạng sau (trứng nở, đủ Growth, hoặc thẳng lên Alpha). False nếu không lên được.</summary>
        public bool DebugNextStage(PetData p)
        {
            if (p == null || p.dead) return false;
            var sp = Sp(p);
            switch (p.stage)
            {
                case Stage.Egg:
                    Hatch(p, Runtime(p));
                    return true;
                case Stage.Baby:
                    p.growth = Math.Max(p.growth, sp.TeenGrowth);
                    CheckEvolve(p);
                    return true;
                case Stage.Teen:
                    p.growth = Math.Max(p.growth, sp.AdultGrowth);
                    CheckEvolve(p);
                    return true;
                case Stage.Adult:
                    SetStage(p, Stage.Alpha, SimEventType.Evolved);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Debug: lùi về dạng trước (để xem lại hình). Chỉ số đã có giữ nguyên.</summary>
        public bool DebugPrevStage(PetData p)
        {
            if (p == null || p.dead || p.stage == Stage.Egg) return false;
            var sp = Sp(p);
            switch (p.stage)
            {
                case Stage.Alpha:
                    p.stage = Stage.Adult;
                    break;
                case Stage.Adult:
                    p.stage = Stage.Teen;
                    p.growth = sp.TeenGrowth;
                    break;
                case Stage.Teen:
                    p.stage = Stage.Baby;
                    p.growth = 0f;
                    break;
                case Stage.Baby:
                    // Về lại trứng: bỏ trạng thái đang làm, ấp lại từ đầu
                    p.stage = Stage.Egg;
                    p.growth = 0f;
                    p.asleep = false;
                    runtimes.Remove(p.id);
                    relationsDirty = true;
                    break;
            }
            p.stageSeconds = 0;
            return true;
        }

        /// <summary>Debug: đổi sang loài kế tiếp, giữ nguyên giai đoạn (mở ô Sổ tay tương ứng).</summary>
        public void DebugCycleSpecies(PetData p)
        {
            if (p == null || p.dead) return;
            p.speciesId = SpeciesCatalog.Next(p.speciesId).Id;
            var rec = FindRecord(p.id);
            if (rec != null) rec.speciesId = p.speciesId;
            if (p.stage != Stage.Egg)
                for (var s = Stage.Baby; s <= p.stage; s++) Unlock(p, s);
        }
    }
}
