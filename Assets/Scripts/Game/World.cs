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
        public const float ShoreZ = -33f, Border = 78f;
        public static readonly Vector3[] StationPos = { new Vector3(-9, 0, -16), new Vector3(15, 0, -6.5f), new Vector3(2, 0, -18), new Vector3(21.5f, 0, 1.1f) };
        static readonly Vector3 ClayPos = new Vector3(15, 0, -13);
        static readonly string[] StationModels = { "s_split", "s_mix", "s_rack", "s_kiln" };

        public readonly List<Tree> trees = new List<Tree>();
        public readonly List<Gather> gathers = new List<Gather>();
        readonly List<GameObject>[] byEpoch = System.Array.ConvertAll(Plans.EpochNames, _ => new List<GameObject>()); readonly List<Roamer> herd = new List<Roamer>(); readonly List<Light> torches = new List<Light>(); bool folded;
        ScreenSpaceAmbientOcclusionVolumeOverride ao;
        Bloom bloom; ColorAdjustments grading; DepthOfField distance; FilmGrain grain; ShadowsMidtonesHighlights mood;
        Light sun, fireLight; readonly Transform[] flames = new Transform[5]; Material[] grounds; Lake lake; Vector3[,] seen; Texture2D map, worn;
        System.Random rnd;

        /// <summary>0 at noon, 1 at midnight.</summary>
        public float Night { get; private set; }
        /// <summary>1 while the sun is at the horizon.</summary>
        public float LowSun { get; private set; }

        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        public static float Height(float x, float z)
        {
            float d = Mathf.Sqrt(x * x + (z - 6) * (z - 6));
            float k = Mathf.Clamp01((d - 48) / 40) * Mathf.Clamp01((z + 26) / 25);
            return k * k * (1 + 5 * Mathf.PerlinNoise(x * 0.045f + 50, z * 0.045f + 50));
        }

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
            foreach (var p in Plans.FirePlace) if (p.id == "seat") Art.Make("seat", transform, p.pos, p.yaw);
            string[] kinds = { "tree1", "tree1", "tree2", "pine" };
            for (int i = 0; i < 190; i++)
            {
                float a = R(0, Mathf.PI * 2), r = R(36, 76), x = r * Mathf.Cos(a), z = 6 + r * Mathf.Sin(a);
                if (z < -22 || (x > 22 && z < 18 && r < 46) || Mathf.Abs(z - 6) < 3 && r < 42) continue;
                trees.Add(Tree.Create(transform, Art.Variant(kinds[rnd.Next(4)], i), new Vector3(x, Height(x, z), z), R(0, 360), R(0.9f, 1.45f)));
            }
            for (int i = 0; i < 6; i++) { float a = (212 + i * 5) * Mathf.Deg2Rad, r = R(33, 37); trees.Add(Tree.Create(transform, Art.Variant("tree2", i), new Vector3(r * Mathf.Cos(a), 0, 6 + r * Mathf.Sin(a)), R(0, 360), R(0.9f, 1.2f))); }   // Birken für das erste Lager
            for (int i = 0; i < 16; i++) AddGather(Art.Variant("hazel", i), Item.Rods, "Cut rods", new Vector3(R(34, 42), 0, R(-13, 16)), R(0.9f, 1.3f), 0.8f);
            for (int i = 0; i < 44; i++) AddGather("reeds", Item.Reed, "Cut reed", new Vector3(-28 + i * 1.3f, -0.3f, R(-34.5f, -31.5f)), R(0.8f, 1.15f), 0.9f);
            var tufts = new List<Vector4>();
            for (int i = 0; i < 700; i++) { float a = R(0, 6.28f), r = R(3, 62), x = r * Mathf.Cos(a), z = 6 + r * Mathf.Sin(a); if (z > -30) tufts.Add(new Vector4(x, z, R(0, 360), R(0.7f, 1.5f))); }
            var rocks = new List<Transform>();
            for (int i = 0; i < 26; i++) { float x = R(-60, 60); rocks.Add(Art.Make("rock", transform, new Vector3(x, 0, R(-32, -27)), R(0, 360), R(0.3f, 1.1f)).transform); }
            foreach (var h in new[] { new Vector3(-90, -3, 100), new Vector3(20, -3, 125), new Vector3(110, -3, 80), new Vector3(-130, -3, 30), new Vector3(140, -3, 0) }) Art.Make("hill", transform, h, R(-30, 30), 1.3f);

            // ab den ersten Bauern: Lehmgrube, Werkplätze, Ziegen, dann Getreide und Töpfe
            byEpoch[1].Add(AddGather("claypit", Item.Clay, "Dig clay", ClayPos, 1, 2.3f).gameObject);
            for (int i = 0; i < 3; i++) byEpoch[1].Add(StationView.Create(transform, StationModels[i], StationPos[i], village.stations[i]).gameObject);
            for (int i = 0; i < 5; i++) { herd.Add(Roamer.Create(transform, new Vector3(-15, 0, -13), 4.5f)); byEpoch[1].Add(herd[i].gameObject); }
            for (int i = 0; i < 42; i++) byEpoch[2].Add(Art.Make("wheat", transform, new Vector3(18 + i % 7, 0, 16 + i / 7), R(0, 360)));
            for (int i = 0; i < 7; i++) byEpoch[2].Add(Art.Make("pot", transform, new Vector3(7.4f + (i % 3) * 0.6f, 0, 2 + (i / 3) * 0.6f), R(0, 360), R(0.8f, 1.2f)));
            for (int i = 0; i < 4; i++) byEpoch[3].Add(Roamer.Create(transform, new Vector3(-6, 0, -19), 3f).gameObject);
            Later(village); Cliffs();
            SetEpoch(0);
            HeightMap();
            Grass(tufts);
            Current(rocks);
            foreach (int e in new[] { 2, 4 }) foreach (var go in byEpoch[e]) if (go.GetComponent<Gather>() == null) OnGround(go.transform);

            sun = new GameObject("Sonne").AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Hard;   // weich macht sie SunShadow.hlsl
             sun.transform.SetParent(transform);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.skybox = Resources.Load<Material>("Sky");
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 55; RenderSettings.fogEndDistance = 210;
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

        /// <summary>What the craft village and the timber house bring: stones by the lake, fire baskets, linen flags, hens and the bench of the tile maker.</summary>
        void Later(Village village)
        {
            foreach (var p in new[] { new Vector3(-27, 0, -25.5f), new Vector3(-13, 0, -27.5f), new Vector3(8, 0, -27), new Vector3(16, 0, -26), new Vector3(22, 0, -28), new Vector3(38, 0, -26.5f) })
                byEpoch[4].Add(AddGather("quarry", Item.Stone, "Gather stones", p, 1, 1).gameObject);
            foreach (var (x, z, light) in new[] { (-2.6f, -12.4f, false), (2.6f, -12.4f, false), (-2.8f, -25.4f, true), (2.8f, -25.4f, true), (-15.2f, 17.6f, false), (-17.8f, 15, false), (22.2f, -23.6f, true) })
            {
                var basket = Art.Make("basket_fire", transform, new Vector3(x, 0, z), x * 40); byEpoch[4].Add(basket);
                if (light) torches.Add(PointLight(basket.transform, new Vector3(0, 2.1f, 0), 7));
            }
            foreach (var (x, z, yaw) in new[] { (-4.4f, -25.6f, 180f), (4.4f, -25.6f, 180f), (-14.4f, 18.3f, 135f), (-18.5f, 14.2f, 135f) })
                byEpoch[4].Add(Art.Make("banner", transform, new Vector3(x, 0, z), yaw));
            byEpoch[5].Add(StationView.Create(transform, StationModels[3], StationPos[3], village.stations[3]).gameObject);
            for (int i = 0; i < 7; i++) byEpoch[5].Add(Roamer.Hen(transform, new Vector3(24.5f, 0, -24.3f), 2.6f).gameObject);
        }

        /// <summary>Rock faces at the end of the lake and behind the forest. The big one carries the waterfall.</summary>
        void Cliffs()
        {
            var fall = Quaternion.Euler(0, 38, 0);
            Solid(Art.Make("cliff", transform, FallAt, fall, Vector3.one), new Vector3(0, 4, -4), new Vector3(36, 9, 11));
            var water = Art.Make("fall", transform, FallAt, fall, Vector3.one).GetComponent<MeshRenderer>(); water.shadowCastingMode = ShadowCastingMode.Off;
            water.sharedMaterial = new Material(Resources.Load<Material>("Fall")) { name = "Wasserfall" };
            water.sharedMaterial.SetColor("_BaseColor", Color.Lerp(Art.Col("water"), Art.Col("day"), 0.35f)); water.sharedMaterial.SetColor("_FoamColor", Color.Lerp(Color.white, Art.Col("day"), 0.3f));
            foreach (var (model, x, z, yaw, size) in new[] { ("cliffb", -66f, -30f, 70f, 1.5f), ("cliffc", -40f, -38.5f, 25f, 0.8f), ("cliffc", 66f, -29f, -60f, 1.6f), ("cliffb", 72f, -38f, -40f, 1.9f), ("cliffb", 76f, 34f, -110f, 2f), ("cliffc", 34f, 82f, 200f, 2.2f), ("cliffb", -30f, 84f, 160f, 2.3f), ("cliffc", -80f, 26f, 100f, 2.1f) })
                Solid(Art.Make(model, transform, new Vector3(x, Height(x, z) - 0.6f, z), Quaternion.Euler(0, yaw, 0), Vector3.one * size), new Vector3(0, 1.2f, 0), new Vector3(7, 4, 4));
            void Solid(GameObject rock, Vector3 center, Vector3 size) { cliffs.Add(rock); var c = rock.AddComponent<BoxCollider>(); c.center = center; c.size = size; }
        }
        /// <summary>Foot of the big cliff in the lake.</summary>
        public static readonly Vector3 FallAt = new Vector3(-55, -0.6f, -49);
        /// <summary>Where the water hits the lake, x metres beside the middle.</summary>
        public static Vector3 FallFoot(float x = 0) { var p = FallAt + Quaternion.Euler(0, 38, 0) * new Vector3(x, 0, 5); p.y = Lake.Level; return p; }
        readonly List<GameObject> cliffs = new List<GameObject>();

        /// <summary>The pen is ready: the goats of the first farmers move in.</summary>
        public void Fold(Vector3 middle) { folded = true; foreach (var g in herd) g.Move(middle, 1.9f, true); }

        Gather AddGather(string model, Item item, string verb, Vector3 pos, float scale, float radius)
        {
            var g = Art.Make(model, transform, pos, R(0, 360), scale).AddComponent<Gather>();
            g.item = item; g.verb = verb;
            var c = g.gameObject.AddComponent<SphereCollider>(); c.isTrigger = true; c.radius = radius; c.center = new Vector3(0, item == Item.Clay ? 0 : item == Item.Stone ? 0.3f : 1, 0);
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
        /// <summary>The ground under the shore for the water shader: z where it bends, height there, rise per metre before and after.</summary>
        public static readonly Vector4 LakeBed = new Vector4(ShoreZ, -0.35f, 1.25f / GroundCell, 0.35f / GroundCell);

        void Ground()
        {
            const int n = 90; const float cell = GroundCell;
            var color = new int[n, n, 2];
            var verts = new List<Vector3>(); var tris = new List<int>();
            Vector3 P(int i, int k)
            {
                float x = (i - n / 2) * cell, z = ShoreZ + (k - 2) * cell;
                return new Vector3(x, k < 2 ? -1.6f : k == 2 ? -0.35f : Height(x, z), z);
            }
            for (int k = 0; k < n; k++)
                for (int i = 0; i < n; i++)
                    for (int half = 0; half < 2; half++)
                    {
                        color[i, k, half] = rnd.Next(3);
                        foreach (var v in half == 0 ? new[] { P(i, k), P(i, k + 1), P(i + 1, k + 1) } : new[] { P(i, k), P(i + 1, k + 1), P(i + 1, k) }) { tris.Add(verts.Count); verts.Add(v); }
                    }
            // gegangen wird auf dem groben Netz, gezeigt wird ein feines, dessen Ecken der Shader hebt
            var walk = new Mesh { name = "Boden", indexFormat = IndexFormat.UInt32 };
            walk.SetVertices(verts); walk.SetTriangles(tris, 0);
            float left = -n / 2 * cell, front = ShoreZ - 2 * cell;
            float Base(float x, float z) => z < ShoreZ + cell ? Mathf.Lerp(Mathf.Lerp(-1.6f, -0.35f, (z - ShoreZ) / cell + 1), 0, (z - ShoreZ) / cell) : Height(x, z);
            var mesh = Facets("Boden", new Vector2(left, front), cell, n, n, (i, k) => i >= 26 && i < 64 && k < 29, z => z > ShoreZ + cell + 0.1f, Base, color, out seen);
            var ground = Surface(mesh, System.Array.ConvertAll(new[] { "grass", "grass2", "grass3" }, m => new Material(Art.Mat(m))));
            ground.gameObject.AddComponent<MeshCollider>().sharedMesh = walk;
            grounds = ground.sharedMaterials;

            lake = Lake.Create(Surface(Facets("See", new Vector2(-211.2f, ShoreZ + 4 - 24 * 8.8f), 8.8f, 48, 24, (i, k) => true, z => z < ShoreZ - 4, (x, z) => Lake.Level, new int[48, 24, 2], out _), new Material[1]));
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
            float d = (p - Plans.PalisadeCenter).magnitude;
            float amount = Mathf.Lerp(0.15f, 0.8f, Mathf.InverseLerp(42, 70, d) * Mathf.InverseLerp(-24, -14, z)) * Mathf.InverseLerp(98, 88, d);
            float bumps = 0.55f * Mathf.PerlinNoise(x * 0.21f + 90, z * 0.21f + 90) + 0.45f * Mathf.PerlinNoise(x * 0.63f + 40, z * 0.63f + 40);
            return amount * Mathf.SmoothStep(0, 1, Free(p) / 1.6f) * Mathf.SmoothStep(0, 1, (bumps - 0.25f) / 0.45f);
        }

        /// <summary>Distance to the nearest place that has to stay flat and bare: fire, palisade, workplaces, gate paths and buildings. Negative inside.</summary>
        public static float Free(Vector3 p)
        {
            float d = (p - Plans.PalisadeCenter).magnitude;
            float free = Mathf.Min(p.magnitude - 3.3f, Mathf.Abs(d - Plans.PalisadeRadius) - 1.2f);
            foreach (var s in StationPos) free = Mathf.Min(free, (p - s).magnitude - 3);
            free = Mathf.Min(free, (p - ClayPos).magnitude - 3.2f);
            for (int i = 0; i < Plans.GateAngles.Length; i++)
            {
                var way = Plans.GatePoint(i) * 1.2f;
                free = Mathf.Min(free, (p - way * Mathf.Clamp01(Vector3.Dot(p, way) / way.sqrMagnitude)).magnitude - 0.8f);
            }
            foreach (var plan in Buildings)
            {
                var l = Quaternion.Euler(0, -plan.yaw, 0) * (p - plan.pos);
                free = Mathf.Min(free, new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - plan.half.x), Mathf.Max(0, Mathf.Abs(l.z) - plan.half.y)).magnitude - 0.8f);
            }
            return free;
        }
        static List<Plan> buildings;   // not a readonly field: Unity forbids loading the table of parts while it creates this component
        static List<Plan> Buildings => buildings ??= Plans.All().FindAll(p => p.half.x > 0);

        /// <summary>Draws the height texture of the ground, flat around every trunk and bush, and lifts the known corners of the visible mesh the way the shader does.</summary>
        void HeightMap()
        {
            const int n = 512; const float size = 200, texel = size / n; var corner = new Vector2(-size / 2, 6 - size / 2);
            var h = new float[n * n];
            for (int k = 0; k < n; k++) for (int i = 0; i < n; i++) h[k * n + i] = Relief(corner.x + (i + 0.5f) * texel, corner.y + (k + 0.5f) * texel);
            void Flat(Vector3 at)
            {
                int ci = (int)((at.x - corner.x) / texel), ck = (int)((at.z - corner.y) / texel);
                for (int k = Mathf.Max(0, ck - 11); k <= Mathf.Min(n - 1, ck + 11); k++)
                    for (int i = Mathf.Max(0, ci - 11); i <= Mathf.Min(n - 1, ci + 11); i++)
                        h[k * n + i] *= Mathf.SmoothStep(0, 1, (new Vector2(corner.x + (i + 0.5f) * texel - at.x, corner.y + (k + 0.5f) * texel - at.z).magnitude - 2.3f) / 1.6f);
            }
            foreach (var t in trees) Flat(t.transform.position);
            foreach (var g in gathers) if (g.item != Item.Reed) Flat(g.transform.position);
            map = new Texture2D(n, n, TextureFormat.RFloat, false, true) { name = "Höhenkarte", wrapMode = TextureWrapMode.Clamp };
            map.SetPixelData(h, 0); map.Apply(false);
            foreach (var m in grounds) { m.SetFloat("_Displace", 1); m.SetTexture("_HeightMap", map); m.SetVector("_HeightArea", new Vector4(corner.x, corner.y, 1 / size)); }
            Worn(corner, size);
            for (int i = 0; i < seen.GetLength(0); i++) for (int k = 0; k < seen.GetLength(1); k++) seen[i, k].y += map.GetPixelBilinear((seen[i, k].x - corner.x) / size, (seen[i, k].z - corner.y) / size).r;
        }

        /// <summary>Stands the rocks in the lake on its bed and lets the water flow around them and the reeds.</summary>
        void Current(List<Transform> rocks)
        {
            var things = new List<Flow.Thing>();
            foreach (var g in gathers) if (g.item == Item.Reed) things.Add(new Flow.Thing { at = new Vector2(g.transform.position.x, g.transform.position.z), radius = 0.6f, hold = 0.5f });
            foreach (var r in rocks)
            {
                var p = r.position; p.y = Mathf.Min(0, Seen(p.x, p.z)); r.position = p;
                if (p.y < Lake.Level) things.Add(new Flow.Thing { at = new Vector2(p.x, p.z), radius = 0.55f * r.localScale.x, hold = 1 });
            }
            for (int i = -1; i <= 1; i++) { var foot = FallFoot(i * 1.2f); things.Add(new Flow.Thing { at = new Vector2(foot.x, foot.z), radius = 1.3f, foam = 0.95f }); }
            lake.SetFlow(Flow.Map((x, z) => z < ShoreZ - GroundCell ? -1.6f : Seen(x, z), things, cliffs.ConvertAll(Flow.Rim)));
        }

        /// <summary>Where many feet leave bare earth: red around the fire, green around the workplaces and on the ways to the gates, from the second epoch on.</summary>
        void Worn(Vector2 corner, float size)
        {
            const int n = 512; var c = new Color32[n * n];
            for (int k = 0; k < n; k++)
                for (int i = 0; i < n; i++)
                {
                    var p = new Vector3(corner.x + (i + 0.5f) * size / n, 0, corner.y + (k + 0.5f) * size / n);
                    float fire = 1 - Mathf.InverseLerp(2, 5.5f, p.magnitude), work = 1 - Mathf.InverseLerp(1.5f, 4.5f, (p - ClayPos).magnitude);
                    for (int g = 0; g < Plans.GateAngles.Length; g++)
                    {
                        var way = Plans.GatePoint(g) * 1.1f; float t = Mathf.Clamp01(Vector3.Dot(p, way) / way.sqrMagnitude);
                        work = Mathf.Max(work, (0.85f - 0.3f * t) * (1 - Mathf.InverseLerp(0.3f, 1.7f, (p - way * t).magnitude)));
                    }
                    foreach (var s in StationPos) work = Mathf.Max(work, 1 - Mathf.InverseLerp(1.2f, 4, (p - s).magnitude));
                    c[k * n + i] = new Color32((byte)(fire * 255), (byte)(work * 255), 0, 255);
                }
            worn = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { name = "Trampelstellen", wrapMode = TextureWrapMode.Clamp };
            worn.SetPixels32(c); worn.Apply(false);
            foreach (var m in grounds) m.SetTexture("_WornMap", worn);
        }

        readonly Vector4[] homes = new Vector4[8]; int homeCount;
        /// <summary>Beaten earth inside a finished home, in the blue of the worn map: up to the walls. Feet have worn the grass in front of the door and in a ring around a hut.
        /// Also tells the shader where the light of the hearth ends.</summary>
        public void Floor(Plan plan)
        {
            homes[homeCount++] = new Vector4(plan.pos.x, plan.pos.z, plan.epoch == 0 ? 0 : plan.half.y - 0.6f, plan.yaw > 45 ? 1 : 0);
            Shader.SetGlobalVectorArray("_Homes", homes); Shader.SetGlobalFloat("_HomeCount", homeCount);
            int n = worn.width; var area = grounds[0].GetVector("_HeightArea"); var c = worn.GetPixels32(); bool hut = plan.epoch == 0;
            float reach = plan.half.magnitude + 2, side = plan.half.x - 0.6f, end = plan.half.y - 0.6f;   // half has 0.6 m to walk around it
            for (int k = 0; k < n; k++)
                for (int i = 0; i < n; i++)
                {
                    var p = new Vector3(area.x + (i + 0.5f) / (area.z * n), 0, area.y + (k + 0.5f) / (area.z * n)) - plan.pos;
                    if (Mathf.Abs(p.x) > reach || Mathf.Abs(p.z) > reach) continue;
                    var l = Quaternion.Euler(0, -plan.yaw, 0) * p;
                    float inside = hut ? 2.45f - l.magnitude : Mathf.Min(side - Mathf.Abs(l.x), end - Mathf.Abs(l.z));
                    var door = hut ? new Vector2(0, 2.3f) : new Vector2(0.75f, -end);
                    // red: trodden, with the same ragged edge as the paths. In front of a door, and all around a hut
                    float trodden = 0.95f * (1 - Mathf.InverseLerp(0.5f, 2.3f, (new Vector2(l.x, l.z) - door).magnitude));
                    if (hut) trodden = Mathf.Max(trodden, 0.85f * (1 - Mathf.InverseLerp(2.4f, 3.5f, l.magnitude)));
                    c[k * n + i].r = (byte)(255 * Mathf.Max(c[k * n + i].r / 255f, trodden));
                    c[k * n + i].b = (byte)(255 * Mathf.Max(c[k * n + i].b / 255f, Mathf.Clamp01(0.5f + inside)));
                }
            worn.SetPixels32(c); worn.Apply(false);
        }

        /// <summary>0 on grass to 1 on trodden earth.</summary>
        public float Bare(Vector3 p)
        {
            var area = grounds[0].GetVector("_HeightArea"); var c = worn.GetPixelBilinear((p.x - area.x) * area.z, (p.z - area.y) * area.z);
            return Mathf.Max(c.r, c.b, Game.I.V.Epoch > 0 ? c.g : 0);
        }

        readonly GameObject[] grass = new GameObject[3];
        /// <summary>Tufts in the three layers of grass. Low quality shows the first, high quality all.</summary>
        static readonly int[] GrassCount = { 5000, 11000, 26000 };
        public void ShowGrass(int quality) { for (int i = 0; i < grass.Length; i++) grass[i].SetActive(i <= quality); }

        /// <summary>Plants the meadow: every tuft is two crossed cut-out cards, merged into one mesh per 24 m square and layer.</summary>
        void Grass(List<Vector4> tufts)
        {
            var own = new System.Random(23); float N() => (float)own.NextDouble();
            for (int layer = 0; layer < grass.Length; layer++)
            {
                grass[layer] = new GameObject("Gras " + layer); grass[layer].transform.SetParent(transform, false);
                for (int i = 0; i < GrassCount[layer]; i++)
                {
                    float a = N() * Mathf.PI * 2, r = 74 * Mathf.Sqrt(N()), x = r * Mathf.Cos(a), z = 6 + r * Mathf.Sin(a), yaw = N() * 360, size = 0.6f + 0.6f * N();
                    // in Flecken, nicht gleichmäßig gestreut
                    if (N() < 1.7f * Mathf.PerlinNoise(x * 0.16f + 20, z * 0.16f + 70) - 0.25f) tufts.Add(new Vector4(x, z, yaw, size));
                }
                var chunks = new Dictionary<Vector2Int, GrassChunk>();
                foreach (var t in tufts)
                {
                    if (t.y < -29.5f || Free(new Vector3(t.x, 0, t.y)) < 0.2f) continue;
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
                    var tuft = Surface(mesh, kinds.ConvertAll(k => Art.Mat(Plants[k])).ToArray()).gameObject; tuft.layer = Lake.Tufts;
                    tuft.transform.SetParent(grass[layer].transform, false);
                }
                tufts.Clear();
            }
        }
        static readonly string[] Plants = { "leafLight_tuft", "leaf_tuft", "leaf_fern", "white_bloom", "wheat_bloom", "duskTop_bloom" };

        /// <summary>Ferns at the feet of the trees and patches of flowers at the edge of the forest and by the lake, one colour each. A third at medium quality, none at low.</summary>
        void Wild(Dictionary<Vector2Int, GrassChunk> chunks, int layer)
        {
            var own = new System.Random(40 + layer); float N(float a, float b) => a + (float)own.NextDouble() * (b - a);
            void Grow(int kind, float x, float z, float half, float tall)
            {
                if (z < -29.5f || Free(new Vector3(x, 0, z)) < 0.4f) return;
                var key = new Vector2Int(Mathf.FloorToInt(x / 24), Mathf.FloorToInt(z / 24));
                if (!chunks.TryGetValue(key, out var c)) chunks[key] = c = new GrassChunk();
                float yaw = N(0, 360); for (int card = 0; card < 2; card++) Card(c, kind, x, z, yaw + card * 80, half, tall);
            }
            for (int i = 0; i < 150 * layer; i++)
            {
                var foot = trees[own.Next(trees.Count)].transform.position; float a = N(0, 6.28f), r = N(0.8f, 2.6f), size = N(0.7f, 1.25f);
                Grow(2, foot.x + r * Mathf.Cos(a), foot.z + r * Mathf.Sin(a), 0.42f * size, 0.52f * size);
            }
            for (int i = 0; i < 26 * layer; i++)
            {
                float a = N(0, 6.28f), far = N(33, 52); bool lake = i % 3 == 0; int kind = 3 + own.Next(3);
                float x = lake ? N(-34, 34) : far * Mathf.Cos(a), z = lake ? N(-28, -23) : 6 + far * Mathf.Sin(a);
                for (int k = own.Next(9, 20); k > 0; k--) { float b = N(0, 6.28f), r = N(0, 2.1f), size = N(0.75f, 1.2f); Grow(kind, x + r * Mathf.Cos(b), z + r * Mathf.Sin(b), 0.17f * size, 0.36f * size); }
            }
        }

        /// <summary>One cut-out card standing on the visible ground.</summary>
        void Card(GrassChunk c, int kind, float x, float z, float yaw, float half, float tall)
        {
            var side = Quaternion.Euler(0, yaw, 0) * Vector3.right * half; int n = c.verts.Count;
            for (int k = 0; k < 4; k++)
            {
                float u = x + (k == 0 || k == 3 ? -side.x : side.x), v = z + (k == 0 || k == 3 ? -side.z : side.z);
                c.verts.Add(new Vector3(u, Seen(u, v) - 0.02f + (k > 1 ? tall : 0), v)); c.normals.Add(Vector3.up);
            }
            c.uvs.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
            c.tris[kind].AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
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
        public void OnGround(Transform t) { var p = t.position; p.y = Seen(p.x, p.z); t.position = p; }

        public void SetEpoch(int epoch)
        {
            var earth = Art.Col("oak"); earth.a = epoch > 0 ? 1 : 0;
            foreach (var m in grounds) m.SetColor("_WornColor", earth);
            if (epoch >= 4 && !folded) foreach (var g in herd) g.Move(new Vector3(-6, 0, -20.5f), 3, false);   // out of the way of the new fence
            for (int e = 1; e < byEpoch.Length; e++) foreach (var go in byEpoch[e]) if (go.activeSelf != (epoch >= e)) go.SetActive(epoch >= e);
        }

        /// <summary>Colours of the sky, places of sun and moon, and the light in the air.</summary>
        void Sky(float day, float h, float light, float glow, Color horizon, float seam)
        {
            // SetGlobalColor hands colours on as they are, the shaders calculate in linear light
            void Set(string name, Color color, float strength, float alpha = 1) { var v = (Vector4)color.linear * strength; v.w = alpha; Shader.SetGlobalVector(name, v); }
            var top = Color.Lerp(Art.Col("night") * 0.7f, Color.Lerp(Art.Col("day"), Art.Col("water"), 0.42f), light);
            Set("_SkyTop", Color.Lerp(top, Art.Col("duskTop"), glow * 0.7f), 1);
            Set("_SkyGlow", Color.Lerp(Art.Col("ember"), Art.Col("flame"), glow), 0.08f * light + 0.6f * glow);
            // in the sky the sun sinks to the horizon, its light stops a little higher so that shadows do not get endless
            float yaw = -35 + (day - 0.5f) * 140, high = h > 0 ? Mathf.Lerp(-4, Mathf.Lerp(12, 50, h), Mathf.Sqrt(Mathf.Clamp01(h / 0.12f))) : -4;
            Vector4 At(float pitch, float seen) { var v = Quaternion.Euler(pitch, yaw, 0) * Vector3.back; return new Vector4(v.x, v.y, v.z, seen); }
            Shader.SetGlobalVector("_SunAt", At(high, h > 0 ? 1 : 0));
            Shader.SetGlobalVector("_MoonAt", At(35, Mathf.SmoothStep(0, 1, -h / 0.3f)));
            Set("_SunDisc", Color.Lerp(Art.Col("sun"), Art.Col("ember"), Mathf.Sqrt(glow)), 5);
            Set("_MoonDisc", Color.Lerp(Art.Col("white"), Art.Col("day"), 0.4f), 2);
            Set("_CloudLit", Color.Lerp(Art.Col("white"), Art.Col("dusk"), glow), 1.05f, 0.85f * Mathf.Max(light, 0.8f * glow));
            Set("_CloudShade", Color.Lerp(Color.Lerp(Art.Col("day"), Art.Col("white"), 0.45f), Art.Col("duskTop"), glow * 0.75f), 0.95f);
            Shader.SetGlobalFloat("_Stars", Mathf.Clamp01(Night * 2 - 1));

            float low = h > 0 ? 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.1f, 0.65f, h)) : 0;
            grading.contrast.value = Mathf.Lerp(8, 18, low);   // against the veil of the haze
            bloom.intensity.value = Mathf.Lerp(1.2f, 5, Night);
            distance.gaussianStart.value = Mathf.Lerp(80, 1000, Night); distance.gaussianEnd.value = distance.gaussianStart.value + 170;   // the stars stay sharp
            float forenoon = (1 - low) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.7f, 0.97f, h)));   // and afternoon: thin beams beside posts and trees
            float thick = h > 0 ? 0.028f * low + 0.014f * forenoon : 0.007f;   // haze per metre: none at noon
            Set("_HazeSun", Color.Lerp(sun.color, Color.Lerp(Art.Col("dusk"), Art.Col("ember"), 0.5f), 0.75f * low), 1.3f * sun.intensity, thick);
            float mist = day < 0.5f ? 0.07f * Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(day - 0.265f) / 0.07f) : 0;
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
            Sky(day, h, light, glow, horizon, seam);
            RenderSettings.ambientSkyColor = Color.Lerp(Art.Col("night") * 1.7f, Art.Col("day") * 0.75f, light);
            RenderSettings.ambientEquatorColor = Color.Lerp(Art.Col("night"), Art.Col("linen") * 0.55f, light);
            RenderSettings.ambientGroundColor = Color.Lerp(Art.Col("night") * 0.6f, Art.Col("oak") * 0.5f, light);
            Shader.SetGlobalFloat("_SunSize", Mathf.Lerp(0.018f, 0.03f, Night));
            fireLight.shadows = Night > 0.1f && Options.I.quality > 0 ? LightShadows.Soft : LightShadows.None;
            float flicker = Mathf.PerlinNoise(Time.time * 6, 0.3f);
            fireLight.intensity = Mathf.Lerp(3, 15, Night) * (0.8f + 0.4f * flicker);
            var halo = (Vector4)(Firelight.linear * (0.0027f * fireLight.intensity * Night)); halo.w = 1.1f;
            Shader.SetGlobalVector("_HazeFire", halo);
            var bounce = (Vector4)(Firelight.linear * (0.022f * fireLight.intensity * Night)); bounce.w = 1 / 40f;
            Shader.SetGlobalVector("_FireBounce", bounce);
            foreach (var t in torches) t.intensity = 5 * Night * (0.85f + 0.3f * flicker);
            Art.Mat("glass").color = Color.Lerp(Art.Col("glass"), Art.Col("ember") * 1.5f, Night);   // light behind the windows
            for (int i = 0; i < flames.Length; i++)
            {
                float own = Mathf.PerlinNoise(Time.time * 4.5f, i * 7.7f), side = Mathf.PerlinNoise(Time.time * 2.2f, i * 3.1f + 50) - 0.5f, size = i == 0 ? 1.25f : 0.8f;
                flames[i].localScale = new Vector3(size * (1.15f - 0.35f * own), size * (0.55f + 0.95f * own), size * (1.15f - 0.35f * own));
                flames[i].localRotation = Quaternion.Euler(side * 34, i * 77 + Time.time * 25, (own - 0.5f) * 20);
            }
        }
    }
}
