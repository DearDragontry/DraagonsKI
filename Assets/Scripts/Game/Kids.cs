using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Villages.Lang;

namespace Villages
{
    /// <summary>
    /// The children of the village. By day they play tag between the houses and rest in between, at night and in the rain they are at home. Any player can
    /// join in: then they too are caught, and have to catch somebody. The host thinks for the children, the others only show them.
    /// </summary>
    public class Kids : MonoBehaviour
    {
        /// <summary>One child: a small villager without a name of their own.</summary>
        public class Kid : MonoBehaviour, IUse
        {
            internal Villager body; internal Vector3 goal, corner, seen; internal float speed, asked, phase, swing, joy; internal bool home; internal Kids all;
            public string Prompt => all.playing.Contains(V.me) ? null : Options.Hint(Act.Use, T("Play tag with the children"));
            public void Use(float dt) { if (Time.time < all.used) return; all.used = Time.time + 1.5f; V.Do(new Op { what = Deed.Tag, who = V.me, a = V.me }); }
            public void Help(float dt) { }
        }

        static Game G => Game.I;
        static Village V => Game.I.V;
        /// <summary>All children who have moved in.</summary>
        public readonly List<Kid> all = new List<Kid>();
        /// <summary>Which player or which child has to catch the others, -1 for none.</summary>
        public int Hero { get; private set; } = -1;
        public int It { get; private set; } = -1;
        readonly HashSet<int> playing = new HashSet<int>(); float still, round = 30, used, think; bool rest;
        const float Yard = 20;

        /// <summary>A player joins in, or the host says who has been caught: b is 0 when player a has to catch now, 1 when they have caught somebody, 2 when they left the game.</summary>
        public void Tagged(int who, int a, int b)
        {
            if (who >= 0) { playing.Add(who); if (!V.Guest) { rest = false; It = -1; Say(who, 0); } return; }
            if (b == 2) playing.Remove(a); else playing.Add(a);
            if (b == 0) Hero = a; else if (Hero == a) Hero = -1;
            if (a != V.me) return;
            G.hud.Toast(T(b == 0 ? "Tag! Now catch one of the children." : b == 1 ? "Caught! Now run!" : "The children play on without you.")); Sfx.Play(b == 1 ? "done" : "wood", 0.4f);
        }
        void Say(int hero, int what) { still = 1.6f; V.Do(new Op { what = Deed.Tag, who = -1, a = hero, b = what }); }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        void Update()
        {
            float dt = Time.deltaTime; if (dt == 0 || G.hud == null) return;
            while (all.Count < Mathf.Min(V.B.kidsMost, V.Population / V.B.kidsPer)) Born();
            if (!V.Guest) { if ((think -= dt) <= 0) { think = 0.2f; Think(0.2f); } foreach (var k in all) Go(k, dt); }
            foreach (var k in all) Show(k, dt);
        }

        void Born()
        {
            // the body hangs below the child: a villager alone would answer the player as a grown-up
            var k = new GameObject("Child").AddComponent<Kid>(); k.transform.SetParent(transform, false); k.transform.position = Villager.FreeSpot(); G.world.OnGround(k.transform);
            var body = Villager.Create(k.transform, k.transform.position, 400 + all.Count, null, true); body.enabled = false; body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.identity;
            var c = k.gameObject.AddComponent<CapsuleCollider>(); c.isTrigger = true; c.radius = 0.4f; c.height = 1.2f; c.center = new Vector3(0, 0.6f, 0);
            k.body = body; k.all = this; k.goal = k.corner = k.seen = k.transform.position; all.Add(k);
        }

        /// <summary>Five times a second: who has caught whom, and where does everybody want to go?</summary>
        void Think(float dt)
        {
            if (all.Count == 0) return;
            still -= dt; bool indoors = G.world.Night > 0.35f || Rain.Now > 0.3f;
            if (still <= 0) foreach (int hero in new List<int>(playing)) if (indoors || !(Player(hero) is Someone one) || !all.Exists(k => Flat(k.transform.position - one.at).magnitude < 30)) Say(hero, 2);
            if (playing.Count > 0) { round = 30; rest = false; } else if ((round -= dt) < 0) { rest = !rest; round = rest ? Random.Range(10, 20f) : Random.Range(30, 60f); It = -1; }
            if (indoors || rest || all.Count < 2 && playing.Count == 0) It = -1; else if (It < 0 && Hero < 0) It = Random.Range(0, all.Count);
            if (still <= 0 && !indoors) Catch();
            var hunter = It >= 0 ? all[It].transform.position : Player(Hero)?.at;
            for (int i = 0; i < all.Count; i++)
            {
                var k = all[i]; var p = k.transform.position; k.joy -= dt;
                if (indoors) { if (!k.home) { var door = Door(p); k.goal = door; k.home = Flat(door - p).magnitude < 1.2f; } continue; }
                k.home = false;
                if (rest) { if (G.Nearest(p, out float far) is Someone guest && far < 11) k.goal = far > 2.6f ? guest.at + Flat(p - guest.at).normalized * 2.2f : p; else if (Random.value < dt * 0.25f) k.goal = Villager.FreeSpot(); continue; }
                if (still > 0) { k.goal = p; continue; }
                if (i == It) { k.goal = Prey(p); continue; }
                if (hunter is Vector3 h && Flat(p - h).magnitude < 7) { if (Flat(k.goal - p).magnitude < 1.5f || Flat(k.goal - h).magnitude < Flat(p - h).magnitude) k.goal = Away(p, h); }
                else if (Flat(k.goal - p).magnitude < 0.6f && Random.value < dt * 0.5f) k.goal = Away(p, p);
            }
        }

        static Someone Player(int hero) => hero < 0 ? null : G.players.Find(o => o.hero == hero);
        /// <summary>The meadow around the fire, where everybody lives.</summary>
        static Vector3 Middle => new Vector3(0, 0, 8);

        void Catch()
        {
            if (Hero >= 0 && Player(Hero) is Someone me)
            {
                int near = all.FindIndex(k => !k.home && Flat(k.transform.position - me.at).magnitude < V.B.tagReach + 0.3f);
                if (near >= 0) { int who = Hero; It = near; all[near].joy = 1.6f; Say(who, 1); }
            }
            else if (It >= 0)
            {
                var p = all[It].transform.position; int prey = all.FindIndex(k => k != all[It] && Flat(k.transform.position - p).magnitude < V.B.tagReach * 0.7f);
                foreach (int hero in playing) if (Player(hero) is Someone one && Flat(one.at - p).magnitude < V.B.tagReach) { all[It].joy = 1.6f; It = -1; Say(hero, 0); return; }
                if (prey >= 0) { all[It].joy = 1.2f; It = prey; still = 1.6f; }
            }
        }

        /// <summary>Whom a child runs after: players who join in are the most fun.</summary>
        Vector3 Prey(Vector3 p)
        {
            var best = p; float least = float.MaxValue;
            foreach (var k in all) if (k != all[It]) { float d = Flat(k.transform.position - p).magnitude; if (d < least) { least = d; best = k.transform.position; } }
            foreach (int hero in playing) if (Player(hero) is Someone one) { float d = Flat(one.at - p).magnitude * 0.6f; if (d < least) { least = d; best = one.at; } }
            return best;
        }

        /// <summary>The best of a few places nearby: far from the hunter, not far from the village, never in a house.</summary>
        static Vector3 Away(Vector3 p, Vector3 hunter)
        {
            var best = p; float most = float.MinValue;
            for (int i = 0; i < 9; i++)
            {
                var c = Random.insideUnitCircle.normalized * Random.Range(4, 8f); var q = Flat(p) + new Vector3(c.x, 0, c.y); if (!V.paths.Open(q)) continue;
                float good = Flat(q - hunter).magnitude - 2 * Mathf.Max(0, Flat(q - Middle).magnitude - Yard); if (good > most) { most = good; best = q; }
            }
            return best;
        }

        static Vector3 Door(Vector3 p)
        {
            Site near = null; foreach (var s in V.sites) if (s.Complete && s.plan.villagers > 0 && (near == null || (s.plan.pos - p).sqrMagnitude < (near.plan.pos - p).sqrMagnitude)) near = s;
            return near == null ? p : near.plan.pos + Quaternion.Euler(0, near.plan.yaw, 0) * Vector3.forward * (near.plan.half.y + 0.8f);
        }

        void Go(Kid k, float dt)
        {
            var p = k.transform.position; float left = Flat(k.goal - p).magnitude;
            if (Time.time > k.asked) { k.asked = Time.time + 0.4f; var road = V.paths.Find(p, k.goal); k.corner = road.Count > 1 && Flat(road[0] - p).magnitude < 0.5f ? road[1] : road[0]; }
            float want = k.home || left < 0.3f ? 0 : V.B.kidRun * (rest ? 0.45f : It >= 0 && k == all[It] ? 1.12f : 1); k.speed = Mathf.MoveTowards(k.speed, want, dt * 14);
            var to = Flat(k.corner - p); if (k.speed > 0.05f && to.magnitude > 0.05f) { k.transform.position = p + to.normalized * Mathf.Min(k.speed * dt, to.magnitude); k.transform.rotation = Quaternion.Slerp(k.transform.rotation, Quaternion.LookRotation(to), dt * 9); G.world.OnGround(k.transform); }
            else if (rest && G.Nearest(p, out float far) is Someone one && far < 6) k.transform.rotation = Quaternion.Slerp(k.transform.rotation, Quaternion.LookRotation(Flat(one.at - p) + Vector3.forward * 0.001f), dt * 6);
        }

        static void Show(Kid k, float dt)
        {
            if (V.Guest) { k.transform.position = Vector3.Lerp(k.transform.position, k.seen, 1 - Mathf.Exp(-9 * dt)); k.joy -= dt; }
            if (k.gameObject.activeSelf == k.home) k.gameObject.SetActive(!k.home);
            if (k.home) return;
            k.swing = Mathf.MoveTowards(k.swing, Mathf.Clamp01(k.speed / 1.5f), dt * 6); k.phase += dt * (5 + 2.4f * k.speed) * k.swing;
            k.body.Wave(Mathf.Max(0, k.joy)); k.body.Pose(k.phase, k.swing, false, 0);
        }

        // ---------- for the other players ----------
        /// <summary>What the host tells the others about the children.</summary>
        public void Write(BinaryWriter w)
        {
            w.Write((byte)all.Count);
            foreach (var k in all) { var p = k.transform.position; w.Write((short)(p.x * 100)); w.Write((short)(p.y * 100)); w.Write((short)(p.z * 100)); w.Write((byte)(k.transform.eulerAngles.y / 360 * 255)); w.Write((byte)Mathf.Clamp(k.speed * 20, 0, 255)); w.Write((byte)((k.home ? 1 : 0) | (k.joy > 0 ? 2 : 0))); }
        }
        public void Read(BinaryReader r)
        {
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 100f; float yaw = r.ReadByte() / 255f * 360, speed = r.ReadByte() / 20f; int f = r.ReadByte();
                if (i >= all.Count) continue;
                var k = all[i]; k.seen = p; k.speed = speed; k.home = (f & 1) != 0; if ((f & 2) != 0 && k.joy <= 0) k.joy = 0.3f;
                k.transform.rotation = Quaternion.Slerp(k.transform.rotation, Quaternion.Euler(0, yaw, 0), 0.6f); if ((p - k.transform.position).sqrMagnitude > 60) k.transform.position = p;
            }
        }
    }
}
