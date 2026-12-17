// RoundManager.cs
// ---------------------------------------------------------------------------
// The referee. It runs the match from start to finish. There are two modes
// (Tuning.Mode); Flag Rush is the main one.
//
// FLAG RUSH (on a Flag Rush map such as Juniper Green)
//   1. Pick your hero, then the allowance phase, like below. Each crew waits on
//      its own street. Everything from last round is gone; the flag (the Big One)
//      is back on its stand in the middle.
//   2. Rush: both crews run for the flag. Hold E next to it for 6 s to grab it.
//      An enemy hit (or stepping away) starts you over.
//   3. Whoever grabs it: their crew attacks for the rest of the round (+1 point),
//      the other crew defends its own zone. The carrier can shoot. If the carrier
//      is soaked the flag drops; only attackers can pick it up again.
//   4. Plant: stand in the other crew's zone and hold E for 7 s (an enemy hit starts
//      you over). The attackers win the round at once (+1 point). No fuse.
//      Soak the whole other crew: you win the round. 10:00 with no plant: the
//      defenders win. Nobody grabbed the flag in 10:00: nobody scores.
//   First crew to 11 points wins. If both get there in the same round, the round's
//   winner takes the match. Crews keep their side all match (the map is the same
//   both ways round).
//
// BIG SPLASH (the old mode, on the other six maps):
//
//   1. Pick your hero. The bots take the other heroes (no two kids share one).
//   2. Allowance phase (30 s): buy toys, towels, balloons and ability charges. Nobody
//      can move yet. Press Enter to skip ahead.
//   3. Play (1:40): attackers try to plant the Big One at site A or B.
//      * Soak the whole other crew        -> you win the round.
//      * Big One planted and bursts        -> attackers win.
//      * Big One disarmed                  -> defenders win.
//      * Clock runs out with no plant      -> "the streetlights come on",
//                                             everyone goes home, defenders win.
//   4. Round over: hand out allowance, then the next round.
//   Ultimate points: +1 per enemy you soak, +1 per round, +1 for planting or
//   disarming.
//   First crew to 7 rounds wins. Crews swap sides after round 6. At 6-6 the
//   last round is sudden death with a fixed loadout.
//
// ONLINE (see Net/NetGame.cs): only the host's computer runs this referee. Friends
// who join take over a bot's kid; when they leave, the bot comes back. A computer
// that joined doesn't run any of the rules here: the host sends it the score,
// the clock and so on (NetWrite / NetRead at the bottom of this file).
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using UnityEngine;

namespace WaterWars
{
    public enum Phase { HeroSelect, Buy, Play, RoundOver, MatchOver }
    public enum ShopItem { HandTowel, BeachTowel, Balloon, Ability }

    public class RoundManager : MonoBehaviour
    {
        public static RoundManager Instance { get; private set; }

        public MapData Map;
        public readonly List<Kid> Kids = new List<Kid>();
        public Kid Player;
        public BigOne Big;

        public Phase Phase { get; private set; }
        public float PhaseTimeLeft { get; private set; }
        public int Round { get; private set; }
        public bool SuddenDeath { get; private set; }
        public readonly int[] Score = new int[2];
        readonly int[] lossStreak = new int[2];

        public Team Attackers { get; private set; }
        public Team Defenders { get { return TeamInfo.Other(Attackers); } }

        // Plant / disarm progress (the HUD draws bars from these).
        public float PlantProgress { get; private set; }
        public Kid Planter { get; private set; }
        public Kid Disarmer { get; private set; }

        // Flag Rush: who is grabbing the flag right now, and how far along they are (seconds).
        public bool FlagRush { get { return Map != null && Map.FlagRush; } }
        /// Dye Raid (DyeRaid.cs): both crews attack at once. Its rules live in `Dye`.
        public DyeRaidRules Dye { get; private set; }
        public bool DyeRaid { get { return Dye != null; } }
        /// Two-ended modes (Flag Rush, Dye Raid): each crew has its own end of the map.
        public bool TwoEnded { get { return FlagRush || DyeRaid; } }
        public bool RolesDecided { get; private set; }   // false until someone grabs the flag (always true in Big Splash)
        public Team? LastRoundWinner { get; private set; }
        readonly Dictionary<Kid, float> grabProgress = new Dictionary<Kid, float>();
        readonly Dictionary<Kid, float> grabStartedAt = new Dictionary<Kid, float>();
        float plantStartedAt;
        public float GrabProgress(Kid k) { float p; return grabProgress.TryGetValue(k, out p) ? p : -1f; }
        public float PlantSeconds { get { return FlagRush ? Tuning.FlagPlantSeconds : Tuning.PlantSeconds; } }
        public int PointsToWin { get { return FlagRush ? Tuning.PointsToWin : DyeRaid ? Tuning.DyeRoundsToWin : Tuning.RoundsToWin; } }

        // Hints the bots read.
        public Site AttackPlan { get; private set; }   // the site attacking bots go for this round
        public Site HotSite { get; private set; }      // a site where defenders are getting soaked

        public bool CombatAllowed { get { return Phase == Phase.Play; } }
        public bool MovementLocked { get { return Phase == Phase.HeroSelect || Phase == Phase.Buy || Phase == Phase.MatchOver; } }
        public bool IsInteracting(Kid k) { return k != null && (k == Planter || k == Disarmer || grabProgress.ContainsKey(k)); }

        // Messages for the HUD. The big banner can say something different to each crew
        // ("ROUND WON" / "ROUND LOST"), so there is one text per crew.
        readonly string[] banners = new string[2];
        public string Banner { get { return Player != null ? banners[(int)Player.Team] : banners[0]; } }
        public float BannerUntil { get; private set; }
        public readonly List<string> Feed = new List<string>();
        public readonly List<float> FeedTimes = new List<float>();

        readonly Dictionary<Kid, bool> survivedLastRound = new Dictionary<Kid, bool>();

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        // =====================================================================
        // Setup
        // =====================================================================
        static readonly string[] OrangeNames = { "Danny", "Keisha", "Mo", "Theo" };
        static readonly string[] TealNames = { "Ravi", "Becca", "Lou", "Tasha", "Gus" };
        const string SpareName = "Sam";   // the bot that takes your kid if you switch crews online

        public void Setup(MapData map, Transform world)
        {
            Map = map;
            Big = BigOne.Create(world);
            if (map.DyeRaid) Dye = new DyeRaidRules(this, world);

            Player = Kid.Create("You", Team.Orange, true, world);
            Player.BotName = SpareName;
            Player.gameObject.AddComponent<PlayerController>();
            Kids.Add(Player);
            for (int i = 0; i < Tuning.TeamSize - 1; i++) AddBot(OrangeNames[i % OrangeNames.Length], Team.Orange, world);
            for (int i = 0; i < Tuning.TeamSize; i++) AddBot(TealNames[i % TealNames.Length], Team.Teal, world);

            // Stand everyone at their spawns while you pick a hero.
            Attackers = Tuning.YouStartOnDefense ? Team.Teal : Team.Orange;
            RolesDecided = !FlagRush;
            PlaceEveryone(false);
            Phase = Phase.HeroSelect;
        }

        void AddBot(string name, Team team, Transform world)
        {
            var bot = Kid.Create(name, team, false, world);
            bot.gameObject.AddComponent<BotBrain>();
            Kids.Add(bot);
        }

        /// ONLINE, on a computer that joined a game: make the ten kids as empty puppets.
        /// The host says what they are called and what they do.
        public void SetupClient(MapData map, Transform world, string[] names, Team[] teams)
        {
            Map = map;
            Big = BigOne.Create(world);
            for (int i = 0; i < names.Length; i++)
            {
                var k = Kid.Create(names[i], teams[i], false, world);
                k.Controller.enabled = false;
                Kids.Add(k);
            }
            if (map.DyeRaid) Dye = new DyeRaidRules(this, world);   // after the kids: it needs the spawns only
            RolesDecided = !FlagRush;
            if (FlagRush) Big.PlaceOnStand(Map.FlagSpot);
            Phase = Phase.HeroSelect;
        }

        /// Make this kid the one played at THIS computer (camera, keyboard and mouse).
        public void SetLocalPlayer(Kid k)
        {
            if (Player == k) return;
            if (Player != null)
            {
                var old = Player.GetComponent<PlayerController>();
                if (old != null) Destroy(old);
                Player.SetLocalView(false);
            }
            Player = k;
            k.SetLocalView(true);
            k.gameObject.AddComponent<PlayerController>();
            Big.RefreshLook();
        }

        /// HOST: put the right "driver" on a kid: the bot brain, or a friend's keys from the network.
        public void RefreshController(Kid k)
        {
            bool bot = !k.IsHuman;
            var brain = k.GetComponent<BotBrain>();
            if (bot && brain == null) brain = k.gameObject.AddComponent<BotBrain>();
            if (brain != null)
            {
                bool was = brain.enabled;
                brain.enabled = bot;
                if (bot && !was && Phase != Phase.HeroSelect)
                {
                    // A bot taking over in the middle of a match needs its orders.
                    brain.OnRoundStart();
                    if (FlagRush && RolesDecided) brain.OnRolesDecided();
                }
            }
            var driver = k.GetComponent<NetPlayerDriver>();
            if (k.NetOwner >= 0 && driver == null) k.gameObject.AddComponent<NetPlayerDriver>();
            if (k.NetOwner < 0 && driver != null) Destroy(driver);
            if (!k.Alive) return;
            k.WantsInteract = false;
        }

        /// The hero screen: this kid wants this hero. No two people can pick the same one.
        /// Playing alone, your pick starts the match. Online, the host presses Start.
        public bool PickHero(Kid kid, HeroDef hero)
        {
            if (Net.IsClient) { Net.Game.SendCommand(NetCommand.PickHero, NetIds.HeroId(hero)); return true; }
            if (Phase != Phase.HeroSelect || kid == null || hero == null) return false;
            foreach (var k in Kids) if (k != kid && k.PickedHero == hero) return false;
            kid.PickedHero = hero;
            if (!Net.Online) StartMatch();
            return true;
        }

        /// Who has picked this hero on the hero screen (null = still free).
        public Kid PickedBy(HeroDef hero)
        {
            foreach (var k in Kids) if (k.PickedHero == hero) return k;
            return null;
        }

        public void StartMatch(HeroDef playerHero)
        {
            Player.PickedHero = playerHero;
            StartMatch();
        }

        /// Start the match. Anyone who hasn't picked (every bot, and slow friends) is dealt a hero.
        public void StartMatch()
        {
            if (Net.IsClient || Phase != Phase.HeroSelect) return;
            // Everyone gets a different hero: shuffle the rest and deal them out.
            var pool = new List<HeroDef>(HeroDef.All);
            foreach (var k in Kids) if (k.PickedHero != null) pool.Remove(k.PickedHero);
            for (int i = pool.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var t = pool[i]; pool[i] = pool[j]; pool[j] = t; }
            int next = 0;
            foreach (var k in Kids)
            {
                k.SetHero(k.PickedHero ?? pool[next++ % pool.Count]);
                k.Money = Tuning.StartMoney;
                k.StripGear();
                survivedLastRound[k] = false;
            }
            Score[0] = Score[1] = 0;
            lossStreak[0] = lossStreak[1] = 0;
            LastRoundWinner = null;
            Round = 1;
            StartRound();
        }

        // =====================================================================
        // Rounds
        // =====================================================================
        void StartRound()
        {
            HeroWorld.Clear();   // throw away last round's fans, walls, traps and clouds
            if (Tuning.NewMapEachRound && Round > 1) { Map = GameBootstrap.RegenerateMap(); Net.MapChanged(); }
            if (FlagRush) { StartFlagRound(); return; }
            if (DyeRaid) { StartDyeRound(); return; }
            SuddenDeath = Round > Tuning.SwapSidesAfterRound * 2;
            // You are on Orange. FirstAttackers is whoever attacks in the first half.
            Team firstAttackers = Tuning.YouStartOnDefense ? Team.Teal : Team.Orange;
            Team firstDefenders = firstAttackers == Team.Orange ? Team.Teal : Team.Orange;
            Attackers = Round <= Tuning.SwapSidesAfterRound || SuddenDeath ? firstAttackers : firstDefenders;
            PlaceEveryone(true);

            if (SuddenDeath)
            {
                // Fixed loadout: everyone gets the same gear, money doesn't matter.
                foreach (var k in Kids)
                {
                    k.Primary = new ToyState(ToyDef.PumpSoaker);
                    k.UsingPrimary = true;
                    k.Towel = Tuning.HandTowelAbsorb;
                    if (k.Hero != null) k.AbilityCharges = k.Hero.AbilityMaxCharges;
                }
            }

            // Hand the Big One to an attacker. If a person is attacking, it's theirs.
            var options = Kids.FindAll(k => k.Team == Attackers && k.IsHuman);
            if (options.Count == 0) options = Kids.FindAll(k => k.Team == Attackers);
            Kid carrier = options[Random.Range(0, options.Count)];
            Big.GiveTo(carrier);

            PlantProgress = 0f;
            Planter = null;
            Disarmer = null;
            HotSite = null;
            AttackPlan = Map.Sites[Random.Range(0, Map.Sites.Length)];

            Phase = Phase.Buy;
            PhaseTimeLeft = SuddenDeath ? Tuning.SuddenDeathBuySeconds : Tuning.BuyPhaseSeconds;

            // Bots do their shopping and pick their jobs.
            foreach (var k in Kids)
            {
                var brain = k.GetComponent<BotBrain>();
                if (brain != null && brain.enabled) brain.OnRoundStart();
            }
            string title = (SuddenDeath ? "SUDDEN DEATH" : "Round " + Round) + "\n";
            ShowBanner(t => title + (t == Attackers ? "ATTACK: carry the Big One to site A or B" : "DEFEND: protect sites A and B"), 5f);
        }

        void StartFlagRound()
        {
            // Nobody attacks yet: both crews start on their own street, the flag sits in the middle.
            SuddenDeath = false;
            RolesDecided = false;
            Attackers = Team.Orange;   // a placeholder until someone grabs the flag (check RolesDecided first)
            PlaceEveryone(true);
            Big.PlaceOnStand(Map.FlagSpot);
            grabProgress.Clear();
            grabStartedAt.Clear();
            PlantProgress = 0f;
            Planter = null;
            Disarmer = null;
            HotSite = null;
            AttackPlan = null;

            Phase = Phase.Buy;
            PhaseTimeLeft = Tuning.BuyPhaseSeconds;
            foreach (var k in Kids)
            {
                var brain = k.GetComponent<BotBrain>();
                if (brain != null && brain.enabled) brain.OnRoundStart();
            }
            ShowBanner("Round " + Round + "\nRUSH: grab the flag in the middle (hold E)", 5f);
        }

        void StartDyeRound()
        {
            SuddenDeath = false;
            RolesDecided = true;
            Attackers = Team.Orange;   // both crews attack in Dye Raid; this is only a placeholder
            PlaceEveryone(true);
            Big.MarkBurst();           // no Big One in this mode: hide it
            Planter = null;
            Disarmer = null;
            HotSite = null;
            AttackPlan = null;
            Dye.StartRound();

            Phase = Phase.Buy;
            PhaseTimeLeft = Tuning.BuyPhaseSeconds;
            foreach (var k in Kids)
            {
                var brain = k.GetComponent<BotBrain>();
                if (brain != null && brain.enabled) brain.OnRoundStart();
            }
            ShowBanner("Round " + Round + "\nDYE RAID: finish 2 of your 3 goals in their half\nPress Z to pick how much dye to carry", 6f);
        }

        /// Run the round clock (Dye Raid calls this itself, so it can stop the clock when a round is decided).
        public void TickClock(float dt) { PhaseTimeLeft -= dt; }

        void PlaceEveryone(bool newRound)
        {
            if (TwoEnded)
            {
                // Each crew on its own side of the map, facing the flag.
                int o = 0, t = 0;
                foreach (var k in Kids)
                {
                    var spots = Map.SpawnsOf(k.Team);
                    Vector3 spawn = spots[(k.Team == Team.Orange ? o++ : t++) % spots.Count];
                    bool kept = newRound && survivedLastRound.ContainsKey(k) && survivedLastRound[k];
                    k.ResetForRound(spawn, Map.FacingOf(k.Team), kept);
                }
                return;
            }
            int a = 0, d = 0;
            foreach (var k in Kids)
            {
                bool attacking = k.Team == Attackers;
                Vector3 spawn = attacking ? Map.AttackerSpawns[a++ % Map.AttackerSpawns.Count] : Map.DefenderSpawns[d++ % Map.DefenderSpawns.Count];
                float yaw = attacking ? Map.AttackerFacing : Map.DefenderFacing; // face the other crew
                bool survived = newRound && survivedLastRound.ContainsKey(k) && survivedLastRound[k];
                k.ResetForRound(spawn, yaw, survived);
            }
        }

        public void SkipBuyPhase()
        {
            if (Net.IsClient) return;   // online, only the host can skip ahead
            if (Phase == Phase.Buy) PhaseTimeLeft = Mathf.Min(PhaseTimeLeft, 0.01f);
        }

        void Update()
        {
            if (Net.IsClient) return;   // joined a friend's game: their computer is the referee
            float dt = Time.deltaTime;
            switch (Phase)
            {
                case Phase.Buy:
                    PhaseTimeLeft -= dt;
                    if (PhaseTimeLeft <= 0f)
                    {
                        Phase = Phase.Play;
                        PhaseTimeLeft = FlagRush ? Tuning.FlagRoundSeconds : DyeRaid ? Tuning.DyeRoundSeconds : Tuning.RoundSeconds;
                        if (DyeRaid) Dye.FillTanks();
                        ShowBanner(FlagRush ? "GO! Get the flag!" : "GO!", 1.5f);
                    }
                    break;

                case Phase.Play:
                    UpdatePlay(dt);
                    break;

                case Phase.RoundOver:
                    PhaseTimeLeft -= dt;
                    if (PhaseTimeLeft <= 0f) NextRound();
                    break;
            }
        }

        void UpdatePlay(float dt)
        {
            if (FlagRush) { UpdateFlagPlay(dt); return; }
            if (DyeRaid) { Dye.UpdatePlay(dt); return; }
            HandleBigOnePickup();
            HandlePlanting(dt);
            if (Phase != Phase.Play) return;
            HandleDisarming(dt);
            if (Phase != Phase.Play) return;

            if (Big.State == BigOneState.Planted)
            {
                if (Big.TickFuse(dt))
                {
                    Vector3 at = Big.Position + Vector3.up;
                    Big.MarkBurst();
                    EndRound(Attackers, "The Big One BURST!");
                    WaterShots.Splash(at, WaterShots.WaterColor, 60, 9f);
                    WaterShots.AreaSoak(null, at, 8f, 100f, 60f); // anyone too close gets drenched
                    return;
                }
            }
            else
            {
                PhaseTimeLeft -= dt;
                if (PhaseTimeLeft <= 0f)
                {
                    EndRound(Defenders, "The streetlights came on. Everybody home!");
                    return;
                }
            }

            int attackersUp = 0, defendersUp = 0;
            foreach (var k in Kids)
            {
                if (!k.Alive) continue;
                if (k.Team == Attackers) attackersUp++; else defendersUp++;
            }
            if (defendersUp == 0) EndRound(Attackers, "Every defender got soaked!");
            else if (attackersUp == 0 && Big.State != BigOneState.Planted) EndRound(Defenders, "Every attacker got soaked!");
        }

        // =====================================================================
        // Flag Rush
        // =====================================================================
        void UpdateFlagPlay(float dt)
        {
            if (!RolesDecided) HandleGrab(dt);
            else
            {
                HandleBigOnePickup();
                HandleFlagPlant(dt);
            }
            if (Phase != Phase.Play) return;

            PhaseTimeLeft -= dt;
            if (PhaseTimeLeft <= 0f)
            {
                if (RolesDecided) EndRound(Defenders, "The streetlights came on. Everybody home! The defenders held.");
                else EndRoundDraw("The streetlights came on and nobody grabbed the flag. No points.");
                return;
            }

            // A crew with nobody left loses, whether or not anyone has grabbed the flag yet.
            int orangeUp = AliveCount(Team.Orange), tealUp = AliveCount(Team.Teal);
            if (orangeUp == 0 || tealUp == 0)
            {
                Team winner = orangeUp == 0 ? Team.Teal : Team.Orange;
                EndRound(winner, "Every kid on the " + TeamInfo.Name(TeamInfo.Other(winner)) + " got soaked!");
            }
        }

        /// True if an enemy splashed this kid after `since` (even if a towel soaked it up).
        static bool HitByEnemySince(Kid k, float since)
        {
            return k.LastHitTime > since && (k.LastAttacker == null || k.LastAttacker.Team != k.Team);
        }

        void HandleGrab(float dt)
        {
            if (Big.State != BigOneState.OnStand) return;
            Kid winner = null;
            foreach (var k in Kids)
            {
                Vector3 d = k.transform.position - Big.Position;
                bool trying = k.Alive && k.WantsInteract && Mathf.Abs(d.y) < 2.5f && new Vector2(d.x, d.z).magnitude <= Tuning.FlagReach;
                if (!trying) { grabProgress.Remove(k); grabStartedAt.Remove(k); continue; }
                if (!grabProgress.ContainsKey(k)) { grabProgress[k] = 0f; grabStartedAt[k] = Time.time; }
                if (HitByEnemySince(k, grabStartedAt[k]))
                {
                    // Splashed: start over.
                    grabProgress[k] = 0f;
                    grabStartedAt[k] = Time.time;
                    continue;
                }
                grabProgress[k] += dt;
                if (grabProgress[k] >= Tuning.FlagGrabSeconds && winner == null) winner = k;
            }
            if (winner != null) ClaimFlag(winner);
        }

        void ClaimFlag(Kid k)
        {
            grabProgress.Clear();
            grabStartedAt.Clear();
            RolesDecided = true;
            Attackers = k.Team;
            Score[(int)k.Team]++;                       // +1 point for grabbing the flag
            Big.GiveTo(k);
            k.AddUltPoints(1);
            PlantProgress = 0f;
            Planter = null;
            AddFeed(k.DisplayName + " grabbed the flag! +1 " + TeamInfo.Name(k.Team));
            string zoneName = Map.ZoneOf(Defenders).Name;
            string title = TeamInfo.Name(k.Team) + " has the flag!\n";
            ShowBanner(t => title + (t == Attackers
                ? "You ATTACK: carry the flag to " + zoneName + " and hold E"
                : "You DEFEND: keep them out of " + zoneName + ". You can't pick the flag up."), 4f);
            foreach (var kid in Kids)
            {
                var brain = kid.GetComponent<BotBrain>();
                if (brain != null && brain.enabled) brain.OnRolesDecided();
            }
        }

        void HandleFlagPlant(float dt)
        {
            var carrier = Big.State == BigOneState.Carried ? Big.Carrier : null;
            Site zone = Map.ZoneOf(Defenders);   // you plant in the other crew's zone, never your own
            bool planting = carrier != null && carrier.WantsInteract && carrier.Alive && carrier.Grounded && zone.Contains(carrier.transform.position);
            if (!planting)
            {
                PlantProgress = 0f;
                Planter = null;
                return;
            }
            if (Planter != carrier) { Planter = carrier; PlantProgress = 0f; plantStartedAt = Time.time; }
            if (HitByEnemySince(carrier, plantStartedAt))
            {
                PlantProgress = 0f;                 // splashed: start over
                plantStartedAt = Time.time;
                return;
            }
            PlantProgress += dt;
            if (PlantProgress < Tuning.FlagPlantSeconds) return;

            // Planted: the flag stays standing in their yard and the attackers win right away.
            Vector3 at = carrier.transform.position + carrier.transform.forward * 0.8f;
            Big.Plant(zone, at);
            Planter = null;
            PlantProgress = 0f;
            carrier.AddUltPoints(1);
            foreach (var k in Kids) if (k.Team == Attackers) k.Money = Mathf.Min(Tuning.MaxMoney, k.Money + Tuning.PlantReward);
            AddFeed(carrier.DisplayName + " planted the flag in " + zone.Name + "!");
            EndRound(Attackers, carrier.DisplayName + " planted the flag in " + zone.Name + "!");
            WaterShots.Splash(at + Vector3.up, WaterShots.WaterColor, 60, 9f);
        }

        void HandleBigOnePickup()
        {
            if (Big.State != BigOneState.Dropped) return;
            foreach (var k in Kids)
            {
                if (!k.Alive || k.Team != Attackers) continue;
                if (Vector3.Distance(k.transform.position, Big.Position) <= Tuning.PickupReach)
                {
                    Big.GiveTo(k);
                    AddFeed(k.DisplayName + (FlagRush ? " picked up the flag" : " picked up the Big One"));
                    return;
                }
            }
        }

        void HandlePlanting(float dt)
        {
            var carrier = Big.State == BigOneState.Carried ? Big.Carrier : null;
            Site site = null;
            if (carrier != null && carrier.WantsInteract && carrier.Alive && carrier.Grounded)
                foreach (var s in Map.Sites) if (s.Contains(carrier.transform.position)) site = s;

            if (site == null)
            {
                PlantProgress = 0f;
                Planter = null;
                return;
            }
            Planter = carrier;
            PlantProgress += dt;
            if (PlantProgress >= Tuning.PlantSeconds)
            {
                Big.Plant(site, carrier.transform.position + carrier.transform.forward * 0.8f);
                Planter = null;
                PlantProgress = 0f;
                foreach (var k in Kids) if (k.Team == Attackers) k.Money = Mathf.Min(Tuning.MaxMoney, k.Money + Tuning.PlantReward);
                carrier.AddUltPoints(1);
                AddFeed(carrier.DisplayName + " planted the Big One at " + site.Name + "!");
                ShowBanner("The Big One is planted at " + site.Name + "!", 3f);
            }
        }

        void HandleDisarming(float dt)
        {
            if (Big.State != BigOneState.Planted) { Disarmer = null; return; }
            Kid who = null;
            foreach (var k in Kids)
            {
                if (!k.Alive || k.Team != Defenders || !k.WantsInteract) continue;
                Vector3 d = k.transform.position - Big.Position;
                if (Mathf.Abs(d.y) < 2.5f && new Vector2(d.x, d.z).magnitude <= Tuning.DisarmReach) { who = k; break; }
            }
            Disarmer = who;
            if (who == null)
            {
                // Let go: keep progress only if past the halfway checkpoint.
                Big.DisarmProgress = Big.DisarmProgress >= Tuning.DisarmCheckpoint ? Tuning.DisarmCheckpoint : 0f;
                return;
            }
            Big.DisarmProgress += dt;
            if (Big.DisarmProgress >= Tuning.DisarmSeconds)
            {
                Big.MarkDisarmed();
                Disarmer = null;
                who.AddUltPoints(1);
                AddFeed(who.DisplayName + " disarmed the Big One");
                EndRound(Defenders, who.DisplayName + " disarmed the Big One!");
            }
        }

        /// Called by Kid.TakeSoak when someone's meter hits 100.
        public void OnKidSoaked(Kid victim, Kid attacker)
        {
            if (victim.IsOut) return;
            if (Big.Carrier == victim)
            {
                Big.Drop(victim.transform.position);
                AddFeed(victim.DisplayName + (FlagRush ? " dropped the flag" : " dropped the Big One"));
            }
            grabProgress.Remove(victim);
            grabStartedAt.Remove(victim);

            // Send them to their crew's curb.
            bool attacking = RolesDecided && victim.Team == Attackers;
            var curb = TwoEnded ? Map.CurbOf(victim.Team) : attacking ? Map.AttackerCurb : Map.DefenderCurb;
            int seat = 0;
            foreach (var k in Kids) if (k.IsOut && k.Team == victim.Team) seat++;
            Vector3 where = victim.transform.position;
            victim.SendToCurb(curb[seat % curb.Count]);

            if (attacker != null && attacker.Team != victim.Team)
            {
                attacker.AddUltPoints(1);
                attacker.Money = Mathf.Min(Tuning.MaxMoney, attacker.Money + Tuning.SoakReward);
                AddFeed(attacker.DisplayName + " soaked " + victim.DisplayName);
            }
            else AddFeed(victim.DisplayName + " got drenched");
            if (DyeRaid) { Dye.OnKidSoaked(victim, attacker); return; }

            // Defenders being soaked near a site makes the other defenders rotate there.
            if (!attacking && !FlagRush)
                foreach (var s in Map.Sites)
                    if (Vector3.Distance(s.Center, where) < 25f) HotSite = s;
        }

        /// Flag Rush: nobody grabbed the flag before time ran out. No points, both crews get loss money.
        public void EndRoundDraw(string reason)
        {
            if (Phase != Phase.Play) return;
            Phase = Phase.RoundOver;
            PhaseTimeLeft = Tuning.RoundOverSeconds;
            Planter = null;
            Disarmer = null;
            LastRoundWinner = null;
            foreach (var k in Kids)
            {
                k.Money = Mathf.Min(Tuning.MaxMoney, k.Money + Tuning.LossMoney);
                k.AddUltPoints(1);
                survivedLastRound[k] = k.Alive;
            }
            ShowBanner("NO WINNER\n" + reason, Tuning.RoundOverSeconds);
        }

        public void EndRound(Team winner, string reason)
        {
            if (Phase != Phase.Play) return;
            LastRoundWinner = winner;
            Phase = Phase.RoundOver;
            PhaseTimeLeft = Tuning.RoundOverSeconds;
            Planter = null;
            Disarmer = null;
            Team loser = TeamInfo.Other(winner);
            Score[(int)winner]++;
            lossStreak[(int)winner] = 0;
            lossStreak[(int)loser]++;

            int lossPay = Mathf.Min(Tuning.LossMoneyCap, Tuning.LossMoney + Tuning.LossStreakBonus * (lossStreak[(int)loser] - 1));
            foreach (var k in Kids)
            {
                int pay = k.Team == winner ? Tuning.WinMoney : lossPay;
                k.Money = Mathf.Min(Tuning.MaxMoney, k.Money + pay);
                k.AddUltPoints(1);
                survivedLastRound[k] = k.Alive;
            }

            string rest = (FlagRush ? " (+1 " + TeamInfo.Name(winner) + ")" : "") + "\n" + reason;
            ShowBanner(t => (t == winner ? "ROUND WON" : "ROUND LOST") + rest, Tuning.RoundOverSeconds);
        }

        void NextRound()
        {
            if (DyeRaid)
            {
                if (Score[0] >= Tuning.DyeRoundsToWin || Score[1] >= Tuning.DyeRoundsToWin)
                {
                    Phase = Phase.MatchOver;
                    Team champ = Score[0] >= Tuning.DyeRoundsToWin ? Team.Orange : Team.Teal;
                    ShowBanner(t => (t == champ ? "YOU WIN THE MATCH!" : TeamInfo.Name(champ) + " wins the match") + "\n" + Score[0] + " - " + Score[1], 9999f);
                    return;
                }
                Round++;
                StartRound();   // no half time: both crews attack and the map is the same both ways
                return;
            }
            if (FlagRush)
            {
                // First to 11 points. Both there at once (one grabbed, the other won the round): the round's winner.
                if (Score[0] >= Tuning.PointsToWin || Score[1] >= Tuning.PointsToWin)
                {
                    Phase = Phase.MatchOver;
                    Team champ = Score[0] > Score[1] ? Team.Orange : Score[1] > Score[0] ? Team.Teal : LastRoundWinner ?? Team.Orange;
                    ShowBanner(t => (t == champ ? "YOU WIN THE MATCH!" : TeamInfo.Name(champ) + " wins the match") + "\n" + Score[0] + " - " + Score[1], 9999f);
                    return;
                }
                Round++;
                StartRound();   // no half time: the map is the same from both sides
                return;
            }
            if (Score[0] >= Tuning.RoundsToWin || Score[1] >= Tuning.RoundsToWin)
            {
                Phase = Phase.MatchOver;
                Team champ = Score[0] >= Tuning.RoundsToWin ? Team.Orange : Team.Teal;
                ShowBanner(t => t == champ ? "YOU WIN THE MATCH!" : TeamInfo.Name(champ) + " wins the match", 9999f);
                return;
            }
            Round++;
            if (Round == Tuning.SwapSidesAfterRound + 1)
            {
                // Half time: switch sides and start fresh, like the genre.
                foreach (var k in Kids)
                {
                    k.StripGear();
                    k.Money = Tuning.StartMoney;
                    survivedLastRound[k] = false;
                }
                lossStreak[0] = lossStreak[1] = 0;
                AddFeed("Switching sides!");
            }
            StartRound();
        }

        // =====================================================================
        // The Lemonade Stand (buy menu)
        // =====================================================================
        public static string ItemName(ShopItem item, Kid kid)
        {
            switch (item)
            {
                case ShopItem.HandTowel: return "Hand Towel (absorbs " + Tuning.HandTowelAbsorb + ")";
                case ShopItem.BeachTowel: return "Beach Towel (absorbs " + Tuning.BeachTowelAbsorb + ")";
                case ShopItem.Balloon: return "Water Balloon [F]" + (kid.Kit != null && kid.Kit.HotSauce ? " (hot sauce)" : "");
                default: return kid.Hero != null ? kid.Hero.AbilityName + " charge" : "Ability charge";
            }
        }

        public static int Cost(ShopItem item, Kid kid)
        {
            switch (item)
            {
                case ShopItem.HandTowel: return Tuning.HandTowelCost;
                case ShopItem.BeachTowel: return Tuning.BeachTowelCost;
                case ShopItem.Balloon: return Tuning.BalloonCost;
                default: return kid.Hero != null ? kid.Hero.AbilityCost : 999;
            }
        }

        /// Can this kid buy this item right now? `why` explains if not.
        public bool CanBuy(Kid kid, ShopItem item, out string why)
        {
            why = null;
            if (Phase != Phase.Buy) { why = "Only during the allowance phase"; return false; }
            if (kid.Money < Cost(item, kid)) { why = "Not enough allowance"; return false; }
            switch (item)
            {
                case ShopItem.HandTowel:
                    if (kid.Towel >= Tuning.HandTowelAbsorb) { why = "Towel already on"; return false; }
                    break;
                case ShopItem.BeachTowel:
                    if (kid.Towel >= Tuning.BeachTowelAbsorb) { why = "Towel already on"; return false; }
                    break;
                case ShopItem.Balloon:
                    if (kid.Balloons >= (kid.Kit != null ? kid.Kit.MaxBalloons : 1)) { why = "Can't carry more"; return false; }
                    break;
                case ShopItem.Ability:
                    if (kid.Hero == null || kid.AbilityCharges >= kid.Hero.AbilityMaxCharges) { why = "Charges full"; return false; }
                    break;
            }
            return true;
        }

        public bool Buy(Kid kid, ShopItem item)
        {
            string why;
            if (!CanBuy(kid, item, out why)) return false;
            if (Net.IsClient) { Net.Game.SendCommand(NetCommand.BuyItem, (int)item); return true; }   // ask the host
            kid.Money -= Cost(item, kid);
            switch (item)
            {
                case ShopItem.HandTowel: kid.Towel = Tuning.HandTowelAbsorb; break;
                case ShopItem.BeachTowel: kid.Towel = Tuning.BeachTowelAbsorb; break;
                case ShopItem.Balloon: kid.Balloons++; break;
                case ShopItem.Ability: kid.AbilityCharges++; break;
            }
            return true;
        }

        /// Toys: buying one replaces whatever is in that slot (sidearm or primary).
        public bool CanBuyToy(Kid kid, ToyDef toy, out string why)
        {
            why = null;
            if (Phase != Phase.Buy) { why = "Only during the allowance phase"; return false; }
            var owned = toy.Slot == ToySlot.Primary ? kid.Primary : kid.Sidearm;
            if (owned != null && owned.Def == toy) { why = "Owned"; return false; }
            if (kid.Money < toy.Cost) { why = "Need $" + toy.Cost; return false; }
            return true;
        }

        public bool BuyToy(Kid kid, ToyDef toy)
        {
            string why;
            if (!CanBuyToy(kid, toy, out why)) return false;
            if (Net.IsClient) { Net.Game.SendCommand(NetCommand.BuyToy, NetIds.ToyId(toy)); return true; }   // ask the host
            kid.Money -= toy.Cost;
            if (toy.Slot == ToySlot.Primary)
            {
                kid.Primary = new ToyState(toy);
                kid.UsingPrimary = false;
                kid.SwitchTo(true);
            }
            else
            {
                kid.Sidearm = new ToyState(toy);
                if (kid.Primary == null) kid.SwitchTo(false);
            }
            return true;
        }

        // =====================================================================
        // Messages
        // =====================================================================
        public void ShowBanner(string text, float seconds) { ShowBanner(text, text, seconds); }

        /// A banner that reads differently for each crew: `textFor` is asked once per crew.
        public void ShowBanner(System.Func<Team, string> textFor, float seconds)
        {
            ShowBanner(textFor(Team.Orange), textFor(Team.Teal), seconds);
        }

        public void ShowBanner(string orangeText, string tealText, float seconds)
        {
            banners[0] = orangeText;
            banners[1] = tealText;
            BannerUntil = Time.time + seconds;
            Net.Banner(orangeText, tealText, seconds);   // online: show it on your friends' screens too
        }

        public void AddFeed(string line)
        {
            Net.Feed(line);   // online: show it on your friends' screens too
            Feed.Add(line);
            FeedTimes.Add(Time.time);
            if (Feed.Count > 6) { Feed.RemoveAt(0); FeedTimes.RemoveAt(0); }
        }

        public int AliveCount(Team t)
        {
            int n = 0;
            foreach (var k in Kids) if (k.Team == t && k.Alive) n++;
            return n;
        }

        // =====================================================================
        // Online play: the host packs the referee's state, joiners unpack it
        // =====================================================================
        public void NetWrite(NetWriter w)
        {
            w.Byte((int)Phase);
            w.Float(PhaseTimeLeft);
            w.Byte(Round);
            w.Byte((SuddenDeath ? 1 : 0) | (RolesDecided ? 2 : 0));
            w.Byte(Score[0]);
            w.Byte(Score[1]);
            w.Byte((int)Attackers);
            w.Float(PlantProgress);
            w.SByte(Kids.IndexOf(Planter));
            w.SByte(Kids.IndexOf(Disarmer));
            // Flag Rush: how far along each kid's grab is (255 = not grabbing).
            foreach (var k in Kids)
            {
                float g = GrabProgress(k);
                w.Byte(g < 0f ? 255 : Mathf.Min(254, Mathf.RoundToInt(g / Tuning.FlagGrabSeconds * 254f)));
            }
            // The flag / Big One.
            w.Byte((int)Big.State);
            w.SByte(Kids.IndexOf(Big.Carrier));
            w.Vec(Big.transform.position);
            w.SByte(Map.Sites != null && Big.PlantedAt != null ? System.Array.IndexOf(Map.Sites, Big.PlantedAt) : -1);
            w.Float(Big.FuseLeft);
            w.Float(Big.DisarmProgress);
            if (Dye != null) Dye.NetWrite(w);
        }

        public void NetRead(NetReader r)
        {
            int phase = r.Byte();
            float timeLeft = r.Float();
            int round = r.Byte(), flags = r.Byte(), s0 = r.Byte(), s1 = r.Byte(), attackers = r.Byte();
            float plant = r.Float();
            int planter = r.SByte(), disarmer = r.SByte();
            var grabs = new int[Kids.Count];
            for (int i = 0; i < grabs.Length; i++) grabs[i] = r.Byte();
            int bigState = r.Byte(), carrier = r.SByte();
            Vector3 bigAt = r.Vec();
            int site = r.SByte();
            float fuse = r.Float(), disarm = r.Float();
            if (r.Bad) return;

            Phase = (Phase)phase;
            PhaseTimeLeft = timeLeft;
            Round = round;
            SuddenDeath = (flags & 1) != 0;
            RolesDecided = (flags & 2) != 0;
            Score[0] = s0;
            Score[1] = s1;
            Attackers = (Team)attackers;
            PlantProgress = plant;
            Planter = KidAt(planter);
            Disarmer = KidAt(disarmer);
            grabProgress.Clear();
            for (int i = 0; i < grabs.Length; i++)
                if (grabs[i] != 255) grabProgress[Kids[i]] = grabs[i] / 254f * Tuning.FlagGrabSeconds;
            Site plantedAt = Map.Sites != null && site >= 0 && site < Map.Sites.Length ? Map.Sites[site] : null;
            Big.NetApply((BigOneState)bigState, KidAt(carrier), bigAt, plantedAt, fuse, disarm);
            if (Dye != null) Dye.NetRead(r);
        }

        Kid KidAt(int index) { return index >= 0 && index < Kids.Count ? Kids[index] : null; }

        /// JOINER: the host sent a banner (one text per crew).
        public void NetBanner(string orangeText, string tealText, float seconds)
        {
            banners[0] = orangeText;
            banners[1] = tealText;
            BannerUntil = Time.time + seconds;
        }
    }
}
