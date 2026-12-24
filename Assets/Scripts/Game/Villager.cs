using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>A villager who runs one whole chain: gather, process, carry, build. Without a task they stroll.</summary>
    public class Villager : MonoBehaviour
    {
        public int job = -1;
        public float Size { get; private set; }
        public bool Sitting => sit > 0;
        Transform[] limbs, joints; Renderer[] near, far; Renderer body, face, lap; Vector3 at; float posed; bool whole; Transform head; GameObject held; public bool Carries(Renderer r) => held != null && r.transform.IsChildOf(held.transform);
        float swing, own, blow; bool walking;
        Item item; int count;

        const float Neck = 1.36f;
        static Village V => Game.I.V;
        /// <summary>Who sits where on the logs by the fire, two on each.</summary>
        static readonly Villager[] seats = new Villager[6];
        int seat = -1; float sit;
        static bool Blocked(Vector3 p) => Plans.FirePlace.Exists(o => o.Covers(p)) || V.sites.Exists(s => s.DoneCount > 0 && s.plan.Covers(p));
        float Pace => V.VillagerPace;

        /// <summary>The villager with number n of the village. The number decides how they look, so everybody is the same again after loading.</summary>
        public static Villager Create(Transform parent, Vector3 pos, int n)
        {
            var luck = new System.Random(n * 7919 + 17); string Pick(params string[] from) => from[luck.Next(from.Length)];
            bool woman = n % 2 == 0, old = n % 5 == 3;
            float size = (woman ? 0.94f : 1) * (old ? 0.96f : 1) * (0.95f + 0.1f * (float)luck.NextDouble());
            string dress = woman ? Pick("v_dress", "v_dress", "v_body") : Pick("v_body", "v_vest"), face = "v_head";
            face += "+" + (woman ? Pick("h_long", "h_bun", "h_braids") : old ? "h_bald" : Pick("h_short", "h_short", "h_long"));
            if (!woman && (old || luck.Next(3) > 0)) face += "+" + (old ? "b_long" : Pick("b_short", "b_short", "b_long"));
            if (!old && luck.Next(3) == 0) face += "+v_band";
            if (luck.Next(4) == 0) dress += "+v_cloak";
            string cloth = Pick("hide", "hide", "daub_linen", "clay_linen", "thatchDark_linen", "reed_linen", "stone_linen", "oak_linen"), under = Pick("linen", "linen", "white_linen", "cut_linen", "stoneDark_linen");
            string skin = Pick("skin", "skin", "dusk_plain", "daub_plain"), hair = old ? Pick("stone_hair", "white_hair") : Pick("hair", "hair", "black_hair", "oakDark_hair", "clay_hair", "thatchDark_hair");
            string look = cloth + " " + under + " " + skin + " " + hair; string Tone(string name) => name == "hide" ? cloth : name == "linen" ? under : name == "skin" ? skin : name == "hair" ? hair : name;
            Transform Part(string model, Transform on, Vector3 at) => Art.Person(model, look, Tone, on, at);
            var v = Art.Person(dress, look, Tone, parent, pos, Random.Range(0, 360), size).gameObject.AddComponent<Villager>();
            v.Size = size; v.own = n * 13.7f; v.body = v.GetComponent<Renderer>();
            if (dress.StartsWith("v_dress")) (v.lap = Part(dress.Replace("v_dress", "v_lap"), v.transform, Vector3.zero).GetComponent<Renderer>()).enabled = false;
            Game.I.world.OnGround(v.transform); v.at = v.transform.position;
            v.head = Part(face, v.transform, new Vector3(0, Neck, 0)); v.face = v.head.GetComponent<Renderer>();
            v.limbs = new Transform[4]; v.joints = new Transform[4]; v.near = new Renderer[8]; v.far = new Renderer[4];
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 * 2 - 1;
                v.limbs[i] = Part(i < 2 ? "v_leg" : "v_arm", v.transform, i < 2 ? new Vector3(side * 0.1f, 0.7f, 0) : new Vector3(side * 0.208f, 1.28f, 0));
                v.joints[i] = Part(i < 2 ? "v_shin" : "v_fore", v.limbs[i], new Vector3(0, i < 2 ? -0.33f : -0.29f, 0));
                v.near[i] = v.limbs[i].GetComponent<Renderer>(); v.near[i + 4] = v.joints[i].GetComponent<Renderer>();
                (v.far[i] = Part(i < 2 ? "v_leg+v_shin@-0.33" : "v_arm+v_fore@-0.29", v.limbs[i], Vector3.zero).GetComponent<Renderer>()).enabled = false;
            }
            return v;
        }

        /// <summary>Random place in the village outside the fire and all buildings.</summary>
        public static Vector3 FreeSpot()
        {
            Vector3 spot;
            do { var c = Random.insideUnitCircle * 20; spot = new Vector3(c.x, 0, c.y + 2); }
            while (Blocked(spot));
            return spot;
        }

        void OnEnable() => StartCoroutine(Live());

        IEnumerator Live()
        {
            yield return null;
            StandUp();
            while (true)
            {
                if (job < 0)
                {
                    if (Game.I.world.Night > 0.1f && Random.value < 0.5f && TakeSeat()) { yield return Rest(); continue; }
                    yield return Walk(FreeSpot(), 0.2f, 0.5f);
                    yield return new WaitForSeconds(Random.Range(2, 7f));
                    continue;
                }
                var raw = Village.JobRaw[job];
                var station = V.StationFor(raw);
                var me = transform.position;
                if (station != null && station.data.ready > 0 && V.FindOpen(station.product, me, out _) != null)
                {
                    yield return Walk(StationPos(station), 1.8f);
                    while (count < V.B.villagerCarry && station.Take()) count++;
                    if (count > 0) yield return Deliver(station.product);
                }
                else if (V.FindOpen(raw, me, out _) != null)
                {
                    yield return Harvest(raw);
                    yield return Deliver(raw);
                }
                else if (station != null && V.Epoch > 0 && station.Free > 0)
                {
                    yield return Harvest(raw);
                    yield return Walk(StationPos(station), 1.8f);
                    while (count > 0 && station.Put()) count--;
                    Hold(raw, 0);   // was nicht mehr passt, bleibt liegen
                }
                else yield return new WaitForSeconds(1.5f);
            }
        }

        bool TakeSeat()
        {
            int first = Random.Range(0, seats.Length);
            for (int i = 0; i < seats.Length; i++) { int n = (first + i) % seats.Length; if (seats[n] == null) { seats[seat = n] = this; return true; } }
            return false;
        }
        void StandUp() { if (seat >= 0 && seats[seat] == this) seats[seat] = null; seat = -1; sit = 0; }

        /// <summary>An evening by the fire: walks in front of a log and sits down on it until there is work, morning or enough of it.</summary>
        IEnumerator Rest()
        {
            var log = Plans.FirePlace[1 + seat / 2]; var place = log.pos + Quaternion.Euler(0, log.yaw, 0) * new Vector3(seat % 2 * 0.76f - 0.38f, 0, 0); var front = place * 0.76f;
            yield return Walk(front, 0.1f, 0.5f);
            var facing = Quaternion.LookRotation(-log.pos);
            for (float left = Random.Range(20, 60f); left > 0 && job < 0 && Game.I.world.Night > 0.1f || sit > 0; left -= Time.deltaTime)
            {
                bool up = left <= 0 || job >= 0 || Game.I.world.Night <= 0.1f;
                sit = Mathf.MoveTowards(sit, up ? 0 : 1, Time.deltaTime * 1.5f);
                transform.rotation = Quaternion.Slerp(transform.rotation, facing, Time.deltaTime * 6);
                transform.position = Vector3.Lerp(front, place, sit); Game.I.world.OnGround(transform);
                transform.position += Vector3.down * (0.24f * Size * sit);
                yield return null;
            }
            StandUp();
        }

        static Vector3 StationPos(Station s) => World.StationPos[System.Array.IndexOf(V.stations, s)];

        IEnumerator Harvest(Item raw)
        {
            Transform best = null; float bestD = float.MaxValue; Tree tree = null;
            // etwas Zufall, damit nicht alle zum selben Busch laufen
            if (raw == Item.Log) { foreach (var t in Game.I.world.trees) if (t.Standing) Try(t.transform, t); }
            else foreach (var g in Game.I.world.gathers) if (g.item == raw) Try(g.transform, null);
            if (best == null) { yield return new WaitForSeconds(2); yield break; }
            yield return Walk(best.position, raw == Item.Clay ? 2.4f : 1.1f);
            float hit = Mathf.PI / 6;
            for (float t = 0; t < V.B.villagerGatherSeconds; t += Time.deltaTime * Pace)
            {
                blow = -70 + 45 * Mathf.Sin(t * 9);
                if (t >= hit) { hit += 2 * Mathf.PI / 9; Sfx.At(raw == Item.Log ? "chop" : raw == Item.Clay ? "soft" : "cut", transform.position, 0.45f); Fx.Work(raw, Vector3.Lerp(best.position, transform.position, 0.35f) + Vector3.up * (raw == Item.Clay ? 0.2f : 1), transform.position, 0.6f); }
                yield return null;
            }
            blow = 0;
            if (tree != null) tree.Fell(transform.right);
            Hold(raw, V.B.villagerCarry);

            void Try(Transform t, Tree tr)
            {
                float d = (t.position - transform.position).magnitude + Random.Range(0, 12f);
                if (d < bestD) { bestD = d; best = t; tree = tr; }
            }
        }

        IEnumerator Deliver(Item what)
        {
            Hold(what, count);
            while (count > 0)
            {
                var s = V.FindOpen(what, transform.position, out int slot);
                if (s == null) break;
                var p = s.ToWorld(s.plan.slots[slot].Center); p.y = 0;
                yield return Walk(p, 1.6f);
                yield return new WaitForSeconds(0.6f / Pace);
                if (V.Place(s, slot)) { Hold(what, count - 1); Sfx.At(what == Item.Log || what == Item.Post || what == Item.Rods ? "wood" : "soft", p, 0.6f); }   // war jemand schneller, sucht die Schleife das nächste Teil
            }
            Hold(what, 0);
        }

        public void Hold(Item what, int n)
        {
            item = what; count = n;
            if (held != null) Destroy(held);
            if (n > 0) held = Art.Make(Names.Model(item), transform, new Vector3(0.27f, 1.5f, 0));
        }

        IEnumerator Walk(Vector3 to, float stop, float factor = 1)
        {
            var obstacles = new List<Plan>(Plans.FirePlace); bool palisade = false;
            foreach (var s in V.sites)
            {
                if (s.DoneCount == 0) continue;
                if (s.plan.half.x > 0) obstacles.Add(s.plan); else palisade = true;
            }
            var path = Route.Find(transform.position, to, obstacles, palisade);
            walking = true;
            for (int i = 0; i < path.Count; i++)
            {
                float near = i == path.Count - 1 ? stop : 0.15f;
                while (true)
                {
                    var d = path[i] - transform.position; d.y = 0;
                    if (d.magnitude <= near || Close(path[i], out _) && Close(transform.position, out _)) break;   // the player stands where they want to go
                    transform.position += d.normalized * Mathf.Min(V.B.villagerSpeed * Pace * factor * Time.deltaTime, d.magnitude);
                    Game.I.world.OnGround(transform);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 9);
                    yield return null;
                }
            }
            walking = false;
        }

        const float Room = 1.3f;
        static bool Close(Vector3 p, out Vector3 away) { away = p - Game.I.player.transform.position; bool level = Mathf.Abs(away.y) < 1.5f; away.y = 0; return level && away.magnitude < Room; }

        /// <summary>Makes room for the player, a little to the side so that nobody gets stuck face to face. Not into a house.</summary>
        void StepAside()
        {
            if (!Close(transform.position, out var away)) return;
            var to = transform.position + Quaternion.Euler(0, 40, 0) * (away + 0.01f * transform.right).normalized * Mathf.Min(3.5f * Time.deltaTime, Room - away.magnitude);
            Shift(to);
        }

        void Shift(Vector3 to) { if (Blocked(to) && !Blocked(transform.position)) return; transform.position = to; Game.I.world.OnGround(transform); }

        const float Elbow = 0.7f;
        /// <summary>Slides past the others, always slower than anybody walks. Who works on something stays where they are.</summary>
        void KeepApart()
        {
            var push = Vector3.zero; var p = transform.position;
            foreach (var other in Game.I.villagers)
            {
                if (other == this || other.sit > 0) continue;
                var d = p - other.at; d.y = 0; float far = d.magnitude;
                if (far < Elbow) push += (far > 0.01f ? d / far : Quaternion.Euler(0, own, 0) * Vector3.forward) * (1 - far / Elbow);
            }
            if (push != Vector3.zero) Shift(p + Quaternion.Euler(0, 40, 0) * Vector3.ClampMagnitude(push * 2.5f, 1) * Time.deltaTime);
        }

        void Update()
        {
            swing = Mathf.MoveTowards(swing, walking ? 1 : 0, Time.deltaTime * 5); at = transform.position;
            if (sit == 0 && blow == 0) { StepAside(); KeepApart(); }
            var fromFire = new Vector3(transform.position.x, 0, transform.position.z);
            if (sit == 0 && fromFire.sqrMagnitude < 1.5f) { transform.position = fromFire.normalized * 1.25f; Game.I.world.OnGround(transform); }   // nobody stands in the ring of stones
            // breathing and looking around, each in their own time
            float phase = Time.time * 9 * Pace;
            if (walking && Mathf.Floor(phase / Mathf.PI) > Mathf.Floor((phase - Time.deltaTime * 9 * Pace) / Mathf.PI)) Fx.Step(transform.position);
            // nobody sees a knee from afar: there the limbs are of one piece and move 25 times a second
            float away = (at - Game.I.player.cam.transform.position).sqrMagnitude, edge = whole ? 26 : 28;
            Whole(away > edge * edge && sit == 0 && blow == 0);
            if (lap != null && lap.enabled != sit > 0.5f) body.enabled = !(lap.enabled = sit > 0.5f);
            if (!face.isVisible || whole && Time.time - posed < 0.04f) return;
            posed = Time.time; Pose(phase, swing, count > 0, blow);
        }

        public void Whole(bool on)
        {
            if (on == whole) return;
            whole = on;
            foreach (var r in near) r.enabled = !on;
            foreach (var r in far) r.enabled = on;
        }

        /// <summary>Puts head and limbs where they belong: phase of the step, share of walking, load on the shoulder, angle of a blow (0 for none).</summary>
        public void Pose(float phase, float swing, bool load, float blow)
        {
            float still = 1 - swing, breath = Mathf.Sin(Time.time * 1.7f + own);
            head.localPosition = new Vector3(0, Neck + 0.005f * breath, 0);
            head.localRotation = Quaternion.Euler(8 * (Mathf.PerlinNoise(Time.time * 0.3f, own + 50) - 0.5f), Mathf.Clamp(220 * (Mathf.PerlinNoise(Time.time * 0.22f, own) - 0.5f), -55, 55) * (0.25f + 0.75f * still), 0);
            float a = Mathf.Sin(phase) * 30 * swing, lift = Mathf.Cos(phase) * 42 * swing, rest = 2 * still * breath;
            if (sit > 0) { Bend(0, -84 * sit, 4, 78 * sit); Bend(1, -84 * sit, -4, 78 * sit); Bend(2, -28 * sit + rest, -3, -50 * sit); Bend(3, -28 * sit - rest, 3, -50 * sit); return; }
            Bend(0, a - 4 * swing, 0, Mathf.Max(0, -lift) + 6 * swing); Bend(1, -a - 4 * swing, 0, Mathf.Max(0, lift) + 6 * swing);   // the knee bends while the leg comes forward
            if (blow != 0) { Bend(2, blow, 8, -45); Bend(3, blow, -8, -45); return; }
            Bend(2, -a + rest + 4, -5 - rest, -16 - 10 * swing - Mathf.Max(0, a) * 0.5f);
            if (load) Bend(3, -105, -4, -80); else Bend(3, a - rest + 4, 5 + rest, -16 - 10 * swing - Mathf.Max(0, -a) * 0.5f);
            void Bend(int i, float pitch, float roll, float joint) { limbs[i].localRotation = Quaternion.Euler(pitch, 0, roll); joints[i].localRotation = Quaternion.Euler(joint, 0, 0); }
        }
    }
}
