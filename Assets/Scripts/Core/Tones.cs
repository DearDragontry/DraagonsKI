using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>One note of the music. Pitch is in semitones above the base tone of the instrument.</summary>
    public struct Note { public float time, volume; public string voice; public int pitch; }

    /// <summary>All sounds and the music are computed here, so the game ships no audio files.</summary>
    public static class Tones
    {
        public const int Rate = 44100;
        /// <summary>Base tone of flute, pluck and drone in hertz (the note A).</summary>
        public const float Base = 220;
        /// <summary>Pentatonic scale without half tones: any two notes sound well together.</summary>
        public static readonly int[] Scale = { 0, 3, 5, 7, 10 };

        static float Sin(float f, float t) => Mathf.Sin(2 * Mathf.PI * f * t);
        static float Fall(float t, float speed) => t < 0 ? 0 : Mathf.Exp(-t * speed);

        /// <summary>Wave data of every sound by name.</summary>
        public static Dictionary<string, float[]> All()
        {
            var all = new Dictionary<string, float[]>();
            var rnd = new System.Random(5);
            float Noise() => (float)rnd.NextDouble() * 2 - 1;
            void Add(string name, float seconds, Func<float, float> wave)
            {
                var data = new float[(int)(seconds * Rate)];
                for (int i = 0; i < data.Length; i++) data[i] = Mathf.Max(-1, Mathf.Min(1, wave(i / (float)Rate) * Mathf.Clamp01((seconds - i / (float)Rate) * 200)));
                all[name] = data;
            }
            // Endlosschleife: das Ende wird in den Anfang geblendet, damit es nicht knackt
            void Loop(string name, float seconds, Func<float, float> wave)
            {
                const int fade = Rate / 2; int n = (int)(seconds * Rate);
                var raw = new float[n + fade]; var data = new float[n];
                for (int i = 0; i < raw.Length; i++) raw[i] = wave(i / (float)Rate);
                for (int i = 0; i < n; i++) data[i] = i < fade ? Mathf.Lerp(raw[n + i], raw[i], i / (float)fade) : raw[i];
                all[name] = data;
            }

            // Arbeit und Oberfläche
            Add("chop", 0.18f, t => Noise() * Fall(t, 60) * 0.5f + Sin(190, t) * Fall(t, 32) * 0.6f);
            Add("cut", 0.16f, t => Noise() * Fall(t, 26) * 0.22f);
            Add("wood", 0.22f, t => (Sin(310, t) + 0.5f * Sin(690, t)) * Fall(t, 34) * 0.5f);
            Add("soft", 0.2f, t => Noise() * Fall(t, 30) * 0.18f + Sin(120, t) * Fall(t, 26) * 0.5f);
            Add("fall", 0.9f, t => Noise() * Mathf.Exp(-Mathf.Abs(t - 0.45f) * 14) * 0.35f + Sin(70, t) * Mathf.Exp(-Mathf.Abs(t - 0.5f) * 16) * 0.7f);
            Add("buy", 0.4f, t => (Sin(660, t) + (t > 0.1f ? Sin(880, t) : 0)) * Fall(t, 9) * 0.22f);
            float[] tune = { 392, 440, 523.25f, 659.25f, 783.99f };
            Add("done", 1.6f, t =>
            {
                float s = 0;
                for (int i = 0; i < tune.Length; i++) { float u = t - i * 0.14f; if (u > 0) s += (Sin(tune[i], u) + 0.3f * Sin(tune[i] * 2, u)) * Fall(u, 4); }
                return s * 0.16f;
            });
            // Rinderhorn zum Beginn einer Epoche: ein tiefer und ein höherer Ruf
            Add("horn", 3.2f, t =>
            {
                float u = t < 1.1f ? t : t - 1.1f, len = t < 1.1f ? 1.05f : 2.1f, f = (t < 1.1f ? 146.8f : 220) * (1 - 0.05f * Fall(u, 14)), s = 0;
                for (int k = 1; k <= 6; k++) s += Sin(f * k, u) / k * (k == 2 ? 1.3f : 1);
                return s * Mathf.Clamp01(u * 9) * Mathf.Clamp01((len - u) * 3) * 0.17f;
            });
            // Knarren: der Stamm ruckt immer schneller, jeder Ruck lässt das Holz kurz klingen
            float phase = 0, hit = 0;
            Add("creak", 0.8f, t =>
            {
                phase += (14 + 60 * t * t) / Rate;
                if (phase > 1) { phase -= 1; hit = t; }
                return (Sin(420 + 160 * t, t - hit) + 0.6f * Sin(970, t - hit)) * Fall(t - hit, 90) * (0.25f + 0.5f * t) * 0.6f;
            });
            float soft = 0;
            Add("step", 0.13f, t => { soft += (Noise() - soft) * 0.18f; return soft * Mathf.Clamp01(t * 90) * Fall(t, 30) * 0.7f; });

            // Tiere
            float Chirp(float t, float from, float to, float len) => t < 0 || t > len ? 0 : Mathf.Sin(2 * Mathf.PI * (from * t + (to - from) * t * t / (2 * len))) * Mathf.Sin(Mathf.PI * t / len);
            Add("bird0", 0.9f, t => (Chirp(t, 3100, 4200, 0.12f) + Chirp(t - 0.2f, 3100, 4300, 0.12f) + Chirp(t - 0.42f, 4400, 2900, 0.3f)) * 0.25f);
            Add("bird1", 1.1f, t => { float s = 0; for (int i = 0; i < 7; i++) s += Chirp(t - i * 0.13f, 5000 - i * 180, 4300 - i * 180, 0.08f); return s * 0.2f; });
            Add("bird2", 1f, t => (Chirp(t, 2300, 2350, 0.3f) + Chirp(t - 0.4f, 1850, 1800, 0.45f)) * 0.22f);
            Add("owl", 2.2f, t => (Chirp(t, 370, 350, 0.5f) + 0.9f * Chirp(t - 0.95f, 350, 380, 0.2f) + Chirp(t - 1.2f, 375, 340, 0.85f)) * 0.3f);
            float bleat = 0;
            Add("goat", 0.75f, t =>
            {
                float f = 330 + 40 * Sin(8.5f, t) - 60 * t, s = 0; bleat += f / Rate;
                for (int k = 1; k <= 9; k++) s += Mathf.Sin(2 * Mathf.PI * k * bleat) * (k >= 3 && k <= 5 ? 0.5f : 0.18f);
                return s * (0.65f + 0.35f * Sin(8.5f, t)) * Mathf.Clamp01(t * 20) * Mathf.Clamp01((0.75f - t) * 6) * 0.22f;
            });

            // Dauergeräusche
            float low = 0, wind = 0, wind2 = 0, lap = 0, lap2 = 0;
            Loop("fire", 3f, t => { low += (Noise() - low) * 0.05f; return low * 0.5f + (rnd.NextDouble() < 0.0006 ? Noise() * 0.7f : 0); });
            Loop("wind", 12f, t => { wind += (Noise() - wind) * (0.02f + 0.012f * Sin(1 / 6f, t)); wind2 += (wind - wind2) * 0.05f; return wind2 * (0.75f + 0.25f * Sin(1 / 4f, t)) * 3; });
            Loop("water", 8f, t => { lap += (Noise() - lap) * 0.12f; lap2 += (lap - lap2) * 0.01f; return (lap - lap2) * (0.35f + 0.65f * Mathf.Abs(Sin(1 / 8f, t)) * Mathf.Abs(Sin(1 / 4f, t))) * 0.5f; });
            Loop("cricket", 6f, t =>
            {
                float a = t % 0.75f, b = (t + 0.3f) % 1f;
                float One(float u, float f, float gap) => u > gap * 4 ? 0 : Sin(f, u) * Mathf.Max(0, Sin(0.5f / gap, u % gap));
                return One(a, 4300, 0.045f) * 0.12f + One(b, 4750, 0.04f) * 0.07f;
            });

            // Instrumente, alle auf dem Grundton
            float air = 0;
            Add("flute", 2.6f, t =>
            {
                float v = t + 0.0009f * Mathf.Clamp01(t * 1.5f - 0.4f) * Sin(5, t); air += (Noise() - air) * 0.2f;
                return (Sin(Base * 2, v) + 0.22f * Sin(Base * 4, v) + 0.07f * Sin(Base * 6, v) + air * 0.12f) * Mathf.Clamp01(t * 12) * Fall(t - 0.25f, 1.5f).OrOne(t < 0.25f) * 0.4f;
            });
            Add("pluck", 2f, t => (Sin(Base, t) + 0.5f * Sin(Base * 2, t) * Fall(t, 3) + 0.25f * Sin(Base * 3.01f, t) * Fall(t, 7)) * Mathf.Clamp01(t * 300) * Fall(t, 3.2f) * 0.45f);
            Add("drone", 9f, t => (Sin(Base / 2, t) + 0.6f * Sin(Base / 2 * 1.4983f, t) + 0.35f * Sin(Base * 1.002f, t)) * Mathf.Clamp01(t / 3) * Mathf.Clamp01((9 - t) / 3.5f) * 0.3f);
            float skin = 0;
            Add("drum", 0.6f, t => { skin += (Noise() - skin) * 0.1f; return (Mathf.Sin(2 * Mathf.PI * (78 * t + 1.2f * (1 - Fall(t, 30)))) * Fall(t, 9) + skin * Fall(t, 40)) * 0.6f; });
            Add("stone", 1.2f, t => (Sin(Base * 4, t) + 0.4f * Sin(Base * 11.02f, t) * Fall(t, 12)) * Mathf.Clamp01(t * 400) * Fall(t, 6) * 0.3f);
            return all;
        }

        static float OrOne(this float value, bool one) => one ? 1 : value;

        /// <summary>
        /// Writes one quiet piece of about a minute: a melody in the form A A B A over a plucked pattern.
        /// Every epoch adds an instrument; at night it is lower and sparser.
        /// </summary>
        public static List<Note> Compose(System.Random rnd, int epoch, bool night)
        {
            var notes = new List<Note>();
            float beat = night ? 1.05f : 0.82f;
            const int bars = 16;
            void Add(string voice, float at, int step, float volume) => notes.Add(new Note { voice = voice, time = at * beat, pitch = Pitch(step), volume = volume });

            var a = Phrase(rnd, night); var b = Phrase(rnd, night);
            for (int part = 0; part < 4; part++)
                foreach (var (at, step) in part == 2 ? b : a)
                    if (part > 0 || at >= 4) Add("flute", part * 16 + at, step + (part == 2 ? 1 : 0) - (night ? 3 : 0), 0.5f);

            int[] roots = { 0, 0, 3, 0, 2, 3, 0, 0 };
            for (int bar = 0; bar < bars; bar++)
            {
                int root = roots[bar % 8]; float at = bar * 4;
                if (bar % 2 == 0) Add("drone", at, root == 3 || bar % 8 == 4 ? 0 : root, 0.2f);
                Add("pluck", at, root, 0.55f);
                if (!night) { Add("pluck", at + 1.5f, root + 3, 0.32f); Add("pluck", at + 2.5f, root + 5, 0.36f); }
                else if (bar % 2 == 1) Add("pluck", at + 2, root + 3, 0.3f);
                if (night || bar < 4 || bar == bars - 1) continue;
                if (epoch >= 1) Add("drum", at, 0, 0.4f);
                if (epoch >= 2) { Add("drum", at + 2.5f, 0, 0.22f); if (bar % 2 == 1) Add("stone", at + 3, 5, 0.25f); }
                if (epoch >= 3 && bar >= 8) Add("stone", at + 1, root + 2, 0.22f);
            }
            notes.Sort((x, y) => x.time.CompareTo(y.time));
            return notes;
        }

        /// <summary>Four bars of melody in small steps that come to rest on the ground tone.</summary>
        static List<(float at, int step)> Phrase(System.Random rnd, bool night)
        {
            var list = new List<(float, int)>(); int step = 2 + rnd.Next(3);
            for (int bar = 0; bar < 3; bar++)
                foreach (float at in night ? new[] { 0f, 2.5f } : rnd.Next(2) == 0 ? new[] { 0f, 1.5f, 2f } : new[] { 0f, 1f, 2.5f, 3f })
                {
                    list.Add((bar * 4 + at, step));
                    step = Mathf.Max(0, Mathf.Min(6, step + new[] { -2, -1, -1, 1, 1, 2 }[rnd.Next(6)]));
                }
            list.Add((12, 0));
            return list;
        }

        /// <summary>Semitones of a step on the scale, also below and above the octave.</summary>
        static int Pitch(int step) => Scale[((step % 5) + 5) % 5] + 12 * (step < 0 ? (step - 4) / 5 : step / 5);
    }
}
