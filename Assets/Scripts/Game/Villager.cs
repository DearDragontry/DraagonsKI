using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Villages.Lang;

namespace Villages
{
    /// <summary>
    /// A villager who runs one whole chain: gather, process, carry, build. Without a task they stroll. They look at whoever comes close, tell their
    /// wishes to the nearest player and follow whoever shows them the way. The host moves them; for a guest they only copy what the host says.
    /// </summary>
    public class Villager : MonoBehaviour, IUse
    {
        /// <summary>Name, task, mood and wish. Null for people who only stand for a picture.</summary>
        public Person person;
        int job => person?.job ?? -1;
        /// <summary>The player they follow, or -1.</summary>
        public int follow = -1;
        /// <summary>Seconds until they start to talk to a player on their own again.</summary>
        public float quiet;
        bool told = true; float wave, look;
        public float Size { get; private set; }
        public bool Sitting => sit > 0;
        Transform[] limbs, joints; Renderer[] near, far; Renderer body, face, lap; Vector3 at; float posed; bool whole; Transform head; GameObject held; public bool Carries(Renderer r) => held != null && r.transform.IsChildOf(held.transform) || tool != null && r.transform.IsChildOf(tool.transform);
        float swing, own, blow; bool walking;
        Item item; int count;

        const float Neck = 1.36f;
        static Village V => Game.I.V;
        /// <summary>Who sits where on the logs by the fire, two on each.</summary>
        static readonly Dictionary<int, Villager> seats = new Dictionary<int, Villager>();
        int seat = -1; float sit;
        static bool Blocked(Vector3 p) => Plans.FirePlace.Exists(o => o.Covers(p)) || V.sites.Exists(s => s.DoneCount > 0 && s.plan.deck <= 0 && !s.plan.Road && s.plan.id is not ("gate" or "field") && s.plan.Covers(p));
        float Pace => V.VillagerPace * (person == null ? 1 : (1 - V.B.moodPace / 2 + V.B.moodPace * person.mood) * (person.full > 0 ? 1 + V.B.fedPace : 1));

        /// <summary>The villager with number n of the village. The number decides how they look, so everybody is the same again after loading. Players <paramref name="wear"/> a colour of their own.</summary>
        public static Villager Create(Transform parent, Vector3 pos, int n, string wear = null, bool young = false)
        {
            var luck = new System.Random(n * 7919 + 17); string Pick(params string[] from) => from[luck.Next(from.Length)];
            bool woman = n % 2 == 0, old = n % 5 == 3 && !young;
            float size = (woman ? 0.94f : 1) * (old ? 0.96f : 1) * (0.95f + 0.1f * (float)luck.NextDouble()) * (young ? 0.62f : 1);
            string dress = woman ? Pick("v_dress", "v_dress", "v_body") : Pick("v_body", "v_vest"), face = "v_head";
            face += "+" + (woman ? Pick("h_long", "h_bun", "h_braids") : old ? "h_bald" : Pick("h_short", "h_short", "h_long"));
            if (!woman && !young && (old || luck.Next(3) > 0)) face += "+" + (old ? "b_long" : Pick("b_short", "b_short", "b_long"));
            if (!old && luck.Next(3) == 0) face += "+v_band";
            if (luck.Next(4) == 0 || wear != null) dress += "+v_cloak";
            string cloth = Pick("hide", "hide", "daub_linen", "clay_linen", "thatchDark_linen", "reed_linen", "stone_linen", "oak_linen"); cloth = wear ?? cloth; string under = Pick("linen", "linen", "white_linen", "cut_linen", "stoneDark_linen");
            string skin = Pick("skin", "skin", "dusk_plain", "daub_plain"), hair = old ? Pick("stone_hair", "white_hair") : Pick("hair", "hair", "black_hair", "oakDark_hair", "clay_hair", "thatchDark_hair");
            string look = cloth + " " + under + " " + skin + " " + hair; string Tone(string name) => name == "hide" ? cloth : name == "linen" ? under : name == "skin" ? skin : name == "hair" ? hair : name;
            Transform Part(string model, Transform on, Vector3 at) => Art.Person(model, look, Tone, on, at);
            var v = Art.Person(dress, look, Tone, parent, pos, Random.Range(0, 360), size).gameObject.AddComponent<Villager>();
            v.Size = size; v.own = n * 13.7f; v.body = v.GetComponent<Renderer>();
            if (dress.StartsWith("v_dress")) (v.lap = Part(dress.Replace("v_dress", "v_lap"), v.transform, Vector3.zero).GetComponent<Renderer>()).enabled = false;
            Game.I.world.OnGround(v.transform); v.at = v.transform.position;
            v.head = Part(face, v.transform, new Vector3(0, Neck, 0)); if (young) v.head.localScale = Vector3.one * 1.42f; v.face = v.head.GetComponent<Renderer>();
            v.limbs = new Transform[4]; v.joints = new Transform[4]; v.near = new Renderer[8]; v.far = new Renderer[4];
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 * 2 - 1;
                v.limbs[i] = Part(i < 2 ? "v_leg" : "v_arm", v.transform, i < 2 ? new Vector3(side * 0.1f, 0.7f, 0) : new Vector3(side * 0.208f, 1.28f, 0));
                v.joints[i] = Part(i < 2 ? "v_shin" : "v_fore", v.limbs[i], new Vector3(0, i < 2 ? -0.33f : -0.29f, 0));
                v.near[i] = v.limbs[i].GetComponent<Renderer>(); v.near[i + 4] = v.joints[i].GetComponent<Renderer>();
                (v.far[i] = Part(i < 2 ? "v_leg+v_shin@-0.33" : "v_arm+v_fore@-0.29", v.limbs[i], Vector3.zero).GetComponent<Renderer>()).enabled = false;
            }
            return v;
        }

        /// <summary>Random place in the village outside the fire and all buildings.</summary>
        public static Vector3 FreeSpot()
        {
            Vector3 spot;
            // where people live: around the fire, or around one of the buildings
            var s = V.sites.Count > 0 && Random.value < 0.5f ? V.sites[Random.Range(0, V.sites.Count)] : null; var heart = s != null && s.Complete ? s.plan.pos : new Vector3(0, 0, 2); float wide = heart.z == 2 ? 18 : 12;
            for (int i = 0; ; i++) { var c = Random.insideUnitCircle * wide; spot = heart + new Vector3(c.x, 0, c.y); if (V.paths.Open(spot) || i > 60) return spot; }
        }

        void OnEnable() { if (person != null && !V.Guest) StartCoroutine(Live()); }
        /// <summary>Gives the body its person, and with it a life.</summary>
        public Villager Be(Person p)
        {
            person = p;
            var c = gameObject.AddComponent<CapsuleCollider>(); c.isTrigger = true; c.radius = 0.42f; c.height = 1.9f; c.center = new Vector3(0, 0.95f, 0);
            if (isActiveAndEnabled) OnEnable();
            return this;
        }

        /// <summary>Drops whatever they are doing and stands still from now on, for pictures.</summary>
        public void Stay() { StopAllCoroutines(); walking = false; StandUp(); }

        // ---------- talking with the players ----------
        /// <summary>A new wish: they will come and say so.</summary>
        public void Wishes() => told = false;
        Villager mate; float talks;
        /// <summary>True while they stroll about with nothing on their mind.</summary>
        public bool Idle => job < 0 && follow < 0 && told && mate == null && sit == 0 && person.wish == Wish.None;
        /// <summary>Two neighbours walk up to each other for a chat of two lines, the second answers the first.</summary>
        public void Meet(Villager other, string first, string answer, int hero) { mate = other; other.mate = this; StartCoroutine(Chat(other, first, answer, hero)); }
        IEnumerator Chat(Villager other, string first, string answer, int hero)
        {
            for (float t = 0; t < 12 && Flat(other.transform.position - transform.position).magnitude > 1.9f; t += Time.deltaTime) yield return null;
            if (Flat(other.transform.position - transform.position).magnitude < 2.2f)
            {
                yield return new WaitForSeconds(0.6f); Tells(first, hero);
                yield return new WaitForSeconds(4.2f); other.Tells(answer, hero);
                yield return new WaitForSeconds(4);
            }
            mate = other.mate = null;
        }
        void Tells(string text, int hero) { quiet = 25; V.Do(new Op { what = Deed.Say, who = -1, a = person.n, b = hero, text = text }); }
        /// <summary>The hand moves with the words.</summary>
        public void Talks(float seconds) => talks = seconds;
        public void Wave(float seconds = 1.6f) => wave = seconds;
        /// <summary>Somebody has waved: they wave back, each a little later than the other.</summary>
        public void Greeted(Someone one) { if (isActiveAndEnabled && sit == 0 && blow == 0 && one != null) StartCoroutine(Back()); IEnumerator Back() { yield return new WaitForSeconds(Random.Range(0.3f, 1.4f)); Wave(); } }

        public string Prompt
        {
            get
            {
                if (person == null) return null;
                string name = person.Name;
                switch (person.wish)
                {
                    case Wish.Bring: return V.carry[person.thing] > 0 ? Options.Hint(Act.Use, T("Give {0}: {1} ({2} of {3})", name, Names.Of((Item)person.thing), person.have, person.need)) : T("{0} needs: {1} ({2} of {3})", name, Names.Of((Item)person.thing), person.have, person.need);
                    case Wish.Build: return Options.Hint(Act.Use, T("{0} wishes for: {1}. Choose a place", name, T(Plans.Catalog[person.thing].name)));
                    case Wish.Work: return Options.Hint(Act.Use, T("Give {0} the task: {1}", name, T(Hud.Jobs[person.thing].name)));
                    case Wish.Rest: return Options.Hint(Act.Use, T("Let {0} rest", name));
                    case Wish.Walk: return follow == V.me ? T("{0} follows you to {1}", name, T(Folk.Places[person.thing].name)) + " · " + Options.Hint(Act.Map, T("Map")) : Options.Hint(Act.Use, T("Take {0} along to {1}", name, T(Folk.Places[person.thing].name)));
                    case Wish.Fire: return T("{0} would like to sit by the fire with you", name);
                }
                return job < 0 ? Options.Hint(Act.Use, T("Greet {0}", name)) : null;
            }
        }

        float used;
        public void Use(float dt)
        {
            if (Time.time < used) return;
            used = Time.time + 0.6f; int me = V.me;
            switch (person.wish)
            {
                case Wish.Bring: if (V.carry[person.thing] > 0) { V.Do(new Op { what = Deed.Give, who = me, a = person.n }); Sfx.Play("soft"); } break;
                case Wish.Build: Game.I.builder.Begin(Plans.Catalog[person.thing]); break;
                case Wish.Work: V.Assign(person, person.thing); Sfx.Play("wood"); break;
                case Wish.Rest: V.Assign(person, -1); Sfx.Play("soft"); break;
                default: V.Do(new Op { what = Deed.Greet, who = me, a = person.n, b = person.wish == Wish.Walk ? 1 : 0 }); used = Time.time + 3; break;
            }
        }
        public void Help(float dt) { }

        /// <summary>Goes to the nearest player and says what is on their mind.</summary>
        IEnumerator Tell()
        {
            told = true; var to = Game.I.Nearest(transform.position, out float far);
            if (to == null || far > 45) yield break;
            for (int i = 0; i < 5 && far > 3.2f; i++) { yield return Walk(to.at, 2.4f, 1, 3); far = Flat(to.at - transform.position).magnitude; }
            if (far > 8 || person.wish == Wish.None) yield break;
            Wave(); for (float t = 0; t < 2.6f; t += Time.deltaTime) { Face(to.at); yield return null; }
        }

        /// <summary>Walks after a player who shows the way.</summary>
        IEnumerator Follow()
        {
            for (float left = 240; left > 0 && follow >= 0 && person.wish == Wish.Walk; )
            {
                var who = Game.I.players.Find(p => p.hero == follow); if (who == null) break;
                float far = Flat(who.at - transform.position).magnitude; if (far > 70) break;
                float start = Time.time;
                if (far > 3.4f) yield return Walk(who.at, 2.6f, far > 8 ? 2 : 1.6f, 1); else { Face(who.at); yield return null; }
                left -= Time.time - start + Time.deltaTime;
            }
            follow = -1;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        void Face(Vector3 at) { var d = Flat(at - transform.position); if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 6); }

        // ---------- the evening by the fire ----------
        static readonly Villager[] ring = new Villager[8];
        float merry; bool plays, dances; GameObject flute;
        /// <summary>True for the one who plays the flute by the fire in the evening.</summary>
        public bool Plays => plays && sit > 0.9f;
        public bool Dances => dances;
        /// <summary>Somebody waves at the fire: whoever has nothing to do gets up and dances.</summary>
        public void Merry() { if (job < 0 && !plays) merry = Time.time + 25; }
        /// <summary>Dances around the fire for a while, outside of the logs, together with up to seven others.</summary>
        IEnumerator Dance(int spot)
        {
            ring[spot] = this;
            Vector3 Place() { var p = Quaternion.Euler(0, spot * 45 + 50 * Mathf.Sin(Time.time * 0.5f), 0) * Vector3.forward * 3.6f; return V.paths.Open(p) ? p : transform.position; }
            yield return Walk(Place(), 0.6f, 0.7f);
            for (float left = Random.Range(20, 40f); left > 0 && Game.I.Feast && told && follow < 0 && mate == null; left -= Time.deltaTime)
            {
                dances = walking = true; var before = Flat(transform.position); transform.position = Vector3.MoveTowards(before, Flat(Place()), 2.4f * Time.deltaTime); var way = Flat(transform.position) - before;
                Game.I.world.OnGround(transform); transform.position += Vector3.up * (0.07f * Mathf.Abs(Mathf.Sin(Time.time * 5.5f + own)));
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way.normalized - Flat(transform.position).normalized * 0.8f), Time.deltaTime * 5); yield return null;
            }
            dances = walking = false; ring[spot] = null; merry = 0; Game.I.world.OnGround(transform);
        }

        IEnumerator Live()
        {
            yield return null;
            StandUp(); plays = dances = false; brings = null; for (int i = 0; i < ring.Length; i++) if (ring[i] == this) ring[i] = null;
            while (true)
            {
                if (follow >= 0) { yield return Follow(); continue; }
                if (mate != null) { if (Flat(mate.transform.position - transform.position).magnitude > 1.6f) yield return Walk(mate.transform.position, 1.4f, 0.6f, 1.5f); else { Face(mate.transform.position); yield return null; } continue; }
                if (!told && person.wish != Wish.None) { yield return Tell(); continue; }
                if (person.wish == Wish.Fire && TakeSeat()) { yield return Rest(); continue; }
                if (job < 0)
                {
                    if (Rain.Now > 0.3f && Shelter() is Site roof) { yield return Dry(roof); continue; }
                    if (Game.I.Feast && (merry > Time.time || Random.value < 0.45f) && System.Array.FindIndex(ring, r => r == null) is int spot and >= 0) { yield return Dance(spot); continue; }
                    if ((Game.I.world.Night > 0.1f || Random.value < 0.25f) && Random.value < 0.5f && TakeSeat()) { yield return Rest(); continue; }
                    yield return Walk(FreeSpot(), 0.2f, 0.5f);
                    for (float t = Random.Range(2, 7f); t > 0 && follow < 0 && told && mate == null; t -= Time.deltaTime) yield return null;
                    continue;
                }
                var raw = Village.JobRaw[job];
                var station = V.StationFor(raw);
                var me = transform.position;
                if (raw == Item.Grain)
                {
                    if (V.Nearest(V.Ripe, me) is Site field && V.Nearest(V.OvenRoom, field.plan.pos) != null) yield return Farm(field); else yield return Linger();
                    continue;
                }
                if (station != null && station.data.ready >= V.B.partCost && Wanted(station.product))
                {
                    brings = station.product; yield return Walk(StationPos(station), 1.8f);
                    while (count < V.B.villagerCarry && (count % V.B.partCost > 0 || station.data.ready >= V.B.partCost) && station.Take()) count++;   // half a part helps nobody
                    yield return Deliver(station.product);
                }
                else if (Wanted(raw))
                {
                    brings = raw; yield return Harvest(raw);
                    yield return Deliver(raw);
                }
                else if (station != null && V.Epoch > 0 && station.Free > 0)
                {
                    yield return Harvest(raw);
                    yield return Walk(StationPos(station), 1.8f);
                    while (count > 0 && station.Put()) count--;
                    Hold(raw, 0);   // was nicht mehr passt, bleibt liegen
                }
                else yield return Linger();
            }
        }

        /// <summary>A task but nothing to do: not with the head in the thatch, and not on one spot for ever.</summary>
        IEnumerator Linger()
        {
            if (V.paths.Open(transform.position) && Random.value < 0.85f) yield return new WaitForSeconds(1.5f);
            else yield return Walk(FreeSpot(), 0.2f, 0.5f, 12);
        }

        /// <summary>Reaps a field and brings the grain to the nearest oven.</summary>
        IEnumerator Farm(Site field)
        {
            var spot = field.ToWorld(new Vector3(Random.Range(-0.7f, 0.7f) * field.plan.half.x, 0, Random.Range(-0.5f, 0.5f) * field.plan.half.y));
            yield return Walk(spot, 0.6f);
            Hold(Item.Grain, 0); yield return Swing(Item.Grain, spot);
            int some = Mathf.Min(V.B.farmerCarry, V.Ripe(field)); if (some == 0 || !V.Reap(field, some)) yield break;
            Hold(Item.Grain, some);
            for (int i = 0; i < 20 && count > 0; i++)
            {
                if (!(V.Nearest(V.OvenRoom, transform.position) is Site oven)) { yield return new WaitForSeconds(2); continue; }
                yield return Walk(oven.plan.pos, 2);
                int fits = Mathf.Min(count, V.OvenRoom(oven)); if (fits > 0 && V.Stoke(oven, fits)) { Hold(Item.Grain, count - fits); Sfx.At("soft", transform.position, 0.6f); }
            }
            Hold(Item.Grain, 0);
        }

        /// <summary>One of the houses close by.</summary>
        Site Shelter()
        {
            var near = V.sites.FindAll(s => s.Complete && s.plan.villagers > 0 && (s.plan.pos - transform.position).magnitude < 45);
            near.Sort((a, b) => (a.plan.pos - transform.position).sqrMagnitude.CompareTo((b.plan.pos - transform.position).sqrMagnitude));
            return near.Count == 0 ? null : near[Random.Range(0, Mathf.Min(near.Count, 4))];
        }

        /// <summary>Runs into a house, waits there until the rain is over and comes out by the door.</summary>
        IEnumerator Dry(Site house)
        {
            var turn = Quaternion.Euler(0, house.plan.yaw, 0); var door = house.plan.Door();
            yield return Walk(door, 0.5f, 1.7f, 40);
            if ((Flat(transform.position - door)).magnitude > 2) yield break;
            yield return Walk(house.plan.pos + turn * new Vector3(Random.Range(-0.4f, 0.4f) * house.plan.half.x, 0, Random.Range(-0.3f, 0.3f) * house.plan.half.y), 0.3f, 1.2f, 8);
            while (Rain.Now > 0.3f && follow < 0) yield return null;
            yield return new WaitForSeconds(Random.Range(0, 4f)); yield return Walk(door, 0.3f, 1, 8);
        }

        /// <summary>How far a body sinks when it sits down, for a grown villager.</summary>
        public const float Low = 0.24f;
        /// <summary>A seat and where it faces. 0 to 5 are the logs by the fire, from 10 on two for every bench, by the number of its site. False when the bench is gone.</summary>
        public static bool SeatAt(int n, out Vector3 place, out Vector3 ahead)
        {
            var log = n < 6 ? Plans.FirePlace[1 + n / 2] : V.Find((n - 10) / 2)?.plan; place = ahead = default; if (log == null) return false;
            ahead = n < 6 ? -log.pos.normalized : Quaternion.Euler(0, log.yaw, 0) * Vector3.back; place = log.pos + Quaternion.Euler(0, log.yaw, 0) * new Vector3(n % 2 * 0.76f - 0.38f, 0, 0); return true;
        }
        /// <summary>True when neither a villager nor a player has this seat.</summary>
        public static bool Vacant(int n) => (!seats.TryGetValue(n, out var who) || who == null) && SeatAt(n, out var place, out _) && !Game.I.players.Exists(p => p.sits && Flat(p.at - place).magnitude < 0.5f);
        /// <summary>Sits down a figure that somebody else moves, 0 to 1.</summary>
        public void Seated(float share) { sit = share; Dressed(); }
        void Dressed() { if (lap != null && lap.enabled != sit > 0.5f) body.enabled = !(lap.enabled = sit > 0.5f); }

        bool TakeSeat()
        {
            var free = new List<int>();
            for (int n = 0; n < 6; n++) if (Vacant(n)) free.Add(n);
            if (free.Count <= Game.I.players.FindAll(p => !p.sits).Count && person.wish != Wish.Fire) free.Clear();   // the last ones are for the players
            // by day a bench will do, in the evening everybody wants to the fire
            if (person.wish != Wish.Fire && Game.I.world.Night < 0.3f) { free.Clear(); foreach (var s in V.sites) if (s.plan.id == "bench" && s.Complete) for (int k = 0; k < 2; k++) if (Vacant(10 + s.id * 2 + k)) free.Add(10 + s.id * 2 + k); }
            if (free.Count == 0) return false;
            seat = free[Random.Range(0, free.Count)]; seats[seat] = this;
            return true;
        }
        void StandUp() { if (seat >= 0 && seats.TryGetValue(seat, out var who) && who == this) seats.Remove(seat); seat = -1; sit = 0; }

        /// <summary>An evening by the fire: walks in front of a log and sits down on it until there is work, morning or enough of it.</summary>
        IEnumerator Rest()
        {
            bool fire = seat < 6; if (!SeatAt(seat, out var place, out var ahead)) { StandUp(); yield break; }
            var front = place + ahead * 0.55f;
            bool Stay() => told && follow < 0 && merry < Time.time && (person.wish == Wish.Fire || job < 0 && (!fire || Game.I.world.Night > 0.1f));
            yield return Walk(front, 0.1f, 0.5f);
            var facing = Quaternion.LookRotation(ahead);
            for (float left = Random.Range(20, 60f); left > 0 && Stay() || sit > 0; left -= Time.deltaTime)
            {
                bool up = left <= 0 && person.wish != Wish.Fire || !Stay();
                sit = Mathf.MoveTowards(sit, up ? 0 : 1, Time.deltaTime * 1.5f);
                transform.rotation = Quaternion.Slerp(transform.rotation, facing, Time.deltaTime * 6);
                transform.position = Vector3.Lerp(front, place, sit); Game.I.world.OnGround(transform);
                transform.position += Vector3.down * (Low * Size * sit);
                if (plays) { left = 20; plays = Game.I.Feast; } else plays = fire && sit == 1 && person.wish == Wish.None && Game.I.Feast && !Game.I.villagers.Exists(v => v.plays);   // one of them plays until the end
                yield return null;
            }
            plays = false; StandUp();
        }

        static Vector3 StationPos(Station s) => World.StationPos[System.Array.IndexOf(V.stations, s)];

        /// <summary>Works on something for as long as one harvest takes.</summary>
        IEnumerator Swing(Item raw, Vector3 at)
        {
            float hit = Mathf.PI / 6;
            for (float t = 0; t < V.B.villagerGatherSeconds; t += Time.deltaTime * Pace * V.MetalPace)
            {
                blow = -70 + 45 * Mathf.Sin(t * 9);
                if (t >= hit) { hit += 2 * Mathf.PI / 9; Sfx.At(raw == Item.Log ? "chop" : raw == Item.Clay ? "soft" : raw is Item.Stone or Item.Ore ? "stone" : "cut", transform.position, 0.45f); Fx.Work(raw, Vector3.Lerp(at, transform.position, 0.35f) + Vector3.up * (raw is Item.Clay or Item.Stone or Item.Ore ? 0.2f : 1), transform.position, 0.6f); }
                yield return null;
            }
            blow = 0;
        }

        IEnumerator Harvest(Item raw)
        {
            Transform best = null; float bestD = float.MaxValue; Tree tree = null;
            // etwas Zufall, damit nicht alle zum selben Busch laufen
            if (raw == Item.Log) { foreach (var t in Game.I.world.trees) if (t.Standing) Try(t.transform, t); }
            else foreach (var g in Game.I.world.gathers) if (g.item == raw && g.isActiveAndEnabled) Try(g.transform, null);
            if (best == null) { yield return new WaitForSeconds(2); yield break; }
            yield return Walk(best.position, raw == Item.Clay ? 2.4f : 1.1f);
            Hold(raw, 0); yield return Swing(raw, best.position);   // the good tells which tool they take
            if (tree != null && tree.Standing) Game.I.world.Fell(tree, -1, transform.right);
            Hold(raw, V.B.villagerCarry);

            void Try(Transform t, Tree tr)
            {
                float d = (t.position - transform.position).magnitude + Random.Range(0, 12f);
                if (t.position.x > Land.RiverX(t.position.z) != transform.position.x > Land.RiverX(transform.position.z)) d += 60;   // not across the river for a log
                if (d < bestD) { bestD = d; best = t; tree = tr; }
            }
        }

        /// <summary>What they are fetching for a building site, or null.</summary>
        Item? brings;
        /// <summary>True while they fetch or carry something for a building site.</summary>
        public bool Brings => brings != null;
        /// <summary>True while they have something in their arms.</summary>
        public bool Bears => count > 0;
        /// <summary>True while the building sites need more of this good than the others already bring.</summary>
        bool Wanted(Item what)
        {
            int need = V.Needs(what); if (need == 0) return false;
            foreach (var v in Game.I.villagers) if (v != this && v.brings == what) need -= V.B.villagerCarry;
            return need > 0;
        }

        IEnumerator Deliver(Item what)
        {
            Hold(what, count);
            while (count >= V.B.partCost)
            {
                var s = V.FindOpen(what, transform.position, out int slot);
                if (s == null) break;
                var p = s.ToWorld(s.plan.slots[slot].Center); p.y = 0;
                yield return Walk(p, 1.6f, 1, 999, s);
                if (s.Needs(what) == 0) { if (s.Complete && (transform.position - p).magnitude < 25) Wave(); continue; }   // somebody else was faster: on to where it is still needed
                yield return new WaitForSeconds(0.6f / Pace);
                if (V.Place(s, slot)) { Hold(what, count - V.B.partCost); Sfx.At(Names.Sound(what), p, 0.6f); }   // war jemand schneller, sucht die Schleife das nächste Teil
            }
            // nobody needs it any more: raw goods go to the workplace, the rest stays where it is
            var spare = System.Array.Find(V.stations, s => s.raw == what); brings = null;
            if (count > 0 && spare != null && V.Epoch >= Plans.From(spare.product) && spare.Free > 0) { yield return Walk(StationPos(spare), 1.8f); while (count > 0 && spare.Put()) count--; }
            Hold(what, 0);
        }

        GameObject tool; Gear gear;
        /// <summary>Puts a tool into the right hand, or takes it away.</summary>
        public void Tool(Gear what)
        {
            if (what == gear) return;
            gear = what; if (tool != null) Destroy(tool);
            tool = what == Gear.None ? null : Art.Make(what.ToString().ToLowerInvariant(), joints[3], new Vector3(0, -0.27f, 0.02f), Quaternion.Euler(what == Gear.Spade ? 165 : 90, 0, 0), Vector3.one);   // the blade of the spade points to the ground
        }

        /// <summary>Shows a load that comes from somewhere else, for the other players.</summary>
        public void Load(Item what, int n) { if (n != count || n > 0 && what != item) Hold(what, n); }
        public void Hold(Item what, int n)
        {
            item = what; count = n;
            if (held != null) Destroy(held);
            if (n > 0) held = Art.Make(Names.Model(item), transform, item == Item.Grain ? new Vector3(0.33f, 1.32f, 0.1f) : new Vector3(0.27f, 1.5f, 0));   // the wide ears not before the face
        }

        /// <summary>Walks to a place, at most for some seconds. With a load for a building site they turn round as soon as that does not need it any more.</summary>
        IEnumerator Walk(Vector3 to, float stop, float factor = 1, float limit = 999, Site site = null)
        {
            var path = V.paths.Find(transform.position, to); to.y = 0; var with = mate; int led = follow; float until = Time.time + limit;
            walking = true;
            for (int i = 0; i < path.Count; i++)
            {
                float near = i == path.Count - 1 ? stop : 0.15f;
                while (true)
                {
                    var d = path[i] - transform.position; d.y = 0;
                    if (Time.time > until || mate != with || job < 0 && follow != led || site != null && (Time.frameCount + person.n) % 15 == 0 && site.Needs(item) == 0)   // who shall come along does not finish the stroll first
                    { walking = false; yield break; }
                    if (d.magnitude <= near || Flat(to - transform.position).magnitude <= stop || Close(path[i], out _) && Close(transform.position, out _)) break;   // the player stands where they want to go
                    transform.position += d.normalized * Mathf.Min(V.B.villagerSpeed * Pace * V.RoadPace(transform.position) * factor * (transform.position.y < -0.35f ? 0.5f : 1) * Time.deltaTime, d.magnitude);
                    Game.I.world.OnGround(transform);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 9);
                    yield return null;
                }
            }
            walking = false;
        }

        float lastTurn;
        const float Room = 1.3f;
        static bool Close(Vector3 p, out Vector3 away)
        {
            away = default;
            foreach (var one in Game.I.players) { away = p - one.at; bool level = Mathf.Abs(away.y) < 1.5f; away.y = 0; if (level && away.magnitude < Room) return true; }
            return false;
        }

        /// <summary>Makes room for the player, a little to the side so that nobody gets stuck face to face. Not into a house.</summary>
        void StepAside()
        {
            if (!Close(transform.position, out var away)) return;
            var to = transform.position + Quaternion.Euler(0, 40, 0) * (away + 0.01f * transform.right).normalized * Mathf.Min(3.5f * Time.deltaTime, Room - away.magnitude);
            Shift(to);
        }

        void Shift(Vector3 to) { if (Blocked(to) && !Blocked(transform.position)) return; transform.position = to; Game.I.world.OnGround(transform); }

        const float Elbow = 0.7f;
        /// <summary>Slides past the others, always slower than anybody walks. Who works on something stays where they are.</summary>
        void KeepApart()
        {
            var push = Vector3.zero; var p = transform.position;
            foreach (var other in Game.I.villagers)
            {
                if (other == this || other.sit > 0) continue;
                var d = p - other.at; d.y = 0; float far = d.magnitude;
                if (far < Elbow) push += (far > 0.01f ? d / far : Quaternion.Euler(0, own, 0) * Vector3.forward) * (1 - far / Elbow);
            }
            var beast = Bulk.Out(p, 0.25f); if (beast != Vector3.zero) Shift(p += Quaternion.Euler(0, 40, 0) * Vector3.ClampMagnitude(beast, 2.2f * Time.deltaTime));   // around the animals, not through them
            if (push != Vector3.zero) Shift(p + Quaternion.Euler(0, 40, 0) * Vector3.ClampMagnitude(push * 2.5f, 1) * Time.deltaTime);
        }

        void Update()
        {
            swing = Mathf.MoveTowards(swing, walking ? 1 : 0, Time.deltaTime * 5); at = transform.position;
            if (person != null && V.Guest) Copy(); else if (sit == 0 && blow == 0 && !dances) { StepAside(); KeepApart(); }
            wave = Mathf.Max(0, wave - Time.deltaTime); Tool(blow != 0 ? Names.ToolFor(item) : Gear.None);
            var fromFire = new Vector3(transform.position.x, 0, transform.position.z);
            if (sit == 0 && fromFire.sqrMagnitude < 1.5f) { transform.position = fromFire.normalized * 1.25f; Game.I.world.OnGround(transform); }   // nobody stands in the ring of stones
            // breathing and looking around, each in their own time
            float phase = Time.time * 9 * Pace;
            if (walking && Mathf.Floor(phase / Mathf.PI) > Mathf.Floor((phase - Time.deltaTime * 9 * Pace) / Mathf.PI)) Fx.Step(transform.position);
            // nobody sees a knee from afar: there the limbs are of one piece and move 25 times a second
            float away = (at - Game.I.player.cam.transform.position).sqrMagnitude, edge = whole ? 26 : 28;
            Whole(away > edge * edge && sit == 0 && blow == 0);
            Dressed(); if (Plays != (flute != null && flute.activeSelf)) { if (flute == null) flute = Art.Make("reedpipe", head, new Vector3(0, 0.1f, 0.14f), Quaternion.Euler(30, 0, 0), Vector3.one); flute.SetActive(Plays); }
            if (!face.isVisible || whole && Time.time - posed < 0.04f) return;
            posed = Time.time; Pose(phase, swing, count > 0, blow);
        }

        // ---------- for the other players ----------
        Vector3 toPlace; float toYaw, toBlow; bool toWalk, toSit; bool placed;
        /// <summary>What the host tells the others about this villager many times a second.</summary>
        public const int Bytes = 10;
        public void Write(System.IO.BinaryWriter w)
        {
            var p = transform.position; w.Write((short)(p.x * 100)); w.Write((short)(p.y * 100)); w.Write((short)(p.z * 100)); w.Write((byte)(transform.eulerAngles.y / 360 * 255));
            w.Write((byte)((walking ? 1 : 0) | (sit > 0.5f ? 2 : 0) | (blow != 0 ? 4 : 0) | (plays || dances ? 8 : 0) | (count << 4))); w.Write((byte)item); w.Write((sbyte)follow);
        }
        public void Read(System.IO.BinaryReader r)
        {
            toPlace = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 100f; toYaw = r.ReadByte() / 255f * 360; int f = r.ReadByte(); var what = (Item)r.ReadByte(); follow = r.ReadSByte();
            toWalk = (f & 1) != 0; toSit = (f & 2) != 0; toBlow = (f & 4) != 0 ? 1 : 0; plays = (f & 8) != 0 && toSit; dances = (f & 8) != 0 && !toSit; if (what != item || f >> 4 != count) Hold(what, f >> 4);
            if (!placed || (toPlace - transform.position).sqrMagnitude > 100) { placed = true; transform.position = toPlace; }
        }
        void Copy()
        {
            if (!placed) return;
            transform.position = Vector3.Lerp(transform.position, toPlace, 1 - Mathf.Exp(-9 * Time.deltaTime)); transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, toYaw, 0), 1 - Mathf.Exp(-9 * Time.deltaTime));
            walking = toWalk; sit = Mathf.MoveTowards(sit, toSit ? 1 : 0, Time.deltaTime * 1.5f); blow = toBlow > 0 ? -70 + 45 * Mathf.Sin(Time.time * 9) : 0;
        }

        public void Whole(bool on)
        {
            if (on == whole) return;
            whole = on;
            foreach (var r in near) r.enabled = !on;
            foreach (var r in far) r.enabled = on;
        }

        /// <summary>For the film: nobody looks around.</summary>
        internal static bool Ahead;
        /// <summary>Puts head and limbs where they belong: phase of the step, share of walking, load on the shoulder, angle of a blow (0 for none).</summary>
        public void Pose(float phase, float swing, bool load, float blow)
        {
            float still = 1 - swing, breath = Mathf.Sin(Time.time * 1.7f + own);
            head.localPosition = new Vector3(0, Neck + 0.005f * breath, 0);
            // whoever comes close is looked at
            float turn = 0, near = 0;
            if (person != null && Game.I.Nearest(transform.position, out float far) is Someone one && far < 7) { turn = Mathf.DeltaAngle(transform.eulerAngles.y, Mathf.Atan2(one.at.x - transform.position.x, one.at.z - transform.position.z) * Mathf.Rad2Deg); near = Mathf.Abs(turn) < 100 ? 1 : 0; turn = Mathf.Clamp(turn, -75, 75); }
            look = Mathf.MoveTowards(look, near, Time.deltaTime * 2.5f); lastTurn = near > 0 ? Mathf.Lerp(lastTurn, turn, 0.2f) : lastTurn;
            head.localRotation = Quaternion.Euler(8 * (Mathf.PerlinNoise(Time.time * 0.3f, own + 50) - 0.5f), Mathf.Clamp(220 * (Mathf.PerlinNoise(Time.time * 0.22f, own) - 0.5f), -55, 55) * (0.25f + 0.75f * still) * (1 - look) + lastTurn * look, 0);
            if (Ahead) head.localRotation = Quaternion.identity;
            float a = Mathf.Sin(phase) * 30 * swing, lift = Mathf.Cos(phase) * 42 * swing, rest = 2 * still * breath;
            if (Plays) { head.localRotation = Quaternion.Euler(6 + 3 * Mathf.Sin(Time.time * 2.2f), 5 * Mathf.Sin(Time.time * 1.1f), 0); Bend(0, -84, 4, 78); Bend(1, -84, -4, 78); Bend(2, -51, 52, -103); Bend(3, -46, -50, -98); return; }
            if (sit > 0) { Bend(0, -84 * sit, 4, 78 * sit); Bend(1, -84 * sit, -4, 78 * sit); Bend(2, -28 * sit + rest, -3, -50 * sit); Bend(3, -28 * sit - rest, 3, -50 * sit); return; }
            Bend(0, a - 4 * swing, 0, Mathf.Max(0, -lift) + 6 * swing); Bend(1, -a - 4 * swing, 0, Mathf.Max(0, lift) + 6 * swing);   // the knee bends while the leg comes forward
            if (blow != 0) { Bend(2, blow, 8, -45); Bend(3, blow, -8, -45); return; }
            if (dances) { float sway = 14 * Mathf.Sin(Time.time * 2.75f + own); Bend(2, -128 + sway, -24 + sway, -30); Bend(3, -128 - sway, 24 + sway, -30); return; }
            if (wave > 0) { float up = Mathf.Clamp01(wave * 4); Bend(2, -165 * up, -14 + 10 * Mathf.Sin(Time.time * 11), -28 * up); }
            else if ((talks -= Time.deltaTime) > 0) { float up = Mathf.Clamp01(talks * 2) * still; Bend(2, (-34 + 12 * Mathf.Sin(Time.time * 5.3f)) * up, -8 - 8 * Mathf.Sin(Time.time * 3.1f) * up, -16 - (52 + 14 * Mathf.Sin(Time.time * 6.7f)) * up); }
            else Bend(2, -a + rest + 4, -5 - rest, -16 - 10 * swing - Mathf.Max(0, a) * 0.5f);
            if (load) Bend(3, -105, -4, -80); else Bend(3, a - rest + 4, 5 + rest, -16 - 10 * swing - Mathf.Max(0, -a) * 0.5f);
            void Bend(int i, float pitch, float roll, float joint) { limbs[i].localRotation = Quaternion.Euler(pitch, 0, roll); joints[i].localRotation = Quaternion.Euler(joint, 0, 0); }
        }
    }
}
