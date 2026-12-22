using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>All sounds are generated in code, so the game ships no audio files.</summary>
    public class Sfx : MonoBehaviour
    {
        const int Rate = 44100;
        static Sfx self;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource source, fire;

        void Awake()
        {
            self = this;
            source = gameObject.AddComponent<AudioSource>();
            var rnd = new System.Random(5);
            float Noise() => (float)rnd.NextDouble() * 2 - 1;
            float Sin(float f, float t) => Mathf.Sin(2 * Mathf.PI * f * t);
            Add("chop", 0.18f, t => Noise() * Mathf.Exp(-t * 60) * 0.5f + Sin(190, t) * Mathf.Exp(-t * 32) * 0.6f);
            Add("cut", 0.16f, t => Noise() * Mathf.Exp(-t * 26) * 0.22f);
            Add("wood", 0.22f, t => (Sin(310, t) + 0.5f * Sin(690, t)) * Mathf.Exp(-t * 34) * 0.5f);
            Add("soft", 0.2f, t => Noise() * Mathf.Exp(-t * 30) * 0.18f + Sin(120, t) * Mathf.Exp(-t * 26) * 0.5f);
            Add("fall", 0.9f, t => Noise() * Mathf.Exp(-Mathf.Abs(t - 0.45f) * 14) * 0.35f + Sin(70, t) * Mathf.Exp(-Mathf.Abs(t - 0.5f) * 16) * 0.7f);
            Add("buy", 0.4f, t => (Sin(660, t) + (t > 0.1f ? Sin(880, t) : 0)) * Mathf.Exp(-t * 9) * 0.22f);
            float[] tune = { 392, 440, 523.25f, 659.25f, 783.99f };
            Add("done", 1.6f, t =>
            {
                float s = 0;
                for (int i = 0; i < tune.Length; i++) { float u = t - i * 0.14f; if (u > 0) s += (Sin(tune[i], u) + 0.3f * Sin(tune[i] * 2, u)) * Mathf.Exp(-u * 4); }
                return s * 0.16f;
            });
            float low = 0;
            Add("fire", 3f, t => { low += (Noise() - low) * 0.05f; return low * 0.5f + (rnd.NextDouble() < 0.0006 ? Noise() * 0.7f : 0); });
            fire = new GameObject("Feuergeräusch").AddComponent<AudioSource>();
            fire.clip = clips["fire"]; fire.loop = true; fire.spatialBlend = 1; fire.minDistance = 2; fire.maxDistance = 18; fire.rolloffMode = AudioRolloffMode.Linear;
            fire.Play();
        }

        void Add(string name, float seconds, Func<float, float> wave)
        {
            var data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -1, 1);
            clips[name] = AudioClip.Create(name, data.Length, 1, Rate, false);
            clips[name].SetData(data, 0);
        }

        public static void Play(string name, float volume = 1)
        {
            if (self == null) return;
            self.source.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
            self.source.PlayOneShot(self.clips[name], volume);
        }
    }
}
