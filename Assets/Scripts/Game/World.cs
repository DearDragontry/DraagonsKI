using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Villages
{
    /// <summary>Landscape, light, day and night, and the life that appears with every epoch.</summary>
    public class World : MonoBehaviour
    {
        public const float ShoreZ = -33f, Border = 78f;
        public static readonly Vector3[] StationPos = { new Vector3(-9, 0, -16), new Vector3(15, 0, -6.5f), new Vector3(2, 0, -18) };
        static readonly string[] StationModels = { "s_split", "s_mix", "s_rack" };

        public readonly List<Tree> trees = new List<Tree>();
        public readonly List<Gather> gathers = new List<Gather>();
        readonly List<GameObject>[] byEpoch = { new List<GameObject>(), new List<GameObject>(), new List<GameObject>(), new List<GameObject>() };
        Light sun, fireLight; Transform flame;
        System.Random rnd;

        /// <summary>0 at noon, 1 at midnight.</summary>
        public float Night { get; private set; }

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
            Ground();
            var fire = Art.Make("fire", transform, Vector3.zero);
            fire.AddComponent<CapsuleCollider>().radius = 0.9f;
            flame = Art.Make("flame", fire.transform, new Vector3(0, 0.1f, 0), 0, 1.3f).transform;
            fireLight = PointLight(fire.transform, new Vector3(0, 1.4f, 0), 14);
            for (int i = 0; i < 3; i++)
            {
                float a = 30 + i * 120;
                Art.Make("seat", transform, new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * 2.3f, 90 - a);
            }
            string[] kinds = { "tree1", "tree1", "tree2", "pine" };
            for (int i = 0; i < 190; i++)
            {
                float a = R(0, Mathf.PI * 2), r = R(36, 76), x = r * Mathf.Cos(a), z = 6 + r * Mathf.Sin(a);
                if (z < -22 || (x > 22 && z < 18 && r < 46) || Mathf.Abs(z - 6) < 3 && r < 42) continue;
                trees.Add(Tree.Create(transform, kinds[rnd.Next(4)], new Vector3(x, Height(x, z), z), R(0, 360), R(0.9f, 1.45f)));
            }
            for (int i = 0; i < 6; i++) { float a = (212 + i * 5) * Mathf.Deg2Rad, r = R(33, 37); trees.Add(Tree.Create(transform, "tree2", new Vector3(r * Mathf.Cos(a), 0, 6 + r * Mathf.Sin(a)), R(0, 360), R(0.9f, 1.2f))); }   // Birken für das erste Lager
            for (int i = 0; i < 16; i++) AddGather("hazel", Item.Rods, "Ruten schneiden", new Vector3(R(34, 42), 0, R(-13, 16)), R(0.9f, 1.3f), 0.8f);
            for (int i = 0; i < 44; i++) AddGather("reeds", Item.Reed, "Schilf schneiden", new Vector3(-28 + i * 1.3f, -0.05f, R(-34.5f, -31.5f)), R(0.8f, 1.15f), 0.9f);
            for (int i = 0; i < 700; i++) { float a = R(0, 6.28f), r = R(3, 62), x = r * Mathf.Cos(a), z = 6 + r * Mathf.Sin(a); if (z > -30) Art.Make("tuft", transform, new Vector3(x, Height(x, z), z), R(0, 360), R(0.7f, 1.5f)); }
            for (int i = 0; i < 26; i++) { float x = R(-60, 60); Art.Make("rock", transform, new Vector3(x, 0, R(-32, -27)), R(0, 360), R(0.3f, 1.1f)); }
            foreach (var h in new[] { new Vector3(-90, -3, 100), new Vector3(20, -3, 125), new Vector3(110, -3, 80), new Vector3(-130, -3, 30), new Vector3(140, -3, 0) }) Art.Make("hill", transform, h, R(-30, 30), 1.3f);

            // ab den ersten Bauern: Lehmgrube, Werkplätze, Ziegen, dann Getreide und Töpfe
            byEpoch[1].Add(AddGather("claypit", Item.Clay, "Lehm stechen", new Vector3(15, 0, -13), 1, 2.3f).gameObject);
            for (int i = 0; i < 3; i++) byEpoch[1].Add(StationView.Create(transform, StationModels[i], StationPos[i], village.stations[i]).gameObject);
            for (int i = 0; i < 5; i++) byEpoch[1].Add(Roamer.Create(transform, new Vector3(-15, 0, -13), 4.5f).gameObject);
            for (int i = 0; i < 42; i++) byEpoch[2].Add(Art.Make("wheat", transform, new Vector3(18 + i % 7, 0, 16 + i / 7), R(0, 360)));
            for (int i = 0; i < 7; i++) byEpoch[2].Add(Art.Make("pot", transform, new Vector3(7.4f + (i % 3) * 0.6f, 0, 2 + (i / 3) * 0.6f), R(0, 360), R(0.8f, 1.2f)));
            for (int i = 0; i < 4; i++) byEpoch[3].Add(Roamer.Create(transform, new Vector3(-6, 0, -19), 3f).gameObject);
            SetEpoch(0);

            sun = new GameObject("Sonne").AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.transform.SetParent(transform);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 55; RenderSettings.fogEndDistance = 210;
            var volume = gameObject.AddComponent<Volume>();
            var profile = volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true); bloom.intensity.value = 0.35f; bloom.threshold.value = 1.1f;
            profile.Add<Tonemapping>(true).mode.value = TonemappingMode.Neutral;
            profile.Add<Vignette>(true).intensity.value = 0.2f;
            var color = profile.Add<ColorAdjustments>(true); color.saturation.value = 8; color.contrast.value = 6;
        }

        Gather AddGather(string model, Item item, string verb, Vector3 pos, float scale, float radius)
        {
            var g = Art.Make(model, transform, pos, R(0, 360), scale).AddComponent<Gather>();
            g.item = item; g.verb = verb;
            var c = g.gameObject.AddComponent<SphereCollider>(); c.isTrigger = true; c.radius = radius; c.center = new Vector3(0, item == Item.Clay ? 0 : 1, 0);
            gathers.Add(g);
            return g;
        }

        public static Light PointLight(Transform parent, Vector3 pos, float range)
        {
            var l = new GameObject("Licht").AddComponent<Light>();
            l.type = LightType.Point; l.color = Art.Col("ember"); l.range = range;
            l.transform.SetParent(parent, false); l.transform.localPosition = pos;
            return l;
        }

        void Ground()
        {
            const int n = 90; const float cell = 4.4f;
            var verts = new List<Vector3>(); var tris = new[] { new List<int>(), new List<int>(), new List<int>() };
            Vector3 P(int i, int k)
            {
                float x = (i - n / 2) * cell, z = ShoreZ + (k - 2) * cell;
                return new Vector3(x, k < 2 ? -1.6f : k == 2 ? -0.35f : Height(x, z), z);
            }
            for (int k = 0; k < n; k++)
                for (int i = 0; i < n; i++)
                    foreach (var tri in new[] { new[] { P(i, k), P(i, k + 1), P(i + 1, k + 1) }, new[] { P(i, k), P(i + 1, k + 1), P(i + 1, k) } })
                    {
                        var list = tris[rnd.Next(3)];
                        foreach (var v in tri) { list.Add(verts.Count); verts.Add(v); }
                    }
            var mesh = new Mesh { name = "Boden", indexFormat = IndexFormat.UInt32, subMeshCount = 3 };
            mesh.SetVertices(verts);
            for (int i = 0; i < 3; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Boden"); go.transform.SetParent(transform);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { Art.Mat("grass"), Art.Mat("grass2"), Art.Mat("grass3") };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            var water = GameObject.CreatePrimitive(PrimitiveType.Quad);
            water.name = "See"; water.transform.SetParent(transform);
            water.transform.SetPositionAndRotation(new Vector3(0, -0.18f, ShoreZ - 99), Quaternion.Euler(90, 0, 0));
            water.transform.localScale = new Vector3(420, 206, 1);
            water.GetComponent<Renderer>().sharedMaterial = Art.Mat("water");
            Destroy(water.GetComponent<Collider>());
        }

        public void SetEpoch(int epoch)
        {
            for (int e = 1; e < byEpoch.Length; e++) foreach (var go in byEpoch[e]) if (go.activeSelf != (epoch >= e)) go.SetActive(epoch >= e);
        }

        /// <summary>Sets sun, sky and fire for a time of day from 0 to 1, where 0.5 is noon.</summary>
        public void Light(float day, Camera cam)
        {
            float h = Mathf.Sin((day - 0.25f) * Mathf.PI * 2);   // Sonnenhöhe von -1 bis 1
            float light = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.2f, 0.35f, h));
            Night = 1 - light;
            sun.transform.rotation = Quaternion.Euler(h > 0 ? Mathf.Lerp(12, 50, h) : 35, -35 + (day - 0.5f) * 140, 0);
            sun.color = Color.Lerp(Art.Col("dusk"), Art.Col("sun"), Mathf.Clamp01(h * 2.2f));
            if (h <= 0) sun.color = Color.Lerp(sun.color, Art.Col("day"), 0.7f);
            sun.intensity = Mathf.Lerp(0.22f, 1.25f, light);
            float glow = Mathf.Clamp01(1 - Mathf.Abs(h) * 3.5f);
            var sky = Color.Lerp(Color.Lerp(Art.Col("night"), Art.Col("day"), light), Art.Col("dusk"), glow * 0.55f);
            cam.backgroundColor = RenderSettings.fogColor = sky;
            RenderSettings.ambientSkyColor = Color.Lerp(Art.Col("night") * 1.5f, Art.Col("day") * 0.75f, light);
            RenderSettings.ambientEquatorColor = Color.Lerp(Art.Col("night"), Art.Col("linen") * 0.55f, light);
            RenderSettings.ambientGroundColor = Color.Lerp(Art.Col("night") * 0.6f, Art.Col("oak") * 0.5f, light);
            float flicker = Mathf.PerlinNoise(Time.time * 6, 0.3f);
            fireLight.intensity = Mathf.Lerp(3, 22, Night) * (0.8f + 0.4f * flicker);
            flame.localScale = new Vector3(1.3f, 1.05f + 0.5f * flicker, 1.3f);
        }
    }
}
