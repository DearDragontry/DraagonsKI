using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEngine;

namespace Villages
{
    /// <summary>
    /// The trailer, played by the game itself: -shots [folder] -film writes every picture (30 a second) and the sound that belongs to it.
    /// Tools/film/make_trailer.sh makes a video of them. Everything seen is the running game.
    /// </summary>
    public class Film
    {
        const int Rate = 30; const float Eye = 1.65f;
        readonly string dir; readonly Action<bool> bare; readonly Texture2D page; BinaryWriter sound;
        int shown; long samples; bool rolling, silent;
        static Game G => Game.I;
        static Village V => Game.I.V;

        /// <summary>Films into a folder. bare hides display and tool.</summary>
        public Film(string dir, Action<bool> bare)
        {
            this.dir = Path.Combine(dir, "film"); this.bare = bare; Directory.CreateDirectory(this.dir);
            page = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            Open("ton.wav");
        }
        void Open(string file) { sound = new BinaryWriter(File.Create(Path.Combine(dir, file))); sound.Write(new byte[44]); samples = 0; }

        public IEnumerator Run()
        {
            G.hud.Close(); G.player.enabled = false; Options.I.headBob = true; Options.I.name = "Bero"; Time.captureDeltaTime = 1f / Rate; Options.I.music = 0; AudioRenderer.Start();

            // morning at the edge of the forest
            G.SetTime(0.285f); var deer = G.world.wild.First(w => w.Kind.id == "deer"); yield return Settle(60, deer.transform.position + new Vector3(30, 0, 0), 270, 0);
            var side = Aside(deer.transform.position, 7.5f, 4); bare(true);
            yield return Fly(4.5f, side, Toward(side, deer.transform.position), 0.6f, () => deer.transform.position + Vector3.up * 0.7f);

            // the first tree
            var tree = G.world.trees.Where(t => t.Standing).OrderBy(t => t.transform.position.magnitude).First(); var foot = tree.transform.position; var stand = foot - foot.normalized * 1.9f;
            G.SetTime(0.36f); float turn = Yaw(foot - stand); G.player.enabled = true; bare(false); yield return Settle(90, stand, turn, 2);
            rolling = true; for (int i = 0; i < 4 * Rate; i++) { if (tree.Standing && i > 6) tree.Use(1f / Rate); else if (!tree.Standing) G.player.Teleport(stand, turn, -8); yield return Frame(); } rolling = false;

            // a hut, from the plan to the smoke
            var kind = Plans.Find("hut"); var at = V.Snap(kind.At(new Vector3(8, 0, -7), 320)); var see = new Vector3(3.2f, 0.1f, 1); var end = new Vector3(6.2f, 0.1f, 0.6f); turn = Yaw(at.pos - see); G.player.enabled = false; bare(true);
            yield return Settle(20, see, turn, 4); V.Found("hut", at.pos, at.yaw); var hut = V.sites[V.sites.Count - 1];
            yield return Move(4.5f, see, end, turn, Yaw(at.pos - end), 5, 2, k => Sample.Raise(V, hut, Mathf.RoundToInt(hut.done.Length * Mathf.InverseLerp(0.1f, 0.85f, k)) - hut.DoneCount));

            // the whole village grows
            float loud = Options.I.effects; Options.I.effects = loud * 0.2f; int epoch = 0; var laid = Sample.Build(V, 0, 0);
            yield return Settle(20, new Vector3(-30, 30, -40), 30, 24);
            yield return Move(12, new Vector3(-30, 30, -40), new Vector3(-44, 36, -30), 30, 38, 24, 25, k =>
            {
                int now = Mathf.Min(Plans.EpochNames.Length - 1, (int)(k * 1.08f * Plans.EpochNames.Length)); float share = Mathf.Repeat(k * 1.08f * Plans.EpochNames.Length, 1) * 1.25f;
                if (now != epoch) { foreach (var s in laid) Sample.Raise(V, s); epoch = now; laid = Sample.Build(V, now, 0); share = 0; }
                if (k * 1.08f >= 1) share = 1;
                foreach (var s in laid) Sample.Raise(V, s, Mathf.RoundToInt(s.done.Length * Mathf.Min(1, share)) - s.DoneCount);
                G.SetTime(Mathf.Lerp(0.34f, 0.62f, k));
            });
            foreach (var s in laid) Sample.Raise(V, s); Options.I.effects = loud;

            // somebody has a wish, on the empty shore with the village behind
            G.SetTime(0.42f); V.DropAll(); see = new Vector3(-7, 0.1f, -25); var one = G.villagers[0];
            for (int i = 0; i < 3; i++) { var v = G.villagers[i]; v.Stay(); if (v.person.wish != Wish.None) V.Do(new Op { what = Deed.Fade, who = -1, a = v.person.n }); v.transform.position = see + new Vector3(i * i * 1.1f - i * 2.3f, 0, 2.5f + i * 1.3f); v.transform.rotation = Quaternion.Euler(0, 180, 0); G.world.OnGround(v.transform); }
            G.chatter.enabled = false; yield return Settle(150, see, 0, 0); V.Do(new Op { what = Deed.Wish, who = -1, a = one.person.n, b = (int)Wish.Bring, c = (int)Item.Clay, x = 2 }); V.carry[(int)Item.Clay] = 2;
            G.hud.ShowPlay(false, true); G.player.ShowHands(true); G.player.enabled = true; yield return Settle(20, see, Yaw(one.transform.position - see), 2);
            rolling = true; for (int i = 0; i < 5 * Rate; i++) { if (i == 60) one.Use(0); if (i == 66) one.Use(0); if (i == 105) V.Do(new Op { what = Deed.Wave, who = V.me }); yield return Frame(); } rolling = false; V.DropAll(); G.chatter.enabled = true;

            // a deer that has learned to trust
            G.player.enabled = false; bare(true); G.SetTime(0.4f); deer = G.world.wild.Where(w => w.Kind.id == "deer" && w.transform.localScale.x > 0.8f).OrderByDescending(w => G.world.trees.Min(t => (t.transform.position - w.transform.position).sqrMagnitude)).First(); side = Aside(deer.transform.position, 2.4f, 2.5f); yield return Settle(5, side, Yaw(deer.transform.position - side), 14); V.Do(new Op { what = Deed.Stroke, who = V.me, a = G.world.wild.IndexOf(deer) });
            yield return Settle(75, side, Yaw(deer.transform.position - side), 14); G.player.enabled = true;
            var eyes = deer.transform.position; rolling = true;
            for (int i = 0; i < 4 * Rate; i++) { if (i == 30) V.Do(new Op { what = Deed.Stroke, who = V.me, a = G.world.wild.IndexOf(deer) }); eyes = Vector3.Lerp(eyes, deer.transform.position, 0.1f); G.player.Teleport(side, Yaw(eyes - side), 10); yield return Frame(); }
            rolling = false; G.player.enabled = false;

            // a shower and what comes after it
            var rain = G.GetComponent<Rain>(); rain.Set(true); G.SetTime(0.42f); yield return Settle(60, new Vector3(0, 0.2f, 34), 0, 0); yield return Move(3, new Vector3(0, 0.2f, 34), new Vector3(0.3f, 0.2f, 35.5f), 0, 3, 0, 0);
            rain.Set(false); G.SetTime(0.68f); yield return Settle(3, new Vector3(0, 0.2f, 30), 0, -8); var away = -(Vector3)Shader.GetGlobalVector("_SunAt"); turn = Yaw(away);
            yield return Settle(30, new Vector3(0, 0.2f, 30), turn, -9); rain.Set(false); yield return Move(3, new Vector3(0, 0.2f, 30), new Vector3(0, 0.2f, 31.5f), turn - 3, turn + 2, -9, -9); rain.Clear();

            // river, market, evening
            G.SetTime(0.70f); yield return Settle(40, new Vector3(68, 1.6f, 12), 335, 4); yield return Move(4, new Vector3(68, 1.6f, 12), new Vector3(66, 1.2f, 17), 335, 325, 4, 3);
            G.SetTime(0.715f); yield return Settle(60, new Vector3(0, 0.2f, 36), 0, -2); yield return Move(4, new Vector3(0, 0.2f, 36), new Vector3(-1, 0.2f, 43), 0, 6, -2, -3);
            G.SetTime(0.9f); Time.timeScale = 4; yield return Settle(400, new Vector3(0.4f, 0.1f, 6), 183, 8); Time.timeScale = 1;
            for (int i = 0; i < 6 && !G.player.Sitting; i++) if (Villager.Vacant(i)) G.player.Sit(i);
            G.player.enabled = true; bare(true); for (int i = 0; i < 60; i++) yield return Frame(); rolling = true; for (int i = 0; i < 5 * Rate; i++) yield return Frame(); rolling = false; G.player.enabled = false;

            // farewell from above, room for the title
            G.SetTime(0.735f); yield return Settle(60, new Vector3(-32, 20, -36), 34, 8); yield return Move(6, new Vector3(-32, 20, -36), new Vector3(-40, 29, -48), 34, 36, 8, 8);

            // the music on its own, in one piece under all scenes
            Finish(); Open("musik.wav"); Options.I.music = 1; Options.I.ambience = Options.I.effects = 0; G.SetTime(0.4f); G.player.enabled = false; Sfx.Tune(); silent = true; rolling = true;
            for (int i = shown; i > 0; i--) yield return Frame();
            AudioRenderer.Stop(); Time.captureDeltaTime = 0; Finish();
        }

        // ---------- the camera ----------
        static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        static Vector3 Toward(Vector3 from, Vector3 to) { var d = to - from; d.y = 0; return d.normalized; }

        /// <summary>A place so many metres away on open ground, where the trees stand farthest from the line of sight.</summary>
        internal static Vector3 Aside(Vector3 at, float far, float clear = 1.3f)
        {
            var best = at + Vector3.forward * far; float most = -1;
            for (int i = 0; i < 36 && most < clear; i++)
            {
                var p = at + Quaternion.Euler(0, 40 + i * 10, 0) * Vector3.forward * far; var way = (at - p) / far;
                if (Land.FromWater(p.x, p.z) < 0.5f || !Enumerable.Range(0, 6).All(n => V.paths.Open(Vector3.Lerp(p, at, n / 6f)))) continue;
                float room = G.world.trees.Min(t => { var d = t.transform.position - p; d.y = 0; return (d - way * Mathf.Clamp(Vector3.Dot(d, way), 0, far)).magnitude; });
                if (room > most) { most = room; best = p; }
            }
            best.y = G.world.Floor(best); return best;
        }

        void Aim(Vector3 pos, float yaw, float pitch) { G.player.Teleport(pos, yaw, pitch); G.player.Speed = Vector3.zero; if (!G.player.enabled) G.player.cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0); }

        /// <summary>Lets some pictures pass unseen until light, people and animals have found their place.</summary>
        IEnumerator Settle(int pictures, Vector3 pos, float yaw, float pitch) { for (int i = 0; i < pictures; i++) { Aim(pos, yaw, pitch); yield return Frame(); } }

        /// <summary>From one view to another, softly. meanwhile is called with 0 to 1.</summary>
        IEnumerator Move(float seconds, Vector3 a, Vector3 b, float yawA, float yawB, float pitchA, float pitchB, Action<float> meanwhile = null)
        {
            rolling = true; int n = Mathf.RoundToInt(seconds * Rate);
            for (int i = 0; i < n; i++) { float k = i / (n - 1f), s = Mathf.Lerp(k, Mathf.SmoothStep(0, 1, k), 0.6f); meanwhile?.Invoke(k); Aim(Vector3.Lerp(a, b, s), Mathf.LerpAngle(yawA, yawB, s), Mathf.Lerp(pitchA, pitchB, s)); yield return Frame(); }
            rolling = false;
        }

        /// <summary>Creeps in one direction and keeps the eyes on something that moves.</summary>
        IEnumerator Fly(float seconds, Vector3 from, Vector3 way, float pace, Func<Vector3> on)
        {
            rolling = true; var look = on();
            for (int i = 0; i < seconds * Rate; i++)
            {
                var p = pace == 0 ? from : from + way * (pace * i / Rate); p.y = G.world.Floor(p); look = Vector3.Lerp(look, on(), 0.08f); var d = look - p - Vector3.up * Eye;
                Aim(p, Yaw(d), -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); yield return Frame();
            }
            rolling = false;
        }

        // ---------- pictures and sound ----------
        IEnumerator Frame()
        {
            yield return new WaitForEndOfFrame();
            int count = AudioRenderer.GetSampleCountForCaptureFrame() * Channels;
            using (var heard = new NativeArray<float>(count, Allocator.Temp)) if (AudioRenderer.Render(heard) && rolling) { foreach (float x in heard) sound.Write((short)(Mathf.Clamp(x, -1, 1) * 32767)); samples += count; }
            if (!rolling || silent) yield break;
            page.ReadPixels(new Rect(0, 0, page.width, page.height), 0, 0); File.WriteAllBytes(Path.Combine(dir, shown++.ToString("00000") + ".jpg"), page.EncodeToJPG(94));
        }
        static int Channels => AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;

        /// <summary>The head of the sound file, now that its length is known.</summary>
        void Finish()
        {
            int rate = AudioSettings.outputSampleRate, bytes = (int)(samples * 2); sound.Seek(0, SeekOrigin.Begin);
            void Word(string s) => sound.Write(System.Text.Encoding.ASCII.GetBytes(s));
            Word("RIFF"); sound.Write(36 + bytes); Word("WAVEfmt "); sound.Write(16); sound.Write((short)1); sound.Write((short)Channels); sound.Write(rate); sound.Write(rate * Channels * 2); sound.Write((short)(Channels * 2)); sound.Write((short)16); Word("data"); sound.Write(bytes); sound.Dispose();
        }
    }
}
