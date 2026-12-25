using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>
    /// Ways through the village on a grid of one metre. Water and buildings are not walls but very slow ground: a way is always found, and it only goes
    /// through them where there is no other, for example into the house where the next part has to be set.
    /// </summary>
    public class Paths
    {
        const int W = 264, H = 220; static readonly Vector2 Corner = new Vector2(-118, -44);
        const ushort Way = 3, Meadow = 4, Eaves = 12, Hall = 16, Ford = 24, Deep = 160, Lake = 800, Wall = 480;   // a way is as much cheaper as one is faster on it, see roadPace
        static ushort[] land; bool ways;
        readonly ushort[] cost = new ushort[W * H]; readonly float[] dist = new float[W * H]; readonly int[] prev = new int[W * H], heap = new int[W * H * 2]; readonly float[] key = new float[W * H * 2]; readonly bool[] closed = new bool[W * H];
        int size;

        static ushort[] Bare()
        {
            var c = new ushort[W * H];
            for (int i = 0; i < c.Length; i++)
            {
                var p = Middle(i);
                c[i] = p.z < Land.Shore(p.x) ? Lake : Land.FromRiver(p.x, p.z) < 0 ? Deep : Land.FromBrook(p.x, p.z) < 0 ? Ford : Meadow;
            }
            return c;
        }

        /// <summary>Takes over where buildings and workplaces stand now. What is only planned is no obstacle.</summary>
        public void Lay(List<Site> sites, int epoch)
        {
            (land ??= Bare()).CopyTo(cost, 0); ways = false;
            foreach (var s in sites) if (s.plan.on == null && s.DoneCount > 0 && Roofed(s.plan)) Fill(s.plan, Eaves, 0.8f);   // first, so that no margin takes a wall away
            foreach (var f in Plans.FirePlace) Fill(f, Wall);
            foreach (var w in Plans.Workplaces) if (w.epoch <= epoch) Fill(w, Wall);
            foreach (var s in sites)
            {
                if (s.DoneCount == 0 || s.plan.on != null) continue;   // a loft room stands in no way of its own
                if (s.plan.deck > 0) { if (s.Complete) Fill(s.plan, Meadow); }
                else if (s.plan.Road) { if (s.Complete) { ways = true; Fill(s.plan, Way, 0.01f); } }   // only over the open ground, not under the eaves
                else if (s.plan.id == "ring") Ring();
                else if (s.plan.id != "gate" && s.plan.id != "field") Fill(s.plan, Wall);
                if (!s.Complete || !Home(s.plan)) continue;
                Fill(s.plan, Hall, -1.05f); Fill(new Plan { pos = s.plan.Door(-0.6f), yaw = s.plan.yaw, half = new Vector2(0.75f, 1.1f) }, Hall);   // in and out by the door, not through the wall
            }
        }

        /// <summary>Under these roofs a head would be in the thatch.</summary>
        static bool Roofed(Plan p) => p.deck <= 0 && p.id != "field" && Mathf.Min(p.half.x, p.half.y) > 1.2f;
        /// <summary>A home with a room inside. The timber-framed house stays shut.</summary>
        static bool Home(Plan p) => p.villagers > 0 && p.id != "timber";

        /// <summary>Gives all cells on a footprint a price. A margin around it only counts on open ground, a negative one leaves the rim out.</summary>
        void Fill(Plan p, ushort with, float margin = 0)
        {
            float r = p.half.magnitude + 1 + Mathf.Max(0, margin); int x0 = X(p.pos.x - r), x1 = X(p.pos.x + r), z0 = Z(p.pos.z - r), z1 = Z(p.pos.z + r);
            var half = Vector2.Max(p.half, new Vector2(0.5f, 0.5f)) + Vector2.one * margin; var turn = Quaternion.Euler(0, -p.yaw, 0);   // a thin row of stakes leaves no gap between the cells
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { var l = turn * (Middle(z * W + x) - p.pos); if (Mathf.Abs(l.x) <= half.x && Mathf.Abs(l.z) <= half.y && (margin <= 0 || cost[z * W + x] == Meadow)) cost[z * W + x] = with; }
        }

        void Ring()
        {
            for (int i = 0; i < cost.Length; i++)
            {
                var p = Middle(i);
                if (Mathf.Abs((p - Plans.PalisadeCenter).magnitude - Plans.PalisadeRadius) > 0.75f) continue;
                bool gate = false; for (int g = 0; g < Plans.GateAngles.Length; g++) gate |= (p - Plans.GatePoint(g)).magnitude < 1.6f;
                if (!gate) cost[i] = Wall;
            }
        }

        static int X(float x) => Mathf.Clamp(Mathf.FloorToInt(x - Corner.x), 0, W - 1);
        static int Z(float z) => Mathf.Clamp(Mathf.FloorToInt(z - Corner.y), 0, H - 1);
        static Vector3 Middle(int i) => new Vector3(Corner.x + i % W + 0.5f, 0, Corner.y + i / W + 0.5f);
        /// <summary>True on open ground, false in buildings, under their eaves, at a workplace and in the water.</summary>
        public bool Open(Vector3 p) => cost[Z(p.z) * W + X(p.x)] <= Meadow;
        /// <summary>True on a finished way.</summary>
        public bool Road(Vector3 p) => cost[Z(p.z) * W + X(p.x)] == Way;

        /// <summary>The corners of the way from one place to another. The last one is the goal itself.</summary>
        public List<Vector3> Find(Vector3 from, Vector3 to)
        {
            from.y = to.y = 0;
            var path = new List<Vector3> { to };
            if ((!ways || (to - from).sqrMagnitude < 100) && Straight(from, to) < float.MaxValue) return path;
            int start = Z(from.z) * W + X(from.x), goal = Z(to.z) * W + X(to.x);
            for (int i = 0; i < dist.Length; i++) { dist[i] = float.MaxValue; closed[i] = false; }
            size = 0; dist[start] = 0; prev[start] = -1; Push(start, 0);
            while (size > 0)
            {
                int n = Pop();
                if (n == goal) break;
                if (closed[n]) continue;
                closed[n] = true; int x = n % W, z = n / W;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int u = x + dx, v = z + dz, m = v * W + u;
                        if ((dx | dz) == 0 || u < 0 || v < 0 || u >= W || v >= H || closed[m]) continue;
                        float price = (cost[n] + cost[m]) * 0.5f;
                        if (dx != 0 && dz != 0) price = 1.4142f * Mathf.Max(price, Mathf.Max(cost[z * W + u], cost[v * W + x]));   // not around the corner of a house through its wall
                        float d = dist[n] + price;
                        if (d >= dist[m]) continue;
                        dist[m] = d; prev[m] = n;
                        int ax = Mathf.Abs(u - goal % W), az = Mathf.Abs(v - goal / W);
                        Push(m, d + (ways ? Way : Meadow) * (Mathf.Max(ax, az) + 0.4142f * Mathf.Min(ax, az)));
                    }
            }
            var cells = new List<int>(); for (int i = prev[goal]; i >= 0 && i != start; i = prev[i]) cells.Add(i);
            cells.Reverse();
            // pulled tight like a string, but not off a way that is worth its bends
            path.Clear(); var at = from; int next = 0; float gone = 0; bool Better(Vector3 end, int cell) => Straight(at, end) <= (dist[cell] - gone) * 1.02f + Meadow;
            while (next < cells.Count)
            {
                if (Better(to, goal)) break;
                int far = next; for (int k = next + 1; k < cells.Count && k < next + 60; k++) if (Better(Middle(cells[k]), cells[k])) far = k;
                path.Add(at = Middle(cells[far])); gone = dist[cells[far]]; next = far + 1;
            }
            path.Add(to);
            return path;
        }

        /// <summary>The price of the straight line, or the largest number when it does not lead only over open ground. The cells of both ends do not count.</summary>
        float Straight(Vector3 a, Vector3 b)
        {
            int first = Z(a.z) * W + X(a.x), last = Z(b.z) * W + X(b.x); float length = (b - a).magnitude, sum = 0;
            var side = length > 0.01f ? Quaternion.Euler(0, 90, 0) * (b - a) / length * 0.25f : Vector3.zero;
            for (float d = 0; d < length; d += 0.4f)
            {
                var p = a + (b - a) * (d / length);
                for (int s = -1; s <= 1; s += 2) { var q = p + side * s; int i = Z(q.z) * W + X(q.x); if (cost[i] > Meadow && i != first && i != last) return float.MaxValue; sum += 0.2f * Mathf.Min(cost[i], Meadow); }
            }
            return sum;
        }

        void Push(int cell, float k)
        {
            if (size >= heap.Length) return;
            int i = size++;
            while (i > 0) { int up = (i - 1) / 2; if (key[up] <= k) break; key[i] = key[up]; heap[i] = heap[up]; i = up; }
            key[i] = k; heap[i] = cell;
        }

        int Pop()
        {
            int top = heap[0]; float k = key[--size]; int cell = heap[size], i = 0;
            while (true)
            {
                int c = 2 * i + 1; if (c >= size) break;
                if (c + 1 < size && key[c + 1] < key[c]) c++;
                if (key[c] >= k) break;
                key[i] = key[c]; heap[i] = heap[c]; i = c;
            }
            key[i] = k; heap[i] = cell;
            return top;
        }
    }
}
