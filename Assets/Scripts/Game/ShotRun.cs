using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Villages
{
    /// <summary>
    /// Unattended check: start the game with -shots [folder]. It builds the village by the real rules, lets the
    /// villagers work, takes pictures, writes bericht.txt and quits. "-anleitung" shows how to get on, as the player sees it, "-menues" takes only the menus, with a half and a finished village, "-schnell" leaves out menus and working villagers, -nur "name,x,y,z,yaw,pitch,time;..." takes only these pictures of the finished village, with an eighth value like "ohne AO" without that part, -tempo measures parts of the picture there, "-tempo alles,name" only some. It never touches the player's save.
    /// </summary>
    public class ShotRun : MonoBehaviour
    {
        static readonly string[] args = Environment.GetCommandLineArgs();
        public static bool Requested => Array.IndexOf(args, "-shots") >= 0;
        string dir; int errors;
        readonly System.Text.StringBuilder report = new System.Text.StringBuilder();

        void Awake()
        {
            int i = Array.IndexOf(args, "-shots") + 1;
            dir = i < args.Length ? args[i] : ".";
            Directory.CreateDirectory(dir);
            Application.runInBackground = true;
            Application.logMessageReceived += (msg, stack, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; report.AppendLine(type + ": " + msg + "\n" + stack); } };
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            var g = Game.I; var v = g.V;
            yield return new WaitForSeconds(1);
            yield return new WaitForSeconds(1);
            yield return Snap("00_titel");
            bool quick = Array.IndexOf(args, "-schnell") >= 0;
            if (!quick)
            {
                for (int i = 0; i < 3; i++) { g.hud.Show(Page.Settings, i); yield return Snap("2" + i + "_einstellungen"); }
                g.hud.Show(Page.Help); yield return Snap("23_hilfe");
                g.hud.Show(Page.Saves); yield return Snap("25_spielstaende");
                g.hud.Close();
                g.hud.Show(Page.Pause); yield return Snap("24_pause");
            }
            g.hud.Close();
            if (Array.IndexOf(args, "-menues") >= 0)
            {
                yield return Shot("m0_anfang", new Vector3(0, 0.1f, 3.2f), 180, 5, 0.4f);
                g.hud.ToggleVillage(); yield return Snap("m1_dorffenster_leer"); g.hud.Close();
                Finish(0); Finish(1); v.Buy(0); v.Buy(1); v.Buy(1); v.Assign(0, 2); v.Assign(2, 1); g.SyncVillagers();
                for (int i = 0; i < 90; i++) { var s = v.sites.First(x => v.Active(x) && !x.Complete); v.Place(s, Enumerable.Range(0, s.done.Length).First(s.IsOpen)); }
                v.carry[(int)Item.Log] = 2; v.carry[(int)Item.Reed] = 3;
                yield return Shot("m2_anzeige", new Vector3(3, 0.1f, -5), 330, 0, 0.4f);
                g.hud.Toast("Last abgelegt"); g.player.prompt = "Baum fällen (halten)"; g.player.enabled = false; yield return Snap("m3_meldungen"); g.player.enabled = true;
                g.hud.ToggleVillage(); yield return Snap("m4_dorffenster"); g.hud.Close();
                g.hud.Show(Page.Pause); yield return Snap("m5_pause"); g.hud.Close();
                for (int e = 2; e < Plans.EpochNames.Length; e++) Finish(e);
                g.hud.ToggleVillage(); yield return Snap("m6_dorffenster_fertig"); g.hud.Close();
                foreach (int size in new[] { 0, 3 })
                {
                    Options.I.uiScale = size;
                    g.hud.Show(Page.Settings, 2); g.hud.Scale(); yield return Snap("m7_steuerung_" + size); g.hud.Show(Page.Settings, 0); yield return Snap("m7_grafik_" + size); g.hud.Show(Page.Saves); yield return Snap("m7_spielstaende_" + size); g.hud.Close();
                    g.hud.ToggleVillage(); yield return Snap("m7_dorffenster_" + size); g.hud.Close(); g.hud.Show(Page.Pause); yield return Snap("m7_pause_" + size); g.hud.Close();
                }
                Options.I.uiScale = 1; g.hud.Scale();
                yield return Clicks();
                g.hud.Show(Page.Title); yield return new WaitForSeconds(1); yield return Snap("m8_titel_dorf");
                Options.I.uiScale = 3; g.hud.Scale(); yield return Snap("m8_titel_3");
                File.WriteAllText(Path.Combine(dir, "bericht.txt"), report + "Fehler " + errors);
                Application.Quit(errors == 0 ? 0 : 1); yield break;
            }
            if (Array.IndexOf(args, "-anleitung") >= 0) { yield return Tour(); File.WriteAllText(Path.Combine(dir, "bericht.txt"), report + "Fehler " + errors); Application.Quit(errors == 0 ? 0 : 1); yield break; }
            int only = Array.IndexOf(args, "-nur") + 1;
            if (only > 0)
            {
                for (int e = 0; e < Plans.EpochNames.Length; e++) Finish(e);
                yield return new WaitForSeconds(6);
                if (!quick) { yield return People(); yield return Evening(); }
                var urp = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)QualitySettings.renderPipeline ?? (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                var lake = GameObject.Find("See");
                var tries = new (string, Action)[] { ("alles", () => { }), ("ohne Wolken", () => Clouds.On = false), ("ohne Beleuchtung", () => Bounce.On = false), ("ohne Kinobild", () => g.world.Film(false)), ("wie früher", () => { Clouds.On = Bounce.On = false; g.world.Film(false); if (g.world.LowSun <= 0 && g.world.Night <= 0) Haze.Share = 0; }), ("Mittel", () => { Options.I.quality = 1; Options.Apply(); }), ("Niedrig", () => { Options.I.quality = 0; Options.Apply(); }), ("ohne AO", () => g.world.Occlusion(0)), ("AO halb", () => g.world.Occlusion(1)), ("Sonne hart", () => Shader.SetGlobalVector("_SunShadow", new Vector4(0, 0, Shader.GetGlobalVector("_SunShadow").z))),
                    ("Sonne 16/24", () => Shader.SetGlobalVector("_SunShadow", new Vector4(16, 24, Shader.GetGlobalVector("_SunShadow").z))), ("ohne Dunst", () => Haze.Share = 0), ("ohne Leuchten", () => g.world.ShowGlow(false)), ("Gras 1", () => g.world.ShowGrass(1)), ("Gras 0", () => g.world.ShowGrass(0)),
                    ("MSAA 2", () => urp.msaaSampleCount = 2), ("Schatten 55 m", () => urp.shadowDistance = 55), ("ohne See", () => lake.SetActive(false)), ("Muster 1", () => Shader.SetGlobalFloat("_PatternDetail", 1)), ("ohne Muster", () => Shader.SetGlobalFloat("_PatternDetail", -1)),
                    ("Leute starr", () => Folk((v, r) => v.enabled = false)), ("Leute ohne Schatten", () => Folk((v, r) => r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off)), ("Glieder ohne Schatten", () => Folk((v, r) => { if (r.name.StartsWith("v_leg") || r.name.StartsWith("v_arm") || r.name is "v_shin" or "v_fore") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; })),
                    ("ohne Einzelheiten", () => Folk((v, r) => { if (r.name[0] is 'h' or 'b' || r.name is "v_band" or "v_cloak") r.enabled = false; })), ("ohne Glieder", () => Folk((v, r) => { if (r.name.StartsWith("v_leg") || r.name.StartsWith("v_arm") || r.name is "v_shin" or "v_fore") r.enabled = false; })), ("Hauslichter aus, alles", () => { foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Point && l.transform.position.magnitude > 4) l.enabled = false; }), ("ohne Leute", () => { Folk((v, r) => { v.enabled = false; r.enabled = false; }); foreach (var one in FindObjectsByType<Villager>()) one.transform.localScale = Vector3.zero; }), ("ohne Nachbearbeitung", () => UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(g.player.cam).renderPostProcessing = false), ("alles noch einmal", () => { }) };
                void Folk(Action<Villager, Renderer> act) { foreach (var v in FindObjectsByType<Villager>()) foreach (var r in v.GetComponentsInChildren<Renderer>()) act(v, r); }
                foreach (var one in args[only].Split(';'))
                {
                    var c = one.Split(','); float N(int i) => float.Parse(c[i], System.Globalization.CultureInfo.InvariantCulture);
                    Options.I.quality = 2; Options.Apply(); if (c.Length > 7) tries.First(t => t.Item1 == c[7]).Item2();
                    yield return Shot(c[0], new Vector3(N(1), N(2), N(3)), N(4), N(5), N(6));
                }
                int tempo = Array.IndexOf(args, "-tempo") + 1;
                if (tempo > 0)
                {
                    var some = tempo < args.Length && args[tempo][0] != '-' ? args[tempo].Split(',') : null;
                    var shades = FindObjectsByType<Villager>().SelectMany(v => v.GetComponentsInChildren<Renderer>()).ToDictionary(r => r, r => r.shadowCastingMode);
                    report.AppendLine("Teile je Bewohner: " + (shades.Count / 38f).ToString("0.0") + ", Farbflächen: " + (shades.Keys.Sum(r => r.sharedMaterials.Length) / 38f).ToString("0.0"));
                    int asked = Options.I.quality;
                    foreach (int q in some == null ? new[] { 2, 0 } : new[] { 2 })
                    foreach (var (pos, yaw, pitch, at, name) in new[] { (new Vector3(-30, 27, -46), 32f, 30f, 0.4f, "oben"), (new Vector3(-2, 1.75f, -14), 350f, 4f, 0.3f, "Dorf"), (new Vector3(0, 1.75f, 9), 180f, 6f, 0.95f, "Feuer") })
                        foreach (var (what, act) in tries)
                        {
                            if (some != null && !some.Contains(what)) continue;
                            if (Array.IndexOf(args, "-leute") >= 0 && !what.Contains("Leute") && !what.Contains("alles") && !what.Contains("Glieder") && !what.Contains("Einzel")) continue;
                            Options.I.quality = q; Options.Apply(); foreach (var l in FindObjectsByType<Light>()) l.enabled = true; lake.SetActive(true); g.world.ShowGlow(true); foreach (var one in FindObjectsByType<Villager>()) one.transform.localScale = Vector3.one * one.Size;
                            Folk((v, r) => { v.Whole(false); v.enabled = true; r.enabled = !r.name.StartsWith("v_lap") && !r.name.StartsWith("v_leg+") && !r.name.StartsWith("v_arm+"); r.shadowCastingMode = shades[r]; });
                            act(); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; g.SetTime(at);
                            g.player.enabled = false; g.player.Teleport(pos, yaw); g.player.cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
                            yield return new WaitForSeconds(0.5f); yield return Speed(Options.Qualities[q] + " " + name + " " + what);
                        }
                    Options.I.quality = asked; Options.Apply();
                }
                g.hud.Show(Page.Title); yield return new WaitForSeconds(1); yield return Snap("11_titel_dorf");
                File.WriteAllText(Path.Combine(dir, "bericht.txt"), report.ToString());
                Application.Quit(errors == 0 ? 0 : 1); yield break;
            }
            yield return Shot("01_start", new Vector3(0, 0.1f, 3.2f), 180, 5, 0.4f);
            var trunk = g.world.trees.OrderBy(t => Vector3.Distance(t.transform.position, new Vector3(-36, 0, 6))).First(); var tree = trunk.transform.position;
            yield return Shot("32_baum", tree + new Vector3(4.5f, 0.1f, 0), 270, -14, 0.4f);
            yield return Shot("35_vor_dem_faellen", tree + new Vector3(8, 0.1f, 0), 270, -14, 0.4f);
            g.player.enabled = false; g.player.cam.transform.localRotation = Quaternion.Euler(-14, 0, 0); Bare(true);
            trunk.Fell(g.player.transform.forward);
            yield return new WaitForSeconds(0.3f);
            yield return Snap("36_faellt");
            Time.timeScale = 20; yield return new WaitForSeconds(g.V.B.treeRegrowSeconds + 2); Time.timeScale = 1;
            if (!trunk.Standing) { errors++; report.AppendLine("Baum ist nicht nachgewachsen"); }
            g.SetTime(0.4f); yield return Snap("37_nachgewachsen");
            Bare(false); g.player.enabled = true;
            yield return Shot("39_am_stamm", tree + new Vector3(1.3f, 0.1f, 0.6f), 270, 0, 0.4f);
            yield return Shot("50_krone", tree + new Vector3(2.2f, 0.1f, 0.8f), 250, -58, 0.42f);
            var show = Species();
            yield return Shot("38_arten", new Vector3(0, 102, -13), 0, -6, 0.38f);
            Destroy(show);
            yield return People();
            var open = v.FindOpen(Item.Log, Vector3.zero, out int first);
            for (int i = 0; i < 6; i++) { var s = v.FindOpen(Item.Log, open.ToWorld(open.plan.slots[first].pos), out int k); v.Place(s, k); }
            yield return Shot("02_geruest", new Vector3(-3, 0.1f, -3), 215, -2, 0.42f);
            Finish(0);
            yield return Shot("03_lager_fertig", new Vector3(1, 0.1f, 6), 185, 3, 0.45f);
            yield return Shot("98_see_lager_nacht", new Vector3(2, 1.1f, -47), 357, 4, 0.95f);

            // wer dem Spieler zu nahe kommt, macht Platz
            g.player.Teleport(new Vector3(0, 0.1f, 6), 0); yield return new WaitForSeconds(0.5f);
            var pushy = FindObjectsByType<Villager>().First(); pushy.transform.position = g.player.transform.position + Vector3.forward * 0.3f;
            yield return new WaitForSeconds(1.5f);
            float gap = Vector3.Distance(pushy.transform.position, g.player.transform.position); report.AppendLine("Abstand nach dem Ausweichen: " + gap.ToString("0.0") + " m");
            if (gap < 0.9f) errors++;

            // Bewohner müssen das Langhaus allein voranbringen
            v.Assign(0, 4); g.SyncVillagers();
            int before = v.Placed; Time.timeScale = 8;
            for (float t = 0; t < (quick ? 0 : 240); t += Time.deltaTime) yield return null;
            Time.timeScale = 1;
            report.AppendLine("Bewohner setzten in 240 s Spielzeit: " + (v.Placed - before) + " Teile");
            if (!quick && v.Placed == before) errors++;
            yield return Shot("04_bewohner_bauen", new Vector3(-6, 0.1f, -4), 325, 0, 0.5f);
            Finish(1);
            yield return Shot("05_bauern", new Vector3(3, 0.1f, -5), 330, 0, 0.55f);
            Finish(2);
            yield return Shot("06_dorf", new Vector3(3, 0.1f, -14), 350, -2, 0.6f);
            // Rauch, Arbeit und Bildrate, während alle arbeiten, mit und ohne Partikel
            g.SetTime(0.4f); yield return new WaitForSeconds(8);
            yield return Series("rauch_tag", new Vector3(5, 0.1f, -15), 335, -9, 48, null);
            // every kind of work side by side: wood, clay, reed, rods, straw, water, steps
            var bench = new Vector3(0, 0.8f, 2);
            yield return Series("arbeitsarten", new Vector3(0, 0.1f, 5), 180, 14, 10, () =>
            {
                foreach (var one in FindObjectsByType<Villager>()) one.transform.localScale = Vector3.zero;   // nobody in the way
                for (int i = 0; i < 4; i++) Fx.Work(new[] { Item.Log, Item.Clay, Item.Reed, Item.Rods }[i], bench + Vector3.right * (1.8f - i * 1.2f), g.player.transform.position);
                Fx.Burst(Fx.Kind.Butterfly, bench + Vector3.up * 0.8f, 3, Art.Col("white"), Art.Col("ember"), 0.8f, Vector3.zero, 0.3f, 0.13f, 0.18f, 10, 1, false);
                for (int i = 0; i < 4; i++) Fx.Step(new Vector3(i * 0.5f - 0.75f, 0.05f, 3));
            });
            foreach (var one in FindObjectsByType<Villager>()) one.transform.localScale = Vector3.one * one.Size;
            var oak = g.world.trees.Where(t => t.Standing).OrderBy(t => Vector3.Distance(t.transform.position, new Vector3(-38, 0, 14))).First(); var trunkAt = oak.transform.position;
            yield return Series("faellen", trunkAt + new Vector3(4.6f, 0.1f, 2.2f), 244, -8, 30, () => StartCoroutine(Chop(oak)));
            var wall = v.sites.First(s => v.Active(s) && !s.Complete && s.plan.half.x > 0); int next = Enumerable.Range(0, wall.done.Length).First(wall.IsOpen); var spot = wall.ToWorld(wall.plan.slots[next].Center);
            var side = (spot - wall.plan.pos); side.y = 0; side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.back;
            var stand = spot + side * 3.2f; stand.y = 0.1f; var toSpot = spot - stand - Vector3.up * 1.65f;
            yield return Series("einsetzen", stand, Mathf.Atan2(toSpot.x, toSpot.z) * Mathf.Rad2Deg, 18, 12, () => v.Place(wall, next));
            for (int job = 0; job < 4; job++) v.Assign(job, 5);
            g.SyncVillagers(); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; int working = v.Placed;
            g.player.enabled = false; g.player.Teleport(new Vector3(-3, 7, -20), 350); g.player.cam.transform.localRotation = Quaternion.Euler(16, 0, 0);
            Time.timeScale = 8; yield return new WaitForSeconds(90); Time.timeScale = 1; yield return new WaitForSeconds(2);
            yield return Speed("bei der Arbeit, Hoch"); yield return Snap("54_arbeit");
            Fx.I.gameObject.SetActive(false); yield return Speed("bei der Arbeit ohne Partikel, Hoch"); Fx.I.gameObject.SetActive(true);
            report.AppendLine("Dabei gesetzt: " + (v.Placed - working) + " Teile");
            g.player.enabled = true; Options.Apply();
            for (int job = 0; job < 4; job++) v.Assign(job, job == 0 ? 4 - v.jobs[0] : -v.jobs[job]);
            g.SyncVillagers();
            var last = v.sites.First(s => v.Active(s) && !s.Complete && s.plan.half.x > 0);
            for (int left = last.done.Count(d => !d); left > 1;) for (int i = 0; i < last.done.Length && left > 1; i++) if (!last.done[i] && v.Place(last, i)) left--;
            var away = Quaternion.Euler(0, last.plan.yaw, 0) * new Vector3(last.plan.half.x + 7, 0, 5); var watch = last.plan.pos + away; watch.y = 0.1f;
            yield return Series("fertig", watch, Mathf.Atan2(-away.x, -away.z) * Mathf.Rad2Deg, -4, 30, () => { for (int i = 0; i < last.done.Length; i++) if (!last.done[i]) v.Place(last, i); });
            Finish(3);
            yield return Shot("07_palisade_fertig", new Vector3(-30, 27, -46), 32, 30, 0.42f);
            foreach (int e in new[] { 4, 5 }) { yield return Shot("c" + e + "_bauplaetze", new Vector3(e == 4 ? 14 : 20, 7, e == 4 ? 10 : -30), e == 4 ? 250 : 45, 16, 0.42f); Finish(e); }
            yield return New();
            yield return Shot("07_dorf_oben", new Vector3(-30, 27, -46), 32, 30, 0.42f);
            yield return Shot("08_abend", new Vector3(4, 0.1f, -9), 345, -2, 0.76f);
            yield return Shot("09_nacht", new Vector3(4, 0.1f, -9), 345, -2, 0.95f);
            yield return Shot("12_am_wasser", new Vector3(-30.5f, 0.1f, -30.5f), 180, 42, 0.4f);   // mit Beil: es darf sich nicht spiegeln
            yield return Shot("30_boden", new Vector3(-2, 0.1f, -6), 200, 24, 0.29f);
            yield return Shot("33_wald", new Vector3(-36, 0.1f, 6), 285, 6, 0.3f);
            yield return Shot("31_seeufer", new Vector3(-20, 0.1f, -28.5f), 160, 8, 0.32f);
            yield return Shot("34_feuer", new Vector3(0, 0.1f, 3.4f), 180, 18, 0.95f);
            yield return Shot("51_gras_schilf", new Vector3(-11, 0.1f, -29.3f), 200, 14, 0.4f);
            yield return Shot("52_weizen", new Vector3(16.6f, 0.1f, 14.6f), 40, 14, 0.4f);
            yield return Shot("53_wiese", new Vector3(28, 0.1f, 20), 60, 12, 0.36f);
            yield return Shot("60_giebel", new Vector3(-10.5f, 0.1f, -3), 325, -4, 0.42f);
            yield return Shot("61_dach", new Vector3(-7.4f, 0.1f, 4), 285, 2, 0.4f);
            yield return Shot("62_palisade", new Vector3(24.2f, 0.1f, -8), 120, 4, 0.55f);
            var birch = Nearest("tree2", new Vector3(-20, 0, -14));
            yield return Shot("63_birke", birch + new Vector3(1.5f, 0.1f, 0.4f), 255, 0, 0.4f);
            yield return Shot("64_stein", Nearest("rock", new Vector3(-10, 0, -28)) + new Vector3(0.3f, 0.1f, 2), 188, 38, 0.45f);
            var man = FindObjectsByType<Villager>().OrderBy(x => x.transform.position.magnitude).First(); man.enabled = false; man.StopAllCoroutines();
            yield return Shot("65_bewohner", man.transform.position + man.transform.forward * 1.3f, man.transform.eulerAngles.y + 180, 10, 0.45f);
            man.enabled = true;
            yield return Shot("66_feuerplatz", new Vector3(0.5f, 0.1f, 5), 186, 28, 0.45f);
            yield return Shot("67_werkplatz", new Vector3(-9, 0.1f, -12.5f), 180, 26, 0.45f);
            var man2 = man.transform; man.enabled = false; man.StopAllCoroutines(); man2.position = new Vector3(0.5f, World.Height(0.5f, -9), -9); man2.eulerAngles = new Vector3(0, 90, 0);
            var others = FindObjectsByType<Villager>().Where(x => x != man).Select(x => x.gameObject).ToArray(); foreach (var o in others) o.SetActive(false);
            yield return Look("72_fuesse", man2.position + new Vector3(1.7f, 0, 0.9f), man2.position + Vector3.up * 0.2f, 0.36f);
            yield return Look("70_baumschatten", tree + new Vector3(-9, 0, -4), tree + new Vector3(-4, 0.8f, 2), 0.3f);
            yield return Look("71_palisadenschatten", new Vector3(17, 0, -1), new Vector3(24, 0.4f, -5), 0.29f);
            yield return Look("73_dachueberstand", new Vector3(-7.4f, 0, 4), new Vector3(-10.4f, 1.3f, 5.2f), 0.44f);
            yield return Look("74_schilfufer", new Vector3(-11, 0, -29.3f), new Vector3(-13, 0, -33), 0.33f);
            yield return Look("75_weite", new Vector3(-2, 0, -17), new Vector3(3, 0.6f, 20), 0.29f);
            yield return Look("76_mondschatten", tree + new Vector3(-9, 0, -4), tree + new Vector3(-4, 0.8f, 2), 0.98f);
            yield return Look("85_bewohner_nah", man2.position + new Vector3(1.1f, 0, -0.5f), man2.position + Vector3.up * 1.05f, 0.4f);
            yield return Look("80_giebelecke", new Vector3(-11.6f, 0, -1.2f), new Vector3(-13.8f, 0.8f, 3), 0.4f);
            yield return Look("81_pfostenfuss", new Vector3(-10.8f, 0, -1.6f), new Vector3(-12, 0.2f, 0.2f), 0.4f);
            yield return Look("82_dach_nah", new Vector3(-8.6f, 0, 4.4f), new Vector3(-10.6f, 1.6f, 5.4f), 0.4f);
            yield return Look("83_werkplatz", new Vector3(-8.2f, 0, -13.6f), new Vector3(-9.5f, 0.3f, -15.5f), 0.4f);
            yield return Look("84_baumfuss", tree + new Vector3(1.6f, 0, 0.9f), tree + Vector3.up * 0.2f, 0.4f);
            Shader.SetGlobalFloat("_ShowOcclusion", 1);
            yield return Look("87_nur_verdeckung", new Vector3(3, 0, -14), new Vector3(0.6f, 1.4f, 0), 0.4f);
            yield return Look("88_nur_verdeckung_haus", new Vector3(-10.5f, 0, -3), new Vector3(-12.8f, 1.5f, 0.3f), 0.4f);
            yield return Look("89_nur_verdeckung_baum", tree + new Vector3(1.6f, 0, 0.9f), tree + Vector3.up * 0.2f, 0.4f);
            Shader.SetGlobalFloat("_ShowOcclusion", 0);
            man2.position = new Vector3(1.6f, World.Height(1.6f, 1.3f), 1.3f);
            yield return Look("77_feuerschatten", new Vector3(3, 0, 6.5f), new Vector3(1, 0.6f, 1), 0.95f);
            foreach (var o in others) o.SetActive(true);
            man.enabled = true;
            g.SetTime(0.95f); yield return new WaitForSeconds(3);
            yield return Series("feuer_nacht", new Vector3(0.5f, 1.8f, 2.5f), 191, 40, 48, null);
            g.SetTime(0.95f); yield return new WaitForSeconds(6);
            yield return Series("gluehwuermchen", new Vector3(-13, 0.1f, -27.5f), 140, 2, 40, null);
            yield return Shot("55_waldrand_nacht", new Vector3(-28, 0.1f, 4), 285, 0, 0.95f, 8);
            yield return Shot("56_wiese_abend", new Vector3(-28, 0.1f, 4), 285, 2, 0.7f, 6);
            yield return Shot("57_wiese_tag", new Vector3(-30, 0.1f, 14), 300, 2, 0.4f, 8);
            // Licht in der Luft: gegen die Sonne durch eine Krone, durch die Palisade, im Haus, Dunst am See, Mond
            foreach (var one in FindObjectsByType<Villager>()) one.transform.localScale = Vector3.zero;   // nobody in the way
            yield return Against("a0_wald_abend", trunkAt, 6, 0.715f); yield return Against("a1_wald_morgen", trunkAt, 6, 0.275f);
            yield return Shot("a2_palisade_morgen", new Vector3(15, 0.1f, -4), 108, -2, 0.272f);
            yield return Shot("a3_langhaus_innen", new Vector3(-13.4f, 0.1f, 9), 172, 0, 0.72f); yield return Shot("a4_langhaus_morgen", new Vector3(-13.4f, 0.1f, 9), 172, 0, 0.28f);
            yield return Shot("a5_see_morgen", new Vector3(-22, 0.1f, -27), 130, 2, 0.268f, 1); yield return Shot("a6_see_abend", new Vector3(-6, 0.1f, -27), 185, -2, 0.735f, 1);
            yield return Shot("a7_dorf_mittag", new Vector3(3, 0.1f, -14), 350, -2, 0.5f); yield return Shot("a8_dorf_morgen", new Vector3(3, 0.1f, -14), 350, -2, 0.27f);
            yield return Shot("a9_mond", new Vector3(-6, 0.1f, -20), 205, -20, 0.93f); yield return Shot("aa_sterne", new Vector3(-34, 0.1f, 2), 300, -30, 0.05f);
            yield return Shot("ab_waldboden_morgen", new Vector3(-34, 0.1f, 2), 290, 2, 0.265f); yield return Shot("ac_sonne_unter", new Vector3(-6, 0.1f, -27), 180, -2, 0.747f);
            yield return Shot("ad_feuer_dunst", new Vector3(5, 0.1f, 9), 209, 4, 0.95f);
            Haze.Share = 4; yield return Against("af_wald_abend_mittel", trunkAt, 6, 0.715f); yield return Shot("ag_langhaus_mittel", new Vector3(-13.4f, 0.1f, 9), 172, 0, 0.72f); Options.Apply();
            yield return Against("b0_beil_gegen_licht", trunkAt, 3, 0.72f);
            // Leuchten: dasselbe Bild mit und ohne, alles steht still
            foreach (var one in FindObjectsByType<Villager>()) one.transform.localScale = Vector3.one * one.Size;
            foreach (var (view, from, yaw, pitch, at) in new[] { ("mittag", new Vector3(3, 0.1f, -14), 350f, -2f, 0.5f), ("birke", Nearest("tree2", new Vector3(-20, 0, -14)) + new Vector3(1.5f, 0.1f, 0.4f), 255f, 0f, 0.5f), ("feuer", new Vector3(3.5f, 1.6f, 6.5f), 208f, 20f, 0.95f),
                ("haus", new Vector3(-10.5f, 0.1f, -5), 325f, -4f, 0.95f), ("abend", new Vector3(4, 0.1f, -9), 345f, -2f, 0.735f), ("see", new Vector3(-6, 1.1f, -40), 185f, 4f, 0.72f), ("mond", new Vector3(-6, 0.1f, -20), 205f, -20f, 0.93f) })
            {
                yield return Shot("ah_" + view, from, yaw, pitch, at);
                g.player.enabled = false; Bare(true); Time.timeScale = 0;
                yield return Snap("ah_" + view); g.world.ShowGlow(false); yield return Snap("ai_" + view); g.world.ShowGlow(true);
                Time.timeScale = 1; Bare(false); g.player.enabled = true;
            }
            foreach (var one in FindObjectsByType<Villager>()) one.transform.localScale = Vector3.zero;
            yield return Against("ae_schritte", trunkAt, 6, 0.715f);
            g.player.enabled = false; Bare(true); Time.timeScale = 0; Directory.CreateDirectory(Path.Combine(dir, "strahlen"));
            for (int i = 0; i < 24; i++) { yield return Snap("strahlen/" + i.ToString("00")); g.player.cam.transform.position += g.player.cam.transform.right * 0.03f; }
            Time.timeScale = 1; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            yield return Speed("gegen die tiefe Sonne, Hoch"); Haze.Share = 0; yield return Speed("gegen die tiefe Sonne ohne Strahlen, Hoch"); Options.Apply();
            Bare(false); g.player.enabled = true; foreach (var one in FindObjectsByType<Villager>()) one.transform.localScale = Vector3.one * one.Size;
            // der See: am Schilf entlang, vom Wasser zurück zum Dorf, steil hinunter und von oben
            yield return Look("90_see_schilf", new Vector3(-13, 0, -30), new Vector3(16, -0.4f, -37), 0.36f);
            foreach (var (name, time) in new[] { ("91_see_dorf", 0.4f), ("92_see_abend", 0.74f), ("93_see_nacht", 0.95f) }) yield return Shot(name, Lake, 352, 3, time);
            yield return Shot("94_see_steil", new Vector3(-4, 1.1f, -41), 20, 68, 0.4f);
            yield return Shot("95_see_oben", new Vector3(-34, 24, -86), 24, 22, 0.42f);
            yield return Shot("97_see_feuer", new Vector3(3, 9, -58), 357, 14, 0.95f);
            yield return Current();
            for (int i = 0; i < 3; i++) yield return Shot("96_schritt_" + "abc"[i], Lake + new Vector3(i * 0.6f, i * 0.3f, 0), 352 + i * 4, 3 + i * 2, 0.4f);
            var board = Board();
            yield return Shot("68_muster", new Vector3(0, 101.8f, -5.2f), 0, 7, 0.4f);
            Shader.SetGlobalFloat("_PatternDetail", -1); yield return Shot("69_muster_ohne", new Vector3(0, 101.8f, -5.2f), 0, 7, 0.4f); Options.Apply();
            Destroy(board);
            // Flimmern: dasselbe Bild, die Kamera 4 cm weiter, mit und ohne Muster, alles andere steht still
            foreach (var (view, from, yaw) in new[] { ("wiese", new Vector3(28, 0.1f, 20), 60f), ("dorf", new Vector3(-2, 0.1f, -14), 350f) })
            {
                yield return Shot("6_" + view + "_a", from, yaw, 2, 0.4f);
                g.player.enabled = false; Bare(true); Time.timeScale = 0; var cam = g.player.cam.transform;
                foreach (bool on in new[] { true, false })
                {
                    Shader.SetGlobalFloat("_PatternDetail", on ? 2 : -1); cam.localRotation = Quaternion.Euler(2, 0, 0);
                    yield return Snap("6_" + view + (on ? "_a" : "_c")); cam.position += cam.right * 0.04f; yield return Snap("6_" + view + (on ? "_b" : "_d")); cam.position -= cam.right * 0.04f;
                }
                Time.timeScale = 1; Bare(false); Options.Apply(); g.player.enabled = true;
            }
            g.hud.ToggleVillage();
            yield return Shot("10_dorffenster", new Vector3(4, 0.1f, -9), 345, -2, 0.5f);
            if (!v.Won || v.Placed != v.Total) { errors++; report.AppendLine("Dorf nicht vollständig: " + v.Placed + "/" + v.Total); }
            report.AppendLine("Teile " + v.Placed + "/" + v.Total + ", Bewohner " + v.Population + ", Muscheln " + v.Shells + ", Fehler " + errors);
            g.hud.Close(); yield return Evening();
            g.hud.Show(Page.Title); yield return new WaitForSeconds(1);
            yield return Snap("11_titel_dorf");
            g.hud.Close();
            for (int q = 2; q >= 0; q--)
            {
                Options.I.quality = q; Options.Apply(); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
                yield return Shot("4" + q + "_" + Options.Qualities[q].ToLowerInvariant(), new Vector3(-2, 0.1f, -14), 350, 4, 0.3f);
                yield return Speed("im fertigen Dorf, " + Options.Qualities[q]);
                g.player.enabled = false; g.player.Teleport(new Vector3(-30, 27, -46), 32); g.player.cam.transform.localRotation = Quaternion.Euler(30, 0, 0);
                yield return Speed("von oben mit dem ganzen Wald, " + Options.Qualities[q]);
                g.player.enabled = true;
                yield return Shot("4" + (q + 3) + "_nacht_" + Options.Qualities[q].ToLowerInvariant(), new Vector3(3.5f, 1.6f, 6.5f), 208, 20, 0.95f);   // über den Köpfen
                g.player.enabled = false;
                yield return Speed("nachts am Feuer, " + Options.Qualities[q]);
                yield return Shot("4" + (q + 6) + "_see_" + Options.Qualities[q].ToLowerInvariant(), Lake, 352, 3, 0.4f);
                g.player.enabled = false; g.player.Teleport(Lake, 352);
                yield return Speed("über den See, " + Options.Qualities[q]);
                g.player.enabled = true;
            }
            report.AppendLine(SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsDeviceType + ", " + Screen.width + "x" + Screen.height);
            File.WriteAllText(Path.Combine(dir, "bericht.txt"), report.ToString());
            Application.Quit(errors == 0 ? 0 : 1);
        }

        /// <summary>The flow map as arrows on the water from above, then the moving water: 32 pictures from one place, 0.125 s of the game apart.</summary>
        IEnumerator Current()
        {
            var verts = new System.Collections.Generic.List<Vector3>(); var tris = new System.Collections.Generic.List<int>();
            var things = FindObjectsByType<MeshRenderer>(); var flow = (Texture2D)things.First(r => r.name == "See").sharedMaterial.GetTexture("_FlowMap");
            for (float x = -40; x < 40; x += 0.7f)
                for (float z = -50; z < -29; z += 0.7f)
                {
                    var c = flow.GetPixelBilinear((x - Flow.Corner.x) / (Flow.Width * Flow.Texel), (z - Flow.Corner.y) / (Flow.Depth * Flow.Texel));
                    var v = new Vector3(c.r, 0, c.g); if (c.b < 0.1f || v.magnitude < 0.01f) continue;
                    var side = new Vector3(v.z, 0, -v.x).normalized * 0.09f; var at = new Vector3(x, 0.15f, z); var tip = v.normalized * Mathf.Clamp(v.magnitude * 1.6f, 0.15f, 0.7f);
                    foreach (var p in new[] { at - side, at + tip, at + side }) { tris.Add(verts.Count); verts.Add(p); }
                }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            var arrows = new GameObject("Pfeile", typeof(MeshFilter), typeof(MeshRenderer)); arrows.GetComponent<MeshFilter>().sharedMesh = mesh; arrows.GetComponent<MeshRenderer>().sharedMaterial = Art.Mat("flame");
            yield return Shot("99_stroemung_karte", new Vector3(-20, 13, -36), 0, 89, 0.4f);
            yield return Shot("99_stroemung_weit", new Vector3(0, 32, -40), 0, 89, 0.4f);
            Destroy(arrows);
            foreach (var (name, pos, yaw, pitch) in new[] { ("ufer", new Vector3(-20, 0.1f, -30.2f), 130f, 24f), ("oben", new Vector3(-14, 5, -38), 0f, 60f) })
            {
                yield return Shot("99_fluss_" + name, pos, yaw, pitch, 0.4f);
                yield return Series("fluss_" + name, pos, yaw, pitch, 32, null);
            }
        }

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

        /// <summary>Behind a tree, so that the sun stands in its crown.</summary>
        IEnumerator Against(string name, Vector3 tree, float away, float time)
        {
            Game.I.SetTime(time); yield return null; yield return null;
            Vector3 sun = Shader.GetGlobalVector("_SunAt"), flat = new Vector3(sun.x, 0, sun.z).normalized;
            var at = tree - flat * away; at.y = World.Height(at.x, at.z) + 0.1f;
            yield return Shot(name, at, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, -Mathf.Asin(sun.y) * Mathf.Rad2Deg + 4, time);
        }

        IEnumerator Speed(string where)
        {
            float sum = 0;
            for (int i = 0; i < 600; i++) { yield return null; sum += Time.unscaledDeltaTime; }
            report.AppendLine("Bilder pro Sekunde " + where + ": " + Mathf.RoundToInt(600 / sum));
        }

        static readonly Vector3 Lake = new Vector3(10, 1.1f, -68);   // draußen über dem Wasser

        /// <summary>The buildings of the last two epochs and what came with them.</summary>
        IEnumerator New()
        {
            yield return new WaitForSeconds(4);
            foreach (var s in Game.I.V.sites.Where(s => s.plan.epoch > 3))
            {
                var front = Quaternion.Euler(0, s.plan.yaw, 0) * new Vector3(0.35f, 0, 1).normalized; float far = s.plan.id == "timber" ? 11.5f : s.plan.half.y + 5;
                yield return Look("c_" + s.plan.id, s.plan.pos + front * far, s.plan.pos + Vector3.up * (s.plan.id == "timber" ? 3 : 1.6f), 0.42f);
                yield return Look("c_" + s.plan.id + "_nacht", s.plan.pos + front * far, s.plan.pos + Vector3.up * (s.plan.id == "timber" ? 3 : 1.6f), 0.94f);
            }
            yield return Look("c_halle_innen", new Vector3(-16.6f, 0, 16.4f), new Vector3(-21, 1.4f, 20.8f), 0.45f);
            yield return Look("c_ziegelwerkplatz", new Vector3(20, 0, 5), new Vector3(21.5f, 0.6f, 1), 0.42f);
            yield return Look("c_seetor", new Vector3(0, 0, -31), new Vector3(0, 1.8f, -22), 0.42f);
            yield return Look("c_klippe", new Vector3(-36, 0, -29.5f), World.FallAt + Vector3.up * 5, 0.42f);
            yield return Look("c_klippe_weit", new Vector3(-8, 0, -28.5f), World.FallAt + Vector3.up * 5, 0.42f);
        }

        static void Finish(int epoch)
        {
            var v = Game.I.V;
            foreach (var s in v.sites)
                if (s.plan.epoch == epoch)
                    while (!s.Complete) for (int i = 0; i < s.done.Length; i++) v.Place(s, i);
        }

        /// <summary>The way through the game as the player sees it, with display, hints and load.</summary>
        IEnumerator Tour()
        {
            var g = Game.I; var v = g.V;
            Site Id(string id) => v.sites.First(s => s.plan.id == id);
            Vector3 Next(Site s, Item item) => s.ToWorld(s.plan.slots[Enumerable.Range(0, s.done.Length).First(i => s.IsOpen(i) && s.plan.slots[i].item == item)].Center);
            void Load(Item item, int n) { v.DropAll(); v.carry[(int)item] = n; }
            IEnumerator Face(string name, Vector3 target, Vector3 side, float height)
            {
                var from = target + side; from.y = World.Height(from.x, from.z) + 0.1f; target.y = height; var d = target - from - Vector3.up * 1.65f;
                g.SetTime(0.4f); g.player.Teleport(from, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
                yield return new WaitForSeconds(1.2f); yield return Free(name);
            }
            IEnumerator Free(string name)   // nobody right in front of the camera
            {
                var close = FindObjectsByType<Villager>().Where(one => Vector3.Distance(one.transform.position, g.player.transform.position) < 5).ToList();
                foreach (var one in close) one.gameObject.SetActive(false);
                yield return Snap(name);
                foreach (var one in close) one.gameObject.SetActive(true);
            }
            yield return Shot("w1_anfang", new Vector3(0, 0.1f, 3.2f), 180, 5, 0.4f);
            yield return new WaitForSeconds(9);   // until the big message is gone
            var tree = Nearest("tree2", new Vector3(-20, 0, -14)); yield return Face("w2_sammeln", tree, new Vector3(2.4f, 0, 0.8f), tree.y + 1.3f);
            Load(Item.Log, 4); var hut = Id("hut1"); for (int i = 0; i < 5; i++) v.Place(hut, Enumerable.Range(0, hut.done.Length).First(hut.IsOpen));
            var spot = Next(hut, Item.Log); yield return Face("w3_bauen", spot, (-spot).normalized * 4, spot.y);
            Finish(0); yield return new WaitForSeconds(20);
            var bench = v.stations[0]; for (int i = 0; i < 4; i++) bench.Put(); bench.Tick(v.B.processSeconds * 0.6f); Load(Item.Log, 2);
            yield return Face("w4_werkplatz", World.StationPos[0], new Vector3(1.2f, 0, 2.2f), 0.5f);
            v.DropAll(); v.Buy(0); v.Buy(1);
            var last = v.sites.Last(s => s.plan.epoch == 1);
            foreach (var s in v.sites.Where(s => s.plan.epoch == 1 && s != last)) while (!s.Complete) v.Place(s, Enumerable.Range(0, s.done.Length).First(s.IsOpen));
            while (last.DoneCount < last.done.Length - 1) v.Place(last, Enumerable.Range(0, last.done.Length).First(last.IsOpen));
            yield return new WaitForSeconds(8); v.Assign(0, 2); v.Assign(2, 1); g.SyncVillagers();
            g.player.Teleport(new Vector3(3, 0.1f, -14), 350); g.SetTime(0.4f); yield return new WaitForSeconds(1);
            Finish(1); yield return new WaitForSeconds(0.8f); yield return Free("w5_epoche_fertig"); yield return new WaitForSeconds(8);
            g.hud.ToggleVillage(); yield return Snap("w6_dorffenster"); g.hud.Close();
            Finish(2); Finish(3); yield return new WaitForSeconds(12);
            Load(Item.Stone, 4); spot = Next(Id("hall"), Item.Stone); yield return Face("w7_handwerkerdorf", spot, (-spot).normalized * 4.5f, 1);
            Finish(4); yield return new WaitForSeconds(12);
            for (int i = 0; i < 4; i++) v.stations[3].Put(); v.stations[3].Tick(v.B.processSeconds * 0.5f); Load(Item.Clay, 2);
            yield return Face("w8_ziegel", World.StationPos[3], new Vector3(-2.2f, 0, 1.2f), 0.7f);
            var timber = Id("timber"); while (timber.Phase < 4) v.Place(timber, Enumerable.Range(0, timber.done.Length).First(timber.IsOpen));
            for (int i = 0; i < 12; i++) v.Place(timber, Enumerable.Range(0, timber.done.Length).First(timber.IsOpen));
            Load(Item.Tile, 4); yield return new WaitForSeconds(20); yield return Shot("w9_fachwerk", new Vector3(21, 0.1f, -27), 50, -6, 0.4f);
            Finish(5); yield return new WaitForSeconds(1); yield return Snap("wa_geschafft");
        }

        static void Bare(bool on) { Game.I.hud.ShowPlay(!on); Game.I.player.ShowHands(!on); }

        /// <summary>Works the menus with a made-up mouse: does every kind of control answer where it is drawn?</summary>
        IEnumerator Clicks()
        {
            var g = Game.I; var v = g.V; var root = g.hud.GetComponent<UIDocument>().rootVisualElement;
            void Check(bool good, string what) { if (!good) errors++; report.AppendLine((good ? "ok      " : "FEHLER  ") + what); }
            Vector2 Of(string text, int nth = 0) => root.Query<Plank>().Where(p => p.label.text == text && p.worldBound.width > 0).ToList()[nth].worldBound.center;
            void Mouse(EventType type, Vector2 at)
            {
                var e = new Event { type = type, mousePosition = at, button = 0, clickCount = 1 };
                using EventBase sent = type == EventType.MouseDown ? PointerDownEvent.GetPooled(e) : type == EventType.MouseUp ? PointerUpEvent.GetPooled(e) : (EventBase)PointerMoveEvent.GetPooled(e);
                root.panel.visualTree.SendEvent(sent);
            }
            IEnumerator Click(Vector2 at) { Mouse(EventType.MouseMove, at); yield return null; Mouse(EventType.MouseDown, at); yield return null; Mouse(EventType.MouseUp, at); yield return new WaitForSecondsRealtime(0.5f); }

            g.hud.Show(Page.Pause); yield return new WaitForSecondsRealtime(0.5f);
            Mouse(EventType.MouseMove, Of("Speichern")); yield return Snap("n0_maus_auf_knopf");
            yield return Click(Of("Einstellungen")); yield return Click(Of("Ton"));
            var slider = root.Query<Slider>().Where(s => s.ClassListContains("stakes")).First();
            Check(slider != null, "Einstellungen und Reiter Ton geöffnet");
            if (slider != null)
            {
                float before = Options.I.master; var box = slider.worldBound;
                yield return Click(new Vector2(box.x + box.width * 0.25f, box.center.y));
                Check(Mathf.Abs(Options.I.master - 0.25f) < 0.06f, "Regler auf ein Viertel geklickt: " + Options.I.master.ToString("0.00")); yield return Snap("n1_regler");
                Options.I.master = before; Options.Apply();
            }
            yield return Click(Of("Grafik")); int quality = Options.I.quality; yield return Click(Of("Mittel"));
            Check(Options.I.quality == 1, "Qualität Mittel gewählt"); Options.I.quality = quality; Options.Apply();
            yield return Click(Of("Zurück")); yield return Click(Of("Weiterspielen")); Check(!g.hud.Open, "zurück ins Spiel");
            g.hud.ToggleVillage(); yield return new WaitForSecondsRealtime(0.5f);
            int job = v.jobs[1], level = v.upgrades[2]; yield return Click(Of("+", 1)); Check(v.jobs[1] == job + 1, "Aufgabe vergeben");
            yield return Click(Of(v.Price(2).ToString())); Check(v.upgrades[2] == level + 1, "Fellschuhe gekauft");
            yield return Click(Of("Schließen")); Check(!g.hud.Open, "Dorffenster geschlossen");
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

        static Vector3 Nearest(string model, Vector3 to) => FindObjectsByType<MeshFilter>().Where(m => m.name.StartsWith(model)).OrderBy(m => (m.transform.position - to).sqrMagnitude).First().transform.position;

        /// <summary>One cube of a metre for every pattern, and goods with cut ends in front, high above the world.</summary>
        static GameObject Board()
        {
            var root = new GameObject("Muster"); root.transform.position = new Vector3(0, 101, 0);
            var names = new[] { "oakDark", "white_birch", "oak", "cut", "thatch", "reed", "daub", "clay", "stone", "hide", "linen", "hair", "white_fur", "grass" };
            for (int i = 0; i < names.Length; i++)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.transform.SetParent(root.transform, false);
                cube.transform.localPosition = new Vector3((i % 7 - 3) * 1.15f, i / 7 * 1.15f, 0);
                var mesh = cube.GetComponent<MeshFilter>().mesh; mesh.uv = new Vector2[mesh.vertexCount];
                var r = cube.GetComponent<MeshRenderer>(); r.sharedMaterial = Art.Mat(names[i]); r.SetShaderUserValue(127);   // mittlerer Farbton
            }
            string[] goods = { "stump", "i_log", "i_post", "plank", "pot", "axe" };
            for (int i = 0; i < goods.Length; i++) Art.Make(goods[i], root.transform, new Vector3((i - 2.5f) * 0.9f, -0.5f, -1.6f), Quaternion.Euler(-25, 150, 0), Vector3.one);
            return root;
        }

        /// <summary>One blow, then the last one that fells the tree.</summary>
        IEnumerator Chop(Tree tree)
        {
            var me = Game.I.player.transform.position;
            for (int i = 0; i < 2; i++) { Fx.Work(Item.Log, tree.transform.position + (me - tree.transform.position).normalized * 0.35f + Vector3.up * 1.1f, me); yield return new WaitForSeconds(0.5f); }
            tree.Fell(Game.I.player.transform.forward);   // to the side, seen from here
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
            bool bare = name[0] >= '3' && name[0] <= '9' || name[0] == 'a';   // Grafikansichten ohne Anzeige und Werkzeug
            Bare(bare);
            yield return Snap(name);
            Bare(false);
            p.enabled = true;
        }

        /// <summary>A picture from the ground here, with the eye on a target.</summary>
        IEnumerator Look(string name, Vector3 from, Vector3 to, float time)
        {
            from.y = 0.1f; var d = to - from - Vector3.up * 1.65f;
            return Shot(name, from, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, time);
        }

        IEnumerator Snap(string name)
        {
            yield return new WaitForSecondsRealtime(0.4f);   // auch in der Pause
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
        }
    }
}
