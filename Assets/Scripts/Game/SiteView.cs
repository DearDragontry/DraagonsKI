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
        Light window; ParticleSystem smoke;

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
            window = World.PointLight(transform, new Vector3(0, 1.6f, 0), 9);
            smoke = new GameObject("Rauch").AddComponent<ParticleSystem>();
            smoke.transform.SetParent(transform, false);
            smoke.transform.localPosition = new Vector3(0, site.plan.epoch == 0 ? 3.4f : 4.8f, 0);
            smoke.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var main = smoke.main; main.startLifetime = 5; main.startSpeed = 0.8f; main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f); main.maxParticles = 24; main.startRotation = new ParticleSystem.MinMaxCurve(0, 6);
            var em = smoke.emission; em.rateOverTime = 2.5f;
            var shape = smoke.shape; shape.angle = 6; shape.radius = 0.1f;
            var size = smoke.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(0.6f, 1.4f), new Keyframe(1, 0)));
            var wind = smoke.forceOverLifetime; wind.enabled = true; wind.x = 0.12f;
            var r = smoke.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); r.sharedMaterial = Art.Mat("white");
        }

        void Update() { if (window != null) window.intensity = Game.I.world.Night * 9; }
    }
}
