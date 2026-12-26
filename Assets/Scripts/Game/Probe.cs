using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Profiling;

namespace Villages
{
    /// <summary>
    /// Unattended check of the real game, with saving: start it with -probe [folder] -save [test folder]. It loads, plays, saves, goes to the title and back,
    /// opens a new village, pauses, changes the quality and then runs fast for "-dauer [seconds]". Writes pruefung.txt and quits.
    /// </summary>
    public class Probe : MonoBehaviour
    {
        static readonly string[] args = Environment.GetCommandLineArgs();
        /// <summary>Only together with a save folder of its own, so it cannot touch the player's village.</summary>
        public static bool Requested => Array.IndexOf(args, "-probe") >= 0 && Array.IndexOf(args, "-save") >= 0;
        static Probe running;
        string dir; int errors;

        public static void Begin() { if (Requested && running == null) DontDestroyOnLoad(running = new GameObject("Prüfung").AddComponent<Probe>()); }

        static string After(string name, string other) { int i = Array.IndexOf(args, name) + 1; return i > 0 && i < args.Length ? args[i] : other; }

        void Note(string line) { File.AppendAllText(Path.Combine(dir, "pruefung.txt"), line + "\n"); }
        void Check(bool good, string what) { if (!good) errors++; Note((good ? "ok      " : "FEHLER  ") + what); }

        IEnumerator Start()
        {
            dir = Directory.CreateDirectory(After("-probe", ".")).FullName;
            Application.runInBackground = true;
            Application.logMessageReceived += (msg, stack, type) => { if (type != LogType.Log) { if (type != LogType.Warning) errors++; Note(type + ": " + msg + "\n" + stack); } };
            string file = Path.Combine(Game.Folder, "dorf.json");
            yield return new WaitForSecondsRealtime(2);
            if (File.Exists(file)) Check(Game.I.V.Placed == InFile(file), "Spielstand geladen: Datei " + InFile(file) + " Teile, Dorf " + Game.I.V.Placed);
            yield return Snap("laden_titel");
            Game.I.hud.Close(); yield return new WaitForSecondsRealtime(2); yield return Snap("laden_spiel");

            for (int i = 0; i < 25; i++) { var v = Game.I.V; if (v.sites.All(x => x.Complete)) Sample.Build(v, Mathf.Min(v.Epoch, Plans.EpochNames.Length - 1), 0); var s = v.sites.First(x => !x.Complete); v.Place(s, Enumerable.Range(0, s.done.Length).First(s.IsOpen)); }
            Game.I.Save(); int placed = Game.I.V.Placed;
            string folk = Folk(); yield return LineUp("bewohner_vorher");
            Check(placed == InFile(file), "gespeichert nach 25 weiteren Teilen: " + placed);
            yield return Leave(() => Game.I.ToTitle());
            Check(Game.I.hud.Title && Game.I.V.Placed == placed, "zurück am Titel und neu geladen: " + Game.I.V.Placed);
            yield return Snap("wieder_titel");
            for (int i = 0; i < 6; i++)
            {
                yield return Leave(() => Game.I.Play(0)); yield return new WaitForSecondsRealtime(1); Counted("Spiel " + i);
                if (i == 0) { Check(Folk() == folk, Game.I.villagers.Count + " Bewohner sehen nach dem Laden gleich aus"); yield return LineUp("bewohner_nachher"); }
                yield return Leave(() => Game.I.ToTitle());
            }
            Check(Game.I.V.Placed == placed, "nach sechsmal Titel und Spiel: " + Game.I.V.Placed);

            yield return Leave(() => Game.I.Play(1));
            Check(Game.I.V.Placed == 0, "neues Dorf auf Platz 2: " + Game.I.V.Placed + " Teile"); yield return Snap("neues_dorf");
            yield return new WaitForSecondsRealtime(60); Counted("neues Dorf nach einer Minute");
            yield return Leave(() => Game.I.ToTitle()); yield return Leave(() => Game.I.Play(0));
            Check(Game.I.V.Placed == placed, "zurück auf Platz 1: " + Game.I.V.Placed);

            Game.I.player.Teleport(new Vector3(3, 0.1f, 12), 200); Game.I.SetTime(0.3f); yield return new WaitForSeconds(3);
            Game.I.hud.Show(Page.Pause); yield return Snap("pause_a"); yield return new WaitForSecondsRealtime(3); yield return Snap("pause_b");
            Game.I.hud.ShowPlay(false);
            for (int i = 0; i < 24; i++)
            {
                int q = new[] { 2, 0, 1, 2 }[i % 4];
                Options.I.quality = q; Options.Apply(); yield return new WaitForSecondsRealtime(0.5f);
                if (i < 4 || i == 23) yield return Snap("qualitaet_" + i + "_" + Options.Qualities[q]);
                if (i % 4 == 3) Counted("Qualität gewechselt, Runde " + i / 4);
            }
            Game.I.hud.Close();

            var village = Game.I.V; for (int job = 0; job < 4; job++) village.Assign(job, 2);
            Game.I.SyncVillagers(); Time.timeScale = 8; float end = Time.realtimeSinceStartup + float.Parse(After("-dauer", "60"));
            for (int minute = 0; Time.realtimeSinceStartup < end; minute++) { Counted("Dauerlauf, Minute " + minute + ", " + village.Placed + " Teile"); yield return new WaitForSecondsRealtime(60); }
            Counted("Dauerlauf am Ende, " + village.Placed + " Teile"); Time.timeScale = 1;
            yield return Snap("nach_dauerlauf");
            Note("Fehler " + errors);
            Application.Quit(errors == 0 ? 0 : 1);
        }

        /// <summary>Size, parts and colours of everybody. What they carry changes with the work and does not count.</summary>
        static string Folk() => string.Join("\n", Game.I.villagers.Select(v => v.Size + string.Join(",", v.GetComponentsInChildren<Renderer>(true).Where(r => !v.Carries(r)).Select(r => r.GetComponent<MeshFilter>().sharedMesh.name))));

        /// <summary>Everybody in a row, standing still, for comparing pictures. The scene is left afterwards.</summary>
        IEnumerator LineUp(string name)
        {
            Game.I.SetTime(0.4f); Time.timeScale = 0; int n = 0;
            foreach (var v in Game.I.villagers) { v.enabled = false; v.StopAllCoroutines(); v.Whole(false); v.Hold(Item.Log, 0); v.Pose(0, 0, false, 0); v.transform.SetPositionAndRotation(new Vector3((n % 9 - 4) * 0.9f + 3, 100, n / 9 * 1.5f), Quaternion.Euler(0, 180, 0)); n++; }
            Game.I.player.enabled = false; Game.I.player.cam.transform.SetPositionAndRotation(new Vector3(3, 102.2f, -4), Quaternion.Euler(12, 0, 0));
            yield return Snap(name); Time.timeScale = 1;
        }

        static int InFile(string file) => JsonUtility.FromJson<SaveData>(File.ReadAllText(file)).sites.Sum(b => b.done.Count(c => c == '1'));

        /// <summary>Waits until the scene is new.</summary>
        static IEnumerator Leave(Action how) { var old = Game.I; how(); while (Game.I == old) yield return null; yield return new WaitForSecondsRealtime(1); }

        void Counted(string when)
        {
            GC.Collect();
            Note(when + ": Speicher " + Profiler.GetTotalAllocatedMemoryLong() / 1048576 + " MB, C# " + GC.GetTotalMemory(true) / 1048576 + " MB, Grafik " + Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576
                + " MB, Bildspeicher " + Resources.FindObjectsOfTypeAll<RenderTexture>().Length + ", Netze " + Resources.FindObjectsOfTypeAll<Mesh>().Length + ", Materialien " + Resources.FindObjectsOfTypeAll<Material>().Length
                + ", Kameras " + Resources.FindObjectsOfTypeAll<Camera>().Length);
        }

        IEnumerator Snap(string name)
        {
            yield return new WaitForSecondsRealtime(0.4f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
        }
    }
}
