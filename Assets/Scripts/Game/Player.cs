using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using static Villages.Lang;

namespace Villages
{
    /// <summary>First person control, carrying and placing parts.</summary>
    public class Player : MonoBehaviour
    {
        public static string Full => T("You cannot carry any more");

        public Camera cam;
        public string prompt;
        public float cold;
        /// <summary>How fast the player is really moving, for animals and the other players.</summary>
        public Vector3 Speed { get; set; }
        CharacterController body;
        float yaw, pitch, fall, bob, placeWait, swing, lift;
        public bool Swinging => swing > 0.05f;
        Transform hands, tool, right, left, pile; int shown = -1; readonly GameObject[] tools = new GameObject[Grips.Length];

        /// <summary>How the hand holds a tool before the camera: place and turn at rest, what a blow adds to both, and how far the tool is tipped within the fist. A blow turns about the forearm, which keeps the elbow out of the picture. By the order of Gear.</summary>
        static readonly (Vector3 at, Vector3 turn, Vector3 blowAt, Vector3 blowTurn, float tip)[] Grips =
        {
            default,
            (new Vector3(0.36f, -0.34f, 0.62f), new Vector3(-12, -18, 6), new Vector3(-0.2f, 0.02f, 0.06f), new Vector3(14, -34, 52), 0),
            (new Vector3(0.38f, -0.34f, 0.6f), new Vector3(-2, -62, 14), new Vector3(-0.3f, -0.02f, 0.02f), new Vector3(4, -14, 34), 0),
            (new Vector3(0.32f, -0.3f, 0.56f), new Vector3(-8, -34, 24), new Vector3(-0.14f, 0, 0.12f), new Vector3(0, -16, 34), 0),
            (new Vector3(0.27f, -0.15f, 0.62f), new Vector3(-10, -16, 10), new Vector3(-0.02f, -0.12f, 0.1f), new Vector3(6, 0, 4), 166),
            (new Vector3(0.36f, -0.36f, 0.62f), new Vector3(-12, -18, 6), new Vector3(-0.16f, 0.04f, 0.06f), new Vector3(20, -24, 46), 0),
            (new Vector3(0.36f, -0.36f, 0.62f), new Vector3(-8, -20, 6), new Vector3(-0.14f, 0.04f, 0.08f), new Vector3(18, -26, 44), 0),
        };
        const float Keep = 0.6f;   // seconds that a tool stays in the hand after the last look at the work
        Gear gear, wanted; float drawn, until, laden;
        /// <summary>The tool in the hand, or none.</summary>
        public Gear Holds => drawn > 0.5f && waving + stroking <= 0 ? gear : Gear.None;

        static Village V => Game.I.V;

        void Awake()
        {
            gameObject.layer = 2;   // Ignore Raycast: whoever looks down would only see themselves
            body = gameObject.AddComponent<CharacterController>();
            body.height = 1.75f; body.center = new Vector3(0, 0.9f, 0); body.radius = 0.3f; body.stepOffset = 0.35f;
            cam = new GameObject("Kamera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false); cam.transform.localPosition = new Vector3(0, 1.65f, 0);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 340; cam.clearFlags = CameraClearFlags.Skybox; cam.GetUniversalAdditionalCameraData().dithering = true;   // no steps in the night sky
            var cull = new float[32]; cull[Lake.Tufts] = 78; cam.layerCullDistances = cull;   // small plants far away are not worth a draw
            cam.gameObject.AddComponent<AudioListener>();
            hands = new GameObject("Haende").transform; hands.SetParent(cam.transform, false);
            tool = new GameObject("Werkzeug").transform; tool.SetParent(hands, false); tool.localScale = Vector3.one * 0.6f;
            Art.Make("hand", tool, Vector3.zero, 0).transform.localRotation = Quaternion.Euler(20, 0, 0);
            for (int i = 1; i < tools.Length; i++) { tools[i] = Art.Make(((Gear)i).ToString().ToLowerInvariant(), tool, Vector3.zero, Quaternion.Euler(Grips[i].tip, 0, 0), Vector3.one); tools[i].SetActive(false); }
            right = Palm(); left = Palm();
            pile = new GameObject("Last").transform; pile.SetParent(cam.transform, false); pile.localPosition = new Vector3(-0.42f, -0.42f, 0.8f);
            Unmirrored(hands);
        }

        Transform Palm() { var p = Art.Person("palm", "", n => n, hands, Vector3.zero); p.localScale = new Vector3(0.9f, 1.15f, 0.9f); return p; }
        /// <summary>An open hand at a place: the fingers point one way, the thumb side is up.</summary>
        static Quaternion Open(Vector3 fingers, Vector3 edge) => Quaternion.LookRotation(Vector3.ProjectOnPlane(edge, fingers), -fingers);

        /// <summary>Moves the player to a point; also used after fainting and to get unstuck.</summary>
        public void Teleport(Vector3 pos, float newYaw, float newPitch = 0)
        {
            body.enabled = false; transform.position = pos; body.enabled = true;
            yaw = newYaw; pitch = newPitch; fall = 0; seat = -1;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        /// <summary>Whoever is no longer steered has no hand in the picture and nothing to do.</summary>
        void OnDisable() { prompt = null; waving = stroking = 0; }
        /// <summary>Hides hands, tool and load on the title screen.</summary>
        public void ShowHands(bool on) { hands.gameObject.SetActive(on); pile.gameObject.SetActive(on); }

        int seat = -1; float low;
        public bool Sitting => seat >= 0;
        /// <summary>Sits down on a seat of Villager.SeatAt. Any step or a jump gets up again.</summary>
        public void Sit(int n)
        {
            if (!Villager.SeatAt(n, out var place, out var ahead)) return;
            Teleport(place, Quaternion.LookRotation(ahead).eulerAngles.y); seat = n; Speed = Vector3.zero; Sfx.Play("soft"); Game.I.chatter.Near(place, 9, Talk.Sit, V.me);
        }

        Transform stroked; float stroking, high; Vector3 back;
        /// <summary>Puts the tool away for a moment and strokes an animal, whose back is so many metres high, with the open hand.</summary>
        public void Stroke(Transform animal, float back) { stroking = 1.8f; stroked = animal; high = back; }

        float waving;
        /// <summary>Lifts the free hand and waves.</summary>
        public void Wave() => waving = 1.4f;
        /// <summary>Swings the tool; 1 is one full blow.</summary>
        float thrown;
        /// <summary>Throws a stick for the dog to where the player looks, but only onto open ground.</summary>
        public void Throw()
        {
            thrown = Time.time + 2; Swing(1); var ahead = transform.rotation * Vector3.forward; var to = transform.position;
            for (float far = Mathf.Lerp(V.B.throwFar, 5, Mathf.Clamp01(pitch / 50)); far > 2; far--) if (V.paths.Open(to + ahead * far)) { to += ahead * far; break; }
            V.Do(new Op { what = Deed.Throw, who = V.me, x = to.x, z = to.z });
        }
        /// <summary>Throws the load on the ground a step ahead, or right here where a wall or water is in the way.</summary>
        public void LayDown()
        {
            Swing(0.8f); var at = transform.position;
            for (float far = 1.4f; far > 0.3f; far -= 0.3f) { var p = at + transform.rotation * Vector3.forward * far; if (V.paths.Open(p)) { at = p; break; } }
            V.LayDown(at);
        }
        public void Swing(float t) => swing = Mathf.Clamp01(t);

        void Update()
        {
            float dt = Time.deltaTime;
            prompt = null;
            var o = Options.I;
            bool free = !Game.I.Blocked;
            var move = Vector3.zero;
            if (free)
            {
                var look = (Mouse.current?.delta.ReadValue() ?? Vector2.zero) * o.sensitivity * 0.1f;
                if (o.invertY) look.y = -look.y;
                yaw += look.x; pitch = Mathf.Clamp(pitch - look.y, -85, 85);
                move = new Vector3((Options.Held(Act.Right) ? 1 : 0) - (Options.Held(Act.Left) ? 1 : 0), 0, (Options.Held(Act.Forward) ? 1 : 0) - (Options.Held(Act.Back) ? 1 : 0)).normalized;
                if (Options.Pressed(Act.Drop) && V.Carried > 0) LayDown();
                if (waving <= 0 && Options.Pressed(Act.Wave)) V.Do(new Op { what = Deed.Wave, who = V.me });
                if (Options.Pressed(Act.Throw) && Time.time > thrown) Throw();
            }
            if (Sitting && (!Villager.SeatAt(seat, out var place, out var ahead) || move != Vector3.zero || free && Options.Pressed(Act.Jump))) Teleport(transform.position + ahead * 0.95f + Vector3.up * 0.1f, yaw, pitch);
            if (Sitting) move = Vector3.zero;
            transform.rotation = Quaternion.Euler(0, yaw, 0); cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            if (body.isGrounded) fall = free && Options.Pressed(Act.Jump) ? Mathf.Sqrt(2 * 18 * V.B.jumpHeight) : -2; else fall -= 18 * dt;
            var was = transform.position; float deep = Mathf.Clamp01((Land.Water - was.y) / 0.9f);   // wading is slow
            if (!Sitting) 
            {
                var step = transform.rotation * move * (V.WalkSpeed * V.RoadPace(was) * (1 - 0.55f * deep) * dt);
                body.Move(step + Bulk.Out(was + step, body.radius, move == Vector3.zero ? Game.I.world.wild.Find(w => w.Tame)?.gameObject : null) + Vector3.up * (fall * dt));   // animals are solid, but the running dog does not push away who stands still
            }
            var p = transform.position; if (dt > 0) Speed = (p - was) / dt;
            var flat = Vector3.ClampMagnitude(new Vector3(p.x, 0, Mathf.Max(p.z, World.ShoreZ - 2)) - Land.Middle, Land.Border) + Land.Middle;
            if (p.y < -5) Teleport(Game.Spawn, yaw); else if (!Sitting && (flat.x != p.x || flat.z != p.z)) body.Move(new Vector3(flat.x - p.x, 0, flat.z - p.z));
            float before = bob; bob += move.magnitude * dt * 9;
            if (body.isGrounded && Mathf.Floor(bob / Mathf.PI) > Mathf.Floor(before / Mathf.PI)) 
            {
                if (deep > 0.05f) { Sfx.Play("splash", 0.6f); Fx.Splash(new Vector3(p.x, Land.Water, p.z)); }
                else { Sfx.Play("step", 0.5f); Fx.Step(new Vector3(p.x, p.y + lift, p.z)); }
            }
            // der Körper geht auf dem groben Netz, die Augen folgen weich dem sichtbaren Boden
            if (body.isGrounded) lift = Mathf.Lerp(lift, Mathf.Max(0, Game.I.world.Seen(p.x, p.z) - p.y), 1 - Mathf.Exp(-9 * dt));
            cam.transform.localPosition = new Vector3(0, 1.65f - 0.5f * (low = Mathf.MoveTowards(low, Sitting ? 1 : 0, dt * 3)) + lift + (o.headBob ? Mathf.Sin(bob) * 0.03f : 0), 0);

            swing = Mathf.MoveTowards(swing, 0, dt * 3);
            if (free && Game.I.builder.Busy) prompt = Game.I.builder.Tick(cam.transform);
            else if (free) Work(dt, Options.Held(Act.Use), Options.Held(Act.Help));
            if (free && Sitting) prompt = (prompt == null ? "" : prompt + "\n") + Options.Hint(Act.Jump, T("Stand up"));
            ShowHands(dt);
            ShowPile();
            Freeze(dt);
        }

        /// <summary>The tool for the work at hand comes up from below, otherwise both hands are free: they hang open, carry, wave, stroke or lend a hand.</summary>
        void ShowHands(float dt)
        {
            if (Time.time > until) wanted = Gear.None;
            drawn = Mathf.MoveTowards(drawn, gear == wanted && wanted != Gear.None ? 1 : 0, dt * 6);
            if (drawn == 0 && gear != wanted) { if (tools[(int)gear] != null) tools[(int)gear].SetActive(false); gear = wanted; if (tools[(int)gear] != null) tools[(int)gear].SetActive(true); }
            tool.gameObject.SetActive(drawn > 0);
            waving = Mathf.Max(0, waving - dt); stroking = Mathf.Max(0, stroking - dt);
            float up = Mathf.SmoothStep(0, 1, Mathf.Min(waving, 1.4f - waving) * 5), reach = Mathf.SmoothStep(0, 1, Mathf.Min(stroking, 1.8f - stroking) * 3);
            float blow = Mathf.Sin(swing * Mathf.PI), step = Mathf.Sin(bob) * 0.012f, rest = 0.8f * low;   // nobody holds a tool up while sitting by the fire
            var g = Grips[(int)gear];
            tool.localPosition = g.at + g.blowAt * blow + Vector3.up * (step - rest - 0.8f * Mathf.Max(up, reach, 1 - drawn)); tool.localRotation = Quaternion.Euler(g.turn + g.blowTurn * blow);

            var at = new Vector3(0.36f, -0.36f + step - rest - 0.5f * drawn, 0.2f) + new Vector3(-0.1f, 0.05f, 0.08f) * blow; var turn = Open(new Vector3(-0.16f, 0.08f, 1), new Vector3(-0.35f, 1, 0));
            if (up > 0) { at = Vector3.Lerp(at, new Vector3(0.36f, -0.45f, 0.62f), up); turn = Quaternion.Slerp(turn, Quaternion.Euler(0, 0, 20 * up * Mathf.Sin(waving * 13)) * Quaternion.LookRotation(Vector3.left, Vector3.down), up); }
            if (reach > 0)
            {
                // the elbow stays below the picture, the hand lies where the shoulder of the animal is seen
                float sweep = Mathf.Sin(stroking * 7); if (stroked != null) back = cam.transform.InverseTransformPoint(stroked.position + Vector3.up * high).normalized; var elbow = new Vector3(0.3f, -0.5f, 0.26f);
                var way = Vector3.Lerp(new Vector3(0.1f, -0.5f, 0.5f), back * 0.64f + new Vector3(0.05f + 0.05f * sweep, 0.02f * Mathf.Abs(sweep) - 0.05f, 0), reach) - elbow; float far = way.magnitude; way /= far; float k = Mathf.Min(1, reach * 3);
                at = Vector3.Lerp(at, elbow + way * (far - 0.42f), k); turn = Quaternion.Slerp(turn, Open(way, Vector3.left), k);
            }
            right.localPosition = at; right.localRotation = turn;

            laden = Mathf.MoveTowards(laden, V.Carried > 0 ? 1 : 0, dt * 4);   // the left hand goes under the load
            left.localPosition = Vector3.Lerp(new Vector3(-0.36f, -0.36f - step - rest, 0.2f), new Vector3(-0.3f, -0.56f, 0.5f), laden);
            left.localRotation = Quaternion.Slerp(Open(new Vector3(0.16f, 0.08f, 1), new Vector3(0.35f, 1, 0)), Open(new Vector3(-0.12f, 0.3f, 1), new Vector3(-1, 0.15f, 0)), laden);
        }

        /// <summary>Asks for the tool for the work before the eyes.</summary>
        void Take(Gear what) { if (what != Gear.None) { wanted = what; until = Time.time + Keep; } }

        void Work(float dt, bool use, bool help)
        {
            placeWait -= dt;
            var ray = new Ray(cam.transform.position, cam.transform.forward); var target = Before(ray);
            var site = Aim(ray, out int slot); bool have = site != null && V.carry[(int)site.plan.slots[slot].item] >= V.B.partCost;
            if (target?.Prompt is string words && !(have && target is HeapView or Loft))   // who builds beside a heap or a house sets their parts first
            {
                prompt = words; Take(target.Needs);
                if (use) target.Use(dt);
                if (help) target.Help(dt);
                return;
            }
            if (site == null) return;
            var item = site.plan.slots[slot].item;
            string cost = Names.Of(item) + " × " + V.B.partCost;
            prompt = have ? Options.Hint(Act.Use, T("Set: {0} · {1}", cost, T(site.plan.phases[site.Phase]))) : T("{0} needs: {1}", T(site.plan.name), cost);
            Game.I.Highlight(site, slot);
            if (have && item is (Item.Log or Item.Post or Item.Stone or Item.Metal)) Take(Gear.Mallet);   // the rest is tied, laid and smeared with bare hands
            if (!have || !use || placeWait > 0) return;
            placeWait = 0.22f;
            V.Place(site, slot, V.me);
            Sfx.Play(Names.Sound(item));
            Swing(0.6f);
        }

        static readonly Collider[] around = new Collider[8];
        /// <summary>What the player looks at, or stands so close to that the eyes are already inside its reach.</summary>
        static IUse Before(Ray ray)
        {
            if (Physics.Raycast(ray, out var hit, V.B.useReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide) && hit.collider.GetComponentInParent<IUse>() is IUse seen) return seen;
            for (int i = Physics.OverlapSphereNonAlloc(ray.GetPoint(0.6f), 0.05f, around, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide) - 1; i >= 0; i--) if (around[i].GetComponentInParent<IUse>() is IUse close) return close;
            return null;
        }

        /// <summary>Open part closest to the line of sight, preferring goods the player carries.</summary>
        static Site Aim(Ray ray, out int slot)
        {
            Site best = null; slot = -1; float bestScore = float.MaxValue;
            foreach (var s in V.sites)
            {
                if (s.Complete || (s.plan.pos - ray.origin).sqrMagnitude > 900) continue;
                int phase = s.Phase;
                for (int i = 0; i < s.done.Length; i++)
                {
                    var part = s.plan.slots[i];
                    if (s.done[i] || part.phase != phase) continue;
                    var d = s.ToWorld(part.Center) - ray.origin;
                    float along = Vector3.Dot(d, ray.direction);
                    if (along < 0 || d.magnitude > V.B.placeReach) continue;
                    float off = (d - ray.direction * along).magnitude;
                    if (off > 1.4f) continue;
                    float score = off + along * 0.15f + (V.carry[(int)part.item] >= V.B.partCost ? 0 : 5);
                    if (score < bestScore) { bestScore = score; best = s; slot = i; }
                }
            }
            return best;
        }

        void ShowPile()
        {
            int key = 0; foreach (int c in V.carry) key = key * 31 + c;
            if (key == shown) return;
            shown = key;
            foreach (Transform c in pile) Destroy(c.gameObject);
            int n = 0;
            for (int i = 0; i < V.carry.Length; i++)
                for (int k = 0; k < V.carry[i] && n < 12; k++, n++)
                    Art.Make(Names.Model((Item)i), pile, new Vector3((n % 3) * 0.13f - 0.13f, n / 3 * 0.1f, 0), Quaternion.Euler(4, 62, 0), Vector3.one * 0.42f);
            Unmirrored(pile);
        }

        static void Unmirrored(Transform root) { foreach (var r in root.GetComponentsInChildren<Renderer>()) r.gameObject.layer = Lake.InHand; }

        void Freeze(float dt)
        {
            if (Game.I.Blocked) return;
            bool warm = transform.position.magnitude < V.B.warmRadius, wet = transform.position.y < Land.Water - 0.3f;
            foreach (var s in V.sites) if (s.Complete && (s.plan.villagers > 0 && s.plan.Covers(transform.position) || s.plan.id == "torch" && (s.plan.pos - transform.position).sqrMagnitude < 5)) warm = true;
            cold = Mathf.Clamp01(cold + (warm ? -dt / V.B.warmSeconds : dt / V.B.coldSeconds * Mathf.Lerp(1, V.B.nightColdFactor, Game.I.world.Night) * (wet ? 4 : 1)));
            V.Me.cold = cold; V.Me.at = transform.position;
            if (cold >= 1) Game.I.Faint();
        }
    }
}
