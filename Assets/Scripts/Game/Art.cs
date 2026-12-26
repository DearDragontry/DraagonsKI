using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>Surface patterns of the village shader, in the order of Patterns.hlsl.</summary>
    public enum Pattern { None, Grass, Bark, Birch, Wood, Straw, Clay, Stone, Hide, Linen, Hair, Leaf, Marble }

    /// <summary>Palette, materials and models. The names match Tools/blender/make_models.py.</summary>
    public static class Art
    {
        static readonly Dictionary<string, string> Palette = new Dictionary<string, string>
        {
            { "grass", "7FA650" }, { "grass2", "88AF57" }, { "grass3", "769C4A" }, { "leaf", "4F7F3A" }, { "leafLight", "6E9C46" }, { "oak", "8A5F3C" }, { "oakDark", "5E3F28" },
            { "cut", "D9B27C" }, { "thatch", "D8B45A" }, { "thatchDark", "B08C40" }, { "straw", "C8A24C" }, { "reed", "8FA653" }, { "clay", "9A6540" }, { "daub", "C08A5A" }, { "stone", "8C8F8A" },
            { "stoneDark", "63676A" }, { "water", "4FA3B5" }, { "skin", "D9A277" }, { "hair", "4A3020" }, { "hide", "A9794C" }, { "linen", "D9CBA8" }, { "ember", "F2B134" },
            { "flame", "F27A2B" }, { "white", "EFE9DC" }, { "wheat", "E3C35F" }, { "black", "2A2420" }, { "day", "A9D3E8" }, { "dusk", "E8A877" }, { "duskTop", "6E7DB4" }, { "night", "1D2A44" }, { "sun", "FFF0D6" },
            { "tile", "C2663F" }, { "tileDark", "A24E31" }, { "tileLight", "D07F55" }, { "brick", "A08C96" }, { "brickDark", "7F7480" }, { "brickRed", "B0796C" }, { "iron", "3B3D42" }, { "glass", "8FA9B4" }, { "marble", "C9C3B6" },
            { "ochre", "A8472E" }, { "red", "C2352B" }, { "lamp", "F7B24A" }, { "lantern", "F7B24A" }, { "beak", "E0A03A" }, { "moss", "6C8A36" },
            { "slate", "5B6670" }, { "slateDark", "49525C" }, { "slateLight", "6E7A83" }, { "turf", "6F9149" }, { "turfDark", "658743" }, { "ore", "8B4F38" }, { "bronze", "B88242" }
        };

        /// <summary>The pattern of every colour and how strong it is. A name like "white_birch" asks for another one. Colours that are not listed stay plain.</summary>
        static readonly Dictionary<string, (Pattern kind, float strength)> Patterns = new Dictionary<string, (Pattern, float)>
        {
            { "grass", (Pattern.Grass, 0.08f) }, { "grass2", (Pattern.Grass, 0.08f) }, { "grass3", (Pattern.Grass, 0.08f) }, { "leaf", (Pattern.Leaf, 0.06f) }, { "leafLight", (Pattern.Leaf, 0.06f) },
            { "oakDark", (Pattern.Bark, 0.26f) }, { "birch", (Pattern.Birch, 0.14f) }, { "oak", (Pattern.Wood, 0.2f) }, { "cut", (Pattern.Wood, 0.15f) }, { "wood", (Pattern.Wood, 0.16f) },
            { "thatch", (Pattern.Straw, 0.17f) }, { "thatchDark", (Pattern.Straw, 0.17f) }, { "straw", (Pattern.Straw, 0.17f) }, { "reed", (Pattern.Straw, 0.1f) }, { "daub", (Pattern.Clay, 0.12f) }, { "clay", (Pattern.Clay, 0.14f) },
            { "stone", (Pattern.Stone, 0.17f) }, { "stoneDark", (Pattern.Stone, 0.17f) }, { "hide", (Pattern.Hide, 0.15f) }, { "linen", (Pattern.Linen, 0.1f) }, { "hair", (Pattern.Hair, 0.2f) }, { "fur", (Pattern.Hair, 0.07f) }, { "plain", (Pattern.None, 0) },
            { "plaster", (Pattern.Clay, 0.05f) }, { "tile", (Pattern.Clay, 0.1f) }, { "tileDark", (Pattern.Clay, 0.1f) }, { "tileLight", (Pattern.Clay, 0.1f) }, { "brick", (Pattern.Stone, 0.1f) }, { "brickDark", (Pattern.Stone, 0.12f) }, { "brickRed", (Pattern.Stone, 0.1f) },
            { "marble", (Pattern.Marble, 0.2f) }, { "ochre", (Pattern.Clay, 0.08f) }, { "moss", (Pattern.Grass, 0.16f) },
            { "slate", (Pattern.Stone, 0.1f) }, { "slateDark", (Pattern.Stone, 0.1f) }, { "slateLight", (Pattern.Stone, 0.1f) }, { "turf", (Pattern.Grass, 0.12f) }, { "turfDark", (Pattern.Grass, 0.12f) }
        };

        struct Part { public Mesh mesh; public Material[] mats; }
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, List<Part>> models = new Dictionary<string, List<Part>>();
        static Material ghost;

        public static Color Col(string name) => ColorUtility.TryParseHtmlString("#" + Palette[name], out var c) ? c : Color.magenta;

        public static Material Mat(string name)
        {
            if (mats.TryGetValue(name, out var m) && m != null) return m;
            int cut = name.IndexOf('_');   // "leaf_broad": Farbe leaf, ausgeschnitten mit der Maske broad; "white_birch": Farbe white mit dem Muster birch
            string color = cut > 0 ? name.Substring(0, cut) : name, extra = cut > 0 ? name.Substring(cut + 1) : name;
            if (cut > 0 && !Patterns.ContainsKey(extra)) return mats[name] = Card(name, color, extra);
            bool glow = name is "flame" or "ember" or "glass" or "lamp" or "lantern";
            m = new Material(Resources.Load<Material>(glow ? "Glow" : "Lit")) { name = name, color = Col(color), enableInstancing = true };
            if (name is "glass" or "lamp" or "lantern") { m.SetFloat("_Glow", name == "lamp" ? 2.4f : 1); m.SetFloat("_Flame", 0); }   // one colour at any height; World.Light sets the brightness of glass and lanterns
            if (glow) return mats[name] = m;
            Surface(m, extra);
            m.SetFloat("_Smoothness", 0.05f);
            return mats[name] = m;
        }

        static void Surface(Material m, string pattern)
        {
            if (!Patterns.TryGetValue(pattern, out var p)) return;
            m.SetFloat("_Pattern", (int)p.kind); m.SetFloat("_PatternStrength", p.strength);
        }

        static Material Card(string name, string color, string mask)
        {
            var m = new Material(Resources.Load<Material>("Leaf")) { name = name, color = Col(color), enableInstancing = true };
            m.SetTexture("_MaskMap", Masks.Get(mask)); m.SetFloat("_Pattern", (int)Pattern.Leaf); m.SetFloat("_PatternStrength", 0.06f);
            if (mask is "tuft" or "clump" or "fern") m.SetFloat("_Displace", 0.2f);   // makes room for buildings, see Common in Village.hlsl
            m.SetFloat("_Sway", mask switch { "broad" or "needle" or "bloom" => 0.03f, "ivy" => 0.012f, "banner" or "sign" => 0.13f, _ => 0.06f });
            return m;
        }

        public static Material Ghost => ghost != null ? ghost : ghost = Resources.Load<Material>("Ghost");

        static readonly Dictionary<string, Mesh> people = new Dictionary<string, Mesh>();
        static Material folk;

        /// <summary>
        /// A part of a villager as one mesh with one material, however many models and colours it has: every object and every material less is one less to draw.
        /// "v_head+h_long" or "v_leg+v_shin@-0.33" are models that never move against each other, the number is the height of a part.
        /// Colour and pattern of each surface lie in the corners, in uv 1 and 2, see Albedo in Village.hlsl. <paramref name="tone"/> chooses the colours.
        /// </summary>
        public static Transform Person(string model, string look, System.Func<string, string> tone, Transform parent, Vector3 pos, float yaw = 0, float scale = 1)
        {
            string key = model + " " + look;
            if (!people.TryGetValue(key, out var mesh) || mesh == null) people[key] = mesh = Merged(key, model.Split('+'), tone);
            if (folk == null) { folk = new Material(Mat("skin")) { name = "Bewohner" }; folk.SetFloat("_Pattern", 99); }
            var go = new GameObject(model); go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = folk; r.SetShaderUserValue((uint)(pos.GetHashCode() * 31 + model.Length));
            return go.transform;
        }

        static Mesh Merged(string name, string[] models, System.Func<string, string> tone)
        {
            var surfaces = new List<CombineInstance>();
            foreach (string one in models)
            {
                var n = one.Split('@'); float y = n.Length > 1 ? float.Parse(n[1], System.Globalization.CultureInfo.InvariantCulture) : 0;
                foreach (var f in Resources.Load<GameObject>("Models/" + n[0]).GetComponentsInChildren<MeshFilter>())
                {
                    var own = f.GetComponent<Renderer>().sharedMaterials;
                    for (int i = 0; i < own.Length; i++)
                    {
                        var m = new Mesh(); m.CombineMeshes(new[] { new CombineInstance { mesh = f.sharedMesh, subMeshIndex = i, transform = Matrix4x4.Translate(new Vector3(0, y, 0)) } });
                        var mat = Mat(tone(own[i].name)); var c = mat.color.linear;
                        var b = new Vector2[m.vertexCount]; System.Array.Fill(b, new Vector2(mat.GetFloat("_Pattern") + mat.GetFloat("_PatternStrength") / 2, c.r)); m.uv2 = b;
                        var d = new Vector2[m.vertexCount]; System.Array.Fill(d, new Vector2(c.g, c.b)); m.uv3 = d;
                        surfaces.Add(new CombineInstance { mesh = m });
                    }
                }
            }
            var all = new Mesh { name = name }; all.CombineMeshes(surfaces.ToArray(), true, false);
            foreach (var s in surfaces) if (Application.isPlaying) Object.Destroy(s.mesh); else Object.DestroyImmediate(s.mesh);
            return all;
        }

        /// <summary>Creates a model as one object. Set <paramref name="ghostly"/> for the glowing plan of a missing part.</summary>
        public static GameObject Make(string model, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, bool ghostly = false)
        {
            if (!models.TryGetValue(model, out var parts))
            {
                parts = new List<Part>();
                int cut = model.IndexOf('/');   // "timber/timber_012": eine Gruppe aus der Datei eines ganzen Hauses
                foreach (var f in Resources.Load<GameObject>("Models/" + (cut > 0 ? model.Substring(0, cut) : model)).GetComponentsInChildren<MeshFilter>())
                    if (cut < 0 || f.name == model.Substring(cut + 1)) parts.Add(new Part { mesh = f.sharedMesh, mats = System.Array.ConvertAll(f.GetComponent<Renderer>().sharedMaterials, m => Mat(m.name)) });
                models[model] = parts;
            }
            var go = new GameObject(model);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
            for (int i = 0; i < parts.Count; i++)
            {
                var t = i == 0 ? go : new GameObject(model);
                if (i > 0) t.transform.SetParent(go.transform, false);
                t.AddComponent<MeshFilter>().sharedMesh = parts[i].mesh;
                var r = t.AddComponent<MeshRenderer>();
                r.sharedMaterials = ghostly ? System.Array.ConvertAll(parts[i].mats, _ => Ghost) : parts[i].mats;
                r.SetShaderUserValue((uint)(pos.GetHashCode() * 31 + model.Length));   // eigene Stelle im Muster und eigener Farbton
                if (ghostly) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        /// <summary>Gives the parts of something other colours, by the names of their materials.</summary>
        public static void Dye(GameObject go, System.Func<string, string> tone)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, m => Mat(tone(m.name)));
        }

        /// <summary>One of the three grown shapes of a tree or bush.</summary>
        public static string Variant(string model, int n) => model + new[] { "", "b", "c" }[n % 3];

        /// <summary>Makes a model solid in its own shape. Its file needs isReadable 1, or the build leaves the shape out.</summary>
        public static GameObject Firm(GameObject go)
        {
            foreach (var f in go.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            return go;
        }

        public static GameObject Make(string model, Transform parent, Vector3 pos, float yaw = 0, float scale = 1)
            => Make(model, parent, pos, Quaternion.Euler(0, yaw, 0), Vector3.one * scale);
    }

    /// <summary>Short squash and stretch when something is placed or used.</summary>
    public class Pop : MonoBehaviour
    {
        Vector3 size; float t = 1;
        public static void Play(GameObject go)
        {
            var p = go.GetComponent<Pop>();
            if (p == null) { p = go.AddComponent<Pop>(); p.size = go.transform.localScale; }
            p.t = 0; p.enabled = true;
        }
        void Update()
        {
            t = Mathf.Min(1, t + Time.deltaTime / 0.35f);
            transform.localScale = size * (1 + 0.22f * Mathf.Sin(t * Mathf.PI * 2.5f) * (1 - t));
            if (t >= 1) enabled = false;
        }
    }
}
