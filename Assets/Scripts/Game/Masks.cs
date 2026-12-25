using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>
    /// Draws the cut-out shapes of leaves, needles, grass, ears and reed from a few straight edged polygons, as if cut from paper.
    /// The texture holds the distance to the edge, 0.5 is the edge itself, so it stays sharp up close. Every plant is rooted at the bottom edge.
    /// </summary>
    public static class Masks
    {
        public const int Size = 128, Levels = 6;   // bis 4 x 4 Punkte, kleiner bleibt von der Form nichts übrig
        static readonly Dictionary<string, Texture2D> made = new Dictionary<string, Texture2D>();

        public static Texture2D Get(string name)
        {
            if (made.TryGetValue(name, out var t) && t != null) return t;
            t = new Texture2D(Size, Size, TextureFormat.R8, Levels, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var level = Draw(Shapes(name)); float share = Share(level, 0.5f);
            for (int i = 0, n = Size; i < Levels; i++, n /= 2)
            {
                if (i > 0) level = Half(level, n);
                // jede Stufe behält so viel Fläche wie die erste, sonst wird das Laub in der Ferne dünn
                float shift = i == 0 ? 0 : 0.5f - Edge(level, share);
                t.SetPixelData(System.Array.ConvertAll(level, a => (byte)Mathf.RoundToInt(Mathf.Clamp01(a + shift) * 255)), i);
            }
            t.Apply(false);
            return made[name] = t;
        }

        /// <summary>Share of the points above the edge.</summary>
        public static float Share(float[] a, float edge) { int n = 0; foreach (float x in a) if (x > edge) n++; return (float)n / a.Length; }

        static float Edge(float[] a, float share)
        {
            var s = (float[])a.Clone(); System.Array.Sort(s);
            int cut = Mathf.Clamp(Mathf.RoundToInt((1 - share) * s.Length), 1, s.Length - 1);
            return (s[cut - 1] + s[cut]) / 2;
        }

        static float[] Half(float[] a, int n)
        {
            var h = new float[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int i = y * 2 * n * 2 + x * 2; h[y * n + x] = (a[i] + a[i + 1] + a[i + 2 * n] + a[i + 2 * n + 1]) / 4; }
            return h;
        }

        static float[] Draw(List<Vector2[]> shapes)
        {
            var a = new float[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f) / Size; float d = 1;
                    foreach (var s in shapes) d = Mathf.Min(d, Distance(s, p));
                    a[y * Size + x] = Mathf.Clamp01(0.5f - d * Size / 8);
                }
            return a;
        }

        /// <summary>Distance to the edge of a polygon, negative inside.</summary>
        static float Distance(Vector2[] s, Vector2 p)
        {
            float d = float.MaxValue; bool inside = false;
            for (int i = 0, j = s.Length - 1; i < s.Length; j = i++)
            {
                Vector2 e = s[j] - s[i], w = p - s[i];
                d = Mathf.Min(d, (w - e * Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude)).sqrMagnitude);
                if (s[i].y > p.y != s[j].y > p.y && p.x < e.x * w.y / e.y + s[i].x) inside = !inside;
            }
            return Mathf.Sqrt(d) * (inside ? -1 : 1);
        }

        static List<Vector2[]> Shapes(string name)
        {
            var s = new List<Vector2[]>();
            // Blatt mit fünf Ecken: angle ist die Neigung zur Seite, wide die breiteste Stelle
            void Leaf(float x, float y, float angle, float length, float width, float wide = 0.45f)
            {
                var d = new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad)) * length; var o = new Vector2(d.y, -d.x).normalized * width / 2; var b = new Vector2(x, y);
                s.Add(new[] { b, b + d * wide + o, b + d, b + d * wide - o });
            }
            // Halm: unten breit, in der Mitte geknickt, oben spitz
            void Blade(float x, float width, float mx, float my, float tx, float ty) =>
                s.Add(new[] { new Vector2(x - width / 2, -0.05f), new Vector2(x + width / 2, -0.05f), new Vector2(mx + width * 0.4f, my), new Vector2(tx, ty), new Vector2(mx - width * 0.4f, my) });
            switch (name)
            {
                case "broad":
                    Blade(0.5f, 0.05f, 0.5f, 0.4f, 0.5f, 0.75f);
                    Leaf(0.5f, 0.12f, -78, 0.42f, 0.25f); Leaf(0.5f, 0.16f, 72, 0.44f, 0.26f);
                    Leaf(0.5f, 0.34f, -56, 0.5f, 0.27f); Leaf(0.5f, 0.38f, 52, 0.5f, 0.28f);
                    Leaf(0.5f, 0.56f, -26, 0.42f, 0.24f); Leaf(0.5f, 0.55f, 24, 0.43f, 0.24f);
                    break;
                case "needle":
                    Blade(0.5f, 0.09f, 0.5f, 0.5f, 0.5f, 0.97f);
                    for (int i = 0; i < 9; i++)
                        for (int side = -1; side < 2; side += 2) Leaf(0.5f, 0.03f + i * 0.085f + side * 0.015f, side * (58 - i * 2.5f), 0.5f - i * 0.03f, 0.085f, 0.35f);
                    break;
                case "tuft":
                    Blade(0.5f, 0.11f, 0.5f, 0.5f, 0.54f, 0.97f); Blade(0.4f, 0.1f, 0.33f, 0.42f, 0.24f, 0.84f); Blade(0.6f, 0.1f, 0.68f, 0.4f, 0.8f, 0.78f);
                    Blade(0.3f, 0.09f, 0.18f, 0.3f, 0.05f, 0.55f); Blade(0.7f, 0.09f, 0.83f, 0.27f, 0.96f, 0.48f); Blade(0.46f, 0.08f, 0.42f, 0.3f, 0.4f, 0.62f);
                    break;
                case "clump":   // lower and wider than a tuft, with one stalk of seeds
                    Blade(0.42f, 0.1f, 0.36f, 0.34f, 0.3f, 0.7f); Blade(0.56f, 0.1f, 0.6f, 0.3f, 0.66f, 0.6f); Blade(0.3f, 0.1f, 0.18f, 0.24f, 0.04f, 0.42f); Blade(0.7f, 0.1f, 0.83f, 0.2f, 0.97f, 0.34f);
                    Blade(0.36f, 0.09f, 0.26f, 0.2f, 0.16f, 0.3f); Blade(0.64f, 0.09f, 0.75f, 0.28f, 0.84f, 0.52f);
                    Blade(0.5f, 0.045f, 0.5f, 0.45f, 0.47f, 0.9f); Leaf(0.485f, 0.66f, -4, 0.32f, 0.075f, 0.35f);
                    break;
                case "wheat":
                    foreach (var (x, top) in new[] { (0.2f, 0.88f), (0.5f, 0.97f), (0.8f, 0.84f) })
                    {
                        Blade(x, 0.035f, x, 0.4f, x, top - 0.1f);
                        for (int i = 0; i < 4; i++) for (int side = -1; side < 2; side += 2) Leaf(x, top - 0.3f + i * 0.055f, side * 30, 0.14f, 0.095f);
                        Leaf(x, top - 0.12f, 0, 0.12f, 0.06f);
                    }
                    Blade(0.22f, 0.05f, 0.3f, 0.36f, 0.38f, 0.5f); Blade(0.78f, 0.05f, 0.7f, 0.3f, 0.62f, 0.42f);
                    break;
                case "fern":   // three bent fronds, their leaflets shorter towards the tip
                    foreach (var (bend, tall) in new[] { (-0.42f, 0.62f), (0.03f, 0.95f), (0.42f, 0.66f) })
                        for (int i = 0; i < 9; i++)
                        {
                            float t = (i + 1) / 9.5f, next = t + 0.12f; Vector2 On(float u) => new Vector2(0.5f + bend * u * (0.35f + 0.65f * u), tall * u * (1.25f - 0.25f * u * u));
                            var p = On(t); var q = On(next); float turn = Mathf.Atan2(q.x - p.x, q.y - p.y) * Mathf.Rad2Deg, size = 0.2f * (1 - 0.75f * t) + 0.03f;
                            Leaf(p.x, p.y, turn + 62, size, 0.075f, 0.4f); Leaf(p.x, p.y, turn - 62, size, 0.075f, 0.4f);
                            var b = On(t - 0.1f); s.Add(new[] { b - new Vector2(0.012f, 0), b + new Vector2(0.012f, 0), p + new Vector2(0.01f, 0), p - new Vector2(0.01f, 0) });
                        }
                    break;
                case "bloom":   // heads of five petals on thin stalks
                    foreach (var (x, y, foot) in new[] { (0.2f, 0.66f, 0.42f), (0.52f, 0.86f, 0.5f), (0.8f, 0.7f, 0.56f) })
                    {
                        s.Add(new[] { new Vector2(foot - 0.012f, 0), new Vector2(foot + 0.012f, 0), new Vector2(x + 0.012f, y), new Vector2(x - 0.012f, y) });
                        for (int i = 0; i < 5; i++) Leaf(x, y, i * 72, 0.135f, 0.11f, 0.6f);
                    }
                    break;
                case "blade":
                    Blade(0.5f, 0.1f, 0.47f, 0.6f, 0.58f, 0.98f); Blade(0.36f, 0.1f, 0.25f, 0.5f, 0.06f, 0.8f); Blade(0.64f, 0.1f, 0.74f, 0.45f, 0.95f, 0.66f);
                    break;
                case "ivy":   // leaves with three points, close together
                    foreach (var (x, y, turn, size) in new[] { (0.5f, 0.04f, 4f, 0.3f), (0.22f, 0.14f, -38f, 0.3f), (0.76f, 0.17f, 34f, 0.31f), (0.46f, 0.33f, -12f, 0.32f), (0.16f, 0.44f, -30f, 0.28f), (0.8f, 0.47f, 26f, 0.3f), (0.36f, 0.62f, -18f, 0.3f), (0.64f, 0.66f, 16f, 0.28f) })
                    { Leaf(x, y, turn, size, 0.17f, 0.4f); Leaf(x, y, turn - 48, size * 0.72f, 0.13f, 0.45f); Leaf(x, y, turn + 48, size * 0.72f, 0.13f, 0.45f); }
                    Blade(0.5f, 0.03f, 0.47f, 0.4f, 0.5f, 0.8f);
                    break;
                case "banner":   // cloth with a cut end, root at the top
                    s.Add(new[] { new Vector2(0.06f, -0.05f), new Vector2(0.94f, -0.05f), new Vector2(0.94f, 0.98f), new Vector2(0.5f, 0.8f), new Vector2(0.06f, 0.98f) });
                    break;
                case "sign":   // what is painted on it: a sun over the horns of a bull
                    for (int i = 0; i < 8; i++) Leaf(0.5f, 0.3f, i * 45, 0.24f, 0.09f, 0.5f);
                    s.Add(new[] { new Vector2(0.44f, 0.56f), new Vector2(0.56f, 0.56f), new Vector2(0.53f, 0.74f), new Vector2(0.47f, 0.74f) });
                    foreach (int side in new[] { -1, 1 }) s.Add(new[] { new Vector2(0.5f, 0.57f), new Vector2(0.5f + side * 0.2f, 0.56f), new Vector2(0.5f + side * 0.28f, 0.46f), new Vector2(0.5f + side * 0.25f, 0.62f), new Vector2(0.5f, 0.65f) });
                    foreach (float y in new[] { 0.04f, 0.09f }) s.Add(new[] { new Vector2(0.14f, y), new Vector2(0.86f, y), new Vector2(0.86f, y + 0.025f), new Vector2(0.14f, y + 0.025f) });
                    break;
                default: throw new System.ArgumentException("Maske " + name);
            }
            return s;
        }
    }
}
