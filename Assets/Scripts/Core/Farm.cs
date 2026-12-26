using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>
    /// Bread. Wheat ripens on finished fields, whoever reaps it brings the grain to an oven, the loaves go to the store of the village, and everybody
    /// eats one a day. Nobody starves: who has eaten works faster and is happier.
    /// </summary>
    public partial class Village
    {
        /// <summary>Loaves in the store.</summary>
        public int Bread { get; private set; }

        static bool Is(Site s, string kind) => s != null && s.Complete && s.plan.id == kind;
        /// <summary>Grain that can be reaped on a field right now.</summary>
        public int Ripe(Site s) => !Is(s, "field") || s.grown < 1 ? 0 : s.grain > 0 ? s.grain : B.fieldGrain;
        /// <summary>Grain that still fits into an oven.</summary>
        public int OvenRoom(Site s) => Is(s, "oven") ? B.ovenGrain - s.grain : 0;
        public bool Farms => Count("field") > 0 && Count("oven") > 0;
        /// <summary>The nearest site that has some of what is asked for, or null.</summary>
        public Site Nearest(Func<Site, int> has, Vector3 from)
        {
            Site best = null; float least = float.MaxValue;
            foreach (var s in sites) { if (has(s) <= 0) continue; float d = (s.plan.pos - from).sqrMagnitude; if (d < least) { least = d; best = s; } }
            return best;
        }

        /// <summary>Reaps up to n grain, a player only as much as they can carry.</summary>
        public bool Reap(Site field, int n, int who = -1) => Do(new Op { what = Deed.Reap, who = who, a = field.id, b = n });
        /// <summary>Puts up to n grain into an oven, a player only what they carry.</summary>
        public bool Stoke(Site oven, int n, int who = -1) => Do(new Op { what = Deed.Stoke, who = who, a = oven.id, b = n });

        /// <summary>Lets wheat grow, bread bake and hunger come. Everybody reckons along, only the host decides that a loaf is ready or eaten.</summary>
        public void Farm(float dt)
        {
            foreach (var s in sites)
            {
                if (Is(s, "field")) s.grown = Mathf.Min(1, s.grown + dt / B.fieldSeconds);
                if (!Is(s, "oven") || s.grain < B.loafGrain) continue;
                s.baked = Mathf.Min(1, s.baked + dt / B.bakeSeconds);
                if (s.baked >= 1 && !Guest) (ready ??= new List<int>()).Add(s.id);
            }
            if (ready != null) { foreach (int id in ready) Do(new Op { what = Deed.Bake, who = -1, a = id }); ready.Clear(); }
            Person hungry = null; foreach (var p in folk) { p.full = Mathf.Max(0, p.full - dt); if (p.full <= 0) hungry ??= p; }
            if (Bread > 0 && hungry != null && !Guest) Do(new Op { what = Deed.Eat, who = -1, a = hungry.n });
        }
        List<int> ready;

        bool RunFarm(Op op, Hero hero)
        {
            if (op.what == Deed.Eat)
            {
                var p = Who(op.a); if (p == null || Bread <= 0) return false;
                Bread--; p.full = B.mealSeconds * (Count("smokehouse") > 0 ? B.smokedMeal : 1); p.mood = Mathf.Min(1, p.mood + B.moodMeal * (Count("bath") > 0 ? B.bathMood : 1)); return true;
            }
            var s = Find(op.a); int grain = (int)Item.Grain;
            switch (op.what)
            {
                case Deed.Reap:
                    if (Guest && Is(s, "field")) s.grown = 1;   // the host has seen that it is ripe
                    int cut = Mathf.Min(op.b, Ripe(s)); if (hero != null) cut = Mathf.Min(cut, CapacityOf(hero) - hero.Carried);
                    if (cut <= 0) return false;
                    if (hero != null) hero.carry[grain] += cut;
                    s.grain = Ripe(s) - cut; if (s.grain == 0) s.grown = 0;
                    return true;
                case Deed.Stoke:
                    int put = Mathf.Min(op.b, OvenRoom(s)); if (hero != null) put = Mathf.Min(put, hero.carry[grain]);
                    if (put <= 0) return false;
                    if (hero != null) hero.carry[grain] -= put;
                    s.grain += put;
                    return true;
                case Deed.Bake:
                    if (!Is(s, "oven") || s.grain < B.loafGrain) return false;
                    s.grain -= B.loafGrain; s.baked = 0; Bread += 1 + (Count("mill") > 0 ? B.millBread - 1 : 0) + (Count("postmill") > 0 ? B.millBread - 1 : 0);
                    return true;
            }
            return false;
        }
    }
}
