using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>One part of a building: which good it needs and where it sits, relative to the building.</summary>
    public struct Slot
    {
        public Item item;
        public int phase;
        public string model;
        public Vector3 pos, scale;
        public Quaternion rot;
        /// <summary>Half extents of a baked part along its two longest directions, for the small picture of the village. Zero for all others.</summary>
        public Vector3 across, along;
        public Vector3 Center => pos + rot * new Vector3(0, scale.y * 0.5f, 0);
    }

    /// <summary>A building of the village with all its parts in historical building order.</summary>
    public class Plan
    {
        public string id, name;
        public int epoch, villagers;
        public Vector3 pos;
        public float yaw;
        /// <summary>Half footprint for walking around it; zero when villagers may walk through.</summary>
        public Vector2 half;
        public string[] phases;
        public List<Slot> slots = new List<Slot>();

        /// <summary>True when a world position lies on the footprint.</summary>
        public bool Covers(Vector3 world)
        {
            var l = Quaternion.Euler(0, -yaw, 0) * (world - pos);
            return Mathf.Abs(l.x) < half.x && Mathf.Abs(l.z) < half.y;
        }
    }

    /// <summary>The epochs and the layout of every building. Sources: design/game-brief.md.</summary>
    public static class Plans
    {
        public static readonly string[] EpochNames = { "Das Lager", "Die ersten Bauern", "Das Dorf", "Das geschützte Dorf", "Das Handwerkerdorf", "Das Fachwerkhaus" };
        public static readonly string[] EpochYears = { "um 7800 v. Chr.", "um 5500 v. Chr.", "um 5200 v. Chr.", "um 5000 v. Chr.", "um 4900 v. Chr.", "um 1300 n. Chr." };
        public static readonly string[] EpochFacts =
        {
            "Jäger und Sammler bauten Hütten aus Stangen, gedeckt mit Schilf oder Grassoden.",
            "Die ersten Bauern stellten Langhäuser auf fünf Pfostenreihen. Den Lehm gruben sie direkt neben dem Haus.",
            "Brunnen aus gespaltenen Eichenbohlen gehören zu den ältesten erhaltenen Holzbauten der Welt.",
            "Manche Dörfer schützten sich zeitweise mit Palisade und Graben. Die längsten Häuser maßen bis zu 45 Meter.",
            "In Goseck trafen sich Menschen um 4900 v. Chr. in einem Kreis aus Palisaden, wohl auch für Feste und Rituale. Speicher auf Steinfüßen hielten Korn trocken und Mäuse fern.",
            "Sechstausend Jahre später: Das Fachwerkhaus in der Heugasse 3 in Esslingen ist auf 1261/62 datiert. Dachziegel schützten vor Feuer und lösten langsam das Reet ab."
        };

        public static readonly Vector3 PalisadeCenter = new Vector3(0, 0, 6);
        public const float PalisadeRadius = 30f;
        /// <summary>Gate directions in degrees (0 = east, 90 = north): forest, hazel and lake.</summary>
        public static readonly float[] GateAngles = { 180f, 0f, 270f };

        public static Vector3 GatePoint(int i) => PalisadeCenter + Dir(GateAngles[i]) * PalisadeRadius;

        public static List<Plan> All() => new List<Plan>
        {
            Hut("hut1", "Rundhütte am Feuer", -7, -8),
            Hut("hut2", "Rundhütte am See", 7, -8),
            Longhouse("house1", "Langhaus", 1, 6, 4, new Vector3(-13, 0, 6), 0),
            Oven(new Vector3(5.5f, 0, 3)),
            Longhouse("house2", "Langhaus der Töpfer", 2, 8, 5, new Vector3(13, 0, 7), 0),
            Longhouse("house3", "Langhaus der Hirten", 2, 8, 5, new Vector3(-22.5f, 0, 6), 0),
            Well(new Vector3(0, 0, 9)),
            Longhouse("house4", "Großes Langhaus", 3, 12, 9, new Vector3(0, 0, 23), 90),
            Palisade(),
            // new buildings only at the end, a save lists them in this order
            Baked("granary", "Getreidespeicher", 4, 0, new Vector3(17.8f, 0, 24), 180, new Vector2(2.2f, 2.2f), "Steinfüße", "Boden", "Lehmwand", "Reetdach"),
            Baked("pen", "Tiergehege mit Stall", 4, 0, new Vector3(-16, 0, -10), 0, new Vector2(4.6f, 4.4f), "Zaunpfähle", "Flechtzaun", "Unterstand", "Reetdach"),
            Baked("workshop", "Werkstatt mit Brennofen", 4, 0, new Vector3(21, 0, -4.5f), -90, new Vector2(3.4f, 3.5f), "Ständer und Balken", "Reetdach", "Flechtwände", "Brennofen"),
            Baked("hall", "Versammlungshaus", 4, 0, new Vector3(-20.1f, 0, 19.9f), 135, new Vector2(3.4f, 3.7f), "Ahnensteine", "Geschnitzte Säulen", "Reetdach", "Flechtwände", "Bemalter Lehm"),
            Baked("timber", "Fachwerkhaus", 5, 6, new Vector3(30, 0, -19.5f), 230, new Vector2(5.4f, 4.9f), "Steinsockel", "Fachwerk", "Flechtwerk", "Weißer Putz", "Ziegeldach", "Fenster und Tür", "Schornstein und Treppe")
        };

        [Serializable] class BakedPart { public string building, model, item; public int phase; public float x, y, z, ax, ay, az, bx, by, bz; }
        [Serializable] class BakedParts { public BakedPart[] parts; }
        static BakedPart[] baked;

        /// <summary>A building whose parts were each modelled in their own place, see Tools/blender/make_buildings.py.</summary>
        static Plan Baked(string id, string name, int epoch, int villagers, Vector3 pos, float yaw, Vector2 half, params string[] phases)
        {
            baked ??= JsonUtility.FromJson<BakedParts>(Resources.Load<TextAsset>("buildings").text).parts;
            var p = new Plan { id = id, name = name, epoch = epoch, villagers = villagers, pos = pos, yaw = yaw, half = half, phases = phases };
            foreach (var b in baked)
                if (b.building == id)
                    p.slots.Add(new Slot { item = (Item)Enum.Parse(typeof(Item), b.item), phase = b.phase, model = id + "/" + b.model, pos = new Vector3(b.x, b.y, b.z), rot = Quaternion.identity, scale = Vector3.one, across = new Vector3(b.ax, b.ay, b.az), along = new Vector3(b.bx, b.by, b.bz) });
            return p;
        }

        /// <summary>The stones of the fire and the three logs to sit on, for walking around them. The first is the fire.</summary>
        public static readonly List<Plan> FirePlace = new List<Plan> { new Plan { id = "fire", half = new Vector2(1.2f, 1.2f) }, SeatLog(30), SeatLog(150), SeatLog(270) };
        static Plan SeatLog(float a) => new Plan { id = "seat", pos = Dir(a) * 2.3f, yaw = 90 - a, half = new Vector2(1, 0.4f) };

        static Vector3 Dir(float degrees) => new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), 0, Mathf.Sin(degrees * Mathf.Deg2Rad));

        static void Add(Plan p, Item item, int phase, string model, Vector3 pos, Quaternion rot, Vector3 scale)
            => p.slots.Add(new Slot { item = item, phase = phase, model = model, pos = pos, rot = rot, scale = scale });

        static void Beam(Plan p, Item item, int phase, string model, Vector3 from, Vector3 to, float thick)
            => Add(p, item, phase, model, from, Quaternion.FromToRotation(Vector3.up, to - from), new Vector3(thick, (to - from).magnitude, thick));

        static Plan Hut(string id, string name, float x, float z)
        {
            var p = new Plan { id = id, name = name, epoch = 0, villagers = 2, pos = new Vector3(x, 0, z), half = new Vector2(2.6f, 2.6f), phases = new[] { "Stangengerüst", "Schilfdach" } };
            const float r = 2.4f, h = 3.4f;
            var apex = new Vector3(0, h, 0);
            for (int i = 0; i < 10; i++)
                Beam(p, Item.Log, 0, "post", Dir(i * 36) * r, apex * 1.08f + Dir(i * 36 + 180) * 0.45f, 0.13f);
            // the models are pieces of this very cone, see thatch() in make_models.py
            for (int i = 0; i < 10; i++)
                if (i != 2) Cover("thatchLow", Dir(i * 36 + 18), 0.03f, 0.53f, 0.12f);   // 90° (Norden, zum Feuer) bleibt als Eingang offen
            for (int i = 0; i < 5; i++) Cover("thatchTop", Dir(i * 72 + 18), 0.5f, 0.47f, 0.2f);
            return p;

            void Cover(string model, Vector3 d, float t, float share, float above)
            {
                var up = (apex - d * r).normalized;
                var normal = Vector3.Cross(up, Vector3.Cross(d, up)).normalized;
                Add(p, Item.Reed, 1, model, Vector3.Lerp(d * r, apex, t) + normal * above, Quaternion.LookRotation(normal, up), new Vector3(1, (apex - d * r).magnitude * share, 1));
            }
        }

        static readonly string[] Kinds = { "thatch", "thatchb", "thatchc" };

        static Plan Longhouse(string id, string name, int epoch, int villagers, int bays, Vector3 pos, float yaw)
        {
            const float bay = 3f, half = 3f, wall = 1.9f, ridge = 4.7f;
            float len = bays * bay, z0 = -len / 2;
            var p = new Plan
            {
                id = id, name = name, epoch = epoch, villagers = villagers, pos = pos, yaw = yaw, half = new Vector2(half + 0.6f, len / 2 + 0.6f),
                phases = new[] { "Pfosten und Balken", "Reetdach", "Flechtwände", "Lehmbewurf" }
            };
            for (int f = 0; f <= bays; f++)
                for (int k = -2; k <= 2; k++)
                {
                    float x = k * half / 2;
                    Beam(p, Item.Post, 0, "post", new Vector3(x, 0, z0 + f * bay), new Vector3(x, Mathf.Lerp(ridge, wall, Mathf.Abs(x) / half), z0 + f * bay), 0.24f);
                }
            for (int b = 0; b < bays; b++)
                for (int k = -1; k <= 1; k++)
                {
                    float y = k == 0 ? ridge : wall;
                    Beam(p, Item.Post, 0, "post", new Vector3(k * half, y, z0 + b * bay), new Vector3(k * half, y, z0 + (b + 1) * bay), 0.2f);
                }
            foreach (int side in new[] { -1, 1 })
            {
                var eave = new Vector3(side * 3.7f, wall - 0.65f, 0);
                var top = new Vector3(0, ridge + 0.15f, 0);
                var up = (top - eave).normalized;
                var normal = new Vector3(side * up.y, Mathf.Abs(up.x), 0);
                float row = (top - eave).magnitude / 2;
                for (int j = 0; j < 2; j++)
                    for (int c = 0; c < bays * 2; c++)
                        Add(p, Item.Thatch, 1, Kinds[(j * 5 + c + (side + 1) / 2) % 3], eave + up * (row * j) + normal * (0.1f + 0.03f * j) + new Vector3(0, 0, z0 + 0.75f + c * 1.5f),
                            Quaternion.LookRotation(normal, up), new Vector3(1.56f, row * 1.06f, 1));
            }
            for (int phase = 2; phase <= 3; phase++)
            {
                var item = phase == 2 ? Item.Rods : Item.Daub;
                string model = phase == 2 ? "wattle" : "daub";
                foreach (int side in new[] { -1, 1 })
                    for (int c = 0; c < bays * 2; c++)
                        Add(p, item, phase, model, new Vector3(side * half, 0, z0 + 0.75f + c * 1.5f), Quaternion.Euler(0, 90 * side, 0), new Vector3(1.5f, wall, 1));
                foreach (int end in new[] { -1, 1 })
                    for (int k = 0; k < 4; k++)
                    {
                        if (end < 0 && k == 2) continue;   // Eingang an einer Schmalseite
                        bool outer = k == 0 || k == 3;   // both climb with the roof towards the ridge
                        Add(p, item, phase, model + (outer ? "A" : "B"), new Vector3(-2.25f + k * 1.5f, 0, end * len / 2), Quaternion.Euler(0, k > 1 ? 180 : 0, 0), new Vector3(1.5f, outer ? 3.3f : 4.7f, 1));
                    }
            }
            return p;
        }

        static Plan Oven(Vector3 pos)
        {
            var p = new Plan { id = "oven", name = "Lehmbackofen", epoch = 1, pos = pos, half = new Vector2(1.4f, 1.4f), phases = new[] { "Lehmkuppel" } };
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < (ring == 0 ? 7 : 4); i++)
                {
                    if (ring == 0 && i == 5) continue;   // Ofenloch
                    var d = Dir(i * 360f / (ring == 0 ? 7 : 4));
                    Add(p, Item.Daub, 0, ring == 0 ? "daubLow" : "daubTop", d * (ring == 0 ? 1.1f : 0.89f) + Vector3.up * (ring == 0 ? 0 : 0.72f), Quaternion.LookRotation(d), new Vector3(1, 0.5f, 1));   // a piece of the dome
                }
            return p;
        }

        static Plan Well(Vector3 pos)
        {
            var p = new Plan { id = "well", name = "Brunnen aus Eichenbohlen", epoch = 2, pos = pos, half = new Vector2(1.5f, 1.5f), phases = new[] { "Bohlenkasten", "Schöpfgestell" } };
            for (int layer = 0; layer < 4; layer++)
                for (int s = 0; s < 4; s++)
                {
                    // Blockbau: die Lagen liegen abwechselnd über Eck
                    var rot = Quaternion.Euler(0, s * 90, 0);
                    float y = layer * 0.3f + (s % 2) * 0.15f;
                    Beam(p, Item.Post, 0, "plank", rot * new Vector3(-1.1f, y, 0.85f), rot * new Vector3(1.1f, y, 0.85f), 1f);
                }
            Beam(p, Item.Post, 1, "post", new Vector3(-1.15f, 0, 0), new Vector3(-1.15f, 2.4f, 0), 0.2f);
            Beam(p, Item.Post, 1, "post", new Vector3(1.15f, 0, 0), new Vector3(1.15f, 2.4f, 0), 0.2f);
            Beam(p, Item.Post, 1, "post", new Vector3(-1.4f, 2.4f, 0), new Vector3(1.4f, 2.4f, 0), 0.2f);
            return p;
        }

        static Plan Palisade()
        {
            var p = new Plan { id = "palisade", name = "Palisade", epoch = 3, pos = PalisadeCenter, phases = new[] { "Pfahlreihe" } };
            const int n = 80;
            for (int i = 0; i < n; i++)
            {
                float a = i * 360f / n;
                bool gate = false;
                foreach (float g in GateAngles) if (Mathf.Abs(Mathf.DeltaAngle(a, g)) < 6f) gate = true;
                if (!gate) Add(p, Item.Post, 0, "palisade", Dir(a) * PalisadeRadius, Quaternion.LookRotation(Dir(a)), new Vector3(2.36f, 2.7f, 1));
            }
            return p;
        }
    }
}
