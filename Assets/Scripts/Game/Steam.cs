#if UNITY_STANDALONE_WIN
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Steamworks;
using Steamworks.Data;
using UnityEngine;

namespace Villages
{
    /// <summary>Steam, if it runs: invitations through a lobby that only friends see, and the line through Valve's relay, so nobody has to open ports or shows an address.</summary>
    public static class Steam
    {
        // shortcut: 480 is Valve's public test app, on Steam it shows as "Spacewar"; put the game's own number here once it has one.
        const uint App = 480;
        static Lobby? lobby; static bool tried;

        public static bool Ready => tried && SteamClient.IsValid;
        public static string Id => Ready ? SteamClient.SteamId.ToString() : "";
        public static string Name => Ready ? SteamClient.Name : "";
        /// <summary>The player wants to go to this host: an invitation was accepted, here or before the game started.</summary>
        public static event Action<ulong> Called;

        /// <summary>Connects with Steam once. Without Steam the game runs as before. With the test number it waits until the player asks to play together, because friends would read "Spacewar".</summary>
        public static void Begin(bool asked = false)
        {
            if (tried || ShotRun.Requested || Probe.Requested || App == 480 && !asked && Array.IndexOf(Environment.GetCommandLineArgs(), "+connect_lobby") < 0) return;
            tried = true;
            try
            {
                SteamClient.Init(App, false);
                SteamNetworkingUtils.InitRelayNetworkAccess();
                SteamFriends.OnGameLobbyJoinRequested += (l, _) => Join(l.Id);
                var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "+connect_lobby") + 1;
                if (i > 0 && i < args.Length && ulong.TryParse(args[i], out ulong id)) Join(id);
            }
            catch (Exception e) { Debug.Log("Without Steam: " + e.Message); }
        }

        public static void Tick() { if (Ready) SteamClient.RunCallbacks(); }
        public static void End() { Close(); if (Ready) SteamClient.Shutdown(); }

        static async void Join(SteamId id)
        {
            try
            {
                Close(); var l = await SteamMatchmaking.JoinLobbyAsync(id);
                if (l == null) { Called?.Invoke(0); return; }
                lobby = l; Called?.Invoke(l.Value.Owner.Id);
            }
            catch (Exception e) { Debug.LogWarning(e); }
        }

        /// <summary>Opens a lobby that friends can join from their list, and the socket behind it.</summary>
        public static Link Open()
        {
            var link = new SteamLink(); _ = Lobby(link);
            return link;
        }

        static async Task Lobby(SteamLink link)
        {
            try
            {
                var l = await SteamMatchmaking.CreateLobbyAsync(Party.Most);
                if (l == null || link.Closed) { l?.Leave(); return; }
                l.Value.SetFriendsOnly(); l.Value.SetJoinable(true); lobby = l; if (asked) Invite();
            }
            catch (Exception e) { Debug.LogWarning(e); }
        }

        static bool asked;
        /// <summary>Opens the friends list of Steam for an invitation, as soon as the lobby stands.</summary>
        public static void Invite() { asked = lobby == null; if (lobby is Lobby l) SteamFriends.OpenGameInviteOverlay(l.Id); }

        /// <summary>Friends and whoever sits in the lobby may come in.</summary>
        internal static bool Knows(SteamId id) => new Friend(id).IsFriend || lobby is Lobby l && l.Members.Any(m => m.Id == id);

        public static void Close() { asked = false; lobby?.Leave(); lobby = null; }
    }

    /// <summary>The line through Steam.</summary>
    public class SteamLink : Link, ISocketManager, IConnectionManager
    {
        readonly SocketManager door; readonly ConnectionManager way; readonly Dictionary<int, Connection> peers = new Dictionary<int, Connection>();
        int next; public bool Closed { get; private set; }
        public override bool Host => door != null;

        public SteamLink() => (door = SteamNetworkingSockets.CreateRelaySocket<SocketManager>()).Interface = this;
        public SteamLink(ulong host) => (way = SteamNetworkingSockets.ConnectRelay<ConnectionManager>(host)).Interface = this;

        int Who(Connection c) { foreach (var (n, p) in peers) if (p.Id == c.Id) return n; return -1; }

        void ISocketManager.OnConnecting(Connection c, ConnectionInfo info) { if (Steam.Knows(info.Identity.SteamId)) c.Accept(); else c.Close(); }
        void ISocketManager.OnConnected(Connection c, ConnectionInfo info) { peers[next] = c; In?.Invoke(next++); }
        void ISocketManager.OnDisconnected(Connection c, ConnectionInfo info) { int who = Who(c); c.Close(); if (peers.Remove(who)) Out?.Invoke(who); }
        void ISocketManager.OnMessage(Connection c, NetIdentity identity, IntPtr data, int size, long number, long time, int channel) { int who = Who(c); if (who >= 0) Got?.Invoke(who, Copy(data, size)); }

        void IConnectionManager.OnConnecting(ConnectionInfo info) { }
        void IConnectionManager.OnConnected(ConnectionInfo info) { peers[0] = way.Connection; In?.Invoke(0); }
        void IConnectionManager.OnDisconnected(ConnectionInfo info) { peers.Clear(); Out?.Invoke(0); }
        void IConnectionManager.OnMessage(IntPtr data, int size, long number, long time, int channel) => Got?.Invoke(0, Copy(data, size));

        static byte[] Copy(IntPtr data, int size) { var b = new byte[size]; Marshal.Copy(data, b, 0, size); return b; }

        public override void Send(int to, byte[] data, bool sure) { if (peers.TryGetValue(to, out var c)) c.SendMessage(data, sure ? SendType.Reliable : SendType.Unreliable); }
        public override void Drop(int who) { if (!peers.Remove(who, out var c)) return; c.Close(true); Out?.Invoke(who); }
        public override void Pump() { if (Closed) return; door?.Receive(); if (!Closed) way?.Receive(); }
        public override void Dispose() { if (Closed) return; Closed = true; foreach (var c in peers.Values.ToList()) c.Close(true); peers.Clear(); door?.Close(); way?.Close(); }
    }
}
#else
using System;

namespace Villages
{
    /// <summary>On systems without the Steam library nobody is there.</summary>
    public static class Steam
    {
        public static bool Ready => false; public static string Id => ""; public static string Name => ""; public static event Action<ulong> Called { add { } remove { } }
        public static void Begin(bool asked = false) { } public static void Tick() { } public static void End() { } public static Link Open() => null; public static void Invite() { } public static void Close() { }
    }
}
#endif
