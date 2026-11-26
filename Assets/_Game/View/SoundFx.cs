using System;
using System.Collections.Generic;
using TaskbarMonster.Platform;
using UnityEngine;

namespace TaskbarMonster.View
{
    /// <summary>Các tiếng trong game.</summary>
    public enum Sfx
    {
        Click, Pop, Hatch, Evolve, Alpha, Eat, RareEat, Splash, Kick, Spin, Clean, Pour,
        PickUp, Drop, Hop, Growl, Hmph, Quest, Warn, Alert, Died, Minimize, Restore, ItemDrop
    }

    /// <summary>
    /// Âm thanh 8-bit tổng hợp bằng code lúc khởi động (sóng vuông, tam giác, nhiễu + đường bao
    /// âm lượng, trượt cao độ) — không cần file âm thanh nào. Mỗi tiếng ngắn dưới nửa giây.
    ///
    /// Khi nào kêu:
    ///   - Bình thường: mọi tiếng, mỗi loại có khoảng nghỉ tối thiểu để 12 con không ồn.
    ///   - Chế độ tập trung: chỉ tiếng cảnh báo khẩn (sức khỏe dưới 10).
    ///   - Dải đang ẩn (khay / toàn màn hình) hoặc thu về tấm bảng: chỉ cảnh báo, trứng nở, thú mất.
    /// Âm lượng chung lấy từ Cài đặt (AudioListener.volume).
    /// </summary>
    public class SoundFx : MonoBehaviour
    {
        const int Rate = 22050;
        const int Voices = 6;

        static SoundFx instance;

        /// <summary>Chế độ tập trung (GameController cập nhật theo Cài đặt).</summary>
        public static bool FocusMode { get; set; }

        readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        readonly Dictionary<Sfx, float> lastPlayed = new Dictionary<Sfx, float>();
        AudioSource[] voices;
        int nextVoice;

        public static SoundFx Create(Transform parent)
        {
            var go = new GameObject("SoundFx");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<SoundFx>();
            instance = fx;
            if (FindAnyObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
            fx.voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                fx.voices[i] = src;
            }
            foreach (Sfx s in Enum.GetValues(typeof(Sfx))) fx.clips[s] = Build(s);
            return fx;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Phát một tiếng (bỏ qua nếu đang trong khoảng nghỉ hoặc bị tắt theo chế độ).</summary>
        public static void Play(Sfx s, float volume = 1f) => instance?.PlayInternal(s, volume);

        void PlayInternal(Sfx s, float volume)
        {
            bool urgent = s == Sfx.Alert;
            if (FocusMode && !urgent) return;
            bool hidden = FramePacer.Hidden || FramePacer.Minimized;
            if (hidden && !(urgent || s == Sfx.Hatch || s == Sfx.Died || s == Sfx.Minimize || s == Sfx.Restore)) return;

            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(s, out float last) && now - last < Cooldown(s)) return;
            lastPlayed[s] = now;

            // Lấy giọng đang rảnh, hết thì giành giọng cũ nhất
            AudioSource src = null;
            for (int i = 0; i < voices.Length; i++)
            {
                var v = voices[(nextVoice + i) % voices.Length];
                if (!v.isPlaying) { src = v; break; }
            }
            if (src == null) src = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;

            src.clip = clips[s];
            src.volume = Mathf.Clamp01(volume) * BaseVolume(s);
            src.pitch = Jitter(s) ? UnityEngine.Random.Range(0.94f, 1.06f) : 1f; // mỗi lần nghe hơi khác
            src.Play();
        }

        static float Cooldown(Sfx s) => s switch
        {
            Sfx.Spin => 0.6f,
            Sfx.Pour => 0.1f,
            Sfx.Eat => 0.35f,
            Sfx.Growl => 2f,
            Sfx.Pop => 0.12f,
            Sfx.Kick => 0.12f,
            Sfx.Alert => 1.5f,
            _ => 0.06f
        };

        static float BaseVolume(Sfx s) => s switch
        {
            Sfx.Spin => 0.35f,
            Sfx.Pour => 0.4f,
            Sfx.Growl => 0.45f,
            Sfx.Click => 0.5f,
            Sfx.ItemDrop => 0.5f,
            _ => 0.8f
        };

        static bool Jitter(Sfx s) => s == Sfx.Pop || s == Sfx.Eat || s == Sfx.Kick || s == Sfx.Hop
                                     || s == Sfx.Drop || s == Sfx.Pour || s == Sfx.Spin || s == Sfx.Hmph;

        // ------------------------------------------------------------------ tổng hợp

        enum Wave { Square, Triangle, Noise }

        /// <summary>Một nốt: sóng, tần số đầu → cuối (trượt), dài bao lâu, to bao nhiêu.</summary>
        readonly struct Note
        {
            public readonly Wave Wave;
            public readonly float From, To, Seconds, Volume;
            public Note(Wave wave, float from, float to, float seconds, float volume = 1f)
            {
                Wave = wave; From = from; To = to; Seconds = seconds; Volume = volume;
            }
        }

        static Note Sq(float f, float s, float v = 1f) => new Note(Wave.Square, f, f, s, v);
        static Note Sq(float f, float t, float s, float v) => new Note(Wave.Square, f, t, s, v);
        static Note Tri(float f, float s, float v = 1f) => new Note(Wave.Triangle, f, f, s, v);
        static Note Tri(float f, float t, float s, float v) => new Note(Wave.Triangle, f, t, s, v);
        static Note Noise(float s, float v = 1f, float smooth = 0f) => new Note(Wave.Noise, smooth, smooth, s, v);
        static Note Rest(float s) => new Note(Wave.Square, 0f, 0f, s, 0f);

        // Nốt nhạc (Hz)
        const float C4 = 261.6f, E4 = 329.6f, G4 = 392f, C5 = 523.3f, E5 = 659.3f, G5 = 784f,
                    C6 = 1046.5f, E6 = 1318.5f, G6 = 1568f, C7 = 2093f, E7 = 2637f;

        static AudioClip Build(Sfx s)
        {
            Note[] notes = s switch
            {
                Sfx.Click => new[] { Sq(1200f, 0.025f, 0.6f) },
                Sfx.Pop => new[] { Tri(880f, 1400f, 0.07f, 1f) },
                Sfx.Hatch => new[] { Sq(C5, 0.06f), Sq(E5, 0.06f), Sq(G5, 0.06f), Sq(C6, 0.14f) },
                Sfx.Evolve => new[] { Tri(C5, 0.07f), Tri(E5, 0.07f), Tri(G5, 0.07f), Tri(C6, 0.07f), Tri(E6, 0.2f) },
                Sfx.Alpha => new[] { Sq(G4, 0.09f), Sq(C5, 0.09f), Sq(E5, 0.09f), Sq(G5, 0.09f), Rest(0.03f),
                                     Sq(C6, 0.3f), Tri(G6, 0.12f, 0.6f) },
                Sfx.Eat => new[] { Sq(330f, 220f, 0.05f, 0.8f), Rest(0.04f), Sq(330f, 220f, 0.05f, 0.8f) },
                Sfx.RareEat => new[] { Tri(G6, 0.05f), Tri(C7, 0.05f), Tri(E7, 0.12f) },
                Sfx.Splash => new[] { Noise(0.12f, 0.8f, 0.5f), Tri(600f, 950f, 0.06f, 0.7f), Tri(700f, 1100f, 0.06f, 0.6f) },
                Sfx.Kick => new[] { Sq(240f, 110f, 0.07f, 1f), Noise(0.02f, 0.4f) },
                Sfx.Spin => new[] { Noise(0.25f, 0.6f, 0.85f) },
                Sfx.Clean => new[] { Tri(C6, G6, 0.08f, 1f), Tri(C7, 0.12f, 0.6f) },
                Sfx.Pour => new[] { Noise(0.03f, 0.7f, 0.2f) },
                Sfx.PickUp => new[] { Tri(440f, 900f, 0.08f, 1f) },
                Sfx.Drop => new[] { Tri(330f, 150f, 0.08f, 1f) },
                Sfx.Hop => new[] { Sq(400f, 800f, 0.07f, 0.6f) },
                Sfx.Growl => new[] { Sq(90f, 70f, 0.35f, 0.8f) },
                Sfx.Hmph => new[] { Tri(460f, 320f, 0.12f, 1f) },
                Sfx.Quest => new[] { Sq(E5, 0.07f), Sq(G5, 0.07f), Sq(E6, 0.07f), Sq(C6, 0.18f) },
                Sfx.Warn => new[] { Sq(660f, 0.1f, 0.8f) },
                Sfx.Alert => new[] { Sq(880f, 0.09f), Rest(0.06f), Sq(880f, 0.09f) },
                Sfx.Died => new[] { Tri(G4, 0.18f), Tri(E4, 0.18f), Tri(C4, 0.32f) },
                Sfx.Minimize => new[] { Tri(880f, 440f, 0.12f, 0.8f) },
                Sfx.Restore => new[] { Tri(440f, 880f, 0.12f, 0.8f) },
                Sfx.ItemDrop => new[] { Noise(0.04f, 0.6f, 0.7f), Tri(200f, 120f, 0.04f, 0.6f) },
                _ => new[] { Sq(440f, 0.05f) }
            };
            if (s == Sfx.Growl) return Render(s.ToString(), notes, tremolo: 18f);
            return Render(s.ToString(), notes);
        }

        /// <summary>Ghép các nốt thành một AudioClip mono. Mỗi nốt có đường bao: lên nhanh, xuống dần.</summary>
        static AudioClip Render(string name, Note[] notes, float tremolo = 0f)
        {
            int total = 0;
            foreach (var n in notes) total += Mathf.CeilToInt(n.Seconds * Rate);
            var data = new float[total];
            var rng = new System.Random(name.GetHashCode());
            int at = 0;
            double phase = 0;
            float lowpass = 0f;
            foreach (var n in notes)
            {
                int len = Mathf.CeilToInt(n.Seconds * Rate);
                int attack = Mathf.Min(len / 4, Rate / 400); // ~2.5 ms, tránh tiếng "tách"
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)len;
                    float env = (i < attack ? i / (float)attack : 1f) * (1f - t) * (1f - t * 0.3f);
                    float f = Mathf.Lerp(n.From, n.To, t);
                    float v;
                    switch (n.Wave)
                    {
                        case Wave.Square:
                            phase += f / Rate;
                            v = n.Volume <= 0f ? 0f : (phase % 1.0 < 0.5 ? 0.5f : -0.5f);
                            break;
                        case Wave.Triangle:
                            phase += f / Rate;
                            double p = phase % 1.0;
                            v = (float)(p < 0.5 ? 4 * p - 1 : 3 - 4 * p) * 0.7f;
                            break;
                        default:
                            // From giữ độ "mềm" của nhiễu: lọc thông thấp đơn giản
                            float raw = (float)(rng.NextDouble() * 2 - 1);
                            lowpass = Mathf.Lerp(raw, lowpass, n.From);
                            v = lowpass * 0.6f;
                            break;
                    }
                    if (tremolo > 0f) v *= 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * tremolo * (at + i) / Rate);
                    data[at + i] = v * env * n.Volume * 0.5f;
                }
                at += len;
            }
            var clip = AudioClip.Create("sfx_" + name, total, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
