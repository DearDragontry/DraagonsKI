using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Villages
{
    /// <summary>
    /// Unattended check: start the game with -shots [folder]. It builds the village by the real rules, lets the
    /// villagers work, takes pictures, writes bericht.txt and quits. "-schnell" leaves out menus and working villagers. It never touches the player's save.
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
            var open = v.FindOpen(Item.Log, Vector3.zero, out int first);
            for (int i = 0; i < 6; i++) { var s = v.FindOpen(Item.Log, open.ToWorld(open.plan.slots[first].pos), out int k); v.Place(s, k); }
            yield return Shot("02_geruest", new Vector3(-3, 0.1f, -3), 215, -2, 0.42f);
            Finish(0);
            yield return Shot("03_lager_fertig", new Vector3(1, 0.1f, 6), 185, 3, 0.45f);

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
            Finish(3);
            yield return Shot("07_dorf_oben", new Vector3(-30, 27, -46), 32, 30, 0.42f);
            yield return Shot("08_abend", new Vector3(4, 0.1f, -9), 345, -2, 0.76f);
            yield return Shot("09_nacht", new Vector3(4, 0.1f, -9), 345, -2, 0.95f);
            yield return Shot("30_boden", new Vector3(-2, 0.1f, -6), 200, 24, 0.29f);
            yield return Shot("33_wald", new Vector3(-36, 0.1f, 6), 285, 6, 0.3f);
            yield return Shot("31_seeufer", new Vector3(-20, 0.1f, -28.5f), 160, 8, 0.32f);
            yield return Shot("34_feuer", new Vector3(0, 0.1f, 3.4f), 180, 18, 0.95f);
            yield return Shot("51_gras_schilf", new Vector3(-11, 0.1f, -29.3f), 200, 14, 0.4f);
            yield return Shot("52_weizen", new Vector3(16.6f, 0.1f, 14.6f), 40, 14, 0.4f);
            yield return Shot("53_wiese", new Vector3(28, 0.1f, 20), 60, 12, 0.36f);
            g.hud.ToggleVillage();
            yield return Shot("10_dorffenster", new Vector3(4, 0.1f, -9), 345, -2, 0.5f);
            if (!v.Won || v.Placed != v.Total) { errors++; report.AppendLine("Dorf nicht vollständig: " + v.Placed + "/" + v.Total); }
            report.AppendLine("Teile " + v.Placed + "/" + v.Total + ", Bewohner " + v.Population + ", Muscheln " + v.Shells + ", Fehler " + errors);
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
            }
            report.AppendLine(SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsDeviceType + ", " + Screen.width + "x" + Screen.height);
            File.WriteAllText(Path.Combine(dir, "bericht.txt"), report.ToString());
            Application.Quit(errors == 0 ? 0 : 1);
        }

        IEnumerator Speed(string where)
        {
            float sum = 0;
            for (int i = 0; i < 600; i++) { yield return null; sum += Time.unscaledDeltaTime; }
            report.AppendLine("Bilder pro Sekunde " + where + ": " + Mathf.RoundToInt(600 / sum));
        }

        static void Finish(int epoch)
        {
            var v = Game.I.V;
            foreach (var s in v.sites)
                if (s.plan.epoch == epoch)
                    while (!s.Complete) for (int i = 0; i < s.done.Length; i++) v.Place(s, i);
        }

        static void Bare(bool on) { Game.I.hud.ShowPlay(!on); Game.I.player.ShowHands(!on); }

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

        IEnumerator Shot(string name, Vector3 pos, float yaw, float pitch, float time)
        {
            var p = Game.I.player;
            p.enabled = pos.y < 1;   // Luftbild: sonst fällt der Spieler herunter
            p.Teleport(pos, yaw);
            Game.I.SetTime(time);
            yield return new WaitForSeconds(0.7f);
            p.enabled = false;
            p.cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            yield return new WaitForSeconds(0.3f);
            bool bare = name[0] >= '3' && name[0] <= '5';   // Grafikansichten ohne Anzeige und Werkzeug
            Bare(bare);
            yield return Snap(name);
            Bare(false);
            p.enabled = true;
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
