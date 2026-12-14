// SteamTransport.cs
// ---------------------------------------------------------------------------
// Playing with friends through Steam. Steam carries the packets, so nobody has
// to touch their router, and it knows who your friends are.
//
// This file only "switches on" when the free Steamworks.NET plugin is in the
// project (see ONLINE.md for the two-minute install). Until then the game
// still works: the Steam buttons just say the plugin is missing.
//
// How friends find each other:
//   * Hosting makes a Steam "lobby" (an invisible room) that only your friends
//     can see.
//   * A friend opens "Play with friends" and sees "Join <your name>", or you
//     press Invite next to their name and they accept in Steam.
//   * Once they are in the lobby, the game talks to them directly through
//     Steam's network.
//
// Until Water Wars has its own page on Steam, it borrows Steam's public test
// game id, 480 ("Spacewar"). That is the normal way to test before release.
// ---------------------------------------------------------------------------

#if WW_STEAM && UNITY_STANDALONE
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;

namespace WaterWars
{
    /// Starts Steam once, and keeps it ticking.
    public class SteamBoot : MonoBehaviour
    {
        public static bool Ok { get; private set; }
        public static string Problem { get; private set; }
        static bool tried;
        static float retryAt;

        /// The lobby a friend invited us to (0 = none). The menu picks this up and joins.
        public static ulong InvitedLobby;
        static Callback<GameLobbyJoinRequested_t> joinRequested;

        public static bool Ensure()
        {
            if (tried) return Ok;
            if (Time.unscaledTime < retryAt) return false;   // it just failed: don't ask Steam again every frame
            retryAt = Time.unscaledTime + 3f;
            tried = true;
            try
            {
                Ok = SteamAPI.Init();
                if (!Ok) Problem = "Couldn't reach Steam. Is Steam running and are you signed in? (Also needs steam_appid.txt next to the game.)";
            }
            catch (DllNotFoundException)
            {
                Problem = "The Steam library file is missing from this build.";
            }
            catch (Exception e)
            {
                Problem = "Steam didn't start: " + e.Message;
            }
            if (!Ok) { tried = false; return false; }   // not running yet: try again next time someone asks

            var go = new GameObject("Steam");
            DontDestroyOnLoad(go);
            go.AddComponent<SteamBoot>();
            SteamNetworkingUtils.InitRelayNetworkAccess();   // warm up Steam's network so the first join is quick
            // A friend accepted an invite, or clicked "Join game" on you in Steam's friends list.
            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(j => InvitedLobby = j.m_steamIDLobby.m_SteamID);
            return true;
        }

        void Update() { if (Ok) SteamAPI.RunCallbacks(); }

        void OnApplicationQuit()
        {
            if (!Ok) return;
            Ok = false;
            SteamAPI.Shutdown();
        }
    }

    public class SteamTransport : NetTransport
    {
        const int Channel = 0;
        const int MaxPlayers = 10;
        const string LobbyKey = "game", LobbyValue = "waterwars";

        readonly Dictionary<ulong, int> peerOf = new Dictionary<ulong, int>();
        readonly Dictionary<int, CSteamID> steamOf = new Dictionary<int, CSteamID>();
        readonly IntPtr[] incoming = new IntPtr[64];
        byte[] packet = new byte[8192];
        IntPtr sendBuffer = IntPtr.Zero;
        int sendBufferSize;
        int nextId = 1;
        bool hosting;
        string pendingFailure;      // something went wrong in a Steam callback; reported from Poll
        bool pendingConnected;

        public CSteamID Lobby { get; private set; }
        CallResult<LobbyCreated_t> lobbyCreated;
        CallResult<LobbyEnter_t> lobbyEntered;
        Callback<SteamNetworkingMessagesSessionRequest_t> sessionRequest;
        Callback<SteamNetworkingMessagesSessionFailed_t> sessionFailed;

        public override string Kind { get { return "Steam"; } }
        public override string LocalName { get { return SteamBoot.Ok ? SteamFriends.GetPersonaName() : "Player"; } }

        public override string HostHint
        {
            get
            {
                return Lobby.IsValid()
                    ? "Friends-only Steam lobby is open. Friends can press \"Join " + LocalName + "\" in their Play with friends menu, or you can invite them below."
                    : "Opening a Steam lobby...";
            }
        }

        public override string PeerName(int peer)
        {
            CSteamID id;
            return steamOf.TryGetValue(peer, out id) ? SteamFriends.GetFriendPersonaName(id) : null;
        }

        void Listen()
        {
            sessionRequest = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnSessionRequest);
            sessionFailed = Callback<SteamNetworkingMessagesSessionFailed_t>.Create(OnSessionFailed);
        }

        public override bool StartHost(out string error)
        {
            error = null;
            if (!SteamBoot.Ensure()) { error = SteamBoot.Problem; return false; }
            hosting = true;
            Listen();
            lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
            lobbyCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, MaxPlayers));
            return true;
        }

        void OnLobbyCreated(LobbyCreated_t result, bool ioFailure)
        {
            if (ioFailure || result.m_eResult != EResult.k_EResultOK)
            {
                Net.Notice = "Steam couldn't open a lobby (" + result.m_eResult + "). Friends can't find this game; try hosting again.";
                return;
            }
            Lobby = new CSteamID(result.m_ulSteamIDLobby);
            SteamMatchmaking.SetLobbyData(Lobby, LobbyKey, LobbyValue);
        }

        /// `address` is the Steam lobby's id number.
        public override bool StartClient(string address, out string error)
        {
            error = null;
            if (!SteamBoot.Ensure()) { error = SteamBoot.Problem; return false; }
            ulong id;
            if (!ulong.TryParse(address, out id)) { error = "That isn't a Steam lobby."; return false; }
            Listen();
            lobbyEntered = CallResult<LobbyEnter_t>.Create(OnLobbyEntered);
            lobbyEntered.Set(SteamMatchmaking.JoinLobby(new CSteamID(id)));
            return true;
        }

        void OnLobbyEntered(LobbyEnter_t result, bool ioFailure)
        {
            // 1 means "you're in" (EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess).
            if (ioFailure || result.m_EChatRoomEnterResponse != 1)
            {
                pendingFailure = "Couldn't join that Steam lobby. It may be closed or full.";
                return;
            }
            Lobby = new CSteamID(result.m_ulSteamIDLobby);
            if (SteamMatchmaking.GetLobbyData(Lobby, LobbyKey) != LobbyValue)
            {
                pendingFailure = "That friend isn't hosting a Water Wars game.";
                return;
            }
            var host = SteamMatchmaking.GetLobbyOwner(Lobby);
            peerOf[host.m_SteamID] = 0;
            steamOf[0] = host;
            pendingConnected = true;
        }

        void OnSessionRequest(SteamNetworkingMessagesSessionRequest_t request)
        {
            // Someone wants to talk to us through Steam. The host says yes to anyone who found the
            // friends-only lobby; a joiner only says yes to the host.
            var who = request.m_identityRemote;
            if (hosting || peerOf.ContainsKey(who.GetSteamID().m_SteamID))
                SteamNetworkingMessages.AcceptSessionWithUser(ref who);
        }

        void OnSessionFailed(SteamNetworkingMessagesSessionFailed_t failed)
        {
            ulong id = failed.m_info.m_identityRemote.GetSteamID().m_SteamID;
            int peer;
            if (!peerOf.TryGetValue(id, out peer)) return;
            Forget(peer);
            if (PeerDisconnected != null) PeerDisconnected(peer, "Steam lost the connection.");
        }

        void Forget(int peer)
        {
            CSteamID id;
            if (!steamOf.TryGetValue(peer, out id)) return;
            steamOf.Remove(peer);
            peerOf.Remove(id.m_SteamID);
        }

        public override void Poll()
        {
            if (!SteamBoot.Ok) return;
            if (pendingFailure != null)
            {
                string why = pendingFailure;
                pendingFailure = null;
                if (PeerDisconnected != null) PeerDisconnected(0, why);
                return;
            }
            if (pendingConnected)
            {
                pendingConnected = false;
                if (PeerConnected != null) PeerConnected(0);
            }

            while (true)
            {
                int n = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, incoming, incoming.Length);
                if (n <= 0) break;
                for (int i = 0; i < n; i++)
                {
                    try
                    {
                        var msg = (SteamNetworkingMessage_t)Marshal.PtrToStructure(incoming[i], typeof(SteamNetworkingMessage_t));
                        int size = msg.m_cbSize;
                        ulong from = msg.m_identityPeer.GetSteamID().m_SteamID;
                        int peer;
                        bool known = peerOf.TryGetValue(from, out peer);
                        if (!known && hosting)
                        {
                            // First packet from someone new: give them a number.
                            peer = nextId++;
                            peerOf[from] = peer;
                            steamOf[peer] = new CSteamID(from);
                            known = true;
                            if (PeerConnected != null) PeerConnected(peer);
                        }
                        if (known && size > 0 && size <= (1 << 20))
                        {
                            if (packet.Length < size) packet = new byte[size];
                            Marshal.Copy(msg.m_pData, packet, 0, size);
                            if (Data != null) Data(peer, packet, size);
                        }
                    }
                    finally
                    {
                        SteamNetworkingMessage_t.Release(incoming[i]);
                    }
                }
                if (n < incoming.Length) break;
            }
        }

        public override void Send(int peer, byte[] data, int length, bool reliable)
        {
            CSteamID id;
            if (!SteamBoot.Ok || !steamOf.TryGetValue(peer, out id)) return;
            if (sendBufferSize < length)
            {
                if (sendBuffer != IntPtr.Zero) Marshal.FreeHGlobal(sendBuffer);
                sendBufferSize = Mathf.Max(length, 16384);
                sendBuffer = Marshal.AllocHGlobal(sendBufferSize);
            }
            Marshal.Copy(data, 0, sendBuffer, length);
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(id);
            // Reliable: Steam re-sends until it arrives (events, joining). Otherwise: send once, right
            // now, and don't worry if it is lost (snapshots and inputs; a newer one is right behind it).
            int flags = (reliable ? Constants.k_nSteamNetworkingSend_ReliableNoNagle : Constants.k_nSteamNetworkingSend_UnreliableNoDelay)
                        | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession;
            SteamNetworkingMessages.SendMessageToUser(ref identity, sendBuffer, (uint)length, flags, Channel);
        }

        public override void Disconnect(int peer)
        {
            CSteamID id;
            if (!steamOf.TryGetValue(peer, out id)) return;
            Forget(peer);
            // Steam finishes delivering what was already sent before it closes the session.
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(id);
            if (SteamBoot.Ok) SteamNetworkingMessages.CloseSessionWithUser(ref identity);
        }

        public override void Shutdown()
        {
            if (SteamBoot.Ok)
            {
                foreach (var id in steamOf.Values)
                {
                    var identity = new SteamNetworkingIdentity();
                    identity.SetSteamID(id);
                    SteamNetworkingMessages.CloseSessionWithUser(ref identity);
                }
                if (Lobby.IsValid()) SteamMatchmaking.LeaveLobby(Lobby);
            }
            steamOf.Clear();
            peerOf.Clear();
            Lobby = CSteamID.Nil;
            if (sessionRequest != null) { sessionRequest.Dispose(); sessionRequest = null; }
            if (sessionFailed != null) { sessionFailed.Dispose(); sessionFailed = null; }
            if (lobbyCreated != null) { lobbyCreated.Dispose(); lobbyCreated = null; }
            if (lobbyEntered != null) { lobbyEntered.Dispose(); lobbyEntered = null; }
            if (sendBuffer != IntPtr.Zero) { Marshal.FreeHGlobal(sendBuffer); sendBuffer = IntPtr.Zero; sendBufferSize = 0; }
        }

        // ---- For the menu: who can I join, who can I invite? ------------------------------
        public struct Friend
        {
            public string Name;
            public CSteamID Id;
            public ulong Lobby;   // the lobby they are hosting or sitting in (0 = none)
        }

        static readonly List<Friend> friends = new List<Friend>();
        static float friendsReadAt = -99f;

        /// Your Steam friends who are online right now (re-read about once a second).
        public static List<Friend> OnlineFriends()
        {
            if (!SteamBoot.Ok) { friends.Clear(); return friends; }
            if (Time.unscaledTime - friendsReadAt < 1f) return friends;
            friendsReadAt = Time.unscaledTime;
            friends.Clear();
            uint ourGame = SteamUtils.GetAppID().m_AppId;
            int count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            for (int i = 0; i < count; i++)
            {
                var id = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                if (SteamFriends.GetFriendPersonaState(id) == EPersonaState.k_EPersonaStateOffline) continue;
                var f = new Friend { Name = SteamFriends.GetFriendPersonaName(id), Id = id };
                FriendGameInfo_t playing;
                if (SteamFriends.GetFriendGamePlayed(id, out playing) && playing.m_gameID.AppID().m_AppId == ourGame && playing.m_steamIDLobby.IsValid())
                    f.Lobby = playing.m_steamIDLobby.m_SteamID;
                friends.Add(f);
            }
            friends.Sort((a, b) => a.Lobby != b.Lobby ? (a.Lobby != 0 ? -1 : 1) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return friends;
        }

        /// Host: send this friend a Steam invite to the lobby.
        public bool Invite(CSteamID friend)
        {
            return Lobby.IsValid() && SteamMatchmaking.InviteUserToLobby(Lobby, friend);
        }
    }
}
#endif
