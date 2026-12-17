// Tuning.cs
// ---------------------------------------------------------------------------
// Every number that decides how the game FEELS lives in this one file, so you
// can tweak the game without hunting through code. Change a number, save the
// file, go back to Unity, and press Play again.
//
// Most numbers come straight from the design doc ("Big Splash" rules,
// allowance economy, toy table). Units: seconds, meters, and "soak" points.
// ---------------------------------------------------------------------------

namespace WaterWars
{
    public static class Tuning
    {
        // ---- Game mode -----------------------------------------------------
        // BigSplash (the original mode, and the one we are testing gunplay in): attackers
        // plant the Big One on a site, defenders disarm it. First to 7 rounds.
        // FlagRush: a flag starts in the middle of the map. Whichever crew grabs it attacks
        // for the rest of the round and carries it to the other crew's zone. It needs a
        // Flag Rush map (set MapChoice to 7, Juniper Green).
        // To switch, change the word after "GameMode." below.
        // DyeRaid (the new main mode): both crews attack at once. Each crew has 3 goals in the
        // other crew's half (soak the laundry, fill the buckets, tag out 4 kids with dye);
        // first to 2 wins the round. It plays on the long two-ended maps (Juniper Green).
        public const GameMode Mode = GameMode.DyeRaid;

        // ---- Real water ----------------------------------------------------
        // true  = every toy shoots real water that flies through the air: it takes a moment
        //         to arrive and it drops on the way, so far shots need a little aiming high.
        //         High-pressure toys are fast and nearly flat; cans and buckets lob.
        // false = the old way: some toys hit the instant you click, like a laser.
        public const bool AllWaterFlies = true;
        // For the toys that used to hit instantly: how fast their water flies (meters per
        // second) = PressureSpeedBase + the toy's Range x PressureSpeedPerRange. So a
        // Squirt Pistol is about 95 m/s and a Pressure Cannon about 150. Lower = floatier.
        public const float PressureSpeedBase = 60f;
        public const float PressureSpeedPerRange = 0.75f;
        public const float PressureGravity = 4f;      // how fast that water drops (9.8 is real life)
        // How things look. None of these change who gets wet.
        public const float StreamLengthMeters = 14f;  // longest unbroken jet a hold-to-fire toy draws
        public const float SquirtLengthMeters = 3.5f; // length of one squirt from a click-per-shot toy
        public const float WetSpotSeconds = 14f;      // how long a wet patch takes to dry
        public const float WetSpotMaxSize = 1.8f;     // biggest puddle from hosing one spot (meters across)
        public const int MaxWetSpots = 140;           // oldest patches dry early past this (keeps the game fast)
        public const float DripsPerSecondSoaked = 9f; // drips off a kid who is nearly Soaked
        public const bool ScreenDroplets = true;      // drops run down your screen when you get hit

        // ---- How shooting feels (Phase 1) ----------------------------------
        // Spray pattern: the first shot (standing still) goes almost exactly where you aim.
        // Holding the trigger, shots climb then sway along the same path every time, so you
        // can learn to pull against it. Let go briefly and it resets.
        public const float FirstShotSpreadFactor = 0.15f; // first shot's wobble, compared to the toy's normal wobble
        public const float SprayRandomFactor = 0.5f;      // random wobble left on top of the pattern while standing
        public const float SprayPatternScale = 1f;        // bigger = the pattern drifts further. 0 = no pattern.
        // Camera kick: your view jumps up a little each shot and settles back.
        public const float CameraKickDegrees = 0.35f;     // per shot for a normal toy (snipers kick 4x)
        public const float CameraSettlePerSecond = 9f;    // degrees per second it settles back
        // Distance: past a toy's FalloffStart, soak fades smoothly down to this much at its max range.
        public const float SoakAtMaxRange = 0.5f;

        // ---- Wetness and drying ----------------------------------------------
        // Kids show three stages: DAMP (up to a third), WET (two thirds), DRENCHED.
        // Drying: go this long without being hit and you dry back to the START of the stage
        // you're in (never further). So chip hits fade, but a real soaking sticks.
        public const bool DryWithinStage = true;   // false = no drying at all (the old way)
        public const float DryAfterSeconds = 3f;
        public const float DryPerSecond = 12f;

        // ---- Dye Raid ---------------------------------------------------------
        public const int DyeRoundsToWin = 5;          // first to 5 rounds wins the match
        public const float DyeRoundSeconds = 180f;    // 3:00 per round
        public const int LivesPerRound = 2;           // soaked on your first life: back in after a few seconds
        public const float RespawnSeconds = 6f;
        // Water: one backpack tank. You pick how much of it is dye before the round.
        public const float TankUnits = 100f;
        public static readonly int[] DyeSplits = { 0, 25, 50, 75 };   // choices for how much dye to carry
        public const int DefaultDyeSplit = 25;
        public const float UnitsPerMagazine = 25f;    // refilling a toy from empty uses this much of your tank
        public const float NozzleSwapSeconds = 0.35f; // Z: switch between clear water and dye
        public const float TeamDyeBarrel = 250f;      // dye each crew has to share per round
        public const float DyeSoakFactor = 0.5f;      // dye soaks kids at half strength (clear water wins fights)
        // Goals
        public const float SoakItNeeds = 300f;        // soak (from dye) to fully soak the laundry
        public const float RinseFactor = 0.35f;       // clear water from the other crew rinses it this much slower
        public const float BucketNeeds = 45f;         // dye soak to fill one bucket
        public const float BucketLeakPerSecond = 0.04f; // a half-full bucket nobody's hit for 4 s leaks
        public const int TagOutsNeeded = 4;           // enemy lives to soak out while they're mostly your color
        public const float ObjectiveDepth = 0.72f;    // how far toward the enemy spawn the goals sit (0 = your spawn, 1 = theirs)
        public const float ObjectiveSpread = 0.55f;   // how far out to the sides (0 = middle, 1 = map edge)
        // Refills
        public const float SpigotPerSecond = 30f;     // hold E at a spigot: clear water
        public const float SpigotReach = 2.2f;
        public const float SpawnRefillPerSecond = 40f;
        public const float SpawnRefillRadius = 9f;

        // ---- Flag Rush -----------------------------------------------------
        public const int PointsToWin = 11;          // 1 point for winning a round, 1 for grabbing the flag. First to 11.
        public const float FlagRoundSeconds = 600f; // 10:00. No plant by then: the defenders win.
        public const float FlagGrabSeconds = 6f;    // Hold E next to the flag this long to grab it (Ian: 5 to 10 s).
        public const float FlagPlantSeconds = 7f;   // Hold E in the enemy zone this long to plant it (Ian: 5 to 10 s).
        public const float FlagReach = 2.2f;        // How close you must stand to the flag to grab it.
        // Getting hit by an enemy while grabbing or planting starts you over from zero.

        // ---- Match (Big Splash) --------------------------------------------
        public const int TeamSize = 5;            // 5v5. You + 4 bot teammates vs 5 bots.
        public const int RoundsToWin = 7;         // Big Splash: first to 7 rounds.
        public const int SwapSidesAfterRound = 6; // Teams switch attack/defend after round 6.
        // Which side YOU start on. true = you defend the sites first (attack after the swap),
        // false = you attack first.
        public const bool YouStartOnDefense = true;

        // ---- Map -----------------------------------------------------------
        // Every match picks one of the Maple Park maps (see NeighborhoodData.Maps):
        //   1 Park Run, 2 Willow Court, 3 Schoolyard, 4 Creekside,
        //   5 Pine St Backyards, 6 Hickory Corner, 7 Juniper Green (the Flag Rush map).
        // 0 = a random one each match (a Flag Rush map in Flag Rush, one of the six others in Big Splash). Set a number to always play that map.
        public const int MapChoice = 0;   // 0 = a random Big Splash map. Use 7 with Mode = FlagRush.
        // Set this to true to switch to a different map every ROUND instead.
        public const bool NewMapEachRound = false;

        // ---- Round timers --------------------------------------------------
        public const float BuyPhaseSeconds = 30f;     // "Allowance phase". Press Enter to skip it.
        public const float SuddenDeathBuySeconds = 8f;
        public const float RoundSeconds = 100f;       // Big Splash: 1:40 to plant before the Streetlights come on.
        public const float RoundOverSeconds = 5f;     // Pause between rounds.

        // ---- The Big One (plant / disarm) ----------------------------------
        public const float PlantSeconds = 4f;
        public const float FuseSeconds = 40f;
        public const float DisarmSeconds = 7f;
        public const float DisarmCheckpoint = 3.5f;   // Disarm progress past this is kept if you let go.
        public const float DisarmReach = 2.2f;        // How close a defender must be to disarm.
        public const float PickupReach = 1.6f;        // How close an attacker must be to grab a dropped Big One.

        // ---- Soak meter ----------------------------------------------------
        public const float SoakedAt = 100f;           // At 100 you are Soaked and out for the round.
        public const float HeadMultiplier = 2f;       // Splash to the face counts double.
        public const float BodyMultiplier = 1f;
        public const float LegsMultiplier = 0.75f;

        // ---- Towels (armor) ------------------------------------------------
        public const int HandTowelCost = 4;
        public const float HandTowelAbsorb = 25f;
        public const int BeachTowelCost = 10;
        public const int BalloonCost = 2;        // water balloon [F]; most heroes carry 1, the Boy Scout 2
        public const float BeachTowelAbsorb = 50f;

        // ---- Allowance economy ($) -----------------------------------------
        public const int StartMoney = 8;
        public const int MaxMoney = 90;
        public const int WinMoney = 30;
        public const int LossMoney = 19;
        public const int LossStreakBonus = 5;     // +$5 per loss in a row...
        public const int LossMoneyCap = 29;       // ...up to $29.
        public const int SoakReward = 2;          // Per opponent you soak.
        public const int PlantReward = 3;         // Every attacker gets this when the Big One is planted.

        // ---- Movement ------------------------------------------------------
        public const float RunSpeed = 5.5f;
        public const float WalkSpeed = 3f;        // Hold Shift: slower but steadier aim.
        public const float CrouchSpeed = 2.5f;
        public const float JumpHeight = 1.1f;
        public const float Gravity = 20f;         // Higher than real life so jumps feel snappy.
        public const float StandHeight = 1.8f;
        public const float CrouchHeight = 1.2f;
        public const float DefaultMouseSensitivity = 2f;

        // ---- Hero abilities added for Dye Raid (Phase 4) ---------------------------
        public const float TripWireSlow = 0.55f;        // Boy Scout: speed while tripped (1 = normal)
        public const float TripWireSeconds = 3f;        // slowed and revealed this long
        public const float TripWireWidth = 4.5f;        // meters across
        public const float KiddiePoolSeconds = 20f;     // Mama's Boy
        public const float KiddiePoolRadius = 2.5f;
        public const float KiddiePoolPerSecond = 30f;   // clear water per second while you stand in it
        public const float UmbrellaSeconds = 6f;        // Darling: blocks water from the front
        public const float UmbrellaHealth = 150f;
        public const float ButlerDye = 25f;             // Richy: dye the butler brings (Dye Raid)
        public const float FanRinsePerSecond = 8f;      // Mama Logan: the fan rinses dye off laundry in front of it
        public const float PhoneCallDyerSeconds = 4f;   // Tattle Tale: who dyed your goals this recently gets revealed

        // ---- Looks --------------------------------------------------------------
        public const bool UseModels = true;   // false = the old grey boxes (handy to check what you hide behind)
        // The camera's final touch (PostLook.cs). Change these and press Play to see.
        public const bool UsePostLook = true;    // false = off
        public const float GlowThreshold = 1.0f; // how bright something must be to glow (lower = more glow)
        public const float GlowStrength = 0.35f;
        public const float Exposure = 1.15f;     // overall brightness
        public const float Contrast = 1.08f;
        public const float Saturation = 1.15f;   // 1 = as is, more = more colorful
        public const float Vignette = 0.35f;     // darker corners (0 = none)
        public static readonly UnityEngine.Color LightTint = new UnityEngine.Color(1.04f, 1.0f, 0.94f);   // warm lights
        public static readonly UnityEngine.Color ShadowTint = new UnityEngine.Color(0.94f, 0.97f, 1.05f); // cool shadows
        public const bool UseSky = true;          // a proper sky with a sun in it

        // ---- Controller (console and PC pads) -------------------------------
        public const float PadDeadZone = 0.15f;             // right stick: ignore tiny pushes
        public const float PadLookCurve = 2f;               // 1 = straight line, 2 = finer near the middle
        public const float PadLookDegreesPerSecond = 210f;  // full tilt turn speed
        public const float PadTurnBoost = 1.6f;             // full tilt held 0.25 s turns this much faster (spin round)
        public const float PadWalkBelow = 0.6f;             // left stick pushed less than this = walk
        public const float PadTapSeconds = 0.25f;           // X shorter than this = reload, longer = grab / plant
        // Aim assist (controller only, never mouse). Near an enemy you can see:
        public const bool AimAssist = true;
        public const float AimAssistDegrees = 6f;           // how close to your crosshair an enemy must be
        public const float AimAssistRange = 40f;            // meters
        public const float AimAssistSlowdown = 0.55f;       // look speed over an enemy (1 = no slowdown)
        public const float AimAssistPull = 0.3f;            // while you move or turn, your aim follows them this much

        // ---- Camera --------------------------------------------------------
        // How wide the camera lens is, measured top to bottom, in degrees.
        // 74 gives about 106 degrees side to side on a widescreen, the same as
        // CS2 (Valorant is 103). It was 85 (117 side to side): a lens that wide
        // makes fences look shorter and yards look bigger than they are.
        // Bigger = see more but everything looks smaller and farther away.
        public const float FieldOfView = 74f;

        // ---- Bots ----------------------------------------------------------
        public const float BotSightRange = 45f;
        public const float BotReactionMin = 0.2f;   // Seconds before a bot shoots after seeing you.
        public const float BotReactionMax = 0.4f;
        public const float BotAimErrorDegrees = 2f;   // Bigger = worse aim.
        public const float BotSpeed = 5f;
        public const float BotSightAngle = 90f;     // How far to each side bots notice you (degrees).
    }
}
