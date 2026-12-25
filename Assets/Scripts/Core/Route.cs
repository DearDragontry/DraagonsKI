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
        const byte Meadow = 1, Ford = 6, Deep = 40, Lake = 200, Wall = 120;
        static byte[] land;
        readonly byte[] cost = new byte[W * H]; readonly float[] dist = new float[W * H]; readonly int[] prev = new int[W * H], heap = new int[W * H * 2]; readonly float[] key = new float[W * H * 2]; readonly bool[] closed = new bool[W * H];
        int size;

        static byte[] Bare()
        {
            var c = new byte[W * H];
            for (int i = 0; i < c.Length; i++)
            {
                var p = Middle(i);
                c[i] = p.z < Land.Shore(p.x) ? Lake : Land.FromRiver(p.x, p.z) < 0 ? Deep : Land.FromBrook(p.x, p.z) < 0 ? Ford : Meadow;
            }
            return c;
        }

        /// <summary>Takes over where buildings stand now. What is only planned is no obstacle.</summary>
        public void Lay(List<Site> sites)
        {
            (land ??= Bare()).CopyTo(cost, 0);
            foreach (var f in Plans.FirePlace) Fill(f, Wall);
            foreach (var s in sites)
            {
                if (s.DoneCount == 0) continue;
                if (s.plan.deck > 0) { if (s.Complete) Fill(s.plan, Meadow); }
                else if (s.plan.id == "ring") Ring();
                else if (s.plan.id != "gate" && s.plan.id != "field") Fill(s.plan, Wall);
            }
        }

        void Fill(Plan p, byte with)
        {
            float r = p.half.magnitude + 1; int x0 = X(p.pos.x - r), x1 = X(p.pos.x + r), z0 = Z(p.pos.z - r), z1 = Z(p.pos.z + r);
            var half = Vector2.Max(p.half, new Vector2(0.5f, 0.5f)); var turn = Quaternion.Euler(0, -p.yaw, 0);   // a thin row of stakes leaves no gap between the cells
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { var l = turn * (Middle(z * W + x) - p.pos); if (Mathf.Abs(l.x) <= half.x && Mathf.Abs(l.z) <= half.y) cost[z * W + x] = with; }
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
        /// <summary>True on open ground, false in buildings and in the water.</summary>
        public bool Open(Vector3 p) => cost[Z(p.z) * W + X(p.x)] == Meadow;

        /// <summary>The corners of the way from one place to another. The last one is the goal itself.</summary>
        public List<Vector3> Find(Vector3 from, Vector3 to)
        {
            from.y = to.y = 0;
            var path = new List<Vector3> { to };
            if (Clear(from, to)) return path;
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
                        Push(m, d + Mathf.Max(ax, az) + 0.4142f * Mathf.Min(ax, az));
                    }
            }
            var cells = new List<Vector3>(); for (int i = prev[goal]; i >= 0 && i != start; i = prev[i]) cells.Add(Middle(i));
            cells.Reverse();
            // pulled tight like a string
            path.Clear(); var at = from; int next = 0;
            while (next < cells.Count)
            {
                if (Clear(at, to)) break;
                int far = next; for (int k = next + 1; k < cells.Count && k < next + 60; k++) if (Clear(at, cells[k])) far = k;
                path.Add(at = cells[far]); next = far + 1;
            }
            path.Add(to);
            return path;
        }

        /// <summary>True when the straight line leads only over open ground. The cells of both ends do not count.</summary>
        bool Clear(Vector3 a, Vector3 b)
        {
            int first = Z(a.z) * W + X(a.x), last = Z(b.z) * W + X(b.x); float length = (b - a).magnitude;
            var side = length > 0.01f ? Quaternion.Euler(0, 90, 0) * (b - a) / length * 0.25f : Vector3.zero;
            for (float d = 0; d < length; d += 0.4f)
            {
                var p = a + (b - a) * (d / length);
                for (int s = -1; s <= 1; s += 2) { var q = p + side * s; int i = Z(q.z) * W + X(q.x); if (cost[i] != Meadow && i != first && i != last) return false; }
            }
            return true;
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
