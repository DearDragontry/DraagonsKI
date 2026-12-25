using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villages
{
    /// <summary>
    /// The current in the lake as a texture. It is the curl of a potential (a stream function), so no water appears or vanishes anywhere:
    /// constant on land and inside rocks, there the current goes along the edge and never through it.
    /// Red and green: metres per second along x and z. Blue: metres to the bank, negative on land. Alpha: foam around rocks and reeds.
    /// </summary>
    public static class Flow
    {
        public const int Width = 640, Depth = 160;
        public const float Texel = 0.25f, Speed = 0.42f;
        public static readonly Vector2 Corner = new Vector2(-80, -65);

        public struct Thing { public Vector2 at; public float radius, hold, foam; }   // hold: 1 lets no water through, reeds let some. foam: without holding anything

        public static Color[] Map(Func<float, float, float> ground, List<Thing> things, List<List<(Vector2 a, Vector2 b)>> rims = null)
        {
            var bank = Bank(ground);
            var psi = new float[bank.Length]; var foam = new float[bank.Length];
            for (int i = 0; i < psi.Length; i++) psi[i] = -Potential(Mathf.Lerp(bank[i], World.ShoreZ + 2 - Point(i).y, Mathf.SmoothStep(0, 1, bank[i] / 9)));   // further out the bends of the bank are forgotten

            // cliffs are islands: one value all around, small enough that the water is not squeezed through the gap to the bank or to the cliff before
            float Gap(List<(Vector2 a, Vector2 b)> rim) { float least = 1000; foreach (var (a, _) in rim) least = Mathf.Min(least, At(bank, a)); return least; }
            if (rims != null) foreach (var rim in rims.Where(r => r.Count > 0).OrderBy(Gap))
            {
                var middle = Vector2.zero; foreach (var (a, _) in rim) middle += a / rim.Count;
                var away = Bank((x, z) => Inside(rim, x, z) ? Lake.Level + 1 : Lake.Level - 1);
                float inside = Mathf.Max(At(psi, middle), -0.3f * Mathf.Max(Gap(rim), 0));
                for (int i = 0; i < psi.Length; i++)
                {
                    if (away[i] < 12 && bank[i] > 0) { float d = Mathf.Max(away[i], 0); psi[i] = Mathf.Lerp(psi[i], inside, Mathf.SmoothStep(1, 0, d / 12) * Mathf.SmoothStep(0, 1, bank[i] / (bank[i] + d))); }
                    bank[i] = Mathf.Min(bank[i], away[i]);
                }
            }

            // two small eddies in the lee of everything that blocks the water, the current runs along +x
            foreach (var t in things)
            {
                if (t.hold < 1) continue;
                float size = t.radius * 0.8f, spin = 0.16f * size;
                for (int side = -1; side <= 1; side += 2)
                {
                    int s = side;
                    Around(t.at + new Vector2(t.radius * 1.9f, s * t.radius * 0.6f), size * 3, (i, r) => psi[i] -= s * spin * Mathf.Exp(-r * r / (size * size)) * Mathf.Clamp01(bank[i]) * Mathf.Clamp01(bank[i]));
                }
            }
            foreach (var t in things)
            {
                float reach = t.radius + 0.9f, inside = At(psi, t.at);
                Around(t.at, reach, (i, r) => psi[i] = Mathf.Lerp(psi[i], inside, t.hold * (1 - Mathf.SmoothStep(0, 1, (r - t.radius) / 0.9f))));
                // a ring, and behind a rock the two lines of its wake
                Around(t.at, reach, (i, r) => foam[i] = Mathf.Max(foam[i], Mathf.Max(t.hold, t.foam) * (1 - Mathf.Clamp01((r - t.radius) / 0.35f))));
                if (t.hold < 1) continue;
                Around(t.at, t.radius + 3, (i, r) =>
                {
                    var d = Point(i) - t.at; if (d.x < 0) return;
                    float line = Mathf.Abs(Mathf.Abs(d.y) - t.radius * 0.9f - d.x * 0.18f);
                    foam[i] = Mathf.Max(foam[i], 0.85f * (1 - Mathf.Clamp01(line / 0.22f)) * (1 - d.x / (t.radius + 3)));
                });
            }

            var map = new Color[bank.Length];
            for (int k = 0; k < Depth; k++)
                for (int i = 0; i < Width; i++)
                {
                    int at = k * Width + i; if (bank[at] <= 0) { map[at] = new Color(0, 0, bank[at], 0); continue; }
                    int l = Mathf.Max(i - 1, 0), r = Mathf.Min(i + 1, Width - 1), d = Mathf.Max(k - 1, 0), u = Mathf.Min(k + 1, Depth - 1);
                    map[at] = new Color((psi[u * Width + i] - psi[d * Width + i]) / ((u - d) * Texel), -(psi[k * Width + r] - psi[k * Width + l]) / ((r - l) * Texel), bank[at], foam[at]);
                }
            return map;
        }

        public const int StreamWidth = 1056, StreamDepth = 920;
        public const float StreamTexel = 0.25f;
        public static readonly Vector2 StreamCorner = new Vector2(-118, -36);

        /// <summary>The same picture for the river, the brook and the pond. Their banks are curves, so the current simply follows them: fastest in the middle, all the way down to the lake.</summary>
        public static Color[] Stream(List<Thing> stones)
        {
            var map = new Color[StreamWidth * StreamDepth];
            System.Threading.Tasks.Parallel.For(0, StreamDepth, k =>
            {
                for (int i = 0; i < StreamWidth; i++)
                {
                    float x = StreamCorner.x + (i + 0.5f) * StreamTexel, z = StreamCorner.y + (k + 0.5f) * StreamTexel, river = -Land.FromRiver(x, z), brook = -Land.FromBrook(x, z);
                    bool large = river > brook; float bank = Mathf.Max(river, brook), lean = large ? Land.RiverX(z + 0.5f) - Land.RiverX(z - 0.5f) : Land.BrookX(z + 0.5f) - Land.BrookX(z - 0.5f);
                    float speed = bank <= 0 ? 0 : large ? 0.95f * Mathf.SmoothStep(0.1f, 1, bank / 3) : z > Land.Pond.z - Land.Pond.y ? 0.05f : 0.6f * Mathf.SmoothStep(0.3f, 1, bank);
                    var way = new Vector2(-lean, -1) * (speed / Mathf.Sqrt(1 + lean * lean));
                    map[k * StreamWidth + i] = new Color(way.x, way.y, Mathf.Max(bank, Land.Shore(x) - z), 0);   // the lake too, so that its own map takes over without a seam
                }
            });
            foreach (var t in stones) Stand(map, Reach(t), t);
            return map;
        }

        /// <summary>The texels around something that stands in river or brook.</summary>
        public static RectInt Reach(Thing t)
        {
            var low = (t.at - Vector2.one * (4 * t.radius + 1.2f) - StreamCorner) / StreamTexel; var high = (t.at + Vector2.one * (4 * t.radius + 1.2f) - StreamCorner) / StreamTexel;
            var area = new RectInt { min = Vector2Int.FloorToInt(low), max = Vector2Int.CeilToInt(high) };
            area.ClampToBounds(new RectInt(0, 0, StreamWidth, StreamDepth));
            return area;
        }

        /// <summary>Leads the water around a stone, as around a cylinder, and draws the foam where they meet. The map is the whole picture or, with its origin at area, only that part.</summary>
        public static void Stand(Color[] map, RectInt area, Thing t)
        {
            bool whole = map.Length == StreamWidth * StreamDepth;
            for (int k = area.yMin; k < area.yMax; k++)
                for (int i = area.xMin; i < area.xMax; i++)
                {
                    int at = whole ? k * StreamWidth + i : (k - area.yMin) * area.width + i - area.xMin; var c = map[at];
                    var d = StreamCorner + new Vector2(i + 0.5f, k + 0.5f) * StreamTexel - t.at; float far = d.magnitude; var v = new Vector2(c.r, c.g);
                    if (far < t.radius) v *= 1 - t.hold;
                    else
                    {
                        float push = t.hold * t.radius * t.radius / (far * far) * (1 - Mathf.SmoothStep(0, 1, (far / t.radius - 2) / 2)); var away = d / far;
                        v = Vector2.ClampMagnitude(v - push * (2 * Vector2.Dot(v, away) * away - v), 1.4f);
                    }
                    // foam where the water meets the stone, and a tail downstream
                    float r = Mathf.Sqrt(d.x * d.x + d.y * d.y * (d.y > 0 ? 1 : 0.3f)), foam = Mathf.Max(t.hold, t.foam) * 0.9f * (1 - Mathf.Clamp01((r - t.radius) / (t.hold > 0 ? 0.7f : 0.4f)));
                    map[at] = new Color(v.x, v.y, c.b, Mathf.Max(c.a, foam));
                }
        }

        /// <summary>Where the surface of a rock goes through the water: pieces of a line, the rock always on the same side.</summary>
        public static List<(Vector2 a, Vector2 b)> Rim(GameObject rock)
        {
            var rim = new List<(Vector2, Vector2)>();
            foreach (var f in rock.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = f.sharedMesh; var own = f.GetComponent<Renderer>().sharedMaterials;
                var corners = Array.ConvertAll(mesh.vertices, f.transform.TransformPoint);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (own[s].name.EndsWith("_ivy")) continue;   // cards, not a body
                    var t = mesh.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector2 into = default, outOf = default; bool cut = false;
                        for (int e = 0; e < 3; e++)
                        {
                            Vector3 a = corners[t[i + e]], b = corners[t[i + (e + 1) % 3]];
                            if (a.y < Lake.Level == b.y < Lake.Level) continue;
                            var p = Vector3.Lerp(a, b, (Lake.Level - a.y) / (b.y - a.y)); cut = true;
                            if (a.y < Lake.Level) outOf = new Vector2(p.x, p.z); else into = new Vector2(p.x, p.z);
                        }
                        if (cut) rim.Add((outOf, into));
                    }
                }
            }
            return rim;
        }

        /// <summary>Counts how often the rim goes around a point, so stones may overlap.</summary>
        public static bool Inside(List<(Vector2 a, Vector2 b)> rim, float x, float z)
        {
            int turns = 0;
            foreach (var (a, b) in rim) if (a.y <= z != b.y <= z && a.x + (z - a.y) / (b.y - a.y) * (b.x - a.x) > x) turns += b.y > a.y ? 1 : -1;
            return turns != 0;
        }

        static Vector2 Point(int i) => Corner + new Vector2(i % Width + 0.5f, i / Width + 0.5f) * Texel;

        /// <summary>The sum of the speed from the bank out to d: slow at the bank, fastest five metres out, almost calm from thirty metres on.</summary>
        static float Potential(float d)
        {
            float sum = 0; const float step = 0.25f;
            for (float x = 0; x < d; x += step) sum += Mathf.Min(step, d - x) * Along(x + Mathf.Min(step, d - x) / 2);
            return sum;
        }
        static float Along(float d) => Speed * Mathf.SmoothStep(0.05f, 1, d / 4) * Mathf.Lerp(1, 0.12f, Mathf.SmoothStep(0, 1, (d - 6) / 24));

        static float At(float[] f, Vector2 p) { var c = (p - Corner) / Texel; return f[Mathf.Clamp((int)c.y, 0, Depth - 1) * Width + Mathf.Clamp((int)c.x, 0, Width - 1)]; }

        static void Around(Vector2 p, float reach, Action<int, float> change)
        {
            var low = (p - Vector2.one * reach - Corner) / Texel; var high = (p + Vector2.one * reach - Corner) / Texel;
            for (int k = Mathf.Max(0, (int)low.y); k <= Mathf.Min(Depth - 1, (int)high.y); k++)
                for (int i = Mathf.Max(0, (int)low.x); i <= Mathf.Min(Width - 1, (int)high.x); i++)
                {
                    int at = k * Width + i; float r = (Point(at) - p).magnitude;
                    if (r < reach) change(at, r);
                }
        }

        /// <summary>Distance to the line where the ground dips under the water: exact beside it, spread from there in two sweeps.</summary>
        static float[] Bank(Func<float, float, float> ground)
        {
            var above = new float[Width * Depth]; var far = new float[above.Length];
            for (int i = 0; i < above.Length; i++) { var p = Point(i); above[i] = ground(p.x, p.y) - Lake.Level; far[i] = 1000; }
            void Beside(int a, int b) { if (above[a] > 0 == above[b] > 0) return; float share = above[a] / (above[a] - above[b]); far[a] = Mathf.Min(far[a], share * Texel); far[b] = Mathf.Min(far[b], (1 - share) * Texel); }
            for (int k = 0; k < Depth; k++) for (int i = 0; i < Width; i++) { int at = k * Width + i; if (i > 0) Beside(at, at - 1); if (k > 0) Beside(at, at - Width); }
            void Spread(int i, int k, int di, int dk) { int x = i + di, y = k + dk; if (x >= 0 && y >= 0 && x < Width && y < Depth) far[k * Width + i] = Mathf.Min(far[k * Width + i], far[y * Width + x] + Texel * (di != 0 && dk != 0 ? 1.4142f : 1)); }
            for (int k = 0; k < Depth; k++) for (int i = 0; i < Width; i++) { Spread(i, k, -1, 0); Spread(i, k, -1, -1); Spread(i, k, 0, -1); Spread(i, k, 1, -1); }
            for (int k = Depth - 1; k >= 0; k--) for (int i = Width - 1; i >= 0; i--) { Spread(i, k, 1, 0); Spread(i, k, 1, 1); Spread(i, k, 0, 1); Spread(i, k, -1, 1); }
            for (int i = 0; i < far.Length; i++) if (above[i] > 0) far[i] = -far[i];
            return far;
        }
    }
}
