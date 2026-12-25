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
    /// Tools/film/make_trailer.py makes a video of them. Everything seen is the running game.
    /// </summary>
    public class Film
    {
        const int Rate = 30; const float Eye = 1.65f;
        readonly string dir; readonly Action<bool> bare; readonly Texture2D page; BinaryWriter sound; readonly StreamWriter cues;
        int shown; long samples; bool rolling, silent;
        static Game G => Game.I;
        static Village V => Game.I.V;

        /// <summary>Films into a folder. bare hides display and tool.</summary>
        public Film(string dir, Action<bool> bare)
        {
            this.dir = Path.Combine(dir, "film"); this.bare = bare; Directory.CreateDirectory(this.dir);
            page = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            Open("ton.wav"); cues = new StreamWriter(Path.Combine(this.dir, "szenen.txt"));
        }
        void Open(string file) { sound = new BinaryWriter(File.Create(Path.Combine(dir, file))); sound.Write(new byte[44]); samples = 0; }

        // ---------- the cast ----------
        static readonly string[] Names = { "Freya", "Ida", "Tjark", "Bero" };
        static readonly Item[] Loads = { Item.Log, Item.Reed, Item.Post, Item.Thatch };
        static Someone[] cast;
        /// <summary>Puts somebody somewhere, looking in a direction, at rest.</summary>
        static void Put(Someone one, Vector3 at, float yaw, bool works = false) { at.y = G.world.Floor(at); one.at = at; one.yaw = yaw; one.speed = Vector3.zero; one.works = works; one.sits = false; one.count = 0; }
        /// <summary>Lets somebody run on for one picture.</summary>
        static void Run(Someone one, Vector3 way) { var p = one.at + way / Rate; p.y = G.world.Floor(p); one.at = p; one.speed = way; one.yaw = Yaw(way); }
        static void Away() { foreach (var one in cast) Put(one, new Vector3(-20 + 3 * one.hero, 0, 110), 0); }
        static void Load(bool on) { for (int i = 0; i < 4; i++) { cast[i].item = Loads[i]; cast[i].count = on ? 3 : 0; } }

        /// <summary>What the next scene is about, in English and German, and how loud its sound is. make_trailer.py reads it.</summary>
        void Cue(float loud, string en = "", string de = "") => cues.WriteLine(shown + "\t" + loud.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\t" + en + "\t" + de);

        /// <summary>Films for so many seconds. each is called before every picture with its number.</summary>
        IEnumerator Take(float seconds, Action<int> each) { rolling = true; for (int i = 0; i < Mathf.RoundToInt(seconds * Rate); i++) { each(i); yield return Frame(); } rolling = false; }
        /// <summary>Looks from one point to another.</summary>
        void Look(Vector3 from, Vector3 to) { var d = to - from; Aim(from - Vector3.up * Eye, Yaw(d), -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); }
        static Vector3 On(Vector3 p, float high) { p.y = G.world.Floor(p) + high; return p; }
        static Vector3 Dir(float yaw) => Quaternion.Euler(0, yaw, 0) * Vector3.forward;

        /// <summary>The trailer: 64 seconds, every cut on a bar of the music, which has two seconds.</summary>
        public IEnumerator Run()
        {
            G.hud.Close(); G.player.enabled = false; Options.I.name = ""; Time.captureDeltaTime = 1f / Rate; Options.I.music = 0; G.chatter.enabled = false; AudioRenderer.Start(); bare(true);
            cast = new Someone[4]; for (int i = 0; i < 4; i++) { V.Do(new Op { what = Deed.Join, text = "film" + i }); cast[i] = new Someone { hero = i + 1, name = Names[i], look = new[] { 2, 4, 5, 1 }[i] }; } Friends.Cast.AddRange(cast);
            Away();

            // four at one tree until it falls
            G.SetTime(0.36f); var tree = G.world.trees.Where(t => t.Standing && t.transform.position.magnitude < 60 && t.transform.position.z > -20).OrderByDescending(t => G.world.trees.Where(o => o != t).Min(o => (o.transform.position - t.transform.position).sqrMagnitude)).First();
            var foot = tree.transform.position; var side = Aside(foot, 6.5f, 3); var view = Toward(side, foot); var right = Vector3.Cross(Vector3.up, view);
            for (int i = 0; i < 4; i++) { float a = Yaw(view) + new[] { -105, 105, -40, 40 }[i]; Put(cast[i], foot + Dir(a) * 1.75f, a + 180, true); }
            void Watch(int i, float shake) => Look(On(side - right * (0.012f * i), 1.1f) + UnityEngine.Random.insideUnitSphere * shake, foot + Vector3.up * 1.9f);
            for (int i = 0; i < 45; i++) { Watch(0, 0); yield return Frame(); }
            Cue(1, "Fell trees together", "Fällt gemeinsam Bäume");
            yield return Take(4, i =>
            {
                float since = (i - 78) / (float)Rate; Watch(i, since > 0 ? 0.09f * Mathf.Exp(-4 * since) : 0);
                if (i < 42 && i % 6 == 0) { var one = cast[i / 6 % 4]; Sfx.At("chop", foot, 1); Fx.Work(Item.Log, foot + (one.at - foot).normalized * 0.35f + Vector3.up * 1.1f, one.at); Fx.Leaves(foot + Vector3.up * 3.5f, 1.2f, 6); }
                if (i == 45) { tree.Fell(Vector3.Cross(Vector3.up, (right * 0.9f + view * 0.45f).normalized)); foreach (var one in cast) one.works = false; }
                if (i > 48 && i < 60) foreach (var one in cast) { var off = one.at - foot; off.y = 0; float yaw = one.yaw; Run(one, off.normalized * 2.4f); one.yaw = yaw; } else if (i == 60) foreach (var one in cast) one.speed = Vector3.zero;
                if (i == 80) foreach (var one in cast) V.Do(new Op { what = Deed.Wave, who = one.hero });
            });

            // the first huts stand; reeds, then clay
            Away(); foreach (var s in Sample.Build(V, 0)) Sample.Raise(V, s);
            yield return Dig(Item.Reed, 0, "Dig clay and cut reeds", "Stecht Lehm und schneidet Schilf"); yield return Dig(Item.Clay, 2, null, null);

            // two benches
            V.DropAll();
            for (int n = 0; n < 2; n++)
            {
                Away(); var s = V.stations[n]; V.carry[(int)s.raw] = 4; for (int i = 0; i < 4; i++) s.Put(V.me); V.DropAll(); var bench = Land.Stations[n]; var from = Aside(bench, 5, 2); float yaw = Yaw(Toward(from, bench));
                for (int i = 0; i < 2; i++) Put(cast[n * 2 + i], bench + Dir(yaw + (i == 0 ? -65 : 65)) * 1.9f, yaw + (i == 0 ? 115 : -115), true);
                for (int i = 0; i < 40; i++) { Look(On(from, 1.6f), bench + Vector3.up * 0.9f); yield return Frame(); }
                if (n == 0) Cue(1, "Work it at the benches", "Bearbeitet alles an den Werkplätzen");
                yield return Take(1, i => { Look(On(from + Dir(yaw) * (0.03f * i), 1.6f), bench + Vector3.up * 0.9f); if (i % 8 == 2) { Sfx.At(n == 0 ? "chop" : "soft", bench, 1); Fx.Work(s.raw, bench + Vector3.up * 0.8f, from, 1.2f); } });
            }

            // home with it, first towards the camera, then alongside
            foreach (bool along in new[] { false, true })
            {
                for (int i = 0; i < 4; i++) Put(cast[i], new Vector3(-1.6f + i % 2 * 2.6f + i * 0.3f, 0, 46 - i * 2.1f - (along ? 6 : 0)), 180); Load(true); var way = Vector3.back * 5.2f; var lens = along ? new Vector3(6.2f, 0, 34) : new Vector3(0.6f, 0, 33);
                void Track() { for (int n = 0; n < 4; n++) Run(cast[n], way + Vector3.right * (0.5f * Mathf.Sin(n * 2 + cast[n].at.z * 0.4f))); lens += way / Rate * (along ? 1 : 0.86f); Look(On(lens, along ? 1 : 0.8f), cast[along ? 1 : 0].at + Vector3.up); }
                for (int i = 0; i < 20; i++) { Track(); yield return Frame(); }
                if (!along) Cue(1.2f, "Carry it home", "Tragt es nach Hause");
                yield return Take(2, i => { Track(); if (i % 5 == 0) Sfx.At("step", cast[i / 5 % 4].at, 0.8f); });
            }

            // a place for a house, chosen with the eyes
            Away(); Load(false); G.player.enabled = true; bare(true); var spot = new Vector3(6, 0.1f, 25); yield return Settle(10, spot, 60, 12); G.builder.Begin(Plans.Find("house4"));
            for (int i = 0; i < 8; i++) { G.player.Teleport(spot, 40, 13); yield return Frame(); }
            Cue(1, "Choose where it stands", "Bestimmt selbst den Platz"); yield return Take(2, i => G.player.Teleport(spot, Mathf.Lerp(40, 88, Mathf.SmoothStep(0, 1, i / 50f)), 13)); G.builder.Stop(); G.player.enabled = false; bare(true);

            // four build it, from the plan to the roof
            int epoch = 1; var laid = Sample.Build(V, 1, 0); yield return Raise(laid.Find(s => s.plan.id == "house4"), 4, "Set every part by hand", "Setzt jedes Teil von Hand");

            // the whole village grows
            Away(); float loud = Options.I.effects; Options.I.effects = loud * 0.2f; int last = Plans.EpochNames.Length - 1;
            yield return Settle(10, new Vector3(-30, 30, -40), 30, 24); Cue(1, "Grow from a camp to a market town", "Vom Lager zur Marktstadt");
            yield return Move(10, new Vector3(-30, 30, -40), new Vector3(-44, 36, -30), 30, 38, 24, 25, k =>
            {
                float all = k * 1.08f * last; int now = Mathf.Min(last, 1 + (int)all); float share = k * 1.08f >= 1 ? 1 : Mathf.Repeat(all, 1) * 1.25f;
                while (epoch < now) { foreach (var s in laid) Sample.Raise(V, s); laid = Sample.Build(V, ++epoch, 0); }
                foreach (var s in laid) Sample.Raise(V, s, Mathf.RoundToInt(s.done.Length * Mathf.Min(1, share)) - s.DoneCount);
                G.SetTime(Mathf.Lerp(0.34f, 0.62f, k));
            });
            foreach (var s in laid) Sample.Raise(V, s); Options.I.effects = loud;

            // somebody has a wish, on the empty shore with the village behind
            G.SetTime(0.42f); V.DropAll(); var see = new Vector3(-7, 0.1f, -25); var asks = G.villagers[0];
            for (int i = 0; i < 3; i++) { var v = G.villagers[i]; v.Stay(); if (v.person.wish != Wish.None) V.Do(new Op { what = Deed.Fade, who = -1, a = v.person.n }); v.transform.position = see + new Vector3(i * i * 1.1f - i * 2.3f, 0, 2.5f + i * 1.3f); v.transform.rotation = Quaternion.Euler(0, 180, 0); G.world.OnGround(v.transform); }
            yield return Settle(150, see, 0, 0); V.Do(new Op { what = Deed.Wish, who = -1, a = asks.person.n, b = (int)Wish.Bring, c = (int)Item.Clay, x = 2 }); V.carry[(int)Item.Clay] = 2;
            G.hud.ShowPlay(false, true); G.player.ShowHands(true); G.player.enabled = true; yield return Settle(20, see, Yaw(asks.transform.position - see), 2);
            Cue(2.4f, "Villagers have wishes of their own", "Bewohner mit eigenen Wünschen"); yield return Take(4, i => { if (i is 50 or 56) asks.Use(0); if (i == 85) V.Do(new Op { what = Deed.Wave, who = V.me }); }); V.DropAll(); G.player.enabled = false; G.player.ShowHands(false);

            // all four, running up to the camera and greeting, names over their heads
            for (int i = 0; i < 4; i++) Put(cast[i], new Vector3(-2.7f + i * 1.8f, 0, 51 - i % 2 * 1.4f), 180); var street = new Vector3(0, 0, 34);
            for (int i = 0; i < 20; i++) { foreach (var one in cast) Run(one, Vector3.back * 0.01f); Look(On(street, 1.35f), new Vector3(0, 1.4f, 44)); yield return Frame(); }
            Cue(1.4f, "Online co-op for 1 to 4 players", "Online-Koop für 1 bis 4 Spieler");
            yield return Take(4, i =>
            {
                foreach (var one in cast) if (one.at.z > 39.2f + one.hero % 2 * 0.5f) { Run(one, Vector3.back * 5.4f); if ((i + one.hero * 2) % 9 == 0) Sfx.At("step", one.at, 0.8f); } else if (one.speed.z < 0) { one.speed = Vector3.zero; V.Do(new Op { what = Deed.Wave, who = one.hero }); }
                if (i == 95) foreach (var one in cast) V.Do(new Op { what = Deed.Wave, who = one.hero });
                Look(On(street, 1.35f), new Vector3(0, 1.4f, 44));
            });

            // and at work on one timber-framed house
            Site big = null; var plan = Plans.Find("timber"); for (int i = 0; i < 900 && big == null; i++) { float a = i * 2.4f, r = 0.8f * Mathf.Sqrt(i); var p = V.Snap(plan.At(new Vector3(30 + r * Mathf.Cos(a), 0, 74 + r * Mathf.Sin(a)), 180)); if (V.Refuses(p) == null) { V.Found("timber", p.pos, p.yaw); big = V.sites[V.sites.Count - 1]; } }
            if (big != null) yield return Raise(big, 4, "Build one village together", "Baut zusammen ein Dorf"); G.hud.ShowPlay(false);

            // home through the rain
            var rain = G.GetComponent<Rain>(); rain.Set(true); G.SetTime(0.42f); Load(true); for (int i = 0; i < 4; i++) { Put(cast[i], new Vector3(-1.5f + i % 2 * 2.8f, 0, 44 - i * 2), 180); } Load(true); var at = new Vector3(0.4f, 0, 30);
            void Wet() { foreach (var one in cast) Run(one, Vector3.back * 5.6f); at += Vector3.back * (4.9f / Rate); Look(On(at, 0.7f), cast[1].at + Vector3.up * 1.1f); }
            for (int i = 0; i < 25; i++) { Wet(); yield return Frame(); } Cue(1.3f, "In any weather", "Bei jedem Wetter"); yield return Take(2, i => { Wet(); if (i % 5 == 0) Sfx.At("splash", cast[i / 5 % 4].at, 0.5f); }); rain.Clear(); Load(false); Away();

            // a pack of deer gallops past
            G.SetTime(0.31f); yield return Settle(10, new Vector3(6, 0.1f, -30), 300, 0); var pack = G.world.wild.Where(w => w.Kind.id == "deer").Take(4).ToList();
            for (int i = 0; i < pack.Count; i++) { pack[i].transform.position = new Vector3(-19 - i % 2 * 2.5f - i, 0, -23.5f + i % 2 * 2.2f); G.world.OnGround(pack[i].transform); }
            var hunter = cast[2]; Put(hunter, new Vector3(-31, 0, -23), 90); var lead = pack[0].transform.position; void Chase() { Run(hunter, Vector3.right * 5.4f); var mid = Vector3.zero; foreach (var w in pack) mid += w.transform.position / pack.Count; lead = Vector3.Lerp(lead, mid, 0.25f); Look(On(new Vector3(3, 0, -28.5f), 1.1f), lead + Vector3.up * 0.8f); }
            for (int i = 0; i < 22; i++) { Chase(); yield return Frame(); } Cue(1.6f, "Meet the animals of the forest", "Begegnet den Tieren des Waldes"); yield return Take(2, i => { Chase(); if (i % 4 == 0) Sfx.At("step", lead, 0.9f); });

            // a stick for the dog
            G.SetTime(0.4f); var dog = G.world.wild.Find(w => w.Tame); Away(); Put(cast[0], new Vector3(-8, 0, -24), 90); dog.transform.position = new Vector3(-6.4f, 0, -24.8f); G.world.OnGround(dog.transform);
            for (int i = 0; i < 15; i++) { Look(On(new Vector3(6.5f, 0, -25.5f), 0.6f), dog.transform.position + Vector3.up * 0.8f); yield return Frame(); } var eyes = dog.transform.position;
            Cue(1.6f); yield return Take(2, i => { if (i == 4) V.Do(new Op { what = Deed.Throw, who = cast[0].hero, x = 4, z = -24 }); eyes = Vector3.Lerp(eyes, dog.transform.position, 0.2f); Look(On(new Vector3(6.5f, 0, -25.5f), 0.6f), eyes + Vector3.up * 0.6f); });

            // tag: the player is after a child, and so are two friends
            G.hud.ShowPlay(false); var kid = G.kids.all.Where(k => !k.home).OrderBy(k => (k.transform.position - new Vector3(0, 0, 8)).sqrMagnitude).First(); var me = Aside(kid.transform.position, 6, 3); yield return Settle(4, me, Yaw(kid.transform.position - me), 6); kid.Use(0); eyes = kid.transform.position; Away();
            Vector3 Step(Vector3 from, Vector3 to, float pace) { var road = V.paths.Find(from, to); var next = road.Count > 1 && Flat(road[0] - from).magnitude < 0.6f ? road[1] : road[0]; return Vector3.MoveTowards(Flat(from), Flat(next), pace / Rate); }
            void Hunt(int i) { if (Flat(kid.transform.position - me).magnitude > 2.6f) me = Step(me, kid.transform.position, 4.3f); eyes = Vector3.Lerp(eyes, kid.transform.position, 0.16f); Look(On(me, 1.45f + 0.03f * Mathf.Sin(i * 0.6f)), eyes + Vector3.up * 0.7f); }
            for (int i = 0; i < 50; i++) { Hunt(i); yield return Frame(); } Cue(1.8f, "Play tag with the children", "Spielt Fangen mit den Kindern"); yield return Take(4, i => { Hunt(i); if (i % 9 == 0) Sfx.At("step", me, 0.7f); });

            // evening by the fire: music, dance and friends
            G.SetTime(0.755f); int seat = 0; foreach (var one in cast) { if (one.hero > 2) { Put(one, Dir(200 + 50 * one.hero) * 4.6f, 20 + 50 * one.hero); continue; } while (seat < 6 && !Villager.Vacant(seat)) seat++; if (Villager.SeatAt(Mathf.Min(seat++, 5), out var place, out var ahead)) { Put(one, place, Yaw(ahead)); one.sits = true; } }
            var fire = Aside(Vector3.zero, 8, 2); Time.timeScale = 4; for (int i = 0; i < 330; i++) { if (i == 200) V.Do(new Op { what = Deed.Wave, who = 3 }); G.SetTime(0.755f); Look(On(fire, 1.7f), Vector3.up * 0.9f); yield return Frame(); } Time.timeScale = 1;
            Cue(2.2f, "Warm up by the fire", "Wärmt euch am Feuer"); yield return Take(4, i => { if (i is 10 or 70) foreach (var one in cast) if (!one.sits) V.Do(new Op { what = Deed.Wave, who = one.hero }); Look(On(Quaternion.Euler(0, 0.12f * i, 0) * fire, 1.7f), Vector3.up * 0.9f); });

            // the river, and farewell from above with room for the title
            Away(); G.SetTime(0.70f); yield return Settle(40, new Vector3(68, 1.6f, 12), 335, 4); Cue(3); yield return Move(4, new Vector3(68, 1.6f, 12), new Vector3(66, 1.2f, 17), 335, 325, 4, 3);
            G.SetTime(0.735f); yield return Settle(60, new Vector3(-32, 20, -36), 34, 8); Cue(3, "*1 to 4 players · Online co-op", "*1 bis 4 Spieler · Online-Koop"); yield return Move(8, new Vector3(-32, 20, -36), new Vector3(-42, 31, -51), 34, 37, 8, 8);
            cues.Dispose(); Friends.Cast.Clear();

            // the music on its own, in one piece under all scenes
            Finish(); Open("musik.wav"); Options.I.music = 1; Options.I.ambience = Options.I.effects = 0; G.SetTime(0.4f); G.player.enabled = false; Sfx.Tune(); silent = true; rolling = true;
            for (int i = shown; i > 0; i--) yield return Frame();
            AudioRenderer.Stop(); Time.captureDeltaTime = 0; Finish();
        }

        /// <summary>Two friends gather something for a second.</summary>
        IEnumerator Dig(Item item, int first, string en, string de)
        {
            var g = G.world.gathers.Where(o => o.item == item).OrderBy(o => o.transform.position.magnitude).First().transform.position; var home = Toward(g, new Vector3(0, 0, -8)); float yaw = Yaw(home);
            for (int i = 0; i < 2; i++) { var p = g + Dir(yaw + (i == 0 ? 75 : -75)) * 1.3f; Put(cast[first + i], p, Yaw(g - p), true); }
            var lens = g + home * 4.2f; for (int i = 0; i < 40; i++) { Look(On(lens, 1.3f), g + Vector3.up * 0.8f); yield return Frame(); }
            if (en != null) Cue(1.2f, en, de);
            yield return Take(1, i => { Look(On(lens - home * (0.03f * i), 1.3f), g + Vector3.up * 0.8f); if (i % 7 == 2) { Sfx.At(item == Item.Clay ? "soft" : "cut", g, 1); Fx.Work(item, g + Vector3.up * 0.7f, lens, 1.3f); if (item == Item.Reed) Fx.Splash(g); } });
            Away();
        }

        /// <summary>All four build a house, the camera goes around it.</summary>
        IEnumerator Raise(Site s, float seconds, string en, string de)
        {
            var at = s.plan.pos; float wide = s.plan.half.magnitude, open = 0, most = -1;
            for (int a = 0; a < 360; a += 15) { float room = 0; for (float r = wide; r < wide + 7 && V.paths.Open(at + Dir(a) * r) && V.paths.Open(at + Dir(a + 25) * r); r += 0.5f) room++; if (room > most) { most = room; open = a; } }
            for (int i = 0; i < 4; i++) { var p = at + Dir(open + new[] { -50, 60, -12, 28 }[i]) * (wide + 0.5f); Put(cast[i], p, Yaw(at - p), true); }
            void View(float k) => Look(On(at + Dir(open - 6 + 30 * k) * (wide + 6.5f - k), 1.9f + k), at + Vector3.up * Mathf.Lerp(1.3f, 2.2f, k));
            for (int i = 0; i < 25; i++) { View(0); yield return Frame(); }
            float loud = Options.I.effects; Options.I.effects = loud * 0.45f; Cue(1.1f, en, de); int n = Mathf.RoundToInt(seconds * Rate);
            yield return Take(seconds, i => { float k = i / (n - 1f); View(k); Sample.Raise(V, s, Mathf.RoundToInt(s.done.Length * Mathf.InverseLerp(0.02f, 0.86f, k)) - s.DoneCount); if (i == (int)(n * 0.87f)) foreach (var one in cast) { one.works = false; V.Do(new Op { what = Deed.Wave, who = one.hero }); } });
            Options.I.effects = loud; Away();
        }

        // ---------- the camera ----------
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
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
