using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>
    /// The talk of the village. It lets villagers have wishes and give them up, notices when a player has kept a promise, and has them greet, warn and
    /// admire each player by name. Runs on the host only, the others hear what is said.
    /// </summary>
    public class Chatter : MonoBehaviour
    {
        const float Step = 0.5f;
        readonly System.Random luck = new System.Random(); readonly Dictionary<(int, int), float> greeted = new Dictionary<(int, int), float>();
        float wait, hush, gossip = 12;
        static Village V => Game.I.V;

        void Update()
        {
            if (Game.I.hud.Title || V.Guest || Time.timeScale == 0 || (wait -= Time.deltaTime) > 0) return;
            wait = Step; hush -= Step; if ((gossip -= Step) <= 0) { gossip = luck.Next(14, 34); Neighbours(); }
            foreach (var v in Game.I.villagers)
            {
                var p = v.person; v.quiet -= Step; p.left -= Step;
                if (p.wish == Wish.None) { if (p.left <= 0) { var op = Folk.Think(V, p, luck, Game.I.world.Night); if (op != null) V.Do(op.Value); else p.left = luck.Next(15, 40); } }
                else if (p.left <= 0) { V.Do(new Op { what = Deed.Fade, who = -1, a = p.n }); Say(v, Talk.Sulk, -1); }
                else Promise(v, p);
                if (hush <= 0 && v.quiet <= 0) Remark(v, p);
            }
        }

        /// <summary>Two villagers near a player get talking, about the village, the weather or the player.</summary>
        void Neighbours()
        {
            foreach (var a in Game.I.villagers)
            {
                if (!a.Idle || Game.I.Nearest(a.transform.position, out float far) is not Someone who || far > 16) continue;
                var b = Game.I.villagers.Find(v => v != a && v.Idle && (v.transform.position - a.transform.position).magnitude < 11); if (b == null) continue;
                int from = Rain.Now > 0.3f ? luck.Next(2) : Game.I.world.Night > 0.6f ? 2 : luck.Next(2, Talk.Gossip.Length / 2); a.Meet(b, Talk.Gossip[from * 2], Talk.Gossip[from * 2 + 1], who.hero); return;
            }
        }

        /// <summary>Is a player keeping company by the fire, or have they shown the place?</summary>
        void Promise(Villager v, Person p)
        {
            var who = Game.I.Nearest(v.transform.position, out float far); if (who == null) return;
            if (p.wish == Wish.Fire && v.Sitting && who.at.magnitude < 5) { if (++p.have > 16) V.Do(new Op { what = Deed.Grant, who = who.hero, a = p.n }); }
            if (p.wish != Wish.Walk || v.follow < 0) return;
            var place = Folk.Places[p.thing].at; place.y = v.transform.position.y;
            if ((place - v.transform.position).magnitude < 13) { V.Do(new Op { what = Deed.Grant, who = v.follow, a = p.n }); v.follow = -1; }
        }

        /// <summary>A word in passing. What it is about depends on the player and on what is going on.</summary>
        void Remark(Villager v, Person p)
        {
            var who = Game.I.Nearest(v.transform.position, out float far); if (who == null || far > 5.5f) return;
            greeted.TryGetValue((p.n, who.hero), out float last); bool known = last > 0 && Time.time - last < 150;
            string[] from = null; var hero = V.heroes[who.hero];
            if (who.cold > 0.65f) from = Talk.Cold;
            else if (!known) { from = p.Bond(who.hero) >= 2 ? Talk.Friend : Rain.Now > 0.5f ? Talk.Rain : Game.I.world.Night > 0.6f ? Talk.Night : Talk.Hello; greeted[(p.n, who.hero)] = Time.time; V.Do(new Op { what = Deed.Greet, who = who.hero, a = p.n }); }
            else if (luck.Next(12) > 0) return;
            else if (Game.I.players.Exists(o => o != who && (o.at - who.at).magnitude < 6)) from = Talk.Two;
            else if (hero.Carried >= V.CapacityOf(hero) - 1) from = Talk.Heavy;
            else if (Rain.Now > 0.5f) from = Talk.Rain;
            else if (Game.I.world.Night > 0.6f) from = Talk.Night;
            if (from != null) Say(v, from, who.hero);
        }

        /// <summary>Somebody waves: one of those who see it calls a greeting.</summary>
        public void Waved(Someone one) => Near(one.at, 12, Game.I.world.Night > 0.6f ? Talk.Night : Talk.Hello, one.hero);

        /// <summary>Somebody near a place says something about it.</summary>
        public void Near(Vector3 at, float reach, string[] from, int hero = -1)
        {
            if (V.Guest || hush > 0) return;
            Villager best = null; float least = reach;
            foreach (var v in Game.I.villagers) { float d = (v.transform.position - at).magnitude; if (d < least && v.quiet <= 0) { least = d; best = v; } }
            if (best != null) Say(best, from, hero);
        }

        /// <summary>Lets a villager say one of these lines, for all to hear.</summary>
        public void Say(Villager v, string[] from, int hero)
        {
            v.quiet = 25; hush = 3.5f;
            V.Do(new Op { what = Deed.Say, who = -1, a = v.person.n, b = hero, text = from[luck.Next(from.Length)] });
        }
    }
}
