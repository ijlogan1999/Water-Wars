# Water Wars

An original 5v5 round-based tactical hero shooter: neighborhood kids, a 1990s
summer afternoon, and water toys. Nobody gets hurt, they just get soaked and
sit on the curb.

This repo is the Unity project. Right now it holds the **first
prototype**: a grey-box map, first-person movement, water toys, the Soak
meter, towels, the allowance buy phase, and two round loops against bots:
**Big Splash** (plant and disarm, the mode we are testing gunplay in) and
Flag Rush (on Juniper Green).

You can also **play online with friends**: one person hosts, friends join and
take over bots. See [ONLINE.md](ONLINE.md) for how to test it and how to add
Steam.

---

## 1. Install Unity (one time)

1. Download and install **Unity Hub**: https://unity.com/download
2. Open Unity Hub, sign in (a free Personal license is fine).
3. Go to **Installs → Install Editor** and install **Unity 6.3 LTS**
   (any Unity 6 version starting with `6000.` works; LTS means "long-term
   support", the stable one). When it asks about modules, you can skip them
   all for now. Add "Windows Build Support" later when you want to make a
   build to share.

## 2. Get the project on your computer

Easiest way, with GitHub Desktop (https://desktop.github.com):

1. In GitHub Desktop: **File → Clone repository**, pick `water-wars`.
2. Remember the folder it clones into.

## 3. Open it in Unity

1. In Unity Hub: **Projects → Add → Add project from disk**, and pick the
   `water-wars` folder (the one that contains `Assets` and `Packages`).
2. Click the project to open it. **The first open takes a few minutes**
   while Unity builds its `Library` folder. That's normal.
3. If Unity Hub says the project was made with a different Unity version,
   choose your installed Unity 6 version and click **Continue / Open**.
4. If a box pops up about the **new Input System** and asks to restart, click
   **Yes**. The game works with either input setting.
5. Unity opens the scene `Assets/Scenes/Prototype.unity` by itself (it creates
   it the first time). If not, use the menu **Water Wars → Open Prototype
   Scene** at the top of the editor.

## 4. Play

1. Press the **Play** button (▶, top middle of the editor).
2. Click inside the Game view so it captures your mouse.
3. Pick a hero, then play. Press **Esc** to get your mouse back. Press Play
   again to stop.

Tip: in the Game view's top bar, turn on **Maximize On Play** for a bigger
screen.

### Controls

| Key | What it does |
| --- | --- |
| Mouse | Look around |
| Left click | Squirt |
| W A S D | Move |
| Space | Jump |
| Ctrl or C | Crouch (steadier aim) |
| Shift | Walk (steadier aim) |
| R | Reload |
| Right click | Scope in (sniper toys), or your hero sidearm's extra (Boy Scout refill, Mama Logan's nozzle, Class Clown's banana peel) |
| 1 / 2 | Main toy / sidearm |
| Q | Hero ability (bought in the Lemonade Stand) |
| X | Hero ultimate (charges up: see below) |
| F | Throw a water balloon (bought, $2) |
| V | Hero action (the Bully's shove, the Twins' switch) |
| E (hold) | Plant the Big One (attackers) or disarm it (defenders) |
| G | Drop the Big One for a teammate |
| Z | Dye Raid: swap your nozzle between clear water and dye. In the allowance phase (or while waiting to come back): pick how much dye to carry |
| B | Buy menu ("Lemonade Stand"), during the allowance phase |
| Enter | Skip the rest of the allowance phase |
| Tab | Scoreboard |
| F1 | Show frames per second (is the game smooth?) |
| F2 | While you're out: free camera to watch the bots (WASD, mouse, Space up, C down, Shift fast) |
| Esc | Free the mouse, settings, restart |
| [ and ] | Mouse sensitivity down / up |

### Controller (Xbox, PlayStation or Switch Pro pad plugged into the PC)

Just plug it in; the game switches to it the moment you touch it, and back to the
mouse when you move the mouse.

| Button | What it does |
| --- | --- |
| Left stick | Move (push it part way to walk) |
| Right stick | Look (hold it all the way over to spin faster) |
| RT / R2 | Squirt |
| LT / L2 | Scope in, or your sidearm's extra |
| A / Cross | Jump |
| B / Circle | Crouch (hold). In menus: back |
| X / Square | Tap: reload. Hold: grab, plant, refill at a spigot |
| Y / Triangle | Hero ultimate. In the allowance phase: buy menu |
| LB / L1 | Hero ability |
| RB / R1 | Hero action |
| D-pad up / down | Water balloon / drop |
| D-pad left / right | Main toy / sidearm |
| R3 (click the right stick) | Dye Raid: swap nozzle, or pick how much dye to carry |
| L3 (hold) | Walk |
| Start / Options | Menu |
| View / Share (hold) | Scoreboard |
| In any menu | D-pad or left stick moves the yellow outline, A presses |

Aim assist is on for the controller only (never the mouse): over an enemy you can
see, your aim slows down and drifts with them a little while you move or turn. It
never aims for you when you hold still. Turn it off or change it in `Tuning.cs`
(`AimAssist...`). The Esc menu's Slower / Faster buttons change controller look
speed too.

## 5. What's in the prototype

* **Dye Raid (the main mode now).** Both crews attack at the same time. Each
  crew has 3 goals in the OTHER crew's half, and the first crew to finish 2
  wins the round (first to 5 rounds wins the match):
  1. **Soak It:** hose their laundry line with your crew's dye until it's
     all your color. They can rinse it with clear water.
  2. **Targets:** fill the 4 buckets on posts with dye until they tip over.
  3. **Tag Out:** soak out 4 of them while they're mostly your color.

  Your backpack holds 100 water. Press **Z** while shopping to pick how much
  of it is dye (0, 25, 50 or 75). Dye only soaks kids half as much, so carry
  too much and you lose fights; too little and you can't do goals. In a round,
  **Z** swaps your nozzle. Clear water refills at spigots (hold **E**), dye only
  in your own spawn, from your crew's barrel (250 per round, shared). You get
  **2 lives** a round: soaked once, you're back in your spawn after 6 seconds.
  It plays on Juniper Green. Every number is in `Tuning.cs` under "Dye Raid".
  To go back to Big Splash, set `Mode = GameMode.BigSplash` in `Tuning.cs`.

* **Maps:** one big neighborhood, **Maple Park**: about 110 houses on a grid
  of streets, the Willow Ct cul-de-sac, Maple Park (pavilion, playground,
  courts, ball field), Maple Elementary, and Turtle Creek with a footbridge.
  Each match is played on a small piece of it. Attackers start on a street,
  run a narrow lane through two houses' yards, and come out where the two
  plant sites are. Everything else is closed off by roadblocks (car crash,
  moving truck, road work, ...), shut gates, fences and hedges. There are six
  maps: **Park Run, Willow Court, Schoolyard, Creekside, Pine St Backyards,
  Hickory Corner**. Each match picks one at random (the name shows while you
  shop). To always play one map, set `MapChoice` in `Tuning.cs` to its number
  (1 to 6); to switch maps every round, set `NewMapEachRound = true`.
* **Soak meter:** 0 to 100. Face hits count double, leg hits count 0.75. At
  100 you're Soaked, sit on the curb, and watch a teammate until next round.
  No drying on its own mid-round.
* **Towels:** Hand Towel ($4) absorbs 25 soak, Beach Towel ($10) absorbs 50.
* **Water toys:** 13 of them, one per genre weapon type, each based on a
  real kind of water toy (see the table below). Hover over a toy in the
  buy menu to see its stats. Normal reloads for now.
* **Your 12 heroes**, from the design doc: Richy, Sweet Tooth (Duelists);
  The Bully, Lil' Timmy, Boy Scout (DPS); Mama Logan, Darling, Mama's Boy
  (Sentinels); Tattle Tale, Class Clown, Nerd (Utility); The Twins
  (Specialist). Each has a passive, a bought ability [Q], an ultimate [X]
  and their own free sidearm. Hover a hero on the pick screen to read the
  whole kit. Every kid in a match plays a different hero (bots take the
  rest). Class rules: DPS heroes are soaked at 85 instead of 100,
  Sentinels run about 5% slower, Utility ultimates take longest to charge.
* **Ultimate points:** +1 per enemy you soak, +1 at the end of each round,
  +1 for planting or disarming. Duelists and DPS need 6, Sentinels and the
  Twins 7, Utility 8.
* **Water balloons** [F]: $2 each, burst and soak everyone within 3.5 m. Most
  heroes carry one, the Boy Scout two.
* **Flag Rush** (to play it, set `Mode = GameMode.FlagRush` and `MapChoice = 7`
  in `Tuning.cs`; map 7 is Juniper Green): the flag
  starts on a stand in the middle. Hold E next to it for 6 s to grab it (an
  enemy splash starts you over). Your crew attacks for the rest of the round
  and gets 1 point. Carry it to the other crew's zone (tinted their color)
  and hold E for 7 s: you win the round on the spot (1 point). The carrier
  can shoot; if they're soaked the flag drops and only attackers can pick it
  up. No respawns; soaking the whole other crew also wins. 10:00 with no plant:
  the defenders win. First to 11 points. Money carries over between rounds;
  if you lived through the round you keep your gear, if you got soaked you
  start the next round with just your sidearm. For now the flag looks like a
  plain yellow flag on a pole (it can be rethemed later).
* **Real water:** every toy shoots water that flies through the air and drops
  on the way, with a stream behind it. Pressure toys are fast and nearly flat;
  cans and buckets lob. Water splashes off what it hits, leaves wet patches
  that dry (puddles if you hose one spot), runs down walls, and wet kids shine
  and drip. All the numbers are under "Real water" in `Tuning.cs`; set
  `AllWaterFlies = false` there to get the old instant shots back.
* **Big Splash** (the main mode right now, on the other six maps): 30 s allowance phase, 1:40 rounds, 4 s plant, 40 s fuse,
  7 s disarm with a 3.5 s checkpoint, "Streetlights" when time runs out,
  first to 7, sides swap after round 6, sudden death at 6-6.
* **Allowance:** start $8, win $30, loss $19 (+$5 per loss in a row, up to
  $29), $2 per soak, $3 to every attacker on a plant, max $90.
* **Bots:** 4 teammates and 5 opponents so you can play a full 5v5 alone.

### The water toys, and what to model them on

| Toy | Type | Cost | Based on (look this up for reference) |
| --- | --- | --- | --- |
| Squirt Pistol | Sidearm | Free | Classic clear plastic squirt pistol |
| Twin Squirters | Sidearm | $5 | Two little dollar-store squirt pistols, one per hand |
| Spray Bottle | Sidearm (close spray) | $4 | Trigger spray bottle / plant mister |
| Bulb Blaster | Sidearm (heavy hitter) | $8 | Big squeeze-bulb water pistol |
| Motor Squirter | SMG | $11 | Battery-powered motorized water gun |
| Bottle Rocket Blaster | SMG (3-shot burst) | $14 | Blaster with an upside-down 2-liter soda bottle tank |
| Watering Can | Shotgun | $9 | Metal garden watering can with a sprinkler head |
| Bucket Toss | Shotgun (one huge slosh) | $12 | Plastic beach bucket |
| Pump-Action Soaker | Rifle (arcing) | $26 | Pump-action water blaster with a big tank on top |
| Pressure Rifle | Rifle (instant) | $28 | Air-pressure water rifle with a pressure chamber |
| Pool Tube | Sniper (light) | $15 | Foam pool-noodle pump shooter |
| Pressure Cannon | Sniper (heavy) | $40 | High-pressure blaster with a backpack tank |
| Garden Hose Nozzle | Heavy | $30 | Pistol-grip hose nozzle with a hose reel backpack |

All toy numbers live in `Toys.cs`.

## 6. How the code is organized

Everything lives in `Assets/WaterWars/Scripts`. Each file starts with a
plain-English note about what it does.

| File | What it does |
| --- | --- |
| `Tuning.cs` | **All the numbers.** Timers, prices, soak amounts, speeds, bot difficulty. Start here to change how the game feels. |
| `Toys.cs` | All 13 water toys: stats, costs, and the real toy each is based on. |
| `Definitions.cs` | Teams and hit zones. |
| `Heroes.cs` | **The 12 heroes as data**: names, classes, prices, descriptions, and each hero's own sidearm. Change a hero's price or wording here. |
| `HeroKits.cs` | What each hero actually does, one section per hero, with the numbers right next to what they do. |
| `HeroKit.cs` | The shared hero machinery: things that can be soaked (butler, fan, Jenny, Toy Wall), zones and clouds, made-in-code sounds. |
| `GameBootstrap.cs` | The starting point. Builds the light, map, kids, referee and HUD when you press Play. |
| `MapBuilder.cs` | Builds the chosen map out of grey boxes: houses, fences, park, school, roadblocks. |
| `NeighborhoodData.cs` | Every house, fence, gate and map of Maple Park as numbers (made by the scripts in `Tools/`, don't edit by hand). |
| `Blueprint/BlueprintCompiler.cs` | **Maps as text.** Reads the letter-drawing maps in `Assets/WaterWars/Resources/Maps/` and turns them into maps the game builds. A file with the same name as a built-in map replaces it. |
| `Editor/MapPainter.cs` | **Water Wars > Map Painter**: paint, check, save and play-test those maps inside Unity. |
| `NeighborhoodTypes.cs` | What a lot, a map, a site and a roadblock look like as data. |
| `Kid.cs` | Anyone playing: body, Soak meter, towel, money, toys, moving and shooting, hero ability and ultimate, status effects (blinded, dizzy, rattled, slowed, revealed). |
| `PlayerController.cs` | Turns your mouse and keyboard into actions, and runs your camera. |
| `BotBrain.cs` | The computer players. |
| `WaterShots.cs` | What happens when water leaves a toy: flying water and its streams, balloons, splashes, wet patches. |
| `BigOne.cs` | The Big One water balloon: carried, dropped, planted, disarmed, burst. |
| `RoundManager.cs` | The referee: phases, win conditions, score, allowance, the buy menu rules. |
| `Hud.cs` | Everything drawn on screen. |
| `NavGraph.cs` | How bots find their way around the map. |
| `WWInput.cs` | Reads the keyboard and mouse (works with both of Unity's input systems). |
| `Editor/PrototypeSceneSetup.cs` | Makes the Prototype scene and the **Water Wars** menu in the editor. |
| `Net/NetGame.cs` | **Online play.** Start here: the top of the file explains how hosting and joining work. |
| `Net/PlayerInput.cs` | The keys a joiner sends to the host, and how a kid acts on them. |
| `Net/NetTransport.cs`, `Net/SteamTransport.cs` | How the packets travel: a direct connection, or through Steam. |
| `Net/NetMirror.cs` | Shows hero gadgets (butler, Toy Wall, stink clouds...) on joiners' screens. |
| `Net/NetBuffer.cs` | Packs numbers and text into packets. |
| `Net/HudOnline.cs` | The "Play with friends" menu. |
| `Editor/SteamSetup/SteamSetup.cs` | Switches Steam play on when the Steamworks.NET plugin is in the project. |

The game builds itself in code when you press Play, so the scene looks
almost empty in the editor. That's on purpose: nothing can get unhooked by
accident, and you can read the whole game in these files.

### Try a change

1. Open `Assets/WaterWars/Scripts/Tuning.cs` (double-click it in Unity's
   Project window).
2. Change `RunSpeed = 5.5f` to `RunSpeed = 8f`.
3. Save, go back to Unity, wait for the little spinner to finish, press Play.
   You're faster now.

### Make or change a map (Map Painter)

1. In Unity, open **Water Wars > Map Painter** (menu at the top).
2. Pick a map from the list, or press **New map** (or **Copy** to start from the one you're on).
3. Pick a letter on the left, then paint on the grid: left mouse paints, **Shift + drag**
   fills a box, right-click picks up the letter under the mouse. Keep **Mirror** on so
   both crews get the same map turned round.
4. Press **Check**: it lists anything wrong (with row and column) and how many seconds
   each crew runs to its goals.
5. Press **Save**, then **Play this map** to walk around it.

The maps are plain text files in `Assets/WaterWars/Resources/Maps/`, so GitHub Desktop
shows exactly which squares changed. Dye Raid maps mark the goals by hand with `3`
(Orange's laundry), `4` (Orange's buckets), `5` (Teal's laundry), `6` (Teal's buckets);
each crew's goals go in the other crew's half. The old Python tools in `Tools/` still
work but are no longer needed.

## 7. Saving your work to GitHub

After opening the project, Unity creates a `.meta` file next to every file
and folder (it uses them to keep track of things). Commit those: they belong
in git. Unity's big `Library` and `Temp` folders are ignored on purpose.

## 8. What's next

1. Online play is in (see [ONLINE.md](ONLINE.md)). Next for it: playtest
   with friends, then make joiners' movement feel instant ("prediction").
2. Playtesting and balancing the 12 heroes (every number is in `HeroKits.cs`
   and `Heroes.cs`), then real models and sounds for their gadgets.
3. Art: your Blender models replace the grey boxes; the golden-hour cartoon
   look and the sticker-style UI from the design doc.

Design doc: "Water Wars: Game Design Doc" (Claude Docs).
