using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using static Villages.Lang;

namespace Villages
{
    /// <summary>Starts everything, connects rules and world, and saves. The only object in the scene.</summary>
    public class Game : MonoBehaviour
    {
        public static Game I { get; private set; }
        public static readonly Vector3 Spawn = new Vector3(0, 0.1f, 3.2f);

        public Village V { get; private set; }
        public World world; public Player player; public Hud hud; public Builder builder; public Chatter chatter; public Kids kids; Friends friends;
        /// <summary>Test runs never write a save.</summary>
        public bool saveBlocked;
        public readonly List<Villager> villagers = new List<Villager>();
        /// <summary>Everybody who plays here. The first is the player at this computer.</summary>
        public readonly List<Someone> players = new List<Someone> { new Someone() };
        readonly Dictionary<Site, SiteView> views = new Dictionary<Site, SiteView>(); readonly Dictionary<Heap, HeapView> heaps = new Dictionary<Heap, HeapView>();
        float time = 0.36f, saveWait; bool fainting, started;
        static bool screenSet, skipTitle; static Page first;   // beim Neuladen der Szene bleibt das Fenster, wie es ist
        GameObject marker; Site markSite; int markSlot = -1, markFrame;

        /// <summary>Folder of save and options. "-save [folder]" uses another one, so tests leave the player's village alone.</summary>
        public static string Folder => folder ??= FindFolder();
        static string folder;
        static string FindFolder()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-save") + 1;
            return i > 0 && i < args.Length ? Directory.CreateDirectory(args[i]).FullName : Inherit(Application.persistentDataPath, "How they build the Villages");
        }
        /// <summary>Copies villages and options from the folder of the game's former name, once, and leaves the old folder as it is.</summary>
        public static string Inherit(string now, string former)
        {
            var old = new DirectoryInfo(Path.Combine(Path.GetDirectoryName(now), former));
            if (!old.Exists || Directory.Exists(now) && Directory.GetFiles(now, "*.json").Length > 0) return now;
            Directory.CreateDirectory(now);
            foreach (var f in old.GetFiles("*.json*")) f.CopyTo(Path.Combine(now, f.Name), true);
            return now;
        }
        public const int Slots = 5;
        // der erste Platz heißt wie in der ersten Fassung
        static string PathOf(int slot) => Path.Combine(Folder, slot == 0 ? "dorf.json" : "dorf" + (slot + 1) + ".json");
        static string SavePath => PathOf(Options.I.slot);
        /// <summary>When the village was last written, for the menus.</summary>
        public string SaveNote { get; private set; } = "";

        /// <summary>True while a window is open and the player must not move.</summary>
        public bool Blocked => hud.Open || fainting;

        void Awake()
        {
            I = this;
            Options.Load();
            saveBlocked = ShotRun.Requested;
            var balance = JsonUtility.FromJson<Balance>(Resources.Load<TextAsset>("balance").text);
            V = new Village(balance);
            // a guest builds the world from the village of the host
            var saved = Friends.Arrive(out int seat);
            if (saved != null) { V.Load(saved); V.me = seat; V.Ask = _ => { }; } else if (!saveBlocked) saved = ReadSave(Options.I.slot, V);
            bool loaded = saved != null;

            gameObject.AddComponent<Sfx>();
            world = new GameObject("Welt").AddComponent<World>();
            world.Build(V);
            player = new GameObject("Spieler").AddComponent<Player>();
            player.Teleport(Spawn, 180);
            if (loaded) { time = saved.time; player.cold = V.Me.cold; player.Teleport(V.Me.at == Vector3.zero ? Spawn : V.Me.at + Vector3.up * 0.1f, 180); }
            Fx.Create(); builder = gameObject.AddComponent<Builder>(); chatter = gameObject.AddComponent<Chatter>(); kids = new GameObject("Children").AddComponent<Kids>(); friends = gameObject.AddComponent<Friends>(); Steam.Begin();
            hud = new GameObject("Anzeige").AddComponent<Hud>();
            world.Settle(V.sites);
            foreach (var s in V.sites) views[s] = SiteView.Create(world.transform, s);
            foreach (var h in V.heaps) (heaps[h] = HeapView.Create(world.transform, h)).Show();
            world.SetEpoch(V.Epoch);
            SyncVillagers();

            V.Dropped += (h, who) =>
            {
                if (!heaps.TryGetValue(h, out var view)) heaps[h] = view = HeapView.Create(world.transform, h);
                var one = players.Find(p => p.hero == who); if (one != null) Sfx.At("throw", one.at, 0.5f); view.Show(one?.at + Vector3.up * 0.7f);   // from below the eyes
                if (who == V.me) hud.Toast(T("Load dropped"));
            };
            V.Lifted += (h, who) => { var view = heaps[h]; Sfx.At("soft", view.transform.position); if (h.Count > 0) view.Show(); else { heaps.Remove(h); Destroy(view.gameObject); } };
            V.PartPlaced += (s, i) => views[s].Placed(i);
            V.SiteDone += OnSiteDone;
            V.Founded += s => { world.Settle(new[] { s }); views[s] = SiteView.Create(world.transform, s); };
            V.Razed += s => { if (views.Remove(s, out var view)) Destroy(view.gameObject); world.Razed(); world.Settle(V.sites); };
            V.Wished += p => { if (Body(p) is Villager v) v.Wishes(); };
            V.Granted += (p, who) =>
            {
                if (who == V.me) { hud.Toast(T("{0} is happy. +{1} shells", p.Name, V.B.wishShells)); Sfx.Play("done", 0.4f); }
                if (Body(p) is Villager v) { v.Wave(2.4f); Fx.Joy(v.transform.position + Vector3.up * 1.9f); chatter.Say(v, Talk.Thanks, who); }
            };
            V.Greeted += (p, who, follow) => { if (Body(p) is Villager v) { v.Wave(); if (follow) v.follow = who; } };
            V.Said += (p, text, who) => { if (Body(p) is Villager v) { v.Talks(1.2f + text.Length * 0.04f); string words = T(text, "", NameOf(who)); hud.Say(v, char.ToUpper(words[0]) + words.Substring(1)); } };
            V.Felled += world.OnFelled; var rain = gameObject.AddComponent<Rain>(); V.Rained += rain.Begin;
            V.Waved += who =>
            {
                if (players.Find(p => p.hero == who) is not Someone one) return;
                if (one == players[0]) player.Wave(); else friends.Wave(one);
                foreach (var v in villagers) if (v.person != null && (v.transform.position - one.at).magnitude < 14) { v.Greeted(one); if (Feast && one.at.magnitude < 10) v.Merry(); }
                foreach (var a in world.wild) a.Called(one);
                chatter.Waved(one);
            };
            V.Thrown += (who, to) => { if (players.Find(p => p.hero == who) is Someone one) Stick.Throw(one, to); }; V.Tagged += kids.Tagged;
            V.Stroked += (n, who) => { if (n >= 0 && n < world.wild.Count && players.Find(p => p.hero == who) is Someone one) { world.wild[n].Stroked(one); if (who == V.me) player.Stroke(world.wild[n].transform, world.wild[n].Back); } };
            V.EpochDone += OnEpochDone;
            V.Milestone += (n, reward) => { hud.Banner(T("{0} parts set", n), T("+{0} shells", reward)); Sfx.Play("done", 0.6f); };
            V.StrengthUp += (who, l) => { if (who == V.me) hud.Toast(T("You grow stronger: strength {0}, you carry {1} parts", l, V.Capacity)); };
            Options.Apply();
            if (!screenSet) { screenSet = true; Options.ApplyScreen(); }
            if (loaded && !V.Guest) SaveNote = WrittenAt(Options.I.slot);
            hud.Init(this, loaded);
            if (V.Guest) Friends.Now?.Enter(V);
            if (skipTitle) { skipTitle = false; hud.Close(); } else if (first != Page.Title) { hud.Show(first); first = Page.Title; }
            if (saveBlocked) gameObject.AddComponent<ShotRun>(); else Probe.Begin();
        }

        void OnSiteDone(Site s)
        {
            if (s.plan.Road) { Save(); return; }   // no feast for every three metres
            Sfx.Play("done"); Fx.Finished(s.plan);
            hud.Banner(T("Finished: {0}", T(s.plan.name)), s.plan.villagers == 1 ? T("A villager moves in. Give them a task with [{0}].", Options.KeyName(Act.Village)) : s.plan.villagers > 0 ? T("{0} villagers move in. Give them a task with [{1}].", s.plan.villagers, Options.KeyName(Act.Village)) : "");
            var door = s.plan.Door();
            if (s.plan.half.x > 1.2f && s.plan.deck <= 0) world.Trail(door, V.paths.Find(door, Vector3.zero));
            chatter.Near(s.plan.pos, 25, Talk.Built);
            SyncVillagers();
            Save();
        }

        void OnEpochDone(int done)
        {
            Sfx.Play("horn", 0.7f);
            world.SetEpoch(V.Epoch);
            foreach (var v in views.Values) v.Refresh();
            if (V.Won) hud.Banner(T("Your village stands!"), T("{0} parts, {1} villagers. Keep building as long as you like.", V.Placed, V.Population), 12);
            else hud.Banner(T(Plans.EpochNames[V.Epoch]) + " · " + T(Plans.EpochYears[V.Epoch]), T(Plans.EpochFacts[V.Epoch]), 12);
        }

        /// <summary>Gives everybody who has moved in a body.</summary>
        public void SyncVillagers()
        {
            foreach (var p in V.folk) if (Body(p) == null) villagers.Add(Villager.Create(world.transform, Villager.FreeSpot(), p.n).Be(p));
        }

        /// <summary>The body of a villager, or null while they are moving in.</summary>
        public Villager Body(Person p) => villagers.Find(v => v.person == p);
        /// <summary>What villagers call a player.</summary>
        public string NameOf(int hero) => NameOf(players.Find(p => p.hero == hero));
        public string NameOf(Someone one) => one != null && one.name != "" ? one.name : T("my friend");
        /// <summary>The player closest to a place.</summary>
        public Someone Nearest(Vector3 to, out float far)
        {
            Someone best = null; far = float.MaxValue;
            foreach (var p in players) { float d = (p.at - to).magnitude; if (d < far) { far = d; best = p; } }
            return best;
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
            if (!fainting)
            {
                if (keys != null && keys.escapeKey.wasPressedThisFrame) hud.Escape();
                else if (Options.Pressed(Act.Village)) hud.ToggleVillage();
                else if (Options.Pressed(Act.Build)) hud.ToggleBuild();
                else if (Options.Pressed(Act.Map)) hud.ToggleMap();
            }
            if (marker != null && Time.frameCount > markFrame + 1) { Destroy(marker); markSlot = -1; }
            var me = players[0]; me.hero = V.me; me.at = player.transform.position; me.speed = player.Speed; me.cold = player.cold; me.name = Options.I.name; me.look = Options.I.look; me.yaw = player.transform.eulerAngles.y; me.works = player.Swinging; me.tool = player.Holds; me.sits = player.Sitting; me.count = V.Carried; me.item = (Item)Mathf.Max(0, Array.FindIndex(V.carry, c => c > 0));
            if (!hud.Paused || Friends.Live && !hud.Title)
            {
                foreach (var s in V.stations) s.Tick(Time.deltaTime); V.Farm(Time.deltaTime);
                time = (time + Time.deltaTime / V.B.daySeconds) % 1;
                saveWait += Time.unscaledDeltaTime;
                if (saveWait > V.B.autosaveSeconds) { saveWait = 0; Save(); }
            }
            world.Light(hud.Title ? 0.742f : time);
        }

        /// <summary>The title screen: from between the houses over the fire to the sun going down in the lake, slowly swaying. The menu lies on the left, the fire right of it.</summary>
        void LateUpdate()
        {
            if (!hud.Title) return;
            bool camp = V.Epoch == 0;
            var look = camp ? new Vector3(1.6f, 0.6f, -4) : new Vector3(2.5f, 0, -3);
            var pos = new Vector3(-1.5f + 4.5f * Mathf.Sin(Time.unscaledTime * 0.05f), camp ? 2.6f : 5, camp ? 8.5f : 15.5f);
            player.cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
        }

        /// <summary>Leaves the title screen.</summary>
        public void Begin()
        {
            bool fresh = V.Placed == 0;
            started = true; player.ShowHands(true); SyncVillagers();
            if (fresh) hud.Banner(T(Plans.EpochNames[0]) + " · " + T(Plans.EpochYears[0]), T(Plans.EpochFacts[0]), 10);
        }

        /// <summary>Saves and goes back to the title screen.</summary>
        public void ToTitle() { if (Friends.Live) Friends.Leave(); ToTitle(Page.Title); }
        public void ToTitle(Page page) { Save(); first = page; Reload(); }
        /// <summary>Saves and goes to the village of a friend.</summary>
        public void Travel() { Save(); skipTitle = true; Reload(); }

        /// <summary>True in the evening: there is music by the fire, and people dance.</summary>
        public bool Feast => world.Night > 0.1f && time > 0.5f && time < 0.92f && Rain.Now < 0.3f;
        /// <summary>Sets the time of day, used by the picture run.</summary>
        public void SetTime(float t) => time = t;
        public float Clock => time;
        /// <summary>The whole village as it is now.</summary>
        public SaveData Snapshot() { var d = V.Save(); d.time = time; return d; }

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
            hud.Toast(T("You got too cold. You woke up by the fire, your load is gone."));
        }

        // ---------- Speichern ----------
        /// <summary>Reads a save into a village, from the copy if the file itself is broken. Null if there is none.</summary>
        static SaveData ReadSave(int slot, Village v)
        {
            foreach (string path in new[] { PathOf(slot), PathOf(slot) + ".bak" })
            {
                if (!File.Exists(path)) continue;
                try { var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(path)); v.Load(d); return d; }
                catch (Exception e)
                {
                    // unlesbar: aufheben statt überschreiben
                    Debug.LogWarning("Save not readable: " + e.Message);
                    File.Copy(path, path + ".kaputt", true);
                }
            }
            return null;
        }

        /// <summary>The village of a slot for the menu, or null if the slot is empty.</summary>
        public Village Peek(int slot) { var v = new Village(V.B); return ReadSave(slot, v) == null ? null : v; }
        public static string WrittenAt(int slot) => T("Last saved: {0}", File.GetLastWriteTime(File.Exists(PathOf(slot)) ? PathOf(slot) : PathOf(slot) + ".bak").ToString(Lang.German ? "dd.MM.yyyy, HH:mm" : "d MMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture));

        /// <summary>First slot without a save, or -1.</summary>
        public static int FreeSlot() { for (int i = 0; i < Slots; i++) if (!File.Exists(PathOf(i)) && !File.Exists(PathOf(i) + ".bak")) return i; return -1; }

        /// <summary>Enters the village of a slot; an empty slot starts a new one.</summary>
        public void Play(int slot) { Options.I.slot = slot; Options.Save(); skipTitle = true; Reload(); }

        /// <summary>Clears a slot. The file is renamed, not deleted.</summary>
        public void Clear(int slot)
        {
            string path = PathOf(slot), old = Path.Combine(Folder, "alt_dorf" + (slot + 1) + "_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".json");
            if (File.Exists(path)) { File.Move(path, old); File.Delete(path + ".bak"); }   // die Kopie ist älter als die umbenannte Datei
            else if (File.Exists(path + ".bak")) File.Move(path + ".bak", old);
        }

        void Reload()
        {
            saveBlocked = true;   // sonst schreibt das alte Dorf beim Neuladen noch einmal
            Time.timeScale = 1;
            SceneManager.LoadScene(0);
        }

        public void Save()
        {
            if (saveBlocked || !started || V.Guest) return;
            try
            {
                File.WriteAllText(SavePath + ".neu", JsonUtility.ToJson(Snapshot()));
                if (File.Exists(SavePath)) File.Replace(SavePath + ".neu", SavePath, SavePath + ".bak"); else File.Move(SavePath + ".neu", SavePath);
                SaveNote = T("Saved at {0}", DateTime.Now.ToString("HH:mm"));
            }
            catch (Exception e) { Debug.LogWarning(e); hud.Toast(SaveNote = T("Saving failed: {0}", e.Message)); }
        }

        void OnApplicationQuit() { Save(); Options.Save(); }
    }
}
