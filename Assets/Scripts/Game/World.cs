using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Villages.Lang;

namespace Villages
{
    /// <summary>Landscape, light, day and night, and the life that appears with every epoch.</summary>
    public class World : MonoBehaviour
    {
        public const float ShoreZ = Land.ShoreZ, Border = Land.Border;
        public static Vector3[] StationPos => Land.Stations;
        static readonly string[] StationModels = { "s_split", "s_mix", "s_rack", "s_kiln", "s_smelt" };

        public readonly List<Tree> trees = new List<Tree>();
        public readonly List<Gather> gathers = new List<Gather>();
        readonly List<GameObject>[] byEpoch = System.Array.ConvertAll(Plans.EpochNames, _ => new List<GameObject>()); public readonly List<Roamer> herd = new List<Roamer>(); public List<Wild> wild = new List<Wild>();
        ScreenSpaceAmbientOcclusionVolumeOverride ao;
        Bloom bloom; ColorAdjustments grading; DepthOfField distance; FilmGrain grain; ShadowsMidtonesHighlights mood;
        Light sun, fireLight; readonly Transform[] flames = new Transform[5]; Material[] grounds; Lake lake; Vector3[,] seen; Texture2D map, worn;
        System.Random rnd;

        /// <summary>0 at noon, 1 at midnight.</summary>
        public float Night { get; private set; }
        /// <summary>1 while the sun is at the horizon.</summary>
        public float LowSun { get; private set; }

        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        public static float Height(float x, float z) => Land.Height(x, z);

        public void Build(Village village)
        {
            rnd = new System.Random(11);
            Shader.SetGlobalFloat("_HomeCount", 0);
            Ground();
            var fire = Art.Make("fire", transform, Vector3.zero);
            fire.AddComponent<CapsuleCollider>().radius = 0.9f;
            for (int i = 0; i < flames.Length; i++) flames[i] = Art.Make("flame", fire.transform, i == 0 ? new Vector3(0, 0.08f, 0) : Quaternion.Euler(0, i * 90 + 20, 0) * new Vector3(0, 0.08f, 0.2f), i * 77).transform;
            fireLight = PointLight(fire.transform, new Vector3(0, 2.4f, 0), 14);
            foreach (var t in flames) foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 1; i < Plans.FirePlace.Count; i++) { var log = Art.Make("seat", transform, Plans.FirePlace[i].pos, Plans.FirePlace[i].yaw); log.AddComponent<BoxCollider>(); log.AddComponent<Seat>().first = 2 * (i - 1); }
            Woods();
            for (int i = 0; i < 26; i++) { bool east = i < 16; float x = east ? R(34, 42) : R(-45, -36), z = east ? R(-13, 16) : R(22, 74); if (Land.FromWater(x, z) > 1.5f) AddGather(Art.Variant("hazel", i), Item.Rods, "Cut rods", new Vector3(x, 0, z), R(0.9f, 1.3f), 0.8f); }
            for (int i = 0; i < 44; i++) { float x = -28 + i * 1.3f; AddGather("reeds", Item.Reed, "Cut reed", new Vector3(x, -0.3f, Land.Shore(x) + R(-1.6f, 1)), R(0.8f, 1.15f), 0.9f); }
            for (int i = 0; i < 26; i++)
            {
                float a = R(0, 6.28f), z = R(-18, 100), side = rnd.Next(2) * 2 - 1;   // around the pond and here and there by the river
                var p = i < 14 ? Land.Pond + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(9, 11.5f) : new Vector3(Land.RiverX(z) + side * (Land.RiverHalf + R(-0.6f, 0.4f)), 0, z); p.y = -0.3f;
                AddGather("reeds", Item.Reed, "Cut reed", p, R(0.7f, 1.1f), 0.9f);
            }
            var tufts = new List<Vector4>();
            for (int i = 0; i < 1500; i++) { float a = R(0, 6.28f), r = R(3, 100), x = Land.Middle.x + r * Mathf.Cos(a), z = Land.Middle.z + r * Mathf.Sin(a); tufts.Add(new Vector4(x, z, R(0, 360), R(0.7f, 1.5f))); }
            var rocks = new List<Transform>();
            for (int i = 0; i < 96; i++)
            {
                float x = R(-60, 60), z = R(-32, -27);
                if (i >= 60) { z = R(-26, 110); x = Land.RiverX(z) + (rnd.Next(2) * 2 - 1) * R(3.2f, 6.2f); } else if (i >= 26) { z = R(-28, 66); x = Land.BrookX(z) + R(-2.2f, 2.2f); }
                rocks.Add(Art.Make(i % 2 == 0 ? "rock" : i < 26 && i % 4 == 1 ? "rockb" : "rockc", transform, new Vector3(x, 0, z), R(0, 360), i < 26 || i >= 60 ? R(0.3f, 1.1f) : R(0.22f, 0.55f)).transform);   // the flat rockb would drown in river and brook
            }
            var hills = new[] { new Vector3(-165, -3, 165), new Vector3(-45, -3, 232), new Vector3(135, -3, 205), new Vector3(-200, -3, 45), new Vector3(215, -3, 45), new Vector3(200, -3, 140), new Vector3(-170, -3, -165), new Vector3(-60, -3, -205), new Vector3(60, -3, -195), new Vector3(165, -3, -150) };
            for (int i = 0; i < hills.Length; i++) Art.Make(i % 2 == 0 ? "hill" : "hillb", transform, hills[i], R(-30, 30), 1.6f);

            // ab den ersten Bauern: Lehmgrube, Werkplätze, Ziegen, dann Getreide und Töpfe
            byEpoch[Plans.From(Item.Clay)].Add(AddGather("claypit", Item.Clay, "Dig clay", Land.ClayPit, 1, 2.3f).gameObject);
            for (int i = 0; i < 3; i++) byEpoch[1].Add(StationView.Create(transform, StationModels[i], StationPos[i], village.stations[i]).gameObject);
            for (int i = 0; i < 5; i++) { herd.Add(Roamer.Create(transform, new Vector3(-15, 0, -13), 4.5f)); byEpoch[1].Add(herd[i].gameObject); }
            for (int i = 0; i < 4; i++) byEpoch[3].Add(Roamer.Create(transform, new Vector3(-6, 0, -19), 3f).gameObject);
            Later(village); Cliffs();
            SetEpoch(0);
            HeightMap();
            Grass(tufts);
            Current(rocks);
            Undergrowth(village.B.beasts);
            Settle(village.sites);

            sun = new GameObject("Sonne").AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Hard;   // weich macht sie SunShadow.hlsl
             sun.transform.SetParent(transform);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.skybox = Resources.Load<Material>("Sky");
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;   // needs "m_FogStripping: 1" in GraphicsSettings: the scene has no fog, so the build would drop it
            gameObject.AddComponent<Clouds>();
            var volume = gameObject.AddComponent<Volume>();
            var profile = volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            // only lights are brighter than the threshold: flames, sparks, embers, fireflies, sun, moon, glints. White linen at noon stays below.
            bloom = profile.Add<Bloom>(true); bloom.threshold.value = 1.35f; bloom.scatter.value = 0.74f; bloom.tint.value = new Color(1, 0.93f, 0.84f); bloom.clamp.value = 12;
            profile.Add<Tonemapping>(true).mode.value = TonemappingMode.Neutral;
            profile.Add<Vignette>(true).intensity.value = 0.2f;
            ao = profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true);
            ao.quality = ScreenSpaceAmbientOcclusionQuality.Custom;
            ao.radius = 1; ao.directLightingStrength = 0.25f; ao.falloffDistance = 60;
            grading = profile.Add<ColorAdjustments>(true); grading.saturation.value = 8;
            // like a film: shadows a little cool, lights a little warm, a fine grain, and only what lies beyond the village out of focus
            mood = profile.Add<ShadowsMidtonesHighlights>(true); mood.shadows.value = new Vector4(0.94f, 0.98f, 1.09f, 0); mood.highlights.value = new Vector4(1.05f, 1, 0.92f, 0);
            grain = profile.Add<FilmGrain>(true); grain.type.value = FilmGrainLookup.Thin1; grain.intensity.value = 0.14f; grain.response.value = 0.7f;
            distance = profile.Add<DepthOfField>(true); distance.mode.value = DepthOfFieldMode.Gaussian; distance.gaussianMaxRadius.value = 0.6f;
        }

        /// <summary>What comes later: stones and bog ore by the lake, the smelter, the bench of the tile maker, and the hens of the timber house.</summary>
        void Later(Village village)
        {
            foreach (var p in new[] { new Vector3(-27, 0, -25.5f), new Vector3(-13, 0, -27.5f), new Vector3(8, 0, -27), new Vector3(16, 0, -26), new Vector3(22, 0, -28), new Vector3(38, 0, -26.5f) })
                byEpoch[Plans.From(Item.Stone)].Add(AddGather("quarry", Item.Stone, "Gather stones", p, 1, 1).gameObject);
            foreach (float x in new[] { -20, 3, 12, 28, 41f }) byEpoch[Plans.From(Item.Ore)].Add(AddGather("lode", Item.Ore, "Break ore", new Vector3(x, 0, -29.6f), 1, 1, x * 40).gameObject);
            for (int i = 3; i < 5; i++) byEpoch[Plans.From(village.stations[i].product)].Add(StationView.Create(transform, StationModels[i], StationPos[i], village.stations[i]).gameObject);
            for (int i = 0; i < 7; i++) byEpoch[Plans.Find("timber").epoch].Add(Roamer.Hen(transform, new Vector3(24.5f, 0, -24.3f), 2.6f).gameObject);
        }

        /// <summary>What lies and grows under the trees, and who lives there.</summary>
        void Undergrowth(Beast[] beasts)
        {
            string[] logs = { "mosslog", "mosslogb", "mosslogc" }, small = { "shrooms", "shroomsb", "shroomsc", "shrooms" };
            var fallen = new List<Vector3>();
            for (int i = 0; i < 6000 && fallen.Count < 95; i++)
            {
                float a = R(0, 6.28f), r = 128 * Mathf.Sqrt(R(0, 1)), x = Land.Middle.x + r * Mathf.Cos(a), z = Land.Middle.z + r * Mathf.Sin(a), turn = R(0, 360), size = R(0.8f, 1.2f), luck = R(0, 1); int n = fallen.Count;
                bool log = n < 34; float reach = log ? 3.4f * size : 0.9f, clear = log ? 1.15f : 0.7f; var p = new Vector3(x, 0, z); var along = Quaternion.Euler(0, turn, 0) * Vector3.forward;
                if (luck > Land.Forest(x, z) || Land.FromWater(x, z) < reach + 0.6f || z < -20 || Free(p) < reach || fallen.Exists(f => (f - p).sqrMagnitude < (log ? 90 : 9))) continue;
                bool Hits(Vector3 q) { var d = q - p; d.y = 0; float k = Mathf.Clamp(Vector3.Dot(d, along), -reach, reach); return (d - along * k).magnitude < clear; }
                if (trees.Exists(t => Hits(t.transform.position))) continue;
                fallen.Add(p);
                // a log lies along the slope of the ground
                float fore = Height(x + along.x * 2, z + along.z * 2), back = Height(x - along.x * 2, z - along.z * 2);
                var rot = log ? Quaternion.LookRotation(new Vector3(along.x * 4, fore - back, along.z * 4)) : Quaternion.Euler(0, turn, 0); p.y = log ? (fore + back) / 2 : Height(x, z);
                var go = Art.Make(log ? logs[n % 3] : n < 48 ? "mossstump" : small[n % 4], transform, p, rot, Vector3.one * size); loose.Add(go.transform);
                if (log) { var c = go.AddComponent<CapsuleCollider>(); c.direction = 2; c.radius = 0.36f; c.height = 5; c.center = new Vector3(0, 0.24f, 0); }
                else if (n < 48) { var c = go.AddComponent<CapsuleCollider>(); c.radius = 0.32f; c.height = 1; c.center = new Vector3(0, 0.25f, 0); }
            }
            wild = Villages.Wild.All(this, beasts, rnd); new GameObject("Fisch").AddComponent<Fish>().transform.SetParent(transform);
        }

        /// <summary>Rock faces at the end of the lake and behind the forest. The big one carries the waterfall.</summary>
        void Cliffs()
        {
            var fall = Quaternion.Euler(0, 38, 0);
            Solid(Art.Make("cliff", transform, FallAt, fall, Vector3.one), new Vector3(0, 4, -4), new Vector3(36, 9, 11));
            var water = Art.Make("fall", transform, FallAt, fall, Vector3.one).GetComponent<MeshRenderer>(); water.shadowCastingMode = ShadowCastingMode.Off;
            water.sharedMaterial = new Material(Resources.Load<Material>("Fall")) { name = "Wasserfall" };
            water.sharedMaterial.SetColor("_BaseColor", Color.Lerp(Art.Col("water"), Art.Col("day"), 0.35f)); water.sharedMaterial.SetColor("_FoamColor", Color.Lerp(Color.white, Art.Col("day"), 0.3f));
            foreach (var (model, x, z, yaw, size) in new[] { ("cliffb", -66f, -30f, 70f, 1.5f), ("cliffc", 66f, -29f, -60f, 1.6f), ("cliffb", 72f, -38f, -40f, 1.9f), ("cliffb", 141f, 14f, -100f, 2f), ("cliffc", 112f, 134f, 215f, 2.2f), ("cliffb", 6f, 172f, 180f, 2.3f), ("cliffc", -58f, 154f, 150f, 2.2f), ("cliffc", -116f, 34f, 95f, 2.1f) })
                Solid(Art.Make(model, transform, new Vector3(x, Height(x, z) - 0.6f, z), Quaternion.Euler(0, yaw, 0), Vector3.one * size), new Vector3(0, 1.2f, 0), new Vector3(7, 4, 4));
            void Solid(GameObject rock, Vector3 center, Vector3 size) { cliffs.Add(rock); var c = rock.AddComponent<BoxCollider>(); c.center = center; c.size = size; }
        }
        /// <summary>Foot of the big cliff in the lake.</summary>
        public static readonly Vector3 FallAt = new Vector3(-55, -0.6f, -49);
        /// <summary>Where the water hits the lake, x metres beside the middle.</summary>
        public static Vector3 FallFoot(float x = 0) { var p = FallAt + Quaternion.Euler(0, 38, 0) * new Vector3(x, 0, 5); p.y = Lake.Level; return p; }
        readonly List<GameObject> cliffs = new List<GameObject>();

        /// <summary>Somebody fells a tree. It falls for all players.</summary>
        public void Fell(Tree tree, int who, Vector3 axis) => Game.I.V.Do(new Op { what = Deed.Fell, who = who, a = trees.IndexOf(tree), yaw = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg });

        /// <summary>A tree falls, for everybody who is here.</summary>
        public void OnFelled(Op op)
        {
            if (op.a < 0 || op.a >= trees.Count) return;
            trees[op.a].Fell(Quaternion.Euler(0, op.yaw, 0) * Vector3.forward);
            if (op.who >= 0) Game.I.chatter.Near(trees[op.a].transform.position, 16, Talk.Tree, op.who);
        }

        /// <summary>The pen is ready: the goats of the first farmers move in.</summary>
        public void Fold(Vector3 middle) { foreach (var g in herd) g.Move(middle, 1.9f, true); }

        /// <summary>A place to harvest. What gets its own turn takes no number from the random row, so everything planted after it stays where it is.</summary>
        Gather AddGather(string model, Item item, string verb, Vector3 pos, float scale, float radius, float? turn = null)
        {
            var g = Art.Make(model, transform, pos, turn ?? R(0, 360), scale).AddComponent<Gather>();
            g.item = item; g.verb = verb; if (item is Item.Clay or Item.Stone or Item.Ore) Art.Firm(g.gameObject);
            if (item == Item.Clay) { var flat = g.gameObject.AddComponent<BoxCollider>(); flat.isTrigger = true; flat.size = new Vector3(radius * 1.7f, 0.6f, radius * 1.7f); }   // a pit lies in the ground, one stands in it
            else { var c = g.gameObject.AddComponent<SphereCollider>(); c.isTrigger = true; c.radius = radius; c.center = new Vector3(0, item is Item.Stone or Item.Ore ? 0.3f : 1, 0); }
            gathers.Add(g);
            return g;
        }

        /// <summary>Light of fire and hearth. Paler than the flame, so that grass, clothes and faces keep a colour of their own in it.</summary>
        static Color Firelight => Color.Lerp(Art.Col("flame"), Art.Col("dusk"), 0.75f);

        public static Light PointLight(Transform parent, Vector3 pos, float range)
        {
            var l = new GameObject("Licht").AddComponent<Light>();
            l.type = LightType.Point; l.color = Firelight; l.range = range;
            l.transform.SetParent(parent, false); l.transform.localPosition = pos;
            return l;
        }

        const float GroundCell = 4.4f;
        void Ground()
        {
            const int n = 90; const float cell = GroundCell;
            var color = new int[n, n, 2];
            for (int k = 0; k < n; k++) for (int i = 0; i < n; i++) for (int half = 0; half < 2; half++) color[i, k, half] = rnd.Next(3);
            // fine wherever people go, coarse behind the border
            var mesh = Facets("Boden", new Vector2(-n / 2 * cell, ShoreZ - 2 * cell), cell, n, n, (i, k) => i >= 21 && i < 77 && k < 47, z => z > ShoreZ + cell, Height, color, out seen);
            var ground = Surface(mesh, System.Array.ConvertAll(new[] { "grass", "grass2", "grass3" }, m => new Material(Art.Mat(m))));
            ground.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
            grounds = ground.sharedMaterials;
            // the bed of the lake beyond the ground: nobody sees it, but haze and focus ask how far away things are, and the water leaves no depth
            var bed = new Mesh { name = "Seegrund", vertices = new[] { new Vector3(-215, -1.9f, -245), new Vector3(-215, -1.9f, ShoreZ - 1), new Vector3(215, -1.9f, ShoreZ - 1), new Vector3(215, -1.9f, -245) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            bed.RecalculateNormals(); Surface(bed, Art.Mat("stoneDark")).shadowCastingMode = ShadowCastingMode.Off;

            lake = Lake.Create(Surface(Facets("See", new Vector2(-211.2f, ShoreZ + 4 - 24 * 8.8f), 8.8f, 48, 60, (i, k) => k < 25, z => z < ShoreZ - 4, (x, z) => Lake.Level, new int[48, 60, 2], out _), new Material[1]));
        }

        MeshRenderer Surface(Mesh mesh, params Material[] materials)
        {
            var go = new GameObject(mesh.name); go.transform.SetParent(transform);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = materials;
            return r;
        }

        /// <summary>
        /// Flat shaded grid for the shader's displacement: every corner also knows the two others of its triangle. Fine cells are split 4 x 4;
        /// a coarse cell next to them takes over their edge points, so no cracks appear. Where shifted says so, corners leave the grid a little and the triangles look grown.
        /// </summary>
        static Mesh Facets(string name, Vector2 corner, float cell, int nx, int nz, System.Func<int, int, bool> fine, System.Func<float, bool> shifted, System.Func<float, float, float> height, int[,,] color, out Vector3[,] p)
        {
            const int sub = 4;
            var shift = new System.Random(5); var points = p = new Vector3[nx * sub + 1, nz * sub + 1];
            bool Fine(int i, int k) => i >= 0 && k >= 0 && i < nx && k < nz && fine(i, k);
            for (int i = 0; i <= nx * sub; i++)
                for (int k = 0; k <= nz * sub; k++)
                {
                    float x = corner.x + i * cell / sub, z = corner.y + k * cell / sub, sx = (float)shift.NextDouble() - 0.5f, sz = (float)shift.NextDouble() - 0.5f;
                    if (Fine(i / sub, k / sub) && Fine((i - 1) / sub, (k - 1) / sub) && i > 0 && k > 0 && shifted(z)) { x += sx * 0.5f * cell / sub; z += sz * 0.5f * cell / sub; }
                    points[i, k] = new Vector3(x, height(x, z), z);
                }
            var verts = new List<Vector3>(); var b = new List<Vector2>(); var c = new List<Vector2>(); var tris = new[] { new List<int>(), new List<int>(), new List<int>() };
            void Tri(int list, params Vector3[] t)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 v = t[i], e = t[(i + 1) % 3] - v, f = t[(i + 2) % 3] - v;
                    tris[list].Add(verts.Count); verts.Add(v); b.Add(new Vector2(e.x, e.z)); c.Add(new Vector2(f.x, f.z));
                }
            }
            var ring = new List<Vector3>();
            for (int k = 0; k < nz; k++)
                for (int i = 0; i < nx; i++)
                {
                    int x = i * sub, z = k * sub, upper = color[i, k, 0], lower = color[i, k, 1];
                    if (fine(i, k))
                    {
                        for (int v = z; v < z + sub; v++)
                            for (int u = x; u < x + sub; u++)
                            {
                                Tri(v - z >= u - x ? upper : lower, p[u, v], p[u, v + 1], p[u + 1, v + 1]);
                                Tri(v - z > u - x ? upper : lower, p[u, v], p[u + 1, v + 1], p[u + 1, v]);
                            }
                        continue;
                    }
                    ring.Clear();
                    for (int s = 0, step = Fine(i - 1, k) ? 1 : sub; s < sub; s += step) ring.Add(p[x, z + s]);
                    for (int s = 0, step = Fine(i, k + 1) ? 1 : sub; s < sub; s += step) ring.Add(p[x + s, z + sub]);
                    int half = ring.Count;
                    for (int s = 0, step = Fine(i + 1, k) ? 1 : sub; s < sub; s += step) ring.Add(p[x + sub, z + sub - s]);
                    for (int s = 0, step = Fine(i, k - 1) ? 1 : sub; s < sub; s += step) ring.Add(p[x + sub - s, z]);
                    if (ring.Count == 4) { Tri(upper, ring[0], ring[1], ring[2]); Tri(lower, ring[0], ring[2], ring[3]); }
                    else for (int s = 0; s < ring.Count; s++) Tri(s < half ? upper : lower, (p[x, z] + p[x + sub, z + sub]) / 2, ring[s], ring[(s + 1) % ring.Count]);
                }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, subMeshCount = 3 };
            mesh.SetVertices(verts); mesh.SetUVs(1, b); mesh.SetUVs(2, c);
            for (int i = 0; i < 3; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var box = mesh.bounds; box.Expand(2); mesh.bounds = box;   // Platz für die Verschiebung im Shader
            return mesh;
        }

        /// <summary>How far the shader lifts the ground, in metres. Only what is seen: colliders and parts stay on Height, so it is zero under everything that stands; feet and eyes follow Seen.</summary>
        public static float Relief(float x, float z)
        {
            var p = new Vector3(x, 0, z);
            float d = new Vector2(x - Land.Middle.x, z - Land.Middle.z).magnitude;
            float amount = Mathf.Lerp(0.15f, 0.8f, Mathf.Max(Mathf.InverseLerp(80, 106, d), Mathf.InverseLerp(-52, -68, x)) * Mathf.InverseLerp(-24, -14, z)) * Mathf.InverseLerp(126, 116, d);
            float bumps = 0.55f * Mathf.PerlinNoise(x * 0.21f + 90, z * 0.21f + 90) + 0.45f * Mathf.PerlinNoise(x * 0.63f + 40, z * 0.63f + 40);
            return amount * Mathf.SmoothStep(0, 1, Free(p) / 1.6f) * Mathf.SmoothStep(0, 1, (bumps - 0.25f) / 0.45f);
        }

        /// <summary>Distance to the nearest place that has to stay flat and bare from the start: fire, workplaces and water. Negative inside.</summary>
        public static float Free(Vector3 p)
        {
            float free = Mathf.Min(p.magnitude - 3.3f, Land.FromWater(p.x, p.z) - 0.2f);
            foreach (var s in StationPos) free = Mathf.Min(free, (p - s).magnitude - 3);
            return Mathf.Min(free, (p - Land.ClayPit).magnitude - 3.2f);
        }

        /// <summary>Metres from a point to the footprint of a building, 0 inside.</summary>
        static float Beside(Plan plan, float x, float z)
        {
            if (plan.id == "ring") return Mathf.Max(0, Mathf.Abs(new Vector2(x - plan.pos.x, z - plan.pos.z).magnitude - Plans.PalisadeRadius) - 0.8f);
            var l = Quaternion.Euler(0, -plan.yaw, 0) * new Vector3(x - plan.pos.x, 0, z - plan.pos.z);
            return new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - plan.half.x), Mathf.Max(0, Mathf.Abs(l.z) - plan.half.y)).magnitude;
        }

        /// <summary>Makes room for buildings: levels the ground under them and takes trees, bushes and grass away.</summary>
        public void Settle(IEnumerable<Site> sites)
        {
            bool any = false;
            foreach (var s in sites)
            {
                var p = s.plan; if (p.deck > 0 && p.id != "jetty") continue;   // reeds make room for a landing stage
                any = true; float reach = (p.id == "ring" ? Plans.PalisadeRadius : p.half.magnitude) + 3;
                Pixels(p.pos, reach, (i, x, z) =>
                {
                    float d = Beside(p, x, z);
                    lifts[i] *= Mathf.SmoothStep(0, 1, (d - 0.8f) / 1.6f);
                    if (d < 0.05f) floors[i].a = 0;
                });
                int i0 = Mathf.FloorToInt((p.pos.x - reach - seen[0, 0].x) / 1.1f), i1 = i0 + Mathf.CeilToInt(2 * reach / 1.1f) + 1, k0 = Mathf.FloorToInt((p.pos.z - reach - seen[0, 0].z) / 1.1f), k1 = k0 + i1 - i0;
                for (int i = Mathf.Max(0, i0); i <= Mathf.Min(seen.GetLength(0) - 1, i1); i++)
                    for (int k = Mathf.Max(0, k0); k <= Mathf.Min(seen.GetLength(1) - 1, k1); k++) { var q = seen[i, k]; float d = Beside(p, q.x, q.z); if (d < 2.4f) seen[i, k].y = Height(q.x, q.z) + (d <= 0.8f ? 0 : (q.y - Height(q.x, q.z)) * Mathf.SmoothStep(0, 1, (d - 0.8f) / 1.6f)); }
                foreach (var t in trees) if (Beside(p, t.transform.position.x, t.transform.position.z) < 1.3f) t.Clear();
                foreach (var g in gathers) if (g.item != Item.Clay && Beside(p, g.transform.position.x, g.transform.position.z) < 0.8f) g.gameObject.SetActive(false);
                foreach (var o in loose) if (o != null && Beside(p, o.position.x, o.position.z) < 0.5f) o.gameObject.SetActive(false);
            }
            if (!any) return;
            map.SetPixelData(lifts, 0); map.Apply(false); worn.SetPixels32(floors); worn.Apply(false);
        }
        /// <summary>What lies about in the grass and makes room for a building.</summary>
        readonly List<Transform> loose = new List<Transform>();

        const int MapSize = 768; const float MapArea = 256; static readonly Vector2 MapCorner = new Vector2(Land.Middle.x - MapArea / 2, Land.Middle.z - MapArea / 2);
        float[] lifts; Color32[] floors;
        /// <summary>Visits the pixels of the ground maps around a place: index and position in the world.</summary>
        static void Pixels(Vector3 at, float reach, System.Action<int, float, float> visit)
        {
            const float texel = MapArea / MapSize;
            int Px(float v) => Mathf.Clamp(Mathf.FloorToInt(v / texel), 0, MapSize - 1);
            for (int k = Px(at.z - reach - MapCorner.y); k <= Px(at.z + reach - MapCorner.y); k++)
                for (int i = Px(at.x - reach - MapCorner.x); i <= Px(at.x + reach - MapCorner.x); i++) visit(k * MapSize + i, MapCorner.x + (i + 0.5f) * texel, MapCorner.y + (k + 0.5f) * texel);
        }

        /// <summary>The trees: thick forest in the west and north, a grove here and there on the meadow, birches for the first camp.</summary>
        void Woods()
        {
            string[] kinds = { "tree1", "tree1", "tree2", "pine" };
            for (int i = 0; i < 6; i++) { float a = (212 + i * 5) * Mathf.Deg2Rad, r = R(33, 37); trees.Add(Tree.Create(transform, Art.Variant("tree2", i), new Vector3(r * Mathf.Cos(a), 0, 6 + r * Mathf.Sin(a)), R(0, 360), R(0.9f, 1.2f))); }
            for (int i = 0; i < 5200 && trees.Count < 620; i++)
            {
                float a = R(0, Mathf.PI * 2), r = 142 * Mathf.Sqrt(R(0, 1)), x = Land.Middle.x + r * Mathf.Cos(a), z = Land.Middle.z + r * Mathf.Sin(a), luck = R(0, 1), turn = R(0, 360), size = R(0.9f, 1.45f); int kind = rnd.Next(4);
                float grove = new Vector2(x, z).magnitude > 24 ? 0.5f * Mathf.InverseLerp(0.63f, 0.74f, Mathf.PerlinNoise(x * 0.06f + 31, z * 0.06f + 17)) : 0;
                if (luck > Mathf.Max(0.75f * Land.Forest(x, z), grove) || Land.FromWater(x, z) < 2.2f || z < -24 || Free(new Vector3(x, 0, z)) < 1 || Mathf.Abs(x - 38) < 7 && z > -16 && z < 19) continue;
                var p = new Vector3(x, Height(x, z), z);
                if (trees.Exists(t => (t.transform.position - p).sqrMagnitude < 7)) continue;
                trees.Add(Tree.Create(transform, Art.Variant(kinds[kind], i), p, turn, size));
            }
        }

        /// <summary>Draws the height texture of the ground, flat around every trunk and bush, and lifts the known corners of the visible mesh the way the shader does.</summary>
        void HeightMap()
        {
            const int n = MapSize; const float size = MapArea, texel = size / n; var corner = MapCorner;
            var h = lifts = new float[n * n];
            for (int k = 0; k < n; k++) for (int i = 0; i < n; i++) h[k * n + i] = Relief(corner.x + (i + 0.5f) * texel, corner.y + (k + 0.5f) * texel);
            void Flat(Vector3 at) => Pixels(at, 5.3f, (i, x, z) => h[i] *= Mathf.SmoothStep(0, 1, (new Vector2(x - at.x, z - at.z).magnitude - 1.7f) / 3.6f));
            foreach (var t in trees) Flat(t.transform.position);
            foreach (var g in gathers) if (g.item != Item.Reed) Flat(g.transform.position);
            map = new Texture2D(n, n, TextureFormat.RFloat, false, true) { name = "Höhenkarte", wrapMode = TextureWrapMode.Clamp };
            map.SetPixelData(h, 0); map.Apply(false);
            foreach (var m in grounds) { m.SetFloat("_Displace", 1); m.SetTexture("_HeightMap", map); m.SetVector("_HeightArea", new Vector4(corner.x, corner.y, 1 / size)); }
            Worn(); Shade();
            for (int i = 0; i < seen.GetLength(0); i++) for (int k = 0; k < seen.GetLength(1); k++) seen[i, k].y += map.GetPixelBilinear((seen[i, k].x - corner.x) / size, (seen[i, k].z - corner.y) / size).r;
        }

        /// <summary>Stones that rise out of river and brook: x, radius, z.</summary>
        public readonly List<Vector3> stones = new List<Vector3>();

        /// <summary>Stands the rocks in the lake on its bed and lets the water flow around them and the reeds.</summary>
        void Current(List<Transform> rocks)
        {
            var things = new List<Flow.Thing>();
            foreach (var g in gathers) if (g.item == Item.Reed) things.Add(new Flow.Thing { at = new Vector2(g.transform.position.x, g.transform.position.z), radius = 0.6f, hold = 0.5f });
            foreach (var r in rocks)
            {
                var p = r.position; p.y = Mathf.Min(0, Seen(p.x, p.z)); r.position = p;
                if (p.y >= Lake.Level) { Stand(r); continue; }
                float radius = 0.55f * r.localScale.x; things.Add(new Flow.Thing { at = new Vector2(p.x, p.z), radius = radius, hold = 1 });
                if (Land.Shore(p.x) < p.z && p.y + radius > Lake.Level) stones.Add(new Vector3(p.x, radius, p.z));
            }
            for (int i = -1; i <= 1; i++) { var foot = FallFoot(i * 1.2f); things.Add(new Flow.Thing { at = new Vector2(foot.x, foot.z), radius = 1.3f, foam = 0.95f }); }
            lake.SetFlow(Flow.Map((x, z) => z < ShoreZ - GroundCell ? -1.6f : Seen(x, z), things, cliffs.ConvertAll(Flow.Rim)), Flow.Stream(things));
        }

        /// <summary>Foam around a finished building that stands in the water.</summary>
        public void Foam(Vector3 at, float radius) => lake.Foam(new Flow.Thing { at = new Vector2(at.x, at.z), radius = radius, foam = 0.95f });

        /// <summary>Where many feet leave bare earth: red around the fire and on the ways to the houses, green around the workplaces from the second epoch on, blue floors. Alpha is 0 where no grass grows.</summary>
        void Worn()
        {
            floors = new Color32[MapSize * MapSize]; System.Array.Fill(floors, new Color32(0, 0, 0, 255));
            Pixels(Vector3.zero, 6, (i, x, z) => floors[i].r = Max(floors[i].r, 1 - Mathf.InverseLerp(2, 5.5f, new Vector2(x, z).magnitude)));
            Pixels(Land.ClayPit, 5, (i, x, z) => floors[i].g = Max(floors[i].g, 1 - Mathf.InverseLerp(1.5f, 4.5f, new Vector2(x - Land.ClayPit.x, z - Land.ClayPit.z).magnitude)));
            foreach (var s in StationPos) Pixels(s, 5, (i, x, z) => floors[i].g = Max(floors[i].g, 1 - Mathf.InverseLerp(1.2f, 4, new Vector2(x - s.x, z - s.z).magnitude)));
            worn = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, false, true) { name = "Trampelstellen", wrapMode = TextureWrapMode.Clamp };
            worn.SetPixels32(floors); worn.Apply(false);
            foreach (var m in grounds) m.SetTexture("_WornMap", worn);
            Shader.SetGlobalTexture("_Cleared", worn); Shader.SetGlobalVector("_ClearedArea", new Vector4(MapCorner.x, MapCorner.y, 1 / MapArea));
        }
        /// <summary>How deep every place lies under the crowns, for the forest floor: darker grass, needles and old leaves.</summary>
        // shortcut: a felled tree leaves its floor behind, redraw it when whole clearings are cut
        void Shade()
        {
            var open = new float[MapSize * MapSize];
            // leaves lie all through the forest, not only around each trunk
            for (int z = 0; z < MapSize; z += 4) for (int x = 0; x < MapSize; x += 4)
            {
                float with = 1 - 0.36f * Land.Forest(MapCorner.x + (x + 2) * MapArea / MapSize, MapCorner.y + (z + 2) * MapArea / MapSize);
                for (int i = 0; i < 16; i++) open[(z + i / 4) * MapSize + x + i % 4] = with;
            }
            foreach (var t in trees) { var at = t.transform.position; Pixels(at, 6, (i, x, z) => open[i] *= 1 - 0.75f * Mathf.SmoothStep(1, 0, (new Vector2(x - at.x, z - at.z).magnitude - 1) / 5)); }
            shades = new byte[2 * open.Length]; for (int i = 0; i < open.Length; i++) shades[2 * i] = (byte)((1 - open[i]) * 255);
            shade = new Texture2D(MapSize, MapSize, TextureFormat.RG16, false, true) { name = "Schatten unter Kronen", wrapMode = TextureWrapMode.Clamp };
            shade.SetPixelData(shades, 0); shade.Apply(false);
            Shader.SetGlobalTexture("_Shade", shade); Shader.SetGlobalColor("_Litter", Color.Lerp(Art.Col("oakDark"), Art.Col("moss"), 0.35f).linear);
        }

        byte[] shades; Texture2D shade; readonly List<Transform> feet = new List<Transform>(); bool stood; int razed = -1;
        /// <summary>Darkens the ground within 60 cm of an upright part or a stone, in green beside the shade of the crowns.</summary>
        public void Stand(Transform part) { feet.Add(part); Foot(part); }
        void Foot(Transform part)
        {
            if (part.GetComponent<Renderer>().bounds.min.y > 0.25f || Mathf.Abs(part.up.y) < 0.95f) return;
            const float wide = 0.6f; var box = part.GetComponent<MeshFilter>().sharedMesh.bounds; var half = Vector3.Scale(box.extents, part.lossyScale); half.y = 0;
            var mid = part.TransformPoint(box.center); var turn = Quaternion.Inverse(part.rotation); stood = true;
            Pixels(mid, half.magnitude + wide, (i, x, z) =>
            {
                var l = turn * new Vector3(x - mid.x, 0, z - mid.z); float away = new Vector2(Mathf.Max(Mathf.Abs(l.x) - half.x, 0), Mathf.Max(Mathf.Abs(l.z) - half.z, 0)).magnitude;
                shades[2 * i + 1] = Max(shades[2 * i + 1], Mathf.SmoothStep(1, 0, away / wide));
            });
        }
        /// <summary>A building is torn down: its parts are gone in the next frame, then the ground is drawn anew.</summary>
        public void Razed() => razed = Time.frameCount;
        void Feet()
        {
            if (razed >= 0 && Time.frameCount > razed)
            {
                razed = -1; stood = true; feet.RemoveAll(f => f == null);
                for (int i = 1; i < shades.Length; i += 2) shades[i] = 0;
                foreach (var f in feet) Foot(f);
            }
            if (stood) { stood = false; shade.SetPixelData(shades, 0); shade.Apply(false); }
        }

        static byte Max(byte old, float with) => (byte)Mathf.Max(old, Mathf.Clamp01(with) * 255);

        /// <summary>A trodden way along the corners of a path, strongest at its end.</summary>
        public void Trail(Vector3 from, List<Vector3> path)
        {
            foreach (var to in path)
            {
                Vector3 a = from, d = to - from; a.y = d.y = 0; float length = Mathf.Max(d.sqrMagnitude, 0.01f);
                Pixels(a + d / 2, d.magnitude / 2 + 2, (i, x, z) =>
                {
                    var q = new Vector3(x, 0, z) - a; float t = Mathf.Clamp01(Vector3.Dot(q, d) / length);
                    if (floors[i].a > 0) floors[i].r = Max(floors[i].r, 0.72f * (1 - Mathf.InverseLerp(0.35f, 1.6f, (q - d * t).magnitude)));
                });
                from = to;
            }
            worn.SetPixels32(floors); worn.Apply(false);
        }

        /// <summary>The outlines of finished homes for the shader, so that the light of their hearths stays inside.</summary>
        readonly List<Plan> homes = new List<Plan>(); readonly Vector4[] outlines = new Vector4[16], turns = new Vector4[16]; float homesAsked = -9;
        void Hearths()
        {
            if (homes.Count > outlines.Length) { if (Time.unscaledTime < homesAsked + 0.5f) return; var eye = Game.I.player.cam.transform.position; homes.Sort((a, b) => (a.pos - eye).sqrMagnitude.CompareTo((b.pos - eye).sqrMagnitude)); }
            else if (homesAsked == homes.Count) return;
            homesAsked = homes.Count > outlines.Length ? Time.unscaledTime : homes.Count;
            int n = Mathf.Min(homes.Count, outlines.Length);
            for (int i = 0; i < n; i++) { var p = homes[i]; outlines[i] = new Vector4(p.pos.x, p.pos.z, p.epoch == 0 ? 0 : p.half.y - 0.6f); turns[i] = new Vector4(Mathf.Cos(p.yaw * Mathf.Deg2Rad), Mathf.Sin(p.yaw * Mathf.Deg2Rad)); }
            Shader.SetGlobalVectorArray("_Homes", outlines); Shader.SetGlobalVectorArray("_HomeTurns", turns); Shader.SetGlobalFloat("_HomeCount", n);
        }

        /// <summary>Beaten earth inside a finished home, in the blue of the worn map: up to the walls. Feet have worn the grass in front of the door and in a ring around a hut.</summary>
        public void Floor(Plan plan)
        {
            homes.Add(plan); homesAsked = -9; bool hut = plan.epoch == 0;
            float side = plan.half.x - 0.6f, end = plan.half.y - 0.6f;   // half has 0.6 m to walk around it
            var turn = Quaternion.Euler(0, -plan.yaw, 0);
            Pixels(plan.pos, plan.half.magnitude + 2, (i, x, z) =>
            {
                var l = turn * (new Vector3(x, 0, z) - plan.pos);
                float inside = hut ? 2.45f - l.magnitude : Mathf.Min(side - Mathf.Abs(l.x), end - Mathf.Abs(l.z));
                var door = hut ? new Vector2(0, 2.3f) : new Vector2(0.75f, -end);
                // red: trodden, with the same ragged edge as the paths. In front of a door, and all around a hut
                float trodden = 0.95f * (1 - Mathf.InverseLerp(0.5f, 2.3f, (new Vector2(l.x, l.z) - door).magnitude));
                if (hut) trodden = Mathf.Max(trodden, 0.85f * (1 - Mathf.InverseLerp(2.4f, 3.5f, l.magnitude)));
                floors[i].r = Max(floors[i].r, trodden); floors[i].b = Max(floors[i].b, 0.5f + inside);
            });
            worn.SetPixels32(floors); worn.Apply(false);
        }

        /// <summary>0 on grass to 1 on trodden earth.</summary>
        public float Bare(Vector3 p)
        {
            var area = grounds[0].GetVector("_HeightArea"); var c = worn.GetPixelBilinear((p.x - area.x) * area.z, (p.z - area.y) * area.z);
            return Mathf.Max(c.r, c.b, Game.I.V.Epoch > 0 ? c.g : 0);
        }

        readonly GameObject[] grass = new GameObject[3];
        /// <summary>Tufts in the three layers of grass. Low quality shows the first, high quality all.</summary>
        static readonly int[] GrassCount = { 14000, 26000, 52000 };
        public void ShowGrass(int quality) { for (int i = 0; i < grass.Length; i++) grass[i].SetActive(i <= quality); }

        /// <summary>Plants the meadow: every tuft is two crossed cut-out cards, merged into one mesh per 24 m square and layer.</summary>
        void Grass(List<Vector4> tufts)
        {
            var own = new System.Random(23); float N() => (float)own.NextDouble();
            // flowers of the meadow make room for buildings, those in window boxes stay
            var plants = System.Array.ConvertAll(Plants, n => { var m = Art.Mat(n); if (!n.EndsWith("_bloom")) return m; m = new Material(m); m.SetFloat("_Displace", 0.2f); m.SetFloat("_Sway", 0.06f); return m; });
            for (int layer = 0; layer < grass.Length; layer++)
            {
                grass[layer] = new GameObject("Gras " + layer); grass[layer].transform.SetParent(transform, false);
                for (int i = 0; i < GrassCount[layer]; i++)
                {
                    float a = N() * Mathf.PI * 2, r = 118 * Mathf.Sqrt(N()), x = Land.Middle.x + r * Mathf.Cos(a), z = Land.Middle.z + r * Mathf.Sin(a), yaw = N() * 360, size = 0.6f + 0.6f * N();
                    // in Flecken, nicht gleichmäßig gestreut
                    if (N() < 1.7f * Mathf.PerlinNoise(x * 0.16f + 20, z * 0.16f + 70) - 0.25f) tufts.Add(new Vector4(x, z, yaw, size));
                    else if (i % 3 == 0) tufts.Add(new Vector4(x, z, yaw, size * 0.5f));   // short grass between the patches
                }
                var chunks = new Dictionary<Vector2Int, GrassChunk>();
                foreach (var t in tufts)
                {
                    if (Free(new Vector3(t.x, 0, t.y)) < 0.2f || N() < 0.75f * Land.Forest(t.x, t.y)) continue;   // little light under the trees
                    var key = new Vector2Int(Mathf.FloorToInt(t.x / 24), Mathf.FloorToInt(t.y / 24));
                    if (!chunks.TryGetValue(key, out var c)) chunks[key] = c = new GrassChunk();
                    for (int card = 0; card < 2; card++) Card(c, own.Next(3) == 0 ? 1 : 0, t.x, t.y, t.z + card * 80, 0.32f * t.w, 0.36f * t.w);
                }
                if (layer > 0) Wild(chunks, layer);
                foreach (var c in chunks.Values)
                {
                    var kinds = new List<int>(); for (int i = 0; i < Plants.Length; i++) if (c.tris[i].Count > 0) kinds.Add(i);
                    var mesh = new Mesh { name = "Gras", indexFormat = IndexFormat.UInt32, subMeshCount = kinds.Count };
                    mesh.SetVertices(c.verts); mesh.SetNormals(c.normals); mesh.SetUVs(0, c.uvs);
                    for (int i = 0; i < kinds.Count; i++) mesh.SetTriangles(c.tris[kinds[i]], i);
                    var tuft = Surface(mesh, kinds.ConvertAll(k => plants[k]).ToArray()).gameObject; tuft.layer = Lake.Tufts;
                    tuft.transform.SetParent(grass[layer].transform, false);
                }
                tufts.Clear();
            }
        }
        static readonly string[] Plants = { "leafLight_tuft", "leaf_clump", "leaf_fern", "white_bloom", "wheat_bloom", "duskTop_bloom" };

        /// <summary>Ferns at the feet of the trees and patches of flowers at the edge of the forest and by the lake, one colour each. A third at medium quality, none at low.</summary>
        void Wild(Dictionary<Vector2Int, GrassChunk> chunks, int layer)
        {
            var own = new System.Random(40 + layer); float N(float a, float b) => a + (float)own.NextDouble() * (b - a);
            void Grow(int kind, float x, float z, float half, float tall)
            {
                if (Free(new Vector3(x, 0, z)) < 0.4f) return;
                var key = new Vector2Int(Mathf.FloorToInt(x / 24), Mathf.FloorToInt(z / 24));
                if (!chunks.TryGetValue(key, out var c)) chunks[key] = c = new GrassChunk();
                float yaw = N(0, 360); for (int card = 0; card < 2; card++) Card(c, kind, x, z, yaw + card * 80, half, tall);
            }
            for (int i = 0; i < 700 * layer; i++)
            {
                var foot = trees[own.Next(trees.Count)].transform.position; float a = N(0, 6.28f), r = N(0.8f, 2.6f), size = N(0.7f, 1.25f);
                Grow(2, foot.x + r * Mathf.Cos(a), foot.z + r * Mathf.Sin(a), 0.42f * size, 0.52f * size);
            }
            for (int i = 0; i < 70 * layer; i++)
            {
                float a = N(0, 6.28f), far = N(20, 84); int water = i % 6, kind = 3 + own.Next(3);   // by the lake, by river and brook, on the meadow
                float x = water == 0 ? N(-34, 34) : far * Mathf.Cos(a) + Land.Middle.x, z = water == 0 ? N(-28, -23) : Land.Middle.z + far * Mathf.Sin(a);
                if (water == 1) x = Land.RiverX(z) + (own.Next(2) * 2 - 1) * N(7, 9); else if (water == 2 && z < 66) x = Land.BrookX(z) + (own.Next(2) * 2 - 1) * N(3, 5);
                for (int k = own.Next(9, 20); k > 0; k--) { float b = N(0, 6.28f), r = N(0, 2.1f), size = N(0.75f, 1.2f); Grow(kind, x + r * Mathf.Cos(b), z + r * Mathf.Sin(b), 0.17f * size, 0.36f * size); }
            }
        }

        /// <summary>One cut-out card growing out of the visible ground. Every plant leans its own way and bends towards its tip, both cards of one alike.</summary>
        void Card(GrassChunk c, int kind, float x, float z, float yaw, float half, float tall)
        {
            float Own(float a, float b) { float h = Mathf.Sin(x * a + z * b) * 437.5f; return h - Mathf.Floor(h); }
            tall *= 0.75f + 0.6f * Own(12.9f, 78.2f); float way = 6.28f * Own(39.3f, 11.1f), lean = 0.3f * tall * Own(73.1f, 52.2f);
            var tip = new Vector3(lean * Mathf.Cos(way), tall, lean * Mathf.Sin(way));
            var side = Quaternion.Euler(0, yaw, 0) * Vector3.right * half; int n = c.verts.Count; bool turned = Own(26.6f, 91.7f) < 0.5f;
            for (int k = 0; k < 6; k++)
            {
                int right = k % 2; float up = k / 2 * 0.5f, u = x + (right * 2 - 1) * side.x, v = z + (right * 2 - 1) * side.z;
                c.verts.Add(new Vector3(u + tip.x * up * up, Seen(u, v) - 0.02f + tip.y * up, v + tip.z * up * up)); c.normals.Add(Vector3.up);
                c.uvs.Add(new Vector2(turned ? 1 - right : right, up));
            }
            for (int k = n; k < n + 4; k += 2) c.tris[kind].AddRange(new[] { k, k + 3, k + 1, k, k + 2, k + 3 });
        }

        class GrassChunk { public readonly List<Vector3> verts = new List<Vector3>(), normals = new List<Vector3>(); public readonly List<Vector2> uvs = new List<Vector2>(); public readonly List<int>[] tris = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() }; }

        /// <summary>Height of the ground the player sees, in the triangle under the point. Right up to the end of the fine grid, which is beyond the border.</summary>
        public float Seen(float x, float z)
        {
            int ci = Mathf.FloorToInt((x - seen[0, 0].x) / 1.1f), ck = Mathf.FloorToInt((z - seen[0, 0].z) / 1.1f);
            for (int n = 0; n < 9; n++)   // zuerst die eigene Zelle, dann die Nachbarn, weil die Ecken verschoben sind
            {
                int i = ci + (n + 1) % 3 - 1, k = ck + (n / 3 + 1) % 3 - 1;
                if (i < 0 || k < 0 || i + 1 >= seen.GetLength(0) || k + 1 >= seen.GetLength(1)) continue;
                if (Under(seen[i, k], seen[i, k + 1], seen[i + 1, k + 1], x, z, out float y) || Under(seen[i, k], seen[i + 1, k + 1], seen[i + 1, k], x, z, out y)) return y;
            }
            return Height(x, z);
        }

        static bool Under(Vector3 a, Vector3 b, Vector3 c, float x, float z, out float y)
        {
            float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / det, v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / det;
            y = u * a.y + v * b.y + (1 - u - v) * c.y;
            return u > -1e-4f && v > -1e-4f && u + v < 1.0001f;
        }

        /// <summary>Sets something without a collider on the visible ground.</summary>
        public void OnGround(Transform t) { var p = t.position; p.y = Floor(p); t.position = p; }
        /// <summary>Height where feet stand: the visible ground or the planks of a bridge.</summary>
        public float Floor(Vector3 p) { float deck = Game.I != null ? Game.I.V.Deck(p.x, p.z) : 0; return deck > 0 ? Mathf.Max(deck, Seen(p.x, p.z)) : Seen(p.x, p.z); }

        public void SetEpoch(int epoch)
        {
            var earth = Art.Col("oak"); earth.a = epoch > 0 ? 1 : 0;
            foreach (var m in grounds) m.SetColor("_WornColor", earth);
                        for (int e = 1; e < byEpoch.Length; e++) foreach (var go in byEpoch[e]) if (go.activeSelf != (epoch >= e)) go.SetActive(epoch >= e);
        }

        /// <summary>Colours of the sky, places of sun and moon, and the light in the air.</summary>
        void Sky(float day, float h, float light, float glow, Color horizon, float seam)
        {
            // SetGlobalColor hands colours on as they are, the shaders calculate in linear light
            void Set(string name, Color color, float strength, float alpha = 1) { var v = (Vector4)color.linear * strength; v.w = alpha; Shader.SetGlobalVector(name, v); }
            var top = Color.Lerp(Art.Col("night") * 0.7f, Color.Lerp(Art.Col("day"), Art.Col("water"), 0.42f), light);
            Set("_SkyTop", Color.Lerp(Color.Lerp(top, Art.Col("duskTop"), glow * 0.7f), horizon, 0.7f * Rain.Now), 1 - 0.2f * Rain.Now);
            Set("_SkyGlow", Color.Lerp(Art.Col("ember"), Art.Col("flame"), glow), 0.08f * light + 0.6f * glow);
            // in the sky the sun sinks to the horizon, its light stops a little higher so that shadows do not get endless
            float yaw = -35 + (day - 0.5f) * 140, high = h > 0 ? Mathf.Lerp(-4, Mathf.Lerp(12, 50, h), Mathf.Sqrt(Mathf.Clamp01(h / 0.12f))) : -4;
            Vector4 At(float pitch, float seen) { var v = Quaternion.Euler(pitch, yaw, 0) * Vector3.back; return new Vector4(v.x, v.y, v.z, seen); }
            Shader.SetGlobalVector("_SunAt", At(high, h > 0 ? 1 - Rain.Now : 0));
            Shader.SetGlobalVector("_MoonAt", At(35, Mathf.SmoothStep(0, 1, -h / 0.3f)));
            Set("_SunDisc", Color.Lerp(Art.Col("sun"), Art.Col("ember"), Mathf.Sqrt(glow)), 5);
            Set("_MoonDisc", Color.Lerp(Art.Col("white"), Art.Col("day"), 0.4f), 2);
            Set("_CloudLit", Color.Lerp(Color.Lerp(Art.Col("white"), Art.Col("dusk"), glow), horizon, 0.7f * Rain.Now), 1.05f, 0.85f * Mathf.Max(light, 0.8f * glow));
            Set("_CloudShade", Color.Lerp(Color.Lerp(Art.Col("day"), Art.Col("white"), 0.45f), Art.Col("duskTop"), glow * 0.75f), 0.95f - 0.45f * Rain.Now);
            Shader.SetGlobalFloat("_Stars", Mathf.Clamp01(Night * 2 - 1));

            float low = h > 0 ? 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.1f, 0.65f, h)) : 0;
            grading.contrast.value = Mathf.Lerp(8, 18, low);   // against the veil of the haze
            bloom.intensity.value = Mathf.Lerp(1.2f, 5, Night);
            distance.gaussianStart.value = Mathf.Lerp(80, 1000, Night); distance.gaussianEnd.value = distance.gaussianStart.value + 170;   // the stars stay sharp
            float forenoon = (1 - low) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.7f, 0.97f, h)));   // and afternoon: thin beams beside posts and trees
            float thick = h > 0 ? 0.028f * low + 0.014f * forenoon : 0.007f; thick *= 1 - 0.8f * Rain.Now;   // haze per metre: none at noon
            Set("_HazeSun", Color.Lerp(sun.color, Color.Lerp(Art.Col("dusk"), Art.Col("ember"), 0.5f), 0.75f * low), 1.3f * sun.intensity, thick);
            float mist = (day < 0.5f ? 0.07f : 0.035f) * Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(Mathf.Abs(day - 0.5f) - 0.235f) / 0.07f);   // around sunrise, and half as thick around sunset
            Set("_HazeMist", Color.Lerp(horizon, Art.Col("white"), 0.25f), Mathf.Lerp(0.4f, 0.9f, light), mist);
            Haze.Clear = thick + mist + Night <= 0;
            Shader.SetGlobalVector("_HazePlace", new Vector4(Lake.Level, ShoreZ, h > 0 ? 1 - low : 0));
        }

        /// <summary>Darker where things meet: 0 off, 1 half resolution, 2 full.</summary>
        public void Occlusion(int quality)
        {
            ao.intensity = quality > 0 ? 2.8f : 0;   // not "active = false": then URP falls back to its own values, which are on
            ao.downsample = quality < 2;
            ao.sampleCount = ScreenSpaceAmbientOcclusionSampleCount.Medium;
        }

        /// <summary>Glow on or off, for pictures to compare.</summary>
        public void ShowGlow(bool on) => bloom.active = on;
        /// <summary>Colours, grain and focus of a film. Set by Options.Apply.</summary>
        public void Film(bool on) => mood.active = grain.active = distance.active = on;
        /// <summary>The glow around lights. Low quality has no post processing, so none either.</summary>
        public void Glow(int quality)
        {
            bloom.highQualityFiltering.value = quality > 1;
            bloom.downscale.value = quality > 1 ? BloomDownscaleMode.Half : BloomDownscaleMode.Quarter;
            bloom.maxIterations.value = quality > 1 ? 6 : 4;
        }

        /// <summary>Sets sun, sky and fire for a time of day from 0 to 1, where 0.5 is noon.</summary>
        public void Light(float day)
        {
            float h = Mathf.Sin((day - 0.25f) * Mathf.PI * 2);   // Sonnenhöhe von -1 bis 1
            float light = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.2f, 0.35f, h));
            Night = 1 - light;
            sun.transform.rotation = Quaternion.Euler(h > 0 ? Mathf.Lerp(12, 50, h) : 35, -35 + (day - 0.5f) * 140, 0);
            sun.color = Color.Lerp(Art.Col("dusk"), Art.Col("sun"), Mathf.Clamp01(h * 2.2f));
            if (h <= 0) sun.color = Color.Lerp(Art.Col("day"), Art.Col("duskTop"), 0.65f);   // moonlight
            float seam = Mathf.SmoothStep(0, 1, Mathf.Abs(h) / 0.05f);   // sun and moon change places in the dark between them
            sun.intensity = Mathf.Lerp(1, 1.25f, light) * seam;
            float glow = Mathf.Clamp01(1 - Mathf.Abs(h) * 3.5f);
            LowSun = h > 0 ? glow : 0;
            var horizon = RenderSettings.fogColor = Color.Lerp(Color.Lerp(Art.Col("night"), Art.Col("day"), light), Color.Lerp(Art.Col("dusk"), Art.Col("flame"), 0.3f), glow * 0.85f);
            // under rain clouds: a dim sun, grey air, and the hills fade away
            float dull = Rain.Now; var grey = Color.Lerp(Art.Col("night"), Color.Lerp(Art.Col("stoneDark"), Art.Col("day"), 0.5f), light);
            sun.intensity *= 1 - 0.72f * dull; sun.shadowStrength = 1 - 0.65f * dull; horizon = RenderSettings.fogColor = Color.Lerp(horizon, grey, 0.85f * dull);
            RenderSettings.fogStartDistance = Mathf.Lerp(60, 25, dull); RenderSettings.fogEndDistance = Mathf.Lerp(420, 190, dull);   // the hills are 200 to 260 m away and stay visible by day
            Sky(day, h, light, glow * (1 - dull), horizon, seam);
            float warm = 0.85f * glow * (1 - dull);   // the evening sky lights the shade too: half from above, half from its burning rim
            RenderSettings.ambientSkyColor = Color.Lerp(Color.Lerp(Art.Col("night") * 1.7f, Art.Col("day") * 0.75f, light), Color.Lerp(Art.Col("duskTop"), horizon, 0.5f) * 0.65f, warm);
            RenderSettings.ambientEquatorColor = Color.Lerp(Color.Lerp(Art.Col("night"), Art.Col("linen") * 0.55f, light), horizon * 0.5f, warm);
            RenderSettings.ambientGroundColor = Color.Lerp(Art.Col("night") * 0.6f, Art.Col("oak") * 0.5f, light);
            Shader.SetGlobalFloat("_SunSize", Mathf.Lerp(0.018f, 0.03f, Night));
            fireLight.shadows = Night > 0.1f && Options.I.quality > 0 ? LightShadows.Soft : LightShadows.None;
            float flicker = Mathf.PerlinNoise(Time.time * 6, 0.3f);
            fireLight.intensity = Mathf.Lerp(3, 15, Night) * (0.8f + 0.4f * flicker);
            var halo = (Vector4)(Firelight.linear * (0.0027f * fireLight.intensity * Night)); halo.w = 1.1f;
            Shader.SetGlobalVector("_HazeFire", halo);
            var bounce = (Vector4)(Firelight.linear * (0.022f * fireLight.intensity * Night)); bounce.w = 1 / 40f;
            Shader.SetGlobalVector("_FireBounce", bounce);
            Hearths(); Feet();
            Art.Mat("glass").color = Color.Lerp(Art.Col("glass"), Art.Col("ember") * new Color(1.9f, 1.1f, 1.1f), Night);   // light behind the windows: with equal shares it would clip to lemon yellow
            Art.Mat("lantern").SetFloat("_Glow", Mathf.Lerp(0.45f, 2.4f, Night));   // nobody lights a lantern by day
            for (int i = 0; i < flames.Length; i++)
            {
                float own = Mathf.PerlinNoise(Time.time * 4.5f, i * 7.7f), side = Mathf.PerlinNoise(Time.time * 2.2f, i * 3.1f + 50) - 0.5f, size = i == 0 ? 1.25f : 0.8f;
                flames[i].localScale = new Vector3(size * (1.15f - 0.35f * own), size * (0.55f + 0.95f * own), size * (1.15f - 0.35f * own));
                flames[i].localRotation = Quaternion.Euler(side * 34, i * 77 + Time.time * 25, (own - 0.5f) * 20);
            }
        }
    }
}
