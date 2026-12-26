using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>Saved game. Fields are public for JsonUtility.</summary>
    [Serializable]
    public class SaveData
    {
        public int version = 3;
        public SiteData[] sites;
        public Person[] folk;
        public Hero[] heroes;
        public int shells, epoch, paid, nextSite, nextPerson, bread;
        public int[] upgrades;
        public StationData[] stations;
        public Heap[] heaps;
        public float time;
        // version 1: one ticked list per building of the fixed village, one player, villagers as numbers
        public string[] buildings;
        public int strength, xp;
        public int[] jobs, carry;
        public float cold;
        public Vector3 player;
    }

    [Serializable]
    public class SiteData { public string kind, done; public int id, cut; public float x, z, yaw, grown, baked; public int grain; }

    [Serializable]
    public class StationData { public List<float> working = new List<float>(); public int ready; }

    /// <summary>A workplace: turns one raw good into a building part over time.</summary>
    public class Station
    {
        public readonly Item raw, product;
        public StationData data = new StationData();
        readonly Village village; readonly int index;

        public Station(Village v, int index, Item raw, Item product) { village = v; this.index = index; this.raw = raw; this.product = product; }

        public int Free => village.StationSlots - data.working.Count - data.ready;
        /// <summary>Lays one raw good on it, from the hands of a player or, with -1, of a villager.</summary>
        public bool Put(int who = -1) => village.Do(new Op { what = Deed.Put, who = who, a = index });
        public bool Take(int who = -1) => village.Do(new Op { what = Deed.Take, who = who, a = index });

        /// <summary>Works on. Only the host decides that a piece is ready.</summary>
        public void Tick(float dt)
        {
            for (int i = data.working.Count - 1; i >= 0; i--)
            {
                data.working[i] = Mathf.Min(1, data.working[i] + dt * village.ProcessSpeed / village.B.processSeconds);
                if (data.working[i] >= 1 && !village.Guest) village.Do(new Op { what = Deed.Ready, who = -1, a = index, b = i });
            }
        }
    }

    /// <summary>A building under construction: which parts of the plan are placed.</summary>
    public class Site
    {
        public readonly int id;
        public readonly Plan plan;
        public readonly bool[] done;
        /// <summary>A field: how ripe it is, 0 to 1, and the grain still to be reaped. An oven: how far the next loaf is, and the grain in it.</summary>
        public float grown, baked;
        public int grain;
        public int DoneCount { get; private set; }
        readonly int[] open;

        public Site(int id, Plan p) { this.id = id; plan = p; done = new bool[p.slots.Count]; open = new int[p.phases.Length]; foreach (var s in p.slots) open[s.phase]++; }

        public bool Complete => DoneCount == done.Length;

        /// <summary>First phase with an open part, or the number of phases when complete.</summary>
        public int Phase { get; private set; }

        public bool IsOpen(int i) => !done[i] && plan.slots[i].phase == Phase;
        /// <summary>How many more parts of this good it can take right now.</summary>
        public int Needs(Item item) { int n = 0; if (!Complete) for (int i = 0; i < done.Length; i++) if (IsOpen(i) && plan.slots[i].item == item) n++; return n; }
        internal void Mark(int i) { if (done[i]) return; done[i] = true; DoneCount++; open[plan.slots[i].phase]--; while (Phase < open.Length && open[Phase] == 0) Phase++; }
        public Vector3 ToWorld(Vector3 local) => plan.pos + Quaternion.Euler(0, plan.yaw, 0) * local;
    }

    /// <summary>All rules of the game without any scene objects, so they can be tested on their own.</summary>
    public partial class Village
    {
        public static readonly int Goods = Enum.GetValues(typeof(Item)).Length;
        public readonly Balance B;
        public readonly List<Site> sites = new List<Site>();
        public readonly List<Person> folk = new List<Person>();
        public readonly List<Hero> heroes = new List<Hero> { new Hero() };
        /// <summary>Which of the heroes plays here.</summary>
        public int me;
        public readonly Station[] stations;
        public readonly int[] upgrades;
        /// <summary>Villagers per chain: wood, rods, clay, reed, stone, farming, metal.</summary>
        public readonly int[] jobs = new int[JobRaw.Length];
        public static readonly Item[] JobRaw = { Item.Log, Item.Rods, Item.Clay, Item.Reed, Item.Stone, Item.Grain, Item.Ore };
        /// <summary>What players have put on the ground.</summary>
        public readonly List<Heap> heaps = new List<Heap>();
        /// <summary>Where people can walk.</summary>
        public readonly Paths paths = new Paths();
        int nextSite, nextPerson, paid;

        public int Shells { get; private set; }
        /// <summary>Parts that stand.</summary>
        public int Placed { get; private set; }
        public int Epoch { get; private set; }

        public Hero Me => heroes[me];
        public int[] carry => Me.carry;
        public int Strength => Me.strength;
        public int Xp => Me.xp;

        public event Action<Site, int> PartPlaced;
        public event Action<Site> SiteDone, Founded, Razed;
        /// <summary>The first number is the player, or -1.</summary>
        public event Action<int, int> Milestone, StrengthUp;
        public event Action<int> EpochDone;
        /// <summary>A villager has a new wish, has got it from a player, or has given it up.</summary>
        public event Action<Person> Wished, Faded;
        public event Action<Person, int> Granted;
        /// <summary>A player greets a villager; true when the villager shall follow them.</summary>
        public event Action<Person, int, bool> Greeted;
        public event Action<Person, string, int> Said;
        /// <summary>A player or villager fells tree a.</summary>
        public event Action<Op> Felled;
        /// <summary>A player waves, or strokes the animal with this number.</summary>
        public event Action<int> Waved; public event Action<int, int> Stroked;
        /// <summary>A player throws a stick to a place for the dog.</summary>
        public event Action<int, Vector3> Thrown;
        /// <summary>The game of tag: player or -1 for the host, the player it is about, and what happens to them, see Kids.</summary>
        public event Action<int, int, int> Tagged;
        /// <summary>A player puts goods on a heap, or takes some from it. An empty heap is gone.</summary>
        public event Action<Heap, int> Dropped, Lifted;
        /// <summary>A shower of so many seconds begins.</summary>
        public event Action<float> Rained;
        public event Action<int> Joined;

        /// <summary>Every change that went through, for the other players.</summary>
        public event Action<Op> Applied;
        /// <summary>Set for a guest: changes go to the host instead and come back from there.</summary>
        public Action<Op> Ask;
        public bool Guest => Ask != null;

        public Village(Balance b)
        {
            B = b;
            upgrades = new int[b.upgrades.Length];
            stations = new[] { new Station(this, 0, Item.Log, Item.Post), new Station(this, 1, Item.Clay, Item.Daub), new Station(this, 2, Item.Reed, Item.Thatch), new Station(this, 3, Item.Clay, Item.Tile), new Station(this, 4, Item.Ore, Item.Metal) };
            Ways();
        }

        public bool Won => Epoch >= Plans.EpochNames.Length;

        // ---------- changes ----------
        /// <summary>Does something, or asks the host for it. True when it has happened here already.</summary>
        public bool Do(Op op)
        {
            if (Ask == null) return Apply(op);
            Ask(op);
            return false;
        }

        /// <summary>Changes the village if the rules allow it. The same changes in the same order give the same village everywhere.</summary>
        public bool Apply(Op op)
        {
            if (op.who >= heroes.Count || !Sane(op) || !Run(op, op.who >= 0 ? heroes[op.who] : null)) return false;
            Applied?.Invoke(op);
            return true;
        }

        /// <summary>A number of the village by which host and guests notice when they no longer see the same.</summary>
        public int Sum { get { int s = Placed * 31 + Shells * 17 + sites.Count * 7 + folk.Count * 5 + Bread * 13 + Epoch; foreach (var x in sites) s += x.grain; foreach (var h in heroes) s = s * 3 + h.Carried + h.xp; foreach (var h in heaps) s = s * 3 + h.Count; return s; } }

        /// <summary>Numbers from another computer may be anything.</summary>
        bool Sane(Op op) => op.what switch
        {
            Deed.Gather => op.a >= 0 && op.a < Goods,
            Deed.Put or Deed.Take or Deed.Help or Deed.Ready => op.a >= 0 && op.a < stations.Length && op.b >= 0 && !float.IsNaN(op.x),
            Deed.Drop => op.b == 0 || Mathf.Abs(op.x) < 500 && Mathf.Abs(op.z) < 500,
            Deed.Buy => op.a >= 0 && op.a < upgrades.Length,
            Deed.Found => !float.IsNaN(op.x + op.z + op.yaw) && Mathf.Abs(op.x) + Mathf.Abs(op.z) < 1000 && op.b >= 0,
            _ => true
        };

        bool Run(Op op, Hero hero)
        {
            switch (op.what)
            {
                case Deed.Part: return RunPart(op, hero);
                case Deed.Found:
                    if (op.a < 0 || op.a >= Plans.Catalog.Count) return false;
                    var plan = Plans.Sized(Plans.Catalog[op.a].id, op.b).At(new Vector3(op.x, 0, op.z), op.yaw);
                    if (Refuses(plan) != null) return false;
                    if (plan.on != null) Shells -= B.loftShells[plan.stage - 1];
                    Found(plan);
                    return true;
                case Deed.Raze:
                    var old = Find(op.a);
                    if (old == null || !CanRaze(old)) return false;
                    sites.Remove(old); Placed -= old.DoneCount;
                    for (int i = 0; i < old.done.Length; i++) if (old.done[i]) Shells -= B.values[(int)old.plan.slots[i].item];
                    Shells = Mathf.Max(0, Shells);
                    Ways(); Razed?.Invoke(old);
                    return true;
                case Deed.Gather:
                    if (hero == null) return false;
                    hero.carry[op.a] += Mathf.Clamp(op.b, 0, CapacityOf(hero) - hero.Carried);
                    hero.xp += B.xpPerGather;
                    while (hero.xp >= B.XpForLevel(hero.strength)) { hero.xp -= B.XpForLevel(hero.strength); hero.strength++; StrengthUp?.Invoke(op.who, hero.strength); }
                    return true;
                case Deed.Put:
                    var s = stations[op.a];
                    if (s.Free <= 0 || hero != null && hero.carry[(int)s.raw] <= 0) return false;
                    if (hero != null) hero.carry[(int)s.raw]--;
                    s.data.working.Add(0);
                    return true;
                case Deed.Take:
                    var t = stations[op.a];
                    if (t.data.ready <= 0 || hero != null && hero.Carried >= CapacityOf(hero)) return false;
                    if (hero != null) hero.carry[(int)t.product]++;
                    t.data.ready--;
                    return true;
                case Deed.Help: var work = stations[op.a].data.working; for (int i = 0; i < work.Count; i++) work[i] += Mathf.Clamp(op.x, 0, 2) * ProcessSpeed / B.processSeconds; return work.Count > 0;
                case Deed.Ready:
                    if (op.b >= stations[op.a].data.working.Count) return false;
                    stations[op.a].data.working.RemoveAt(op.b); stations[op.a].data.ready++;
                    return true;
                case Deed.Drop: if (hero == null || op.b != 0 && !LayDown(op, hero)) return false; Array.Clear(hero.carry, 0, hero.carry.Length); return true;
                case Deed.Lift:
                    var heap = heaps.Find(x => x.id == op.a); int room = hero == null ? 0 : CapacityOf(hero) - hero.Carried;
                    if (heap == null || room <= 0) return false;
                    for (int i = 0; i < Goods; i++) { int some = Mathf.Min(room, heap.goods[i]); heap.goods[i] -= some; hero.carry[i] += some; room -= some; }
                    if (heap.Count == 0) heaps.Remove(heap);
                    Lifted?.Invoke(heap, op.who);
                    return true;
                case Deed.Buy: if (!CanBuy(op.a)) return false; Shells -= Price(op.a); upgrades[op.a]++; return true;
                case Deed.Job: return RunJob(op);
                case Deed.Wish:
                    var p = Who(op.a);
                    if (p == null || p.wish != Wish.None) return false;
                    p.wish = (Wish)op.b; p.thing = op.c; p.need = (int)op.x; p.have = 0; p.left = B.wishSeconds;
                    Wished?.Invoke(p);
                    return true;
                case Deed.Give:
                    var q = Who(op.a);
                    if (q == null || hero == null || q.wish != Wish.Bring || hero.carry[q.thing] <= 0) return false;
                    int n = Mathf.Min(hero.carry[q.thing], q.need - q.have);
                    hero.carry[q.thing] -= n; q.have += n;
                    if (q.have >= q.need) Fulfil(q, op.who);
                    return true;
                case Deed.Grant: var g = Who(op.a); if (g == null || g.wish == Wish.None) return false; Fulfil(g, op.who); return true;
                case Deed.Fade:
                    var f = Who(op.a);
                    if (f == null || f.wish == Wish.None) return false;
                    f.wish = Wish.None; f.mood = Mathf.Max(0, f.mood - B.moodLoss); f.left = B.wishPause; Faded?.Invoke(f);
                    return true;
                case Deed.Greet: var h = Who(op.a); if (h == null) return false; h.mood = Mathf.Min(1, h.mood + B.moodGreet); Greeted?.Invoke(h, op.who, op.b == 1); return true;
                case Deed.Say: var one = Who(op.a); if (one == null) return false; Said?.Invoke(one, op.text, op.b); return true;
                case Deed.Fell: Felled?.Invoke(op); return true;
                case Deed.Wave: Waved?.Invoke(op.who); return hero != null;
                case Deed.Stroke: Stroked?.Invoke(op.a, op.who); return hero != null;
                case Deed.Throw:
                    if (hero == null || !(Mathf.Abs(op.x) < 500 && Mathf.Abs(op.z) < 500)) return false;
                    Thrown?.Invoke(op.who, new Vector3(op.x, 0, op.z)); return true;
                case Deed.Tag: if (op.a < 0 || op.a >= heroes.Count) return false; Tagged?.Invoke(op.who, op.a, op.b); return true;
                case Deed.Reap or Deed.Stoke or Deed.Bake or Deed.Eat: return RunFarm(op, hero);
                case Deed.Rain: Rained?.Invoke(op.x); return true;
                case Deed.Join:
                    int seat = heroes.FindIndex(x => x.id == op.text);
                    if (seat < 0) { heroes.Add(new Hero { id = op.text }); seat = heroes.Count - 1; }
                    Joined?.Invoke(seat);
                    return true;
            }
            return false;
        }

        public Site Find(int id) => sites.Find(s => s.id == id);
        public Person Who(int n) => folk.Find(p => p.n == n);

        // ---------- upgrades ----------
        float Up(string id)
        {
            int i = Array.FindIndex(B.upgrades, u => u.id == id);
            return upgrades[i] * B.upgrades[i].step;
        }
        public int CapacityOf(Hero h) => B.baseCarry + B.carryPerStrength * (h.strength - 1) + (int)Up("basket");
        public int Capacity => CapacityOf(Me);
        public float GatherSpeed => (1 + Up("axe")) * MetalPace;
        /// <summary>How much faster everybody harvests with tools of bronze and iron.</summary>
        public float MetalPace { get; private set; } = 1;
        public float WalkSpeed => B.walkSpeed * (1 + Up("shoes"));
        public int StationSlots => B.stationSlots + (int)Up("slots");
        public float ProcessSpeed => 1 + Up("lore");
        public int PartsPerClick => 1 + (int)Up("hands");
        public float VillagerPace => 1 + Up("songs");

        public int Price(int i) => (int)Math.Round(B.upgrades[i].price * Math.Pow(B.priceGrowth, upgrades[i]));
        public bool CanBuy(int i) => upgrades[i] < B.upgrades[i].max && Placed >= B.upgrades[i].unlock && Shells >= Price(i);
        public bool Buy(int i) => Do(new Op { what = Deed.Buy, who = me, a = i });

        // ---------- carrying ----------
        public int Carried => Me.Carried;
        public int Room => Capacity - Carried;
        /// <summary>What the player carries is lost.</summary>
        public void DropAll() => Do(new Op { what = Deed.Drop, who = me });
        /// <summary>Puts everything the player carries on the ground, where it can be picked up again.</summary>
        public void LayDown(Vector3 at) => Do(new Op { what = Deed.Drop, who = me, b = 1, x = at.x, z = at.z });
        /// <summary>Picks up as much of a heap as the player can carry.</summary>
        public void Lift(Heap h) => Do(new Op { what = Deed.Lift, who = me, a = h.id });
        bool LayDown(Op op, Hero hero)
        {
            if (hero.Carried == 0) return false;
            var at = new Vector3(op.x, 0, op.z); Heap heap = null; float near = B.heapNear;
            foreach (var h in heaps) { float far = (h.Place - at).magnitude; if (far < near) { near = far; heap = h; } }
            if (heap == null)
            {
                if (heaps.Count >= B.maxHeaps) return false;
                heaps.Add(heap = new Heap { id = heaps.Count == 0 ? 0 : heaps[heaps.Count - 1].id + 1, x = op.x, z = op.z });   // the last one has the highest number
            }
            for (int i = 0; i < Goods; i++) heap.goods[i] += hero.carry[i];
            Dropped?.Invoke(heap, op.who);
            return true;
        }
        public void Gather(Item item, int n) => Do(new Op { what = Deed.Gather, who = me, a = (int)item, b = n });

        // ---------- free building ----------
        /// <summary>Why a building may not stand there, in English, or null when it may.</summary>
        public string Refuses(Plan p)
        {
            if (p.group == null && p.on == null || p.epoch > Epoch) return "This comes in a later epoch";
            if (sites.Count >= B.maxSites) return "The village has as many buildings as it can take";
            if (p.on != null) return !sites.Exists(s => s.plan.id == p.on && Same(s.plan, p) && NextLoft(s)?.id == p.id) ? "Only a finished house gets a loft room" : Shells < B.loftShells[p.stage - 1] ? "Not enough shells" : null;
            if (p.id == "jetty")
            {
                for (int i = 0; i < 4; i++) { var c = p.Corner(i); if (i is 0 or 1 ? Land.FromWater(c.x, c.z) < 0.4f : c.z > Land.Shore(c.x) - 3) return "It has to lead from the shore out into the lake"; }
                if (new Vector2(p.pos.x - Land.Middle.x, p.pos.z - Land.Middle.z).magnitude > Land.BuildRadius) return "Too far away from the village";
            }
            else if (p.deck > 0)
            {
                if (Mathf.Min(Land.FromRiver(p.pos.x, p.pos.z), Land.FromBrook(p.pos.x, p.pos.z)) > -0.5f || p.pos.z < Land.ShoreZ + 4) return "A bridge has to cross river or brook";
                for (int i = 0; i < 4; i++) { var c = p.Corner(i); if (Land.FromWater(c.x, c.z) >= 0.4f) continue; if (p.cut >= Plans.Span(p.id).most) return "The water is too wide here"; return "Both ends have to reach dry land"; }
                var mid = p.pos; if (new Vector2(mid.x - Land.Middle.x, mid.z - Land.Middle.z).magnitude > Land.BuildRadius) return "Too far away from the village";
            }
            else
            {
                bool mill = p.id == "mill"; int steps = Mathf.CeilToInt(Mathf.Max(p.half.x, p.half.y) / 2);
                for (int i = 0; i < 4; i++)
                    for (int k = 0; k < steps; k++)
                    {
                        var c = Vector3.Lerp(p.Corner(i), p.Corner((i + 1) % 4), k / (float)steps);
                        if (Land.FromWater(c.x, c.z) < (mill ? 0.1f : 1.5f)) return "Too close to the water";
                        if (!mill && !Land.Level(c)) return "The ground is not level here";
                    }
                if (mill) { var w = p.pos + Quaternion.Euler(0, p.yaw, 0) * Plans.MillAxle; if (Land.FromRiver(w.x, w.z) > -0.2f) return "The wheel has to reach the river"; }
                foreach (var f in Plans.FirePlace) if (p.Touches(f, 0.9f)) return "The fire needs its place";
                foreach (var at in Land.Stations) if (p.Touches(Round(at, 2.2f), 0)) return "Workplaces stand here";
                if (p.Touches(Round(Land.ClayPit, 2.6f), 0)) return "The clay pit is here";
            }
            foreach (var s in sites)
            {
                if (s.plan.id == "ring") { if (Ring(p)) return "The palisade is in the way"; continue; }
                if (p.Road && s.plan.id == "gate" || s.plan.Road && p.id == "gate") continue;   // through the gate
                if (Kin(p, s.plan)) { if (!(p.Road && Mathf.Abs(Mathf.Sin((s.plan.yaw - p.yaw) * Mathf.Deg2Rad)) > 0.5f) && (s.plan.pos - p.pos).magnitude < Mathf.Min(1.2f, 0.6f * (Arm(s.plan) + Arm(p)))) return "Something stands here already"; }
                else if (p.Touches(s.plan, 0)) return "Something stands here already";
            }
            return null;
        }
        static Plan Round(Vector3 at, float r) => new Plan { pos = at, half = new Vector2(r, r) };
        /// <summary>Pieces that are set in a row and may touch each other.</summary>
        static bool IsLine(Plan p) => p.id is "wall" or "gate" or "fence" or "mudwall";
        /// <summary>Two pieces that go on from one another: of a fence or palisade, or of a way.</summary>
        static bool Kin(Plan a, Plan b) => IsLine(a) && IsLine(b) || a.Road && b.Road;
        /// <summary>How much faster somebody walks at a place.</summary>
        public float RoadPace(Vector3 p) => paths.Road(p) ? 1 + B.roadPace : 1;
        /// <summary>Metres from the middle of such a piece to the end where the next one goes on.</summary>
        static float Arm(Plan p) => p.id == "gate" ? 2.1f : p.id == "fence" ? p.half.x - 0.1f : p.half.x;
        static Vector3 End(Plan p, int side) => p.pos + Quaternion.Euler(0, p.yaw, 0) * Vector3.right * (Arm(p) * side);
        static bool Ring(Plan p) { bool inside = false, outside = false; for (int i = 0; i < 4; i++) { float d = (p.Corner(i) - Plans.PalisadeCenter).magnitude; inside |= d < Plans.PalisadeRadius + 0.6f; outside |= d > Plans.PalisadeRadius - 0.6f; } return inside && outside; }

        /// <summary>Moves a planned building a little so that it fits: walls onto the end of the last one or into a gap, bridges from bank to bank, the mill to the bank, the landing stage to the shore.</summary>
        public Plan Snap(Plan p)
        {
            if (p.id == "jetty" && p.pos.z < Land.ShoreZ + 14)
            {
                float x = p.pos.x, slope = Land.Shore(x + 0.5f) - Land.Shore(x - 0.5f); var lake = new Vector3(slope, 0, -1).normalized;
                return p.At(new Vector3(x, 0, Land.Shore(x)) + lake * Plans.JettyShore, Mathf.Atan2(lake.x, lake.z) * Mathf.Rad2Deg);
            }
            Func<float, float, float> river = Land.FromRiver, brook = Land.FromBrook;
            var water = river(p.pos.x, p.pos.z) < brook(p.pos.x, p.pos.z) || p.id == "mill" ? river : brook;
            float Far(Vector3 q) => water(q.x, q.z);
            Vector3 Out(Vector3 q) { var d = new Vector3(Far(q + Vector3.right * 0.5f) - Far(q + Vector3.left * 0.5f), 0, Far(q + Vector3.forward * 0.5f) - Far(q + Vector3.back * 0.5f)); return d.sqrMagnitude < 1e-4f ? Vector3.right : d.normalized; }
            // the way over the water. In the middle both banks are as far, so there the slope is taken beside it, on the side of the nearer bank
            Vector3 Across(Vector3 q)
            {
                if (Far(q) >= 0) return Out(q);
                var way = Vector3.right; float least = float.MaxValue;
                for (int i = 0; i < 12; i++)
                {
                    var e = Quaternion.Euler(0, i * 15, 0) * Vector3.right; float a = 0, b = 0; while (a < 20 && Far(q + e * a) < 0) a += 0.4f; while (b < 20 && Far(q - e * b) < 0) b += 0.4f;
                    if (a + b < least) { least = a + b; way = a < b ? e : -e; }
                }
                return Out(q + way * 1.2f);
            }
            if (p.deck > 0 && Far(p.pos) < 5)
            {
                var at = p.pos; var d = Across(at);
                // to the middle: as far from one bank as from the other
                float near = Far(at); while (near > -0.2f && (p.pos - at).magnitude < 9) { at -= d * 0.3f; near = Far(at); }
                float a = 0, b = 0; while (Far(at + d * a) < 0 && a < 20) a += 0.1f; while (Far(at - d * b) < 0 && b < 20) b += 0.1f;
                // as long as the water is wide, with room for a ramp on both banks
                var (least, most) = Plans.Span(p.id); at += d * ((a - b) / 2); float turned = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                for (int cut = Mathf.Max(least, Mathf.CeilToInt((a + b + 3.6f) * 10) * 10); ; cut += 40)
                {
                    var q = Plans.Sized(p.id, cut).At(at, turned); bool dry = true;
                    for (int i = 0; i < 4; i++) { var c = q.Corner(i); dry &= Land.FromWater(c.x, c.z) >= 0.4f; }
                    if (dry || cut >= most) return q;
                }
            }
            if (p.id == "mill" && Far(p.pos) < 12)
            {
                var d = -Out(p.pos); float yaw = Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg; var q = p.At(p.pos, yaw);
                for (int i = 0; i < 6; i++) q.pos += d * (Far(q.pos + d * Plans.MillAxle.x) + 0.75f);
                return q;
            }
            if (!IsLine(p) && !p.Road) return p;
            if (Closing(p) is Plan fits) return fits;
            Vector3 along = Quaternion.Euler(0, p.yaw, 0) * Vector3.right; float len = Arm(p), best = 1.6f; var to = p.pos;
            foreach (var s in sites)
            {
                if (!Kin(p, s.plan)) continue;
                foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 })
                {
                    var q = End(s.plan, e) - along * (len * f); float d = (q - p.pos).magnitude;
                    if (d < best && (q - s.plan.pos).magnitude > 1.3f) { best = d; to = q; }
                }
            }
            return p.At(to, p.yaw);
        }

        /// <summary>A piece cut to the gap between two loose ends of a fence or palisade that p is held into, or null when there is none.</summary>
        Plan Closing(Plan p)
        {
            var (least, most) = Plans.Span(p.id); if (most == 0) return null;
            var ends = new List<(Vector3 at, Site of)>(); foreach (var s in sites) if (IsLine(s.plan)) { ends.Add((End(s.plan, -1), s)); ends.Add((End(s.plan, 1), s)); }
            ends = ends.FindAll(e => (e.at - p.pos).magnitude < most / 100f && !ends.Exists(o => o.of != e.of && (o.at - e.at).magnitude < least / 100f));
            Plan fits = null; float best = float.MaxValue;
            for (int i = 0; i < ends.Count; i++) for (int k = i + 1; k < ends.Count; k++)
            {
                var way = ends[k].at - ends[i].at; var mid = (ends[i].at + ends[k].at) / 2; float far = (mid - p.pos).magnitude; int cut = Mathf.RoundToInt(way.magnitude * 100);
                if (ends[i].of == ends[k].of || cut < least || cut > most || far > Mathf.Min(2.5f, 0.4f + way.magnitude / 2) || far >= best) continue;
                best = far; fits = Plans.Sized(p.id, cut).At(mid, Mathf.Atan2(-way.z, way.x) * Mathf.Rad2Deg);
            }
            return fits;
        }

        /// <summary>Plans a building at a place. False when it may not stand there, or when the host decides first.</summary>
        public bool Found(string kind, Vector3 at, float yaw, int who = -1, int cut = 0) => Do(new Op { what = Deed.Found, who = who, a = Plans.Catalog.FindIndex(p => p.id == kind), b = cut, x = at.x, z = at.z, yaw = yaw });

        Site Found(Plan p) { var s = new Site(nextSite++, p); sites.Add(s); Ways(); Founded?.Invoke(s); return s; }
        static bool Same(Plan a, Plan b) => (a.pos - b.pos).sqrMagnitude < 0.0001f && a.yaw == b.yaw;
        /// <summary>The loft room that a finished house can get next, in its place, or null.</summary>
        public Plan NextLoft(Site home)
        {
            if (!home.Complete || home.plan.villagers == 0 || folk.Count >= B.maxFolk) return null;
            for (int stage = 1; Plans.Find(home.plan.id + "+" + stage) is Plan p; stage++)
                if (sites.Find(s => s.plan.id == p.id && Same(s.plan, home.plan)) is Site there) { if (!there.Complete) return null; } else return p.epoch <= Epoch ? p.At(home.plan.pos, home.plan.yaw) : null;
            return null;
        }
        /// <summary>Pays for the next loft room of a house and plans it. Then it is built like any other building.</summary>
        public bool Extend(Site home) => NextLoft(home) is Plan p && Found(p.id, p.pos, p.yaw, me);

        /// <summary>Homes where people live stay.</summary>
        public bool CanRaze(Site s) => s.plan.group != null && !(s.Complete && s.plan.villagers > 0);
        public bool Raze(Site s) => Do(new Op { what = Deed.Raze, who = me, a = s.id });
        /// <summary>Buildings of the fixed first village, used by old saves and by the picture runs.</summary>
        public void Lay(Plan p) => Found(p);

        /// <summary>After every change of what stands.</summary>
        void Ways() { paths.Lay(sites, Epoch); MetalPace = 1 + B.metalPace * (Mathf.Min(1, Count("foundry")) + Mathf.Min(1, Count("smithy"))); }

        // ---------- building ----------
        /// <summary>Places one part, a player with practised hands also the next ones. A player pays with what they carry, a villager with -1. False when the part is not open.</summary>
        public bool Place(Site s, int slot, int who = -1) => Do(new Op { what = Deed.Part, who = who, a = s.id, b = slot, c = who >= 0 ? PartsPerClick : 1 });

        bool RunPart(Op op, Hero hero)
        {
            var on = Find(op.a);
            if (!SetPart(op, hero)) return false;
            var last = on.plan.slots[op.b]; int item = (int)last.item;
            for (int n = 1; n < Mathf.Min(op.c, PartsPerClick) && hero != null && hero.carry[item] >= B.partCost; n++)
            {
                if (FindOpen(last.item, on.ToWorld(on.plan.slots[op.b].Center), out int slot) != on) break;
                op.b = slot; SetPart(op, hero);
            }
            return true;
        }

        bool SetPart(Op op, Hero hero)
        {
            var s = Find(op.a);
            if (s == null || op.b < 0 || op.b >= s.done.Length || !s.IsOpen(op.b)) return false;
            int item = (int)s.plan.slots[op.b].item;
            if (hero != null) { if (hero.carry[item] < B.partCost) return false; hero.carry[item] -= B.partCost; }
            s.Mark(op.b);
            Placed++;
            Shells += B.values[item];
            PartPlaced?.Invoke(s, op.b);
            if (paid < B.milestones.Length && Placed >= B.milestones[paid]) { int reward = B.MilestoneReward(paid++); Shells += reward; Milestone?.Invoke(B.milestones[paid - 1], reward); }
            if (s.DoneCount == 1 || s.Complete) Ways();
            if (!s.Complete) return true;
            MoveIn(s);
            SiteDone?.Invoke(s);
            foreach (var p in folk) if (p.wish == Wish.Build && Plans.Catalog[p.thing].id == s.plan.id) Fulfil(p, op.who);
            while (!Won && GoalsMet(Epoch))
            {
                Shells += Mathf.RoundToInt(Placed * B.epochRewardShare);
                Epoch++; Ways();
                EpochDone?.Invoke(Epoch - 1);
            }
            return true;
        }

        /// <summary>Finished buildings of a kind. The old palisade counts as its pieces.</summary>
        public int Count(string kind)
        {
            int n = 0;
            foreach (var s in sites) if (s.Complete) n += s.plan.id == kind ? 1 : s.plan.id == "ring" ? kind == "wall" ? 10 : kind == "gate" ? 1 : 0 : 0;
            return n;
        }
        bool GoalsMet(int e) => Array.TrueForAll(Plans.Goals[e], g => Count(g.id) >= g.count);
        /// <summary>Share of the current epoch that is built, 0 to 1. Buildings under way count with their parts.</summary>
        public float Progress
        {
            get
            {
                if (Won) return 1;
                float have = 0, all = 0;
                foreach (var g in Plans.Goals[Epoch])
                {
                    int parts = Plans.Find(g.id).slots.Count, n = Mathf.Min(g.count, Count(g.id)); float best = n;
                    foreach (var s in sites) if (!s.Complete && s.plan.id == g.id) best += (float)s.DoneCount / s.done.Length;
                    have += Mathf.Min(best, g.count) * parts; all += g.count * parts;
                }
                return have / all;
            }
        }

        /// <summary>Nearest open part that needs this good, or null.</summary>
        public Site FindOpen(Item item, Vector3 from, out int slot)
        {
            Site best = null; slot = -1; float bestD = float.MaxValue;
            foreach (var s in sites)
            {
                if (s.Complete) continue;
                for (int i = 0; i < s.done.Length; i++)
                {
                    if (!s.IsOpen(i) || s.plan.slots[i].item != item) continue;
                    float d = (s.ToWorld(s.plan.slots[i].Center) - from).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = s; slot = i; }
                }
            }
            return best;
        }

        /// <summary>How much of a good all building sites can take right now.</summary>
        public int Needs(Item item) { int n = 0; foreach (var s in sites) n += s.Needs(item); return n * B.partCost; }

        /// <summary>Height of a bridge or landing stage at a place, or 0 beside it.</summary>
        public float Deck(float x, float z)
        {
            foreach (var s in sites)
            {
                if (s.plan.deck <= 0 || s.Phase < 3) continue;
                var l = Quaternion.Euler(0, -s.plan.yaw, 0) * new Vector3(x - s.plan.pos.x, 0, z - s.plan.pos.z);
                if (Mathf.Abs(l.x) < s.plan.half.x && Mathf.Abs(l.z) < s.plan.half.y) return s.plan.deck * Mathf.Clamp01((s.plan.half.y - (s.plan.id == "jetty" ? -l.z : Mathf.Abs(l.z))) / 1.5f);   // no ramp into the lake
            }
            return 0;
        }

        // ---------- villagers ----------
        public int Population => folk.Count;
        public int Idle { get { int n = 0; foreach (var p in folk) if (p.job < 0) n++; return n; } }

        void MoveIn(Site s) { for (int i = 0; i < s.plan.villagers && folk.Count < B.maxFolk; i++) folk.Add(new Person { n = nextPerson++, home = s.id, left = B.wishPause * (0.3f + 0.35f * i) }); }

        /// <summary>Gives a task to somebody or takes it from somebody, best to those who wish for it.</summary>
        public bool Assign(int job, int delta)
        {
            if (delta > Idle || jobs[job] + delta < 0) return false;
            for (int i = 0; i < Mathf.Abs(delta); i++) Do(new Op { what = Deed.Job, who = me, a = job, b = delta > 0 ? 1 : -1, c = -1 });
            return true;
        }
        /// <summary>Gives a task to one villager, or with job -1 a rest.</summary>
        public void Assign(Person p, int job) => Do(new Op { what = Deed.Job, who = me, a = job < 0 ? p.job : job, b = job < 0 ? -1 : 1, c = p.n });

        bool RunJob(Op op)
        {
            if (op.a < 0 || op.a >= jobs.Length) return false;
            bool give = op.b > 0; bool Fits(Person x) => give ? x.job < 0 : x.job == op.a;
            var p = op.c >= 0 ? Who(op.c) : folk.Find(x => Fits(x) && x.wish == (give ? Wish.Work : Wish.Rest) && (!give || x.thing == op.a)) ?? (give ? folk.Find(Fits) : folk.FindLast(Fits));
            if (p == null || !Fits(p)) return false;
            p.job = give ? op.a : -1; jobs[op.a] += give ? 1 : -1;
            if (p.wish == Wish.Work && give || p.wish == Wish.Rest && !give) { if (give && p.thing != op.a) { p.wish = Wish.None; p.left = B.wishPause; } else Fulfil(p, op.who); }
            return true;
        }

        void Fulfil(Person p, int who)
        {
            if (who >= 0) { while (p.bond.Count <= who) p.bond.Add(0); p.bond[who]++; }
            p.mood = Mathf.Min(1, p.mood + B.moodGain); p.left = B.wishPause; p.wish = Wish.None;
            Shells += B.wishShells;
            Granted?.Invoke(p, who);
        }

        /// <summary>How happy the village is, 0 to 1.</summary>
        public float Mood { get { if (folk.Count == 0) return 0.6f; float sum = 0; foreach (var p in folk) sum += p.mood; return sum / folk.Count; } }

        /// <summary>The workplace for a raw good. Clay has two: the one whose product is needed right now, otherwise the first.</summary>
        public Station StationFor(Item raw) => Array.Find(stations, s => s.raw == raw && FindOpen(s.product, Vector3.zero, out _) != null) ?? Array.Find(stations, s => s.raw == raw);

        // ---------- saving ----------
        public SaveData Save() => new SaveData
        {
            shells = Shells, bread = Bread, epoch = Epoch, paid = paid, nextSite = nextSite, nextPerson = nextPerson, upgrades = upgrades, folk = folk.ToArray(), heroes = heroes.ToArray(), heaps = heaps.ToArray(), stations = Array.ConvertAll(stations, s => s.data),
            sites = sites.ConvertAll(s => new SiteData { kind = s.plan.id, id = s.id, x = s.plan.pos.x, z = s.plan.pos.z, yaw = s.plan.yaw, cut = s.plan.cut, grown = s.grown, baked = s.baked, grain = s.grain, done = new string(Array.ConvertAll(s.done, x => x ? '1' : '0')) }).ToArray()
        };

        /// <summary>Loads a save into a new village. Throws when it does not fit this version, before anything is changed. One from before free building is turned into its buildings, people and player.</summary>
        public void Load(SaveData d)
        {
            if (d == null || d.version < 1 || d.version > 3 || d.upgrades == null || d.upgrades.Length != upgrades.Length || d.stations == null || d.stations.Length > stations.Length) throw new FormatException("Unknown save");
            if (d.version == 1) Convert(d); else if (d.version == 2 && d.epoch >= 5) d.epoch += 5;   // five epochs have come in between the craft village and the timber house
            if (d.sites == null || d.folk == null || d.heroes == null || d.heroes.Length == 0 || d.epoch < 0 || d.epoch > Plans.EpochNames.Length) throw new FormatException("Unknown save");
            var read = new List<Site>();
            foreach (var s in d.sites)
            {
                var plan = Plans.Find(s.kind) == null ? null : Plans.Sized(s.kind, s.cut);
                if (plan == null || s.done == null || s.done.Length != plan.slots.Count) throw new FormatException("Unknown building");
                var site = new Site(s.id, plan.At(new Vector3(s.x, 0, s.z), s.yaw));
                for (int k = 0; k < s.done.Length; k++) if (s.done[k] == '1') site.Mark(k);
                site.grown = Mathf.Clamp01(s.grown); site.baked = Mathf.Clamp01(s.baked); site.grain = Mathf.Max(0, s.grain);
                read.Add(site);
            }
            foreach (var h in d.heroes) if (h.strength < 1 || h.carry == null || h.carry.Length > Goods) throw new FormatException("Unknown player");
            foreach (var h in d.heaps ?? Array.Empty<Heap>()) if (h.goods == null || h.goods.Length > Goods || float.IsNaN(h.x + h.z)) throw new FormatException("Unknown heap");
            foreach (var p in d.folk) if (p.job >= jobs.Length) throw new FormatException("Unknown task");
            sites.AddRange(read); foreach (var s in read) Placed += s.DoneCount;
            heroes.Clear(); heroes.AddRange(d.heroes); foreach (var h in heroes) Array.Resize(ref h.carry, Goods);
            heaps.AddRange(d.heaps ?? Array.Empty<Heap>()); foreach (var h in heaps) Array.Resize(ref h.goods, Goods);   // older saves have none
            folk.AddRange(d.folk); foreach (var p in folk) if (p.job >= 0) jobs[p.job]++;
            Shells = d.shells; Bread = d.bread; Epoch = d.epoch; paid = d.paid; nextSite = d.nextSite; nextPerson = d.nextPerson;
            d.upgrades.CopyTo(upgrades, 0);
            for (int i = 0; i < d.stations.Length; i++) stations[i].data = d.stations[i];
            Ways();
        }

        /// <summary>Rewrites a save of the fixed village. Buildings that were not begun yet are left out, now everybody chooses their place.</summary>
        void Convert(SaveData d)
        {
            var first = Plans.First();
            if (d.buildings == null || d.buildings.Length > first.Count || d.jobs == null || d.jobs.Length > jobs.Length || d.carry == null || d.strength < 1) throw new FormatException("Unknown save");
            var kept = new List<SiteData>(); var people = new List<Person>(); int placed = 0; bool whole = true;
            for (int i = 0; i < d.buildings.Length; i++)
            {
                var p = first[i];
                if (d.buildings[i].Length != p.slots.Count) throw new FormatException("Unknown building");
                bool done = d.buildings[i].IndexOf('0') < 0;
                foreach (char c in d.buildings[i]) if (c == '1') placed++;
                if (done) for (int k = 0; k < p.villagers; k++) people.Add(new Person { n = people.Count, home = kept.Count, left = B.wishPause * (0.3f + 0.2f * k) });
                if (d.buildings[i].IndexOf('1') >= 0) kept.Add(new SiteData { kind = p.id, id = kept.Count, x = p.pos.x, z = p.pos.z, yaw = p.yaw, done = d.buildings[i] });
                whole &= done;
                // an epoch was over when all its buildings stood
                if (whole && (i + 1 == first.Count || first[i + 1].epoch > p.epoch)) d.epoch = p.epoch + 1;
            }
            int free = 0;
            for (int j = 0; j < d.jobs.Length; j++) for (int k = 0; k < d.jobs[j] && free < people.Count; k++) people[free++].job = j;
            while (d.paid < B.milestones.Length && B.milestones[d.paid] <= placed) d.paid++;
            d.sites = kept.ToArray(); d.folk = people.ToArray(); d.nextSite = kept.Count; d.nextPerson = people.Count;
            d.heroes = new[] { new Hero { strength = d.strength, xp = d.xp, carry = d.carry, cold = d.cold, at = d.player } };
        }
    }
}
