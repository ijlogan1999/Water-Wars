# Playing Water Wars online with friends

One person **hosts**. Friends **join** and each takes over one of the bots'
kids. Bots keep every spot nobody has taken, so 2 friends can play a full 5v5.
A friend can join or leave in the middle of a match; a bot hands over or takes
back their kid.

Everything is under **Play with friends**: a button at the top right of the
hero screen, and in the Esc menu.

There are two ways to connect:

| Way | Good for | Needs |
| --- | --- | --- |
| **Direct connection** | Testing by yourself with two copies on one PC, or PCs on the same Wi-Fi | Nothing |
| **Steam** | Friends anywhere | Steam running on both PCs, and the free Steamworks.NET plugin in the project (Part 2) |

---

## Part 1. Test it by yourself first (10 minutes, no Steam needed)

You need two copies of the game running: one inside Unity, and one "build"
(the game as a normal .exe).

1. In Unity: **File → Build Profiles** (older versions: Build Settings).
   Pick **Windows**, press **Build**, and make a new empty folder for it,
   for example `Builds/WaterWars` inside the project. Wait for it to finish.
2. Open that folder and double-click **the .exe**. This is copy 1.
   On the hero screen press **Play with friends → Host a direct game**.
   Windows may ask whether to allow it through the firewall: allow it.
   Press **Close**.
3. Back in Unity, press **Play**. This is copy 2.
   Press **Play with friends → Join that address** (leave the address as
   `127.0.0.1`, which means "this same PC").
4. Both hero screens now show two people in the strip along the bottom.
   Each picks a hero. In copy 1 (the host) press **START THE MATCH**.

What to check:

- You can see each other run, jump, crouch and squirt.
- Soak, towels, money and the score match on both screens.
- Grab the flag in one copy; the other copy sees it on that kid's back.
- **Switch to the Teal crew** on the hero screen puts you on opposite crews.
- Close copy 2 in the middle of a round: the feed in copy 1 says they left
  and a bot carries on with that kid.

## Part 2. Add Steam (one time, about 2 minutes)

Until Water Wars has its own page on Steam, it uses Steam's public test id
480, called "Spacewar". That is the normal way to test before release. While
you play, Steam will show you as playing Spacewar.

**Way A (try this first):**

1. In Unity: **Window → Package Manager** (Unity 6.3: **Window → Package
   Management → Package Manager**).
2. Press the **+** at the top left → **Install package from git URL...**
3. Paste this and press Install:
   `https://github.com/rlabrecque/Steamworks.NET.git?path=/com.rlabrecque.steamworks.net`

If Unity complains that it can't find "git", use Way B.

**Way B:**

1. Go to https://github.com/rlabrecque/Steamworks.NET/releases and download
   the newest file ending in `.unitypackage`.
2. In Unity: **Assets → Import Package → Custom Package...**, pick that
   file, and press **Import**.

Either way, wait for Unity to finish. The Console (Window → General →
Console) should then say:
*"Water Wars: found Steamworks.NET. Steam play is now switched on."*
You can re-check any time with the menu **Water Wars → Check Steam Setup**.
Then close Unity and open the project again once, so Steam picks up the
`steam_appid.txt` file that was made in the project folder.

## Part 3. Play with a friend over Steam

Your friend needs the game too:

1. Build the game again (Part 1, step 1), so the build includes Steam.
2. Zip the whole build folder and send it to your friend (Google Drive,
   Discord...). They unzip it anywhere. They do not need Unity.
3. Both of you: start **Steam** and sign in. You must be Steam friends, on
   two different Steam accounts.
4. **You:** start the game → **Play with friends → Host a game for Steam
   friends**.
5. **Your friend:** start the game → **Play with friends**. A button
   **Join (your Steam name)** appears. They press it.
   (Or you press **Invite (their name)** in your menu and they accept the
   invite in Steam, with the game already open.)
6. Pick heroes, then you press **START THE MATCH**.

## Good to know

- **The host's computer runs the game.** It decides who got soaked, so nobody
  can disagree. If the host quits, the match ends for everyone; joiners drop
  back to their own game against bots.
- **Joiners feel a small delay when moving** (a split second, the trip to the
  host and back). Looking around is instant. The host feels no delay. Making
  joiners' movement instant too ("prediction") is a later step.
- **Only the host** can start the match, skip the allowance phase with Enter,
  restart, or press Play again.
- **Everyone needs the same build.** If you change the game, send your friend
  the new build. Mismatched copies refuse to connect and say why.
- **Direct connection over the internet** (not just the same Wi-Fi) only works
  if the host forwards port **7777** on their router. Steam avoids all that.
- **Up to 10 people** (5 per crew). It has only been compile-checked so far,
  not played, so expect some rough edges on the first try.

## If something goes wrong

| What you see | What to do |
| --- | --- |
| "Couldn't reach Steam" | Start Steam and sign in, then try again. In a build, check `steam_appid.txt` sits next to the .exe (the build step copies it). |
| The Steam section says the plugin is missing | Do Part 2, then **Water Wars → Check Steam Setup**. |
| Friend sees no "Join" button | Are you Steam friends, both online (not invisible)? Is your host menu showing "Friends-only Steam lobby is open"? Use **Invite** instead. |
| "Couldn't open port 7777" | Another copy is already hosting a direct game on this PC. |
| "different version" | Send your friend your newest build. |
| Red errors in Unity's Console after adding the plugin | Copy the first red line into the project chat. |
