using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>Walking routes around buildings: shortest way over the corners of their footprints.</summary>
    public static class Route
    {
        const float Margin = 0.5f;

        public static List<Vector3> Find(Vector3 from, Vector3 to, List<Plan> obstacles, bool palisade)
        {
            if (palisade && Inside(from) != Inside(to))
            {
                int best = 0;
                for (int i = 1; i < Plans.GateAngles.Length; i++)
                    if (Vector3.Distance(from, Plans.GatePoint(i)) + Vector3.Distance(Plans.GatePoint(i), to) <
                        Vector3.Distance(from, Plans.GatePoint(best)) + Vector3.Distance(Plans.GatePoint(best), to)) best = i;
                var a = Around(from, Plans.GatePoint(best), obstacles);
                a.AddRange(Around(Plans.GatePoint(best), to, obstacles));
                return a;
            }
            return Around(from, to, obstacles);
        }

        static bool Inside(Vector3 p) => Vector3.Distance(new Vector3(p.x, 0, p.z), Plans.PalisadeCenter) < Plans.PalisadeRadius;

        static List<Vector3> Around(Vector3 from, Vector3 to, List<Plan> obstacles)
        {
            var nodes = new List<Vector3> { from, to };
            foreach (var o in obstacles)
                for (int c = 0; c < 4; c++)
                {
                    var corner = o.pos + Quaternion.Euler(0, o.yaw, 0) * new Vector3((c % 2 * 2 - 1) * (o.half.x + Margin), 0, (c / 2 * 2 - 1) * (o.half.y + Margin));
                    if (!obstacles.Exists(other => other.Covers(corner))) nodes.Add(corner);
                }
            var dist = new float[nodes.Count]; var prev = new int[nodes.Count]; var closed = new bool[nodes.Count];
            for (int i = 0; i < dist.Length; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            dist[0] = 0;
            while (true)
            {
                int n = -1;
                for (int i = 0; i < nodes.Count; i++) if (!closed[i] && dist[i] < float.MaxValue && (n < 0 || dist[i] < dist[n])) n = i;
                if (n < 0 || n == 1) break;
                closed[n] = true;
                for (int i = 1; i < nodes.Count; i++)
                {
                    if (closed[i]) continue;
                    float d = dist[n] + Vector3.Distance(nodes[n], nodes[i]);
                    if (d < dist[i] && Clear(nodes[n], nodes[i], obstacles)) { dist[i] = d; prev[i] = n; }
                }
            }
            var path = new List<Vector3>();
            for (int i = 1; i > 0; i = prev[i]) path.Insert(0, nodes[i]);   // ohne freien Weg bleibt die Luftlinie zum Ziel
            return path;
        }

        static bool Clear(Vector3 a, Vector3 b, List<Plan> obstacles)
        {
            foreach (var o in obstacles)
            {
                var inv = Quaternion.Euler(0, -o.yaw, 0);
                Vector3 p = inv * (a - o.pos), q = inv * (b - o.pos);
                // Start oder Ziel am Haus selbst zählt nicht als Hindernis
                if (In(p, o.half) || In(q, o.half)) continue;
                float t0 = 0, t1 = 1;
                if (Clip(p.x, q.x - p.x, o.half.x, ref t0, ref t1) && Clip(p.z, q.z - p.z, o.half.y, ref t0, ref t1)) return false;
            }
            return true;
        }

        static bool In(Vector3 p, Vector2 h) => Mathf.Abs(p.x) < h.x && Mathf.Abs(p.z) < h.y;

        static bool Clip(float p, float d, float h, ref float t0, ref float t1)
        {
            if (Mathf.Abs(d) < 1e-6f) return Mathf.Abs(p) < h;
            float a = (-h - p) / d, b = (h - p) / d;
            t0 = Mathf.Max(t0, Mathf.Min(a, b)); t1 = Mathf.Min(t1, Mathf.Max(a, b));
            return t0 < t1;
        }
    }
}
