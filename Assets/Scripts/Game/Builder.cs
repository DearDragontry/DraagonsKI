using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static Villages.Lang;

namespace Villages
{
    /// <summary>Choosing a place: the planned building follows the eyes of the player, turns with the mouse wheel and says why it does not fit.</summary>
    public class Builder : MonoBehaviour
    {
        const float Reach = 28, Turn = 5, Fine = 1;
        Plan kind, plan; bool razing; float yaw; GameObject ghost; Site aimed; readonly List<Renderer> marked = new List<Renderer>(); float ready;
        static Village V => Game.I.V;
        static Material good, bad;

        /// <summary>True while the player looks for a place or for a building to take down. Then the mouse buttons mean yes and no.</summary>
        public bool Busy => kind != null || razing;

        /// <summary>Starts with a building of the catalogue.</summary>
        public void Begin(Plan what)
        {
            Stop(); kind = plan = what; ready = Time.unscaledTime + 0.3f; yaw = Mathf.Round((Game.I.player.transform.eulerAngles.y + (what.villagers > 0 ? 180 : 0)) / Turn) * Turn;
            Preview();
        }

        void Preview()
        {
            if (ghost != null) Destroy(ghost);
            ghost = new GameObject("Vorschau");
            foreach (var s in plan.slots) Art.Make(s.model, ghost.transform, s.pos, s.rot, s.scale, true);
            foreach (var r in ghost.GetComponentsInChildren<Renderer>()) r.gameObject.layer = Lake.Tufts;   // not in the mirror
        }

        /// <summary>Starts choosing a building to take down.</summary>
        public void Raze() { Stop(); razing = true; ready = Time.unscaledTime + 0.3f; }

        public void Stop() { if (ghost != null) Destroy(ghost); kind = plan = null; razing = false; Mark(null); }

        /// <summary>Called by the player each frame instead of working.</summary>
        public string Tick(Transform eye)
        {
            var mouse = Mouse.current; bool yes = Time.unscaledTime > ready && Options.Pressed(Act.Use), no = Time.unscaledTime > ready && Options.Pressed(Act.Help);
            if (no) { Stop(); Sfx.Play("soft"); return null; }
            string stop = "[" + Options.KeyName(Act.Help) + "] " + T("Cancel");
            if (razing) return TakeDown(eye, yes, stop);
            float wheel = mouse?.scroll.ReadValue().y ?? 0;
            if (Mathf.Abs(wheel) > 0.01f) yaw += Mathf.Sign(wheel) * (Keyboard.current?.shiftKey.isPressed == true ? Fine : Turn); if (Options.Pressed(Act.Turn)) yaw += 45;
            var before = plan.slots; plan = V.Snap(kind.At(Spot(eye), yaw)); if (plan.slots != before) Preview();   // bridges and fences fit their length to the place
            string why = V.Refuses(plan);
            ghost.transform.SetPositionAndRotation(plan.pos, Quaternion.Euler(0, plan.yaw, 0));
            Paint(ghost.GetComponentsInChildren<Renderer>(), why == null);
            if (yes)
            {
                if (why != null) Sfx.Play("soft");
                else
                {
                    V.Found(plan.id, plan.pos, plan.yaw, V.me, plan.cut); Sfx.Play("wood");
                    if (kind.villagers > 0 || kind.group == "Meeting places" || kind.group == "Work and food" || kind.deck > 0) { Stop(); return null; }   // rows of stakes and little things go on
                }
            }
            return T(kind.name) + (plan.cut > 0 ? " · " + T("{0} m long", Number(plan.cut / 100f, "0.#")) : "") + "\n" + (why != null ? T(why) : "[" + Options.KeyName(Act.Use) + "] " + T("Build here")) + " · [" + T("Mouse wheel") + "] " + Options.Hint(Act.Turn, T("Turn")) + " " + Mathf.RoundToInt(Mathf.Repeat(yaw, 360)) + "° · [Shift] " + T("finer") + " · " + stop;
        }

        /// <summary>Where the eyes meet the ground, not further than one can judge.</summary>
        static Vector3 Spot(Transform eye)
        {
            Vector3 p = eye.position, d = eye.forward, last = p;
            for (float t = 1; t < Reach; t += 0.25f) { last = p + d * t; if (last.y < Game.I.world.Seen(last.x, last.z)) break; }
            last.y = 0; return last;
        }

        /// <summary>One frame of looking for a building to take down, and the blow itself when the player says yes.</summary>
        public string TakeDown(Transform eye, bool yes, string stop)
        {
            var at = Spot(eye); Site best = null; float least = 2.5f;
            foreach (var s in V.sites)
            {
                if (s.plan.group == null) continue;
                var l = Quaternion.Euler(0, -s.plan.yaw, 0) * (at - s.plan.pos); float d = new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - s.plan.half.x), Mathf.Max(0, Mathf.Abs(l.z) - s.plan.half.y)).magnitude;
                if (Physics.Raycast(eye.position, eye.forward, out var hit, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<SiteView>() is SiteView view && view.site == s) d = -1;
                if (d < least) { least = d; best = s; }
            }
            Mark(best);
            if (best == null) return T("Look at the building you want to take down") + " · " + stop;
            if (!V.CanRaze(best)) return T("{0}: people live here", T(best.plan.name)) + " · " + stop;
            if (yes) { Fx.Finished(best.plan); Sfx.Play("fall", 0.7f); V.Raze(best); Mark(null); return null; }
            return "[" + Options.KeyName(Act.Use) + "] " + T("Take down: {0}", T(best.plan.name)) + " · " + stop;
        }

        /// <summary>Shows the building that is meant with a red mark in the middle.</summary>
        void Mark(Site s)
        {
            if (s == aimed) return;
            aimed = s; foreach (var r in marked) if (r != null) Destroy(r.gameObject); marked.Clear();
            if (s == null) return;
            for (int i = 0; i < 4; i++)
            {
                var c = s.plan.Corner(i, 0.1f); var post = Art.Make("post", null, c, Quaternion.identity, new Vector3(0.12f, 1.6f, 0.12f), true);
                foreach (var r in post.GetComponentsInChildren<Renderer>()) marked.Add(r);
            }
            Paint(marked, V.CanRaze(s) == false);
        }

        static void Paint(IEnumerable<Renderer> all, bool fits)
        {
            if (good == null)
            {
                good = new Material(Art.Ghost) { name = "passt" }; bad = new Material(Art.Ghost) { name = "passt nicht" };
                bad.color = Color.Lerp(Art.Col("red"), Art.Col("ember"), 0.2f); if (bad.HasProperty("_BaseColor")) { var c = bad.color; c.a = Art.Ghost.GetColor("_BaseColor").a * 1.6f; bad.SetColor("_BaseColor", c); }
            }
            foreach (var r in all) if (r != null && r.sharedMaterial != (fits ? good : bad)) r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, _ => fits ? good : bad);
        }
    }
}
