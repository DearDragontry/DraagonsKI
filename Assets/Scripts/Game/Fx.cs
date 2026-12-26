using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Villages
{
    /// <summary>
    /// All particles of the game. One system per kind for the whole world; whoever needs some calls Burst or one of the ready-made effects.
    /// Nothing here changes the rules, and everything stands still in the pause because time does.
    /// </summary>
    public class Fx : MonoBehaviour
    {
        public enum Kind { Smoke, Dust, Spark, Chip, Straw, Leaf, Firefly, Pollen, Butterfly, Spray, Rain, Drop }
        public static readonly int[] Limits = { 420, 160, 140, 160, 160, 420, 90, 60, 10, 60, 1300, 220 };

        public static Fx I { get; private set; }
        /// <summary>Where houses let their smoke out.</summary>
        public readonly List<Vector3> chimneys = new List<Vector3>();
        /// <summary>Finished mills, their wheels throw water.</summary>
        public readonly List<Transform> mills = new List<Transform>();
        readonly ParticleSystem[] systems = new ParticleSystem[Limits.Length];
        readonly List<float> puffs = new List<float>();
        float spark, smoke, nature, flies, spray, drops, wheel, ripple;

        static readonly Color Smoky = Color.Lerp(Art.Col("white"), Art.Col("stone"), 0.35f), Earth = Color.Lerp(Art.Col("oak"), Art.Col("linen"), 0.45f);
        static readonly Color[] Shells = { Art.Col("white"), Art.Col("linen"), Art.Col("ember"), Art.Col("dusk"), Art.Col("leafLight") };

        public static Fx Create()
        {
            var fx = new GameObject("Partikel").AddComponent<Fx>(); I = fx;
            var puff = Ball(); var leaf = Paper(0.32f, 0.12f); var chip = Shard(0.5f, 0.18f); var straw = Shard(0.09f, 0.07f);
            var s = fx.systems;
            s[0] = fx.Make(Kind.Smoke, puff, 0); Fade(s[0], (0, 0), (0.12f, 1), (0.55f, 0.75f), (1, 0)); Grow(s[0], (0, 0.3f), (0.5f, 0.85f), (1, 1)); Stir(s[0], 0.16f, 0.25f, 0.12f); Wind(s[0], 0.14f);
            s[1] = fx.Make(Kind.Dust, puff, 0); Fade(s[1], (0, 0.9f), (0.3f, 0.7f), (1, 0)); Grow(s[1], (0, 0.45f), (0.4f, 0.9f), (1, 1.1f)); Stir(s[1], 0, 0, 1.6f);
            s[2] = fx.Make(Kind.Spark, Shard(0.8f, 0.8f), 5); Grow(s[2], (0, 1), (0.15f, 0.5f), (0.25f, 1), (0.4f, 0.55f), (0.5f, 1), (0.68f, 0.4f), (0.78f, 0.75f), (1, 0)); Stir(s[2], 0.7f, 0.7f, 0.3f);
            s[3] = fx.Make(Kind.Chip, chip, 0, 1.1f); Grow(s[3], (0, 1), (0.8f, 1), (1, 0));
            s[4] = fx.Make(Kind.Straw, straw, 0, 0.8f); Grow(s[4], (0, 1), (0.8f, 1), (1, 0)); Stir(s[4], 0, 0, 0.8f);
            s[5] = fx.Make(Kind.Leaf, leaf, 0, 0.16f); Grow(s[5], (0, 1), (0.85f, 1), (1, 0)); Stir(s[5], 0.55f, 0.5f, 1.1f);
            s[6] = fx.Make(Kind.Firefly, Shard(0.8f, 0.8f), 8); Fade(s[6], (0, 0), (0.14f, 1), (0.28f, 0.03f), (0.42f, 0.03f), (0.56f, 1), (0.7f, 0.03f), (0.85f, 0.9f), (1, 0)); Stir(s[6], 0.45f, 0.35f, 0);
            s[7] = fx.Make(Kind.Pollen, Shard(0.8f, 0.8f), 2.2f); Fade(s[7], (0, 0), (0.3f, 0.7f), (0.7f, 0.7f), (1, 0)); Stir(s[7], 0.2f, 0.3f, 0);
            s[8] = fx.Make(Kind.Butterfly, Paper(0.5f, 0.35f), 0); Stir(s[8], 1.1f, 0.4f, 0);
            s[9] = fx.Make(Kind.Spray, puff, 0); Fade(s[9], (0, 0), (0.2f, 1), (0.5f, 0.7f), (1, 0)); Grow(s[9], (0, 0.35f), (0.5f, 0.85f), (1, 1.1f)); Stir(s[9], 0.12f, 0.3f, 0.5f); Wind(s[9], 0.12f);
            s[10] = fx.Make(Kind.Rain, Streaks(), 0); s[11] = fx.Make(Kind.Drop, Shard(0.5f, 0.3f), 0, 1);
            // wings: the width goes up and down
            var flap = new Keyframe[101]; for (int i = 0; i <= 100; i++) flap[i] = new Keyframe(i / 100f, i == 0 || i == 100 ? 0 : i % 2 == 0 ? 0.35f : 1);
            var size = s[8].sizeOverLifetime; size.enabled = true; size.separateAxes = true; size.x = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(flap)); size.y = size.z = new ParticleSystem.MinMaxCurve(1);
            return fx;
        }

        // ---------- What happens ----------
        /// <summary>One blow or cut on raw goods, from a point towards whoever works there.</summary>
        public static void Work(Item raw, Vector3 at, Vector3 to, float amount = 1)
        {
            var push = to - at; push.y = 0; push = push.normalized * 1.3f + Vector3.up * 1.6f;
            if (raw == Item.Log) Burst(Kind.Chip, at, 9 * amount, Art.Col("cut"), Art.Col("oak"), 0.09f, push, 1.1f, 0.05f, 0.12f, 0.8f);
            else if (raw == Item.Clay) { Burst(Kind.Chip, at, 7 * amount, Art.Col("clay"), Art.Col("daub"), 0.2f, push, 0.9f, 0.05f, 0.13f, 0.7f); Burst(Kind.Dust, at, 2 * amount, Earth, Earth, 0.2f, push * 0.3f, 0.2f, 0.15f, 0.3f, 0.9f, 0.4f); }
            else if (raw is Item.Stone or Item.Ore) { Burst(Kind.Chip, at, 6 * amount, Art.Col(raw == Item.Ore ? "ore" : "stone"), Art.Col("stoneDark"), 0.12f, push, 0.9f, 0.03f, 0.09f, 0.7f); Burst(Kind.Dust, at, 2 * amount, Smoky, Smoky, 0.2f, push * 0.3f, 0.2f, 0.12f, 0.25f, 0.9f, 0.4f); }
            else if (raw is Item.Reed or Item.Grain) Burst(Kind.Straw, at, 9 * amount, Art.Col("reed"), Art.Col("wheat"), 0.25f, push * 0.8f, 0.9f, 0.14f, 0.3f, 0.9f);
            else { Burst(Kind.Straw, at, 5 * amount, Art.Col("oak"), Art.Col("leafLight"), 0.2f, push * 0.8f, 0.8f, 0.12f, 0.25f, 0.9f); Burst(Kind.Leaf, at, 4 * amount, Art.Col("leafLight"), Art.Col("leaf"), 0.4f, push * 0.4f, 0.7f, 0.08f, 0.14f, 1.8f); }
        }

        /// <summary>A happy villager: a little shower of sparks.</summary>
        public static void Joy(Vector3 at) => Burst(Kind.Pollen, at, 16, Art.Col("flame"), Art.Col("white"), 0.35f, Vector3.up * 0.9f, 0.9f, 0.05f, 0.11f, 1.6f, 1, false);
        /// <summary>Drops thrown up where something moves in shallow water.</summary>
        public static void Splash(Vector3 at) => Burst(Kind.Chip, new Vector3(at.x, Lake.Level + 0.05f, at.z), 7, Art.Col("day"), Art.Col("white"), 0.25f, Vector3.up * 1.5f, 0.6f, 0.03f, 0.07f, 0.5f);

        public static void Leaves(Vector3 at, float around, int n) => Burst(Kind.Leaf, at, n, Art.Col("leaf"), Art.Col("leafLight"), around, Vector3.zero, 0.6f, 0.1f, 0.2f, 3.2f);

        /// <summary>Dust along the trunk that has just hit the ground.</summary>
        public static void Landed(Vector3 foot, Vector3 along)
        {
            for (int i = 1; i <= 5; i++) Burst(Kind.Dust, foot + along * i + Vector3.up * 0.15f, 3, Earth, Smoky, 0.45f, Vector3.up * 0.4f, 0.9f, 0.3f, 0.75f, 1.6f, 0.5f);
            Leaves(foot + along * 4 + Vector3.up * 0.5f, 1.2f, 12);
        }

        /// <summary>A part snaps into place.</summary>
        public static void Snap(Vector3 at) => Burst(Kind.Dust, at, 5, Earth, Art.Col("linen"), 0.18f, Vector3.up * 0.2f, 0.9f, 0.12f, 0.28f, 0.7f, 0.55f);

        /// <summary>Leaves and the colours of shells fly up all around a finished building.</summary>
        public static void Finished(Plan plan)
        {
            var half = plan.half.x > 0 ? plan.half : new Vector2(4, 4);
            for (int i = 0; i < 260; i++)
            {
                float a = Random.value * Mathf.PI * 2; var edge = Quaternion.Euler(0, plan.yaw, 0) * new Vector3(Mathf.Cos(a) * half.x, 0, Mathf.Sin(a) * half.y);
                var c = Shells[i % Shells.Length];
                Burst(Kind.Leaf, plan.pos + edge * 1.1f + Vector3.up * Random.Range(0.5f, 3), 1, c, c, 0.3f, Vector3.up * 5.5f + edge.normalized * 1.6f, 1.8f, 0.2f, 0.42f, 3.8f, 1, false);
            }
        }

        /// <summary>A footfall: only bare earth gives dust.</summary>
        public static void Step(Vector3 at)
        {
            if (Game.I.world.Bare(at) > 0.45f) Burst(Kind.Dust, at + Vector3.up * 0.04f, 2, Earth, Earth, 0.08f, Vector3.up * 0.15f, 0.25f, 0.08f, 0.18f, 0.7f, 0.35f, true, 14);
        }

        // ---------- The emitter ----------
        static readonly float[] Share = { 0.35f, 0.7f, 1 };

        /// <summary>Throws some particles: colours between two, places within a radius, speed with a random part, sizes in metres. Too far away nothing happens.</summary>
        public static void Burst(Kind kind, Vector3 at, float n, Color a, Color b, float around, Vector3 speed, float wild, float small, float large, float life, float alpha = 1, bool thinned = true, float reach = 45)
        {
            if (I == null || !I.gameObject.activeInHierarchy || !Near(at, reach)) return;
            if (thinned) n *= Share[Options.I.quality];
            int count = (int)n + (Random.value < n - (int)n ? 1 : 0);
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                p.position = at + Random.insideUnitSphere * around;
                p.velocity = speed * Random.Range(0.6f, 1.2f) + Random.insideUnitSphere * wild;
                var c = Color.Lerp(a, b, Random.value); c.a = alpha; p.startColor = c;
                p.startSize = Random.Range(small, large); p.startLifetime = life * Random.Range(0.75f, 1.25f);
                bool calm = kind == Kind.Smoke || kind == Kind.Dust;
                if (kind == Kind.Butterfly) { p.rotation3D = new Vector3(-60, Random.value * 360, 0); p.angularVelocity3D = new Vector3(0, Random.Range(-40, 40f), 0); }
                else { p.rotation3D = Random.insideUnitSphere * 360; p.angularVelocity3D = Random.insideUnitSphere * (calm ? 25 : 400); }
                I.systems[(int)kind].Emit(p, 1);
            }
        }

        static bool Near(Vector3 at, float reach) => Game.I == null || (at - Game.I.player.cam.transform.position).sqrMagnitude < reach * reach;

        public int Count(Kind kind) => systems[(int)kind].particleCount;

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.2f); if (dt <= 0) return;
            var world = Game.I.world; float night = world.Night, share = Share[Options.I.quality];

            // the campfire
            for (spark += dt * Mathf.Lerp(7, 17, night) * share; spark > 1; spark--)
                Burst(Kind.Spark, new Vector3(0, 0.5f, 0), 1, Art.Col("ember"), Art.Col("flame"), 0.28f, new Vector3(0.12f, 1.7f, 0), 0.5f, 0.03f, 0.075f, 2.1f, 1, false, 60);
            for (smoke += dt * 2.6f * Mathf.Sqrt(share); smoke > 1; smoke--)
                Burst(Kind.Smoke, new Vector3(0, 1.35f, 0), 1, Color.Lerp(Smoky, Art.Col("stoneDark"), 0.4f), Smoky, 0.1f, new Vector3(0.05f, 1.05f, 0), 0.08f, 0.35f, 0.6f, 4.6f, 0.3f, false, 80);
            var from = Game.I.player.cam.transform.position;
            while (puffs.Count < chimneys.Count) puffs.Add(Random.value);
            for (int i = 0; i < chimneys.Count; i++)
                if ((chimneys[i] - from).sqrMagnitude < 90 * 90)
                for (puffs[i] += dt * 2.2f * Mathf.Sqrt(share); puffs[i] > 1; puffs[i]--)
                    Burst(Kind.Smoke, chimneys[i], 1, Smoky, Art.Col("white"), 0.12f, new Vector3(0.05f, 0.8f, 0), 0.1f, 0.6f, 1.25f, 7, 0.62f, false, 110);

            if (Rain.Now > 0) Pour(from, dt * 1500 * share * Rain.Now);
            if (Options.I.quality == 0) return;
            var eye = Game.I.player.cam.transform.position;
            for (spray += dt * 11 * share; spray > 1; spray--)   // where the waterfall hits the lake
                Burst(Kind.Spray, World.FallFoot(Random.Range(-1.9f, 1.9f)) + Vector3.up * 0.2f, 1, Color.white, Art.Col("day"), 0.35f, new Vector3(0.3f, 0.8f, 0.45f), 0.35f, 0.8f, 1.9f, 3.6f, 0.42f, false, 70);
            for (wheel += dt * 45 * share; wheel > 1; wheel--)   // the paddles come out of the water downstream
                foreach (var m in mills)
                {
                    float down = SiteView.Downstream(m); var paddle = Plans.MillAxle + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-1.1f, -0.3f), down * Random.Range(1.1f, 1.5f));
                    Burst(Kind.Drop, m.TransformPoint(paddle), 1, Art.Col("day"), Art.Col("white"), 0.06f, new Vector3(0, 0.3f, 0), 0.35f, 0.04f, 0.1f, 0.45f, 0.9f, false);
                    if (Random.value < 0.3f) Burst(Kind.Spray, m.TransformPoint(new Vector3(paddle.x, Lake.Level + 0.1f, down * 1.1f)), 1, Color.white, Art.Col("day"), 0.2f, new Vector3(0, 0.25f, 0), 0.25f, 0.12f, 0.32f, 1.1f, 0.35f, false);
                }
            for (ripple += dt * 14 * share; ripple > 1; ripple--)   // where the current runs against a stone, one of those nearby
            {
                var s = Vector3.zero; int near = 0;
                foreach (var o in world.stones) if ((new Vector2(o.x, o.z) - new Vector2(eye.x, eye.z)).sqrMagnitude < 25 * 25 && Random.Range(0, ++near) == 0) s = o;
                if (near == 0) { ripple = 0; break; }
                float side = Random.Range(-0.8f, 0.8f);
                Burst(Kind.Drop, new Vector3(s.x + side * s.y, Lake.Level + 0.04f, s.z + s.y * Mathf.Sqrt(1 - side * side)), 2, Art.Col("day"), Art.Col("white"), 0.04f, new Vector3(side * 0.3f, 0.75f, 0), 0.2f, 0.03f, 0.065f, 0.3f, 0.85f, false, 25);
            }
            for (nature += dt * 6 * share; nature > 1; nature--)
            {
                var spot = eye + Quaternion.Euler(0, Random.value * 360, 0) * new Vector3(0, 0, Random.Range(2.5f, 14)); spot.y = 0;
                if (night < 0.4f && Rain.Now < 0.2f)
                {
                    if (Random.value < 0.35f && Beside(eye, 28, false, out var tree)) Burst(Kind.Leaf, tree + Vector3.up * 3.6f, 1, Art.Col("leafLight"), Art.Col("wheat"), 1.3f, Vector3.zero, 0.2f, 0.09f, 0.17f, 7, 1, false);
                    if (Count(Kind.Butterfly) < 6 && Random.value < 0.12f && spot.z > World.ShoreZ + 5 && World.Free(spot) > 0)
                        Burst(Kind.Butterfly, spot + Vector3.up * (World.Height(spot.x, spot.z) + 0.9f), 1, Art.Col("white"), Art.Col("ember"), 0.2f, new Vector3(0.2f, 0, 0.1f), 0.4f, 0.13f, 0.18f, 10, 1, false);
                }
                if (world.LowSun > 0.25f) Burst(Kind.Pollen, spot + Vector3.up * Random.Range(0.4f, 2.4f), 2, Art.Col("sun"), Art.Col("ember"), 0.5f, new Vector3(0.12f, 0.02f, 0), 0.1f, 0.025f, 0.05f, 6, world.LowSun, false);
            }
            if (night < 0.75f || Rain.Now > 0.2f) return;
            for (flies += dt * 11 * share; flies > 1; flies--)
                if (Beside(eye, 26, Random.value < 0.5f, out var at)) Burst(Kind.Firefly, at + Vector3.up * 1.3f, 1, Color.Lerp(Art.Col("ember"), Art.Col("leafLight"), 0.35f), Art.Col("wheat"), 1.5f, Vector3.zero, 0.25f, 0.11f, 0.17f, 8, 1, false);
        }

        /// <summary>Rain around the eye, but not right in front of it. Every drop falls to what lies below it, so it stays dry under a roof, and something splashes there.</summary>
        void Pour(Vector3 eye, float n)
        {
            const float high = 8, fast = 13; var way = new Vector3(0.12f, -1, 0.04f); var p = new ParticleSystem.EmitParams(); var s = systems[(int)Kind.Rain];
            for (drops += n; drops > 1; drops--)
            {
                float a = Random.value * Mathf.PI * 2, r = 24 * Mathf.Sqrt(Random.Range(0.003f, 1)); var from = eye + new Vector3(r * Mathf.Cos(a), high, r * Mathf.Sin(a));
                float deep = Physics.Raycast(from, way, out var hit, 40, ~0, QueryTriggerInteraction.Ignore) ? hit.distance / way.magnitude : 40; deep = Mathf.Min(deep, from.y - Lake.Level);
                var c = Color.Lerp(Art.Col("day"), Color.white, 0.6f); c.a = 0.42f;
                p.position = from; p.velocity = way * fast; p.startLifetime = deep / fast; p.startSize = 3; p.startColor = c; p.rotation3D = Quaternion.LookRotation(way).eulerAngles; s.Emit(p, 1);
                if (deep > 39 || r > 9 || Random.value < 0.4f) continue;
                p.position = from + way * deep + Vector3.up * 0.03f; p.velocity = new Vector3(Random.Range(-0.5f, 0.5f), 0.9f, Random.Range(-0.5f, 0.5f)); p.startLifetime = 0.16f; p.startSize = Random.Range(0.03f, 0.06f); c.a = 0.75f; p.startColor = c; systems[(int)Kind.Drop].Emit(p, 1);
            }
        }

        /// <summary>Looks for a tree, or else a bed of reeds, within reach. Gives up after some tries, so it costs the same everywhere.</summary>
        static bool Beside(Vector3 eye, float reach, bool reeds, out Vector3 at)
        {
            var world = Game.I.world; at = default;
            for (int i = 0; i < 70; i++)
            {
                if (reeds) { var g = world.gathers[Random.Range(0, world.gathers.Count)]; if (g.item != Item.Reed || !g.isActiveAndEnabled) continue; at = g.transform.position; }
                else { var t = world.trees[Random.Range(0, world.trees.Count)]; if (!t.Standing) continue; at = t.transform.position; }
                if ((at - eye).sqrMagnitude < reach * reach) return true;
            }
            return false;
        }

        // ---------- Building the systems ----------
        ParticleSystem Make(Kind kind, Mesh mesh, float glow, float gravity = 0)
        {
            var go = new GameObject(kind.ToString()); go.transform.SetParent(transform, false);
            go.layer = kind == Kind.Spark ? 0 : Lake.Tufts;   // the lake mirrors only the sparks
            var s = go.AddComponent<ParticleSystem>();
            var main = s.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = Limits[(int)kind]; main.startSpeed = 0; main.loop = true;
            main.gravityModifier = gravity; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate; main.startRotation3D = true;
            var emission = s.emission; emission.enabled = false;
            var shape = s.shape; shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = mesh; r.enableGPUInstancing = false; r.alignment = ParticleSystemRenderSpace.World;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; r.sortMode = ParticleSystemSortMode.Distance;
            r.sharedMaterial = new Material(Resources.Load<Material>("Particle")) { name = kind.ToString() }; r.sharedMaterial.SetFloat("_Glow", glow);
            r.sharedMaterial.SetFloat("_Soft", kind switch { Kind.Smoke or Kind.Spray => 0.6f, Kind.Dust => 0.15f, _ => 0 });
            if (kind == Kind.Leaf || kind == Kind.Butterfly) r.sharedMaterial.SetFloat("_Cull", 0);
            return s;
        }

        static void Fade(ParticleSystem s, params (float at, float alpha)[] keys)
        {
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, System.Array.ConvertAll(keys, k => new GradientAlphaKey(k.alpha, k.at)));
            var c = s.colorOverLifetime; c.enabled = true; c.color = g;
        }

        static void Grow(ParticleSystem s, params (float at, float size)[] keys)
        {
            var c = s.sizeOverLifetime; c.enabled = true; c.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(System.Array.ConvertAll(keys, k => new Keyframe(k.at, k.size))));
        }

        /// <summary>Whirls, and how much the air slows it down.</summary>
        static void Stir(ParticleSystem s, float strength, float frequency, float drag)
        {
            if (strength > 0) { var n = s.noise; n.enabled = true; n.strength = strength; n.frequency = frequency; n.scrollSpeed = 0.3f; n.quality = ParticleSystemNoiseQuality.Medium; }
            if (drag > 0) { var l = s.limitVelocityOverLifetime; l.enabled = true; l.limit = 100; l.drag = drag; l.multiplyDragByParticleSize = false; }
        }

        static void Wind(ParticleSystem s, float force) { var w = s.forceOverLifetime; w.enabled = true; w.space = ParticleSystemSimulationSpace.World; w.x = force; w.z = force * 0.3f; }

        // ---------- Shapes, one metre large and with flat facets ----------
        /// <summary>A puff: an icosahedron split once, with dents.</summary>
        static Mesh Ball()
        {
            float g = (1 + Mathf.Sqrt(5)) / 2;
            var c = new[] { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
            var f = new[] { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var v = new List<Vector3>();
            Vector3 Out(Vector3 p) { p = p.normalized; return p * (0.44f + 0.06f * Mathf.Sin(p.x * 5 + 1) * Mathf.Sin(p.y * 4 + 2) + 0.05f * Mathf.Sin(p.z * 6)); }
            for (int i = 0; i < f.Length; i += 3)
            {
                Vector3 a = c[f[i]], b = c[f[i + 1]], d = c[f[i + 2]], ab = (a + b) / 2, bd = (b + d) / 2, da = (d + a) / 2;
                foreach (var p in new[] { a, ab, da, ab, b, bd, da, bd, d, ab, bd, da }) v.Add(Out(p));
            }
            return Solid(v);
        }

        /// <summary>Two triangles with a fold along z: a leaf, or a pair of wings.</summary>
        static Mesh Paper(float wide, float fold)
        {
            Vector3 front = new Vector3(0, 0, 0.5f), back = new Vector3(0, 0, -0.5f), left = new Vector3(-wide, fold, 0), right = new Vector3(wide, fold, 0);
            return Solid(new List<Vector3> { front, back, left, front, right, back });
        }

        /// <summary>A splinter with four faces, half a metre to each end.</summary>
        static Mesh Shard(float wide, float high)
        {
            Vector3 a = new Vector3(-wide / 2, -high / 2, -0.5f), b = new Vector3(wide / 2, -high / 2, -0.4f), c = new Vector3(0, high / 2, -0.3f), d = new Vector3(0, 0, 0.5f);
            return Solid(new List<Vector3> { a, c, b, a, b, d, b, c, d, c, a, d });
        }

        /// <summary>A handful of thin threads of rain, pointing forward. All of them lie behind the origin, so none reaches through the roof on which the drop ends.</summary>
        static Mesh Streaks()
        {
            var v = new List<Vector3>(); var luck = new System.Random(3); float N(float r) => ((float)luck.NextDouble() * 2 - 1) * r;
            for (int i = 0; i < 12; i++)
            {
                float back = i / 11f; Vector3 end = new Vector3(N(0.33f), N(0.33f), -0.87f * back), at = end + Vector3.back * (0.13f - 0.04f * (float)luck.NextDouble() * (1 - back)); const float w = 0.0017f;
                Vector3 a = at + new Vector3(-w, -w, 0), b = at + new Vector3(w, -w, 0), c = at + new Vector3(0, w, 0); v.AddRange(new[] { a, c, b, a, b, end, b, c, end, c, a, end });
            }
            return Solid(v);
        }

        static Mesh Solid(List<Vector3> v)
        {
            var t = new int[v.Count]; for (int i = 0; i < t.Length; i++) t[i] = i;
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
