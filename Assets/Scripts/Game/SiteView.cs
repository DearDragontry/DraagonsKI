using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>Shows one building: placed parts solid, open parts of the current phase as a glowing plan.</summary>
    public class SiteView : MonoBehaviour
    {
        public Site site;
        readonly Dictionary<int, GameObject> ghosts = new Dictionary<int, GameObject>();
        int ghostPhase = -1;
        Light window;

        public static SiteView Create(Transform parent, Site s)
        {
            var v = new GameObject(s.plan.name).AddComponent<SiteView>();
            v.transform.SetParent(parent, false);
            v.transform.SetPositionAndRotation(s.plan.pos, Quaternion.Euler(0, s.plan.yaw, 0));
            v.site = s;
            for (int i = 0; i < s.done.Length; i++) if (s.done[i]) v.Solid(i);
            v.Refresh();
            return v;
        }

        GameObject Solid(int i)
        {
            var p = site.plan.slots[i];
            var go = Art.Make(p.model, transform, p.pos, p.rot, p.scale);
            go.AddComponent<BoxCollider>();   // passt sich der Form des Teils an
            return go;
        }

        public void Placed(int i)
        {
            Pop.Play(Solid(i));
            Fx.Snap(site.ToWorld(site.plan.slots[i].Center));
            Refresh();
        }

        public void Refresh()
        {
            bool active = Game.I.V.Active(site);
            int phase = active ? site.Phase : -1;
            if (phase != ghostPhase)
            {
                foreach (var g in ghosts.Values) Destroy(g);
                ghosts.Clear();
                ghostPhase = phase;
                for (int i = 0; active && i < site.done.Length; i++)
                    if (site.IsOpen(i)) { var p = site.plan.slots[i]; ghosts[i] = Art.Make(p.model, transform, p.pos, p.rot, p.scale * 0.98f, true); }
            }
            else
            {
                var gone = new List<int>();
                foreach (int i in ghosts.Keys) if (site.done[i]) gone.Add(i);
                foreach (int i in gone) { Destroy(ghosts[i]); ghosts.Remove(i); }
            }
            if (site.Complete && window == null && site.plan.villagers > 0) MoveIn();
        }

        /// <summary>A finished home: warm light at night and smoke from the hearth.</summary>
        void MoveIn()
        {
            window = World.PointLight(transform, new Vector3(0, 2.2f, 0), 9);
            Fx.I.chimneys.Add(transform.position + Vector3.up * (site.plan.epoch == 0 ? 3.4f : 4.8f));
        }

        void Update() { if (window != null) window.intensity = Game.I.world.Night * 15; }
    }
}
