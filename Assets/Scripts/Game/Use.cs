using System.Collections.Generic;
using UnityEngine;
using static Villages.Lang;

namespace Villages
{
    /// <summary>Something in the world the player can work on by holding a mouse button.</summary>
    public interface IUse
    {
        string Prompt { get; }
        /// <summary>What the player takes into the hand for it. Most things are done with bare hands.</summary>
        Gear Needs => Gear.None;
        void Use(float dt);
        void Help(float dt);
    }

    /// <summary>A log with two seats, by the fire or as a bench. Numbers as in Villager.SeatAt.</summary>
    public class Seat : MonoBehaviour, IUse
    {
        public int first;
        /// <summary>The free half that is closer to the player, or -1.</summary>
        int Spot()
        {
            int best = -1; float least = float.MaxValue;
            for (int n = first; n < first + 2; n++) if (Villager.Vacant(n) && Villager.SeatAt(n, out var at, out _)) { float d = (at - Game.I.player.transform.position).sqrMagnitude; if (d < least) { least = d; best = n; } }
            return best;
        }
        public string Prompt => Game.I.player.Sitting || Spot() < 0 ? null : Options.Hint(Act.Use, T("Sit down"));
        public void Use(float dt) { int n = Spot(); if (n >= 0) Game.I.player.Sit(n); }
        public void Help(float dt) { }
    }

    /// <summary>A tree: several blows fell it, later it grows back.</summary>
    public class Tree : MonoBehaviour, IUse
    {
        GameObject crown, stump; CapsuleCollider body;
        int hits; bool landed, gone; float swing, regrow, falling = -1; Vector3 fallAxis; Quaternion upright;

        public static Tree Create(Transform parent, string model, Vector3 pos, float yaw, float scale)
        {
            var t = new GameObject("Baum").AddComponent<Tree>();
            t.transform.SetParent(parent, false); t.transform.localPosition = pos;
            t.crown = Art.Make(model, t.transform, Vector3.zero, yaw, scale); t.upright = t.crown.transform.localRotation;
            var near = t.crown.GetComponent<MeshRenderer>(); var far = Art.Make(model + "_far", t.crown.transform, Vector3.zero).GetComponent<MeshRenderer>();
            foreach (var r in new[] { near, far }) r.SetShaderUserValue((uint)(pos.x * 97 + pos.z * 31 + 60000));   // every tree has its own tint, near and far the same
            var lod = t.crown.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(0.16f, new Renderer[] { near }), new LOD(0, new Renderer[] { far }) }); lod.RecalculateBounds();   // a third of the faces from about 40 m on
            t.stump = Art.Make("stump", t.transform, Vector3.zero, yaw); t.stump.SetActive(false);
            t.body = t.gameObject.AddComponent<CapsuleCollider>(); t.body.radius = 0.45f; t.body.height = 5; t.body.center = new Vector3(0, 2.4f, 0);
            t.enabled = false;
            return t;
        }

        public bool Standing => !gone && falling < 0 && regrow <= 0;
        /// <summary>Takes it away for good, because something is built here.</summary>
        public void Clear() { gone = true; gameObject.SetActive(false); }
        public Gear Needs => Game.I.V.Room > 0 ? Gear.Axe : Gear.None;
        public string Prompt => !Standing ? null : Game.I.V.Room > 0 ? Options.Hint(Act.Use, T("Fell the tree (hold)")) : Player.Full;

        public void Use(float dt)
        {
            var v = Game.I.V;
            if (!Standing || v.Room <= 0) return;
            swing += dt * v.GatherSpeed;
            Game.I.player.Swing(swing / v.B.chopSeconds);
            if (swing < v.B.chopSeconds) return;
            swing = 0; hits++;
            Sfx.Play("chop"); Pop.Play(crown);
            var me = Game.I.player.transform.position; Fx.Work(Item.Log, transform.position + (me - transform.position).normalized * 0.35f + Vector3.up * 1.1f, me); Fx.Leaves(transform.position + Vector3.up * 3.5f, 1.2f, 4);
            if (hits < v.B.chopHits) return;
            v.Gather(Item.Log, v.B.logsPerTree);
            Game.I.world.Fell(this, v.me, Game.I.player.transform.right);
        }
        public void Help(float dt) { }

        public void Fell(Vector3 axis)
        {
            if (!Standing) return;
            hits = 0; falling = 0; landed = false; fallAxis = axis; regrow = Game.I.V.B.treeRegrowSeconds; enabled = true; body.enabled = false;
            stump.SetActive(true);
            Sfx.At("creak", transform.position + Vector3.up, 0.8f); Fx.Leaves(transform.position + Vector3.up * 3.5f, 1.6f, 26);
        }

        void Update()
        {
            if (falling >= 0)
            {
                falling += Time.deltaTime / 1.1f;
                crown.transform.RotateAround(transform.position, fallAxis, 85 * (Curve(falling) - Curve(falling - Time.deltaTime / 1.1f)));
                if (falling >= 1 && !landed) { landed = true; Sfx.At("fall", transform.position); Fx.Landed(transform.position, Quaternion.AngleAxis(90, fallAxis) * Vector3.up); }
                if (falling >= 1.3f) { falling = -1; crown.SetActive(false); }
                return;
            }
            regrow -= Time.deltaTime;
            if (regrow > 0) return;
            crown.transform.localPosition = Vector3.zero; crown.transform.localRotation = upright;
            crown.SetActive(true); Pop.Play(crown); stump.SetActive(false); body.enabled = true; enabled = false;
        }
        static float Curve(float t) { t = Mathf.Clamp01(t); return t * t; }
    }

    /// <summary>Hazel, reeds, stones or the clay pit: gives one raw good at a time and never runs out.</summary>
    public class Gather : MonoBehaviour, IUse
    {
        public Item item; public string verb;
        float t;
        public Gear Needs => Game.I.V.Room > 0 ? Names.ToolFor(item) : Gear.None;
        public string Prompt => Game.I.V.Room > 0 ? Options.Hint(Act.Use, T("{0} (hold)", T(verb))) : Player.Full;
        public void Use(float dt)
        {
            var v = Game.I.V;
            if (v.Room <= 0) return;
            t += dt * v.GatherSpeed;
            Game.I.player.Swing(t / v.B.gatherSeconds);
            if (t < v.B.gatherSeconds) return;
            t = 0;
            v.Gather(item, 1);
            Sfx.Play(item == Item.Clay ? "soft" : item is Item.Stone or Item.Ore ? "stone" : "cut"); Pop.Play(gameObject);
            var me = Game.I.player.transform.position; Fx.Work(item, Vector3.Lerp(transform.position, me, 0.35f) + Vector3.up * (item is Item.Clay or Item.Stone or Item.Ore ? 0.2f : 0.8f), me);
            if (item == Item.Reed) Fx.Splash(transform.position);
        }
        public void Help(float dt) { }
    }

    /// <summary>A workplace in the world. Shows every piece that lies on it.</summary>
    public class StationView : MonoBehaviour, IUse
    {
        Station s; float t, sound, helped;
        readonly List<GameObject> shown = new List<GameObject>();
        int shownWork = -1, shownReady = -1;
        static readonly string[] Verbs = { "Split logs", "Tread clay with straw", "Turn the reed", "Shape and fire tiles", "Smelt ore" };
        string verb;

        public static StationView Create(Transform parent, string model, Vector3 pos, Station s)
        {
            var v = Art.Firm(Art.Make(model, parent, pos)).AddComponent<StationView>();
            v.s = s;
            v.verb = s.product == Item.Metal ? Verbs[4] : s.product == Item.Tile ? Verbs[3] : s.raw == Item.Log ? Verbs[0] : s.raw == Item.Clay ? Verbs[1] : Verbs[2];
            var c = v.gameObject.AddComponent<BoxCollider>(); c.isTrigger = true; c.size = new Vector3(3.2f, 2.2f, 2.8f); c.center = new Vector3(0, 1, 0);
            if (s.raw == Item.Reed) { var full = v.gameObject.AddComponent<BoxCollider>(); full.size = new Vector3(3.5f, 1.9f, 1); full.center = new Vector3(0.1f, 0.95f, 0.05f); }   // the bundles hang between the thin poles
            return v;
        }

        public Gear Needs => s.raw == Item.Log && s.data.working.Count > 0 ? Gear.Axe : Gear.None;
        public string Prompt
        {
            get
            {
                var v = Game.I.V;
                string state = s.data.working.Count > 0 ? "\n" + Options.Hint(Act.Help, T("{0} (hold)", T(verb))) + " · " + Mathf.RoundToInt(Best() * 100) + " %" : "";
                if (v.carry[(int)s.raw] > 0 && s.Free > 0) return Options.Hint(Act.Use, T("Put down: {0}", Names.Of(s.raw))) + state;
                if (s.data.ready > 0) return (v.Room > 0 ? Options.Hint(Act.Use, T("Take: {0} ({1})", Names.Of(s.product), s.data.ready)) : Player.Full) + state;
                return (s.data.working.Count > 0 ? T("{0}: in the making", Names.Of(s.product)) : T("{0} becomes {1} here", Names.Of(s.raw), Names.Of(s.product))) + state;
            }
        }

        float Best() { float b = 0; foreach (float w in s.data.working) b = Mathf.Max(b, w); return b; }

        public void Use(float dt)
        {
            t -= dt;
            if (t > 0) return;
            var v = Game.I.V;
            if (v.carry[(int)s.raw] > 0 && s.Free > 0) s.Put(v.me);
            else if (v.Room > 0 && s.data.ready > 0) s.Take(v.me);
            else return;
            t = 0.15f;
            Sfx.Play("soft");
        }

        public void Help(float dt)
        {
            if (s.data.working.Count == 0) return;
            helped += dt; sound -= dt;
            if (helped > 0.2f) { Game.I.V.Do(new Op { what = Deed.Help, who = Game.I.V.me, a = System.Array.IndexOf(Game.I.V.stations, s), x = helped * (Game.I.V.B.helpFactor - 1) }); helped = 0; }
            if (sound > 0) return;
            sound = 0.45f; Game.I.player.Swing(1);
            Sfx.Play(s.raw == Item.Log ? "chop" : s.raw == Item.Ore ? "stone" : "soft", 0.7f); Pop.Play(gameObject);
            var at = transform.position + Vector3.up * 0.7f; Fx.Work(s.raw, at, Game.I.player.transform.position, 0.7f);
            if (s.raw == Item.Clay) Fx.Burst(Fx.Kind.Straw, at, 7, Art.Col("wheat"), Art.Col("thatch"), 0.4f, Vector3.up * 1.6f, 0.8f, 0.14f, 0.28f, 1);
        }

        void Update()
        {
            if (shownWork == s.data.working.Count && shownReady == s.data.ready) return;
            shownWork = s.data.working.Count; shownReady = s.data.ready;
            foreach (var g in shown) Destroy(g);
            shown.Clear();
            for (int i = 0; i < shownWork; i++) Show(s.raw, i, false);
            for (int i = 0; i < shownReady; i++) Show(s.product, i, true);
        }

        void Show(Item item, int i, bool ready)
        {
            Vector3 p; var rot = Quaternion.identity;
            if (s.raw == Item.Log) p = ready ? new Vector3(1.9f + (i % 4) * 0.2f, 0.1f + i / 4 * 0.18f, -0.4f) : new Vector3(-1.9f + (i % 4) * 0.24f, 0.12f + i / 4 * 0.22f, 0);
            else if (s.product == Item.Metal) p = ready ? new Vector3(0.62f + (i % 4) * 0.26f, 0.6f + i / 4 * 0.12f, 0) : new Vector3(-1.5f + (i % 4) * 0.42f, 0.1f + i / 4 * 0.2f, 1.05f);
            else if (s.product == Item.Tile) p = ready ? new Vector3(-0.85f + (i % 5) * 0.42f, 0.2f + i / 5 % 2 * 0.36f, -1 + i / 10 * 0.2f) : new Vector3(-0.75f + (i % 4) * 0.5f, 0.92f + i / 4 * 0.2f, 0.1f);
            else if (s.raw == Item.Clay) p = ready ? new Vector3(-0.9f + (i % 4) * 0.55f, 0.22f + i / 4 * 0.3f, -1.75f) : Quaternion.Euler(0, i * 47, 0) * new Vector3(0, 0.25f, 0.35f + 0.06f * (i % 6));
            else { p = new Vector3(-1.1f + (i % 8) * 0.3f, ready ? 1.4f : 0.85f, i / 8 * 0.25f); rot = Quaternion.Euler(80, 0, 0); }
            shown.Add(Art.Make(Names.Model(item), transform, p, rot, Vector3.one));
        }
    }

    /// <summary>A heap of goods on the ground: long ones stacked, the others in front of them.</summary>
    public class HeapView : MonoBehaviour, IUse
    {
        const int Most = 12; const float Flight = 0.45f;   // pieces that are shown of each sort, seconds in the air
        Heap h; float wait; readonly int[] seen = new int[Village.Goods];
        readonly List<GameObject> shown = new List<GameObject>(); readonly List<(Transform piece, Vector3 from, Vector3 to, Quaternion rot, float start)> flying = new List<(Transform, Vector3, Vector3, Quaternion, float)>();

        public static HeapView Create(Transform parent, Heap h)
        {
            var v = new GameObject("Heap").AddComponent<HeapView>(); v.h = h; v.transform.SetParent(parent, false);
            v.transform.SetPositionAndRotation(h.Place, Quaternion.Euler(0, h.id * 47, 0)); Game.I.world.OnGround(v.transform);
            var c = v.gameObject.AddComponent<BoxCollider>(); c.isTrigger = true; c.size = new Vector3(1.6f, 0.9f, 1.9f); c.center = new Vector3(0, 0.35f, 0.25f);
            return v;
        }

        public string Prompt
        {
            get
            {
                if (Game.I.V.Room <= 0) return Player.Full;
                var words = new List<string>(); for (int i = 0; i < h.goods.Length; i++) if (h.goods[i] > 0) words.Add(Names.Of((Item)i) + " × " + h.goods[i]);
                return Options.Hint(Act.Use, T("Pick up: {0}", string.Join(", ", words)));
            }
        }
        public void Use(float dt)
        {
            if (Time.time < wait || Game.I.V.Room <= 0) return;
            wait = Time.time + 0.4f; Game.I.V.Lift(h);
        }
        public void Help(float dt) { }

        /// <summary>Shows what lies here now. What is new flies in from a place, if one is given.</summary>
        public void Show(Vector3? from = null)
        {
            foreach (var g in shown) Destroy(g);
            shown.Clear(); flying.Clear(); int logs = 0, lumps = 0;
            for (int i = 0; i < seen.Length; i++)
            {
                bool lump = (Item)i is Item.Clay or Item.Daub or Item.Stone or Item.Tile or Item.Ore or Item.Metal;
                for (int k = 0; k < h.goods[i] && (lump ? lumps : logs) < Most; k++)
                {
                    int n = lump ? lumps++ : logs++; var p = lump ? new Vector3((n % 3 - 1) * 0.46f + n / 3 * 0.05f, 0.12f + n / 3 * 0.27f, 0.85f) : new Vector3((n % 4 - 1.5f) * 0.25f + n / 4 % 2 * 0.1f, 0.1f + n / 4 * 0.2f, 0);
                    var rot = Quaternion.Euler(0, (n * 37 % 17 - 8) * (lump ? 3 : 1), 0); var g = Art.Make(Names.Model((Item)i), transform, p, rot, Vector3.one); shown.Add(g);
                    if (k < seen[i] || from == null) continue;
                    var start = transform.InverseTransformPoint(from.Value); g.transform.localPosition = start; flying.Add((g.transform, start, p, rot, Time.time + flying.Count * 0.03f));
                }
                seen[i] = h.goods[i];
            }
            enabled = flying.Count > 0;
        }

        void Update()
        {
            bool all = true;
            foreach (var (piece, from, to, rot, start) in flying)
            {
                float t = Mathf.Clamp01((Time.time - start) / Flight); all &= t == 1;
                piece.localPosition = Vector3.Lerp(from, to, t) + Vector3.up * (0.6f * Mathf.Sin(t * Mathf.PI)); piece.localRotation = rot * Quaternion.Euler((1 - t) * 150, 0, 0);
            }
            if (!all) return;
            for (int i = 0; i < seen.Length; i++) if (seen[i] > 0) { Sfx.At(Names.Sound((Item)i), transform.position, 0.7f); break; }
            enabled = false;
        }
    }

    /// <summary>How much room an animal takes, so that nobody walks through it: a capsule along its body.</summary>
    public class Bulk : MonoBehaviour
    {
        static readonly List<Bulk> all = new List<Bulk>(); static int seen;
        float half, wide, high; Vector3 at, along;

        /// <summary>Half its length without the round ends, half its width, and its height, in metres.</summary>
        public static void Give(GameObject beast, float half, float wide, float high) { var b = beast.AddComponent<Bulk>(); float s = beast.transform.localScale.y; b.half = half * s; b.wide = wide * s; b.high = high * s; }
        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>The way out of all animals for somebody as wide as radius at a place. Zero where there is room.</summary>
        public static Vector3 Out(Vector3 p, float radius, GameObject but = null)
        {
            if (seen != Time.frameCount) { seen = Time.frameCount; foreach (var b in all) { b.at = b.transform.position; b.along = b.transform.forward; b.along.y = 0; b.along.Normalize(); } }
            var sum = Vector3.zero;
            foreach (var b in all)
            {
                float x = p.x - b.at.x, z = p.z - b.at.z; if (x * x + z * z > 4 || p.y > b.at.y + b.high || p.y < b.at.y - 1 || b.gameObject == but) continue;
                var d = new Vector3(x, 0, z); d -= b.along * Mathf.Clamp(Vector3.Dot(d, b.along), -b.half, b.half); float far = d.magnitude, room = radius + b.wide;
                if (far < room) sum += (far > 0.001f ? d / far : new Vector3(b.along.z, 0, -b.along.x)) * (room - far);
            }
            return sum;
        }

        /// <summary>True when an animal that goes this way would walk into another one or into a player.</summary>
        public static bool Bars(Vector3 next, Vector3 way, float radius, GameObject self)
        {
            if (Vector3.Dot(Out(next, radius, self), way) < 0) return true;
            foreach (var one in Game.I.players) { var d = one.at - next; d.y = 0; if (d.magnitude < radius + 0.35f && Vector3.Dot(d, way) > 0) return true; }
            return false;
        }
    }

    /// <summary>A goat or a hen that strolls around its home.</summary>
    public class Roamer : MonoBehaviour
    {
        Vector3 home, target; float radius, wait, swing, bow, own; bool hen; Transform head; Transform[] legs;
        public static Roamer Hen(Transform parent, Vector3 home, float radius)
        {
            var c = Random.insideUnitCircle * radius;
            var r = Art.Make("hen", parent, home + new Vector3(c.x, 0, c.y), Random.Range(0, 360), Random.Range(0.85f, 1.1f)).AddComponent<Roamer>();
            r.hen = true; r.head = Art.Make("hen_head", r.transform, new Vector3(0, 0.42f, 0.19f)).transform;
            r.legs = new[] { Art.Make("hen_leg", r.transform, new Vector3(-0.05f, 0.2f, 0)).transform, Art.Make("hen_leg", r.transform, new Vector3(0.05f, 0.2f, 0)).transform };
            Bulk.Give(r.gameObject, 0.1f, 0.15f, 0.6f); return r.Begin(home, radius);
        }

        /// <summary>Gives it another home. It walks there, or stands there at once.</summary>
        public void Move(Vector3 to, float within, bool now)
        {
            penned = true;
            home = to; radius = within; target = Somewhere(); wait = 0;
            if (now) { transform.localPosition = target; Game.I.world.OnGround(transform); }
        }

        /// <summary>A place near home where nothing is built, or home itself.</summary>
        Vector3 Somewhere() { for (int i = 0; i < 8; i++) { var c = Random.insideUnitCircle * radius; var p = home + new Vector3(c.x, 0, c.y); if (penned || Game.I.V.paths.Open(p)) return p; } return home; }
        bool penned;

        Roamer Begin(Vector3 to, float within) { own = Random.Range(0, 100f); home = to; radius = within; target = transform.localPosition; wait = Random.Range(0, 6f); return this; }

        public static Roamer Create(Transform parent, Vector3 home, float radius)
        {
            var c = Random.insideUnitCircle * radius;
            var r = Art.Make("goat", parent, home + new Vector3(c.x, 0, c.y), Random.Range(0, 360)).AddComponent<Roamer>();
            r.head = Art.Make("g_head", r.transform, new Vector3(0, 0.76f, 0.34f)).transform;
            r.legs = new Transform[4]; for (int i = 0; i < 4; i++) r.legs[i] = Art.Make("g_leg", r.transform, new Vector3(i % 2 * 0.22f - 0.11f, 0.5f, i / 2 * 0.52f - 0.3f)).transform;
            string coat = new[] { "white_fur", "white_fur", "stone_fur", "hide_fur", "oakDark_fur", "cut_fur" }[Random.Range(0, 6)];
            Art.Dye(r.gameObject, name => name == "white_fur" ? coat : name);
            Bulk.Give(r.gameObject, 0.42f, 0.24f, 1); return r.Begin(home, radius);
        }
        void Update()
        {
            wait -= Time.deltaTime;
            swing = Mathf.MoveTowards(swing, wait > 0 ? 0 : 1, Time.deltaTime * 4);
            for (int i = 0; i < legs.Length; i++) legs[i].localRotation = Quaternion.Euler((i == 0 || i == 3 ? 24 : -24) * swing * Mathf.Sin(Time.time * (hen ? 13 : 6) + own), 0, 0);
            // grazes while it stands, now and then it looks up
            bow = Mathf.MoveTowards(bow, wait > 0.8f && Mathf.PerlinNoise(Time.time * 0.25f, own) < 0.6f ? 1 : 0, Time.deltaTime * 1.6f);
            head.localRotation = Quaternion.Euler(Mathf.SmoothStep(0, 78, bow) + bow * 4 * Mathf.Sin(Time.time * 5 + own), 30 * (1 - bow) * (1 - swing) * (Mathf.PerlinNoise(own, Time.time * 0.3f) - 0.5f), 0);
            var apart = Bulk.Out(transform.position, hen ? 0.15f : 0.4f, gameObject); if (apart != Vector3.zero) transform.position += Vector3.ClampMagnitude(apart, 0.4f * Time.deltaTime);   // two that started in the same spot part
            if (wait > 0) return;
            var d = target - transform.localPosition; d.y = 0;
            if (d.magnitude < 0.1f) { target = Somewhere(); wait = Random.Range(2, 9f); if (!hen && Random.value < 0.2f) Sfx.At("goat", transform.position, 0.5f); return; }
            var next = transform.position + d.normalized * Mathf.Min((hen ? 0.45f : 0.7f) * Time.deltaTime, d.magnitude);
            if (Bulk.Bars(next, d, hen ? 0.2f : 0.4f, gameObject)) { target = Somewhere(); wait = Random.Range(0.5f, 2); return; }   // somebody stands there
            transform.position = next;
            Game.I.world.OnGround(transform);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.LookRotation(d), Time.deltaTime * 4);
        }
    }

    /// <summary>A finished house, as long as it can get another loft room.</summary>
    public class Loft : MonoBehaviour, IUse
    {
        Site s; float held;
        static Village V => Game.I.V;
        public static void Create(GameObject go, Site s) => go.AddComponent<Loft>().s = s;
        public string Prompt
        {
            get
            {
                if (!(V.NextLoft(s) is Plan next)) return null;
                string what = T("{0} for one more villager: {1} shells", T(next.name), V.B.loftShells[next.stage - 1]);
                return V.Refuses(next) == null ? Options.Hint(Act.Use, T("{0} (hold)", what)) : what;
            }
        }
        /// <summary>Nobody spends shells by a stray click.</summary>
        public void Use(float dt)
        {
            held = Time.time - last < 0.2f ? held + dt : 0; last = Time.time;
            if (held < 0.7f || !V.Extend(s)) return;
            held = 0; Sfx.Play("wood"); Game.I.hud.Banner(T("Loft room planned"), T("Bring what it needs, or let the villagers do it."));
        }
        float last;
        public void Help(float dt) { }
    }

    /// <summary>A finished field: the wheat grows, ripe it can be reaped.</summary>
    public class Crop : MonoBehaviour, IUse
    {
        Site s; readonly List<Transform> plants = new List<Transform>(); float t; int shown = -1;
        static Village V => Game.I.V;
        public static void Create(GameObject go, Site s, IEnumerable<GameObject> plants) { var c = go.AddComponent<Crop>(); c.s = s; foreach (var p in plants) c.plants.Add(p.transform); }
        public Gear Needs => V.Ripe(s) > 0 && V.Room > 0 ? Names.ToolFor(Item.Grain) : Gear.None;
        public string Prompt => V.Ripe(s) == 0 ? T("The wheat is growing: {0} %", Mathf.FloorToInt(s.grown * 100)) : V.Room > 0 ? Options.Hint(Act.Use, T("{0} (hold)", T("Reap wheat"))) : Player.Full;
        public void Use(float dt)
        {
            if (V.Ripe(s) == 0 || V.Room <= 0) return;
            t += dt * V.GatherSpeed; Game.I.player.Swing(t / V.B.gatherSeconds);
            if (t < V.B.gatherSeconds) return;
            t = 0; V.Reap(s, 1, V.me); Sfx.Play("cut");
            var me = Game.I.player.transform; Fx.Work(Item.Grain, me.position + me.forward + Vector3.up * 0.8f, me.position);
        }
        public void Help(float dt) { }

        void Update()
        {
            int ripe = V.Ripe(s), now = ripe > 0 ? 100 + ripe : Mathf.FloorToInt(s.grown * 50); if (now == shown) return;
            bool turned = shown < 0 || shown >= 100 != ripe > 0; shown = now;
            for (int i = 0; i < plants.Count; i++)
            {
                plants[i].gameObject.SetActive(ripe == 0 || i * V.B.fieldGrain < ripe * plants.Count); plants[i].localScale = new Vector3(1, Mathf.Lerp(0.15f, 1, s.grown), 1);
                if (turned) Art.Dye(plants[i].gameObject, _ => ripe > 0 ? "wheat_wheat" : "leafLight_wheat");
            }
        }
    }

    /// <summary>A finished oven: takes grain and bakes bread for the store.</summary>
    public class Bakery : MonoBehaviour, IUse
    {
        Site s; float t;
        static Village V => Game.I.V;
        public static void Create(GameObject go, Site s) => go.AddComponent<Bakery>().s = s;
        static int Mine => V.carry[(int)Item.Grain];
        public string Prompt => (Mine > 0 && V.OvenRoom(s) > 0 ? Options.Hint(Act.Use, T("Put down: {0}", Names.Of(Item.Grain))) : s.grain >= V.B.loafGrain ? T("Bread is baking: {0} %", Mathf.FloorToInt(s.baked * 100)) : T("The oven needs grain from a field")) + "\n" + T("Bread in the store: {0}", V.Bread);
        public void Use(float dt)
        {
            t -= dt; if (t > 0 || Mine == 0 || V.OvenRoom(s) == 0) return;
            t = 0.15f; V.Stoke(s, 1, V.me); Sfx.Play("soft");
        }
        public void Help(float dt) { }
    }

    /// <summary>Names and hand models of the goods.</summary>
    public static class Names
    {
        static readonly string[] names = { "Log", "Post", "Rods", "Clay", "Daub", "Reed", "Thatch", "Stone", "Roof tile", "Grain", "Ore", "Metal" };
        /// <summary>The tool for getting a raw good.</summary>
        public static Gear ToolFor(Item raw) => raw switch { Item.Log => Gear.Axe, Item.Rods => Gear.Knife, Item.Reed or Item.Grain => Gear.Sickle, Item.Clay => Gear.Spade, Item.Stone or Item.Ore => Gear.Pick, _ => Gear.None };
        static readonly string[] models = { "i_log", "i_post", "i_rods", "i_clay", "i_daub", "i_reed", "i_thatch", "i_stone", "i_tile", "i_grain", "i_ore", "i_metal" };
        public static string Of(Item i) => T(names[(int)i]);
        public static string Model(Item i) => models[(int)i];
        /// <summary>The noise it makes when it is set into a building.</summary>
        public static string Sound(Item i) => i is Item.Log or Item.Post or Item.Rods ? "wood" : i is Item.Stone or Item.Tile or Item.Ore or Item.Metal ? "stone" : "soft";
    }
}
