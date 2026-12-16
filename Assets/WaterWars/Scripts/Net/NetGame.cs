// NetGame.cs
// ---------------------------------------------------------------------------
// Playing online with friends.
//
// HOW IT WORKS (the short version)
//   One person HOSTS. Their computer runs the real game, exactly like playing
//   alone: all ten kids, the bots, every squirt of water, the referee.
//   Friends who JOIN each take over one of the bots' kids. Their computers are
//   like TV screens with a controller plugged in:
//     * about 60 times a second they send the host "here's where I'm looking
//       and which keys I'm holding" (PlayerInput),
//     * about 30 times a second the host sends back "here's where everyone is
//       and what the score is" (a snapshot), plus little notes as things
//       happen: "draw a splash here", "play a bark there" (events).
//   When a friend leaves, a bot takes their kid back. So bots always fill the
//   empty slots, and friends can even join in the middle of a match.
//
//   Because the host decides everything, nobody can disagree about who got
//   soaked. The price: a joiner's own movement reaches the screen a split
//   second late (the trip to the host and back). Looking around is instant.
//
// WHERE THINGS ARE
//   Net (bottom of this file)  tiny helpers the rest of the game calls, like
//                              Net.IsClient or Net.Splash(...). They do nothing
//                              when you play alone.
//   NetGame                    one object that exists only while online. It is
//                              either the Host or a Client (someone who joined).
//   NetTransport.cs / SteamTransport.cs   how the bytes actually travel.
//   PlayerInput.cs             the keys a joiner sends, and how a kid acts on them.
//   NetMirror.cs               shows hero gadgets on joiners' screens.
//   Kid.NetWrite/NetRead, RoundManager.NetWrite/NetRead   what goes in a snapshot.
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using UnityEngine;

namespace WaterWars
{
    public enum NetMode { Host, Client }

    /// Things a joiner asks the host to do for them.
    public static class NetCommand
    {
        public const int PickHero = 1, BuyToy = 2, BuyItem = 3, SwitchCrew = 4;
    }

    public class NetGame : MonoBehaviour
    {
        /// Both computers must run the same version of the game. Raise this number whenever
        /// what is sent over the network changes, so mismatched copies refuse politely.
        public const int Protocol = 4;   // 3: hit direction; 4: Dye Raid
        public const float SendRate = 30f;        // snapshots per second, host to joiners
        const float InputRate = 60f;              // inputs per second, joiner to host
        const float SilenceLimit = 12f;           // seconds of nothing before we call it a lost connection

        // Kinds of packet (the first byte of every packet).
        const int MsgHello = 1, MsgInput = 2, MsgCommand = 3;                       // joiner -> host
        const int MsgWelcome = 10, MsgRoster = 11, MsgSnapshot = 12, MsgEvents = 13,  // host -> joiner
                  MsgRefused = 14, MsgMirror = 15;
        // Kinds of event inside an events packet.
        const int EvStreak = 1, EvSplash = 2, EvGlob = 3, EvSound = 4, EvFeed = 5, EvBanner = 6,
                  EvToast = 7, EvHitMarker = 8, EvStatus = 9, EvMap = 10;

        public NetMode Mode { get; private set; }
        public NetTransport Transport { get; private set; }
        /// One line for the menu: "Hosting. 2 friends connected."
        public string State = "";
        /// Joiner: true once the host has let us in and our copy of the map is built.
        public bool InGame { get; private set; }

        readonly NetWriter w = new NetWriter();
        readonly NetWriter snap = new NetWriter();
        readonly NetWriter events = new NetWriter();
        readonly NetReader r = new NetReader();
        float nextSend, nextSlow;
        bool polling;   // true while the transport is handing us packets

        public void Begin(NetMode mode, NetTransport transport)
        {
            Mode = mode;
            Transport = transport;
            transport.PeerConnected = OnPeerConnected;
            transport.PeerDisconnected = OnPeerDisconnected;
            transport.Data = OnData;
            if (mode == NetMode.Host)
            {
                NetMirror.HostReset();
                var rm = RoundManager.Instance;
                if (rm != null && rm.Player != null) rm.Player.DisplayName = HostName();
                State = "Hosting.";
            }
            else
            {
                State = "Connecting...";
                joinDeadline = Time.unscaledTime + 25f;
            }
        }

        void Update()
        {
            if (Transport == null) return;
            polling = true;
            Transport.Poll();
            polling = false;
            if (Net.Game != this || Transport == null) return;   // we left while handling a packet
            if (Mode == NetMode.Host) HostUpdate();
            else ClientUpdate();
        }

        void LateUpdate()
        {
            if (Net.Game == this && Mode == NetMode.Host) HostFlushEvents();
        }

        void OnPeerConnected(int peer)
        {
            if (Mode == NetMode.Host)
            {
                clients[peer] = new Client { Peer = peer, LastHeard = Time.unscaledTime };
            }
            else
            {
                // We reached the host. Say hello: our version and our name.
                w.Reset();
                w.Byte(MsgHello);
                w.Int(Protocol);
                w.String(Transport.LocalName);
                Transport.Send(0, w.Data, w.Length, true);
                State = "Reached the host, waiting to be let in...";
                lastHeard = Time.unscaledTime;
            }
        }

        void OnPeerDisconnected(int peer, string why)
        {
            if (Mode == NetMode.Host)
            {
                Client c;
                if (clients.TryGetValue(peer, out c)) HostDrop(c, null, false);
            }
            else Net.Leave(InGame ? "Lost the connection to the host. " + why : (why ?? "Couldn't connect."));
        }

        void OnData(int peer, byte[] data, int length)
        {
            if (length < 1 || Transport == null) return;
            r.Start(data, length);
            int msg = r.Byte();
            try
            {
                if (Mode == NetMode.Host) HostHandle(peer, msg);
                else ClientHandle(msg);
            }
            catch (System.Exception e)
            {
                // One bad packet shouldn't end the game. Say what happened and carry on.
                Debug.LogWarning("Water Wars online: trouble with a packet (" + msg + "): " + e);
            }
        }

        // =====================================================================
        // HOST
        // =====================================================================
        public class Client
        {
            public int Peer;
            public string Name = "Friend";
            public Kid Kid;                 // the kid this friend plays
            public int KidIndex = -1;       // its place in RoundManager.Kids (kept across "Play again")
            public bool Ready;              // they said hello and were let in
            public float LastHeard;
            public string SentStatus;
            public readonly NetWriter Private = new NetWriter();   // events only this friend gets (their toasts, hit markers)
        }

        readonly Dictionary<int, Client> clients = new Dictionary<int, Client>();
        readonly List<Client> scratch = new List<Client>();
        readonly NetWriter rosterNow = new NetWriter();
        byte[] rosterSent = new byte[0];
        int rosterSentLength = -1;
        int hostKidIndex;
        int tick;

        public int FriendCount { get { int n = 0; foreach (var c in clients.Values) if (c.Ready) n++; return n; } }

        string HostName()
        {
            string n = Clean(Transport.LocalName);
            return n == "Player" || n == "" ? "Host" : n;
        }

        static string Clean(string name)
        {
            name = (name ?? "").Replace("\n", " ").Replace("\r", " ").Trim();
            return name.Length > 18 ? name.Substring(0, 18) : name;
        }

        void HostUpdate()
        {
            var rm = RoundManager.Instance;
            float now = Time.unscaledTime;

            // Anyone gone quiet for too long has lost their connection.
            scratch.Clear();
            scratch.AddRange(clients.Values);
            foreach (var c in scratch)
                if (now - c.LastHeard > SilenceLimit) HostDrop(c, "The host stopped hearing from your computer.", true);

            int friends = FriendCount;
            State = friends == 0 ? "Hosting. Waiting for friends to join." : "Hosting. " + friends + (friends == 1 ? " friend" : " friends") + " connected.";
            if (rm == null || rm.Player == null) return;   // between matches ("Play again")
            hostKidIndex = rm.Kids.IndexOf(rm.Player);

            if (now < nextSend) return;
            nextSend = now + 1f / SendRate;
            if (friends == 0) return;

            // A few times a second: who is who, and each friend's hero status line.
            if (now >= nextSlow)
            {
                nextSlow = now + 0.25f;
                WriteRoster(rosterNow.Reset(), rm);
                if (!SameBytes(rosterNow, rosterSent, rosterSentLength))
                {
                    if (rosterSent.Length < rosterNow.Length) rosterSent = new byte[rosterNow.Data.Length];
                    System.Buffer.BlockCopy(rosterNow.Data, 0, rosterSent, 0, rosterNow.Length);
                    rosterSentLength = rosterNow.Length;
                    w.Reset();
                    w.Byte(MsgRoster);
                    w.Bytes(rosterNow.Data, rosterNow.Length);
                    HostBroadcast(w, true);
                }
                foreach (var c in clients.Values)
                {
                    if (!c.Ready || c.Kid == null) continue;
                    string status = c.Kid.Kit != null ? c.Kid.Kit.Status ?? "" : "";
                    if (status == c.SentStatus) continue;
                    c.SentStatus = status;
                    c.Private.Byte(EvStatus);
                    c.Private.String(status);
                }
            }

            // The snapshot: the referee, the flag, and all ten kids. Everyone gets the same one,
            // except for one byte saying "this kid is you".
            tick = (tick + 1) & 0xFFFF;
            snap.Reset();
            snap.Byte(MsgSnapshot);
            snap.Byte(0);
            snap.UShort(tick);
            snap.Byte(rm.Kids.Count);
            rm.NetWrite(snap);
            foreach (var k in rm.Kids) k.NetWrite(snap);
            foreach (var c in clients.Values)
            {
                if (!c.Ready || c.Kid == null) continue;
                c.KidIndex = rm.Kids.IndexOf(c.Kid);
                snap.Data[1] = (byte)c.KidIndex;
                Transport.Send(c.Peer, snap.Data, snap.Length, false);
            }

            // Hero gadgets that appeared, moved or went away.
            w.Reset();
            w.Byte(MsgMirror);
            if (NetMirror.HostWrite(w, rm)) HostBroadcast(w, true);
        }

        static bool SameBytes(NetWriter a, byte[] b, int bLength)
        {
            if (a.Length != bLength) return false;
            for (int i = 0; i < bLength; i++) if (a.Data[i] != b[i]) return false;
            return true;
        }

        void WriteRoster(NetWriter to, RoundManager rm)
        {
            to.Byte(rm.Kids.Count);
            foreach (var k in rm.Kids)
            {
                to.String(k.DisplayName);
                to.Byte((int)k.Team);
                to.Bool(k.IsHuman);
            }
        }

        void HostBroadcast(NetWriter packet, bool reliable)
        {
            foreach (var c in clients.Values)
                if (c.Ready) Transport.Send(c.Peer, packet.Data, packet.Length, reliable);
        }

        /// Send this frame's events (splashes, sounds, feed lines...) in one packet per friend.
        void HostFlushEvents()
        {
            foreach (var c in clients.Values)
            {
                if (c.Ready && (events.Length > 0 || c.Private.Length > 0))
                {
                    w.Reset();
                    w.Byte(MsgEvents);
                    w.Bytes(events.Data, events.Length);
                    w.Bytes(c.Private.Data, c.Private.Length);
                    Transport.Send(c.Peer, w.Data, w.Length, true);
                }
                c.Private.Reset();
            }
            events.Reset();
        }

        void HostHandle(int peer, int msg)
        {
            Client c;
            if (!clients.TryGetValue(peer, out c))
            {
                // Steam doesn't announce new people: the first packet from someone is how we meet them.
                c = clients[peer] = new Client { Peer = peer };
            }
            c.LastHeard = Time.unscaledTime;
            var rm = RoundManager.Instance;

            if (msg == MsgHello)
            {
                int version = r.Int();
                string name = Clean(r.String());
                if (r.Bad || version != Protocol)
                {
                    HostDrop(c, "Your copy of the game is a different version from the host's. Both of you need the same build.", true);
                    return;
                }
                if (c.Ready) return;
                if (name == "" || name == "Player") name = Clean(Transport.PeerName(peer));
                if (name == "") name = "Friend";
                c.Name = name;
                if (rm == null || rm.Player == null || !HostGiveKid(c, rm, rm.Player.Team, -1))
                {
                    HostDrop(c, rm == null ? "The host is between matches. Try again in a moment." : "The game is full.", true);
                    return;
                }
                c.Ready = true;
                HostSendWelcome(c, rm);
                NetMirror.HostResend();    // send every hero gadget again so the newcomer sees them
                rm.AddFeed(c.Name + " joined the game");
                return;
            }

            if (!c.Ready || rm == null || c.Kid == null) return;

            if (msg == MsgInput)
            {
                var input = PlayerInput.Read(r);
                if (r.Bad) return;
                var driver = c.Kid.GetComponent<NetPlayerDriver>();
                if (driver != null) driver.Receive(input);
            }
            else if (msg == MsgCommand)
            {
                int what = r.Byte(), value = r.Int();
                if (r.Bad) return;
                switch (what)
                {
                    case NetCommand.PickHero:
                        rm.PickHero(c.Kid, NetIds.Hero(value));
                        break;
                    case NetCommand.BuyToy:
                        var toy = NetIds.Toy(value);
                        if (toy != null && System.Array.IndexOf(ToyDef.All, toy) >= 0) rm.BuyToy(c.Kid, toy);
                        break;
                    case NetCommand.BuyItem:
                        if (System.Enum.IsDefined(typeof(ShopItem), value)) rm.Buy(c.Kid, (ShopItem)value);
                        break;
                    case NetCommand.SwitchCrew:
                        HostSwitchCrew(c.Kid);
                        break;
                }
            }
        }

        /// Put a friend in charge of a bot's kid. Returns false if every kid already has a person.
        bool HostGiveKid(Client c, RoundManager rm, Team preferred, int preferredIndex)
        {
            Kid pick = null;
            if (preferredIndex >= 0 && preferredIndex < rm.Kids.Count && !rm.Kids[preferredIndex].IsHuman) pick = rm.Kids[preferredIndex];
            if (pick == null) foreach (var k in rm.Kids) if (!k.IsHuman && k.Team == preferred) { pick = k; break; }
            if (pick == null) foreach (var k in rm.Kids) if (!k.IsHuman) { pick = k; break; }
            if (pick == null) return false;
            pick.NetOwner = c.Peer;
            pick.DisplayName = UniqueName(c.Name, rm, pick);
            pick.PickedHero = null;
            c.Kid = pick;
            c.KidIndex = rm.Kids.IndexOf(pick);
            c.SentStatus = null;
            rm.RefreshController(pick);
            return true;
        }

        static string UniqueName(string name, RoundManager rm, Kid self)
        {
            string result = name;
            int n = 2;
            while (rm.Kids.Exists(k => k != self && k.DisplayName == result)) result = name + " " + n++;
            return result;
        }

        /// Give a friend's kid back to a bot.
        void HostReleaseKid(Kid kid, RoundManager rm)
        {
            if (kid == null) return;
            kid.NetOwner = -1;
            kid.DisplayName = kid.BotName;
            if (rm != null)
            {
                if (rm.Phase == Phase.HeroSelect) kid.PickedHero = null;
                rm.RefreshController(kid);
            }
        }

        void HostSendWelcome(Client c, RoundManager rm)
        {
            w.Reset();
            w.Byte(MsgWelcome);
            w.Int(Protocol);
            w.Byte(MapBuilder.LastMap);
            WriteRoster(w, rm);
            Transport.Send(c.Peer, w.Data, w.Length, true);
        }

        void HostDrop(Client c, string tellThem, bool closeConnection)
        {
            if (!clients.Remove(c.Peer)) return;
            if (tellThem != null)
            {
                w.Reset();
                w.Byte(MsgRefused);
                w.String(tellThem);
                Transport.Send(c.Peer, w.Data, w.Length, true);
            }
            if (closeConnection) Transport.Disconnect(c.Peer);
            var rm = RoundManager.Instance;
            if (c.Ready && rm != null) rm.AddFeed(c.Name + " left the game");
            HostReleaseKid(c.Kid, rm);
        }

        /// Hero screen: move a person (you, or a friend) to a bot's kid on the other crew.
        public bool HostSwitchCrew(Kid from)
        {
            var rm = RoundManager.Instance;
            if (rm == null || from == null || rm.Phase != Phase.HeroSelect) return false;
            Kid to = null;
            foreach (var k in rm.Kids) if (!k.IsHuman && k.Team != from.Team) { to = k; break; }
            if (to == null) return false;

            to.PickedHero = from.PickedHero;
            from.PickedHero = null;
            to.DisplayName = from.DisplayName;
            from.DisplayName = from.BotName;
            if (from == rm.Player) rm.SetLocalPlayer(to);
            else
            {
                to.NetOwner = from.NetOwner;
                from.NetOwner = -1;
                foreach (var c in clients.Values) if (c.Kid == from) { c.Kid = to; c.KidIndex = rm.Kids.IndexOf(to); c.SentStatus = null; }
            }
            rm.RefreshController(from);
            rm.RefreshController(to);
            return true;
        }

        /// The host pressed "Play again": a whole new world was built. Put everyone back on
        /// their kids and tell the joiners to rebuild too.
        public void HostWorldBuilt(RoundManager rm)
        {
            NetMirror.HostResend();
            rosterSentLength = -1;
            if (hostKidIndex > 0 && hostKidIndex < rm.Kids.Count)
            {
                var mine = rm.Kids[hostKidIndex];
                rm.Player.DisplayName = rm.Player.BotName;
                var old = rm.Player;
                rm.SetLocalPlayer(mine);
                rm.RefreshController(old);
                rm.RefreshController(mine);
            }
            rm.Player.DisplayName = HostName();
            foreach (var c in clients.Values)
            {
                if (!c.Ready) continue;
                c.Kid = null;
                HostGiveKid(c, rm, rm.Player.Team, c.KidIndex);
            }
            foreach (var c in clients.Values) if (c.Ready && c.Kid != null) HostSendWelcome(c, rm);
        }

        void HostShutdown()
        {
            var rm = RoundManager.Instance;
            scratch.Clear();
            scratch.AddRange(clients.Values);
            foreach (var c in scratch) HostDrop(c, "The host stopped hosting.", false);
            if (rm != null && rm.Player != null) rm.Player.DisplayName = "You";
        }

        // ---- Events: things that happen once and need showing on every screen -------------
        Client OwnerOf(Kid kid)
        {
            if (kid == null || kid.NetOwner < 0) return null;
            Client c;
            return clients.TryGetValue(kid.NetOwner, out c) && c.Ready ? c : null;
        }

        static int IndexOf(Kid kid)
        {
            var rm = RoundManager.Instance;
            return rm != null && kid != null ? rm.Kids.IndexOf(kid) : -1;
        }

        public void SendStreak(Kid shooter, Vector3 origin, Vector3 dir, Vector3 end)
        {
            events.Byte(EvStreak); events.SByte(IndexOf(shooter)); events.Vec(origin); events.Vec(dir); events.Vec(end);
        }

        public void SendSplash(Vector3 at, Color color, int drops, float power, Vector3 normal)
        {
            events.Byte(EvSplash); events.Vec(at); events.Color(color); events.Byte(drops); events.Float(power); events.Vec(normal);
        }

        public void SendGlob(WaterGlob glob)
        {
            var rend = glob.GetComponent<Renderer>();
            events.Byte(EvGlob);
            events.SByte(IndexOf(glob.Shooter));
            events.Vec(glob.StartPosition);
            events.Vec(glob.StartVelocity);
            events.Float(glob.Gravity);
            events.Float(glob.Range);
            events.Float(glob.Size);
            events.Float(glob.Tail);            // > 0: a toy's shot, with a stream behind it
            events.Float(glob.FalloffStart);
            events.Float(glob.SplashRadius);
            events.Color(rend != null && rend.sharedMaterial != null ? rend.sharedMaterial.color : WaterShots.WaterColor);
        }

        public void SendSound(HeroWorld.Sound sound, Vector3 at, float volume)
        {
            events.Byte(EvSound); events.Byte((int)sound); events.Vec(at); events.Float(volume);
        }

        public void SendFeed(string line) { events.Byte(EvFeed); events.String(line); }

        public void SendBanner(string orangeText, string tealText, float seconds)
        {
            events.Byte(EvBanner); events.String(orangeText); events.String(tealText); events.Float(seconds);
        }

        public void SendMap() { events.Byte(EvMap); events.Byte(MapBuilder.LastMap); }

        public void SendToast(Kid to, string text)
        {
            var c = OwnerOf(to);
            if (c == null) return;
            c.Private.Byte(EvToast); c.Private.String(text);
        }

        public void SendToastToTeam(Team team, string text)
        {
            foreach (var c in clients.Values)
                if (c.Ready && c.Kid != null && c.Kid.Team == team) { c.Private.Byte(EvToast); c.Private.String(text); }
        }

        public void SendHitMarker(Kid to, bool head, float amount, Vector3 where, bool soakedThem)
        {
            var c = OwnerOf(to);
            if (c == null) return;
            c.Private.Byte(EvHitMarker); c.Private.Byte((head ? 1 : 0) | (soakedThem ? 2 : 0)); c.Private.Float(amount); c.Private.Vec(where);
        }

        // =====================================================================
        // CLIENT (a computer that joined a friend's game)
        // =====================================================================
        float joinDeadline, lastHeard, nextInput;
        PlayerInput input;
        int lastTick = -1;

        /// PlayerController calls this every frame with what you want to do.
        public void SetInput(PlayerInput latest) { input = latest; }

        public void SendCommand(int what, int value)
        {
            if (Mode != NetMode.Client || !InGame) return;
            w.Reset();
            w.Byte(MsgCommand);
            w.Byte(what);
            w.Int(value);
            Transport.Send(0, w.Data, w.Length, true);
        }

        void ClientUpdate()
        {
            float now = Time.unscaledTime;
            if (!InGame)
            {
                if (now > joinDeadline) Net.Leave("The host didn't answer. Check they are hosting, then try again.");
                return;
            }
            if (now - lastHeard > SilenceLimit) { Net.Leave("Lost the connection to the host."); return; }
            var rm = RoundManager.Instance;
            NetMirror.ClientUpdate(rm);
            if (now >= nextInput)
            {
                nextInput = now + 1f / InputRate;
                w.Reset();
                w.Byte(MsgInput);
                input.Write(w);
                Transport.Send(0, w.Data, w.Length, false);
            }
        }

        void ClientHandle(int msg)
        {
            lastHeard = Time.unscaledTime;
            var rm = RoundManager.Instance;
            switch (msg)
            {
                case MsgWelcome:
                {
                    int version = r.Int(), map = r.Byte();
                    string[] names; Team[] teams; bool[] humans;
                    ReadRoster(out names, out teams, out humans);
                    if (r.Bad || version != Protocol) { Net.Leave("Your copy of the game is a different version from the host's."); return; }
                    NetMirror.ClientClear();
                    GameBootstrap.BuildClientWorld(map, names, teams);
                    rm = RoundManager.Instance;
                    for (int i = 0; i < humans.Length && rm != null && i < rm.Kids.Count; i++) rm.Kids[i].NetOwner = humans[i] ? 1 : -1;
                    InGame = true;
                    Hud.OnlineMenuOpen = false;
                    lastTick = -1;
                    State = "Playing in a friend's game.";
                    break;
                }
                case MsgRoster:
                {
                    string[] names; Team[] teams; bool[] humans;
                    ReadRoster(out names, out teams, out humans);
                    if (r.Bad || rm == null || names.Length != rm.Kids.Count) return;
                    for (int i = 0; i < names.Length; i++)
                    {
                        rm.Kids[i].DisplayName = names[i];
                        rm.Kids[i].NetOwner = humans[i] ? 1 : -1;
                    }
                    break;
                }
                case MsgSnapshot:
                {
                    if (!InGame || rm == null) return;
                    int me = r.Byte(), t = r.UShort(), count = r.Byte();
                    if (r.Bad || count != rm.Kids.Count || me >= count) return;
                    // Packets can arrive out of order. Skip one that is older than what we already showed.
                    if (lastTick >= 0) { int ahead = (t - lastTick) & 0xFFFF; if (ahead == 0 || ahead > 0x8000) return; }
                    lastTick = t;
                    if (rm.Player != rm.Kids[me]) rm.SetLocalPlayer(rm.Kids[me]);
                    rm.NetRead(r);
                    for (int i = 0; i < count && !r.Bad; i++) rm.Kids[i].NetRead(r, i == me);
                    break;
                }
                case MsgEvents:
                    if (InGame && rm != null) ClientEvents(rm);
                    break;
                case MsgMirror:
                    if (InGame) NetMirror.ClientRead(r, rm);
                    break;
                case MsgRefused:
                    Net.Leave(r.String());
                    break;
            }
        }

        void ReadRoster(out string[] names, out Team[] teams, out bool[] humans)
        {
            int n = Mathf.Min(r.Byte(), 32);
            names = new string[n]; teams = new Team[n]; humans = new bool[n];
            for (int i = 0; i < n; i++)
            {
                names[i] = r.String();
                teams[i] = r.Byte() == 0 ? Team.Orange : Team.Teal;
                humans[i] = r.Bool();
            }
        }

        void ClientEvents(RoundManager rm)
        {
            while (r.Left > 0 && !r.Bad)
            {
                int ev = r.Byte();
                switch (ev)
                {
                    case EvStreak:
                    {
                        int who = r.SByte();
                        Vector3 origin = r.Vec(), dir = r.Vec(), end = r.Vec();
                        if (!r.Bad) WaterShots.DrawStreak(KidAt(rm, who), origin, dir, end);
                        break;
                    }
                    case EvSplash:
                    {
                        Vector3 at = r.Vec(); Color color = r.Color(); int drops = r.Byte(); float power = r.Float(); Vector3 normal = r.Vec();
                        if (!r.Bad) WaterShots.Splash(at, color, drops, power, normal);
                        break;
                    }
                    case EvGlob:
                    {
                        int who = r.SByte();
                        Vector3 at = r.Vec(), velocity = r.Vec();
                        float gravity = r.Float(), range = r.Float(), size = r.Float();
                        float tail = r.Float(), falloff = r.Float(), splashRadius = r.Float();
                        Color color = r.Color();
                        if (r.Bad) break;
                        var go = tail > 0f ? Shapes.Blob("Water", at, size, Shapes.WaterMat(color))
                                           : Shapes.Ball("Water", at, size, color, null);
                        var glob = go.AddComponent<WaterGlob>();
                        if (tail > 0f) glob.Look = color;   // clear water, or a crew's dye
                        glob.Tail = tail;
                        glob.FalloffStart = falloff;
                        glob.SplashRadius = splashRadius;
                        glob.PictureOnly = true;
                        glob.Shooter = KidAt(rm, who);
                        glob.Velocity = velocity;
                        glob.Gravity = gravity;
                        glob.Range = range;
                        break;
                    }
                    case EvSound:
                    {
                        int sound = r.Byte(); Vector3 at = r.Vec(); float volume = r.Float();
                        if (!r.Bad && System.Enum.IsDefined(typeof(HeroWorld.Sound), sound)) HeroWorld.Play((HeroWorld.Sound)sound, at, volume);
                        break;
                    }
                    case EvFeed: { string line = r.String(); if (!r.Bad) rm.AddFeed(line); break; }
                    case EvBanner:
                    {
                        string orange = r.String(), teal = r.String(); float seconds = r.Float();
                        if (!r.Bad) rm.NetBanner(orange, teal, seconds);
                        break;
                    }
                    case EvToast: { string text = r.String(); if (!r.Bad) Hud.Toast(text); break; }
                    case EvHitMarker:
                    {
                        int flags = r.Byte(); float amount = r.Float(); Vector3 where = r.Vec();
                        if (!r.Bad) Hud.ShowHitMarker((flags & 1) != 0, amount, where, (flags & 2) != 0);
                        break;
                    }
                    case EvStatus: { string text = r.String(); if (!r.Bad && rm.Player != null) rm.Player.NetStatus = text; break; }
                    case EvMap: { int map = r.Byte(); if (!r.Bad) rm.Map = GameBootstrap.RegenerateMap(map); break; }
                    default: return;   // something we don't know: stop reading this packet
                }
            }
        }

        static Kid KidAt(RoundManager rm, int index) { return index >= 0 && index < rm.Kids.Count ? rm.Kids[index] : null; }

        // =====================================================================
        // Leaving
        // =====================================================================
        public void Shutdown()
        {
            if (Transport == null) return;
            if (Mode == NetMode.Host) { HostShutdown(); HostFlushEvents(); }
            var t = Transport;
            Transport = null;
            if (!polling) t.Poll();  // push out the goodbyes
            t.Shutdown();
        }

        void OnDestroy()
        {
            if (Net.Game == this) Net.Game = null;
            Shutdown();
        }
    }

    /// Small helpers the rest of the game calls. They all do nothing when you play alone.
    public static class Net
    {
        public static NetGame Game;
        public static bool Online { get { return Game != null; } }
        public static bool IsHost { get { return Game != null && Game.Mode == NetMode.Host; } }
        /// True on a computer that joined a friend's game (it shows the host's game, it doesn't run its own).
        public static bool IsClient { get { return Game != null && Game.Mode == NetMode.Client; } }
        /// The last thing that went wrong or changed ("Lost the connection..."), for the menu.
        public static string Notice = "";

        public static bool Host(NetTransport transport)
        {
            Leave(null);
            string error;
            if (!transport.StartHost(out error)) { Notice = error; return false; }
            Notice = "";
            Start(NetMode.Host, transport);
            return true;
        }

        public static bool Join(NetTransport transport, string address)
        {
            Leave(null);
            string error;
            if (!transport.StartClient(address, out error)) { Notice = error; return false; }
            Notice = "";
            Start(NetMode.Client, transport);
            return true;
        }

        static void Start(NetMode mode, NetTransport transport)
        {
            var go = new GameObject("Online Game");
            Object.DontDestroyOnLoad(go);
            Game = go.AddComponent<NetGame>();
            Game.Begin(mode, transport);
        }

        /// Stop hosting, or leave a friend's game and go back to playing alone.
        public static void Leave(string notice)
        {
            if (notice != null) Notice = notice;
            var game = Game;
            if (game == null) return;
            bool wasClient = game.Mode == NetMode.Client;
            Game = null;
            game.Shutdown();
            Object.Destroy(game.gameObject);
            if (wasClient)
            {
                NetMirror.ClientClear();
                GameBootstrap.Restart();   // back to your own game against bots
            }
        }

        public static void HostWorldBuilt(RoundManager rm) { if (IsHost) Game.HostWorldBuilt(rm); }
        public static void MapChanged() { if (IsHost) Game.SendMap(); }

        // ---- Things to show on friends' screens too (host only; quiet otherwise) ----------------
        public static void Streak(Kid shooter, Vector3 origin, Vector3 dir, Vector3 end) { if (IsHost) Game.SendStreak(shooter, origin, dir, end); }
        public static void Splash(Vector3 at, Color color, int drops, float power, Vector3 normal) { if (IsHost) Game.SendSplash(at, color, drops, power, normal); }
        public static void Glob(WaterGlob glob) { if (IsHost) Game.SendGlob(glob); }
        public static void Sound(HeroWorld.Sound sound, Vector3 at, float volume) { if (IsHost) Game.SendSound(sound, at, volume); }
        public static void Feed(string line) { if (IsHost) Game.SendFeed(line); }
        public static void Banner(string orangeText, string tealText, float seconds) { if (IsHost) Game.SendBanner(orangeText, tealText, seconds); }
    }

    /// Short numbers for toys and heroes, so packets can say "toy 7" instead of spelling out the name.
    public static class NetIds
    {
        static List<ToyDef> toys;

        static void Build()
        {
            // Every toy in the game: the shop's, plus each hero's own sidearm. Sorted by name
            // so both computers number them the same way.
            toys = new List<ToyDef>();
            foreach (var type in new[] { typeof(ToyDef), typeof(HeroToys) })
                foreach (var f in type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                {
                    object v = f.GetValue(null);
                    var one = v as ToyDef;
                    var many = v as ToyDef[];
                    if (one != null && !toys.Contains(one)) toys.Add(one);
                    if (many != null) foreach (var t in many) if (t != null && !toys.Contains(t)) toys.Add(t);
                }
            toys.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        }

        public static int ToyId(ToyDef toy)
        {
            if (toys == null) Build();
            int i = toy != null ? toys.IndexOf(toy) : -1;
            return i < 0 || i > 254 ? 255 : i;
        }

        public static ToyDef Toy(int id)
        {
            if (toys == null) Build();
            return id >= 0 && id < toys.Count ? toys[id] : null;
        }

        public static int HeroId(HeroDef hero) { return hero != null ? System.Array.IndexOf(HeroDef.All, hero) : -1; }
        public static HeroDef Hero(int id) { return id >= 0 && id < HeroDef.All.Length ? HeroDef.All[id] : null; }
    }
}
