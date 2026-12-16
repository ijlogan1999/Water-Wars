// NetTransport.cs
// ---------------------------------------------------------------------------
// A "transport" is the pipe that carries packets between computers. The game
// has two, and the rest of the online code doesn't care which one is in use:
//
//   SteamTransport (SteamTransport.cs)  through Steam, so friends anywhere can
//       join you with no router setup. Needs the Steamworks.NET plugin.
//   LanTransport (this file)            a plain direct connection. Works with
//       nothing installed: two copies of the game on one PC (address
//       127.0.0.1), or PCs on the same Wi-Fi. Over the internet it only works
//       if the host forwards port 7777 on their router.
//
// Every other computer in the game is a "peer" with a number. For someone who
// joined a game, the host is always peer 0.
// ---------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace WaterWars
{
    public abstract class NetTransport
    {
        public Action<int> PeerConnected;                 // peer
        public Action<int, string> PeerDisconnected;      // peer, why (may be null)
        public Action<int, byte[], int> Data;             // peer, bytes, how many

        public abstract string Kind { get; }              // "Steam" or "Direct"
        public abstract string LocalName { get; }         // what to call the person at this computer
        public abstract bool StartHost(out string error);
        public abstract bool StartClient(string address, out string error);
        public abstract void Poll();                      // call every frame
        public abstract void Send(int peer, byte[] data, int length, bool reliable);
        public abstract void Disconnect(int peer);
        public abstract void Shutdown();
        public virtual string PeerName(int peer) { return null; }
        /// A line for the host's screen about how friends can get in.
        public virtual string HostHint { get { return ""; } }
    }

    public class LanTransport : NetTransport
    {
        public const int Port = 7777;
        const int MaxPacket = 1 << 20;

        class Peer
        {
            public int Id;
            public Socket Socket;
            public byte[] In = new byte[8192];
            public int InLength;
            public byte[] Out = new byte[8192];
            public int OutLength;
            public bool Dead;
            public string Why;
        }

        readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        readonly List<Peer> scratch = new List<Peer>();
        TcpListener listener;
        int nextId = 1;
        byte[] packet = new byte[8192];

        // Joining: the connection being made, and when to give up.
        Socket connecting;
        IAsyncResult connectResult;
        double connectDeadline;
        static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

        public string PlayerName = "Player";
        public override string Kind { get { return "Direct"; } }
        public override string LocalName { get { return PlayerName; } }

        public override string HostHint
        {
            get
            {
                return "Direct connection on port " + Port + ". Second copy on this PC: join 127.0.0.1. " +
                       "Another PC on your Wi-Fi: join " + LocalAddress() + ".";
            }
        }

        /// This PC's address on the home network (for the host's screen).
        public static string LocalAddress()
        {
            try
            {
                // Asking which network card would be used to reach the internet. Nothing is sent.
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect("8.8.8.8", 65530);
                    var ep = s.LocalEndPoint as IPEndPoint;
                    if (ep != null) return ep.Address.ToString();
                }
            }
            catch (Exception) { }
            return "this PC's IP address";
        }

        public override bool StartHost(out string error)
        {
            error = null;
            try
            {
                listener = new TcpListener(IPAddress.Any, Port);
                listener.Start();
                return true;
            }
            catch (Exception e)
            {
                listener = null;
                error = "Couldn't open port " + Port + " (" + e.Message + "). Is another copy already hosting on this PC?";
                return false;
            }
        }

        public override bool StartClient(string address, out string error)
        {
            error = null;
            try
            {
                address = (address ?? "").Trim();
                if (address == "") address = "127.0.0.1";
                connecting = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                connecting.NoDelay = true;
                connectResult = connecting.BeginConnect(address, Port, null, null);
                connectDeadline = clock.Elapsed.TotalSeconds + 6.0;
                return true;
            }
            catch (Exception e)
            {
                connecting = null;
                error = "Couldn't connect to " + address + " (" + e.Message + ")";
                return false;
            }
        }

        public override void Poll()
        {
            // ---- Joining: has the connection finished? ---------------------------
            if (connecting != null)
            {
                if (connectResult.IsCompleted)
                {
                    var sock = connecting;
                    connecting = null;
                    try
                    {
                        sock.EndConnect(connectResult);
                        AddPeer(0, sock);
                        if (PeerConnected != null) PeerConnected(0);
                    }
                    catch (Exception e)
                    {
                        if (PeerDisconnected != null) PeerDisconnected(0, "Couldn't connect: " + e.Message);
                    }
                }
                else if (clock.Elapsed.TotalSeconds > connectDeadline)
                {
                    try { connecting.Close(); } catch (Exception) { }
                    connecting = null;
                    if (PeerDisconnected != null) PeerDisconnected(0, "Couldn't connect: nobody answered at that address.");
                }
            }

            // ---- Hosting: let new people in ----------------------------------------
            if (listener != null)
            {
                try
                {
                    while (listener.Pending())
                    {
                        var sock = listener.AcceptSocket();
                        sock.NoDelay = true;
                        int id = nextId++;
                        AddPeer(id, sock);
                        if (PeerConnected != null) PeerConnected(id);
                    }
                }
                catch (Exception e) { Debug.LogWarning("Water Wars online: " + e.Message); }
            }

            // ---- Read what arrived, send what's waiting ---------------------------
            scratch.Clear();
            scratch.AddRange(peers.Values);
            foreach (var p in scratch)
            {
                if (!p.Dead) Read(p);
                if (!p.Dead) Flush(p);
            }
            foreach (var p in scratch)
            {
                if (!p.Dead) continue;
                if (!peers.Remove(p.Id)) continue;
                try { p.Socket.Close(); } catch (Exception) { }
                if (PeerDisconnected != null) PeerDisconnected(p.Id, p.Why);
            }
        }

        void AddPeer(int id, Socket sock)
        {
            sock.Blocking = false;
            peers[id] = new Peer { Id = id, Socket = sock };
        }

        void Read(Peer p)
        {
            try
            {
                // A socket that is "readable" with nothing to read has been closed by the other side.
                if (p.Socket.Poll(0, SelectMode.SelectRead) && p.Socket.Available == 0) { p.Dead = true; p.Why = "The connection closed."; return; }
                while (p.Socket.Available > 0)
                {
                    if (p.InLength == p.In.Length) Array.Resize(ref p.In, p.In.Length * 2);
                    int n = p.Socket.Receive(p.In, p.InLength, p.In.Length - p.InLength, SocketFlags.None);
                    if (n <= 0) { p.Dead = true; p.Why = "The connection closed."; return; }
                    p.InLength += n;
                }
            }
            catch (SocketException e)
            {
                if (e.SocketErrorCode != SocketError.WouldBlock) { p.Dead = true; p.Why = "The connection dropped."; return; }
            }
            catch (Exception) { p.Dead = true; p.Why = "The connection dropped."; return; }

            // Each packet is sent as 4 bytes saying how long it is, then the packet.
            int at = 0;
            while (p.InLength - at >= 4)
            {
                int size = p.In[at] | (p.In[at + 1] << 8) | (p.In[at + 2] << 16) | (p.In[at + 3] << 24);
                if (size < 0 || size > MaxPacket) { p.Dead = true; p.Why = "Got a garbled packet."; return; }
                if (p.InLength - at - 4 < size) break;
                if (packet.Length < size) packet = new byte[size];
                Buffer.BlockCopy(p.In, at + 4, packet, 0, size);
                at += 4 + size;
                if (Data != null) Data(p.Id, packet, size);
                if (p.Dead) return;
            }
            if (at > 0)
            {
                Buffer.BlockCopy(p.In, at, p.In, 0, p.InLength - at);
                p.InLength -= at;
            }
        }

        void Flush(Peer p)
        {
            int sent = 0;
            try
            {
                while (sent < p.OutLength)
                {
                    int n = p.Socket.Send(p.Out, sent, p.OutLength - sent, SocketFlags.None);
                    if (n <= 0) break;
                    sent += n;
                }
            }
            catch (SocketException e)
            {
                // "Would block" just means the pipe is full for now: the rest goes next frame.
                if (e.SocketErrorCode != SocketError.WouldBlock) { p.Dead = true; p.Why = "The connection dropped."; }
            }
            catch (Exception) { p.Dead = true; p.Why = "The connection dropped."; }
            Consume(p, sent);
        }

        static void Consume(Peer p, int sent)
        {
            if (sent <= 0) return;
            Buffer.BlockCopy(p.Out, sent, p.Out, 0, p.OutLength - sent);
            p.OutLength -= sent;
        }

        public override void Send(int peer, byte[] data, int length, bool reliable)
        {
            Peer p;
            if (!peers.TryGetValue(peer, out p) || p.Dead) return;
            // Too far behind (4 MB waiting): this connection can't keep up, let it go.
            if (p.OutLength + length + 4 > (4 << 20)) { p.Dead = true; p.Why = "The connection was too slow."; return; }
            if (p.OutLength + length + 4 > p.Out.Length) Array.Resize(ref p.Out, Mathf.Max(p.Out.Length * 2, p.OutLength + length + 4));
            p.Out[p.OutLength++] = (byte)length;
            p.Out[p.OutLength++] = (byte)(length >> 8);
            p.Out[p.OutLength++] = (byte)(length >> 16);
            p.Out[p.OutLength++] = (byte)(length >> 24);
            Buffer.BlockCopy(data, 0, p.Out, p.OutLength, length);
            p.OutLength += length;
        }

        public override void Disconnect(int peer)
        {
            Peer p;
            if (!peers.TryGetValue(peer, out p)) return;
            Flush(p);
            peers.Remove(peer);
            try { p.Socket.Close(); } catch (Exception) { }
        }

        public override void Shutdown()
        {
            foreach (var p in peers.Values)
            {
                try { Flush(p); p.Socket.Close(); } catch (Exception) { }
            }
            peers.Clear();
            if (connecting != null) { try { connecting.Close(); } catch (Exception) { } connecting = null; }
            if (listener != null) { try { listener.Stop(); } catch (Exception) { } listener = null; }
        }
    }
}
