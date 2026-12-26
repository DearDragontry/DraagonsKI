using System.Collections;
using System.Linq;
using UnityEngine;

namespace Villages
{
    /// <summary>
    /// Upright scenes for short videos, 1080 x 1920: -shots [folder] -kurz writes them like the trailer, one after the other and without text.
    /// szenen.txt names the first picture of each. Tools/film/make_shorts.py cuts them.
    /// </summary>
    public partial class Film
    {
        void Lens(float angle) => G.player.cam.fieldOfView = angle;
        static Vector3 Right(Vector3 way) => Vector3.Cross(Vector3.up, way);

        /// <summary>All scenes: first those that need the empty valley, then the village grows, then life in it.</summary>
        public IEnumerator Shorts()
        {
            Begin(); Away(); G.SetTime(0.36f);
            yield return Timber(4, 5, "four"); yield return Timber(1, 3.5f, "one");

            // from the empty meadow to the market town: two seconds for each epoch, on the bars of the music
            Away(); Lens(72); int last = Plans.EpochNames.Length - 1, epoch = 0; float loud = Options.I.effects; Options.I.effects = loud * 0.2f;
            Vector3 low = new Vector3(0, 13, -27), high = new Vector3(-5, 33, -52);
            G.SetTime(0.34f); yield return Settle(20, low, 0, 22); var laid = Sample.Build(V, 0, 0); Cue(1, "grow");
            yield return Move(2 * (last + 1), low, high, 0, 4, 22, 18, k =>
            {
                float all = k * (last + 1); int now = Mathf.Min(last, (int)all);
                while (epoch < now) { foreach (var s in laid) Sample.Raise(V, s); laid = Sample.Build(V, ++epoch, 0); }
                foreach (var s in laid) Sample.Raise(V, s, Mathf.RoundToInt(s.done.Length * Mathf.Min(1, (all - now) * 1.3f)) - s.DoneCount);
                G.SetTime(Mathf.Lerp(0.34f, 0.6f, k));
            });
            foreach (var s in laid) Sample.Raise(V, s); Options.I.effects = loud;
            cues.WriteLine("#\t" + V.Placed + " parts");

            // the finished town, with sky above for words and title
            G.SetTime(0.42f); yield return Settle(60, new Vector3(-3, 17, -30), 2, 9); Cue(3, "town"); yield return Move(5, new Vector3(-3, 17, -30), new Vector3(-5, 25, -44), 2, 5, 9, 11);
            G.SetTime(0.728f); yield return Settle(60, new Vector3(-6, 22, -40), 4, 6); Cue(3, "dusk"); yield return Move(6, new Vector3(-6, 22, -40), new Vector3(-9, 28, -50), 4, 8, 6, 8);

            // what the hands do
            G.SetTime(0.4f); yield return Dig(Item.Reed, 0, "reed", "", 2); yield return Dig(Item.Clay, 2, "clay", "", 2);

            // home with it down the street, towards the camera and alongside
            foreach (bool along in new[] { false, true })
            {
                for (int i = 0; i < 4; i++) Put(cast[i], along ? new Vector3(0.5f - i % 2 * 0.9f, 0, 46 - i * 1.25f) : new Vector3(new[] { -1.05f, 0.35f, -0.35f, 1.05f }[i], 0, 45 + new[] { 0, 1.3f, 2.9f, 0.7f }[i]), 180);
                Villager.Ahead = true; Load(true); Clear(new Vector3(0, 0, 38), 18); Lens(along ? 64 : 60); var way = Vector3.back * 5.2f; var lens = along ? new Vector3(3.6f, 0, 37.3f) : new Vector3(0, 0, 38.6f);
                void Track() { for (int n = 0; n < 4; n++) Run(cast[n], way + Vector3.right * (0.3f * Mathf.Sin(n * 2 + cast[n].at.z * 0.4f))); lens += way / Rate * (along ? 1 : 0.94f); var mid = (cast[0].at + cast[1].at + cast[2].at + cast[3].at) / 4; Look(On(lens, along ? 1 : 0.7f), mid + Vector3.up * 1.2f); }
                for (int i = 0; i < 15; i++) { Track(); yield return Frame(); }
                Cue(1.2f, along ? "beside" : "carry"); yield return Take(2.5f, i => { Track(); if (i % 5 == 0) Sfx.At("step", cast[i / 5 % 4].at, 0.8f); });
            }
            Load(false); Away(); Villager.Ahead = false;

            // two houses, from the plan to the roof
            Lens(90); foreach (string kind in new[] { "house4", "timber" }) if (Plot(kind) is Site s) yield return Raise(s, 5, kind, "", kind == "house4" ? 1 : 4);
            Lens(72);

            // the goats graze elsewhere from now on
            foreach (var r in Object.FindObjectsByType<Roamer>()) r.Move(new Vector3(30, 0, 92), 4, true);

            // deer at full gallop past the camera, all four after them
            G.SetTime(0.36f); Clear(new Vector3(-6, 0, -23), 26); yield return Settle(10, new Vector3(6, 0.1f, -23), 270, 0); var pack = G.world.wild.Where(w => w.Kind.id == "deer").Take(4).ToList();
            for (int i = 0; i < pack.Count; i++) { var w = pack[i].transform; w.position = new Vector3(-30 - i * 1.7f, 0, -23 + i % 2 * 1.7f); G.world.OnGround(w); pack[i].Dash(new Vector3(45, 0, w.position.z)); }
            for (int i = 0; i < 4; i++) Put(cast[i], new Vector3(-35.5f - i % 2 * 1.3f, 0, -24 + i * 1.1f), 90);
            float front = pack[0].transform.position.x;
            void Chase() { foreach (var one in cast) Run(one, Vector3.right * 9.2f); front = Mathf.Lerp(front, pack[0].transform.position.x, 0.5f); Look(On(new Vector3(front + 5.5f, 0, -27.8f), 1), new Vector3(front - 1.2f, 1.5f, -22.6f)); }
            for (int i = 0; i < 24; i++) { Chase(); yield return Frame(); }
            Cue(1.6f, "deer"); yield return Take(2.5f, i => { Chase(); if (i % 4 == 0) Sfx.At("step", pack[0].transform.position, 0.9f); }); foreach (var w in pack) w.gameObject.SetActive(false);

            // the dog brings the stick right up to the camera
            G.SetTime(0.4f); var dog = G.world.wild.Find(w => w.Tame); Away(); Clear(new Vector3(-4, 0, -24), 16); Put(cast[0], new Vector3(-6.4f, 0, -23.6f), 90); dog.Rest(new Vector3(-9.5f, 0, -24.9f), 90); var eyes = new Vector3(-6, 0.5f, -24.3f); var ground = new Vector3(0.6f, 0, -25);
            for (int i = 0; i < 15; i++) { Look(On(ground, 0.65f), eyes); yield return Frame(); }
            Cue(1.6f, "dog"); yield return Take(2.5f, i => { if (i == 3) { V.Do(new Op { what = Deed.Throw, who = cast[0].hero, x = -1.6f, z = -24.6f }); Sfx.At("bark", dog.transform.position, 0.8f); } eyes = Vector3.Lerp(eyes, dog.transform.position + Vector3.up * 0.55f, i < 54 ? 0.12f : 0.03f); Look(On(ground, 0.65f), eyes); });

            // all four run up to the camera and wave
            Villager.Ahead = true; Clear(new Vector3(0, 0, 42), 14); Lens(64); var street = new Vector3(0, 0, 34); for (int i = 0; i < 4; i++) Put(cast[i], new Vector3(-1.2f + i * 0.8f, 0, 47 - i % 2 * 1.4f), 180);
            for (int i = 0; i < 20; i++) { foreach (var one in cast) Run(one, Vector3.back * 0.01f); Look(On(street, 1.2f), new Vector3(0, 1.5f, 44)); yield return Frame(); }
            Cue(1.4f, "greet"); yield return Take(4, i =>
            {
                foreach (var one in cast) if (one.at.z > 39.3f + one.hero % 2 * 0.6f) { Run(one, Vector3.back * 5.4f); if ((i + one.hero * 2) % 9 == 0) Sfx.At("step", one.at, 0.8f); } else if (one.speed.z < 0) { one.speed = Vector3.zero; V.Do(new Op { what = Deed.Wave, who = one.hero }); }
                if (i == 85) foreach (var one in cast) V.Do(new Op { what = Deed.Wave, who = one.hero });
                Look(On(street, 1.2f), new Vector3(0, 1.5f, 44));
            });

            Villager.Ahead = false; Lens(76); yield return Evening("fire", "");
            cues.Dispose(); Friends.Cast.Clear(); AudioRenderer.Stop(); Time.captureDeltaTime = 0; Finish(); G.player.cam.targetTexture = null;
        }

        /// <summary>Some friends fell a tree. Four let it crash down right before the camera, one alone lets it fall across the picture.</summary>
        IEnumerator Timber(int hands, float seconds, string name)
        {
            Away(); bool four = hands > 1; var tree = G.world.trees.Where(t => t.Standing && t.transform.position.magnitude < 60 && t.transform.position.z > -20).OrderByDescending(t => G.world.trees.Where(o => o != t).Min(o => (o.transform.position - t.transform.position).sqrMagnitude)).First();
            var foot = tree.transform.position; float tall = tree.GetComponentInChildren<Renderer>().bounds.max.y - foot.y; var side = Aside(foot, four ? tall + 2.6f : 4.6f, 3); var view = Toward(side, foot); var right = Right(view); Lens(four ? 58 : 66);
            for (int i = 0; i < hands; i++) { float a = Yaw(view) + (four ? new[] { -105, 105, -40, 40 }[i] : -35); Put(cast[i], foot + Dir(a) * (four ? 1.75f : 1.5f), a + 180, true); }
            int cut = Mathf.RoundToInt((seconds - 2.5f) * Rate), land = cut + 33;   // it falls for 1.1 seconds
            void Watch(int i) { float since = (i - land) / (float)Rate; Look(On(side - view * (0.006f * i), four ? 1 : 0.8f) + Random.insideUnitSphere * (since > 0 ? (four ? 0.16f : 0.07f) * Mathf.Exp(-4 * since) : 0), foot + Vector3.up * (four ? 2.7f : 1.7f)); }
            for (int i = 0; i < 45; i++) { Watch(0); yield return Frame(); }
            Cue(1, name);
            yield return Take(seconds, i =>
            {
                Watch(i); int beat = four ? 6 : 15;
                if (i < cut - 3 && i % beat == 0) { var one = cast[i / beat % hands]; Sfx.At("chop", foot, 1); Fx.Work(Item.Log, foot + (one.at - foot).normalized * 0.35f + Vector3.up * 1.1f, one.at, four ? 1 : 1.6f); Fx.Leaves(foot + Vector3.up * 3.5f, 1.2f, 6); }
                if (i == cut) { tree.Fell(Vector3.Cross(Vector3.up, four ? -view : (right * 0.9f + view * 0.45f).normalized)); foreach (var one in cast) one.works = false; }
                if (i > cut + 3 && i < cut + 15) for (int n = 0; n < hands; n++) { var one = cast[n]; float yaw = one.yaw; Run(one, Toward(foot, one.at) * 2.4f); one.yaw = yaw; } else if (i == cut + 15) foreach (var one in cast) one.speed = Vector3.zero;
                if (i == land + 6) for (int n = 0; n < hands; n++) V.Do(new Op { what = Deed.Wave, who = cast[n].hero });
            });
        }
    }
}
