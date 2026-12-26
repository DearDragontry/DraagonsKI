using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Villages
{
    /// <summary>
    /// Unattended check: start the game with -shots [folder]. It builds the sample village by the real rules, lets the villagers work and wish, takes
    /// pictures, measures the frame rate, writes bericht.txt and quits. "-menues" takes only the menus and clicks through them, "-tiere" only the animals, "-regen" only the rain, "-hand" only map, tools, fence, footbridge and goats, "-film" the trailer, "-kurz" upright scenes for short videos, "-gastgeber" and "-gast" two games that play together, "-tempo" only the frame rate, "-einzeln" every part drawn on its own to compare, "-schnell" leaves out the
    /// menus and the working villagers, -nur "name,x,y,z,yaw,pitch,time;..." takes only these pictures of the finished village. It never touches a save.
    /// </summary>
    public class ShotRun : MonoBehaviour
    {
        static readonly string[] args = Environment.GetCommandLineArgs();
        static bool Has(string name) => Array.IndexOf(args, name) >= 0;
        public static bool Requested => Has("-shots");
        string dir; int errors;
        readonly System.Text.StringBuilder report = new System.Text.StringBuilder();
        static Game G => Game.I;
        static Village V => Game.I.V;

        void Awake()
        {
            int i = Array.IndexOf(args, "-shots") + 1;
            dir = i < args.Length ? args[i] : ".";
            Directory.CreateDirectory(dir);
            Application.runInBackground = true;
            Application.logMessageReceived += (msg, stack, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; report.AppendLine(type + ": " + msg + "\n" + stack); } };
            StartCoroutine(Run());
        }

        void Check(bool good, string what) { if (!good) errors++; report.AppendLine((good ? "ok      " : "FEHLER  ") + what); }
        void Done()
        {
            report.AppendLine(SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsDeviceType + ", " + Screen.width + "x" + Screen.height + ", Fehler " + errors);
            File.WriteAllText(Path.Combine(dir, "bericht.txt"), report.ToString()); Application.Quit(errors == 0 ? 0 : 1);
        }

        IEnumerator Run()
        {
            if (Has("-einzeln")) ((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline).gpuResidentDrawerMode = UnityEngine.Rendering.GPUResidentDrawerMode.Disabled;
            if (Has("-deutsch")) { Options.I.language = 1; Options.Apply(); G.hud.Relabel(); }
            yield return new WaitForSeconds(2);
            yield return Snap("00_titel");
            if (Has("-vier")) { yield return Four(Has("-gast")); Done(); yield break; }
            if (Has("-gast") || Has("-gastgeber")) { yield return Together(Has("-gast")); if (V.Guest || Has("-gastgeber")) Done(); yield break; }
            if (Has("-kurz")) { yield return new Film(dir, Bare, true).Shorts(); Done(); yield break; }
            if (Has("-film")) { yield return new Film(dir, Bare).Run(); Done(); yield break; }
            if (Has("-menues")) { yield return Menus(); Done(); yield break; }
            G.hud.Close();
            int only = Array.IndexOf(args, "-nur") + 1;
            if (only > 0)
            {
                for (int e = 0; e < Plans.EpochNames.Length; e++) Sample.Build(V, e);
                yield return new WaitForSeconds(6);
                foreach (var one in args[only].Split(';'))
                {
                    var c = one.Split(','); float N(int i) => float.Parse(c[i], System.Globalization.CultureInfo.InvariantCulture);
                    yield return Shot(c[0], new Vector3(N(1), N(2), N(3)), N(4), N(5), N(6));
                }
                Done(); yield break;
            }

            if (Has("-regen") || Has("-tempo"))
            {
                for (int e = 0; e < Plans.EpochNames.Length; e++) Sample.Build(V, e);
                yield return new WaitForSeconds(6); yield return Has("-tempo") ? Tempo() : Showers(); Done(); yield break;
            }
            if (Has("-hand")) { yield return Hands(); Done(); yield break; }
            if (Has("-epochen")) { yield return Epochs(); Done(); yield break; }
            if (Has("-tiere")) { yield return Animals(); Done(); yield break; }
            // the camp: the way into the game as the player sees it
            yield return Shot("01_start", new Vector3(0, 0.1f, 3.2f), 180, 5, 0.4f);
            yield return Placing();
            for (int e = 0; e < Plans.EpochNames.Length; e++)
            {
                var laid = Sample.Build(V, e, 0.45f); if (e == 1 || e == 5) yield return Shot("02_baustelle_" + e, new Vector3(0, 0.1f, e == 1 ? 3 : 38), 350, 0, 0.42f);
                Check(laid.Count == Sample.Planned(e), "Epoche " + e + ": " + laid.Count + " von " + Sample.Planned(e) + " Bauten haben Platz");
                foreach (var s in laid) Sample.Raise(V, s);
                yield return new WaitForSeconds(1.5f); yield return Shot("03_epoche_" + e, new Vector3(2, 0.1f, -9), 355, -2, 0.42f, 1);
                if (e == 1 && !Has("-schnell")) yield return Work();
            }
            Check(V.Won, "alle Ziele erreicht: " + V.Placed + " Teile, " + V.Population + " Bewohner, " + V.Shells + " Muscheln, " + V.sites.Count + " Bauten");
            yield return Wishes();

            foreach (var (name, pos, yaw, pitch) in new[]
            {
                ("10_dorf_oben", new Vector3(-34, 34, -34), 32f, 24f), ("11_dorf_oben_norden", new Vector3(40, 38, 118), 205f, 24f), ("12_strasse", new Vector3(0, 0.1f, 10), 0f, -2f), ("13_markt", new Vector3(-4, 0.1f, 47), 20f, -3f), ("14_palisade", new Vector3(3, 0.1f, 97), 185f, 0f),
                ("20_fluss", new Vector3(55, 0.1f, 12), 20f, 4f), ("21_muehle", new Vector3(66, 5, 14), 335f, 12f), ("22_bruecke", new Vector3(57, 0.1f, 36), 48f, 2f), ("23_auf_der_bruecke", new Vector3(66, 1.6f, 43), 190f, 8f), ("24_bach", new Vector3(-50, 0.1f, 3), 335f, 14f), ("25_steg", new Vector3(-51, 0.1f, 14), 215f, 14f), ("26_teich", new Vector3(-74, 0.1f, 70), 295f, 8f),
                ("27_see", new Vector3(-6, 0.1f, -28), 185f, 0f), ("28_vom_see", new Vector3(10, 3, -58), 352f, 2f), ("29_muendung", new Vector3(48, 6, -44), 25f, 14f), ("30_wald", new Vector3(-24, 0.1f, 104), 330f, 0f), ("31_waldboden", new Vector3(-76, 0.1f, 40), 200f, 14f), ("32_waldrand", new Vector3(-37, 0.1f, 57), 285f, 0f), ("33_jenseits", new Vector3(96, 0.1f, 40), 265f, 0f), ("34_huegel", new Vector3(14, 26, 150), 180f, 14f)
            }) yield return Shot(name, pos, yaw, pitch, 0.4f);
            foreach (var (name, time) in new[] { ("40_morgen", 0.27f), ("41_abend", 0.735f), ("42_nacht", 0.95f) })
            {
                yield return Shot(name + "_strasse", new Vector3(0, 0.1f, 10), 0, -2, time); yield return Shot(name + "_fluss", new Vector3(55, 0.1f, 12), 20, 4, time); yield return Shot(name + "_wald", new Vector3(-37, 0.1f, 57), 285, 0, time); yield return Shot(name + "_oben", new Vector3(-34, 34, -34), 32, 24, time);
            }
            yield return Extras();
            yield return Animals(); yield return Showers();
            yield return Evening();
            G.hud.Show(Page.Title); yield return new WaitForSeconds(1); yield return Snap("50_titel_dorf"); G.hud.Close();

            yield return Tempo();
            Done();
        }

        /// <summary>The frame rate at five places in every quality.</summary>
        IEnumerator Tempo()
        {
            int asked = Options.I.quality;
            for (int q = 2; q >= 0; q--)
            {
                Options.I.quality = q; Options.Apply(); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
                foreach (var (name, pos, yaw, pitch, time) in new[] { ("Straße", new Vector3(0, 1.75f, 10), 0f, 0f, 0.4f), ("oben", new Vector3(-34, 34, -34), 32f, 24f, 0.4f), ("Fluss", new Vector3(55, 1.8f, 12), 20f, 4f, 0.4f), ("Wald", new Vector3(-24, 2f, 104), 150f, 0f, 0.4f), ("nachts am Feuer", new Vector3(3.5f, 2.6f, 6.5f), 208f, 14f, 0.95f) })
                {
                    G.player.enabled = false; G.player.Teleport(pos, yaw); G.player.cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0); G.SetTime(time); yield return new WaitForSeconds(1);
                    yield return Speed(Options.Qualities[q] + ", " + name);
                }
            }
            Options.I.quality = asked; Options.Apply();
        }

        /// <summary>Building freely: catalogue, a place that fits, one that does not, and the first parts.</summary>
        IEnumerator Placing()
        {
            G.hud.ToggleBuild(); yield return Snap("04_baufenster"); G.hud.Close();
            G.player.Teleport(new Vector3(0, 0.1f, 9), 30, 12); G.SetTime(0.4f); G.builder.Begin(Plans.Find("hut")); yield return new WaitForSeconds(0.6f); yield return Snap("05_vorschau");
            G.player.Teleport(new Vector3(0, 0.1f, 9), 180, 12); yield return new WaitForSeconds(0.4f); yield return Snap("05_vorschau_kein_platz"); G.builder.Stop();
        }

        /// <summary>
        /// Two started games play together: "-gastgeber" opens a sample village, "-gast" comes in over 127.0.0.1. Both build, watch each other and write
        /// down the number by which one sees whether the villages are the same.
        /// </summary>
        IEnumerator Together(bool guest)
        {
            Options.I.name = guest ? "Freya" : "Bero";
            if (guest && !V.Guest) { for (int i = 0; i < 40; i++) { if (!Friends.Live) Friends.Visit("127.0.0.1"); yield return new WaitForSeconds(2); } Check(false, "eingelassen: " + Friends.Note); Done(); yield break; }
            G.hud.Close(); G.SetTime(0.4f);
            if (!guest)
            {
                for (int e = 0; e < 4; e++) foreach (var s in Sample.Build(V, e, 0)) Sample.Raise(V, s);
                Friends.Open(false); Check(Friends.Live, "Dorf geöffnet"); G.hud.Show(Page.Friends); yield return Snap("70_zusammen_wartet"); G.hud.Close();
                for (float t = 0; t < 120 && G.players.Count < 2; t += Time.unscaledDeltaTime) yield return null;
            }
            var start = new Vector3(guest ? 1.6f : -1.6f, 0.1f, 8); G.player.Teleport(start, guest ? 270 : 90);
            // both begin together: when the other stands where they should
            for (float t = 0; t < 60 && !(G.players.Count == 2 && (G.players[1].at - new Vector3(-start.x, 0, 8)).magnitude < 1); t += Time.unscaledDeltaTime) yield return null;
            yield return new WaitForSeconds(3); int sites = V.sites.Count, placed = V.Placed;
            Check(G.players.Count == 2, "zu zweit im Dorf: " + V.Placed + " Teile, " + G.villagers.Count + " Bewohner"); if (G.players.Count < 2) yield break;
            yield return Snap("71_begegnung"); G.hud.Show(Page.Friends); yield return Snap("72_zusammen"); G.hud.Close();
            var other = G.players[1]; float least = 99, most = 0;
            for (float t = 0; t < 6; t += Time.deltaTime) { G.player.Teleport(start + Vector3.forward * (2 + 2 * Mathf.Sin(t)), guest ? 270 : 90); least = Mathf.Min(least, other.at.z); most = Mathf.Max(most, other.at.z); yield return null; }
            Check(most - least > 2.5f, "der andere lief " + (most - least).ToString("0.0") + " m hin und her"); yield return Snap("73_gehend");
            if (guest) { yield return new WaitForSeconds(1); V.Do(new Op { what = Deed.Wave, who = V.me }); yield return new WaitForSeconds(2); } else { yield return new WaitForSeconds(1.8f); yield return Snap("74_winken"); }
            // each founds a hut and sets one part of it, which the other has to see
            var at = Vector3.zero; for (int i = 0; i < 4000 && at == Vector3.zero; i++) { var p = new Vector3(UnityEngine.Random.Range(guest ? 5 : -40, guest ? 45 : 0), 0, UnityEngine.Random.Range(5, 90)); if (V.Refuses(Plans.Find("hut").At(p, 0)) == null) at = p; }
            V.Found("hut", at, 0, V.me); yield return new WaitForSeconds(2); var mine = V.sites.Find(s => (s.plan.pos - at).magnitude < 0.1f); Check(mine != null, "eigene Hütte steht im Plan");
            if (mine != null) { V.Gather(mine.plan.slots[0].item, 2); yield return new WaitForSeconds(0.6f); V.Place(mine, 0, V.me); }
            G.player.Teleport(start, guest ? 270 : 90); for (float t = 0; t < 20 && (V.sites.Count < sites + 2 || V.Placed < placed + 2); t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(1); Check(V.sites.Count == sites + 2 && V.Placed == placed + 2, "Bauten " + sites + " auf " + V.sites.Count + ", Teile " + placed + " auf " + V.Placed);
            // the guest puts a load down, the host picks it up
            if (guest) { V.Gather(Item.Log, 2); yield return new WaitForSeconds(0.6f); V.LayDown(new Vector3(0, 0, 9.5f)); }
            for (float t = 0; t < 20 && V.heaps.Count == 0; t += Time.deltaTime) yield return null; Check(V.heaps.Count == 1, "Last des Gastes liegt am Boden"); if (V.heaps.Count == 1) { yield return Snap("75_last_am_boden", 1); if (!guest) V.Lift(V.heaps[0]); }
            for (float t = 0; t < 20 && V.heaps.Count > 0; t += Time.deltaTime) yield return null; Check(V.heaps.Count == 0, "der Gastgeber hat sie aufgehoben");
            if (guest) { var v = G.villagers[0]; var from = v.transform.position; float gone = 0; for (float t = 0; t < 15; t += Time.deltaTime) { gone = Mathf.Max(gone, (v.transform.position - from).magnitude); yield return null; } report.AppendLine("Bewohner 0 bewegte sich beim Gast " + gone.ToString("0.0") + " m, Tiere fern vom Ursprung: " + G.world.wild.Count(w => w.transform.position.magnitude > 5) + " von " + G.world.wild.Count); }
            // jobs are all away, so the number stays the same on both sides
            report.AppendLine("Vergleichszahl " + V.Sum + ", Teile " + V.Placed + ", Muscheln " + V.Shells + ", Bauten " + V.sites.Count + ", Spieler " + V.heroes.Count);
            yield return new WaitForSeconds(guest ? 1 : 25); if (!guest) Check(G.players.Count == 1, "Gast ist wieder gegangen");
        }

        /// <summary>Four started games at once, "-vier" with "-gastgeber" or "-gast": everybody founds a hut and sets a part, and all have to end up with the same village.</summary>
        IEnumerator Four(bool guest)
        {
            string[] names = { "Bero", "Freya", "Ida", "Tjark" }; int number = Mathf.Max(0, Array.IndexOf(names, args[Array.IndexOf(args, "-vier") + 1])); Options.I.name = names[number]; Options.I.look = new[] { 1, 2, 4, 5 }[number];
            if (!guest) { G.hud.Close(); for (int e = 0; e < 4; e++) foreach (var s in Sample.Build(V, e, 0)) Sample.Raise(V, s); Friends.Open(false); }
            else { for (int i = 0; i < 40 && !V.Guest; i++) { if (!Friends.Live) Friends.Visit("127.0.0.1"); yield return new WaitForSeconds(2); } G.hud.Close(); Check(V.Guest, "eingelassen: " + Friends.Note); if (!V.Guest) yield break; }
            G.SetTime(0.4f); G.player.Teleport(new Vector3(number % 2 * 3 - 1.5f, 0.1f, 8 + number / 2 * 3), number % 2 == 0 ? 90 : 270);
            for (float t = 0; t < 180 && G.players.Count < 4; t += Time.unscaledDeltaTime) yield return null;
            int sites = V.sites.Count, placed = V.Placed; Check(G.players.Count == 4, "zu viert im Dorf: " + G.players.Count); yield return new WaitForSeconds(8); yield return Snap("75_zu_viert");
            // everybody in a strip of their own, so that nobody takes the place of another
            var at = Vector3.zero; for (int i = 0; i < 4000 && at == Vector3.zero; i++) { var p = new Vector3(-40 + number * 22 + UnityEngine.Random.Range(0, 12f), 0, UnityEngine.Random.Range(5, 90f)); if (V.Refuses(Plans.Find("hut").At(p, 0)) == null) at = p; }
            V.Found("hut", at, 0, V.me); yield return new WaitForSeconds(2); var mine = V.sites.Find(s => (s.plan.pos - at).magnitude < 0.1f); Check(mine != null, "eigene Hütte steht im Plan");
            if (mine != null) { V.Gather(mine.plan.slots[0].item, 2); yield return new WaitForSeconds(0.6f); V.Place(mine, 0, V.me); }
            for (float t = 0; t < 40 && (V.sites.Count < sites + 4 || V.Placed < placed + 4); t += Time.unscaledDeltaTime) yield return null;
            yield return new WaitForSeconds(3); Check(V.sites.Count == sites + 4 && V.Placed == placed + 4, "Bauten " + sites + " auf " + V.sites.Count + ", Teile " + placed + " auf " + V.Placed);
            report.AppendLine("Vergleichszahl " + V.Sum + ", Teile " + V.Placed + ", Muscheln " + V.Shells + ", Bauten " + V.sites.Count + ", Spieler " + V.heroes.Count);
            yield return new WaitForSeconds(guest ? 10 : 40); if (!guest) Check(G.players.Count == 1, "Alle Gäste sind wieder gegangen");
        }

        /// <summary>Rain on village, lake and forest, whether people run for a roof, and the rainbow afterwards.</summary>
        IEnumerator Showers()
        {
            var rain = G.GetComponent<Rain>(); int idle = G.villagers.Count(v => v.person.job < 0); int Inside() => G.villagers.Count(v => v.person.job < 0 && V.sites.Exists(s => s.plan.villagers > 0 && s.plan.Covers(v.transform.position)));
            G.SetTime(0.42f); rain.Set(true); yield return new WaitForSeconds(1.5f);
            yield return Shot("80_regen_dorf", new Vector3(0, 0.2f, 34), 0, 2, 0.42f, 1);
            yield return Shot("81_regen_see", new Vector3(-6, 0.1f, -28), 185, 14, 0.42f, 1);
            yield return Shot("82_regen_wald", new Vector3(-24, 0.1f, 104), 330, 0, 0.42f, 1);
            yield return Shot("83_regen_boden", new Vector3(1, 0.1f, 9), 200, 35, 0.42f, 1);
            Time.timeScale = 4; yield return new WaitForSeconds(45); Time.timeScale = 1;
            Check(idle == 0 || Inside() > idle / 3, Inside() + " von " + idle + " ohne Aufgabe stehen bei Regen unter einem Dach");
            rain.Set(false); yield return new WaitForSeconds(1);
            G.SetTime(0.68f); yield return null; yield return null; var away = -(Vector3)Shader.GetGlobalVector("_SunAt");
            rain.Set(false); yield return Shot("84_regenbogen", new Vector3(0, 0.2f, 30), Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg, -8, 0.68f, 0.5f);
            rain.Clear(); G.SetTime(0.42f); yield return new WaitForSeconds(3);
            var one = G.villagers.Find(v => v.Idle); var two = G.villagers.Find(v => v != one && v.Idle);
            if (one != null && two != null)
            {
                var at = new Vector3(3, 0, 26); foreach (var v in G.villagers) if (v != one && v != two && (v.transform.position - at).magnitude < 14) v.transform.position += new Vector3(0, 0, 30);
                one.transform.position = at; two.transform.position = at + new Vector3(1.5f, 0, 0); one.Meet(two, Talk.Gossip[6], Talk.Gossip[7], V.me);
                G.player.Teleport(at + new Vector3(0.75f, 0.1f, -3.2f), 0, 4); yield return new WaitForSeconds(2); yield return Snap("85_plausch");
            }
        }

        /// <summary>Every kind of animal: calm while somebody stands still nearby, and away when somebody comes running.</summary>
        IEnumerator Animals()
        {
            G.SetTime(0.4f); G.player.enabled = false; Bare(true); float wide = G.player.cam.fieldOfView;
            foreach (var kind in V.B.beasts.Where(b => b.flee > 0))
            {
                G.player.Speed = Vector3.zero; yield return null; yield return null; for (float t = 0; t < 12 && G.world.wild.Exists(a => a.Kind == kind && a.Fleeing); t += Time.deltaTime) yield return null;   // the hunt before may have scared them
                var all = G.world.wild.FindAll(a => a.Kind == kind).OrderByDescending(a => G.villagers.Select(v => (v.transform.position - a.transform.position).magnitude).Append(40).Min()).ToList(); var w = all[0]; var at = w.transform.position; var side = Vector3.forward; bool found = false;
                foreach (var a in all)   // the first animal with room for a person beside it, away from the rest of its kind
                {
                    w = a; at = a.transform.position;
                    for (int i = 0; i < 24 && !found; i++) { side = Quaternion.Euler(0, i * 15, 0) * Vector3.forward; var q = at + side * kind.flee * 0.62f; found = Land.FromWater(q.x, q.z) > 0.3f && V.paths.Open(q) && !G.world.wild.Exists(o => o.Kind == kind && (o.transform.position - q).magnitude < kind.flee * 0.55f) && !G.world.trees.Exists(t => (t.transform.position - q).magnitude < 2.5f || (t.transform.position - (at + side * kind.flee * 0.3f)).magnitude < 1.2f); }
                    if (found) break;
                }
                if (!found) { Check(true, kind.id + ": NICHT GEPRÜFT, neben keinem ist Platz für den Spieler"); continue; }
                void Face(Vector3 p) { p.y = G.world.Floor(p) + 0.1f; var d = w.transform.position + Vector3.up * 0.3f - p - Vector3.up * 1.6f; G.player.Teleport(p, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); G.player.cam.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, 0, 0); G.player.cam.fieldOfView = 40; }
                G.player.Speed = Vector3.zero; var stand = at + side * kind.flee * 0.62f; Face(stand); string fright = ""; for (float t = 0; t < 3; t += Time.deltaTime) { if (fright == "" && w.Fleeing) fright = ", Flucht nach " + t.ToString("0.0") + " s, nächstes der Gruppe " + G.world.wild.FindAll(a => a.Kind == kind).Min(a => (a.transform.position - stand).magnitude).ToString("0.0") + " m vom Spieler, Bewohner " + G.villagers.Select(v => (v.transform.position - w.transform.position).magnitude).Append(99).Min().ToString("0.0") + " m"; Face(stand); yield return null; }
                Check(!w.Fleeing, kind.id + " bleibt bei ruhigem Spieler" + fright); var skin = w.GetComponentInChildren<MeshRenderer>(); Check(skin.isVisible && skin.bounds.size.magnitude > 0.1f, kind.id + " ist im Bild, " + skin.bounds.size.magnitude.ToString("0.0") + " m groß"); yield return Snap("60_" + kind.id + "_ruhig");
                G.player.Speed = side * -5; float run = 0; for (; run < 5 && !w.Fleeing; run += Time.deltaTime) { stand = Vector3.MoveTowards(stand, w.transform.position, 5 * Time.deltaTime); Face(stand); yield return null; }
                Check(w.Fleeing, kind.id + " flieht vor rennendem Spieler nach " + run.ToString("0.0") + " s"); var before = (w.transform.position - stand).magnitude;
                for (float t = 0; t < 0.7f; t += Time.deltaTime) { Face(stand); yield return null; }
                yield return Snap("61_" + kind.id + "_flucht", 0); yield return new WaitForSeconds(1.5f);
                Check((w.transform.position - stand).magnitude > before + 1, kind.id + " kommt weg: " + before.ToString("0.0") + " m, dann " + (w.transform.position - stand).magnitude.ToString("0.0") + " m");
            }
            G.player.Speed = Vector3.zero; G.player.cam.fieldOfView = wide;
            var deer = G.world.wild.FindLast(a => a.Kind.id == "deer"); V.Do(new Op { what = Deed.Stroke, who = V.me, a = G.world.wild.IndexOf(deer) });
            Check(deer.Prompt != null && !deer.Fleeing, "ein Reh lässt sich streicheln: " + deer.Prompt);
            V.Do(new Op { what = Deed.Stroke, who = V.me, a = G.world.wild.IndexOf(deer) }); var beside = deer.transform.position + new Vector3(1.6f, 0, 0); Bare(false);
            for (float t = 0; t < 1; t += Time.deltaTime) { var d = beside - deer.transform.position; d.y = 0; if (d.magnitude > 1.9f) beside = deer.transform.position + d.normalized * 1.6f; beside.y = G.world.Floor(beside); G.player.enabled = true; G.player.Teleport(beside, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg, 30); yield return null; }
            yield return Snap("63_streicheln", 0); Bare(false);
            var dog = G.world.wild.Find(a => a.Tame); var call = Film.Aside(dog.transform.position, 14); G.player.Teleport(call, 180, 14); yield return null; yield return null; V.Do(new Op { what = Deed.Wave, who = V.me });
            for (float t = 0; t < 7; t += Time.deltaTime) { var d = dog.transform.position - G.player.transform.position; G.player.Teleport(G.player.transform.position, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(1.4f, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); yield return null; }
            Check((dog.transform.position - G.player.transform.position).magnitude < 4, "der Hund kommt auf Winken"); var fur = dog.GetComponentInChildren<MeshRenderer>(); Check(fur != null && fur.isVisible && fur.bounds.size.magnitude > 0.1f, "der Hund ist im Bild"); Bare(true); yield return Snap("64_hund", 0); Bare(false);
            yield return Play(dog);
            var log = G.world.transform.Find("mosslogc").position;
            yield return Shot("62_moosstamm", log + new Vector3(3, 0.1f, 4), 217, 14, 0.4f);
            int wet = G.world.wild.Count(w => w.Kind.id != "duck" && Land.FromWater(w.transform.position.x, w.transform.position.z) < 0); Check(wet == 0, wet + " Landtiere stehen im Wasser");
        }

        /// <summary>The dog brings a stick back, and the children play tag with whoever joins in.</summary>
        IEnumerator Play(Wild dog)
        {
            G.player.enabled = true; var at = G.player.transform.position;
            void Watch(Vector3 on) { var d = on - at; G.player.Teleport(at, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(1.3f, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); }
            float open = 0, most = 0; for (int i = 0; i < 360; i += 30) { int far = 0; while (far < 14 && V.paths.Open(at + Quaternion.Euler(0, i, 0) * Vector3.forward * (far + 1))) far++; if (far > most) { most = far; open = i; } }
            G.player.Teleport(at, open); G.player.Throw(); yield return null; var stick = FindAnyObjectByType<Stick>(); Check(stick != null, "ein Stock fliegt"); if (stick == null) yield break;
            bool had = false; float took = 0; for (; took < 25 && !(had && !stick.Held); took += Time.deltaTime) { if (stick.Held && !had) { had = true; Watch(stick.transform.position); yield return Snap("65_stock", 0); } Watch(stick.transform.position); yield return null; }
            Check(had && !stick.Held && (stick.transform.position - at).magnitude < 5, "der Hund bringt den Stock zurück nach " + took.ToString("0") + " s, geworfen " + (stick.Place - at).magnitude.ToString("0") + " m"); yield return Snap("66_stock_zurueck", 0);
            var kids = G.kids.all; int due = Mathf.Min(V.B.kidsMost, V.Population / V.B.kidsPer); Check(kids.Count == due, kids.Count + " Kinder"); if (kids.Count == 0) yield break;
            int last = -1; V.Tagged += (who, a, b) => { if (who < 0 && a == V.me) last = b; };   // 0 to catch, 1 has caught somebody, 2 is out
            var kid = kids[0]; at = Film.Aside(kid.transform.position, 5); G.player.Teleport(at, 0); yield return null; yield return null; kid.Use(0); yield return null; Check(G.kids.Hero == V.me, "ich muss die Kinder fangen");
            float ran = 0; var old = kid.transform.position; for (float t = 0; t < 6; t += Time.deltaTime) { Watch(kid.transform.position); yield return null; ran += (kid.transform.position - old).magnitude; old = kid.transform.position; if (t > 2.5f && t - Time.deltaTime <= 2.5f) yield return Snap("67_kinder", 0); }
            Check(last != 2, "ich spiele noch mit"); Check(ran > 0.5f || last == 1, "das Kind läuft weg, " + ran.ToString("0.0") + " m");
            for (float t = 0; t < 4 && G.kids.Hero >= 0; t += Time.deltaTime) { at = kid.transform.position + Vector3.back * 0.9f; Watch(kid.transform.position); yield return null; }
            Check(last == 1, "gefangen, jetzt ist ein Kind dran"); at = Film.Aside(kids[Mathf.Max(0, G.kids.It)].transform.position, 5); Watch(kids[Mathf.Max(0, G.kids.It)].transform.position); yield return Snap("68_kinder_jagen", 1.5f);
            G.SetTime(0.95f); for (float t = 0; t < 25 && kids.Exists(k => !k.home); t += Time.deltaTime) yield return null; Check(!kids.Exists(k => !k.home), "nachts sind die Kinder zu Hause");
            // the evening: somebody plays, others dance, and more of them when a player waves
            at = new Vector3(0, 0, -6.2f); for (int job = 0; job < 4; job++) while (V.Assign(job, -1)) { } G.SetTime(0.75f); for (float t = 0; t < 60 && !G.villagers.Exists(v => v.Plays); t += Time.deltaTime) { G.SetTime(0.76f); Watch(Vector3.zero); yield return null; }
            var piper = G.villagers.Find(v => v.Plays); Check(piper != null, "abends spielt jemand Flöte"); V.Do(new Op { what = Deed.Wave, who = V.me });
            for (float t = 0; t < 14; t += Time.deltaTime) { G.SetTime(0.76f); Watch(Vector3.zero); yield return null; }
            Check(G.villagers.Exists(v => v.Dances), G.villagers.FindAll(v => v.Dances).Count + " tanzen am Feuer"); at = Film.Aside(Vector3.zero, 9); Watch(Vector3.zero); yield return Snap("69_tanz", 0.5f);
            if (piper != null && piper.Plays) { at = piper.transform.position + piper.transform.forward * 1.9f; at.y = 0; Watch(piper.transform.position - Vector3.up * 0.2f); G.SetTime(0.76f); yield return Snap("69b_floete", 0.3f); }
            G.SetTime(0.4f); G.player.enabled = false;
        }

        /// <summary>Villagers have to get on alone, and somebody too close to the player makes room.</summary>
        IEnumerator Work()
        {
            G.player.Teleport(new Vector3(0, 0.1f, 4), 0); yield return new WaitForSeconds(0.5f);
            var pushy = G.villagers[0]; pushy.transform.position = G.player.transform.position + Vector3.forward * 0.3f; yield return new WaitForSeconds(1.5f);
            Check(Vector3.Distance(pushy.transform.position, G.player.transform.position) > 0.9f, "Ausweichen");
            var laid = Sample.Build(V, 2, 0); for (int job = 0; job < 4; job++) V.Assign(job, 2);
            int before = V.Placed; Time.timeScale = 8; yield return new WaitForSeconds(240); Time.timeScale = 1;
            Check(V.Placed > before + 10, "Bewohner setzten in 240 s Spielzeit " + (V.Placed - before) + " Teile, " + G.villagers.Count(v => !V.paths.Open(v.transform.position)) + " stehen in Hindernissen");
            yield return Shot("06_bei_der_arbeit", new Vector3(-3, 0.1f, -8), 200, 4, 0.42f); yield return Shot("06_am_langhaus", new Vector3(0, 0.1f, 19), 300, -2, 0.42f);
            for (int job = 0; job < 4; job++) V.Assign(job, -V.jobs[job]);
            foreach (var s in laid) V.Raze(s);
        }

        /// <summary>Map, tools and free hands, a fence that closes, a footbridge over the river, animals that are solid, and villagers who see that a house is finished.</summary>
        IEnumerator Hands()
        {
            G.hud.ToggleMap(); yield return Snap("h0_karte_anfang"); G.hud.Close(); G.SetTime(0.4f); foreach (int e in new[] { 0, 1 }) Sample.Build(V, e); yield return new WaitForSeconds(4);
            V.Do(new Op { what = Deed.Wish, who = -1, a = G.villagers[0].person.n, b = (int)Wish.Walk, c = 2, x = 1 }); var open = V.sites.Count; V.Found("hut", new Vector3(20, 0, 34), 180); Check(V.sites.Count == open + 1, "Baustelle für die Karte");
            foreach (int size in new[] { 1, 0, 3 }) { Options.I.uiScale = size; G.hud.Scale(); yield return null; G.hud.ToggleMap(); yield return Snap("h1_karte_" + size); Check(G.hud.Open, "Karte offen"); G.hud.Close(); } Options.I.uiScale = 1; G.hud.Scale();
            V.upgrades[0] = 1;

            // every tool, at rest and in the middle of a blow, then the load in free hands
            void Empty() { for (int i = 0; i < V.carry.Length; i++) V.carry[i] = 0; }
            IEnumerator Before(string name, Vector3 thing, float high, Gear gear, float away = 1.7f)
            {
                var side = (G.player.transform.position - thing); side.y = 0; var stand = thing + (thing.z < -24 || thing.x < -40 ? Vector3.forward : side.normalized) * away; stand.y = 0.6f;   // some stand on what they dig
                var d = thing + Vector3.up * high - stand - Vector3.up * 1.65f;
                G.player.Teleport(stand, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); yield return new WaitForSeconds(1.2f);
                Check(G.player.Holds == gear && G.player.prompt != null && G.player.prompt.Contains("["), name + ": " + G.player.Holds + ", " + G.player.prompt); yield return Snap("h2_" + name); G.player.Swing(0.62f); yield return Snap("h2_" + name + "_schlag", 0);
            }
            foreach (var item in new[] { Item.Rods, Item.Reed, Item.Clay, Item.Stone, Item.Ore }.Where(x => V.Epoch >= Plans.From(x)))
            {
                Empty(); var g = G.world.gathers.Where(x => x.item == item && x.gameObject.activeSelf).OrderBy(x => x.transform.position.sqrMagnitude).FirstOrDefault(); Check(g != null, item + " gibt es in Epoche " + V.Epoch); if (g != null) yield return Before(item.ToString().ToLowerInvariant(), g.transform.position, item is Item.Rods or Item.Reed ? 0.8f : 0.2f, Names.ToolFor(item));
                if (g != null) yield return Before(item.ToString().ToLowerInvariant() + "_nah", g.transform.position, 0.2f, Names.ToolFor(item), 1.2f);
            }
            Empty(); var tree = G.world.trees.Where(t => t.Standing).OrderBy(t => t.transform.position.sqrMagnitude).First(); yield return Before("log", tree.transform.position, 1.2f, Gear.Axe);
            for (int n = 0; V.Room > 0 && n < 20; n++) V.carry[(int)Item.Log]++; yield return new WaitForSeconds(1); Check(G.player.Holds == Gear.None, "volle Last, freie Hände: " + G.player.Holds + ", " + G.player.prompt); yield return Snap("h3_last");
            // the load on the ground, picked up again, and the keys for it, also on another key
            void Asks(string name, string key) => Check(G.player.prompt != null && G.player.prompt.Contains("[" + key + "]"), name + " zeigt [" + key + "]: " + G.player.prompt);
            string use = Options.KeyName(Act.Use); int had = V.Carried; G.player.Teleport(new Vector3(0, 0.1f, 9), 0, 38); yield return new WaitForSeconds(0.5f); G.player.LayDown(); yield return Snap("h3b_wurf", 0.2f); yield return new WaitForSeconds(1.2f);
            Check(V.Carried == 0 && V.heaps.Count == 1 && V.heaps[0].Count == had, had + " Teile liegen am Boden"); Asks("Haufen", use); yield return Snap("h3b_haufen");
            foreach (var item in new[] { Item.Clay, Item.Stone, Item.Reed }) V.carry[(int)item] = 1; G.player.LayDown(); yield return new WaitForSeconds(1.2f); Check(V.heaps.Count == 1 && V.heaps[0].Count == had + 3, "zweiter Wurf kommt dazu"); yield return Snap("h3b_gemischt");
            FindAnyObjectByType<HeapView>().Use(0); yield return new WaitForSeconds(1); Check(V.Room == 0 && V.heaps.Count == 1 && V.heaps[0].Count == had + 3 - V.Carried, "aufgehoben, so viel hineinpasst: " + V.Carried); yield return Snap("h3b_aufgehoben");
            Empty(); FindAnyObjectByType<HeapView>().Use(0); yield return new WaitForSeconds(0.5f); Check(V.heaps.Count == 0 && FindAnyObjectByType<HeapView>() == null, "der Rest auch, der Haufen ist weg");
            Options.I.Bind(Act.Use, (int)UnityEngine.InputSystem.Key.E); Options.I.Bind(Act.Drop, (int)UnityEngine.InputSystem.Key.G); V.carry[(int)Item.Log] = 2; G.player.LayDown(); V.carry[(int)Item.Clay] = 1; yield return new WaitForSeconds(1.2f); Asks("eigene Belegung", "E"); yield return Snap("h3c_eigene_tasten"); Options.I.Bind(Act.Use, Options.Mouse0); Options.I.Bind(Act.Drop, (int)UnityEngine.InputSystem.Key.Q);
            Empty(); G.player.Sit(0); yield return new WaitForSeconds(1); Asks("Sitzen", Options.KeyName(Act.Jump)); yield return Snap("h3d_sitzen"); for (int n = 0; V.Room > 0 && n < 20; n++) V.carry[(int)Item.Log]++;
            var hut = V.sites.Last(); yield return Look("h4_baustelle", hut.plan.pos + new Vector3(0, 0, -6), hut.plan.pos + Vector3.up, 0.4f); yield return new WaitForSeconds(0.8f); yield return Snap("h4_schlegel"); G.player.Swing(0.62f); yield return Snap("h4_schlegel_schlag", 0); Empty(); yield return new WaitForSeconds(1.2f); yield return Snap("h5_freie_haende");
            G.player.Teleport(new Vector3(0, 0.1f, 9), 0, -5); yield return new WaitForSeconds(1); G.player.Wave(); yield return Snap("h5_winken", 0.6f);

            yield return Firm();

            // a yard of six sides, every piece where a player would aim
            Vector3 middle = new Vector3(-22, 0, 24), last = middle + Vector3.forward * 3.4f; int laid = 0; Plan shut = null; var kind = Plans.Find("fence"); G.SetTime(0.4f);
            for (; laid < 12; laid++)
            {
                float yaw = Mathf.Round((laid * 60 + 30) / 15f) * 15; var along = Quaternion.Euler(0, yaw, 0) * Vector3.right; var p = V.Snap(kind.At(last + along * 1.5f, yaw)); if (p.cut > 0) { shut = p; break; }
                Check(V.Found("fence", p.pos, p.yaw), "Zaun " + laid + ": " + V.Refuses(p)); Sample.Raise(V, V.sites.Last()); last = p.pos + along * 1.5f;
            }
            Check(shut != null, "Zaun schließt sich nach " + laid + " Teilen"); yield return Look("h6_luecke", middle + new Vector3(0, 0, -9), middle, 0.4f);
            if (shut != null) { V.Found("fence", shut.pos, shut.yaw, -1, shut.cut); Sample.Raise(V, V.sites.Last()); yield return new WaitForSeconds(1); yield return Look("h6_zu", middle + new Vector3(0, 0, -9), middle, 0.4f); yield return Shot("h6_zu_oben", middle + new Vector3(0, 11, -6), 0, 62, 0.4f); }

            // the footbridge over the river, first as the player sees it, then walked over
            const float at = 30; G.player.enabled = true; float x0 = Land.RiverX(at); G.player.enabled = true; G.player.Teleport(new Vector3(x0 - 9, 0.2f, at), 90, 14); G.builder.Begin(Plans.Find("footbridge")); yield return new WaitForSeconds(0.8f); yield return Snap("h7_steg_vorschau"); G.builder.Stop();
            var deck = V.Snap(Plans.Find("footbridge").At(new Vector3(x0, 0, at), 90)); Check(V.Refuses(deck) == null, "Steg über den Fluss, " + deck.cut + " cm: " + V.Refuses(deck)); V.Found("footbridge", deck.pos, deck.yaw, -1, deck.cut); Sample.Raise(V, V.sites.Last()); yield return new WaitForSeconds(1.5f);
            yield return Look("h7_steg_fertig", new Vector3(x0 - 11, 0, at - 9), deck.pos, 0.4f); var way = V.paths.Find(new Vector3(x0 - 12, 0, at), new Vector3(x0 + 12, 0, at)); Check(way.Count > 0 && V.Deck(x0, at) > 0, "Deck über dem Fluss: " + V.Deck(x0, at).ToString("0.00") + " m"); float dip = 9;
            for (int i = -2; i <= 2; i++) { G.player.Teleport(deck.pos + Quaternion.Euler(0, deck.yaw, 0) * Vector3.forward * (i * deck.half.y * 0.3f) + Vector3.up * 1.6f, 90, 5); yield return new WaitForSeconds(0.8f); dip = Mathf.Min(dip, G.player.transform.position.y); }
            Check(dip > 0, "auf dem Steg gestanden, tiefster Punkt " + dip.ToString("0.00") + " m"); yield return Snap("h7_auf_dem_steg");

            // nobody walks into a goat
            G.player.enabled = true; float least = 9; var goat = G.world.herd[0].transform; var into = goat.position + goat.right * 0.1f; G.player.Teleport(into, goat.eulerAngles.y - 90, 25); yield return new WaitForSeconds(0.3f);
            for (float t = 0; t < 4; t += Time.deltaTime) { var d = goat.position - G.player.transform.position; d.y = 0; least = Mathf.Min(least, d.magnitude); yield return null; }
            Check(least > 0.45f, "Abstand zur Ziege mindestens " + least.ToString("0.00") + " m"); yield return Snap("h8_ziege");

            // a house is finished while they carry logs to it
            for (int job = 0; job < 4; job++) V.Assign(job, -V.jobs[job]); V.Assign(0, V.Population); var busy = V.sites.Find(s => s.plan.id == "hut" && !s.Complete); Time.timeScale = 6;
            for (float t = 0; t < 200 && G.villagers.Count(v => v.Bears && v.Brings) == 0; t += Time.deltaTime) yield return null;
            Time.timeScale = 1; int carried = G.villagers.Count(v => v.Bears && v.Brings); Check(carried > 0, carried + " Bewohner tragen Holz zur Hütte"); foreach (var s in V.sites.ToArray()) Sample.Raise(V, s); yield return new WaitForSeconds(1);
            int late = G.villagers.Count(v => v.Bears && v.Brings); Check(late == 0, "eine Sekunde nach dem letzten Teil tragen noch " + late + " etwas hin"); if (busy != null) yield return Look("h9_fertig", busy.plan.pos + new Vector3(0, 0, -10), busy.plan.pos, 0.4f);
            yield return Ways();
            yield return Farming();
            G.hud.ToggleMap(); yield return Snap("h9_karte"); G.hud.Close(); for (int e = 3; e < Plans.EpochNames.Length; e++) Sample.Build(V, e); yield return new WaitForSeconds(5); yield return Lofts(); G.hud.ToggleMap(); yield return Snap("h9_karte_gross"); G.hud.Close(); G.hud.Show(Page.Help); yield return Snap("h9_hilfe"); G.hud.Close();
        }

        /// <summary>What nobody may walk through, the marks of taking down, and somebody with a task but no work.</summary>
        IEnumerator Firm()
        {
            float near = 0, high = 0; var body = G.player.GetComponent<CharacterController>();
            IEnumerator Push(Vector3 at, Vector3 side)
            {
                G.player.Teleport(at + side * 4 + Vector3.up * 0.2f, Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg, 15); yield return new WaitForSeconds(0.5f); near = 9; high = 0; float low = G.player.transform.position.y;
                for (float t = 0; t < 1.6f; t += Time.deltaTime) { body.Move(-side * 4 * Time.deltaTime); var d = G.player.transform.position - at; high = Mathf.Max(high, d.y + at.y - low); d.y = 0; near = Mathf.Min(near, d.magnitude); yield return null; }
            }
            string[] names = { "bock", "lehmtrog", "gestell" }; float[] least = { 0.4f, 0, 0.7f };
            for (int i = 0; i < 3; i++) { yield return Push(Land.Stations[i], i == 1 ? Vector3.forward : Vector3.back); Check(least[i] == 0 ? high > 0.1f || near > 0.7f : near > least[i], names[i] + ": bis " + near.ToString("0.00") + " m heran, " + high.ToString("0.00") + " m hoch"); yield return Snap("i1_" + names[i]); }
            yield return Push(Land.ClayPit, Vector3.back); Check(high > 0.15f, "Lehmgrube: " + high.ToString("0.00") + " m hoch gestiegen"); yield return Snap("i1_lehmgrube");
            yield return Push(V.sites.Find(s => s.plan.id == "oven").plan.pos, Vector3.back); Check(near > 0.9f, "Ofen: bis " + near.ToString("0.00") + " m heran");
            var home = V.sites.Find(s => s.plan.id == "house4").plan; var inward = (home.Door(0) - home.Door()).normalized; G.player.Teleport(home.Door(1.5f) + Vector3.up * 0.2f, Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg); yield return new WaitForSeconds(0.5f);
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { body.Move(inward * 4 * Time.deltaTime); yield return null; }
            Check((G.player.transform.position - home.Door(-3)).magnitude < 1.8f, "durch die Haustür hinein, " + (G.player.transform.position - home.Door(-3)).magnitude.ToString("0.00") + " m vom Ziel"); yield return Snap("i2_im_haus");

            V.Found("bench", new Vector3(26, 0, 30), 0); var bench = V.sites.Last(); Sample.Raise(V, bench); int posts() => FindObjectsByType<MeshFilter>().Count(f => f.name == "post" && f.transform.parent == null);
            G.player.enabled = false; G.player.Teleport(new Vector3(26, 0.2f, 27), 0); G.player.cam.transform.localRotation = Quaternion.Euler(25, 0, 0); yield return new WaitForSeconds(0.5f); G.builder.TakeDown(G.player.cam.transform, false, ""); yield return null; int marked = posts(); yield return Snap("i3_markiert");
            G.builder.TakeDown(G.player.cam.transform, true, ""); yield return new WaitForSeconds(1); Check(marked > 0 && posts() == 0 && !V.sites.Contains(bench), "Abriss: vorher " + marked + " rote Pfosten, danach " + posts()); yield return Snap("i3_abgerissen"); G.player.enabled = true;
            G.player.Teleport(new Vector3(0, 0.1f, 9), 30, 12); G.builder.Begin(Plans.Find("hut")); yield return new WaitForSeconds(0.6f); yield return Snap("i4_drehen"); G.builder.Stop();

            // rods have no workplace, so nobody needs them while no walls are going up
            foreach (var s in V.sites.ToArray()) if (s.Needs(Item.Rods) > 0) Sample.Raise(V, s);
            var idle = G.villagers[1]; V.Assign(idle.person, System.Array.IndexOf(Village.JobRaw, Item.Rods)); idle.transform.position = home.pos + Quaternion.Euler(0, home.yaw, 0) * Vector3.right * (home.half.x + 0.2f); var from = idle.transform.position;
            Time.timeScale = 4; for (float t = 0; t < 60 && !((idle.transform.position - from).magnitude > 1.5f && V.paths.Open(idle.transform.position)); t += Time.deltaTime) yield return null; Time.timeScale = 1;
            Check((idle.transform.position - from).magnitude > 1.5f && V.paths.Open(idle.transform.position), "ohne Arbeit steht niemand unter der Traufe, " + (idle.transform.position - from).magnitude.ToString("0.0") + " m weg"); V.Assign(idle.person, -1);
        }

        /// <summary>Wheat green and ripe, reaped by the player and by a farmer, baked and eaten.</summary>
        IEnumerator Farming()
        {
            Sample.Build(V, 2); yield return new WaitForSeconds(4); var field = V.sites.Find(s => s.plan.id == "field"); var oven = V.sites.Find(s => s.plan.id == "oven"); int grain = (int)Item.Grain;
            for (int i = 0; i < V.carry.Length; i++) V.carry[i] = 0;
            var stand = field.plan.pos + Vector3.back * 4.5f; field.grown = 0.35f; yield return Look("j1_acker_jung", stand, field.plan.pos, 0.42f); field.grown = 1; yield return Look("j1_acker_reif", stand, field.plan.pos, 0.42f);
            var near = field.plan.pos + Vector3.back * 0.6f; G.player.Teleport(near + Vector3.up * 0.2f, 0, 35); yield return new WaitForSeconds(1);
            Check(G.player.prompt != null && G.player.prompt.Contains("[") && G.player.Holds == Gear.Sickle, "reifer Weizen: " + G.player.Holds + ", " + G.player.prompt); yield return Snap("j2_ernten");
            var crop = FindObjectsByType<Crop>().OrderBy(c => (c.transform.position - field.plan.pos).sqrMagnitude).First(); for (float t = 0; t < 20 && V.carry[grain] < 2; t += Time.deltaTime) { crop.Use(Time.deltaTime); yield return null; }
            Check(V.carry[grain] == 2 && V.Ripe(field) == V.B.fieldGrain - 2, "2 Getreide geerntet, " + V.Ripe(field) + " stehen noch"); yield return new WaitForSeconds(0.6f); yield return Snap("j2_getreide");
            yield return Eye("j3_ofen", oven.plan.pos + Vector3.back * 2.6f, oven.plan.pos + Vector3.up * 0.7f); var bakery = FindAnyObjectByType<Bakery>(); Check(G.player.prompt != null && G.player.prompt.Contains("["), "Ofen: " + G.player.prompt);
            for (float t = 0; t < 3 && V.carry[grain] > 0; t += Time.deltaTime) { bakery.Use(Time.deltaTime); yield return null; } Check(oven.grain == 2, "Getreide im Ofen: " + oven.grain); yield return Snap("j3_ofen_backt");

            foreach (var p in V.folk) p.full = 0; for (int job = 0; job < V.jobs.Length; job++) V.Assign(job, -V.jobs[job]); V.Assign(System.Array.IndexOf(Village.JobRaw, Item.Grain), 1); var farmer = G.villagers.Find(x => x.person.job >= 0); bool cut = false;
            G.player.enabled = false; Time.timeScale = 4;
            for (float t = 0; t < 240 && V.folk.Count(p => p.full > 0) < 3; t += Time.deltaTime)
            {
                if (!cut && (farmer.transform.position - field.plan.pos).magnitude < 2.5f && V.Ripe(field) < V.B.fieldGrain - 2) { cut = true; Time.timeScale = 1; G.player.Teleport(farmer.transform.position + new Vector3(1.5f, 0.2f, -3), -25, 8); yield return Snap("j4_bauer", 0.1f); Time.timeScale = 4; }
                yield return null;
            }
            Time.timeScale = 1; G.player.enabled = true; Check(V.folk.Count(p => p.full > 0) >= 3, "ein Bauer macht " + V.folk.Count(p => p.full > 0) + " Bewohner satt, Brot " + V.Bread + ", Getreide im Ofen " + oven.grain); if (V.Bread == 0) V.Stoke(oven, 8); foreach (var p in V.folk) p.full = 999;
            Time.timeScale = 4; yield return new WaitForSeconds(V.B.bakeSeconds * 2.2f); Time.timeScale = 1; Check(V.Bread > 0, "Brot im Vorrat: " + V.Bread); yield return Snap("j5_anzeige"); G.hud.ToggleVillage(); yield return Snap("j5_aufgaben"); G.hud.Close();
        }

        /// <summary>A stone path with a bend and a plank path across it, then the pace on them.</summary>
        IEnumerator Ways()
        {
            Vector3 at = new Vector3(-24, 0, 44); for (int k = 0; k < 400 && !Enumerable.Range(0, 9).All(i => V.Refuses(Plans.Find("path").At(at + Vector3.right * (i * 2.6f), 0)) == null); k++) at = new Vector3(-40 + k % 20 * 2, 0, 34 + k / 20 * 2);
            Plan last = null; var start = at; float yaw = 0;
            for (int i = 0; i < 9; i++)
            {
                if (i > 4) yaw -= 12; var ahead = Quaternion.Euler(0, yaw, 0) * Vector3.right; var p = V.Snap(Plans.Find("path").At(last == null ? at : last.pos + Quaternion.Euler(0, last.yaw, 0) * Vector3.right * 1.5f + ahead * 1.5f, yaw));
                string no = V.Refuses(p); if (!V.Found("path", p.pos, p.yaw)) { Check(false, "Weg " + i + ": " + no); break; } if (i < 8) Sample.Raise(V, V.sites.Last()); last = p;
            }
            for (int i = -1; i <= 1; i++) if (V.Found("planks", start + new Vector3(6, 0, i * 3), 90)) Sample.Raise(V, V.sites.Last()); yield return new WaitForSeconds(1);
            yield return Look("w1_weg", start + new Vector3(-3.5f, 0, -2.5f), start + new Vector3(7, 0, 0.5f), 0.42f); yield return Shot("w1_weg_oben", start + new Vector3(8, 9, -9), 0, 45, 0.42f); yield return Look("w1_weg_nah", start + new Vector3(3, 0, -1.8f), start + new Vector3(5.5f, 0, 0), 0.42f);
            float most = 0; G.player.Teleport(start + Vector3.up * 0.3f, 90); yield return new WaitForSeconds(0.6f); var body = G.player.GetComponent<CharacterController>();
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { body.Move(Vector3.right * (V.WalkSpeed * V.RoadPace(G.player.transform.position) * Time.deltaTime)); most = Mathf.Max(most, G.player.transform.position.y); yield return null; }
            float gone = G.player.transform.position.x - start.x; Check(gone > V.WalkSpeed * 1.5f * 1.2f && most < 0.6f, "auf dem Weg in 1,5 s " + gone.ToString("0.0") + " m, auf der Wiese " + (V.WalkSpeed * 1.5f).ToString("0.0") + " m"); G.hud.ToggleMap(); yield return Snap("w2_karte"); G.hud.Close();
        }

        /// <summary>Both loft rooms of every kind of house: asked for by the player, planned, half built and finished, by day and at night.</summary>
        IEnumerator Lofts()
        {
            for (int i = 0; i < V.carry.Length; i++) V.carry[i] = 0;
            foreach (string kind in new[] { "hut", "house4", "timber" })
            {
                var home = V.sites.FindLast(s => s.plan.id == kind && s.Complete); int people = V.Population, shells = V.Shells; var turn = Quaternion.Euler(0, home.plan.yaw, 0); float side = kind == "timber" ? -1 : 1, len = home.plan.half.y;
                Vector3 Side(float s, float far, float z) => home.plan.pos + turn * new Vector3(s * (home.plan.half.x + far), 0, z);
                G.SetTime(0.42f); yield return Eye("k0_" + kind + "_vorher", Side(side, 1.2f, 0), Side(side, -0.6f, 0) + Vector3.up); Check(G.player.prompt != null && G.player.prompt.Contains(V.B.loftShells[0].ToString()), kind + ", Dachkammer angeboten: " + G.player.prompt);
                var loft = home; for (float t = 0; t < 3 && loft == home; t += Time.deltaTime) { FindObjectsByType<Loft>().First(l => l.GetComponent<SiteView>().site == home).Use(Time.deltaTime); if (V.sites.Last().plan.on == kind) loft = V.sites.Last(); yield return null; }
                Check(loft != home && V.Shells == shells - V.B.loftShells[0], kind + ", bezahlt: " + (shells - V.Shells)); if (loft == home) continue;
                float z = kind == "house4" ? len - 2.1f : side < 0 ? 1.6f : 0;
                yield return Look("k1_" + kind + "_geplant", Side(side, 5, z + 2), home.plan.pos + turn * new Vector3(0, 0, z) + Vector3.up * 2.4f, 0.42f); Sample.Raise(V, loft); V.Extend(home); Sample.Raise(V, V.sites.Last()); yield return new WaitForSeconds(1);
                Check(V.Population == people + 2, kind + ", " + (V.Population - people) + " neue Bewohner"); yield return Look("k2_" + kind + "_fertig", Side(side, 5, z + 2), home.plan.pos + turn * new Vector3(0, 0, z) + Vector3.up * 2.4f, 0.42f);
                yield return Look("k3_" + kind + "_andere_seite", Side(kind == "timber" ? -1 : -side, 6, -z - 2), home.plan.pos + turn * new Vector3(0, 0, -z) + Vector3.up * 2.4f, 0.42f); yield return Look("k4_" + kind + "_nacht", Side(side, 6, z + 3), home.plan.pos + Vector3.up * 2, 0.9f);
                if (kind == "house4") { yield return Look("k5_innen", home.plan.pos + turn * new Vector3(0.6f, 0, -1), home.plan.pos + turn * new Vector3(-0.4f, 1.9f, len), 0.42f); yield return Look("k5_innen_tuer", home.plan.pos + turn * new Vector3(0.6f, 0, 1), home.plan.pos + turn * new Vector3(-0.4f, 1.9f, -len), 0.42f); }
            }
        }

        /// <summary>Every kind of wish once: seen from afar, in words close by, and granted.</summary>
        IEnumerator Wishes()
        {
            var all = new[] { (Wish.Bring, (int)Item.Clay), (Wish.Build, Plans.Catalog.FindIndex(p => p.id == "bench")), (Wish.Work, 0), (Wish.Walk, 1), (Wish.Fire, 0) }; int n = 0;
            G.SetTime(0.4f); G.player.Teleport(new Vector3(0, 0.1f, 40), 0); yield return new WaitForSeconds(1);
            foreach (var (wish, thing) in all)
            {
                var v = G.villagers[n]; var p = v.person; if (p.wish != Wish.None) V.Do(new Op { what = Deed.Fade, who = -1, a = p.n });
                v.transform.position = new Vector3((n - 2) * 1.7f, 0, 45.5f + n % 2); V.Do(new Op { what = Deed.Wish, who = -1, a = p.n, b = (int)wish, c = thing, x = 2 }); n++;
            }
            yield return new WaitForSeconds(3.5f); yield return Snap("07_wuensche");
            var clay = G.villagers[0]; V.carry[(int)Item.Clay] = 2; int shells = V.Shells; clay.Use(0); yield return new WaitForSeconds(0.6f); yield return Snap("08_wunsch_erfuellt");
            Check(clay.person.wish == Wish.None && V.Shells > shells && clay.person.Bond(V.me) == 1, "Wunsch erfüllt: " + clay.person.Name + " ist zufrieden");
            var guide = G.villagers[3]; guide.Use(0); var river = Folk.Places[1].at; G.player.enabled = false; float walked = 0; var path = V.paths.Find(G.player.transform.position, river);
            for (Time.timeScale = 4; walked < 90 && guide.person.wish == Wish.Walk; walked += Time.deltaTime) { var to = path[0] - G.player.transform.position; to.y = 0; if (to.magnitude < 0.4f && path.Count > 1) path.RemoveAt(0); else if ((guide.transform.position - G.player.transform.position).magnitude < 12 && to.magnitude > (path.Count > 1 ? 0.3f : 3)) G.player.Teleport(G.player.transform.position + to.normalized * 2.4f * Time.deltaTime, Quaternion.LookRotation(to).eulerAngles.y); yield return null; }
            Time.timeScale = 1; G.player.enabled = true; Check(guide.person.wish == Wish.None, "Mit zum Fluss gegangen in " + walked.ToString("0") + " s, Begleiter " + (guide.transform.position - G.player.transform.position).magnitude.ToString("0") + " m weg, folgt " + (guide.follow >= 0) + ", Fluss " + (river - G.player.transform.position).magnitude.ToString("0") + " m"); yield return Snap("09_am_fluss_mit_begleitung");
            G.hud.ToggleVillage(); yield return Snap("09_dorffenster"); G.hud.Close();
        }

        /// <summary>"-epochen": every building since the lake village by day and at night, the way up and down, ore and metal, and the landing stage.</summary>
        IEnumerator Epochs()
        {
            for (int e = 0; e < Plans.EpochNames.Length; e++)
            {
                var laid = Sample.Build(V, e); Check(laid.Count == Sample.Planned(e), "Epoche " + e + ": " + laid.Count + " von " + Sample.Planned(e) + " Bauten haben Platz"); if (e < 5) continue;
                Vector3 mid = Vector3.zero; foreach (var s in laid) mid += s.plan.pos / laid.Count;
                yield return new WaitForSeconds(1.5f); yield return Shot("n0_epoche_" + e, mid + new Vector3(0, 26, -40), 0, 30, 0.42f, 1);
            }
            Check(V.Won, "alle Ziele erreicht: " + V.Placed + " Teile, " + V.Population + " Bewohner, " + V.sites.Count + " Bauten");
            var kinds = Plans.Catalog.Where(p => p.on == null && Array.IndexOf(new[] { 5, 6, 7, 8, 9, 12 }, p.epoch) >= 0).ToList();
            foreach (var kind in kinds)
            {
                bool high = kind.id is "stonechurch" or "townhall" or "motte" or "watchtower" or "postmill" or "printing"; Vector3 from = default, to = default; float best = float.MaxValue;
                // the side nearest to the front of any of its kind from which nothing hides it
                foreach (var s in V.sites.Where(x => x.plan.id == kind.id)) for (int n = 0; n < 24; n++) for (float back = 0; back < 9; back += 4)
                {
                    float way = (n + 1) / 2 * 15 * (n % 2 == 0 ? 1 : -1), far = Mathf.Max(s.plan.half.x, s.plan.half.y) + (high ? 13 : 8) - back, cost = Mathf.Abs(way) + back * 10; if (cost >= best) continue;
                    var foot = s.plan.pos + Quaternion.Euler(0, s.plan.yaw + (kind.id == "jetty" ? 208 : 28) + way, 0) * Vector3.forward * far; var eye = foot + Vector3.up * 1.75f; if (Land.FromWater(foot.x, foot.z) < 0.5f || V.sites.Exists(x => x.plan.Covers(foot)) || G.world.trees.Exists(t => t.Standing && (t.transform.position - foot).magnitude < 3)) continue;
                    var across = Vector3.Cross(Vector3.up, (foot - s.plan.pos).normalized); bool free = true;
                    foreach (float side in new[] { -0.9f, -0.4f, 0, 0.4f, 0.9f }) foreach (float up in new[] { 0.9f, high ? 6 : 2.6f })
                    {
                        var goal = s.plan.pos + across * (side * s.plan.half.x) + Vector3.up * up + (foot - s.plan.pos).normalized * (s.plan.half.y * 0.6f); var ray = goal - eye;
                        free &= !Physics.RaycastAll(eye, ray, ray.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(h => h.collider.GetComponentInParent<SiteView>()?.site != s && h.collider.GetComponentInParent<Villager>() == null && h.point.y > 0.3f);
                    }
                    if (free) { best = cost; from = foot; to = s.plan.pos + Vector3.up * (high ? 4.5f : 1.8f); }
                }
                Check(best < float.MaxValue, kind.id + " ist frei zu sehen"); if (best == float.MaxValue) continue;
                yield return Look("n1_" + kind.id, from, to, 0.42f); yield return Look("n2_" + kind.id + "_nacht", from, to, 0.93f);
            }
            G.SetTime(0.42f); G.player.enabled = true;
            foreach (var (id, height) in new[] { ("tower", 6.4f), ("watchtower", 5.75f), ("motte", 7.75f), ("pile", 1.4f) })
            {
                var s = V.sites.First(x => x.plan.id == id); var climb = FindObjectsByType<Climb>().First(c => c.GetComponent<SiteView>().site == s);
                yield return Eye("n3_" + id + "_unten", s.plan.Door(1), s.plan.pos + Vector3.up * 1.5f); Check(G.player.prompt != null && G.player.prompt.Contains(Lang.T("Climb up")), id + " bietet den Aufstieg an: " + G.player.prompt);
                climb.Use(0); yield return new WaitForSeconds(1); float up = G.player.transform.position.y; Check(Mathf.Abs(up - height) < 0.7f, id + ", oben auf " + up.ToString("0.00") + " m statt " + height); yield return Snap("n3_" + id + "_oben");
                climb.Use(0); yield return new WaitForSeconds(1); Check(G.player.transform.position.y < 0.6f, id + ", wieder unten auf " + G.player.transform.position.y.ToString("0.00") + " m");
            }
            var ore = G.world.gathers.Where(g => g.item == Item.Ore && g.gameObject.activeSelf).ToList(); Check(ore.Count >= 4, ore.Count + " Erzstellen"); for (int i = 0; i < V.carry.Length; i++) V.carry[i] = 0;
            yield return Eye("n4_erz", ore[1].transform.position + Vector3.forward * 1.7f, ore[1].transform.position + Vector3.up * 0.2f); Check(G.player.Holds == Gear.Pick, "Erz: " + G.player.Holds + ", " + G.player.prompt);
            var smelter = V.stations[4]; for (int i = 0; i < 5; i++) { V.Gather(Item.Ore, 1); smelter.Put(0); if (i == 1) smelter.Tick(V.B.processSeconds * 1.1f); } var at = World.StationPos[4];
            yield return Eye("n4_ofen", at + new Vector3(0.6f, 0, 3), at + Vector3.up * 0.8f); Check(smelter.data.ready > 0, smelter.data.ready + " Metall fertig, " + G.player.prompt);
            var deck = V.sites.First(s => s.plan.id == "jetty").plan; Vector3 On(float z) => deck.pos + Quaternion.Euler(0, deck.yaw, 0) * new Vector3(0, 0, z); G.player.Teleport(On(-6.2f) + Vector3.up * 0.2f, deck.yaw, 8); G.player.enabled = false; var body = G.player.GetComponent<CharacterController>();
            for (float t = 0; t < 6 && (G.player.transform.position - On(4.2f)).magnitude > 1; t += Time.deltaTime) { body.Move((On(4.2f) - G.player.transform.position).normalized * (3 * Time.deltaTime) + Vector3.down * (2 * Time.deltaTime)); yield return null; }
            Check(G.player.transform.position.y > 0.4f && (G.player.transform.position - On(4.2f)).magnitude < 1.5f, "über den Steg gelaufen: " + G.player.transform.position); yield return Snap("n5_steg"); G.player.enabled = true;
            var sails = GameObject.Find("Windmühlenflügel").transform; float turn = sails.localEulerAngles.z; yield return new WaitForSeconds(1); Check(Mathf.Abs(Mathf.DeltaAngle(turn, sails.localEulerAngles.z)) > 5, "die Flügel drehen sich");
            G.hud.ToggleBuild(); for (int i = 0; i < 4; i++) { G.hud.Group = i; yield return Snap("n6_baufenster_" + i); } G.hud.Close(); G.hud.ToggleMap(); yield return Snap("n6_karte"); G.hud.Close(); G.hud.ToggleVillage(); yield return Snap("n6_dorffenster"); G.hud.Close();
            yield return Shot("n7_alles", new Vector3(14, 75, -75), 0, 32, 0.4f, 1); yield return Shot("n7_alles_nacht", new Vector3(14, 75, -75), 0, 32, 0.93f, 1);
        }

        /// <summary>Animals and other details that have their own pictures.</summary>
        IEnumerator Extras()
        {
            yield return People();
            var show = Species(); yield return Shot("61_baumarten", new Vector3(0, 102, -13), 0, -6, 0.38f); Destroy(show);
            foreach (string id in new[] { "timber", "market", "mill", "tower", "hall", "workshop", "granary", "pen", "house9" })
            {
                var s = V.sites.First(x => x.plan.id == id); var front = Quaternion.Euler(0, s.plan.yaw, 0) * new Vector3(0.45f, 0, 1).normalized; float far = s.plan.half.y + 7, up = id is "timber" or "tower" or "market" ? 3 : 1.6f;
                yield return Look("62_" + id, s.plan.pos + front * far, s.plan.pos + Vector3.up * up, 0.42f);
            }
            var oak = G.world.trees.Where(t => t.Standing).OrderBy(t => Vector3.Distance(t.transform.position, new Vector3(-40, 0, 40))).First(); var at = oak.transform.position;
            yield return Against("63_gegenlicht", at, 6, 0.715f);
            yield return Shot("64_faellt", at + new Vector3(7, 0.1f, 0), 270, -8, 0.4f); G.world.Fell(oak, -1, Vector3.forward); yield return new WaitForSeconds(0.8f); yield return Snap("64_faellt_jetzt");
        }

        /// <summary>All menus with a small, a half built and a finished village, in all sizes, then the made-up mouse.</summary>
        IEnumerator Menus()
        {
            for (int i = 0; i < 3; i++) { G.hud.Show(Page.Settings, i); yield return Snap("2" + i + "_einstellungen"); }
            G.hud.Show(Page.Help); yield return Snap("23_hilfe"); G.hud.Show(Page.Credits); yield return Snap("26_mitwirkende"); G.hud.Show(Page.Saves); yield return Snap("25_spielstaende"); G.hud.Close();
            G.hud.Show(Page.Pause); yield return Snap("24_pause"); G.hud.Close();
            yield return Shot("m0_anfang", new Vector3(0, 0.1f, 3.2f), 180, 5, 0.4f);
            G.hud.ToggleVillage(); yield return Snap("m1_dorffenster_leer"); G.hud.Close(); G.hud.ToggleBuild(); yield return Snap("m1_baufenster"); G.hud.Close();
            Sample.Build(V, 0); Sample.Build(V, 1); V.Buy(0); V.Buy(1); V.Buy(1); V.Assign(0, 2); V.Assign(2, 1); Sample.Build(V, 2, 0.4f);
            V.Do(new Op { what = Deed.Wish, who = -1, a = 0, b = (int)Wish.Bring, c = 5, x = 3 }); V.Do(new Op { what = Deed.Wish, who = -1, a = 1, b = (int)Wish.Walk, c = 2, x = 1 });
            V.carry[(int)Item.Log] = 2; V.carry[(int)Item.Reed] = 3;
            yield return Shot("m2_anzeige", new Vector3(3, 0.1f, -5), 330, 0, 0.4f);
            G.hud.Toast(Lang.T("Load dropped")); G.player.prompt = Options.Hint(Act.Use, Lang.T("Fell the tree (hold)")); G.player.enabled = false; yield return Snap("m3_meldungen"); G.player.enabled = true;
            G.hud.ToggleVillage(); yield return Snap("m4_dorffenster"); G.hud.Close(); G.hud.Show(Page.Pause); yield return Snap("m5_pause"); G.hud.Close();
            foreach (var s in V.sites.ToArray()) Sample.Raise(V, s);
            for (int e = 3; e < Plans.EpochNames.Length; e++) Sample.Build(V, e);
            G.hud.ToggleVillage(); yield return Snap("m6_dorffenster_fertig"); G.hud.Close();
            for (int g = 0; g < 5; g++) { G.hud.ToggleBuild(); G.hud.Group = g; yield return Snap("m6_baufenster_" + g); G.hud.Close(); }
            foreach (int size in new[] { 0, 3 })
            {
                Options.I.uiScale = size;
                G.hud.Show(Page.Settings, 2); G.hud.Scale(); yield return Snap("m7_steuerung_" + size); G.hud.Show(Page.Settings, 0); yield return Snap("m7_grafik_" + size); G.hud.Show(Page.Saves); yield return Snap("m7_spielstaende_" + size); G.hud.Close();
                G.hud.ToggleVillage(); yield return Snap("m7_dorffenster_" + size); G.hud.Close(); G.hud.ToggleBuild(); yield return Snap("m7_baufenster_" + size); G.hud.Close(); G.hud.Show(Page.Pause); yield return Snap("m7_pause_" + size); G.hud.Close();
            }
            Options.I.uiScale = 1; G.hud.Scale();
            yield return Clicks();
            G.hud.Show(Page.Title); yield return new WaitForSeconds(1); yield return Snap("m8_titel_dorf");
            Options.I.uiScale = 3; G.hud.Scale(); G.hud.Show(Page.Title); yield return new WaitForSeconds(1); yield return Snap("m8_titel_3"); Options.I.uiScale = 1;
        }

        static void Bare(bool on) { Game.I.hud.ShowPlay(!on); Game.I.player.ShowHands(!on); }

        /// <summary>Moving pictures: a folder of pictures 0.125 s of the game apart. Something may happen in the fourth.</summary>
        IEnumerator Series(string name, Vector3 pos, float yaw, float pitch, int count, Action start)
        {
            var p = Game.I.player; p.enabled = false; p.Teleport(pos, yaw); p.cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0); Bare(true);
            Directory.CreateDirectory(Path.Combine(dir, name));
            yield return new WaitForSeconds(0.5f);
            Time.captureDeltaTime = 0.125f;
            for (int i = 0; i < count; i++) { if (i == 3) start?.Invoke(); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(dir, name, i.ToString("00") + ".png")); }
            Time.captureDeltaTime = 0; yield return null; yield return null;
            Bare(false); p.enabled = true;
        }

        IEnumerator Speed(string where)
        {
            float sum = 0; double main = 0, render = 0, gpu = 0; int n = 0; var last = new FrameTiming[1];
            for (int i = 0; i < 600; i++)
            {
                yield return null; sum += Time.unscaledDeltaTime; FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, last) > 0) { n++; main += last[0].cpuMainThreadFrameTime; render += last[0].cpuRenderThreadFrameTime; gpu += last[0].gpuFrameTime; }
            }
            report.AppendLine("Bilder pro Sekunde " + where + ": " + Mathf.RoundToInt(600 / sum) + (n > 0 ? $", je Bild Spiel {main / n:0.0} ms, Zeichnen {render / n:0.0} ms, Grafikkarte {gpu / n:0.0} ms" : ""));
        }

        /// <summary>Behind a tree, so that the sun stands in its crown.</summary>
        IEnumerator Against(string name, Vector3 tree, float away, float time)
        {
            Game.I.SetTime(time); yield return null; yield return null;
            Vector3 sun = Shader.GetGlobalVector("_SunAt"), flat = new Vector3(sun.x, 0, sun.z).normalized;
            var at = tree - flat * away; at.y = World.Height(at.x, at.z) + 0.1f;
            yield return Shot(name, at, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, -Mathf.Asin(sun.y) * Mathf.Rad2Deg + 4, time);
        }

        /// <summary>Works the menus with a made-up mouse: does every kind of control answer where it is drawn?</summary>
        IEnumerator Clicks()
        {
            var g = Game.I; var v = g.V; var root = g.hud.GetComponent<UIDocument>().rootVisualElement;
            Vector2 Of(string text, int nth = 0) => root.Query<Plank>().Where(p => p.label.text == Lang.T(text) && p.worldBound.width > 0).ToList()[nth].worldBound.center;
            void Mouse(EventType type, Vector2 at)
            {
                var e = new Event { type = type, mousePosition = at, button = 0, clickCount = 1 };
                using EventBase sent = type == EventType.MouseDown ? PointerDownEvent.GetPooled(e) : type == EventType.MouseUp ? PointerUpEvent.GetPooled(e) : (EventBase)PointerMoveEvent.GetPooled(e);
                root.panel.visualTree.SendEvent(sent);
            }
            IEnumerator Click(Vector2 at) { Mouse(EventType.MouseMove, at); yield return null; Mouse(EventType.MouseDown, at); yield return null; Mouse(EventType.MouseUp, at); yield return new WaitForSecondsRealtime(0.5f); }

            g.hud.Show(Page.Pause); yield return new WaitForSecondsRealtime(0.5f);
            Mouse(EventType.MouseMove, Of("Save")); yield return Snap("n0_maus_auf_knopf");
            yield return Click(Of("Settings")); yield return Click(Of("Sound"));
            var slider = root.Query<Slider>().Where(s => s.ClassListContains("stakes")).First();
            Check(slider != null, "Einstellungen und Reiter Ton geöffnet");
            if (slider != null)
            {
                float before = Options.I.master; var box = slider.worldBound;
                yield return Click(new Vector2(box.x + box.width * 0.25f, box.center.y));
                Check(Mathf.Abs(Options.I.master - 0.25f) < 0.06f, "Regler auf ein Viertel geklickt: " + Options.I.master.ToString("0.00")); yield return Snap("n1_regler");
                Options.I.master = before; Options.Apply();
            }
            yield return Click(Of("Graphics")); int quality = Options.I.quality; yield return Click(Of("Medium"));
            Check(Options.I.quality == 1, "Qualität Mittel gewählt"); Options.I.quality = quality; Options.Apply();
            yield return Click(Of("Back")); yield return Click(Of("Continue")); Check(!g.hud.Open, "zurück ins Spiel");
            g.hud.ToggleVillage(); yield return new WaitForSecondsRealtime(0.5f);
            int job = v.jobs[1], level = v.upgrades[2]; yield return Click(Of("+", 1)); Check(v.jobs[1] == job + 1, "Aufgabe vergeben");
            yield return Click(Of(v.Price(2).ToString())); Check(v.upgrades[2] == level + 1, "Fellschuhe gekauft");
            yield return Click(Of("Close")); Check(!g.hud.Open, "Dorffenster geschlossen");
            g.hud.ToggleBuild(); yield return new WaitForSecondsRealtime(0.5f); yield return Click(Of("Little things")); yield return Click(Of("Build")); Check(!g.hud.Open && g.builder.Busy, "Bank zum Bauen gewählt"); g.builder.Stop();
        }

        /// <summary>A free evening by the fire: do people keep apart, out of fire and logs, and do some sit down?</summary>
        IEnumerator Evening()
        {
            var g = Game.I; g.player.Teleport(new Vector3(0, 0.1f, 14), 180); g.SetTime(0.85f);
            Time.timeScale = 4; int looks = 0, close = 0, wrong = 0;
            for (int i = 0; i < 40; i++)
            {
                yield return new WaitForSeconds(1);
                if (i < 10) continue;
                foreach (var a in g.villagers)
                {
                    if (a.Sitting) continue;
                    looks++; var p = a.transform.position;
                    if (Plans.FirePlace.Exists(o => o.Covers(p))) wrong++;
                    if (g.villagers.Exists(b => b != a && !b.Sitting && Vector3.Distance(p, b.transform.position) < 0.4f)) close++;
                }
            }
            Time.timeScale = 1;
            report.AppendLine("Abend: " + g.villagers.Count(a => a.Sitting) + " sitzen am Feuer, " + (100f * close / looks).ToString("0.0") + " % stehen zu eng, " + wrong + " mal in Feuer oder Stamm");
            yield return Shot("77_abend_sitzen", new Vector3(0.4f, 0.1f, 4.2f), 183, 14, 0.9f);
            for (int i = 0; i < 6 && !g.player.Sitting; i++) if (Villager.Vacant(i)) { g.player.Sit(i); yield return new WaitForSeconds(1.5f); yield return Snap("77_selbst_sitzen"); }
            Check(g.player.Sitting, "Spieler sitzt am Feuer"); g.player.Teleport(Game.Spawn, 0);
            yield return Shot("77_abend_sitzen_nah", new Vector3(-2.8f, 0.1f, -2.2f), 72, 14, 0.76f);
        }

        /// <summary>The first twelve villagers in two rows high above the world, and three of them close up.</summary>
        IEnumerator People()
        {
            var root = new GameObject("Leute"); root.transform.position = new Vector3(0, 100, 0);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; floor.SetParent(root.transform, false); floor.localPosition = new Vector3(0, -0.5f, 0); floor.localScale = new Vector3(20, 1, 12); floor.GetComponent<Renderer>().sharedMaterial = Art.Mat("grass");
            for (int i = 0; i < 12; i++)
            {
                var one = Villager.Create(root.transform, Vector3.zero, i); one.enabled = false; one.StopAllCoroutines();
                one.transform.position = new Vector3((i % 6 - 2.5f) * 0.95f + i / 6 * 0.3f, 100, i / 6 * 1.6f); one.transform.eulerAngles = new Vector3(0, 180 + (i % 3 - 1) * 25, 0);
            }
            yield return Shot("78_bewohner_reihe", new Vector3(0, 100, -3.4f), 0, 8, 0.4f);
            for (int i = 0; i < 3; i++) yield return Shot("79_gesicht_" + "abc"[i], new Vector3((i * 2 - 2) * 0.95f - 0.1f, 99.9f, -1.1f), 0, 6, 0.4f);
            // walk in four steps, load, blow: from the side and from behind
            var all = root.GetComponentsInChildren<Villager>();
            for (int i = 0; i < 12; i++)
            {
                bool walk = i < 6; all[i].transform.position = new Vector3(i % 6 - 2.5f, 100, walk ? 0 : 3);
                all[i].transform.eulerAngles = new Vector3(0, walk ? 90 : 20, 0); int pose = i % 6;
                if (pose == 4) all[i].Hold(Item.Log, 1);
                all[i].Pose(pose * Mathf.PI / 2 + 0.4f, pose < 5 ? 1 : 0, pose == 4, pose == 5 ? -100 : 0);
            }
            yield return Shot("78_haltung_seite", new Vector3(0, 100, -2.9f), 0, 10, 0.4f);
            for (int i = 0; i < 6; i++) all[i].gameObject.SetActive(false);
            yield return Shot("78_haltung_hinten", new Vector3(0, 100, 0.1f), 0, 10, 0.4f);
            Destroy(root);
        }

        /// <summary>All shapes of the four tree species side by side on two steps high above the world.</summary>
        static GameObject Species()
        {
            var root = new GameObject("Arten"); root.transform.position = new Vector3(0, 100, 0);
            var kinds = new[] { "tree2", "hazel", "tree1", "pine" };
            for (int i = 0; i < 12; i++) Art.Make(Art.Variant(kinds[i / 3], i), root.transform, new Vector3((i % 6 - 2.5f) * 4.6f, i / 6 * 6, i / 6 * 6));
            for (int i = 0; i < 2; i++)
            {
                var step = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; step.SetParent(root.transform, false);
                step.localPosition = new Vector3(0, i * 6 - 10, i * 6 + 1); step.localScale = new Vector3(60, 20, 6);
                step.GetComponent<Renderer>().sharedMaterial = Art.Mat("grass");
            }
            return root;
        }

        IEnumerator Shot(string name, Vector3 pos, float yaw, float pitch, float time, float wait = 0)
        {
            var p = Game.I.player;
            p.enabled = pos.y < 1;   // Luftbild: sonst fällt der Spieler herunter
            p.Teleport(pos, yaw);
            Game.I.SetTime(time);
            yield return new WaitForSeconds(0.7f + wait);
            p.enabled = false;
            p.cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            yield return new WaitForSeconds(0.3f);
            bool bare = name[0] is >= '1' and <= '6' && char.IsDigit(name[1]);   // Grafikansichten ohne Anzeige und Werkzeug
            Bare(bare);
            yield return Snap(name);
            Bare(false);
            p.enabled = true;
        }

        /// <summary>A picture from the ground here, with the eye on a target.</summary>
        /// <summary>The player stands and looks there themselves, so that the hint for what is before them shows.</summary>
        IEnumerator Eye(string name, Vector3 from, Vector3 to)
        {
            from.y = 0.1f; var d = to - from - Vector3.up * 1.65f; G.player.enabled = true;
            G.player.Teleport(from, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); yield return new WaitForSeconds(0.5f); yield return Snap(name);
        }

        IEnumerator Look(string name, Vector3 from, Vector3 to, float time)
        {
            from.y = 0.1f; var d = to - from - Vector3.up * 1.65f;
            return Shot(name, from, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, time);
        }

        IEnumerator Snap(string name, float wait = 0.4f)
        {
            yield return new WaitForSecondsRealtime(wait);   // auch in der Pause
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
        }
    }
}
