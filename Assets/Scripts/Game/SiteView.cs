using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>Shows one building: placed parts solid, open parts of the current phase as a glowing plan.</summary>
    public class SiteView : MonoBehaviour
    {
        public Site site;
        readonly Dictionary<int, GameObject> ghosts = new Dictionary<int, GameObject>();
        int ghostPhase = -1; GameObject plans;
        Light[] hearths;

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
            if (site.Complete && hearths == null && site.plan.villagers > 0) MoveIn();
        }

        /// <summary>A finished home: warm light at night and smoke from the hearth.</summary>
        void MoveIn()
        {
            bool hut = site.plan.epoch == 0; float back = 0.6f - site.plan.half.y;
            hearths = new Light[hut ? 1 : Mathf.CeilToInt(-back / 3)];   // one every 6 m, the first behind the open gable
            for (int i = 0; i < hearths.Length; i++) hearths[i] = World.PointLight(transform, hut ? new Vector3(0, 2.2f, 0) : new Vector3(0.4f, 2.1f, back + 1.5f + i * 6), hut ? 9 : 5.5f);
            Game.I.world.Floor(site.plan);
            Fx.I.chimneys.Add(transform.position + Vector3.up * (site.plan.epoch == 0 ? 3.4f : 4.8f));
        }

        void Update()
        {
            if (plans != null) plans.SetActive(!Game.I.hud.Title || Game.I.V.Epoch == 0);   // the title shows what stands, only an empty meadow shows the plan
            if (hearths != null) foreach (var l in hearths) l.intensity = Game.I.world.Night * (hearths.Length > 1 ? 10 : 12);
        }
    }
}
