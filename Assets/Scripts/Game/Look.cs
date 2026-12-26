using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Villages
{
    /// <summary>The look of all menus and displays: thatch, posts, planks and icons, drawn as flat polygons in the colours of the village.</summary>
    public static class Look
    {
        public static readonly Color Linen = Hex("F3E6C8"), Dim = Hex("CDB48E"), Ink = Hex("35200F"), Wall = Hex("3B281C"), Slab = Hex("523826"), Dull = Hex("4B3A2E");
        static readonly Color Light = Hex("FFD696");
        public const float RoofHeight = 96;
        static Font head, body;

        static Color Hex(string code) => ColorUtility.TryParseHtmlString("#" + code, out var c) ? c : Color.magenta;
        /// <summary>The same colour with another opacity.</summary>
        public static Color Fade(Color c, float a) { c.a = a; return c; }
        /// <summary>Darker below 0, lighter above.</summary>
        public static Color Shade(Color c, float f) { var s = f < 0 ? c * (1 + f) : Color.Lerp(c, Color.white, f); s.a = c.a; return s; }
        /// <summary>A colour of the village, darker below 0, lighter above.</summary>
        public static Color Shade(string name, float f) => Shade(Art.Col(name), f);
        /// <summary>Always the same number between 0 and 1 for the same seed, so nothing flickers when it is drawn again.</summary>
        public static float Rnd(float seed) => Mathf.Repeat(Mathf.Sin(seed * 12.71f + 3.17f) * 4375.85f, 1);

        /// <summary>The hewn letters for titles and buttons, or the plain ones for reading.</summary>
        public static void Letters(VisualElement e, bool hewn)
        {
            if (head == null) { head = Resources.Load<Font>("Fonts/Skranji-Bold"); body = Resources.Load<Font>("Fonts/AlegreyaSans-Medium"); }
            e.style.unityFontDefinition = FontDefinition.FromFont(hewn ? head : body);
        }

        /// <summary>Lets a drawing fill an element, behind its children.</summary>
        public static T Paint<T>(T e, Action<Painter2D, float, float> draw) where T : VisualElement
        {
            e.generateVisualContent += c => { float w = e.layout.width, h = e.layout.height; if (w > 1 && h > 1) draw(c.painter2D, w, h); };
            return e;
        }

        /// <summary>A filled polygon from pairs of x and y.</summary>
        public static void Poly(Painter2D p, Color c, params float[] xy)
        {
            p.fillColor = c; p.BeginPath(); p.MoveTo(new Vector2(xy[0], xy[1]));
            for (int i = 2; i < xy.Length; i += 2) p.LineTo(new Vector2(xy[i], xy[i + 1]));
            p.ClosePath(); p.Fill();
        }

        // ---------- Bauteile ----------
        /// <summary>A clay wall of flat facets.</summary>
        public static void Facets(Painter2D p, float x, float y, float w, float h, Color c, float cell = 130)
        {
            Poly(p, c, x, y, x + w, y, x + w, y + h, x, y + h);
            int nx = Mathf.Max(1, Mathf.RoundToInt(w / cell)), ny = Mathf.Max(1, Mathf.RoundToInt(h / cell));
            Vector2 At(int i, int j) => new Vector2(x + w * (i + (i > 0 && i < nx ? (Rnd(i * 7 + j * 13) - 0.5f) * 0.7f : 0)) / nx, y + h * (j + (j > 0 && j < ny ? (Rnd(i * 5 + j * 17 + 3) - 0.5f) * 0.7f : 0)) / ny);
            void Tri(float seed, Vector2 a, Vector2 b, Vector2 d) { float f = (Rnd(seed) - 0.45f) * 0.1f; Poly(p, f > 0 ? Fade(Light, f * 0.35f) : new Color(0, 0, 0, -3 * f), a.x, a.y, b.x, b.y, d.x, d.y); }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++) { Tri(i * 31 + j * 57, At(i, j), At(i + 1, j), At(i + 1, j + 1)); Tri(i * 31 + j * 57 + 9, At(i, j), At(i + 1, j + 1), At(i, j + 1)); }
        }

        static void Post(Painter2D p, float x, float y, float w, float h)
        {
            Poly(p, Shade("oak", -0.12f), x, y, x + w, y, x + w - 1, y + h, x + 1, y + h);
            Poly(p, Shade("oak", 0.1f), x, y, x + w * 0.34f, y, x + w * 0.3f, y + h, x + 1, y + h);
            Poly(p, Shade("oak", -0.38f), x + w * 0.72f, y, x + w, y, x + w - 1, y + h, x + w * 0.76f, y + h);
            for (float q = y + 40 + Rnd(x) * 30; q < y + h - 80; q += 90) Poly(p, Shade("oakDark", -0.1f), x + w * 0.4f, q, x + w * 0.52f, q + 14, x + w * 0.42f, q + 40);
            for (float q = y + h - 34; q < y + h - 17; q += 6) Poly(p, Art.Col(q > y + h - 30 && q < y + h - 24 ? "thatchDark" : "thatch"), x - 3, q + 2, x + w + 3, q - 2, x + w + 3, q + 3, x - 3, q + 7);   // rope
        }

        static void Roof(Painter2D p, float x, float y, float w, float h)
        {
            const int rows = 3; float inset = h * 0.42f; int n = Mathf.RoundToInt(w / 24);
            Poly(p, Shade("thatchDark", -0.45f), x + inset, y + 4, x + w - inset, y + 4, x + w - 4, y + h - 10, x + 4, y + h - 10);
            for (int r = rows - 1; r >= 0; r--)
            {
                float t0 = r / (float)rows, t1 = (r + 1f) / rows, top = y + h * t0 * 0.9f, end = y + h * t1 * 0.9f + 6;
                float Top(float t) => Mathf.Lerp(x + inset * (1 - t0), x + w - inset * (1 - t0), t);
                float End(float t) => Mathf.Lerp(x + inset * (1 - t1), x + w - inset * (1 - t1), t);
                for (int i = 0; i < n; i++)
                {
                    float seed = r * 97 + i, a = i / (float)n, b = (i + 1f) / n, low = end + Rnd(seed) * 9;
                    Poly(p, Shade((i + r) % 3 == 0 ? "thatchDark" : "thatch", (Rnd(seed + 5) - 0.6f) * 0.22f), Top(a), top, Top(b) + 0.6f, top, End(b) + 0.6f, low - 4, End((a + b) / 2), low + 4, End(a), low - 2);
                    Poly(p, Fade(Shade("thatchDark", -0.35f), 0.5f), End(b) - 3, low - 12, End(b) + 0.6f, top + 8, End(b) + 0.6f, low - 4);
                }
            }
            Poly(p, Shade("oakDark", 0.05f), x + inset - 16, y - 4, x + w - inset + 14, y - 6, x + w - inset + 18, y + 5, x + inset - 14, y + 8);
            Poly(p, Shade("oak", 0.15f), x + inset - 16, y - 4, x + w - inset + 14, y - 6, x + w - inset + 15, y - 2, x + inset - 15, y);
        }

        /// <summary>A house front that holds a whole window: thatched roof, two posts, clay wall.</summary>
        public static void House(Painter2D p, float w, float h, float roof)
        {
            Poly(p, new Color(0.04f, 0.02f, 0, 0.35f), 30, roof, w - 14, roof, w - 14, h + 12, 30, h + 12);
            Facets(p, 28, roof - 30, w - 56, h - roof + 26, Wall);
            Poly(p, new Color(0, 0, 0, 0.3f), 28, roof - 10, w - 28, roof - 10, w - 28, roof + 22, 28, roof + 10);
            Post(p, 16, roof - 30, 28, h - roof + 30); Post(p, w - 44, roof - 30, 28, h - roof + 30);
            Roof(p, -18, 6, w + 36, roof);
        }

        /// <summary>A hewn plank with a light cut end.</summary>
        public static void Board(Painter2D p, float w, float h, Color c, float seed)
        {
            float J(int n) => (Rnd(seed + n) - 0.5f) * 5;
            var a = new[] { 3 + J(1), 1, w - 4 + J(2), J(3) * 0.4f + 1, w + J(4) * 0.5f, h * 0.5f, w - 3 + J(5), h - 2, 2 + J(6), h - 1 + J(7) * 0.3f, J(8) * 0.4f, h * 0.55f };
            Poly(p, new Color(0.06f, 0.03f, 0.01f, 0.45f), a[0] + 1, a[1] + 5, a[2] + 1, a[3] + 5, a[4] + 1, a[5] + 5, a[6] + 1, a[7] + 5, a[8] + 1, a[9] + 5, a[10] + 1, a[11] + 5);
            Poly(p, c, a);
            Poly(p, Fade(Light, 0.22f), a[0], a[1], a[2], a[3], a[2] - 4, a[3] + 4, a[0] + 5, a[1] + 5);
            Poly(p, new Color(0.08f, 0.03f, 0, 0.24f), a[10], a[11] - h * 0.12f, a[4], a[5] + h * 0.24f, a[6], a[7], a[8], a[9]);
            for (int i = 0; i < w / 140 && w > 120; i++)
            {
                float x = 20 + Rnd(seed + i * 3) * (w - 120), y = h * (0.22f + 0.5f * Rnd(seed + i * 5)), l = (50 + Rnd(seed + i) * 90) / 2;
                Poly(p, new Color(0.16f, 0.07f, 0.02f, 0.2f), x, y, x + l, y - 1.5f, Mathf.Min(x + 2 * l, w - 14), y + 1, x + l, y + 1.5f);
            }
            float cut = Mathf.Min(8, h * 0.13f);
            Poly(p, Fade(Shade("cut", -0.1f), 0.75f), a[2] - cut, a[3] + 1, a[2], a[3], a[4], a[5], a[6], a[7], a[6] - cut, a[7]);
        }

        /// <summary>A speech bubble of light linen with a tip in the middle below.</summary>
        public static void Balloon(Painter2D p, float w, float h)
        {
            const float tip = 13; float b = h - tip;
            Poly(p, new Color(0.06f, 0.03f, 0.01f, 0.4f), 6, 5, w - 4, 6, w + 1, b * 0.5f, w - 5, b + 4, w / 2 + 11, b + 4, w / 2 + 1, h + 3, w / 2 - 9, b + 4, 5, b + 4, 1, b * 0.5f);
            Poly(p, Linen, 5, 1, w - 6, 0, w, b * 0.48f, w - 5, b, w / 2 + 10, b, w / 2, h, w / 2 - 10, b, 6, b - 1, 0, b * 0.52f);
            Poly(p, new Color(1, 1, 1, 0.35f), 5, 1, w - 6, 0, w - 10, 5, 9, 5);
        }

        /// <summary>A bar as a row of sharpened stakes, the first ones glowing.</summary>
        public static void Stakes(Painter2D p, float w, float h, int lit, Color c)
        {
            int n = StakeCount(w); float s = w / n;
            for (int i = 0; i < n; i++)
            {
                float x = i * s, y = Rnd(i) * 3;
                Poly(p, i < lit ? c : Dull, x + 1, y + 4, x + s / 2, y - 1, x + s - 1, y + 4, x + s - 1, h, x + 1, h);
                Poly(p, i < lit ? Fade(Shade("flame", -0.4f), 0.4f) : new Color(0, 0, 0, 0.25f), x + s * 0.55f, y, x + s - 1, y + 4, x + s - 1, h, x + s * 0.55f, h);
            }
            Poly(p, new Color(0.12f, 0.06f, 0.02f, 0.55f), 0, h * 0.62f, w, h * 0.6f, w, h * 0.74f, 0, h * 0.76f);
        }
        public static int StakeCount(float w) => Mathf.Max(1, Mathf.RoundToInt(w / 11));

        // ---------- Zeichen ----------
        /// <summary>Icons on a grid of 24, each polygon as "colour x,y x,y ...".</summary>
        static readonly Dictionary<string, string[]> Icons = new Dictionary<string, string[]>
        {
            { "shell", new[] { "thatch 12,3 20,8 22,15 17,20 7,20 2,15 4,8", "cut 12,4 14,19 10,19", "cut 5,9 8,19 6,19 3,15", "cut 19,9 21,15 18,19 16,19", "daub 8,19 16,19 14,22 10,22" } },
            { "price", new[] { "white 12,3 20,8 22,15 17,20 7,20 2,15 4,8", "hide 12,5 13.5,19 10.5,19", "hide 6,9 9,19 7,19 4.5,14", "hide 18,9 19.5,14 17,19 15,19", "oak 8,19 16,19 14,22 10,22" } },   // the shell on a glowing plank
            { "people", new[] { "daub 12,2 16,5 15,10 12,12 9,10 8,5", "oakDark 12,1 16,4 16,6 8,6 8,4", "hide 7,13 17,13 20,23 4,23", "ember 6,17 18,17 18.5,19 5.5,19" } },
            { "log", new[] { "oak 3,14 17,5 21,11 7,20", "oakDark 5,17 19,8 21,11 7,20", "cut 3,14 6,13 8,17 7,20 4,19" } },
            { "post", new[] { "oak 6,6 9,2 12,6 12,22 6,22", "oakDark 9,2 12,6 12,22 9,22", "oak 13,8 16,4 19,8 19,22 13,22", "oakDark 16,4 19,8 19,22 16,22" } },
            { "rods", new[] { "leaf 5,22 8,2 10,3 7,22", "reed 10,22 12,1 14,2 12,22", "leaf 14,22 17,3 19,4 16,22", "thatch 4,13 18,12 18,15 4,16" } },
            { "clay", new[] { "clay 2,19 5,11 11,7 18,9 22,18 17,21 6,21", "daub 5,11 11,7 13,13 8,16", "daub 18,9 13,13 16,17 20,14" } },
            { "daub", new[] { "daub 3,9 14,5 21,9 21,18 10,22 3,18", "clay 10,13 21,9 21,18 10,22", "thatch 5,14 9,15 9,16 5,15", "thatch 13,16 18,13 18,14 13,17", "thatch 10,8 14,9 14,10 10,9" } },
            { "reed", new[] { "reed 4,22 8,3 11,3 10,22", "thatchDark 9,22 11,2 14,2 14,22", "reed 13,22 15,3 18,4 19,22", "oakDark 5,13 18,13 18,16 5,16" } },
            { "thatch", new[] { "thatch 5,2 19,2 22,20 17,22 12,20 7,22 2,20", "thatchDark 9,2 12,2 12,20 7,22", "thatchDark 16,2 19,2 22,20 17,22", "oakDark 4,8 20,8 20,11 4,11" } },
            { "grain", new[] { "thatchDark 11,8 13,8 13,22 11,22", "thatch 6,10 8,9 12,20 11,22", "thatch 18,10 16,9 12,20 13,22", "wheat 12,1 15,6 12,12 9,6", "wheat 5,3 9,7 8,13 4,9", "wheat 19,3 15,7 16,13 20,9", "oakDark 8,16 16,16 16,18 8,18" } },
            { "bread", new[] { "hide 3,13 5,8 10,5 16,6 21,10 22,15 19,19 6,19", "oakDark 3,15 22,15 19,19 6,19", "wheat 7,9 9,8 11,13 9,14", "wheat 12,7 14,7 15,12 13,13", "wheat 17,8 18,9 19,13 17,13" } },
            { "axe", new[] { "oak 10,6 13,5 16,22 13,23", "stone 3,5 10,3 17,4 19,8 11,10 4,12", "white 3,5 6,4 7,11 4,12" } },
            { "basket", new[] { "thatchDark 3,10 21,10 18,22 6,22", "thatch 3,10 21,10 20,13 4,13", "thatch 5,16 19,16 18.5,19 5.5,19", "oak 5,10 8,3 16,3 19,10 17,10 14.5,5 9.5,5 7,10" } },
            { "shoes", new[] { "hide 6,4 13,4 13,13 21,16 22,20 5,20", "oakDark 5,20 22,20 21,22 5,22", "white 5,3 14,3 14,7 5,7" } },
            { "slots", new[] { "oak 2,10 22,10 22,14 2,14", "oakDark 4,14 7,14 7,22 4,22", "oakDark 17,14 20,14 20,22 17,22", "cut 7,5 17,5 17,10 7,10" } },
            { "lore", new[] { "flame 12,1 17,9 18,15 12,18 6,15 7,9", "ember 12,7 15,13 12,17 9,13", "oakDark 3,18 20,21 20,23 3,20", "oak 21,18 4,21 4,23 21,20" } },
            { "hands", new[] { "daub 7,12 5,5 7,4 9,9 9,2 11,2 12,9 14,2 16,3 15,10 18,6 20,7 17,16 14,20 14,23 8,23 8,19", "hide 8,19 14,19 14,23 8,23" } },
            { "stone", new[] { "stoneDark 2,17 5,8 12,4 20,8 22,16 17,21 6,21", "stone 5,8 12,4 14,12 8,15", "stone 14,12 20,8 22,16 16,18", "stoneDark 8,15 14,12 16,18 10,20" } },
            { "tile", new[] { "tileDark 3,9 8,5 21,9 21,20 16,22 3,18", "tile 5,4 19,4 21,17 12,20 3,17", "tileLight 7,4 11,4 9,18 3,17 5,4" } },
            { "ore", new[] { "oakDark 2,18 5,9 12,5 20,9 22,17 17,21 6,21", "ore 5,9 12,5 14,12 8,15", "stoneDark 14,12 20,9 22,17 16,18", "ore 8,15 14,12 16,18 10,20", "tileLight 9,8 12,7 12.5,10 10,11", "tileLight 16,13 19,12 19,15 17,15.5" } },
            { "metal", new[] { "stoneDark 2,20 5,13 13,13 16,20", "bronze 4.5,14 13,14 14,17 4,17", "stoneDark 9,20 12,13 20,13 23,20", "bronze 11.5,14 20,14 21,17 11,17", "stoneDark 5,12 8,5 16,5 19,12", "bronze 7.5,6 16,6 17,9.5 7,9.5", "flame 8.5,6.5 13,6.5 13,7.5 8.3,7.5" } },
            { "songs", new[] { "hide 4,7 20,7 17,21 7,21", "cut 4,7 8,4 16,4 20,7 16,10 8,10", "oakDark 7,10 9,10 11,21 9,21", "oakDark 15,10 17,10 15,21 13,21" } },
            { "house", new[] { "daub 5,12 19,12 19,21 5,21", "oakDark 10,14 14,14 14,21 10,21", "thatch 12,2 23,13 19,14 12,7 5,14 1,13" } },
            { "tree", new[] { "oakDark 11,14 13,14 14,23 10,23", "leaf 12,1 20,8 18,15 6,15 4,8", "reed 12,1 12,15 6,15 4,8" } },
            { "mouseL", new[] { "white 6,6 9,3 15,3 18,6 18,18 15,22 9,22 6,18", "ember 6,6 9,3 11.5,3 11.5,11 6,11", "stoneDark 11.5,3 12.5,3 12.5,11 11.5,11", "stoneDark 6,11 18,11 18,12 6,12" } },
            { "mouseR", new[] { "white 6,6 9,3 15,3 18,6 18,18 15,22 9,22 6,18", "ember 12.5,3 15,3 18,6 18,11 12.5,11", "stoneDark 11.5,3 12.5,3 12.5,11 11.5,11", "stoneDark 6,11 18,11 18,12 6,12" } },
            { "mouseM", new[] { "white 6,6 9,3 15,3 18,6 18,18 15,22 9,22 6,18", "stoneDark 6,11 18,11 18,12 6,12", "stoneDark 11.5,3 12.5,3 12.5,11 11.5,11", "ember 10,4 14,4 14,10 10,10" } },
            { "fire", new[] { "flame 12,1 18,11 17,18 7,18 6,11", "ember 12,8 15,14 13,18 10,18 9,14", "stoneDark 2,18 7,16 9,21 4,22", "stone 15,21 17,16 22,18 20,22", "stone 9,18 15,18 15,22 9,22" } }
        };

        /// <summary>Icon names of the goods, in the order of <see cref="Item"/>.</summary>
        public static readonly string[] Goods = { "log", "post", "rods", "clay", "daub", "reed", "thatch", "stone", "tile", "grain", "ore", "metal" };
        /// <summary>Adds the picture of a good.</summary>
        public static VisualElement Icon(VisualElement parent, Item item, float size) => Icon(parent, Goods[(int)item], size);

        /// <summary>Adds a small picture.</summary>
        public static VisualElement Icon(VisualElement parent, string name, float size)
        {
            var e = Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) =>
            {
                foreach (string line in Icons[name])
                {
                    var part = line.Split(' ', ',');
                    var xy = new float[part.Length - 1]; for (int i = 0; i < xy.Length; i++) xy[i] = float.Parse(part[i + 1], CultureInfo.InvariantCulture) * w / 24;
                    Poly(p, Art.Col(part[0]), xy);
                }
            });
            e.style.width = e.style.height = size; e.style.flexShrink = 0; e.style.marginRight = size * 0.35f; parent.Add(e);
            return e;
        }

        // ---------- Dorf im Kleinen ----------
        static readonly Vector3 Forward = Quaternion.Euler(33, 32, 0) * Vector3.forward, Right = Quaternion.Euler(33, 32, 0) * Vector3.right, Up = Quaternion.Euler(33, 32, 0) * Vector3.up;

        /// <summary>The village as a small model: every part that is placed, and a hint of every part still missing.</summary>
        public static void Model(Painter2D p, float w, float h, Village v)
        {
            // as large as the village: from the camp by the fire to a town on both sides of the river
            Vector3 min = new Vector3(-26, 0, -36), max = new Vector3(26, 0, 18);   // a new village already has its lake
            foreach (var s0 in v.sites) { float r = s0.plan.half.magnitude; min = Vector3.Min(min, s0.plan.pos - new Vector3(r, 0, r)); max = Vector3.Max(max, s0.plan.pos + new Vector3(r, 0, r)); }
            var mid = (min + max) / 2; mid.y = 0; float reach = Mathf.Max(max.x - min.x, max.z - min.z) * 0.6f + 5, s = Mathf.Min(w / (reach * 2.06f), h / (reach * 1.4f));
            Vector2 At(Vector3 q) { q -= mid; return new Vector2(w / 2 + Vector3.Dot(Right, q) * s, h * 0.54f - Vector3.Dot(Up, q) * s); }

            const int n = 18; var rim = new Vector2[n]; var low = new Vector2[n]; var heart = At(mid);
            for (int i = 0; i < n; i++)
            {
                var d = Quaternion.Euler(0, i * 360f / n, 0) * Vector3.forward * (reach * (1 + (Rnd(i) - 0.5f) * 0.05f));
                rim[i] = At(mid + d); low[i] = At(mid + d * 0.93f + Vector3.down * reach * 0.1f);
            }
            for (int i = 0; i < n; i++) { int k = (i + 1) % n; if (rim[i].y + rim[k].y > heart.y * 2 - s * 6) Quad(p, Shade("clay", -0.25f - 0.25f * Rnd(i)), rim[i], rim[k], low[k], low[i]); }
            var ground = new float[n * 2]; for (int i = 0; i < n; i++) { ground[i * 2] = rim[i].x; ground[i * 2 + 1] = rim[i].y; }
            Poly(p, Shade("grass", -0.18f), ground);
            for (int i = 0; i < n; i++) { int k = (i + 1) % n; Poly(p, Shade("grass", (Rnd(i + 40) - 0.7f) * 0.3f), rim[i].x, rim[i].y, rim[k].x, rim[k].y, heart.x, heart.y); }

            var parts = new List<(float depth, Action draw)>();
            // water and forest as they really lie around the village
            float cell = reach / 17;
            for (int i = -17; i < 17; i++) for (int k = -17; k < 17; k++)
            {
                var c = mid + new Vector3((i + 0.5f) * cell, 0, (k + 0.5f) * cell); if ((c - mid).magnitude > reach * 0.95f) continue;
                if (Land.FromWater(c.x, c.z) < 0) { Vector3 x = Vector3.right * cell * 0.52f, z = Vector3.forward * cell * 0.52f; Quad(p, Shade("water", (Rnd(i * 41 + k) - 0.6f) * 0.14f), At(c - x - z), At(c + x - z), At(c + x + z), At(c - x + z)); continue; }
                float luck = Rnd(i * 57 + k * 3 + 900); if (luck > Land.Forest(c.x, c.z) * 0.75f || v.sites.Exists(q => (q.plan.pos - c).magnitude < q.plan.half.magnitude + 1)) continue;
                var foot = At(c + new Vector3(luck - 0.3f, 0, Rnd(luck * 99) - 0.5f) * cell); float tall = (5 + 3 * luck) * s;
                parts.Add((Vector3.Dot(Forward, c), () => { Poly(p, Shade("leaf", -0.25f), foot.x - tall * 0.34f, foot.y, foot.x, foot.y - tall, foot.x + tall * 0.34f, foot.y); Poly(p, Shade("leaf", 0.08f), foot.x - tall * 0.34f, foot.y, foot.x, foot.y - tall, foot.x + tall * 0.04f, foot.y); }));
            }
            var fire = At(Vector3.zero);
            Poly(p, Fade(Art.Col("clay"), 0.6f), fire.x - 3 * s, fire.y, fire.x, fire.y - 1.6f * s, fire.x + 3 * s, fire.y, fire.x, fire.y + 1.6f * s);
            parts.Add((Vector3.Dot(Forward, Vector3.zero), () =>
            {
                Poly(p, Art.Col("flame"), fire.x - 1.1f * s, fire.y, fire.x, fire.y - 3 * s, fire.x + 1.1f * s, fire.y);
                Poly(p, Art.Col("ember"), fire.x - 0.6f * s, fire.y, fire.x, fire.y - 1.8f * s, fire.x + 0.6f * s, fire.y);
            }));
            foreach (var site in v.sites) Collect(p, parts, At, s, site.plan, site.done, v.Placed > 1500);
            Draw(parts);
        }

        static void Quad(Painter2D p, Color c, Vector2 a, Vector2 b, Vector2 d, Vector2 e) => Poly(p, c, a.x, a.y, b.x, b.y, d.x, d.y, e.x, e.y);

        /// <summary>Gathers the parts of a building with their depth. "Hidden" leaves out what clay covers in a finished phase.</summary>
        static void Collect(Painter2D p, List<(float depth, Action draw)> parts, Func<Vector3, Vector2> At, float s, Plan plan, bool[] have, bool hidden)
        {
            bool daubed = hidden && Array.TrueForAll(have, x => x) && plan.slots.Exists(x => x.item == Item.Daub);
            Vector3 ToWorld(Vector3 local) => plan.pos + Quaternion.Euler(0, plan.yaw, 0) * local;
            for (int i = 0; i < have.Length; i++)
            {
                var slot = plan.slots[i]; bool done = have[i]; int seed = i;
                if (daubed && slot.item == Item.Rods) continue;
                Vector3 World(float x, float y) => ToWorld(slot.pos + slot.rot * new Vector3(x * slot.scale.x, y * slot.scale.y, 0));
                if (slot.across != Vector3.zero)   // a part of a baked house: its two longest directions make a plate
                {
                    Vector3 mid0 = ToWorld(slot.Center), a = ToWorld(slot.across) - plan.pos, b = ToWorld(slot.along) - plan.pos;
                    var tone = Art.Col(slot.item switch { Item.Stone => "stone", Item.Tile => i % 3 == 0 ? "tileDark" : "tile", Item.Thatch => i % 3 == 0 ? "thatchDark" : "thatch", Item.Rods => "hide", Item.Daub => plan.epoch >= 7 && plan.id != "pithouse" ? "white" : "daub", Item.Clay => plan.id is "barrow" or "motte" ? "grass" : "clay", Item.Metal => "bronze", _ => "oak" });
                    parts.Add((Vector3.Dot(Forward, mid0), () =>
                    {
                        var flat = Vector3.Cross(a, b).normalized; if (Vector3.Dot(flat, Forward) > 0) flat = -flat;
                        var wide = At(mid0 + a) - At(mid0); var tall = At(mid0 + b) - At(mid0); var at = At(mid0); if (wide.magnitude < 0.45f) wide = new Vector2(-tall.y, tall.x).normalized * 0.45f;
                        Quad(p, done ? Shade(tone, (Rnd(seed) - 0.5f) * 0.12f + Vector3.Dot(flat, new Vector3(-0.75f, 0.6f, -0.28f)) * 0.42f - 0.22f) : Fade(Linen, 0.08f), at - wide - tall, at + wide - tall, at + wide + tall, at - wide + tall);
                    }));
                    continue;
                }
                bool beam = slot.model == "post" || slot.model == "plank" || slot.model == "seat";
                Color c = slot.model.StartsWith("thatch") ? Art.Col(i % 3 == 0 ? "thatchDark" : "thatch") : slot.model.StartsWith("wattle") ? Art.Col("hide") : slot.model.StartsWith("daub") ? Art.Col("daub") : slot.model == "palisade" ? Art.Col("oakDark") : slot.model == "pot" ? Art.Col("tile") : slot.model == "banner" ? Art.Col("linen") : slot.item == Item.Stone ? Art.Col("stone") : slot.model.StartsWith("wheat") ? Art.Col("wheat") : Art.Col("oak");
                parts.Add((Vector3.Dot(Forward, World(0, 0.5f)), () =>
                {
                    if (beam)
                    {
                        Vector2 a = At(World(0, 0)), b = At(World(0, 1)), d = (b - a).normalized;
                        d = new Vector2(-d.y, d.x) * Mathf.Max(slot.scale.x * (slot.model == "plank" ? 0.26f : 1) * s, 0.9f) / 2;
                        Quad(p, done ? Shade(c, (Rnd(seed) - 0.5f) * 0.12f) : Fade(Linen, 0.16f), a + d, b + d, b - d, a - d);
                        return;
                    }
                    Vector3 p0 = World(-0.5f, 0), p1 = World(0.5f, 0), p2 = World(0.5f, 1), p3 = World(-0.5f, 1);
                    var face = Vector3.Cross(p1 - p0, p3 - p0).normalized; if (Vector3.Dot(face, Forward) > 0) face = -face;
                    Quad(p, done ? Shade(c, (Rnd(seed) - 0.5f) * 0.12f + Vector3.Dot(face, new Vector3(-0.75f, 0.6f, -0.28f)) * 0.42f - 0.22f) : Fade(Linen, 0.08f), At(p0), At(p1), At(p2), At(p3));
                }));
            }
        }

        static void Draw(List<(float depth, Action draw)> parts)
        {
            // Reihenfolge der Teile bleibt bei gleicher Tiefe: Lehm liegt über dem Flechtwerk
            var order = new int[parts.Count]; for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => { int d = parts[b].depth.CompareTo(parts[a].depth); return d != 0 ? d : a - b; });
            foreach (int i in order) parts[i].draw();
        }
    }

    /// <summary>A plank to click on. Strong ones glow and carry the main action or the current choice.</summary>
    public class Plank : Button
    {
        readonly VisualElement board; bool over, strong;
        public readonly Label label;

        /// <summary>Marks the main action or the current choice.</summary>
        public bool Strong { get => strong; set { strong = value; Fresh(); } }

        public Plank(string text, Action click)
        {
            clicked += click;
            style.backgroundColor = Color.clear; style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 0;
            style.marginLeft = style.marginRight = style.marginTop = style.marginBottom = 0; style.paddingTop = style.paddingBottom = 0; style.paddingLeft = style.paddingRight = 24;
            style.flexDirection = FlexDirection.Row; style.alignItems = Align.Center; style.flexShrink = 0; style.opacity = 1;
            float seed = text.Length * 7 + (text.Length > 0 ? text[0] : 0);
            board = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) =>
            {
                var c = !enabledSelf ? Look.Dull : Color.Lerp(strong ? Art.Col("ember") : Art.Col("oak"), over ? Color.white : Color.black, over ? 0.16f : strong ? 0 : 0.08f);
                Look.Board(p, w, h, c, seed);
            });
            board.style.position = Position.Absolute; board.style.left = board.style.right = board.style.top = board.style.bottom = 0; Add(board);
            label = new Label(text) { pickingMode = PickingMode.Ignore }; label.style.fontSize = 27; Look.Letters(label, true); Add(label);
            RegisterCallback<PointerEnterEvent>(_ => Over(true)); RegisterCallback<PointerLeaveEvent>(_ => Over(false));
            RegisterCallback<FocusInEvent>(_ => Over(true)); RegisterCallback<FocusOutEvent>(_ => Over(false));
            Fresh();
        }

        void Over(bool on) { over = on; board.MarkDirtyRepaint(); }
        /// <summary>Switches the plank on or off with its colours.</summary>
        public Plank Enable(bool on) { SetEnabled(on); Fresh(); return this; }
        void Fresh() { label.style.color = !enabledSelf ? Look.Fade(Look.Dim, 0.6f) : strong ? Look.Ink : Look.Linen; board.MarkDirtyRepaint(); }
    }

    /// <summary>A row of stakes that fills up with a value from 0 to 1.</summary>
    public class StakeBar : VisualElement
    {
        float value; int lit = -1;
        public StakeBar(float height, string color = "ember")
        {
            pickingMode = PickingMode.Ignore; style.height = height; style.flexShrink = 0;
            Look.Paint(this, (p, w, h) => { lit = Lit(w); Look.Stakes(p, w, h, lit, Art.Col(color)); });
        }
        int Lit(float w) => value <= 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(value * Look.StakeCount(w)), 1, Look.StakeCount(w));
        /// <summary>Sets the value and draws again only when another stake lights up.</summary>
        public void Set(float to) { value = to; if (Lit(layout.width) != lit) MarkDirtyRepaint(); }
    }
}
