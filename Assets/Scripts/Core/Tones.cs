using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>One note of the music. Pitch is in semitones above the base tone of the instrument.</summary>
    public struct Note { public float time, volume; public string voice; public int pitch; }

    /// <summary>The music and its flute and drone are computed here; everything else is in Resources/Sounds (Tools/sound/make_sounds.py).</summary>
    public static class Tones
    {
        public const int Rate = 44100;
        /// <summary>Base tone of the instruments in hertz (the note A).</summary>
        public const float Base = 220;
        /// <summary>Pentatonic scale without half tones: any two notes sound well together.</summary>
        public static readonly int[] Scale = { 0, 3, 5, 7, 10 };

        static float Sin(float f, float t) => Mathf.Sin(2 * Mathf.PI * f * t);
        static float Fall(float t, float speed) => t < 0 ? 0 : Mathf.Exp(-t * speed);

        /// <summary>Wave data of the computed instruments by name.</summary>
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
            // Instrumente, alle auf dem Grundton
            float air = 0;
            Add("flute", 2.6f, t =>
            {
                float v = t + 0.0009f * Mathf.Clamp01(t * 1.5f - 0.4f) * Sin(5, t); air += (Noise() - air) * 0.2f;
                return (Sin(Base * 2, v) + 0.22f * Sin(Base * 4, v) + 0.07f * Sin(Base * 6, v) + air * 0.12f) * Mathf.Clamp01(t * 12) * Fall(t - 0.25f, 1.5f).OrOne(t < 0.25f) * 0.4f;
            });
            Add("drone", 9f, t => (Sin(Base / 2, t) + 0.6f * Sin(Base / 2 * 1.4983f, t) + 0.35f * Sin(Base * 1.002f, t)) * Mathf.Clamp01(t / 3) * Mathf.Clamp01((9 - t) / 3.5f) * 0.3f);
            return all;
        }

        static float OrOne(this float value, bool one) => one ? 1 : value;

        /// <summary>
        /// Writes one quiet piece of about a minute: a melody in the form A A B A over a plucked pattern.
        /// Every epoch adds an instrument; at night it is lower and sparser, and for a dance twice as fast.
        /// </summary>
        public static List<Note> Compose(System.Random rnd, int epoch, bool night, bool dance = false)
        {
            var notes = new List<Note>();
            float beat = dance ? 0.5f : night ? 1.05f : 0.82f;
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
                if (night || bar < (dance ? 1 : 4) || bar == bars - 1) continue;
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
