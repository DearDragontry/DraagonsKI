using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Villages
{
    /// <summary>
    /// A line between computers that carries whole messages in order. For a host every guest is a number, for a guest the host is number 0.
    /// Everything is reported from inside <see cref="Pump"/>, so the game never sees another thread.
    /// </summary>
    public abstract class Link : IDisposable
    {
        public const int Largest = 4 << 20;
        /// <summary>Somebody is connected, has sent something, or is gone.</summary>
        public Action<int> In; public Action<int, byte[]> Got; public Action<int> Out;
        public abstract bool Host { get; }
        /// <summary>Sends to one. What is not <paramref name="sure"/> may get lost and is not worth waiting for.</summary>
        public abstract void Send(int to, byte[] data, bool sure);
        public abstract void Drop(int who);
        public abstract void Pump();
        public abstract void Dispose();
    }

    /// <summary>The line without Steam: straight to an address, at home or for tests.</summary>
    public class DirectLink : Link
    {
        public const int Port = 27418;
        class Peer { public TcpClient line; public readonly BlockingCollection<byte[]> post = new BlockingCollection<byte[]>(); public bool gone; }

        readonly TcpListener door; readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>(); readonly ConcurrentQueue<Action> events = new ConcurrentQueue<Action>();
        int next; volatile bool closed;
        public override bool Host => door != null;

        /// <summary>Opens the door for guests, or only for this computer.</summary>
        public DirectLink(int port, bool here = false)
        {
            door = new TcpListener(here ? IPAddress.Loopback : IPAddress.Any, port); door.Start();
            Run(() => { while (!closed) { var line = door.AcceptTcpClient(); events.Enqueue(() => Add(line)); } });
        }

        /// <summary>Goes to a host. Reports <see cref="Link.Out"/> when nobody answers.</summary>
        public DirectLink(string address, int port)
        {
            Run(() =>
            {
                var line = new TcpClient();
                try { if (!line.ConnectAsync(address, port).Wait(6000)) throw new TimeoutException(); events.Enqueue(() => Add(line)); }
                catch (Exception) { line.Dispose(); events.Enqueue(() => Out?.Invoke(0)); }
            });
        }

        static void Run(Action work) => new Thread(() => { try { work(); } catch (Exception) { /* the line is closed */ } }) { IsBackground = true }.Start();

        void Add(TcpClient line)
        {
            if (closed) { line.Dispose(); return; }
            int who = next++; var peer = peers[who] = new Peer { line = line }; line.NoDelay = true; var stream = line.GetStream();
            Run(() => { foreach (var data in peer.post.GetConsumingEnumerable()) { stream.Write(BitConverter.GetBytes(data.Length), 0, 4); stream.Write(data, 0, data.Length); } line.Close(); });
            Run(() =>
            {
                try
                {
                    var r = new BinaryReader(stream);
                    while (true)
                    {
                        int size = r.ReadInt32(); if (size < 1 || size > Largest) break;
                        var data = r.ReadBytes(size); if (data.Length < size) break;
                        events.Enqueue(() => { if (!peer.gone) Got?.Invoke(who, data); });
                    }
                }
                finally { events.Enqueue(() => Lose(who)); }
            });
            In?.Invoke(who);
        }

        void Lose(int who) { if (!peers.Remove(who, out var p)) return; p.gone = true; p.post.CompleteAdding(); Out?.Invoke(who); }

        public override void Send(int to, byte[] data, bool sure) { if (peers.TryGetValue(to, out var p) && (sure || p.post.Count < 20)) p.post.Add(data); }
        /// <summary>Says goodbye: what is already on its way still arrives.</summary>
        public override void Drop(int who) => Lose(who);
        public override void Pump() { while (events.TryDequeue(out var e)) e(); }
        public override void Dispose()
        {
            closed = true; door?.Stop();
            foreach (var p in peers.Values) { p.gone = true; p.post.CompleteAdding(); }
            peers.Clear();
        }
    }
}
