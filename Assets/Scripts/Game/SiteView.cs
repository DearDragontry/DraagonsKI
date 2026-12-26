using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>The way up a tower or onto a platform, and down again.</summary>
    public class Climb : MonoBehaviour, IUse
    {
        public Site site; public Vector3 top; public float yaw;
        bool Up => transform.InverseTransformPoint(Game.I.player.transform.position).y > top.y - 1;
        public string Prompt => Options.Hint(Act.Use, Up ? Lang.T("Climb down") : Lang.T("Climb up"));
        public void Use(float dt)
        {
            if (Time.time < wait) return;
            wait = Time.time + 0.5f; Sfx.Play("wood");
            if (Up) Game.I.player.Teleport(site.plan.Door() + Vector3.up * 0.1f, transform.eulerAngles.y); else Game.I.player.Teleport(transform.TransformPoint(top), transform.eulerAngles.y + yaw);
        }
        float wait;
        public void Help(float dt) { }
    }

    /// <summary>Shows one building: placed parts solid, open parts of the current phase as a glowing plan.</summary>
    public class SiteView : MonoBehaviour
    {
        public Site site;
        readonly Dictionary<int, GameObject> ghosts = new Dictionary<int, GameObject>();
        int ghostPhase = -1; GameObject plans, wheel, sails; bool furnished, home; GameObject[] solid; readonly List<Vector3> smokes = new List<Vector3>();
        Light[] hearths; float glow;   // brightness of the lights at night

        /// <summary>Light at night and smoke of the houses since the lake village, in their own measure.</summary>
        static readonly Dictionary<string, (float power, float range, Vector3[] lights, Vector3[] smokes)> Fires = new Dictionary<string, (float, float, Vector3[], Vector3[])>
        {
            ["pile"] = (4, 6, new[] { V(0, 2.6f, 2.4f) }, new[] { V(0, 5.4f, 0) }),
            ["smokehouse"] = (1.5f, 4, new[] { V(0, 0.7f, 0.7f) }, new[] { V(0, 3.2f, 0) }),
            ["stall"] = (9, 8, new[] { V(0, 1.5f, 2.6f) }, new[] { V(0, 4.8f, 2.6f) }),
            ["foundry"] = (6, 7, new[] { V(-0.2f, 1, 0.4f) }, new[] { V(0, 4.5f, -0.9f) }),
            ["loghouse"] = (3, 5, new[] { V(0, 1.9f, 4.6f) }, new[] { V(0, 5, 0) }),
            ["smithy"] = (6, 7, new[] { V(-1.3f, 1.6f, -1), V(1.65f, 0.8f, 3.2f) }, new[] { V(-1.3f, 4.8f, -1.8f), V(1.65f, 1.55f, 2.3f) }),
            ["striphouse"] = (3, 6, new[] { V(0, 1.9f, 5.6f) }, new[] { V(0, 5.1f, 0) }),
            ["villa"] = (4, 6, new[] { V(-1, 2.6f, 2.4f), V(1, 2.6f, 2.4f) }, new Vector3[0]),
            ["bath"] = (1.5f, 4, new[] { V(2.2f, 0.6f, -3.8f) }, new[] { V(2.2f, 5.05f, -2.45f) }),
            ["watchtower"] = (5, 9, new[] { V(3.55f, 7.1f, 3.55f) }, new Vector3[0]),
            ["motte"] = (4, 6, new[] { V(-1.4f, 1.9f, 7.2f), V(1.4f, 1.9f, 7.2f) }, new Vector3[0]),
            ["church"] = (3, 5, new[] { V(-0.95f, 2.3f, 4.3f) }, new Vector3[0]),
            ["pithouse"] = (3, 5, new[] { V(0, 1.4f, 2.4f) }, new[] { V(0, 2.9f, 0) }),
            ["townhall"] = (8, 8, new[] { V(-1.15f, 2.2f, 2.6f), V(1.15f, 2.2f, 2.6f) }, new Vector3[0]),
            ["printing"] = (3, 5, new[] { V(-0.62f, 2.3f, 3.5f) }, new[] { V(1.35f, 9.35f, -1.6f) }),
            ["stonechurch"] = (3, 5, new[] { V(-1.75f, 2.3f, 7.9f), V(1.75f, 2.3f, 7.9f) }, new Vector3[0]),
            ["barrow"] = (3, 5, new[] { V(-2, 1.9f, 4.9f), V(2, 1.9f, 4.9f) }, new Vector3[0])
        };
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public static SiteView Create(Transform parent, Site s)
        {
            var v = new GameObject(s.plan.name).AddComponent<SiteView>();
            v.transform.SetParent(parent, false);
            v.transform.SetPositionAndRotation(s.plan.pos + Vector3.up * (!s.plan.Road ? 0 : s.id % 4 * 0.007f + (s.plan.id == "planks" ? 0.035f : 0)), Quaternion.Euler(0, s.plan.yaw, 0));
            v.site = s; v.solid = new GameObject[s.done.Length];
            for (int i = 0; i < s.done.Length; i++) if (s.done[i]) v.Solid(i);
            v.Refresh();
            return v;
        }

        GameObject Solid(int i)
        {
            var p = site.plan.slots[i];
            var go = Art.Make(p.model, transform, p.pos, p.rot, p.scale);
            go.AddComponent<BoxCollider>().isTrigger = p.model == "wheat";   // passt sich der Form des Teils an, und durch Weizen kann man gehen
            if (site.plan.deck <= 0 && site.plan.id != "field") Game.I.world.Stand(go.transform);
            return solid[i] = go;
        }

        public void Placed(int i)
        {
            Pop.Play(Solid(i));
            Fx.Snap(site.ToWorld(site.plan.slots[i].Center));
            Refresh();
        }

        public void Refresh()
        {
            const bool active = true;
            if (plans == null) { plans = new GameObject("Geplant"); plans.transform.SetParent(transform, false); }
            int phase = active ? site.Phase : -1;
            if (phase != ghostPhase)
            {
                foreach (var g in ghosts.Values) Destroy(g);
                ghosts.Clear();
                ghostPhase = phase;
                for (int i = 0; active && i < site.done.Length; i++)
                    if (site.IsOpen(i)) { var p = site.plan.slots[i]; ghosts[i] = Art.Make(p.model, plans.transform, p.pos, p.rot, p.scale * 0.98f, true); }
            }
            else
            {
                var gone = new List<int>();
                foreach (int i in ghosts.Keys) if (site.done[i]) gone.Add(i);
                foreach (int i in gone) { Destroy(ghosts[i]); ghosts.Remove(i); }
            }
            int covered = System.Array.FindIndex(site.plan.phases, x => x.StartsWith("Wattle")), coat = System.Array.FindIndex(site.plan.phases, x => x is "Clay daub" or "White plaster");
            if (site.Complete && covered >= 0 && coat > covered) for (int i = 0; i < solid.Length; i++) if (site.plan.slots[i].phase == covered) solid[i].GetComponent<Renderer>().enabled = false;   // nobody sees the rods in the clay again
            if (site.Complete && hearths == null && site.plan.Open) MoveIn();
            if (site.Complete && !home && Plans.Find(site.plan.id + "+1") != null) { home = true; Loft.Create(gameObject, site); }
            if (site.Complete && !furnished && !site.plan.Open && site.plan.on == null && site.plan.id is not ("wall" or "gate" or "fence" or "path" or "planks" or "banner" or "pots" or "market" or "mudwall" or "ring")) Furnish();
        }

        /// <summary>What stands in and around a finished building that is no plain home.</summary>
        void Furnish()
        {
            furnished = true; if (site.plan.id is not ("torch" or "tower" or "bench" or "bridge" or "footbridge" or "field" or "jetty")) { var inside = Art.Make("d_" + site.plan.id, transform, Vector3.zero); if (site.plan.id == "pen") Block(inside, new Vector3(2.35f, 0.21f, 1.35f), new Vector3(1.5f, 0.42f, 0.7f)); else Art.Firm(inside); }   // the gate of the pen lets through
            void Smoke(float x, float y, float z) { smokes.Add(transform.TransformPoint(x, y, z)); Fx.I.chimneys.Add(smokes[^1]); }
            void Lights(float power, float range, params Vector3[] at) { glow = power; hearths = System.Array.ConvertAll(at, p => World.PointLight(transform, p, range)); }
            void Way(float x, float y, float z, float yaw, Vector3 size) { var way = gameObject.AddComponent<BoxCollider>(); way.isTrigger = true; way.size = size; way.center = Vector3.up * size.y / 2; var c = gameObject.AddComponent<Climb>(); c.site = site; c.top = new Vector3(x, y, z); c.yaw = yaw; }
            if (Fires.TryGetValue(site.plan.id, out var fire)) { Lights(fire.power, fire.range, fire.lights); foreach (var s in fire.smokes) Smoke(s.x, s.y, s.z); }
            switch (site.plan.id)
            {
                case "field": Crop.Create(gameObject, site, System.Linq.Enumerable.Where(solid, g => g.name == "wheat")); break;
                case "oven": Bakery.Create(gameObject, site); float a = 5 * Mathf.PI * 2 / 7; Smoke(0, 1.5f, 0); Lights(0.8f, 3.5f, new Vector3(Mathf.Cos(a) * 1.35f, 0.6f, Mathf.Sin(a) * 1.35f)); break;   // the glow in front of the mouth
                case "workshop": Smoke(1.25f, 2.1f, 2.2f); Lights(1.5f, 4, new Vector3(1.25f, 0.6f, 3.7f)); break;
                case "hall": Smoke(0, 5.4f, 0); Lights(9, 8, new Vector3(0, 1.5f, 0.05f)); hearths[0].shadows = LightShadows.Soft; break;   // the walls hold it back
                case "timber": Smoke(3.48f, 6.9f, 1.46f); Lights(4, 6, new Vector3(-4.17f, 2.3f, 3.75f), new Vector3(-0.02f, 2.3f, 3.75f), new Vector3(5.4f, 2.6f, -0.9f)); break;
                case "bench": gameObject.AddComponent<Seat>().first = 10 + site.id * 2; break;
                case "torch": Lights(5, 7, new Vector3(0, 2.1f, 0)); break;
                case "tower": Way(0, 6.4f, 0, 180, new Vector3(3.4f, 3, 3.4f)); break;
                case "watchtower": Way(0, 5.75f, 2.4f, 0, new Vector3(4.6f, 3, 4.6f)); break;
                case "motte": Way(0, 7.75f, 2.05f, 0, new Vector3(8, 3, 13)); break;
                case "pile": Way(0.9f, 1.4f, 3, 0, new Vector3(4.6f, 2, 8)); break;
                case "postmill":
                    sails = new GameObject("Windmühlenflügel"); sails.transform.SetParent(transform, false); sails.transform.localPosition = Plans.Sails;
                    for (int i = 0; i < solid.Length; i++) if (site.plan.slots[i].phase == 6) { solid[i].transform.SetParent(sails.transform, true); solid[i].GetComponent<Collider>().enabled = false; }   // they pass close over the ground
                    break;
                case "mill":
                    wheel = new GameObject("Mühlrad"); wheel.transform.SetParent(transform, false); wheel.transform.localPosition = Plans.MillAxle;
                    for (int i = 0; i < solid.Length; i++) if (site.plan.slots[i].phase == 4) solid[i].transform.SetParent(wheel.transform, true);
                    Fx.I.mills.Add(transform); Game.I.world.Foam(transform.TransformPoint(Plans.MillAxle), 0.9f);
                    break;
                case "bridge" or "footbridge" or "jetty": foreach (var pile in site.plan.slots) if (pile.phase == 0) Game.I.world.Foam(site.ToWorld(pile.Center), 0.12f); break;
                case "pen": Game.I.world.Fold(transform.TransformPoint(-0.8f, 0, 1.2f)); break;
            }
        }

        static void Block(GameObject go, Vector3 center, Vector3 size) { var c = go.AddComponent<BoxCollider>(); c.center = center; c.size = size; }

        /// <summary>A finished home: warm light at night and smoke from the hearth.</summary>
        void MoveIn()
        {
            bool hut = site.plan.epoch == 0; float back = 0.6f - site.plan.half.y;
            glow = hut || -back <= 3 ? 12 : 10; hearths = new Light[hut ? 1 : Mathf.CeilToInt(-back / 3)];   // one every 6 m, the first behind the open gable
            for (int i = 0; i < hearths.Length; i++) hearths[i] = World.PointLight(transform, hut ? new Vector3(0, 2.2f, 0) : new Vector3(0.4f, 2.1f, back + 1.5f + i * 6), hut ? 9 : 5.5f);
            Game.I.world.Floor(site.plan);
            if (hut) { Art.Make("d_hut", transform, Vector3.zero); Art.Make("d_basket", transform, new Vector3(-1.75f, 0, 2.35f)); }
            else
            {
                var gable = Art.Make("d_home", transform, new Vector3(0, 0, back));   // the hide in the door lets through
                Block(gable, new Vector3(-1.65f, 0.26f, -0.42f), new Vector3(1.7f, 0.52f, 0.32f)); Block(gable, new Vector3(2.3f, 0.4f, -0.62f), new Vector3(1.1f, 0.8f, 0.5f));   // log and firewood
                for (float z = back + 1.5f; z < -back; z += 3) Art.Firm(Art.Make("d_bay", transform, new Vector3(0, 0, z)));
                for (int i = 0; i < 2; i++) Art.Make("d_basket", transform, new Vector3(-0.95f + i * 0.5f, 0, back - 0.5f - i * 0.45f), i * 100, 1 - i * 0.25f);
            }
            smokes.Add(transform.position + Vector3.up * (hut ? 3.4f : 4.8f)); Fx.I.chimneys.Add(smokes[^1]);
        }

        /// <summary>1 or -1: the side of a mill along its z to which the river flows, always towards the lake in the south.</summary>
        public static float Downstream(Transform mill) => mill.forward.z > 0 ? -1 : 1;

        void Update()
        {
            if (plans != null) plans.SetActive(!Game.I.hud.Title || Game.I.V.Epoch == 0);   // the title shows what stands, only an empty meadow shows the plan
            if (wheel != null) wheel.transform.localRotation = Quaternion.Euler(Time.time * -24 * Downstream(transform) % 360, 0, 0);
            if (sails != null) sails.transform.localRotation = Quaternion.Euler(0, 0, Time.time * 22 % 360);
            if (hearths == null) return;
            // far away nobody sees the light on the walls, and every light costs
            bool near = (Game.I.player.cam.transform.position - transform.position).sqrMagnitude < 70 * 70; float flicker = site.plan.id == "torch" ? 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 6, site.id * 3.7f) : 1;
            foreach (var l in hearths) { l.enabled = near && Game.I.world.Night > 0.01f; l.intensity = Game.I.world.Night * glow * flicker; }
        }

        void OnDestroy() { if (Fx.I != null) { foreach (var s in smokes) Fx.I.chimneys.Remove(s); Fx.I.mills.Remove(transform); } }
    }
}
