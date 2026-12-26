using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace Villages
{
    /// <summary>A player in the world, here or on another computer.</summary>
    public class Someone
    {
        public int hero; public string name = ""; public Vector3 at, speed; public float cold, yaw;
        /// <summary>What they carry on top and how much, and whether they swing the tool or sit.</summary>
        public Item item; public int count; public bool works, sits; public Gear tool;
        /// <summary>The figure they have chosen, 0 for any.</summary>
        public int look;

        public void Write(BinaryWriter w)
        {
            w.Write((sbyte)hero); w.Write(at.x); w.Write(at.y); w.Write(at.z); w.Write((sbyte)Mathf.Clamp(speed.x * 10, -127, 127)); w.Write((sbyte)Mathf.Clamp(speed.z * 10, -127, 127));
            w.Write((byte)(Mathf.Repeat(yaw, 360) / 360 * 255)); w.Write((byte)(Mathf.Clamp01(cold) * 255)); w.Write((byte)item); w.Write((byte)Mathf.Min(count, 127)); w.Write((byte)((works ? 1 : 0) | (sits ? 2 : 0) | (int)tool << 2)); w.Write((byte)look);
        }
        public void Read(BinaryReader r)
        {
            hero = r.ReadSByte(); at = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); speed = new Vector3(r.ReadSByte(), 0, r.ReadSByte()) / 10f;
            yaw = r.ReadByte() / 255f * 360; cold = r.ReadByte() / 255f; item = (Item)Mathf.Min(r.ReadByte(), Village.Goods - 1); count = r.ReadByte(); int does = r.ReadByte(); works = (does & 1) > 0; sits = (does & 2) > 0; tool = (Gear)Mathf.Min(does >> 2, (int)Gear.Mallet); look = r.ReadByte();
        }
    }

    /// <summary>
    /// Up to four players in one village. The host has the village: guests ask for changes, the host tries them by the rules and tells everybody what
    /// happened, in the same order. Where players, villagers and animals are is sent many times a second and may get lost.
    /// </summary>
    public class Party : IDisposable
    {
        public const int Most = 4, Version = 7;
        enum Kind : byte { Hello, Welcome, Refused, Do, Me, World }

        class Peer { public Someone one; public string id; }

        public readonly Link link;
        /// <summary>Everybody else who plays along.</summary>
        public readonly List<Someone> others = new List<Someone>();
        /// <summary>A host lets a guest in with this save. A guest gets it: their number among the players and the village.</summary>
        public Func<string> Pack; public Action<int, string> Welcomed;
        public Action<Someone> Came, Went;
        /// <summary>The connection is over; the reason is an English line, or null.</summary>
        public Action<string> Lost;
        /// <summary>Villagers, animals and the time of day, written by the host and read by the guests.</summary>
        public Action<BinaryWriter> Tell; public Action<BinaryReader> Hear;

        readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>(); readonly Queue<(Op op, int sum)> waiting = new Queue<(Op, int)>();
        readonly string id, name; Village village; bool over;
        public bool Host => link.Host;
        /// <summary>True once a guest is in the village of the host.</summary>
        public bool Inside => village != null;

        public Party(Link link, string id, string name)
        {
            this.link = link; this.id = id; this.name = name;
            link.In = who => { if (!Host) Send(0, Kind.Hello, true, w => { w.Write(Version); w.Write(id); w.Write(name); }); };
            link.Got = (who, data) => { try { using var r = new BinaryReader(new MemoryStream(data)); Read(who, (Kind)r.ReadByte(), r); } catch (Exception e) when (e is IOException or FormatException or ArgumentException or InvalidDataException) { link.Drop(who); } };
            link.Out = who => { if (Host) Left(who); else End(village == null ? "Nobody answers there" : "The village was closed"); };
        }

        /// <summary>Connects it with the village. A guest catches up on what happened while the world was built.</summary>
        public void Enter(Village v)
        {
            if (village != null) village.Applied -= Pass;
            village = v;
            if (Host) { v.Applied += Pass; return; }
            v.Ask = op => Send(0, Kind.Do, true, op.Write);
            while (waiting.Count > 0) { var (op, sum) = waiting.Dequeue(); Follow(op, sum); }
        }

        void Pass(Op op) { foreach (int who in peers.Keys) Send(who, Kind.Do, true, w => { op.Write(w); w.Write(village.Sum); }); }

        void Follow(Op op, int sum)
        {
            village.Apply(op);
            if (village.Sum == sum || over) return;
            // should never happen; a guest who sees another village than the host fetches it anew
            Debug.LogWarning("The village differs from the host's after " + op.what); village = null; waiting.Clear(); Send(0, Kind.Hello, true, w => { w.Write(Version); w.Write(id); w.Write(name); });
        }

        public void Pump() { if (!over) link.Pump(); }

        /// <summary>Tells the others where this player is, and as a host all the rest too. Call it about ten times a second.</summary>
        public void Share(Someone me)
        {
            if (!Host) { if (village != null) Send(0, Kind.Me, false, me.Write); return; }
            foreach (var (who, p) in peers) Send(who, Kind.World, false, w =>
            {
                w.Write((byte)peers.Count); me.Write(w); w.Write(name); foreach (var o in peers.Values) if (o != p) { o.one.Write(w); w.Write(o.one.name); }
                Tell?.Invoke(w);
            });
        }

        void Send(int to, Kind kind, bool sure, Action<BinaryWriter> fill) { using var m = new MemoryStream(); using var w = new BinaryWriter(m); w.Write((byte)kind); fill(w); w.Flush(); link.Send(to, m.ToArray(), sure); }

        void Read(int who, Kind kind, BinaryReader r)
        {
            if (Host) switch (kind)
            {
                case Kind.Hello: Let(who, r.ReadInt32(), r.ReadString(), r.ReadString()); break;
                case Kind.Me: if (peers.TryGetValue(who, out var p)) { int seat = p.one.hero; p.one.Read(r); p.one.hero = seat; village.heroes[seat].at = p.one.at; village.heroes[seat].cold = p.one.cold; } break;
                case Kind.Do: if (peers.TryGetValue(who, out var q)) { var op = Op.Read(r); op.who = q.one.hero; if (Allowed(op)) village.Do(op); } break;
            }
            else switch (kind)
            {
                case Kind.Welcome: int me = r.ReadInt32(); string save = Unzip(r.ReadBytes(r.ReadInt32())); Welcomed?.Invoke(me, save); break;
                case Kind.Refused: End(r.ReadString()); break;
                case Kind.Do: var done = Op.Read(r); int sum = r.ReadInt32(); if (village != null) Follow(done, sum); else waiting.Enqueue((done, sum)); break;
                case Kind.World:
                    int n = r.ReadByte(); var here = new HashSet<int>();
                    for (int i = 0; i < n; i++) { var s = new Someone(); s.Read(r); s.name = r.ReadString(); here.Add(s.hero); Place(s); }
                    foreach (var o in others.FindAll(o => !here.Contains(o.hero))) { others.Remove(o); Went?.Invoke(o); }
                    if (village != null) Hear?.Invoke(r);
                    break;
            }
        }

        void Place(Someone s)
        {
            var known = others.Find(o => o.hero == s.hero);
            if (known == null) { others.Add(s); Came?.Invoke(s); return; }
            known.name = s.name; known.at = s.at; known.speed = s.speed; known.yaw = s.yaw; known.cold = s.cold; known.item = s.item; known.count = s.count; known.works = s.works; known.tool = s.tool; known.sits = s.sits; known.look = s.look;
        }

        /// <summary>Guests may do what their hands can do. What villagers think and say comes from the host.</summary>
        static bool Allowed(Op op) => op.what is Deed.Part or Deed.Found or Deed.Raze or Deed.Gather or Deed.Put or Deed.Take or Deed.Help or Deed.Drop or Deed.Buy or Deed.Job or Deed.Give or Deed.Greet or Deed.Fell or Deed.Wave or Deed.Stroke or Deed.Throw or Deed.Tag or Deed.Lift or Deed.Reap or Deed.Stoke;

        void Let(int who, int version, string key, string called)
        {
            string why = version != Version ? "The host plays another version of the game" : !peers.ContainsKey(who) && peers.Count >= Most - 1 ? "The village is full" : key.Length is 0 or > 64 || called.Length > 32 ? "The host plays another version of the game" : null;
            if (why != null) { Send(who, Kind.Refused, true, w => w.Write(why)); link.Drop(who); return; }
            // the same player twice, for example in a test on one computer
            while (key == id || Taken(key, who)) key += "+";
            int seat = -1; Action<int> note = s => seat = s; village.Joined += note;
            peers.Remove(who); village.Do(new Op { what = Deed.Join, who = -1, text = key }); village.Joined -= note;
            var one = others.Find(o => o.hero == seat); bool fresh = one == null; if (fresh) others.Add(one = new Someone { hero = seat }); one.name = called; one.at = village.heroes[seat].at;
            var data = Zip(Pack()); Send(who, Kind.Welcome, true, w => { w.Write(seat); w.Write(data.Length); w.Write(data); });
            peers[who] = new Peer { one = one, id = key };
            if (fresh) Came?.Invoke(one);
        }
        bool Taken(string key, int but) { foreach (var (who, p) in peers) if (who != but && p.id == key) return true; return false; }

        void Left(int who) { if (!peers.Remove(who, out var p)) return; others.Remove(p.one); Went?.Invoke(p.one); }
        void End(string why) { if (over) return; over = true; link.Dispose(); Lost?.Invoke(why); }
        public void Dispose() { over = true; if (village != null) village.Applied -= Pass; link.Dispose(); }

        static byte[] Zip(string text) { using var m = new MemoryStream(); using (var z = new GZipStream(m, System.IO.Compression.CompressionLevel.Fastest)) { var b = Encoding.UTF8.GetBytes(text); z.Write(b, 0, b.Length); } return m.ToArray(); }
        static string Unzip(byte[] data) { using var z = new GZipStream(new MemoryStream(data), CompressionMode.Decompress); using var r = new StreamReader(z, Encoding.UTF8); return r.ReadToEnd(); }
    }
}
