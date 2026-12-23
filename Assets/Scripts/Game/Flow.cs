using System;
using System.Collections.Generic;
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

        public struct Thing { public Vector2 at; public float radius, hold; }   // hold: 1 lets no water through, reeds let some

        public static Color[] Map(Func<float, float, float> ground, List<Thing> things)
        {
            var bank = Bank(ground);
            var psi = new float[bank.Length]; var foam = new float[bank.Length];
            for (int i = 0; i < psi.Length; i++) psi[i] = -Potential(Mathf.Lerp(bank[i], World.ShoreZ + 2 - Point(i).y, Mathf.SmoothStep(0, 1, bank[i] / 9)));   // further out the bends of the bank are forgotten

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
                Around(t.at, reach, (i, r) => foam[i] = Mathf.Max(foam[i], t.hold * (1 - Mathf.Clamp01((r - t.radius) / 0.35f))));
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
