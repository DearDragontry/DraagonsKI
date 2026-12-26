using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Villages.Lang;

namespace Villages
{
    /// <summary>The map of the valley, seen from above, north at the top: water, forest and hills as they lie, buildings, what there is to fetch, and where everybody is.</summary>
    public class Chart : VisualElement
    {
        const float West = -112, South = -64, Wide = 250, High = 234, Pixel = 0.8f;   // metres
        /// <summary>Width divided by height.</summary>
        public const float Shape = Wide / High;
        static Texture2D ground;
        readonly Game game; readonly VisualElement moving;

        public Chart(Game game, float width)
        {
            this.game = game; pickingMode = PickingMode.Ignore; style.width = width; style.height = width / Shape; style.flexShrink = 0; style.overflow = Overflow.Hidden;
            if (ground == null) ground = Ground();
            var land = new Image { image = ground, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore }; Fill(land); Add(land);
            Layer((p, w, h) => { Trees(p); Cliff(p); foreach (var s in game.V.sites) House(p, s); });
            Goods();
            moving = Layer((p, w, h) => People(p));
            for (int i = 0; i < Folk.Places.Length; i++) Name(T(Folk.Places[i].name), Folk.Places[i].at, i);
            Name(T("the waterfall"), World.FallAt + new Vector3(0, 0, 13)); Name(T("the forest pond"), new Vector3(Land.Pond.x, 0, Land.Pond.z));
            var north = Word(T("N"), 30); north.style.right = 14; north.style.top = 6;
            schedule.Execute(moving.MarkDirtyRepaint).Every(200);
        }

        static void Fill(VisualElement e) { e.style.position = Position.Absolute; e.style.left = e.style.right = e.style.top = e.style.bottom = 0; }
        VisualElement Layer(System.Action<Painter2D, float, float> draw) { var e = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, draw); Fill(e); Add(e); return e; }
        float Scale => style.width.value.value / Wide;
        Vector2 At(Vector3 p) => new Vector2(p.x - West, South + High - p.z) * Scale;

        // ---------- what stays ----------
        /// <summary>The bare land as flat facets, computed once from the shape of the valley.</summary>
        static Texture2D Ground()
        {
            int w = Mathf.RoundToInt(Wide / Pixel), h = Mathf.RoundToInt(High / Pixel); const float cell = 7;
            var colours = new Color32[w * h];
            Color grass = Art.Col("grass"), wood = Color.Lerp(Art.Col("leaf"), Look.Ink, 0.12f), hill = Art.Col("stone"), sand = Art.Col("cut"), water = Art.Col("water"), beyond = Look.Wall;
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
            {
                float x = West + (i + 0.5f) * Pixel, z = South + (j + 0.5f) * Pixel, u = x / cell, v = z / cell; int a = Mathf.FloorToInt(u), b = Mathf.FloorToInt(v);
                bool odd = ((a + b) & 1) == 0, over = odd ? u - a > v - b : u - a + v - b > 1; float tone = (Look.Rnd(a * 31 + b * 57 + (over ? 9 : 0)) - 0.5f) * 0.13f;   // two triangles to each square, every one with its own shade
                float wet = Land.FromWater(x, z), far = new Vector2(x - Land.Middle.x, z - Land.Middle.z).magnitude - Land.Border;
                var c = wet < 0 ? Color.Lerp(water, Look.Ink, Mathf.Clamp01(-wet / 9) * 0.22f)
                    : wet < 1.3f ? sand
                    : Color.Lerp(Color.Lerp(grass, wood, Land.Forest(x, z) * 0.75f), hill, Mathf.Clamp01(Land.Height(x, z) / 8) * 0.6f);
                c = Look.Shade(c, wet >= 0 && wet < 1.3f ? 0 : tone);
                colours[j * w + i] = Color.Lerp(c, beyond, Mathf.Clamp01(far / 5) * (wet < 0 ? 0.35f : 0.6f));   // nobody gets there
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Karte", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels32(colours); t.Apply(false, true); return t;
        }

        /// <summary>The trees that really stand there, the far ones first.</summary>
        void Trees(Painter2D p)
        {
            var all = game.world.trees.FindAll(t => t.Standing); all.Sort((a, b) => b.transform.position.z.CompareTo(a.transform.position.z));
            foreach (var t in all)
            {
                var foot = At(t.transform.position); float tall = 7 * t.transform.localScale.y * Scale;
                Look.Poly(p, Look.Shade("leaf", -0.28f), foot.x - tall * 0.34f, foot.y, foot.x, foot.y - tall, foot.x + tall * 0.34f, foot.y);
                Look.Poly(p, Look.Shade("leaf", 0.06f), foot.x - tall * 0.34f, foot.y, foot.x, foot.y - tall, foot.x + tall * 0.04f, foot.y);
            }
        }

        /// <summary>The rock in the lake and the white water that falls from it.</summary>
        void Cliff(Painter2D p)
        {
            Vector2 Q(float x, float z) => At(World.FallAt + Quaternion.Euler(0, 38, 0) * new Vector3(x, 0, z)); void Four(Color c, Vector2 a, Vector2 b, Vector2 d, Vector2 e) => Look.Poly(p, c, a.x, a.y, b.x, b.y, d.x, d.y, e.x, e.y);
            Four(Art.Col("stoneDark"), Q(-18, -9), Q(18, -9), Q(16, 1.5f), Q(-16, 1.5f)); Four(Art.Col("stone"), Q(-15, -8), Q(8, -8), Q(3, 0), Q(-14, 0)); Four(Art.Col("white"), Q(-2.5f, -3), Q(2.5f, -3), Q(3.5f, 6), Q(-3.5f, 6));
        }

        /// <summary>A building from above: a thatched or tiled roof, a deck, a field, or the glowing outline of a building site.</summary>
        void House(Painter2D p, Site s)
        {
            if (s.plan.on != null) return; var plan = s.plan; var turn = Quaternion.Euler(0, plan.yaw, 0); float hx = Mathf.Max(plan.half.x, 0.6f), hz = Mathf.Max(plan.half.y, 0.6f);
            Vector2 Q(float x, float z) => At(plan.pos + turn * new Vector3(x * hx, 0, z * hz));
            void Four(Color c, Vector2 a, Vector2 b, Vector2 d, Vector2 e) => Look.Poly(p, c, a.x, a.y, b.x, b.y, d.x, d.y, e.x, e.y);
            if (!s.Complete)
            {
                Four(Look.Fade(Look.Linen, 0.35f), Q(-1, -1), Q(1, -1), Q(1, 1), Q(-1, 1));
                p.strokeColor = Art.Col("ember"); p.lineWidth = 2.5f; p.BeginPath(); p.MoveTo(Q(-1, -1)); p.LineTo(Q(1, -1)); p.LineTo(Q(1, 1)); p.LineTo(Q(-1, 1)); p.ClosePath(); p.Stroke(); return;
            }
            bool Of(Item item) => plan.slots.Exists(q => q.item == item); bool Roof(string kind) => System.Array.Exists(plan.phases, x => x.EndsWith(kind));
            string c0 = Of(Item.Tile) ? "tile" : Of(Item.Thatch) ? "thatch" : Roof("Slate roof") ? "slate" : Roof("Shingle roof") || Roof("Roof") ? "oak" : null;
            if (c0 == null) { Four(Art.Col(plan.id == "field" ? "wheat" : plan.id is "path" or "fountain" ? "stone" : plan.id == "barrow" ? "grass" : plan.deck > 0 ? "oak" : "oakDark"), Q(-1, -1), Q(1, -1), Q(1, 1), Q(-1, 1)); return; }
            bool along = hx >= hz;   // the ridge runs along the longer side
            Four(Look.Ink, Q(-1.12f, -1.12f), Q(1.12f, -1.12f), Q(1.12f, 1.12f), Q(-1.12f, 1.12f));
            if (along) { Four(Look.Shade(c0, 0.08f), Q(-1, 0), Q(1, 0), Q(1, 1), Q(-1, 1)); Four(Look.Shade(c0, -0.22f), Q(-1, -1), Q(1, -1), Q(1, 0), Q(-1, 0)); }
            else { Four(Look.Shade(c0, 0.08f), Q(-1, -1), Q(0, -1), Q(0, 1), Q(-1, 1)); Four(Look.Shade(c0, -0.22f), Q(0, -1), Q(1, -1), Q(1, 1), Q(0, 1)); }
        }

        /// <summary>The goods that can be fetched somewhere on this map, for the legend.</summary>
        public readonly List<Item> found = new List<Item>();
        /// <summary>One picture for each patch of what grows or lies about, the fire and the workplaces.</summary>
        void Goods()
        {
            var marks = new List<(Item item, Vector3 at)>();
            foreach (var g in game.world.gathers)
            {
                var at = g.transform.position; if (!g.gameObject.activeSelf || marks.Exists(m => m.item == g.item && (m.at - at).sqrMagnitude < 30 * 30)) continue;
                marks.Add((g.item, at)); if (!found.Contains(g.item)) found.Add(g.item); Mark(Look.Goods[(int)g.item], at, 24);
            }
            Mark("fire", Vector3.zero, 30);
        }
        void Mark(string icon, Vector3 at, float size)
        {
            var under = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) => { Dot(p, new Vector2(w / 2, h / 2), w / 2, Look.Fade(Look.Ink, 0.75f)); }); Add(under); Put(under, at, size + 10); under.style.width = under.style.height = size + 10;
            Put(Look.Icon(this, icon, size), at, size);
        }
        void Put(VisualElement e, Vector3 at, float size) { var q = At(at); e.style.position = Position.Absolute; e.style.marginRight = 0; e.style.left = q.x - size / 2; e.style.top = q.y - size / 2; }

        Label Word(string text, float size)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore }; Look.Letters(l, true); l.style.fontSize = size; l.style.color = Look.Linen; l.style.position = Position.Absolute; l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.unityTextOutlineColor = Look.Ink; l.style.unityTextOutlineWidth = 0.8f; l.style.textShadow = new TextShadow { color = Look.Ink, offset = new Vector2(0, 2), blurRadius = 3 }; Add(l); return l;
        }
        /// <summary>The name of a place. Where somebody wants to go it glows and says who.</summary>
        void Name(string text, Vector3 at, int place = -1)
        {
            var who = place < 0 ? new List<Person>() : game.V.folk.FindAll(p => p.wish == Wish.Walk && p.thing == place); var q = At(at); const float room = 300;
            var l = Word(char.ToUpper(text[0]) + text.Substring(1) + (who.Count > 0 ? "\n" + string.Join(", ", who.ConvertAll(p => p.Name)) : ""), 23); if (who.Count > 0) l.style.color = Art.Col("ember");
            float half = text.Length * 6.5f + 8;   // a letter is about 13 wide
            l.style.width = room; l.style.left = Mathf.Clamp(q.x, half, style.width.value.value - half) - room / 2; l.style.top = q.y + (place < 0 ? -14 : 9);
        }

        // ---------- what moves ----------
        void People(Painter2D p)
        {
            for (int i = 0; i < Folk.Places.Length; i++)
            {
                bool wished = game.V.folk.Exists(o => o.wish == Wish.Walk && o.thing == i); var q = At(Folk.Places[i].at);
                Dot(p, q, 5.5f, Look.Ink); Dot(p, q, 3.5f, wished ? Art.Col("ember") : Look.Linen);
                if (wished) { p.strokeColor = Look.Fade(Art.Col("ember"), 0.9f); p.lineWidth = 3; p.BeginPath(); p.Arc(q, 10 + 3 * Mathf.Sin(Time.unscaledTime * 4), 0, 360); p.ClosePath(); p.Stroke(); }
            }
            foreach (var v in game.villagers) if (v != null && v.person != null) { var q = At(v.transform.position); Dot(p, q, 4.6f, Look.Ink); Dot(p, q, 3.2f, v.person.wish != Wish.None ? Art.Col("ember") : Look.Linen); }
            for (int i = game.players.Count - 1; i >= 0; i--) Arrow(p, At(game.players[i].at), game.players[i].yaw, Art.Col(Friends.Colours[game.players[i].hero % 4]), i == 0 ? 13 : 11);
        }

        static void Dot(Painter2D p, Vector2 at, float r, Color c) { p.fillColor = c; p.BeginPath(); p.Arc(at, r, 0, 360); p.ClosePath(); p.Fill(); }

        /// <summary>A player: an arrow in the colour of the clothes, pointing where they look.</summary>
        public static void Arrow(Painter2D p, Vector2 at, float yaw, Color c, float size)
        {
            var ahead = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), -Mathf.Cos(yaw * Mathf.Deg2Rad)); var side = new Vector2(-ahead.y, ahead.x);
            foreach (var (s, colour) in new[] { (size + 4, Look.Linen), (size, c) })
            {
                Vector2 a = at + ahead * s, b = at - ahead * s * 0.75f + side * s * 0.72f, d = at - ahead * s * 0.35f, e = at - ahead * s * 0.75f - side * s * 0.72f;
                Look.Poly(p, colour, a.x, a.y, b.x, b.y, d.x, d.y); Look.Poly(p, colour, a.x, a.y, d.x, d.y, e.x, e.y);
            }
        }
    }
}
