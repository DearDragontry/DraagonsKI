using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Villages
{
    /// <summary>Starts everything, connects rules and world, and saves. The only object in the scene.</summary>
    public class Game : MonoBehaviour
    {
        public static Game I { get; private set; }
        public static readonly Vector3 Spawn = new Vector3(0, 0.1f, 3.2f);

        public Village V { get; private set; }
        public World world; public Player player; public Hud hud;
        public float sensitivity = 1;
        /// <summary>Test runs never write a save.</summary>
        public bool saveBlocked;
        public readonly List<Villager> villagers = new List<Villager>();
        readonly Dictionary<Site, SiteView> views = new Dictionary<Site, SiteView>();
        float time = 0.36f, saveWait; bool fainting;
        GameObject marker; Site markSite; int markSlot = -1, markFrame;

        static string SavePath => Path.Combine(Application.persistentDataPath, "dorf.json");

        /// <summary>True while a window is open and the player must not move.</summary>
        public bool Blocked => hud.Open || fainting;

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 120;
            sensitivity = PlayerPrefs.GetFloat("sensitivity", 1);
            AudioListener.volume = PlayerPrefs.GetFloat("volume", 0.8f);
            saveBlocked = ShotRun.Requested;
            var balance = JsonUtility.FromJson<Balance>(Resources.Load<TextAsset>("balance").text);
            V = new Village(balance);
            var saved = saveBlocked ? null : ReadSave();
            bool loaded = saved != null;

            gameObject.AddComponent<Sfx>();
            world = new GameObject("Welt").AddComponent<World>();
            world.Build(V);
            player = new GameObject("Spieler").AddComponent<Player>();
            player.Teleport(Spawn, 180);
            if (loaded) { time = saved.time; player.cold = saved.cold; player.Teleport(saved.player + Vector3.up * 0.1f, 180); }
            hud = new GameObject("Anzeige").AddComponent<Hud>();
            foreach (var s in V.sites) views[s] = SiteView.Create(world.transform, s);
            world.SetEpoch(V.Epoch);
            SyncVillagers();

            V.PartPlaced += (s, i) => views[s].Placed(i);
            V.SiteDone += OnSiteDone;
            V.EpochDone += OnEpochDone;
            V.Milestone += n => { hud.Banner(n + " Teile gesetzt", "+" + Balance.MilestoneReward(n) + " Muscheln"); Sfx.Play("done", 0.6f); };
            V.StrengthUp += l => hud.Toast("Du wirst stärker: Kraft " + l + ", du trägst " + V.Capacity + " Teile");
            hud.Init(this, loaded);
            if (saveBlocked) gameObject.AddComponent<ShotRun>();
        }

        void OnSiteDone(Site s)
        {
            Sfx.Play("done");
            hud.Banner(s.plan.name + " ist fertig", s.plan.villagers > 0 ? s.plan.villagers + " Bewohner ziehen ein. Gib ihnen mit [Tab] eine Aufgabe." : "");
            SyncVillagers();
            Save();
        }

        void OnEpochDone(int done)
        {
            world.SetEpoch(V.Epoch);
            foreach (var v in views.Values) v.Refresh();
            if (V.Won) hud.Banner("Dein Dorf steht!", V.Placed + " Teile, " + V.Population + " Bewohner. Du kannst dich weiter umsehen.", 12);
            else hud.Banner(Plans.EpochNames[V.Epoch] + " · " + Plans.EpochYears[V.Epoch], Plans.EpochFacts[V.Epoch], 12);
        }

        /// <summary>Creates missing villagers and hands out the tasks chosen in the village window.</summary>
        public void SyncVillagers()
        {
            while (villagers.Count < V.Population) villagers.Add(Villager.Create(world.transform, new Vector3(UnityEngine.Random.Range(-4f, 4f), 0, UnityEngine.Random.Range(-14f, -4f))));
            var left = (int[])V.jobs.Clone();
            foreach (var v in villagers) if (v.job >= 0) { if (left[v.job] > 0) left[v.job]--; else v.job = -1; }
            foreach (var v in villagers)
                if (v.job < 0) { int j = Array.FindIndex(left, n => n > 0); if (j < 0) break; v.job = j; left[j]--; }
        }

        /// <summary>Marks the part the player is aiming at for this frame.</summary>
        public void Highlight(Site s, int slot)
        {
            markFrame = Time.frameCount;
            if (s == markSite && slot == markSlot && marker != null) return;
            if (marker != null) Destroy(marker);
            markSite = s; markSlot = slot;
            var p = s.plan.slots[slot];
            marker = Art.Make(p.model, views[s].transform, p.pos, p.rot, p.scale * 1.03f, true);
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null && !fainting)
            {
                if (keys.escapeKey.wasPressedThisFrame) hud.Escape();
                if (keys.tabKey.wasPressedThisFrame) hud.ToggleVillage();
            }
            if (marker != null && Time.frameCount > markFrame + 1) { Destroy(marker); markSlot = -1; }
            if (!hud.Paused)
            {
                foreach (var s in V.stations) s.Tick(Time.deltaTime);
                time = (time + Time.deltaTime / V.B.daySeconds) % 1;
                saveWait += Time.unscaledDeltaTime;
                if (saveWait > V.B.autosaveSeconds) { saveWait = 0; Save(); }
            }
            world.Light(time, player.cam);
        }

        /// <summary>Sets the time of day, used by the picture run.</summary>
        public void SetTime(float t) => time = t;

        public void Faint() { if (!fainting) StartCoroutine(FaintRoutine()); }

        IEnumerator FaintRoutine()
        {
            fainting = true;
            for (float t = 0; t < 1; t += Time.deltaTime) { hud.Fade(t); yield return null; }
            V.DropAll();
            player.cold = 0; player.Teleport(Spawn, 180);
            yield return new WaitForSeconds(1);
            for (float t = 1; t > 0; t -= Time.deltaTime) { hud.Fade(t); yield return null; }
            hud.Fade(0);
            fainting = false;
            hud.Toast("Dir war zu kalt. Du bist am Feuer aufgewacht, deine Last ist weg.");
        }

        // ---------- Speichern ----------
        SaveData ReadSave()
        {
            foreach (string path in new[] { SavePath, SavePath + ".bak" })
            {
                if (!File.Exists(path)) continue;
                try { var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(path)); V.Load(d); return d; }
                catch (Exception e)
                {
                    // unlesbar: aufheben statt überschreiben
                    Debug.LogWarning("Spielstand nicht lesbar: " + e.Message);
                    File.Copy(path, path + ".kaputt", true);
                }
            }
            return null;
        }

        public void Save()
        {
            if (saveBlocked) return;
            try
            {
                var d = V.Save();
                d.time = time; d.cold = player.cold; d.player = player.transform.position;
                File.WriteAllText(SavePath + ".neu", JsonUtility.ToJson(d));
                if (File.Exists(SavePath)) File.Replace(SavePath + ".neu", SavePath, SavePath + ".bak"); else File.Move(SavePath + ".neu", SavePath);
            }
            catch (Exception e) { Debug.LogWarning(e); hud.Toast("Speichern fehlgeschlagen: " + e.Message); }
        }

        /// <summary>Starts a new village. The old save is renamed, not deleted.</summary>
        public void NewGame()
        {
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
            if (File.Exists(SavePath)) File.Move(SavePath, Path.Combine(Application.persistentDataPath, "dorf_" + stamp + ".json"));
            if (File.Exists(SavePath + ".bak")) File.Delete(SavePath + ".bak");   // ältere Kopie desselben, gerade umbenannten Dorfs
            saveBlocked = true;   // sonst schreibt das alte Dorf beim Neuladen noch einmal
            Time.timeScale = 1;
            SceneManager.LoadScene(0);
        }

        void OnApplicationQuit() => Save();
    }
}
