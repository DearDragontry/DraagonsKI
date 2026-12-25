using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static Villages.Lang;

namespace Villages
{
    /// <summary>
    /// An animal of the forest, the water or the air. It lives with its pack around a home, grazes, looks up and wanders on. It notices the nearest of all
    /// players: a slow one it only watches, a running one drives the whole pack away. Whoever stays calm near it is trusted more and more.
    /// The host thinks for all animals, the others only show them.
    /// </summary>
    public class Wild : MonoBehaviour, IUse
    {
        enum Pose : byte { Stand, Graze, Watch, Move, Fly }
        enum Way { Hoof, Hop, Swim, Wing }

        /// <summary>How an animal is put together: where head, legs and tail hang on the body, and how it goes.</summary>
        class Build
        {
            public Way way; public Vector3 head, tail; public float neck, side, hip, front, back, knee, stride, swing, dip;
            /// <summary>Metres its feet keep from the water.</summary>
            public float dry = 0.6f;
        }

        static readonly Dictionary<string, Build> Builds = new Dictionary<string, Build>
        {
            { "deer", new Build { way = Way.Hoof, head = new Vector3(0, 1.14f, 0.44f), neck = 122, side = 0.12f, hip = 0.94f, front = 0.32f, back = -0.42f, knee = -0.43f, stride = 1.7f, swing = 27, dip = 9 } },
            { "boar", new Build { way = Way.Hoof, head = new Vector3(0, 0.52f, 0.4f), neck = 26, side = 0.12f, hip = 0.42f, front = 0.26f, back = -0.32f, stride = 0.95f, swing = 30, dip = 5 } },
            { "fox", new Build { way = Way.Hoof, head = new Vector3(0, 0.44f, 0.27f), tail = new Vector3(0, 0.4f, -0.28f), neck = 48, side = 0.06f, hip = 0.34f, front = 0.2f, back = -0.2f, stride = 0.8f, swing = 32, dip = 5 } },
            { "dog", new Build { way = Way.Hoof, head = new Vector3(0, 0.47f, 0.25f), tail = new Vector3(0, 0.44f, -0.27f), neck = 48, side = 0.075f, hip = 0.4f, front = 0.19f, back = -0.2f, stride = 0.8f, swing = 32, dip = 5 } },
            { "hare", new Build { way = Way.Hop, head = new Vector3(0, 0.22f, 0.17f), neck = 30, side = 0.05f, hip = 0.13f, front = 0.12f, back = -0.12f, stride = 1.1f, swing = 45, dip = 6 } },
            { "duck", new Build { way = Way.Swim, head = new Vector3(0, 0.11f, 0.17f), neck = 65, stride = 1, dry = -0.7f } },
            { "crow", new Build { way = Way.Wing, stride = 0.3f } },
            { "finch", new Build { way = Way.Wing, stride = 0.2f } },
        };

        static readonly List<Wild> none = new List<Wild>();
        static Dictionary<Vector2Int, List<Vector2>> trunks;
        static Village V => Game.I.V;

        Beast kind; Build build; List<Wild> pack = none; bool fawn;
        Transform body, head, tail; Transform[] legs, shins, wings;
        Pose pose; Vector3 home, target, from; float wait, speed, yaw, phase, own, look, lift, alarm, trust, still, fly, think, told, high, fond, petted; Someone seen, friend; float far;
        Vector3 toPlace; bool placed; float rest, asked, left; Vector3 corner;

        /// <summary>True while it runs or flies from somebody.</summary>
        public bool Fleeing => alarm > 0 || pose == Pose.Fly;
        public Beast Kind => kind;
        /// <summary>Metres from the ground to its back.</summary>
        public float Back => (build.hip + 0.12f) * transform.localScale.y;
        /// <summary>The village dog belongs to the people: it never flees, comes when somebody waves and walks along for a while.</summary>
        public bool Tame => kind.flee == 0;

        /// <summary>Who trusts fully holds still for a hand.</summary>
        public string Prompt => trust < 0.85f || Fleeing ? null : Options.Hint(Act.Use, T("Stroke: {0}", T(kind.name))) + (Tame ? "\n" + Options.Hint(Act.Throw, T("Throw a stick")) : "");
        public void Use(float dt) { if (Time.time > petted) { petted = Time.time + 2.5f; V.Do(new Op { what = Deed.Stroke, who = V.me, a = Game.I.world.wild.IndexOf(this) }); } }
        public void Help(float dt) { }

        /// <summary>A player has stroked it: it stays close to them for a while.</summary>
        public void Stroked(Someone one)
        {
            Sfx.At(kind.id switch { "duck" => "quack", "crow" => "caw", "boar" => "grunt", "dog" => "bark", _ => "soft" }, transform.position, 0.4f); Fx.Leaves(transform.position + Vector3.up * 0.4f, 0.4f, 3);
            if (V.Guest) return;
            trust = 1; friend = one; fond = 45; alarm = 0; wait = 1; if (pose != Pose.Fly) pose = Pose.Stand; Game.I.chatter.Near(transform.position, 25, Talk.Tame, one.hero);
        }

        /// <summary>Somebody has waved: the dog comes running.</summary>
        public void Called(Someone one)
        {
            if (!Tame || Flat(one.at - transform.position).magnitude > 45) return;
            Sfx.At("bark", transform.position, 0.6f); if (!V.Guest) { friend = one; fond = 40; }
        }

        /// <summary>Where a stick is carried.</summary>
        public Transform Mouth => head;
        Stick fetch;
        /// <summary>Somebody has thrown a stick: the dog brings it back.</summary>
        public void Fetch(Stick stick) { if (!V.Guest && Flat(stick.By.at - transform.position).magnitude < 45) { fetch = stick; friend = stick.By; fond = 40; } }

        /// <summary>Settles all packs of balance.json in the valley.</summary>
        public static List<Wild> All(World world, Beast[] beasts, System.Random luck)
        {
            trunks = world.trees.Select(t => t.transform.position).GroupBy(p => Cell(p.x, p.z)).ToDictionary(g => g.Key, g => g.Select(p => new Vector2(p.x, p.z)).ToList());
            var all = new List<Wild>();
            foreach (var b in beasts)
                for (int i = 0; i < b.packs; i++)
                {
                    var home = Home(b, i, luck); var pack = new List<Wild>();
                    for (int k = 0; k < b.count; k++) { var w = Create(world.transform, b, home, k, luck); w.pack = pack; pack.Add(w); }
                    all.AddRange(pack);
                }
            return all;
        }

        static Vector3 Home(Beast b, int number, System.Random luck)
        {
            if (b.flee == 0) return new Vector3(9, 0, 9);
            float R(float a, float c) => a + (float)luck.NextDouble() * (c - a);
            var way = Builds[b.id].way;
            for (int i = 0; i < 400; i++)
            {
                if (way == Way.Swim)
                {
                    float x = R(-30, 45), z = R(0, 85);
                    return number % 3 == 0 ? new Vector3(x, 0, Land.Shore(x) - 7) : number % 3 == 1 ? Land.Pond : new Vector3(Land.RiverX(z), 0, z);
                }
                float a = R(0, 6.28f), d = way == Way.Wing ? R(12, 80) : R(68, 104);
                var p = Land.Middle + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d; p.y = 0;
                if (Land.FromWater(p.x, p.z) > 5 && p.z > -18 && p.magnitude > 30 && (way == Way.Wing || Land.Forest(p.x, p.z) > 0.25f) && Mathf.Abs(Land.Height(p.x + 2, p.z) - Land.Height(p.x - 2, p.z)) < 2) return p;
            }
            return new Vector3(-70, 0, 20);
        }

        static Wild Create(Transform parent, Beast kind, Vector3 home, int number, System.Random luck)
        {
            var w = new GameObject(kind.id).AddComponent<Wild>(); w.transform.SetParent(parent, false);
            w.kind = kind; w.corner = home; var b = w.build = Builds[kind.id]; w.home = home; w.trust = w.Tame ? 1 : 0; w.own = (float)luck.NextDouble() * 100; w.yaw = w.own * 3.6f;
            w.body = new GameObject("body").transform; w.body.SetParent(w.transform, false);
            w.fawn = kind.id == "deer" && number >= 3; float size = w.fawn ? 0.62f : 0.92f + 0.16f * (float)luck.NextDouble(); w.transform.localScale = Vector3.one * size;
            var touch = w.gameObject.AddComponent<SphereCollider>(); touch.isTrigger = true; touch.radius = Mathf.Max(0.35f, b.hip * 0.7f); touch.center = Vector3.up * Mathf.Max(0.2f, b.hip);
            Transform Part(string model, Vector3 at) => Art.Person(model, "", n => n, w.body, at);
            Part(kind.id, Vector3.zero);
            if (b.way != Way.Wing) w.head = Part(kind.id == "deer" && number == 0 ? "stag_head" : kind.id + "_head", b.head);
            if (b.tail != Vector3.zero) w.tail = Part(kind.id + "_tail", b.tail);
            w.legs = new Transform[b.way is Way.Hoof or Way.Hop ? 4 : 0]; w.shins = new Transform[b.knee != 0 ? 4 : 0];
            for (int i = 0; i < w.legs.Length; i++)
            {
                w.legs[i] = Part(kind.id + "_leg", new Vector3(i % 2 == 0 ? -b.side : b.side, b.hip, i < 2 ? b.back : b.front));
                if (b.knee != 0) w.shins[i] = Art.Person(kind.id + "_shin", "", n => n, w.legs[i], new Vector3(0, b.knee, 0));
            }
            float s = kind.id == "finch" ? 0.5f : 1;
            w.wings = b.way == Way.Wing ? new[] { Part(kind.id + "_wing_l", new Vector3(-0.04f, 0.14f, 0.03f) * s), Part(kind.id + "_wing_r", new Vector3(0.04f, 0.14f, 0.03f) * s) } : new Transform[0];
            foreach (var wing in w.wings) wing.gameObject.SetActive(false);
            if (b.way != Way.Wing) Bulk.Give(w.gameObject, (b.front - b.back) / 2, b.side + 0.14f, b.hip + 0.3f);   // birds are gone before anybody touches them
            w.transform.position = w.target = w.Somewhere(home, kind.range * 0.4f); w.wait = (float)luck.NextDouble() * 8;
            return w;
        }

        static Vector2Int Cell(float x, float z) => new Vector2Int(Mathf.FloorToInt(x / 3), Mathf.FloorToInt(z / 3));

        /// <summary>May it stand here? Not in walls, trunks and the wrong element, and not beyond the edge of the world.</summary>
        bool Free(Vector3 p)
        {
            float water = Land.FromWater(p.x, p.z);
            if ((p - Land.Middle).magnitude > Land.Border + 8) return false;
            if (build.way == Way.Swim) return water < build.dry && p.z > Land.ShoreZ - 24;
            if (water < build.dry || !V.paths.Open(p) || new Vector2(p.x, p.z).magnitude < (Tame ? 1.6f : 5)) return false;
            var c = Cell(p.x, p.z);
            for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (trunks.TryGetValue(c + new Vector2Int(i, k), out var near)) foreach (var t in near) if ((t - new Vector2(p.x, p.z)).sqrMagnitude < 0.8f) return false;
            return true;
        }

        Vector3 Somewhere(Vector3 middle, float radius)
        {
            for (int i = 0; i < 12; i++) { var c = Random.insideUnitCircle * radius; var p = middle + new Vector3(c.x, 0, c.y); p.y = 0; if (Game.I == null || Free(p)) return p; }
            return middle;
        }

        void Update()
        {
            float dt = Time.deltaTime; if (dt == 0) return;
            seen = Game.I.Nearest(transform.position, out far);
            if (V.Guest) Copy(dt); else { if ((think -= dt) <= 0) { Think(0.2f); think = 0.2f; } Go(dt); }
            float away = (transform.position - Game.I.player.cam.transform.position).sqrMagnitude;
            if (away < 90 * 90) Show(dt);
        }

        /// <summary>Five times a second: how near is somebody, and what to do next?</summary>
        void Think(float dt)
        {
            if (pose == Pose.Fly) return;
            alarm -= dt; still = seen != null && seen.speed.magnitude < 0.6f ? still + dt : 0;
            // somebody standing still or creeping comes close, somebody running is noticed from afar
            float pace = seen == null ? 0 : seen.speed.magnitude, nerve = Mathf.Lerp(0.45f, 1.25f, pace / 5) * (1 - 0.65f * trust); if (still > 2) nerve *= 0.6f;   // it may come closer by itself
            if (far < kind.alert && far > kind.flee * nerve && pace < 3) trust = Mathf.Min(1, trust + dt / kind.shy); else if (alarm > 0) trust = Mathf.Max(0, trust - dt * 0.02f);
            bool scared = far < kind.flee * nerve && !(fond > 0 && seen == friend);
            if (build.way == Way.Wing && !scared) foreach (var v in Game.I.villagers) if ((v.transform.position - transform.position).sqrMagnitude < 4) { scared = true; break; }
            if (scared && alarm <= 0) foreach (var w in pack) w.Flee(w == this ? 0 : Random.Range(0, 0.5f));
            if (alarm > 0) return;
            if (fetch != null && !fetch.Held && fetch.isActiveAndEnabled && fond > 0) { fond -= dt; pose = Pose.Move; wait = 0; target = fetch.Place; return; }
            fetch = fetch != null && fetch.Held ? fetch : null;
            if ((fond -= dt) > 0 && build.way != Way.Wing && Game.I.players.Contains(friend))
            {
                float gap = Flat(friend.at - transform.position).magnitude;
                if (gap > (pose == Pose.Move ? 2 : 3.4f) && gap < 45) { pose = Pose.Move; wait = 0; target = friend.at + Flat(transform.position - friend.at).normalized * 1.8f; } else if (pose == Pose.Move) { pose = Pose.Stand; wait = 1; }
                return;
            }
            if (far < kind.alert * nerve * 1.2f && build.way == Way.Hoof && trust < 0.8f) { pose = Pose.Watch; wait = Mathf.Max(wait, 1.2f); return; }
            Speak();
            if (far < 40 && (kind.id is "crow" or "duck") && Random.value < dt * 0.012f) Sfx.At(kind.id == "crow" ? "caw" : "quack", transform.position, 0.35f);
            if (pose == Pose.Watch) pose = Pose.Stand;
            wait -= dt;
            // whoever is on the way to a place behind a stranger stops, instead of walking into them and taking fright
            if (pose == Pose.Move && !Tame && !curious && seen != null && far < kind.flee * 0.8f && Vector3.Dot(Flat(target - transform.position), Flat(seen.at - transform.position)) > 0) { pose = Pose.Stand; wait = 2; return; }
            if (pose == Pose.Move) { if (Flat(target - transform.position).magnitude < 0.35f || wait < -25) { pose = Pose.Stand; wait = Random.Range(3, 14f); } return; }
            if (wait > 0) { if (Random.value < dt * 0.35f) pose = pose == Pose.Graze ? Pose.Stand : Pose.Graze; return; }
            Wander();
        }

        bool curious;
        /// <summary>Picks where to go next: with the first of the pack, towards the open meadow in the evening, or curiously to somebody who has long stood still.</summary>
        void Wander()
        {
            pose = Pose.Move; wait = 0;
            if (Tame && far < 25 && Random.value < 0.35f) { friend = seen; fond = Random.Range(15, 40f); }
            var middle = Vector3.Lerp(home, Land.Middle, build.way is Way.Hoof or Way.Hop ? 0.3f * Game.I.world.Night : 0);
            curious = still > 6 && far < kind.alert * 1.3f && (kind.id is "duck" or "fox" || trust > 0.6f);
            if (curious) target = Somewhere(transform.position + Flat(seen.at - transform.position) * Mathf.Clamp01(1 - 2.6f / far), 1.5f);
            else if (pack[0] != this) target = Somewhere(pack[0].target, kind.space * 3);
            else target = Somewhere(middle, kind.range);
            // nobody grazes towards a stranger
            if (!Free(target) || !curious && !Tame && seen != null && Flat(target - seen.at).magnitude < kind.flee) { pose = Pose.Stand; wait = 2; }
        }

        void Speak()
        {
            if (kind.words < 0 || Time.time - told < 200 || far > 22) return;
            told = Time.time; foreach (var w in pack) w.told = told;
            Game.I.chatter.Near(transform.position, 20, new[] { Talk.Animal[kind.words] }, seen.hero);
        }

        /// <summary>For the film: runs to a place at once, wherever people stand.</summary>
        internal void Dash(Vector3 to) { alarm = 8; wait = 0; pose = Pose.Move; target = to; yaw = Quaternion.LookRotation(Flat(to - transform.position)).eulerAngles.y; }

        /// <summary>For the film: stands at a place and has nothing on its mind, so that a scene always goes the same way.</summary>
        internal void Rest(Vector3 at, float way) { transform.position = at; Game.I.world.OnGround(transform); alarm = fond = speed = 0; fetch = null; pose = Pose.Stand; wait = 9; think = 0; yaw = way; }

        void Flee(float delay)
        {
            if (alarm > 0 || pose == Pose.Fly) return;
            alarm = Random.Range(3.5f, 6); wait = -delay; var off = seen == null ? Random.insideUnitSphere : transform.position - seen.at; off = Flat(off).normalized;
            if (build.way == Way.Wing)
            {
                pose = Pose.Fly; fly = -delay; from = transform.position; high = Random.Range(5, 9f);
                bool lead = pack[0] == this || Vector3.Dot(pack[0].target - transform.position, off) < 8;   // nobody follows the first one back to where the danger is
                target = Somewhere(lead ? transform.position + off * Random.Range(18, 34) : pack[0].target, lead ? 6 : kind.space * 3);
                if (Flat(target - Land.Middle).magnitude > 90) target = Somewhere(home, kind.range);
                Sfx.At("flap", transform.position, 0.5f); return;
            }
            pose = Pose.Move; target = transform.position + Quaternion.Euler(0, Random.Range(-25, 25), 0) * off * 30;
            if (this == pack[0] || Random.value < 0.3f) Sfx.At(kind.id == "duck" ? "quack" : kind.id == "boar" ? "grunt" : "leaves", transform.position, 0.6f);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        void Go(float dt)
        {
            if (pose == Pose.Fly) { Soar(dt); return; }
            // the dog knows the ways around the houses
            if (Tame && pose == Pose.Move && Time.time > asked) { asked = Time.time + 0.4f; var road = V.paths.Find(transform.position, target); corner = road.Count > 1 && Flat(road[0] - transform.position).magnitude < 0.6f ? road[1] : road[0]; left = Flat(target - transform.position).magnitude; }
            var to = Flat((Tame ? corner : target) - transform.position); bool run = alarm > 0 || Tame && fond > 0 && (left > 5 || fetch != null), moves = pose == Pose.Move && to.magnitude > 0.2f;
            if (run && build.way == Way.Hop) to = Quaternion.Euler(0, 55 * Mathf.Sin(Time.time * 3.2f + own), 0) * to;   // a hare doubles back and forth
            float want = !moves ? 0 : run ? kind.run : kind.walk * (pack[0] != this && to.magnitude > 9 ? 1.8f : 1);
            if (moves)
            {
                var way = Steer(to.normalized, Mathf.Min(Mathf.Max(1.2f, speed * 0.5f), to.magnitude));
                float turn = Quaternion.LookRotation(way).eulerAngles.y; yaw = Mathf.MoveTowardsAngle(yaw, turn, dt * (run ? 260 : 110));
                want *= Mathf.Lerp(1, 0.25f, Mathf.Abs(Mathf.DeltaAngle(yaw, turn)) / 120);
            }
            else if (pose == Pose.Watch && kind.id == "boar" && seen != null) yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(Flat(seen.at - transform.position)).eulerAngles.y, dt * 90);
            else if (fond > 0 && pose == Pose.Stand && Game.I.players.Contains(friend))
            {
                // side on, whichever side is nearer: only the head turns to the friend
                float there = Quaternion.LookRotation(Flat(friend.at - transform.position)).eulerAngles.y, aside = Tame ? 20 : 55;
                yaw = Mathf.MoveTowardsAngle(yaw, there + (Mathf.DeltaAngle(yaw, there) > 0 ? -aside : aside), dt * 240);
            }
            speed = Mathf.MoveTowards(speed, want, dt * (run ? 9 : 2.5f));
            // nobody stands inside another of the pack
            foreach (var o in pack) { var off = Flat(transform.position - o.transform.position); if (o != this && off.sqrMagnitude < kind.space * kind.space * 0.6f) { var q = transform.position + (off.sqrMagnitude < 0.0001f ? Vector3.right * (own > 50 ? 1 : -1) : off.normalized) * (0.5f * dt); if (Free(q)) { transform.position = q; placed = false; } } }
            if (speed < 0.01f && placed) return;
            placed = true;
            var p = transform.position + Quaternion.Euler(0, yaw, 0) * Vector3.forward * (speed * dt);
            if (Tame && moves && !run && Bulk.Bars(p, p - transform.position, 0.25f, gameObject)) speed = 0;   // the dog does not walk through its friends
            else if (speed < 0.01f || Free(p) || !Free(transform.position)) transform.position = p;
            else if (!run && Random.value < dt) pose = Pose.Stand;
            Ground();
        }

        void Ground() { if (build.way == Way.Swim) { var p = transform.position; p.y = Land.Water; transform.position = p; } else Game.I.world.OnGround(transform); }

        /// <summary>The direction closest to the wished one that leads neither into the water nor against a trunk.</summary>
        Vector3 Steer(Vector3 wish, float ahead)
        {
            for (int i = 0; i < 9; i++)
            {
                var d = Quaternion.Euler(0, (i + 1) / 2 * 32 * (i % 2 == 0 ? 1 : -1) * (own > 50 ? 1 : -1), 0) * wish;
                if (Free(transform.position + d * ahead) && Free(transform.position + d * ahead * 0.5f) && Free(transform.position + d * 0.5f)) return d;   // also the next step, or a gallop ends at a trunk right ahead
            }
            return -wish;
        }

        /// <summary>Up, over and down again.</summary>
        void Soar(float dt)
        {
            float time = Mathf.Max(1.6f, (target - from).magnitude / kind.run); fly += dt / time;
            if (fly < 0) return;
            float k = Mathf.Clamp01(fly), s = Mathf.SmoothStep(0, 1, k); var p = Vector3.Lerp(from, target, s);
            p.y = Mathf.Lerp(Game.I.world.Seen(from.x, from.z), Game.I.world.Seen(target.x, target.z), s) + high * Mathf.Sin(k * Mathf.PI);
            transform.position = p; speed = kind.run; if ((target - from).sqrMagnitude > 0.1f) yaw = Quaternion.LookRotation(Flat(target - from)).eulerAngles.y;
            if (k >= 1) { pose = Pose.Stand; speed = 0; alarm = 0; wait = Random.Range(4, 12f); Ground(); }
        }

        /// <summary>Moves the limbs.</summary>
        void Show(float dt)
        {
            float run = Mathf.InverseLerp(kind.walk * 1.3f, kind.run * 0.8f, speed), go = Mathf.Clamp01(speed / kind.walk * 1.5f), t = Time.time;
            phase += dt * speed / (build.stride * Mathf.Lerp(1, 1.7f, run)); lift = Mathf.MoveTowards(lift, pose == Pose.Graze ? 1 : 0, dt * 1.5f); float bow = Mathf.SmoothStep(0, 1, lift);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            float beat = Mathf.Sin(phase * Mathf.PI * 2); var up = Vector3.zero; float pitch = bow * build.dip;
            if (build.way == Way.Hop) { float jump = Mathf.Abs(Mathf.Sin(phase * Mathf.PI)); up.y = jump * Mathf.Lerp(0.1f, 0.3f, run) * go; pitch += Mathf.Cos(phase * Mathf.PI) * Mathf.Sign(Mathf.Sin(phase * Mathf.PI)) * -16 * go - (pose is Pose.Watch or Pose.Stand && go < 0.1f ? 14 : 0); }
            else if (build.way == Way.Hoof) { up.y = 0.012f * go * Mathf.Abs(beat) + run * 0.09f * Mathf.Max(0, beat); pitch += run * 7 * Mathf.Cos(phase * Mathf.PI * 2); }
            else if (build.way == Way.Swim) { up.y = 0.015f * Mathf.Sin(t * 1.7f + own); pitch = 2 * Mathf.Sin(t * 1.1f + own) - run * 9 + (lift > 0.95f && Mathf.PerlinNoise(t * 0.4f, own) > 0.62f ? 62 : 0); }
            else if (pose == Pose.Fly) pitch = Mathf.Lerp(-28, 24, fly);
            else { up.y = 0.05f * go * Mathf.Abs(Mathf.Sin(phase * Mathf.PI)); pitch = pose == Pose.Graze ? 38 * Mathf.Max(0, Mathf.Sin(t * 7 + own)) : 0; }
            // the dog sits down on its hind legs wherever it stops
            rest = Mathf.MoveTowards(rest, Tame && pose == Pose.Stand && speed < 0.1f ? 1 : 0, dt * 2.5f); float sit = Mathf.SmoothStep(0, 1, rest); pitch -= 32 * sit; up.y -= 0.06f * sit;
            body.localPosition = Vector3.Lerp(body.localPosition, up, dt * 14); body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(pitch, 0, 0), dt * 9);
            for (int i = 0; i < legs.Length; i++)
            {
                // walking sets one foot after the other, running throws the hind legs forward together
                float at = phase + Mathf.Lerp(i switch { 0 => 0, 1 => 0.5f, 2 => 0.25f, _ => 0.75f }, i < 2 ? 0.04f * i : 0.5f + 0.06f * i, build.way == Way.Hop ? 1 : run), a = at * Mathf.PI * 2;
                legs[i].localRotation = Quaternion.Euler(-build.swing * go * Mathf.Lerp(0.8f, 1.35f, run) * Mathf.Sin(a) - pitch * (go < 0.1f ? 1 : 0) - (i < 2 ? 66 * sit : 0), 0, 0);
                if (shins.Length > 0) shins[i].localRotation = Quaternion.Euler(go * Mathf.Lerp(34, 62, run) * Mathf.Max(0, Mathf.Cos(a)), 0, 0);
            }
            if (tail != null) tail.localRotation = Quaternion.Euler(Mathf.Lerp(-18, 6, go), Tame ? 24 * Mathf.Sin(t * (far < 6 ? 14 : 5)) : 14 * Mathf.Sin(t * 1.6f + own) * (1 - run), 0);
            if (wings.Length > 0)
            {
                bool air = pose == Pose.Fly && fly > 0; float beatWing = Mathf.Sin(t * (kind.id == "crow" ? 17 : 34) + own) * 48 * (fly > 0.72f ? 0.4f : 1) + 8;
                foreach (var w in wings) if (w.gameObject.activeSelf != air) w.gameObject.SetActive(air);
                wings[0].localRotation = Quaternion.Euler(0, 0, -beatWing); wings[1].localRotation = Quaternion.Euler(0, 0, beatWing);
            }
            if (head == null) return;
            // the eyes stay on whoever is near
            bool eyes = seen != null && far < kind.alert * 1.1f && pose != Pose.Graze && alarm <= 0; var d = eyes ? transform.InverseTransformPoint(seen.at + Vector3.up * 1.4f) - build.head : Vector3.zero;
            float turn = eyes ? Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -78, 78) : 40 * (1 - bow) * (1 - go) * (Mathf.PerlinNoise(own, t * 0.25f) - 0.5f);
            if (fond > 0 && !Tame) turn *= 0.6f;   // a glance to the side, not a stare with both eyes
            look = Mathf.Lerp(look, turn, dt * 5);
            head.localRotation = Quaternion.Euler(bow * (build.neck + 5 * Mathf.Sin(t * 5 + own)) + go * (1 - run) * 6 * beat + run * 14 + 24 * sit, look, 0);
        }

        /// <summary>What the host tells the others about this animal.</summary>
        public void Write(BinaryWriter w)
        {
            var p = transform.position; w.Write((short)(p.x * 100)); w.Write((short)(p.y * 100)); w.Write((short)(p.z * 100)); w.Write((byte)(Mathf.Repeat(yaw, 360) / 360 * 255));
            w.Write((byte)pose); w.Write((byte)Mathf.Clamp(speed * 16, 0, 255)); w.Write((byte)(Mathf.Clamp01(fly) * 255)); w.Write((byte)((alarm > 0 ? 1 : 0) | (int)(trust * 100) << 1));
        }

        float toYaw;
        public void Read(BinaryReader r)
        {
            toPlace = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 100f; toYaw = r.ReadByte() / 255f * 360; pose = (Pose)r.ReadByte(); speed = r.ReadByte() / 16f; fly = r.ReadByte() / 255f;
            int last = r.ReadByte(); alarm = last & 1; trust = (last >> 1) / 100f;
            if (!placed || (toPlace - transform.position).sqrMagnitude > 100) { placed = true; transform.position = toPlace; yaw = toYaw; }
        }

        void Copy(float dt)
        {
            if (!placed) return;
            float k = 1 - Mathf.Exp(-9 * dt); transform.position = Vector3.Lerp(transform.position, toPlace, k); yaw = Mathf.LerpAngle(yaw, toYaw, k);
        }
    }
}
