using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>A villager who runs one whole chain: gather, process, carry, build. Without a task they stroll.</summary>
    public class Villager : MonoBehaviour
    {
        public int job = -1;
        Transform[] limbs; GameObject held;
        float swing; bool walking;
        Item item; int count;

        static Village V => Game.I.V;
        static readonly Plan Fire = new Plan { half = new Vector2(1.2f, 1.2f) };
        float Pace => V.VillagerPace;

        public static Villager Create(Transform parent, Vector3 pos)
        {
            var v = Art.Make("v_body", parent, pos, Random.Range(0, 360), Random.Range(0.92f, 1.05f)).AddComponent<Villager>();
            Game.I.world.OnGround(v.transform);
            v.limbs = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 * 2 - 1;
                v.limbs[i] = Art.Make(i < 2 ? "v_leg" : "v_arm", v.transform, i < 2 ? new Vector3(side * 0.1f, 0.7f, 0) : new Vector3(side * 0.24f, 1.32f, 0)).transform;
            }
            return v;
        }

        /// <summary>Random place in the village outside the fire and all buildings.</summary>
        public static Vector3 FreeSpot()
        {
            Vector3 spot;
            do { var c = Random.insideUnitCircle * 20; spot = new Vector3(c.x, 0, c.y + 2); }
            while (Fire.Covers(spot) || V.sites.Exists(s => s.DoneCount > 0 && s.plan.Covers(spot)));
            return spot;
        }

        void OnEnable() => StartCoroutine(Live());

        IEnumerator Live()
        {
            yield return null;
            while (true)
            {
                if (job < 0)
                {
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

        static Vector3 StationPos(Station s) => World.StationPos[System.Array.IndexOf(V.stations, s)];

        IEnumerator Harvest(Item raw)
        {
            Transform best = null; float bestD = float.MaxValue; Tree tree = null;
            // etwas Zufall, damit nicht alle zum selben Busch laufen
            if (raw == Item.Log) { foreach (var t in Game.I.world.trees) if (t.Standing) Try(t.transform, t); }
            else foreach (var g in Game.I.world.gathers) if (g.item == raw) Try(g.transform, null);
            if (best == null) { yield return new WaitForSeconds(2); yield break; }
            yield return Walk(best.position, raw == Item.Clay ? 2.4f : 1.1f);
            float blow = Mathf.PI / 6;
            for (float t = 0; t < V.B.villagerGatherSeconds; t += Time.deltaTime * Pace)
            {
                limbs[2].localRotation = limbs[3].localRotation = Quaternion.Euler(-60 + 50 * Mathf.Sin(t * 9), 0, 0);
                if (t >= blow) { blow += 2 * Mathf.PI / 9; Sfx.At(raw == Item.Log ? "chop" : raw == Item.Clay ? "soft" : "cut", transform.position, 0.45f); Fx.Work(raw, Vector3.Lerp(best.position, transform.position, 0.35f) + Vector3.up * (raw == Item.Clay ? 0.2f : 1), transform.position, 0.6f); }
                yield return null;
            }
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

        void Hold(Item what, int n)
        {
            item = what; count = n;
            if (held != null) Destroy(held);
            if (n > 0) held = Art.Make(Names.Model(item), transform, new Vector3(0.27f, 1.5f, 0));
        }

        IEnumerator Walk(Vector3 to, float stop, float factor = 1)
        {
            var obstacles = new List<Plan> { Fire }; bool palisade = false;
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
                    if (d.magnitude <= near) break;
                    transform.position += d.normalized * Mathf.Min(V.B.villagerSpeed * Pace * factor * Time.deltaTime, d.magnitude);
                    Game.I.world.OnGround(transform);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 9);
                    yield return null;
                }
            }
            walking = false;
        }

        void Update()
        {
            swing = Mathf.MoveTowards(swing, walking ? 1 : 0, Time.deltaTime * 5);
            if (!walking && swing <= 0) return;
            float phase = Time.time * 9 * Pace, a = Mathf.Sin(phase) * 32 * swing;
            if (walking && Mathf.Floor(phase / Mathf.PI) > Mathf.Floor((phase - Time.deltaTime * 9 * Pace) / Mathf.PI)) Fx.Step(transform.position);
            limbs[0].localRotation = Quaternion.Euler(a, 0, 0); limbs[1].localRotation = Quaternion.Euler(-a, 0, 0);
            limbs[2].localRotation = Quaternion.Euler(-a, 0, 0); limbs[3].localRotation = Quaternion.Euler(count > 0 ? -150 : a, 0, 0);
        }
    }
}
