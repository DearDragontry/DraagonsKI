using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>Saved game. Fields are public for JsonUtility.</summary>
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string[] buildings;
        public int shells, strength, xp;
        public int[] upgrades, jobs, carry;
        public StationData[] stations;
        public float cold, time;
        public Vector3 player;
    }

    [Serializable]
    public class StationData { public List<float> working = new List<float>(); public int ready; }

    /// <summary>A workplace: turns one raw good into a building part over time.</summary>
    public class Station
    {
        public readonly Item raw, product;
        public StationData data = new StationData();
        readonly Village village;

        public Station(Village v, Item raw, Item product) { village = v; this.raw = raw; this.product = product; }

        public int Free => village.StationSlots - data.working.Count - data.ready;
        public bool Put() { if (Free <= 0) return false; data.working.Add(0); return true; }
        public bool Take() { if (data.ready <= 0) return false; data.ready--; return true; }

        public void Tick(float dt)
        {
            for (int i = data.working.Count - 1; i >= 0; i--)
            {
                data.working[i] += dt * village.ProcessSpeed / village.B.processSeconds;
                if (data.working[i] < 1) continue;
                data.working.RemoveAt(i);
                data.ready++;
            }
        }
    }

    /// <summary>A building under construction: which parts of the plan are placed.</summary>
    public class Site
    {
        public readonly Plan plan;
        public readonly bool[] done;
        public int DoneCount { get; private set; }

        public Site(Plan p) { plan = p; done = new bool[p.slots.Count]; }

        public bool Complete => DoneCount == done.Length;

        /// <summary>First phase with an open part, or the number of phases when complete.</summary>
        public int Phase
        {
            get
            {
                int min = plan.phases.Length;
                for (int i = 0; i < done.Length; i++) if (!done[i]) min = Mathf.Min(min, plan.slots[i].phase);
                return min;
            }
        }

        public bool IsOpen(int i) => !done[i] && plan.slots[i].phase == Phase;
        internal void Mark(int i) { if (done[i]) return; done[i] = true; DoneCount++; }
        public Vector3 ToWorld(Vector3 local) => plan.pos + Quaternion.Euler(0, plan.yaw, 0) * local;
    }

    /// <summary>All rules of the game without any scene objects, so they can be tested on their own.</summary>
    public class Village
    {
        public readonly Balance B;
        public readonly List<Site> sites = new List<Site>();
        public readonly Station[] stations;
        public readonly int[] carry = new int[Enum.GetValues(typeof(Item)).Length];
        public readonly int[] upgrades;
        /// <summary>Villagers per chain: wood, rods, clay, reed, stone.</summary>
        public readonly int[] jobs = new int[JobRaw.Length];
        public static readonly Item[] JobRaw = { Item.Log, Item.Rods, Item.Clay, Item.Reed, Item.Stone };

        public int Shells { get; private set; }
        public int Strength { get; private set; } = 1;
        public int Xp { get; private set; }
        public int Placed { get; private set; }
        public int Total { get; private set; }
        public int Epoch { get; private set; }

        public event Action<Site, int> PartPlaced;
        public event Action<Site> SiteDone;
        public event Action<int> EpochDone, Milestone, StrengthUp;

        public Village(Balance b)
        {
            B = b;
            upgrades = new int[b.upgrades.Length];
            foreach (var p in Plans.All()) { sites.Add(new Site(p)); Total += p.slots.Count; }
            stations = new[] { new Station(this, Item.Log, Item.Post), new Station(this, Item.Clay, Item.Daub), new Station(this, Item.Reed, Item.Thatch), new Station(this, Item.Clay, Item.Tile) };
        }

        public bool Won => Epoch >= Plans.EpochNames.Length;
        public bool Active(Site s) => s.plan.epoch <= Epoch;

        // ---------- upgrades ----------
        float Up(string id)
        {
            int i = Array.FindIndex(B.upgrades, u => u.id == id);
            return upgrades[i] * B.upgrades[i].step;
        }
        public int Capacity => B.baseCarry + B.carryPerStrength * (Strength - 1) + (int)Up("basket");
        public float GatherSpeed => 1 + Up("axe");
        public float WalkSpeed => B.walkSpeed * (1 + Up("shoes"));
        public int StationSlots => B.stationSlots + (int)Up("slots");
        public float ProcessSpeed => 1 + Up("lore");
        public int PartsPerClick => 1 + (int)Up("hands");
        public float VillagerPace => 1 + Up("songs");

        public int Price(int i) => (int)Math.Round(B.upgrades[i].price * Math.Pow(B.priceGrowth, upgrades[i]));
        public bool CanBuy(int i) => upgrades[i] < B.upgrades[i].max && Placed >= B.upgrades[i].unlock && Shells >= Price(i);
        public bool Buy(int i)
        {
            if (!CanBuy(i)) return false;
            Shells -= Price(i);
            upgrades[i]++;
            return true;
        }

        // ---------- carrying ----------
        public int Carried { get { int n = 0; foreach (int c in carry) n += c; return n; } }
        public int Room => Capacity - Carried;
        public void DropAll() => Array.Clear(carry, 0, carry.Length);

        public void Gather(Item item, int n)
        {
            carry[(int)item] += Mathf.Min(n, Room);
            Xp += B.xpPerGather;
            while (Xp >= Balance.XpForLevel(Strength)) { Xp -= Balance.XpForLevel(Strength); Strength++; StrengthUp?.Invoke(Strength); }
        }

        // ---------- building ----------
        /// <summary>Places one part and pays for it. False when the part is not open.</summary>
        public bool Place(Site s, int slot)
        {
            if (!Active(s) || !s.IsOpen(slot)) return false;
            s.Mark(slot);
            Placed++;
            Shells += B.values[(int)s.plan.slots[slot].item];
            PartPlaced?.Invoke(s, slot);
            if (Array.IndexOf(B.milestones, Placed) >= 0) { Shells += Balance.MilestoneReward(Placed); Milestone?.Invoke(Placed); }
            if (!s.Complete) return true;
            SiteDone?.Invoke(s);
            if (EpochComplete(Epoch))
            {
                Shells += Mathf.RoundToInt(Placed * B.epochRewardShare);
                Epoch++;
                EpochDone?.Invoke(Epoch - 1);
            }
            return true;
        }

        bool EpochComplete(int e) => sites.TrueForAll(s => s.plan.epoch != e || s.Complete);

        /// <summary>Nearest open part that needs this good, or null.</summary>
        public Site FindOpen(Item item, Vector3 from, out int slot)
        {
            Site best = null; slot = -1; float bestD = float.MaxValue;
            foreach (var s in sites)
            {
                if (!Active(s) || s.Complete) continue;
                int phase = s.Phase;
                for (int i = 0; i < s.done.Length; i++)
                {
                    if (s.done[i] || s.plan.slots[i].phase != phase || s.plan.slots[i].item != item) continue;
                    float d = (s.ToWorld(s.plan.slots[i].Center) - from).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = s; slot = i; }
                }
            }
            return best;
        }

        // ---------- villagers ----------
        public int Population { get { int n = 0; foreach (var s in sites) if (s.Complete) n += s.plan.villagers; return n; } }
        public int Idle { get { int n = Population; foreach (int j in jobs) n -= j; return n; } }
        public bool Assign(int job, int delta)
        {
            if (delta > Idle || jobs[job] + delta < 0) return false;
            jobs[job] += delta;
            return true;
        }
        /// <summary>The workplace for a raw good. Clay has two: the one whose product is needed right now, otherwise the first.</summary>
        public Station StationFor(Item raw) => Array.Find(stations, s => s.raw == raw && FindOpen(s.product, Vector3.zero, out _) != null) ?? Array.Find(stations, s => s.raw == raw);

        // ---------- saving ----------
        public SaveData Save()
        {
            var d = new SaveData { shells = Shells, strength = Strength, xp = Xp, upgrades = upgrades, jobs = jobs, carry = carry };
            d.buildings = sites.ConvertAll(s => new string(Array.ConvertAll(s.done, x => x ? '1' : '0'))).ToArray();
            d.stations = Array.ConvertAll(stations, s => s.data);
            return d;
        }

        /// <summary>Loads a save. Throws when it does not fit this version, before anything is changed. One from before the last two epochs is shorter and simply has none of their buildings, goods and workplaces.</summary>
        public void Load(SaveData d)
        {
            if (d == null || d.version != 1 || d.buildings == null || d.buildings.Length > sites.Count || d.upgrades == null || d.upgrades.Length != upgrades.Length
                || d.jobs == null || d.jobs.Length > jobs.Length || d.carry == null || d.carry.Length > carry.Length || d.stations == null || d.stations.Length > stations.Length
                || d.strength < 1) throw new FormatException("Unbekannter Spielstand");
            for (int i = 0; i < d.buildings.Length; i++) if (d.buildings[i].Length != sites[i].done.Length) throw new FormatException("Unbekannter Bauplan");
            for (int i = 0; i < d.buildings.Length; i++)
                for (int k = 0; k < d.buildings[i].Length; k++) if (d.buildings[i][k] == '1') { sites[i].Mark(k); Placed++; }
            while (!Won && EpochComplete(Epoch)) Epoch++;
            Shells = d.shells; Strength = d.strength; Xp = d.xp;
            d.upgrades.CopyTo(upgrades, 0); d.jobs.CopyTo(jobs, 0); d.carry.CopyTo(carry, 0);
            for (int i = 0; i < d.stations.Length; i++) stations[i].data = d.stations[i];
        }
    }
}
