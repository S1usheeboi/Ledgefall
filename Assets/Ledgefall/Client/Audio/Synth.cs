using System;

namespace Ledgefall.Client
{
    public enum Sfx { Move, Select, Back, Swing, HitLight, HitMedium, HitHeavy, Block, Parry, ShieldBreak, Jump, DoubleJump, Land, Dodge, Shoot, Teleport, Ledge, Ko, Respawn, Count, Go, Wave, Finish, Total }
    public enum Music { Menu, Battle, Boss }

    /// <summary>
    /// Makes every sound from scratch at start-up, so the project ships no third-party audio.
    /// To use recorded sounds instead, drop a clip named after the enum value in Resources/Audio.
    /// </summary>
    public static class Synth
    {
        public const int Rate = 44100;
        private const double Tau = Math.PI * 2;

        public static float[] Render(Sfx s)
        {
            switch (s)
            {
                case Sfx.Move: return Tone(0.05, 620, 700, 0.25, 0, 8);
                case Sfx.Select: return Mix(Tone(0.12, 660, 660, 0.3, 0, 6), Tone(0.16, 990, 990, 0.25, 0, 6), 0.05);
                case Sfx.Back: return Tone(0.13, 520, 330, 0.3, 0, 6);
                case Sfx.Swing: return Tone(0.13, 500, 160, 0.03, 0.4, 5);
                case Sfx.HitLight: return Tone(0.12, 300, 110, 0.55, 0.5, 9);
                case Sfx.HitMedium: return Tone(0.2, 230, 65, 0.75, 0.55, 7);
                case Sfx.HitHeavy: return Mix(Tone(0.42, 170, 36, 0.95, 0.55, 5), Tone(0.08, 1300, 240, 0.4, 0.6, 9), 0);
                case Sfx.Block: return Tone(0.12, 780, 420, 0.35, 0.18, 9);
                case Sfx.Parry: return Mix(Tone(0.4, 1480, 1480, 0.32, 0, 6), Tone(0.4, 2220, 2220, 0.2, 0, 7), 0.02);
                case Sfx.ShieldBreak: return Mix(Tone(0.6, 900, 90, 0.5, 0.45, 3), Tone(0.5, 1300, 200, 0.3, 0.3, 4), 0.06);
                case Sfx.Jump: return Tone(0.13, 240, 470, 0.28, 0.06, 6);
                case Sfx.DoubleJump: return Tone(0.16, 360, 760, 0.28, 0.08, 6);
                case Sfx.Land: return Tone(0.08, 130, 60, 0.35, 0.3, 9);
                case Sfx.Dodge: return Tone(0.16, 820, 380, 0.04, 0.28, 5);
                case Sfx.Shoot: return Tone(0.2, 820, 260, 0.34, 0.14, 6);
                case Sfx.Teleport: return Tone(0.24, 280, 1800, 0.28, 0.12, 4);
                case Sfx.Ledge: return Tone(0.09, 420, 520, 0.35, 0.18, 8);
                case Sfx.Ko: return Mix(Tone(1.1, 120, 28, 1, 0.7, 2.6), Tone(0.7, 900, 60, 0.4, 0.35, 3.5), 0);
                case Sfx.Respawn: return Mix(Tone(0.3, 520, 520, 0.22, 0, 4), Tone(0.4, 780, 780, 0.22, 0, 4), 0.1);
                case Sfx.Count: return Tone(0.18, 440, 440, 0.4, 0, 6);
                case Sfx.Go: return Mix(Tone(0.5, 880, 880, 0.4, 0, 4), Tone(0.5, 1108, 1108, 0.3, 0, 4), 0);
                case Sfx.Wave: return Mix(Tone(0.35, 392, 392, 0.4, 0, 4), Tone(0.5, 587, 587, 0.4, 0, 4), 0.14);
                default: return Mix(Mix(Tone(0.5, 523, 523, 0.35, 0, 3), Tone(0.6, 659, 659, 0.35, 0, 3), 0.14), Tone(0.9, 784, 784, 0.4, 0, 2.5), 0.28);
            }
        }

        private static float[] Tone(double seconds, double from, double to, double body, double noise, double decay)
        {
            var data = new float[(int)(seconds * Rate)];
            var random = new Random(17);
            double phase = 0, low = 0;
            for (int i = 0; i < data.Length; i++)
            {
                double t = i / (double)data.Length, freq = from * Math.Pow(to / from, t);
                phase += freq / Rate;
                double wave = Math.Sin(phase * Tau) + 0.35 * Math.Sin(phase * Tau * 2) + 0.12 * Math.Sin(phase * Tau * 3);
                low += (random.NextDouble() * 2 - 1 - low) * Math.Min(1, 0.08 + freq / 2500);
                double env = Math.Exp(-decay * t) * Math.Min(1, i / 60.0) * Math.Min(1, (data.Length - i) / 200.0);
                data[i] = (float)(Math.Tanh(wave * body + low * noise * 1.6) * env * 0.85);
            }
            return data;
        }

        private static float[] Mix(float[] a, float[] b, double delay)
        {
            int off = (int)(delay * Rate);
            var r = new float[Math.Max(a.Length, b.Length + off)];
            for (int i = 0; i < a.Length; i++) r[i] += a[i];
            for (int i = 0; i < b.Length; i++) r[i + off] += b[i];
            for (int i = 0; i < r.Length; i++) r[i] = (float)Math.Tanh(r[i]);
            return r;
        }

        /// <summary>A seamless loop: bass, arpeggio, melody and drums over a chord progression.</summary>
        public static float[] Render(Music m)
        {
            double bpm = m == Music.Menu ? 92 : m == Music.Battle ? 138 : 152;
            int[][] chords = m == Music.Menu ? new[] { new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 64 }, new[] { 48, 55, 60, 64 }, new[] { 55, 59, 62, 65 } }
                : m == Music.Battle ? new[] { new[] { 50, 57, 62, 65 }, new[] { 53, 57, 60, 65 }, new[] { 48, 55, 60, 64 }, new[] { 55, 58, 62, 67 }, new[] { 50, 57, 62, 65 }, new[] { 46, 53, 58, 62 }, new[] { 48, 55, 60, 64 }, new[] { 57, 61, 64, 67 } }
                : new[] { new[] { 45, 52, 57, 60 }, new[] { 45, 52, 57, 60 }, new[] { 46, 53, 58, 62 }, new[] { 44, 50, 56, 59 } };
            int[] tune = m == Music.Menu ? new[] { 76, 0, 0, 74, 72, 0, 69, 0, 72, 0, 0, 0, 0, 0, 0, 0, 72, 0, 74, 0, 76, 0, 0, 79, 74, 0, 0, 0, 0, 0, 0, 0 }
                : m == Music.Battle ? new[] { 74, 0, 74, 77, 0, 74, 72, 0, 69, 0, 72, 0, 74, 0, 0, 0, 77, 0, 77, 79, 0, 77, 74, 0, 72, 0, 70, 72, 0, 0, 0, 0, 81, 0, 79, 0, 77, 0, 74, 0, 77, 0, 74, 72, 0, 70, 0, 0, 72, 0, 74, 0, 76, 0, 79, 0, 76, 0, 73, 0, 69, 0, 0, 0 }
                : new[] { 69, 0, 68, 69, 0, 0, 72, 0, 69, 0, 68, 69, 0, 0, 64, 0, 70, 0, 69, 70, 0, 0, 74, 0, 68, 0, 71, 0, 74, 0, 77, 0 };
            double step = 60 / bpm / 4;
            int stepLen = (int)(step * Rate), steps = chords.Length * 16 * (chords.Length == 4 ? 2 : 1);
            var mix = new double[stepLen * steps];
            var random = new Random(3);
            void Note(int at, int midi, double len, double vol, int shape)
            {
                double f = 440 * Math.Pow(2, (midi - 69) / 12.0);
                int n = (int)(len * Rate);
                for (int i = 0; i < n; i++)
                {
                    double t = i / (double)Rate, p = t * f, saw = 2 * (p - Math.Floor(p + 0.5)), v;
                    if (shape == 0) v = Math.Sin(p * Tau) + 0.3 * Math.Sin(p * Tau * 2);                         // Bass
                    else if (shape == 1) v = 0.6 * Math.Sin(p * Tau) + 0.25 * Math.Sin(p * Tau * 3);              // Pluck
                    else v = 0.55 * Math.Sin(p * Tau + 0.8 * Math.Sin(t * 34)) + 0.18 * saw;                      // Lead
                    double env = Math.Min(1, i / 180.0) * Math.Exp(-t * (shape == 1 ? 7 : shape == 0 ? 3.4 : 2.4)) * Math.Min(1, (n - i) / 400.0);
                    mix[(at + i) % mix.Length] += v * env * vol; // Tails wrap round, which hides the loop point.
                }
            }
            void Drum(int at, double from, double to, double len, double vol, double noise)
            {
                int n = (int)(len * Rate);
                double ph = 0;
                for (int i = 0; i < n; i++)
                {
                    double t = i / (double)n;
                    ph += from * Math.Pow(to / from, t) / Rate;
                    mix[(at + i) % mix.Length] += (Math.Sin(ph * Tau) * (1 - noise) + (random.NextDouble() * 2 - 1) * noise) * Math.Exp(-6 * t) * vol;
                }
            }
            for (int s = 0; s < steps; s++)
            {
                int at = s * stepLen, inBar = s % 16;
                var ch = chords[s / 16 % chords.Length];
                if (m == Music.Menu ? inBar % 8 == 0 : inBar % 4 == 0 || inBar % 4 == 3) Note(at, ch[0] - 12, step * 3.2, 0.34, 0);
                Note(at, ch[(s * 3 + s / 4) % 4] + 12, step * 2.4, m == Music.Menu ? 0.1 : 0.12, 1);
                int note = tune[s % tune.Length];
                if (note > 0) Note(at, note, step * 5, 0.15, 2);
                if (m == Music.Menu) { if (inBar == 8) Drum(at, 300, 200, 0.12, 0.08, 0.8); continue; }
                if (inBar % 8 == 0 || inBar == 10) Drum(at, 150, 42, 0.2, 0.5, 0.02);
                if (inBar % 8 == 4) Drum(at, 230, 160, 0.16, 0.26, 0.75);
                if (s % 2 == 0) Drum(at, 8000, 6000, 0.035, 0.07, 1);
            }
            var data = new float[mix.Length];
            for (int i = 0; i < data.Length; i++) data[i] = (float)(Math.Tanh(mix[i] * 0.9) * 0.8);
            return data;
        }
    }
}
