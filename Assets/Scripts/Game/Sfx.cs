using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villages
{
    /// <summary>Plays the sounds, the quiet music from <see cref="Tones"/> and the background of nature.</summary>
    public class Sfx : MonoBehaviour
    {
        static Sfx self;
        Dictionary<string, AudioClip[]> clips;
        readonly AudioSource[] near = new AudioSource[10], voices = new AudioSource[14], band = new AudioSource[14];
        AudioSource flat, fire, wind, water, fall, crickets, rain;
        List<Note> piece = new List<Note>(); int next, nearNext, voiceNext;
        float clock, pause = 3, animal = 4;

        static Options O => Options.I;

        void Awake()
        {
            self = this;
            clips = Recorded();
            foreach (var s in Tones.All()) { var c = AudioClip.Create(s.Key, s.Value.Length, 1, Tones.Rate, false); c.SetData(s.Value, 0); clips[s.Key] = new[] { c }; }
            flat = gameObject.AddComponent<AudioSource>();
            for (int i = 0; i < voices.Length; i++) voices[i] = gameObject.AddComponent<AudioSource>();
            for (int i = 0; i < near.Length; i++) near[i] = Spatial(32);
            for (int i = 0; i < band.Length; i++) band[i] = Spatial(38);
            wind = Endless("wind", gameObject.AddComponent<AudioSource>());
            crickets = Endless("cricket", gameObject.AddComponent<AudioSource>());
            rain = Endless("rain", gameObject.AddComponent<AudioSource>());
            fire = Endless("fire", Spatial(18));
            water = Endless("water", Spatial(26));
            fall = Endless("water", Spatial(55)); fall.transform.position = World.FallFoot(); fall.minDistance = 5; fall.pitch = 0.7f;   // deeper than the lake
        }

        /// <summary>All takes of every sound file by name: "chop_1" and "chop_2" are takes of "chop".</summary>
        public static Dictionary<string, AudioClip[]> Recorded() => Resources.LoadAll<AudioClip>("Sounds").GroupBy(c => c.name.Split('_')[0]).ToDictionary(g => g.Key, g => g.ToArray());
        AudioClip Take(string name) { var all = clips[name]; return all[Random.Range(0, all.Length)]; }

        static AudioSource Spatial(float reach)
        {
            var a = new GameObject("Geräusch").AddComponent<AudioSource>();
            a.spatialBlend = 1; a.dopplerLevel = 0; a.minDistance = 2; a.maxDistance = reach; a.rolloffMode = AudioRolloffMode.Linear;
            return a;
        }
        AudioSource Endless(string name, AudioSource a) { a.clip = Take(name); a.loop = true; a.volume = 0; a.Play(); return a; }

        /// <summary>A sound of the player or the menu.</summary>
        public static void Play(string name, float volume = 1)
        {
            if (self == null) return;
            self.flat.PlayOneShot(self.Take(name), volume * O.effects);
        }

        /// <summary>A sound at a place in the world, quieter with distance.</summary>
        public static void At(string name, Vector3 pos, float volume = 1) { if (self != null) self.PlayAt(name, pos, volume * O.effects); }

        void PlayAt(string name, Vector3 pos, float volume)
        {
            var a = near[nearNext++ % near.Length];
            a.transform.position = pos; a.pitch = Random.Range(0.9f, 1.1f); a.clip = Take(name); a.volume = volume;
            a.Play();
        }

        bool dark;
        void Update()
        {
            var ear = Game.I.player.cam.transform.position; float night = Game.I.world.Night, dt = Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;   // a film runs at its own pace
            fire.volume = O.ambience; water.volume = O.ambience * 0.8f; fall.volume = O.ambience;
            wind.volume = O.ambience * (0.1f + 0.08f * night); crickets.volume = O.ambience * 0.3f * night * (1 - Rain.Now); rain.volume = O.ambience * 0.75f * Rain.Now;
            water.transform.position = Shore(ear);

            if ((animal -= dt) < 0)
            {
                animal = Random.Range(5f, 14f) * (1 + night + 2 * Rain.Now);
                var dir = Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward;
                var bank = Shore(ear); bool frogs = night > 0.35f && (bank - ear).magnitude < 26 && Random.value < 0.6f;
                PlayAt(frogs ? "frog" : night > 0.6f ? "owl" : "bird", frogs ? bank : ear + dir * 14 + Vector3.up * 6, O.ambience * 0.6f);
            }
            // the cock greets the sun
            if (night < 0.45f && dark && Game.I.V.Epoch >= Plans.Find("timber").epoch) PlayAt("rooster", new Vector3(24.5f, 1, -24.3f), O.ambience);
            dark = night > 0.45f;
            Music(dt, night > 0.6f);
        }

        /// <summary>The nearest water: lake, river, brook or pond.</summary>
        static Vector3 Shore(Vector3 ear)
        {
            var best = new Vector3(ear.x, 0, World.ShoreZ - 2);
            void Try(float x, float z) { var p = new Vector3(x, 0, z); if ((p - ear).sqrMagnitude < (best - ear).sqrMagnitude) best = p; }
            Try(Land.RiverX(ear.z), ear.z); Try(Land.BrookX(Mathf.Min(ear.z, Land.Pond.z)), Mathf.Min(ear.z, Land.Pond.z)); Try(Land.Pond.x, Land.Pond.z);
            return best;
        }

        /// <summary>For the trailer: starts dance music now, one piece of 32 seconds after the other without a pause, the same every time.</summary>
        public static void Tune() { self.next = self.piece.Count; self.pause = 0; self.film = true; }
        bool film;

        /// <summary>Plays one piece, then leaves a long pause so the music never gets in the way.</summary>
        Villager live;
        void Music(float dt, bool night)
        {
            // in the evening somebody plays by the fire, and the other music waits for them
            var piper = film ? null : Game.I.villagers.Find(v => v.Plays);
            if (piper != live) { live = piper; next = piece.Count; pause = live != null ? 0.6f : 20; if (live == null) foreach (var a in band) a.Stop(); }
            if (next >= piece.Count)
            {
                if ((pause -= dt) > 0) return;
                piece = film ? Tones.Compose(new System.Random(11), Plans.EpochNames.Length - 1, false, true) : live != null ? Tones.Compose(new System.Random(Game.I.V.Placed), Mathf.Max(1, Game.I.V.Epoch), false, true) : Tones.Compose(new System.Random(Random.Range(0, int.MaxValue)), Game.I.V.Epoch, night);
                next = 0; clock = 0; pause = film ? 32 - piece[piece.Count - 1].time : live != null ? 2 : Random.Range(50f, 100f);
            }
            clock += Mathf.Min(dt, 0.1f);
            for (; next < piece.Count && piece[next].time <= clock; next++)
            {
                var n = piece[next]; var a = (live != null ? band : voices)[voiceNext++ % voices.Length]; if (live != null) a.transform.position = live.transform.position + Vector3.up;
                a.clip = Take(n.voice); a.pitch = Mathf.Pow(2, n.pitch / 12f); a.volume = Mathf.Min(1, n.volume * O.music * (live != null ? 1.6f : 0.8f));
                a.Play();
            }
        }
    }
}
