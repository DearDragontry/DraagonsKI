using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Villages.Lang;

namespace Villages
{
    /// <summary>Playing together: opens the own village or visits another one, keeps the line while scenes change, and gives the other players a body.</summary>
    public class Friends : MonoBehaviour
    {
        /// <summary>The players of this village while it is open to friends or belongs to one, or null.</summary>
        public static Party Now { get; private set; }
        /// <summary>What happened last, for the page "Play together".</summary>
        public static string Note { get; private set; } = "";
        public static bool Live => Now != null;
        /// <summary>True while a guest waits to be let in.</summary>
        public static bool Knocking => Now != null && !Now.Host && !Now.Inside;
        static (int seat, SaveData save)? arrived;

        const float Beat = 0.1f;
        float wait; static bool odd;
        class Body { public Villager who; public int look; public float swing, phase, blow, wave, sit; }
        readonly Dictionary<Someone, Body> bodies = new Dictionary<Someone, Body>();
        static Game G => Game.I;

        static string Id => Steam.Ready ? Steam.Id : Options.I.id;
        static string Name => Options.I.name != "" ? Options.I.name : Steam.Name;

        // ---------- open, visit, leave ----------
        /// <summary>Lets friends into this village, through Steam or by address.</summary>
        public static void Open(bool steam)
        {
            Leave();
            try { Now = new Party(steam ? Steam.Open() : new DirectLink(DirectLink.Port, ShotRun.Requested), Id, Name) { Pack = () => JsonUtility.ToJson(G.Snapshot()) }; }
            catch (System.Exception e) { Debug.LogWarning(e); Note = T("The village could not be opened"); return; }
            Wire(); Now.Enter(G.V); Note = "";
        }

        public static void Visit(string address) => Knock(() => new DirectLink(address.Trim(), DirectLink.Port));
#if UNITY_STANDALONE_WIN
        static Friends() => Steam.Called += host => { if (host == 0) Say(T("Nobody answers there")); else Knock(() => new SteamLink(host), false); };
#endif
        static void Knock(System.Func<Link> way, bool leave = true)
        {
            if (leave) Leave(); else { Now?.Dispose(); Now = null; }
            try { Now = new Party(way(), Id, Name) { Welcomed = (seat, save) => { arrived = (seat, JsonUtility.FromJson<SaveData>(save)); G.Travel(); } }; Wire(); Say(T("Knocking at your friend's village …")); }
            catch (System.Exception e) { Debug.LogWarning(e); Say(T("Nobody answers there")); }
        }

        static void Say(string text) { Note = text; if (G != null && G.hud != null) G.hud.Refresh(); }

        static void Wire()
        {
            Application.runInBackground = true;
            Now.Came = one => { G.hud.Toast(T("{0} has come into the village", G.NameOf(one))); G.hud.Refresh(); };
            Now.Went = one => { G.hud.Toast(T("{0} has left the village", G.NameOf(one))); G.hud.Refresh(); };
            Now.Lost = why => { bool inside = Now.Inside; Now = null; Steam.Close(); Say(T(why)); if (inside) G.ToTitle(Page.Friends); };
            Now.Tell = Tell; Now.Hear = Hear;
        }

        /// <summary>Closes the village to friends, or goes home.</summary>
        public static void Leave()
        {
            bool guest = Now != null && !Now.Host && Now.Inside;
            Now?.Dispose(); Now = null; Steam.Close(); Note = "";
            if (guest) G.ToTitle(Page.Friends);
        }

        /// <summary>The village a guest was let into, once, for building the scene. Null when the own village is meant.</summary>
        public static SaveData Arrive(out int seat) { seat = arrived?.seat ?? 0; var save = arrived?.save; arrived = null; return save; }

        // ---------- what moves ----------
        /// <summary>Players that nobody plays: the trailer moves them, see Film.</summary>
        public static readonly List<Someone> Cast = new List<Someone>();
        static void Tell(BinaryWriter w)
        {
            w.Write(G.Clock); w.Write(odd);
            if (odd) { w.Write((byte)G.world.wild.Count); foreach (var a in G.world.wild) a.Write(w); G.kids.Write(w); return; }
            w.Write((byte)G.villagers.Count); foreach (var v in G.villagers) { w.Write((short)v.person.n); v.Write(w); }
        }

        static void Hear(BinaryReader r)
        {
            float time = r.ReadSingle(); if (Mathf.Abs(time - G.Clock) > 0.002f) G.SetTime(time);
            bool animals = r.ReadBoolean(); int n = r.ReadByte();
            if (animals) { for (int i = 0; i < n && i < G.world.wild.Count; i++) G.world.wild[i].Read(r); G.kids.Read(r); return; }
            for (int i = 0; i < n; i++) { int who = r.ReadInt16(); var v = G.villagers.Find(x => x.person.n == who); if (v != null) v.Read(r); else r.ReadBytes(Villager.Bytes); }
        }

        void Update()
        {
            Steam.Tick(); Now?.Pump();
            if (G == null || G.V == null) return;
            var all = G.players; if (all.Count > 1) all.RemoveRange(1, all.Count - 1);
            if (Now != null && Now.Inside)
            {
                if (Time.timeScale == 0) Time.timeScale = 1;   // nobody can stop the time for the others
                all.AddRange(Now.others);
                if ((wait -= Time.unscaledDeltaTime) <= 0) { wait = Beat; odd = !odd; Now.Share(all[0]); }
            }
            all.AddRange(Cast);
            foreach (var one in all) if (one != all[0]) Move(one);
            foreach (var gone in new List<Someone>(bodies.Keys)) if (!all.Contains(gone)) { Destroy(bodies[gone].who.gameObject); bodies.Remove(gone); }
        }

        /// <summary>What the players wear, by their seat, so that nobody takes them for villagers.</summary>
        public static readonly string[] Colours = { "red", "water", "wheat", "leafLight" };

        /// <summary>Shows another player as one of the people of the village, walking, carrying and working.</summary>
        void Move(Someone one)
        {
            float dt = Time.deltaTime;
            if (bodies.TryGetValue(one, out var b) && b.look != one.look) { Destroy(b.who.gameObject); bodies.Remove(one); b = null; }
            if (b == null) { bodies[one] = b = new Body { look = one.look, who = Villager.Create(G.world.transform, one.at, one.look > 0 ? 200 + Mathf.Min(one.look, Options.Looks.Length - 1) : 201 + one.hero * 3, Colours[one.hero % 4] + "_linen") }; b.who.enabled = false; }
            var t = b.who.transform; var to = one.at + one.speed * Beat;
            t.position = (t.position - to).sqrMagnitude > 60 ? to : Vector3.Lerp(t.position, to, 1 - Mathf.Exp(-11 * dt));
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0, one.yaw, 0), 1 - Mathf.Exp(-12 * dt));
            float pace = new Vector2(one.speed.x, one.speed.z).magnitude; b.swing = Mathf.MoveTowards(b.swing, Mathf.Clamp01(pace / 2.5f), dt * 5); b.phase += dt * (5 + 1.6f * pace) * b.swing;
            b.sit = Mathf.MoveTowards(b.sit, one.sits ? 1 : 0, dt * 2); b.who.Seated(b.sit); if (b.sit > 0) Lower(t, b.sit);
            b.wave -= dt; b.who.Wave(Mathf.Max(0, b.wave));
            b.blow = Mathf.MoveTowards(b.blow, one.works ? 1 : 0, dt * 6); b.who.Load(one.item, Mathf.Min(one.count, 3));
            b.who.Pose(b.phase, b.swing, one.count > 0, b.blow > 0.1f ? (-70 + 45 * Mathf.Sin(Time.time * 9 + one.hero * 1.7f)) * b.blow : 0); b.who.Tool(b.blow > 0.1f);
        }

        static void Lower(Transform t, float sit) { var p = t.position; p.y = G.world.Floor(p) - Villager.Low * sit; t.position = p; }

        /// <summary>Another player waves.</summary>
        public void Wave(Someone one) { if (bodies.TryGetValue(one, out var b)) b.wave = 1.8f; }

        void OnApplicationQuit() { Now?.Dispose(); Now = null; Steam.End(); }
    }
}
