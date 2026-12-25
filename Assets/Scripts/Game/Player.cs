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
        Transform axe, hand; Transform pile; int shown = -1;

        static Village V => Game.I.V;

        void Awake()
        {
            body = gameObject.AddComponent<CharacterController>();
            body.height = 1.75f; body.center = new Vector3(0, 0.9f, 0); body.radius = 0.3f; body.stepOffset = 0.35f;
            cam = new GameObject("Kamera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false); cam.transform.localPosition = new Vector3(0, 1.65f, 0);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 340; cam.clearFlags = CameraClearFlags.Skybox; cam.GetUniversalAdditionalCameraData().dithering = true;   // no steps in the night sky
            var cull = new float[32]; cull[Lake.Tufts] = 78; cam.layerCullDistances = cull;   // small plants far away are not worth a draw
            cam.gameObject.AddComponent<AudioListener>();
            axe = new GameObject("Werkzeug").transform; axe.SetParent(cam.transform, false); axe.localScale = Vector3.one * 0.6f;
            Art.Make("axe", axe, Vector3.zero); hand = Art.Make("hand", axe, new Vector3(0, 0, 0), 0).transform;
            hand.localRotation = Quaternion.Euler(20, 0, 0);
            pile = new GameObject("Last").transform; pile.SetParent(cam.transform, false); pile.localPosition = new Vector3(-0.42f, -0.42f, 0.8f);
            Unmirrored(axe);
        }

        /// <summary>Moves the player to a point; also used after fainting and to get unstuck.</summary>
        public void Teleport(Vector3 pos, float newYaw, float newPitch = 0)
        {
            body.enabled = false; transform.position = pos; body.enabled = true;
            yaw = newYaw; pitch = newPitch; fall = 0; seat = -1;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        /// <summary>Hides tool and load on the title screen.</summary>
        /// <summary>Whoever is no longer steered has no hand in the picture and nothing to do.</summary>
        void OnDisable() { prompt = null; waving = stroking = 0; if (palm != null) palm.gameObject.SetActive(false); }
        public void ShowHands(bool on) { axe.gameObject.SetActive(on); pile.gameObject.SetActive(on); }

        int seat = -1; float low;
        public bool Sitting => seat >= 0;
        /// <summary>Sits down on a seat of Villager.SeatAt. Any step or a jump gets up again.</summary>
        public void Sit(int n)
        {
            if (!Villager.SeatAt(n, out var place, out var ahead)) return;
            Teleport(place, Quaternion.LookRotation(ahead).eulerAngles.y); seat = n; Speed = Vector3.zero; Sfx.Play("soft"); Game.I.chatter.Near(place, 9, Talk.Sit, V.me);
        }

        Transform palm, stroked; float stroking, high; Vector3 back;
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
                if (Options.Pressed(Act.Drop) && V.Carried > 0) { V.DropAll(); Game.I.hud.Toast(T("Load dropped")); Sfx.Play("soft"); }
                if (waving <= 0 && Options.Pressed(Act.Wave)) V.Do(new Op { what = Deed.Wave, who = V.me });
                if (Options.Pressed(Act.Throw) && Time.time > thrown) Throw();
            }
            if (Sitting && (!Villager.SeatAt(seat, out var place, out var ahead) || move != Vector3.zero || free && Options.Pressed(Act.Jump))) Teleport(transform.position + ahead * 0.95f + Vector3.up * 0.1f, yaw, pitch);
            if (Sitting) move = Vector3.zero;
            transform.rotation = Quaternion.Euler(0, yaw, 0); cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            if (body.isGrounded) fall = free && Options.Pressed(Act.Jump) ? Mathf.Sqrt(2 * 18 * V.B.jumpHeight) : -2; else fall -= 18 * dt;
            var was = transform.position; float deep = Mathf.Clamp01((Land.Water - was.y) / 0.9f);   // wading is slow
            if (!Sitting) body.Move((transform.rotation * move * V.WalkSpeed * (1 - 0.55f * deep) + Vector3.up * fall) * dt);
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
            axe.localPosition = new Vector3(0.36f, -0.34f + Mathf.Sin(bob) * 0.012f, 0.62f);
            axe.localRotation = Quaternion.Euler(-12 + 75 * Mathf.Sin(swing * Mathf.PI), -18, 6);
            axe.localPosition += Vector3.down * (0.8f * low);   // nobody holds an axe up while sitting by the fire
            waving = Mathf.Max(0, waving - dt); float up = Mathf.SmoothStep(0, 1, Mathf.Min(waving, 1.4f - waving) * 5);
            if (palm == null && waving + stroking > 0) { palm = Art.Person("palm", "", n => n, cam.transform, Vector3.zero); palm.localScale = new Vector3(0.9f, 1.15f, 0.9f); Unmirrored(palm); }
            if (palm != null) palm.gameObject.SetActive(waving + stroking > 0);
            if (up > 0)
            {
                palm.localPosition = new Vector3(0.36f, -0.95f + 0.5f * up, 0.62f); palm.localRotation = Quaternion.Euler(0, 0, 20 * up * Mathf.Sin(waving * 13)) * Quaternion.LookRotation(Vector3.left, Vector3.down);
                axe.localPosition += Vector3.down * (0.8f * up);
            }
            if (stroking > 0)
            {
                stroking = Mathf.Max(0, stroking - dt); float reach = Mathf.SmoothStep(0, 1, Mathf.Min(stroking, 1.8f - stroking) * 3), sweep = Mathf.Sin(stroking * 7);
                // the elbow stays below the picture, the hand lies where the shoulder of the animal is seen
                if (stroked != null) back = cam.transform.InverseTransformPoint(stroked.position + Vector3.up * high).normalized; var elbow = new Vector3(0.3f, -0.5f, 0.26f);
                var way = Vector3.Lerp(new Vector3(0.1f, -0.5f, 0.5f), back * 0.64f + new Vector3(0.05f + 0.05f * sweep, 0.02f * Mathf.Abs(sweep) - 0.05f, 0), reach) - elbow; float far = way.magnitude; way /= far;
                palm.localPosition = elbow + way * (far - 0.42f); palm.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.left, way), -way);
                axe.localPosition += Vector3.down * (0.8f * reach);
            }
            ShowPile();
            Freeze(dt);
        }

        void Work(float dt, bool use, bool help)
        {
            placeWait -= dt;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (Physics.Raycast(ray, out var hit, V.B.useReach, ~0, QueryTriggerInteraction.Collide) && hit.collider.GetComponentInParent<IUse>() is IUse target && target.Prompt is string words)
            {
                prompt = words;
                if (use) target.Use(dt);
                if (help) target.Help(dt);
                return;
            }
            var site = Aim(ray, out int slot);
            if (site == null) return;
            var item = site.plan.slots[slot].item;
            bool have = V.carry[(int)item] > 0;
            prompt = have ? T("Set: {0} · {1}", Names.Of(item), T(site.plan.phases[site.Phase])) : T("{0} needs: {1}", T(site.plan.name), Names.Of(item));
            Game.I.Highlight(site, slot);
            if (!have || !use || placeWait > 0) return;
            placeWait = 0.22f;
            V.Place(site, slot, V.me);
            Sfx.Play(Names.Sound(item));
            Swing(0.6f);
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
                    float score = off + along * 0.15f + (V.carry[(int)part.item] > 0 ? 0 : 5);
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
