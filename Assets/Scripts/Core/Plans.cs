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
        /// <summary>Heading in the build window. Null: not offered, only known from old saves.</summary>
        public string group;
        /// <summary>One line about what it is good for.</summary>
        public string text = "";
        public int epoch, villagers;
        /// <summary>A loft room: the kind of house it belongs to, and whether it is the first or the second. It is a building of its own in the same place.</summary>
        public string on;
        public int stage;
        public Vector3 pos;
        public float yaw;
        /// <summary>Half footprint for walking around it; zero when villagers may walk through.</summary>
        public Vector2 half;
        public string[] phases;
        public List<Slot> slots = new List<Slot>();
        /// <summary>Height of a deck that people walk on, or 0. Bridges stand over water, everything else on level ground.</summary>
        public float deck;
        /// <summary>Length in centimetres when it was made to measure, 0 for the usual one, see Plans.Sized.</summary>
        public int cut;

        /// <summary>A home with a room that people walk into, a hut or a longhouse. The doors of all later homes stay shut.</summary>
        public bool Open => villagers > 0 && on == null && (id == "hut" || id.StartsWith("house"));

        /// <summary>A piece of a way that everybody walks faster on.</summary>
        public bool Road => id is "path" or "planks";

        /// <summary>The same building at another place. The parts are shared.</summary>
        public Plan At(Vector3 at, float turned) { var p = (Plan)MemberwiseClone(); p.pos = at; p.yaw = turned; return p; }

        /// <summary>Where the door is, on the ground some metres outside the footprint. A longhouse is open at one end, all others face forward.</summary>
        public Vector3 Door(float before = 1) => pos + Quaternion.Euler(0, yaw, 0) * (id.StartsWith("house") ? new Vector3(0.75f, 0, -half.y - before) : new Vector3(0, 0, half.y + before));

        /// <summary>A corner of the footprint in the world, from 0 to 3 around it, moved out by a margin.</summary>
        public Vector3 Corner(int i, float margin = 0) => pos + Quaternion.Euler(0, yaw, 0) * new Vector3((i == 0 || i == 3 ? -1 : 1) * (half.x + margin), 0, (i < 2 ? -1 : 1) * (half.y + margin));

        /// <summary>True when the footprints of two buildings come closer than a margin.</summary>
        public bool Touches(Plan other, float margin)
        {
            foreach (var one in new[] { this, other })
                for (int axis = 0; axis < 2; axis++)
                {
                    var d = Quaternion.Euler(0, one.yaw, 0) * (axis == 0 ? Vector3.right : Vector3.forward);
                    float a0 = float.MaxValue, a1 = float.MinValue, b0 = a0, b1 = a1;
                    for (int i = 0; i < 4; i++)
                    {
                        float a = Vector3.Dot(Corner(i), d), b = Vector3.Dot(other.Corner(i), d);
                        a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a); b0 = Mathf.Min(b0, b); b1 = Mathf.Max(b1, b);
                    }
                    if (a1 + margin <= b0 || b1 + margin <= a0) return false;
                }
            return true;
        }

        /// <summary>True when a world position lies on the footprint.</summary>
        public bool Covers(Vector3 world)
        {
            var l = Quaternion.Euler(0, -yaw, 0) * (world - pos);
            return Mathf.Abs(l.x) < half.x && Mathf.Abs(l.z) < half.y;
        }
    }

    /// <summary>What an epoch asks for: so many finished buildings of one kind, wherever they stand.</summary>
    public struct Goal { public string id; public int count; public Goal(string id, int count) { this.id = id; this.count = count; } }

    /// <summary>The epochs, their goals and the catalogue of buildings. Sources: design/game-brief.md.</summary>
    public static class Plans
    {
        public static readonly string[] EpochNames = { "The Camp", "The First Farmers", "The Village", "The Guarded Village", "The Craft Village",
            "The Lake Village", "The Bronze Age", "The Celtic Village", "The Roman Age", "The Castle Village", "The Timber House", "The Market Town", "The Free City" };
        public static readonly string[] EpochYears = { "around 7800 BC", "around 5500 BC", "around 5200 BC", "around 5000 BC", "around 4900 BC",
            "around 3900 BC", "around 1500 BC", "around 600 BC", "around AD 150", "around AD 1050", "around AD 1300", "around AD 1400", "around AD 1500" };
        public static readonly string[] EpochFacts =
        {
            "Hunters and gatherers built huts of poles, covered with reed or turf.",
            "The first farmers raised longhouses on five rows of posts. They dug the clay right beside the house.",
            "Wells lined with split oak planks are among the oldest wooden structures still standing.",
            "Some villages guarded themselves with a palisade and a ditch for a time. The longest houses measured up to 45 metres.",
            "Around 4900 BC people met inside a ring of palisades at Goseck, probably for feasts and rituals too. Stores on stone feet kept grain dry and mice away.",
            "On Lake Constance people built whole villages on piles, the oldest from 3919 BC on. The floor stayed dry when the lake rose, and the dugout lay at the door.",
            "Copper and tin melted together make bronze, harder than either. Cattle moved in under the same roof, and important people were laid to rest under great mounds.",
            "Around 600 BC the Heuneburg on the Danube had a white wall of mud bricks, the only one north of the Alps. Smiths made iron from the ore of bogs and lake shores.",
            "The Romans brought fired roof tiles, baths with heated floors and stone towers along the limes. Along the road one narrow house stood beside the next, a shop in front.",
            "Lords piled up mounds and set wooden towers on them; the Bayeux Tapestry shows several. Below stood a church, and women wove in houses sunk into the ground.",
            "The timber-framed house at Heugasse 3 in Esslingen dates from 1261/62. Roof tiles guarded against fire and slowly replaced thatch.",
            "Towns grew around their markets, and nearly every stream turned a mill: the Domesday Book of 1086 already counts about six thousand of them in England.",
            "Town air makes free: whoever had lived in the city for a year and a day belonged to no lord. The town hall of Michelstadt has stood on its oak posts since 1484, and since Gutenberg's day, around 1450, presses printed books by the hundred."
        };

        /// <summary>The goals of every epoch. Counts are totals of the whole village, so later epochs only grow.</summary>
        public static readonly Goal[][] Goals =
        {
            new[] { new Goal("hut", 2) },
            new[] { new Goal("house4", 2), new Goal("oven", 1), new Goal("footbridge", 1) },
            new[] { new Goal("house5", 2), new Goal("well", 1), new Goal("field", 2) },
            new[] { new Goal("house9", 1), new Goal("wall", 8), new Goal("gate", 1) },
            new[] { new Goal("granary", 1), new Goal("pen", 1), new Goal("workshop", 1), new Goal("hall", 1), new Goal("bridge", 1) },
            new[] { new Goal("pile", 3), new Goal("jetty", 1), new Goal("smokehouse", 1) },
            new[] { new Goal("stall", 2), new Goal("foundry", 1), new Goal("barrow", 1) },
            new[] { new Goal("loghouse", 2), new Goal("smithy", 1), new Goal("store", 1), new Goal("mudwall", 4) },
            new[] { new Goal("striphouse", 2), new Goal("villa", 1), new Goal("bath", 1), new Goal("watchtower", 1) },
            new[] { new Goal("motte", 1), new Goal("church", 1), new Goal("pithouse", 2) },
            new[] { new Goal("timber", 2), new Goal("well", 2) },
            new[] { new Goal("timber", 5), new Goal("market", 1), new Goal("mill", 1), new Goal("tower", 1) },
            new[] { new Goal("townhall", 1), new Goal("stonechurch", 1), new Goal("printing", 1), new Goal("postmill", 1), new Goal("fountain", 1) }
        };

        public static readonly Vector3 PalisadeCenter = new Vector3(0, 0, 6);
        public const float PalisadeRadius = 30f;
        /// <summary>Gate directions of the old ring in degrees (0 = east, 90 = north): forest, hazel and lake. The first paths run there too.</summary>
        public static readonly float[] GateAngles = { 180f, 0f, 270f };
        public static Vector3 GatePoint(int i) => PalisadeCenter + Dir(GateAngles[i]) * PalisadeRadius;

        static List<Plan> catalog;
        /// <summary>Every kind of building once, standing at the origin.</summary>
        public static List<Plan> Catalog => catalog ??= Make();
        public static Plan Find(string id) => Catalog.Find(p => p.id == id);

        /// <summary>From which epoch on a good can be had: clay, stone and the first workplaces come with the farmers, ore with the Bronze Age, roof tiles with the Romans.</summary>
        public static int From(Item item) => item switch { Item.Log or Item.Rods or Item.Reed => 0, Item.Tile => 8, Item.Ore or Item.Metal => 6, Item.Grain => 2, _ => 1 };

        /// <summary>Shortest and longest piece in centimetres of what can be made to measure, 0 for all other buildings.</summary>
        public static (int least, int most) Span(string id) => id switch { "fence" => (15, 420), "wall" => (40, 1230), "footbridge" or "bridge" => (500, 2000), _ => (0, 0) };
        static readonly Dictionary<(string, int), Plan> sized = new Dictionary<(string, int), Plan>();
        /// <summary>A building of the catalogue in a length of its own, with as many parts as that takes. The usual one for 0 and for what has only one size.</summary>
        public static Plan Sized(string id, int cut)
        {
            var usual = Find(id); var (least, most) = Span(id);
            if (cut <= 0 || most == 0) return usual;
            cut = Mathf.Clamp(cut, least, most); if (sized.TryGetValue((id, cut), out var p)) return p;
            float length = cut / 100f; p = id switch { "fence" => Fence(length), "wall" => Wall(length), _ => Bridge(id, usual.name, usual.epoch, length, 2 * usual.half.x - 0.4f) };
            p.cut = cut; p.group = usual.group; p.text = usual.text;
            return sized[(id, cut)] = p;
        }

        static List<Plan> Make()
        {
            Plan In(string group, string text, Plan p) { p.group = group; p.text = text; return p; }
            const string homes = "Homes", work = "Work and food", ways = "Ways and walls", heart = "Meeting places", cosy = "Little things";
            var all = new List<Plan>
            {
                In(homes, "Poles and reed. A quick roof for one.", Hut()),
                In(homes, "Four bays under thatch.", Longhouse("house4", "Small longhouse", 1, 3, 4)),
                In(homes, "Five bays, room for a big family.", Longhouse("house5", "Longhouse", 2, 4, 5)),
                In(homes, "Nine bays long, the pride of the village.", Longhouse("house9", "Great longhouse", 3, 6, 9)),
                In(homes, "Stone base, oak frame, tiled roof.", Baked("timber", "Timber-framed house", 10, 3, new Vector2(5.4f, 4.9f), "Stone base", "Timber frame", "Wattle", "White plaster", "Tiled roof", "Windows and door", "Chimney and stairs")),
                In(work, "Bakes bread from grain.", Oven()),
                In(work, "Clean water close to the houses.", Well()),
                In(work, "Grain for bread. It grows again and again.", Field()),
                In(work, "Keeps grain dry and mice away.", Baked("granary", "Granary", 4, 0, new Vector2(2.2f, 2.2f), "Stone feet", "Floor", "Clay wall", "Thatched roof")),
                In(work, "The goats move in by themselves.", Baked("pen", "Animal pen with stable", 4, 0, new Vector2(4.6f, 4.4f), "Fence posts", "Wattle fence", "Shelter", "Thatched roof")),
                In(work, "Pots and tiles are fired here.", Baked("workshop", "Workshop with kiln", 4, 0, new Vector2(3.4f, 3.5f), "Posts and beams", "Thatched roof", "Wattle walls", "Kiln")),
                In(work, "Twice the bread from the same grain. The wheel has to reach the river.", Mill()),
                In(heart, "For feasts, talks and rituals.", Baked("hall", "Meeting house", 4, 0, new Vector2(3.4f, 3.7f), "Ancestor stones", "Carved pillars", "Thatched roof", "Wattle walls", "Painted clay")),
                In(heart, "An open roof for traders and gossip.", Market()),
                In(heart, "See the whole valley from the top.", Tower()),
                In(ways, "Crosses brook or river, as long as it has to be.", Bridge("footbridge", "Footbridge", 1, 7, 1.6f)),
                In(ways, "Crosses the river in the east.", Bridge("bridge", "River bridge", 4, 16, 2.6f)),
                In(ways, "Four sharpened stakes. Line them up.", Wall()),
                In(ways, "The way through the palisade.", Gate()),
                In(ways, "Low and woven. Keeps hens in and goats out.", Fence()),
                In(cosy, "Someone will sit down here.", Thing("bench", "Log bench", 0, Item.Log, new Vector2(0.9f, 0.4f), ("seat", 0, 0, 0, 1))),
                In(cosy, "Light for dark evenings.", Thing("torch", "Fire basket", 1, Item.Stone, new Vector2(0.4f, 0.4f), ("basket_fire", 0, 0, 0, 1))),
                In(cosy, "A few pots by the door.", Thing("pots", "Clay pots", 1, Item.Clay, new Vector2(0.8f, 0.6f), ("pot", -0.4f, 0, 0, 1.1f), ("pot", 0.25f, 0.2f, 60, 0.9f), ("pot", 0.1f, -0.35f, 130, 0.75f))),
                In(cosy, "Linen that flutters in the wind.", Thing("banner", "Linen banner", 2, Item.Rods, new Vector2(0.7f, 0.3f), ("banner", 0, 0, 0, 1))),
                Palisade(),
                In(ways, "Everybody walks faster on it. Set piece to piece.", Way("path", "Stone path", Item.Stone, "roadStone")),
                In(ways, "As fast as stone, made of split oak.", Way("planks", "Plank path", Item.Post, "roadPlank"))
            }.WithLofts();
            // saves count the catalogue by its order, so what came later stands behind the loft rooms and gets none
            all.AddRange(new[]
            {
                In(homes, "On piles in the reeds, dry whatever the lake does.", Baked("pile", "Pile house", 5, 3, new Vector2(3.2f, 4.9f), "Piles", "Platform", "Posts and beams", "Wattle walls", "Clay daub", "Thatched roof", "Ladder and railing")),
                In(work, "Leads out over the lake, with a dugout beside it.", Jetty()),
                In(work, "Smoked fish: every meal lasts half as long again.", Baked("smokehouse", "Smokehouse", 5, 0, new Vector2(2.8f, 2.2f), "Hearth stones", "Posts and beams", "Boarded walls", "Thatched roof", "Drying racks")),
                In(homes, "People in front, cattle behind, one warm roof for all.", Baked("stall", "Byre-house", 6, 4, new Vector2(3.9f, 6.9f), "Posts and beams", "Thatched roof", "Wattle walls", "Clay daub", "Stalls and gate")),
                In(work, "Metal tools: everybody harvests 15 % faster.", Baked("foundry", "Bronze foundry", 6, 0, new Vector2(3.2f, 2.9f), "Stone base", "Posts and beams", "Thatched roof", "Melting furnace", "Work stones")),
                In(heart, "A great mound for those who came before.", Baked("barrow", "Burial mound", 6, 0, new Vector2(4.6f, 4.9f), "Ring of stones", "Stone chamber", "Earth and turf", "Entrance and marker stone")),
                In(homes, "Logs laid crosswise, warm in every winter.", Baked("loghouse", "Log house", 7, 4, new Vector2(3.6f, 4.2f), "Stone base", "Log walls", "Posts and beams", "Shingle roof", "Hearth stones", "Windows and door")),
                In(work, "Iron tools: everybody harvests another 15 % faster.", Baked("smithy", "Smithy", 7, 0, new Vector2(3.2f, 3.4f), "Stone base", "Posts and beams", "Shingle roof", "Boarded walls", "Forge and furnace", "Anvil and tools")),
                In(work, "Grain high above the ground, out of reach of mice.", Baked("store", "Raised granary", 7, 0, new Vector2(2.1f, 2.6f), "Stone feet", "Posts and beams", "Boarded walls", "Thatched roof", "Ladder")),
                In(ways, "A white wall with a tower, like at the Heuneburg. Line them up.", Baked("mudwall", "Mud brick wall", 7, 0, new Vector2(4.72f, 1), "Stone base", "Mud bricks", "Lime wash", "Wall walk", "Roof")),
                In(homes, "Narrow and long, with a shop on the road.", Baked("striphouse", "Strip house", 8, 4, new Vector2(3.1f, 5.7f), "Stone base", "Timber frame", "Wattle", "White plaster", "Shop front", "Tiled roof", "Porch and door")),
                In(homes, "The house of a rich estate, with columns and a fountain.", Baked("villa", "Villa", 8, 6, new Vector2(8.1f, 6.4f), "Stone base", "Stone walls", "Painted plaster", "Columns", "Tiled roof", "Windows and door")),
                In(heart, "Warm water for all: a meal cheers people twice as much.", Baked("bath", "Bathhouse", 8, 0, new Vector2(5.5f, 3.7f), "Stone base", "Stone walls", "Painted plaster", "Tiled roof", "Furnace and door")),
                In(heart, "A signal fire and a view as far as the forest. Climb up!", Baked("watchtower", "Watchtower", 8, 0, new Vector2(2.9f, 2.9f), "Stone base", "Stone walls", "White plaster", "Gallery", "Upper floor", "Tiled roof", "Windows and door")),
                In(heart, "A tower on a mound, the home of the lord. Climb up!", Baked("motte", "Castle on a mound", 9, 0, new Vector2(5.7f, 7.3f), "Earth and turf", "Palisade", "Tower frame", "Boarded walls", "Gallery", "Shingle roof", "Stairs and door")),
                In(heart, "Built of upright boards, a bell in the turret.", Baked("church", "Wooden church", 9, 0, new Vector2(4, 6.2f), "Stone base", "Posts and beams", "Boarded walls", "Shingle roof", "Bell turret", "Bell and door")),
                In(work, "Sunk into the ground, where the looms stand.", Baked("pithouse", "Weaving hut", 9, 0, new Vector2(2.5f, 2.8f), "Pit", "Posts and beams", "Wattle walls", "Clay daub", "Thatched roof")),
                In(heart, "Council above, scales and market stalls below.", Baked("townhall", "Town hall", 12, 0, new Vector2(4.3f, 5.1f), "Stone base", "Oak posts", "Timber frame", "Wattle", "White plaster", "Tiled roof", "Oriels", "Spires", "Windows and door")),
                In(work, "As much more bread as the watermill, and no river needed.", Baked("postmill", "Windmill", 12, 0, new Vector2(3.3f, 5), "Stone feet", "Trestle", "Timber frame", "Boarded walls", "Roof", "Tail pole and steps", "Sails")),
                In(heart, "The tower is seen from everywhere in the valley.", Baked("stonechurch", "Stone church", 12, 0, new Vector2(5, 8.7f), "Stone base", "Stone walls", "Buttresses", "Tower", "Slate roof", "Spire", "Windows and door")),
                In(work, "Books for all who can read, and soon that is everybody.", Baked("printing", "Printing house", 12, 0, new Vector2(3.6f, 4.1f), "Stone base", "Timber frame", "Wattle", "White plaster", "Tiled roof", "Windows and door")),
                In(heart, "Clear water in the middle of the square.", Baked("fountain", "Market fountain", 12, 0, new Vector2(2.4f, 2.4f), "Steps", "Basin", "Column", "Knight and spouts"))
            });
            return all;
        }

        /// <summary>A landing stage from the shore over the lake. Its foot lies on dry land at -z.</summary>
        static Plan Jetty() { var p = Baked("jetty", "Landing stage", 5, 0, new Vector2(1.3f, 5.2f), "Piles", "Beams", "Planks", "Dugout"); p.deck = 0.68f; return p; }
        /// <summary>Metres from the middle of the landing stage back to the water line.</summary>
        public const float JettyShore = 2.6f;

        /// <summary>Adds the loft rooms of all homes at the end, where they change no number in a save.</summary>
        static List<Plan> WithLofts(this List<Plan> all)
        {
            foreach (var home in all.FindAll(p => p.villagers > 0))
            {
                float far = home.half.y - 0.6f;   // the gable of a longhouse
                for (int stage = 1; stage <= 2; stage++)
                {
                    int side = stage == 1 ? 1 : -1;   // at the far end first, then above the door on the other side
                    all.Add(home.id == "hut" ? Loft(home, stage, new Vector3(side * 1.65f, 1.35f, 0), 90 * side, 1.42f, 0.75f, false)
                        : home.id == "timber" ? Loft(home, stage, new Vector3(-4, 3.4f, side * 1.6f), -90, 1.45f, 1, false)
                        : Loft(home, stage, new Vector3(side * 2.75f, 2.5f, side * (far - 1.5f)), 90 * side, 0.973f, 1, true));
                }
            }
            return all;
        }

        /// <summary>A room under the roof with a dormer. The foot of its front lies on the roof, which rises by slope metres per metre. In a longhouse it has a floor on the posts and a ladder.</summary>
        static Plan Loft(Plan home, int stage, Vector3 foot, float facing, float slope, float size, bool floor)
        {
            bool tiled = home.id == "timber"; string white = tiled ? "White" : "";
            var p = new Plan { id = home.id + "+" + stage, on = home.id, stage = stage, name = stage == 1 ? "Loft room" : "Second loft room", epoch = Mathf.Max(1, home.epoch), villagers = 1, half = home.half, phases = new[] { "Floor and beams", tiled ? "White plaster" : "Clay daub", tiled ? "Tiled roof" : "Thatched roof" } };
            var turn = Quaternion.Euler(0, facing, 0); Vector3 At(float x, float y, float z) => foot + turn * (new Vector3(x, y, z / slope) * size);
            if (floor)
            {
                const float high = 2.2f; float z = foot.z, inward = -Mathf.Sign(z);
                foreach (int e in new[] { -1, 1 }) Beam(p, Item.Post, 0, "post", new Vector3(-1.5f, high, z + e * 1.4f), new Vector3(1.5f, high, z + e * 1.4f), 0.16f);
                for (int i = -2; i <= 2; i++) Add(p, Item.Post, 0, "plank", new Vector3(i * 0.6f, high + 0.1f, z - 1.5f), Quaternion.LookRotation(Vector3.up, Vector3.forward), new Vector3(2.2f, 3, 1));
                Add(p, Item.Post, 0, "loftLadder", new Vector3(-0.9f, 0, z + inward * 2.3f), Quaternion.Euler(-inward * 17, 0, 0), Vector3.one);
            }
            foreach (int e in new[] { -1, 1 }) Beam(p, Item.Post, 0, "post", At(e * 0.6f, 0, -0.12f), At(e * 0.6f, 0.75f, -0.12f), 0.1f);
            Beam(p, Item.Post, 0, "post", At(0, 1.25f, -0.05f), At(0, 1.25f, -1.1f), 0.1f);
            var deep = new Vector3(size, size, size / slope);
            Add(p, Item.Daub, 1, "loftFront" + white, foot, turn, deep);
            foreach (int e in new[] { -1, 1 }) Add(p, Item.Daub, 1, "loftCheek" + white, At(e * 0.65f, 0, 0), turn, deep);
            foreach (string half in new[] { "L", "R" }) Add(p, tiled ? Item.Tile : Item.Thatch, 2, "loft" + (tiled ? "Tile" : "Reed") + half, foot, turn, deep);
            return p;
        }

        /// <summary>The fixed village of the first version: saves from then only tick the parts off, in this order.</summary>
        public static List<Plan> First()
        {
            Plan On(string id, float x, float z, float yaw = 0) => Find(id).At(new Vector3(x, 0, z), yaw);
            return new List<Plan>
            {
                On("hut", -7, -8), On("hut", 7, -8), On("house4", -13, 6), On("oven", 5.5f, 3), On("house5", 13, 7), On("house5", -22.5f, 6), On("well", 0, 9), On("house9", 0, 23, 90), On("ring", PalisadeCenter.x, PalisadeCenter.z),
                On("granary", 17.8f, 24, 180), On("pen", -16, -10), On("workshop", 21, -4.5f, -90), On("hall", -20.1f, 19.9f, 135), On("timber", 30, -19.5f, 230)
            };
        }

        [Serializable] class BakedPart { public string building, model, item; public int phase; public float x, y, z, ax, ay, az, bx, by, bz; }
        [Serializable] class BakedParts { public BakedPart[] parts; }
        static BakedPart[] baked;

        /// <summary>A building whose parts were each modelled in their own place, see Tools/blender/make_buildings.py.</summary>
        static Plan Baked(string id, string name, int epoch, int villagers, Vector2 half, params string[] phases)
        {
            baked ??= JsonUtility.FromJson<BakedParts>(Resources.Load<TextAsset>("buildings").text).parts;
            var p = new Plan { id = id, name = name, epoch = epoch, villagers = villagers, half = half, phases = phases };
            foreach (var b in baked)
                if (b.building == id)
                    p.slots.Add(new Slot { item = (Item)Enum.Parse(typeof(Item), b.item), phase = b.phase, model = id + "/" + b.model, pos = new Vector3(b.x, b.y, b.z), rot = Quaternion.identity, scale = Vector3.one, across = new Vector3(b.ax, b.ay, b.az), along = new Vector3(b.bx, b.by, b.bz) });
            return p;
        }

        /// <summary>The stones of the fire and the three logs to sit on, for walking around them. The first is the fire.</summary>
        public static readonly List<Plan> FirePlace = new List<Plan> { new Plan { id = "fire", half = new Vector2(1.2f, 1.2f) }, SeatLog(30), SeatLog(150), SeatLog(270) };
        /// <summary>The workplaces and the clay pit with the epoch they come in, for walking around them.</summary>
        public static readonly List<Plan> Workplaces = new List<Plan> { Workplace(Land.Stations[0], 1, 1.2f, 1.3f), Workplace(Land.Stations[1], 1, 1.6f, 1.6f), Workplace(Land.Stations[2], 1, 1.8f, 0.6f), Workplace(Land.Stations[3], Plans.From(Item.Tile), 1.3f, 1), Workplace(Land.Stations[4], Plans.From(Item.Ore), 2, 1.1f), Workplace(Land.ClayPit, 1, 2.4f, 2.4f) };
        static Plan Workplace(Vector3 at, int epoch, float x, float z) => new Plan { id = "work", pos = at, epoch = epoch, half = new Vector2(x, z) };
        static Plan SeatLog(float a) => new Plan { id = "seat", pos = Dir(a) * 2.3f, yaw = 90 - a, half = new Vector2(1, 0.4f) };

        static Vector3 Dir(float degrees) => new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), 0, Mathf.Sin(degrees * Mathf.Deg2Rad));

        static void Add(Plan p, Item item, int phase, string model, Vector3 pos, Quaternion rot, Vector3 scale)
            => p.slots.Add(new Slot { item = item, phase = phase, model = model, pos = pos, rot = rot, scale = scale });

        static void Beam(Plan p, Item item, int phase, string model, Vector3 from, Vector3 to, float thick)
            => Add(p, item, phase, model, from, Quaternion.FromToRotation(Vector3.up, to - from), new Vector3(thick, (to - from).magnitude, thick));

        static Plan Hut()
        {
            var p = new Plan { id = "hut", name = "Round hut", epoch = 0, villagers = 1, half = new Vector2(2.6f, 2.6f), phases = new[] { "Pole frame", "Reed cover" } };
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

        static Plan Longhouse(string id, string name, int epoch, int villagers, int bays)
        {
            const float bay = 3f, half = 3f, wall = 1.9f, ridge = 4.7f;
            float len = bays * bay, z0 = -len / 2;
            var p = new Plan
            {
                id = id, name = name, epoch = epoch, villagers = villagers, half = new Vector2(half + 0.6f, len / 2 + 0.6f),
                phases = new[] { "Posts and beams", "Thatched roof", "Wattle walls", "Clay daub" }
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
                        Gable(p, item, phase, model, k, half, end * len / 2, 3.42f, 4.86f);
                    }
            }
            return p;
        }

        /// <summary>A quarter of a gable wall. The outer pieces and the inner ones climb with the roof towards the ridge.</summary>
        static void Gable(Plan p, Item item, int phase, string model, int k, float half, float z, float outer, float inner)
            => Add(p, item, phase, model + (k is 0 or 3 ? "A" : "B"), new Vector3((k - 1.5f) * half / 2, 0, z), Quaternion.Euler(0, k > 1 ? 180 : 0, 0), new Vector3(half / 2, k is 0 or 3 ? outer : inner, 1));

        static Plan Oven()
        {
            var p = new Plan { id = "oven", name = "Clay oven", epoch = 1, half = new Vector2(1.4f, 1.4f), phases = new[] { "Clay dome" } };
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < (ring == 0 ? 7 : 4); i++)
                {
                    if (ring == 0 && i == 5) continue;   // Ofenloch
                    var d = Dir(i * 360f / (ring == 0 ? 7 : 4));
                    Add(p, Item.Daub, 0, ring == 0 ? "daubLow" : "daubTop", d * (ring == 0 ? 1.1f : 0.89f) + Vector3.up * (ring == 0 ? 0 : 0.72f), Quaternion.LookRotation(d), new Vector3(1, 0.5f, 1));   // a piece of the dome
                }
            return p;
        }

        static Plan Well()
        {
            var p = new Plan { id = "well", name = "Oak-lined well", epoch = 2, half = new Vector2(1.5f, 1.5f), phases = new[] { "Plank shaft", "Drawing frame" } };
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

        // ---------- Palisade in pieces, bridges, and what makes a town ----------
        static Plan Wall(float length = 9.44f)
        {
            var p = new Plan { id = "wall", name = "Palisade", epoch = 3, half = new Vector2(length / 2, 0.3f), phases = new[] { "Row of stakes" } };
            int n = Mathf.Max(1, Mathf.RoundToInt(length / 2.36f)); float wide = length / n;
            for (int i = 0; i < n; i++) Add(p, Item.Post, 0, "palisade", new Vector3((i + 0.5f) * wide - length / 2, 0, 0), Quaternion.identity, new Vector3(wide, 2.7f, 1));
            return p;
        }

        static Plan Gate()
        {
            var p = new Plan { id = "gate", name = "Village gate", epoch = 3, half = new Vector2(2.5f, 0.4f), phases = new[] { "Posts and beams" } };
            foreach (int side in new[] { -1, 1 })
            {
                Beam(p, Item.Post, 0, "post", new Vector3(side * 2.1f, 0, 0), new Vector3(side * 2.1f, 4.1f, 0), 0.38f);
                Beam(p, Item.Post, 0, "post", new Vector3(side * 2.1f, 2.5f, 0), new Vector3(side * 1.1f, 3.5f, 0), 0.18f);
            }
            Beam(p, Item.Post, 0, "post", new Vector3(-2.7f, 3.55f, 0), new Vector3(2.7f, 3.55f, 0), 0.3f);
            Beam(p, Item.Post, 0, "post", new Vector3(-2.5f, 4.05f, 0), new Vector3(2.5f, 4.05f, 0), 0.24f);
            return p;
        }

        static Plan Fence(float length = 3)
        {
            var p = new Plan { id = "fence", name = "Wattle fence", epoch = 1, half = new Vector2(length / 2 + 0.1f, 0.2f), phases = new[] { "Fence posts", "Wattle fence" } };
            int n = Mathf.Max(1, Mathf.RoundToInt(length / 1.5f)); float wide = length / n;
            for (int i = 0; i <= n; i++) Beam(p, Item.Log, 0, "post", new Vector3(i * wide - length / 2, 0, 0), new Vector3(i * wide - length / 2, 1.1f, 0), 0.11f);
            for (int i = 0; i < n; i++) Add(p, Item.Rods, 1, "wattle", new Vector3((i + 0.5f) * wide - length / 2, 0.05f, 0), Quaternion.identity, new Vector3(wide, 0.85f, 1));
            return p;
        }

        /// <summary>Beams across the water with split planks on them. The ends lie on the banks.</summary>
        static Plan Bridge(string id, string name, int epoch, float length, float width)
        {
            float top = 0.55f, end = length / 2;
            var p = new Plan { id = id, name = name, epoch = epoch, deck = top + 0.1f, half = new Vector2(width / 2 + 0.2f, end), phases = new[] { "Piles", "Beams", "Planks", "Handrail" } };
            int piles = Mathf.Max(2, Mathf.RoundToInt(length / 4));
            float Z(int i) => Mathf.Lerp(-end + 1.4f, end - 1.4f, i / (piles - 1f));
            for (int i = 0; i < piles; i++) foreach (int side in new[] { -1, 1 }) Beam(p, Item.Log, 0, "post", new Vector3(side * width * 0.42f, -1.3f, Z(i)), new Vector3(side * width * 0.42f, top, Z(i)), 0.24f);
            for (int i = 0; i < piles - 1; i++) foreach (int side in new[] { -1, 1 }) Beam(p, Item.Post, 1, "post", new Vector3(side * width * 0.42f, top - 0.06f, Z(i)), new Vector3(side * width * 0.42f, top - 0.06f, Z(i + 1)), 0.2f);
            int planks = Mathf.RoundToInt((length - 2.4f) / 0.62f);
            for (int i = 0; i < planks; i++)
            {
                float z = Mathf.Lerp(-end + 1.35f, end - 1.35f, i / (planks - 1f));
                Add(p, Item.Post, 2, "plank", new Vector3(-width / 2, top + 0.05f, z), Quaternion.LookRotation(Vector3.up, Vector3.right), new Vector3(2.3f, width, 1));
            }
            foreach (int e in new[] { -1, 1 })   // a ramp of two planks down to the bank
                foreach (int side in new[] { -1, 1 })
                {
                    var from = new Vector3(side * width * 0.24f, 0.02f, e * end); var to = new Vector3(side * width * 0.24f, top + 0.07f, e * (end - 1.5f));
                    Add(p, Item.Post, 2, "plank", from, Quaternion.LookRotation(Vector3.Cross(to - from, Vector3.right) * e, to - from), new Vector3(width * 1.9f, (to - from).magnitude, 1));
                }
            for (int i = 0; i < piles; i++) foreach (int side in new[] { -1, 1 }) Beam(p, Item.Log, 3, "post", new Vector3(side * width * 0.47f, top, Z(i)), new Vector3(side * width * 0.47f, top + 1, Z(i)), 0.12f);
            foreach (int side in new[] { -1, 1 }) for (int i = 0; i < piles - 1; i++) Beam(p, Item.Log, 3, "post", new Vector3(side * width * 0.47f, top + 0.95f, Z(i)), new Vector3(side * width * 0.47f, top + 0.95f, Z(i + 1)), 0.1f);
            return p;
        }

        static Plan Field()
        {
            var p = new Plan { id = "field", name = "Wheat field", epoch = 2, half = new Vector2(3.4f, 2.3f), phases = new[] { "Wattle edge", "Seed" } };
            foreach (int side in new[] { -1, 1 }) for (int i = 0; i < 4; i++) Add(p, Item.Rods, 0, "wattle", new Vector3(-2.4f + i * 1.6f, 0, side * 2.1f), Quaternion.identity, new Vector3(1.6f, 0.35f, 1));
            for (int i = 0; i < 18; i++) Add(p, Item.Reed, 1, "wheat", new Vector3(-2.6f + i % 6 * 1.04f, 0, -1.2f + i / 6 * 1.2f), Quaternion.Euler(0, i * 71, 0), Vector3.one);
            return p;
        }

        /// <summary>A roof of thatch on posts, open on all sides. Bays along z like a longhouse, two rows of thatch on each side.</summary>
        static void OpenRoof(Plan p, int phase, int bays, float bay, float half, float wall, float ridge, float below)
        {
            float z0 = -bays * bay / 2;
            foreach (int side in new[] { -1, 1 })
            {
                var eave = new Vector3(side * (half + 0.7f), wall - below, 0); var top = new Vector3(0, ridge + 0.15f, 0);
                var up = (top - eave).normalized; var normal = new Vector3(side * up.y, Mathf.Abs(up.x), 0); float row = (top - eave).magnitude / 2;
                for (int j = 0; j < 2; j++) for (int c = 0; c < bays * 2; c++)
                    Add(p, Item.Thatch, phase, Kinds[(j * 5 + c + (side + 1) / 2) % 3], eave + up * (row * j) + normal * (0.1f + 0.03f * j) + new Vector3(0, 0, z0 + bay * (c + 0.5f) / 2), Quaternion.LookRotation(normal, up), new Vector3(bay * 0.52f, row * 1.06f, 1));
            }
        }

        static void Frame(Plan p, int bays, float bay, float half, float wall, float ridge, float foot = 0)
        {
            float z0 = -bays * bay / 2;
            for (int f = 0; f <= bays; f++)
            {
                float z = z0 + f * bay;
                foreach (int side in new[] { -1, 1 })
                {
                    Beam(p, Item.Post, 0, "post", new Vector3(side * half, foot, z), new Vector3(side * half, wall, z), 0.28f);
                    Beam(p, Item.Post, 0, "post", new Vector3(side * half, wall, z), new Vector3(0, ridge, z), 0.18f);
                }
                Beam(p, Item.Post, 0, "post", new Vector3(-half, wall, z), new Vector3(half, wall, z), 0.2f);
                if (f == bays) break;
                for (int k = -1; k <= 1; k++) Beam(p, Item.Post, 0, "post", new Vector3(k * half, k == 0 ? ridge : wall, z), new Vector3(k * half, k == 0 ? ridge : wall, z + bay), 0.2f);
            }
        }

        static Plan Market()
        {
            var p = new Plan { id = "market", name = "Market hall", epoch = 11, half = new Vector2(3.8f, 6.8f), phases = new[] { "Posts and beams", "Thatched roof", "Stalls", "Goods" } };
            Frame(p, 4, 3.1f, 3.1f, 2.9f, 5.4f); OpenRoof(p, 1, 4, 3.1f, 3.1f, 2.9f, 5.4f, 0.55f);
            for (int s = 0; s < 6; s++)
            {
                float x = s % 2 * 3.8f - 1.9f, z = (s / 2 - 1) * 3.6f;
                foreach (int e in new[] { -1, 1 }) Beam(p, Item.Log, 2, "post", new Vector3(x, 0, z + e * 0.9f), new Vector3(x, 0.8f, z + e * 0.9f), 0.2f);
                for (int k = -1; k <= 1; k++) Add(p, Item.Post, 2, "plank", new Vector3(x + k * 0.27f, 0.84f, z - 1.1f), Quaternion.LookRotation(Vector3.up, Vector3.forward), new Vector3(1, 2.2f, 1));
                if (s % 3 == 0) for (int k = 0; k < 3; k++) Add(p, Item.Clay, 3, "pot", new Vector3(x, 0.88f, z - 0.6f + k * 0.6f), Quaternion.Euler(0, k * 70, 0), Vector3.one * (0.7f + 0.1f * k));
                else Add(p, Item.Rods, 3, "d_basket", new Vector3(x, 0.88f, z - 0.3f), Quaternion.Euler(0, s * 50, 0), Vector3.one * 0.8f);
            }
            return p;
        }

        static Plan Tower()
        {
            const float top = 6.2f, r = 1.35f;
            var p = new Plan { id = "tower", name = "Lookout tower", epoch = 11, half = new Vector2(2.1f, 2.1f), phases = new[] { "Posts and beams", "Floor", "Thatched roof" } };
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Beam(p, Item.Post, 0, "post", new Vector3(x * 1.75f, 0, z * 1.75f), new Vector3(x * r, 8.4f, z * r), 0.3f);
            for (int s = 0; s < 4; s++)
            {
                var q = Quaternion.Euler(0, s * 90, 0);
                Beam(p, Item.Post, 0, "post", q * new Vector3(-1.7f, 0.5f, 1.68f), q * new Vector3(1.55f, 3.4f, 1.58f), 0.16f); Beam(p, Item.Post, 0, "post", q * new Vector3(1.6f, 3.4f, 1.58f), q * new Vector3(-1.5f, top, 1.48f), 0.16f);
                Beam(p, Item.Post, 0, "post", q * new Vector3(-1.7f, top - 0.1f, 1.45f), q * new Vector3(1.7f, top - 0.1f, 1.45f), 0.2f);
                Beam(p, Item.Post, 0, "post", q * new Vector3(-1.45f, top + 0.95f, 1.42f), q * new Vector3(1.45f, top + 0.95f, 1.42f), 0.12f);
            }
            for (int i = 0; i < 6; i++) Add(p, Item.Post, 1, "plank", new Vector3(-1.75f, top + 0.05f, -1.35f + i * 0.54f), Quaternion.LookRotation(Vector3.up, Vector3.right), new Vector3(2, 3.5f, 1));
            for (int s = 0; s < 4; s++)
            {
                var q = Quaternion.Euler(0, s * 90, 0); var eave = new Vector3(0, 8.1f, 2.05f); var peak = new Vector3(0, 9.9f, 0); var up = (peak - eave).normalized;
                Add(p, Item.Thatch, 2, "thatchTop", q * eave, q * Quaternion.LookRotation(new Vector3(0, -up.z, up.y), up), new Vector3(1.75f, (peak - eave).magnitude, 1));
            }
            return p;
        }

        /// <summary>A small house on the bank whose wheel hangs over the water on its +x side.</summary>
        static Plan Mill()
        {
            var p = new Plan { id = "mill", name = "Watermill", epoch = 11, half = new Vector2(2.9f, 3.5f), phases = new[] { "Posts and beams", "Thatched roof", "Wattle walls", "Clay daub", "Water wheel" } };
            const float h = 2.3f, wall = 1.98f, ridge = 4.9f;   // as steep as the gable pieces of the longhouse
            Frame(p, 2, 3, h, wall, ridge); OpenRoof(p, 1, 2, 3, h, wall, ridge, 0.78f);
            for (int phase = 2; phase <= 3; phase++)
            {
                var item = phase == 2 ? Item.Rods : Item.Daub; string model = phase == 2 ? "wattle" : "daub";
                foreach (int side in new[] { -1, 1 }) for (int c = 0; c < 4; c++) Add(p, item, phase, model, new Vector3(side * h, 0, -2.25f + c * 1.5f), Quaternion.Euler(0, 90 * side, 0), new Vector3(1.5f, wall, 1));
                foreach (int end in new[] { -1, 1 }) for (int k = 0; k < 4; k++) if (end > 0 || k != 2) Gable(p, item, phase, model, k, h, end * 3, 3.5f, 5.02f);
            }
            Beam(p, Item.Post, 4, "post", MillAxle + Vector3.left * 1.6f, MillAxle + Vector3.right * 0.6f, 0.26f);
            for (int i = 0; i < 8; i++)
            {
                var q = Quaternion.Euler(i * 45, 0, 0);
                foreach (float x in new[] { -0.42f, 0.42f }) Beam(p, Item.Post, 4, "post", MillAxle + Vector3.right * x, MillAxle + Vector3.right * x + q * Vector3.up * 1.62f, 0.1f);
                Add(p, Item.Post, 4, "wheel", MillAxle, q, Vector3.one);   // an eighth of the rim with its paddle
            }
            return p;
        }
        /// <summary>Middle of the sails of the windmill, relative to it.</summary>
        public static readonly Vector3 Sails = new Vector3(0, 6, 2.2f);
        /// <summary>Middle of the mill wheel, relative to the mill.</summary>
        public static readonly Vector3 MillAxle = new Vector3(3.9f, 1.05f, 0);

        /// <summary>Something small made of whole models, each one part.</summary>
        static Plan Thing(string id, string name, int epoch, Item item, Vector2 half, params (string model, float x, float z, float yaw, float size)[] parts)
        {
            var p = new Plan { id = id, name = name, epoch = epoch, half = half, phases = new[] { "Set it up" } };
            foreach (var (model, x, z, yaw, size) in parts) Add(p, item, 0, model, new Vector3(x, 0, z), Quaternion.Euler(0, yaw, 0), Vector3.one * size);
            return p;
        }

        /// <summary>Three metres of a way, in two parts.</summary>
        static Plan Way(string id, string name, Item item, string model)
        {
            var p = Thing(id, name, 1, item, new Vector2(1.5f, 0.8f), (model, -0.75f, 0, 0, 1), (model, 0.75f, 0, 180, 1)); p.phases = new[] { "Lay the way" };
            return p;
        }

        static Plan Palisade()
        {
            var p = new Plan { id = "ring", name = "Palisade", epoch = 3, phases = new[] { "Row of stakes" } };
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
