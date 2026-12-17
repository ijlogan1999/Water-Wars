// HudOnline.cs
// ---------------------------------------------------------------------------
// The on-screen parts of playing with friends (the rest of the HUD is Hud.cs):
//
//   * the "Play with friends" menu: host a game, join one, invite, leave
//   * the strip along the bottom of the hero screen while online: who is here,
//     switch crews, and the host's START button
//   * sending "your" pop-up messages and hit markers to the right person's
//     screen when that person is a friend on another computer
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using UnityEngine;

namespace WaterWars
{
    public partial class Hud
    {
        /// True while the "Play with friends" menu covers the screen.
        public static bool OnlineMenuOpen;

        static string joinAddress = "127.0.0.1";
        static string directName = "Player";

        // ---- Messages meant for one person -------------------------------------------
        // The game says "tell this kid's player X". If that kid is you, show it. If a friend
        // on another computer plays that kid, the host sends it to them.

        public static void ToastFor(Kid kid, string text)
        {
            if (kid == null) return;
            if (kid.IsPlayer) Toast(text);
            else if (Net.IsHost) Net.Game.SendToast(kid, text);
        }

        public static void ToastTeam(Team team, string text)
        {
            var rm = RoundManager.Instance;
            if (rm != null && rm.Player != null && rm.Player.Team == team) Toast(text);
            if (Net.IsHost) Net.Game.SendToastToTeam(team, text);
        }

        public static void HitMarkerFor(Kid shooter, bool head, float amount, Vector3 where, bool soakedThem)
        {
            if (shooter == null) return;
            if (shooter.IsPlayer) ShowHitMarker(head, amount, where, soakedThem);
            else if (Net.IsHost) Net.Game.SendHitMarker(shooter, head, amount, where, soakedThem);
        }

        // ---- A friend invited us through Steam ------------------------------------------
        void Update()
        {
#if WW_STEAM && UNITY_STANDALONE
            if (SteamBoot.InvitedLobby != 0)
            {
                ulong lobby = SteamBoot.InvitedLobby;
                SteamBoot.InvitedLobby = 0;
                Net.Join(new SteamTransport(), lobby.ToString());
                OnlineMenuOpen = true;
            }
#endif
        }

        /// The small button that opens the menu (hero screen and Esc menu).
        void DrawOnlineButton(Rect r)
        {
            string text = !Net.Online ? "Play with friends" : Net.IsHost ? "Online: hosting (" + Net.Game.FriendCount + " joined)" : "Online: in a friend's game";
            if (PadNav.Button(r, text, button)) OnlineMenuOpen = true;
        }

        // ---- The "Play with friends" menu --------------------------------------------------
        void DrawOnlineMenu()
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.05f, 0.1f, 0.2f, 0.92f));
            float w = Mathf.Min(900 * s, Screen.width - 20), h = Mathf.Min(760 * s, Screen.height - 20);
            var r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            Fill(r, new Color(0f, 0f, 0f, 0.6f));
            float x = r.x + 24 * s, y = r.y + 12 * s, inner = w - 48 * s, row = 46 * s;
            Shadowed(new Rect(r.x, y, w, 50 * s), "PLAY WITH FRIENDS", mid);
            y += 56 * s;

            if (!string.IsNullOrEmpty(Net.Notice))
            {
                var warn = new GUIStyle(small);
                warn.normal.textColor = new Color(1f, 0.75f, 0.4f);
                Label(new Rect(x, y, inner, 56 * s), Net.Notice, warn);
                y += 60 * s;
            }

            if (!Net.Online) y = DrawOnlineOffline(x, y, inner, row);
            else if (Net.IsHost) y = DrawOnlineHosting(x, y, inner, row);
            else
            {
                Label(new Rect(x, y, inner, 60 * s), Net.Game.State, small);
                y += 64 * s;
                if (PadNav.Button(new Rect(x, y, 300 * s, row), "Leave this game", button)) Net.Leave("You left the game.");
            }

            if (PadNav.Button(new Rect(r.xMax - 224 * s, r.yMax - row - 14 * s, 200 * s, row), "Close", button)) OnlineMenuOpen = false;
        }

        float DrawOnlineOffline(float x, float y, float inner, float row)
        {
            // ---- Steam ---------------------------------------------------------------
            Label(new Rect(x, y, inner, 30 * s), "THROUGH STEAM (friends anywhere)", small);
            y += 32 * s;
#if WW_STEAM && UNITY_STANDALONE
            if (!SteamBoot.Ensure())
            {
                Label(new Rect(x, y, inner, 56 * s), SteamBoot.Problem, small);
                y += 60 * s;
            }
            else
            {
                if (PadNav.Button(new Rect(x, y, 380 * s, row), "Host a game for Steam friends", button))
                    Net.Host(new SteamTransport());
                y += row + 10 * s;
                int shown = 0;
                foreach (var f in SteamTransport.OnlineFriends())
                {
                    if (f.Lobby == 0 || shown >= 4) continue;
                    if (PadNav.Button(new Rect(x, y, 380 * s, row), "Join " + f.Name, button))
                        Net.Join(new SteamTransport(), f.Lobby.ToString());
                    y += row + 6 * s;
                    shown++;
                }
                if (shown == 0)
                {
                    Label(new Rect(x, y, inner, 56 * s), "None of your Steam friends is hosting right now. When one is, a \"Join\" button shows up here.", small);
                    y += 60 * s;
                }
            }
#else
            Label(new Rect(x, y, inner, 84 * s),
                "Steam play needs the free Steamworks.NET plugin added to the Unity project (about two minutes, see ONLINE.md in the project folder). Until then you can test with a direct connection below.", small);
            y += 88 * s;
#endif

            // ---- Direct ---------------------------------------------------------------
            y += 10 * s;
            Label(new Rect(x, y, inner, 56 * s), "DIRECT CONNECTION (testing: two copies on this PC, or PCs on the same Wi-Fi)", small);
            y += 34 * s;
            Label(new Rect(x, y + 8 * s, 150 * s, 30 * s), "Your name", small);
            directName = GUI.TextField(new Rect(x + 150 * s, y, 230 * s, row), directName, 18, field);
            if (PadNav.Button(new Rect(x + 400 * s, y, 300 * s, row), "Host a direct game", button))
                Net.Host(new LanTransport { PlayerName = directName });
            y += row + 10 * s;
            Label(new Rect(x, y + 8 * s, 150 * s, 30 * s), "Host's address", small);
            joinAddress = GUI.TextField(new Rect(x + 150 * s, y, 230 * s, row), joinAddress, 40, field);
            if (PadNav.Button(new Rect(x + 400 * s, y, 300 * s, row), "Join that address", button))
                Net.Join(new LanTransport { PlayerName = directName }, joinAddress);
            y += row + 10 * s;
            Label(new Rect(x, y, inner, 56 * s), "127.0.0.1 means \"this same PC\". Start the host first, then join from the second copy.", small);
            return y + 60 * s;
        }

        float DrawOnlineHosting(float x, float y, float inner, float row)
        {
            var game = Net.Game;
            Label(new Rect(x, y, inner, 30 * s), game.State, small);
            y += 34 * s;
            Label(new Rect(x, y, inner, 84 * s), game.Transport.HostHint, small);
            y += 88 * s;
#if WW_STEAM && UNITY_STANDALONE
            var steam = game.Transport as SteamTransport;
            if (steam != null)
            {
                Label(new Rect(x, y, inner, 30 * s), "Invite a Steam friend who is online (they need the game open):", small);
                y += 32 * s;
                int shown = 0, col = 0;
                foreach (var f in SteamTransport.OnlineFriends())
                {
                    if (shown >= 8) break;
                    var br = new Rect(x + col * (inner * 0.5f), y, inner * 0.5f - 10 * s, row);
                    bool invited = invitedAt.ContainsKey(f.Id.m_SteamID) && Time.unscaledTime - invitedAt[f.Id.m_SteamID] < 5f;
                    if (PadNav.Button(br, invited ? "Invited " + f.Name : "Invite " + f.Name, button) && steam.Invite(f.Id))
                        invitedAt[f.Id.m_SteamID] = Time.unscaledTime;
                    shown++;
                    if (++col == 2) { col = 0; y += row + 6 * s; }
                }
                if (col != 0) y += row + 6 * s;
                if (shown == 0) { Label(new Rect(x, y, inner, 30 * s), "No Steam friends are online right now.", small); y += 34 * s; }
            }
#endif
            y += 10 * s;
            if (PadNav.Button(new Rect(x, y, 300 * s, row), "Stop hosting", button)) Net.Leave("You stopped hosting. Bots took your friends' places.");
            return y + row;
        }

        static readonly Dictionary<ulong, float> invitedAt = new Dictionary<ulong, float>();

        // ---- Hero screen, while online: who is here, switch crews, start ------------------
        void DrawOnlineStrip(RoundManager rm)
        {
            float h = 96 * s;
            var r = new Rect(0, Screen.height - h, Screen.width, h);
            Fill(r, new Color(0f, 0f, 0f, 0.6f));

            // Everyone who is a person (not a bot), by crew.
            string who = "";
            foreach (Team t in new[] { Team.Orange, Team.Teal })
            {
                string line = "";
                int bots = 0;
                foreach (var k in rm.Kids)
                {
                    if (k.Team != t) continue;
                    if (!k.IsHuman) { bots++; continue; }
                    line += (line == "" ? "" : ",  ") + k.DisplayName + " (" + (k.PickedHero != null ? k.PickedHero.Name : "picking...") + ")";
                }
                who += TeamInfo.Name(t) + ":  " + (line == "" ? "" : line + "  +  ") + bots + (bots == 1 ? " bot" : " bots") + "\n";
            }
            Label(new Rect(20 * s, r.y + 14 * s, Screen.width - 760 * s, h), who, small);

            float bw = 330 * s, bh = 62 * s, by = r.y + (h - bh) * 0.5f;
            string other = TeamInfo.Name(TeamInfo.Other(rm.Player.Team));
            if (PadNav.Button(new Rect(Screen.width - 2 * bw - 40 * s, by, bw, bh), "Switch to the " + other, button))
            {
                if (Net.IsClient) Net.Game.SendCommand(NetCommand.SwitchCrew, 0);
                else if (!Net.Game.HostSwitchCrew(rm.Player)) Toast("The " + other + " has no free spot");
            }
            var startRect = new Rect(Screen.width - bw - 20 * s, by, bw, bh);
            if (Net.IsHost)
            {
                if (PadNav.Button(startRect, "START THE MATCH", button)) rm.StartMatch();
            }
            else Label(startRect, "Waiting for the host\nto start the match", center);
        }
    }
}
