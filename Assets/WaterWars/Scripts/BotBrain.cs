// BotBrain.cs
// ---------------------------------------------------------------------------
// Simple computer players so you can play a full 5v5 round alone. They are
// not smart, just good enough to test the game:
//
//   Attackers: all head for one site together (picked at random each round).
//     The carrier plants the Big One when they get there. If the Big One is
//     dropped, the closest attacker goes and grabs it. After the plant they
//     hang around it to protect it.
//   Defenders: split up between sites A and B and wait there. If a defender
//     gets soaked near a site, the others rotate to help. When the Big One is
//     planted, they all go to it and try to disarm it.
//   Flag Rush: everyone runs for the flag in the middle. The bot nearest it on
//     each crew holds E to grab it (and keeps at it while nobody is splashing
//     it). Once a crew has it, the carrier heads for the other crew's zone and
//     plants; the rest of the attackers push that zone; two defenders chase the
//     flag and the other three hold their own zone.
//   Everyone: when they see an enemy, they stop, turn, wait a moment
//     (reaction time) and squirt, with a bit of wobble in their aim.
//   Heroes: each hero kit decides when its bot uses the ability, ultimate
//     and balloons (BotFight / BotIdle in HeroKits.cs). Hero effects work on
//     bots too: blinded bots lose you, rattled or dizzy bots aim worse, stink
//     clouds block their view, and revealed enemies get noticed even behind them.
//
// Bot difficulty lives in Tuning.cs (reaction time, aim error, sight range).
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using UnityEngine;

namespace WaterWars
{
    public class BotBrain : MonoBehaviour
    {
        Kid kid;
        Kid target;
        float targetSeenAt;
        float reaction;
        float nextLookAround;
        float nextThink;
        float yaw, pitch;

        List<Vector3> path = new List<Vector3>();
        int pathIndex;
        Vector3 goal;
        bool hasGoal;
        float repathAt;

        Vector3 lastPos;
        float stuckTimer;
        float jumpAt;

        Site mySite;          // defenders: which site I guard
        Vector3 holdSpot;     // where I like to stand
        Vector3 aimNoise;
        float crouchUntil;

        void Awake() { kid = GetComponent<Kid>(); }

        // ---- Start of each round: shopping and picking a job -------------------
        public void OnRoundStart()
        {
            var rm = RoundManager.Instance;
            target = null;
            path.Clear();
            hasGoal = false;
            yaw = transform.eulerAngles.y;
            pitch = 0f;
            nextThink = Time.time + Random.Range(0f, 0.4f);

            // Shopping: a main toy first, then a towel, then ability charges.
            ShopForToys(rm);
            if (!rm.Buy(kid, ShopItem.BeachTowel)) rm.Buy(kid, ShopItem.HandTowel);
            while (rm.Buy(kid, ShopItem.Ability)) { }
            while (kid.Money >= 6 && rm.Buy(kid, ShopItem.Balloon)) { }

            if (rm.FlagRush) { mySite = null; return; }   // jobs are handed out when someone grabs the flag
            if (rm.DyeRaid)
            {
                // Dye Raid: two kids guard home (clear water only), three go after goals with dye.
                crewIndex = rm.Kids.FindAll(k => k.Team == kid.Team).IndexOf(kid);
                guard = crewIndex < 2;
                pushing = false;
                meetSince = -1f;
                kid.DyeSplit = guard ? 0 : 50;
                mySite = null;
                return;
            }
            if (kid.Team == rm.Defenders)
            {
                // Split up: the first few go to A, the rest to B.
                int myIndex = rm.Kids.FindAll(k => k.Team == kid.Team).IndexOf(kid);
                mySite = myIndex % 5 < 3 ? rm.Map.SiteA : rm.Map.SiteB;
                holdSpot = mySite.HoldSpots[Random.Range(0, mySite.HoldSpots.Count)];
            }
            else
            {
                mySite = rm.AttackPlan;
                holdSpot = mySite.AttackSpots[Random.Range(0, mySite.AttackSpots.Count)];
            }
        }

        /// Flag Rush: somebody grabbed the flag. Attackers push the other crew's zone,
        /// defenders go home to their own.
        public void OnRolesDecided()
        {
            var rm = RoundManager.Instance;
            path.Clear();
            hasGoal = false;
            if (kid.Team == rm.Defenders)
            {
                mySite = rm.Map.ZoneOf(kid.Team);
                holdSpot = mySite.HoldSpots[Random.Range(0, mySite.HoldSpots.Count)];
            }
            else
            {
                mySite = rm.Map.ZoneOf(rm.Defenders);
                holdSpot = mySite.AttackSpots[Random.Range(0, mySite.AttackSpots.Count)];
            }
        }

        /// Bots buy like a simple player: a rifle when rich, something cheaper when not,
        /// and once in a while a sniper or a fun pick so you see every toy.
        void ShopForToys(RoundManager rm)
        {
            if (kid.Primary != null) return;
            int m = kid.Money;
            ToyDef pick = null;
            float roll = Random.value;
            if (m >= 44 && roll < 0.2f) pick = ToyDef.PressureCannon;
            else if (m >= 34 && roll < 0.3f) pick = ToyDef.GardenHose;
            else if (m >= 30) pick = Random.value < 0.5f ? ToyDef.PumpSoaker : ToyDef.PressureRifle;
            else if (m >= 16)
            {
                ToyDef[] mid = { ToyDef.BottleRocketBlaster, ToyDef.MotorSquirter, ToyDef.BucketToss, ToyDef.PoolTube };
                pick = mid[Random.Range(0, mid.Length)];
            }
            else if (m >= 9)
            {
                ToyDef[] cheap = { ToyDef.WateringCan, ToyDef.BulbBlaster, ToyDef.TwinSquirters };
                pick = cheap[Random.Range(0, cheap.Length)];
            }
            if (pick != null) rm.BuyToy(kid, pick);
        }

        void Update()
        {
            var rm = RoundManager.Instance;
            if (rm == null) return;
            if (!kid.Alive) { wasOut = true; return; }
            if (wasOut)
            {
                // Just came back in (Dye Raid): regroup before pushing again.
                wasOut = false; pushing = false; meetSince = -1f; target = null; path.Clear(); hasGoal = false;
            }
            kid.WantsInteract = false;
            if (rm.Phase != Phase.Play)
            {
                kid.Move(Vector3.zero, 0f, false);
                kid.SetLook(yaw, pitch);
                return;
            }

            // Flag Rush: the bot holding E on the flag (or planting it) keeps at it until someone splashes it.
            if (rm.FlagRush && KeepChanneling(rm))
            {
                kid.WantsInteract = true;
                target = null;
                StandAndLookAround();
                kid.SetLook(yaw, pitch);
                return;
            }

            bool think = Time.time >= nextThink;
            if (think)
            {
                nextThink = Time.time + 0.15f;
                LookForEnemies();
            }

            bool fighting = target != null && target.Alive;
            if (think && kid.Kit != null)
            {
                if (fighting) kid.Kit.BotFight(target, Vector3.Distance(transform.position, target.transform.position));
                else kid.Kit.BotIdle();
            }
            if (fighting) Fight();
            else
            {
                target = null;
                kid.Zoomed = false;
                kid.SetCrouch(false);
                DoJob(rm);
            }

            if (kid.Current.Ammo == 0 || (!fighting && kid.Current.Ammo < kid.Current.Def.TankShots / 3)) kid.StartReload();
            kid.SetLook(yaw, pitch);
        }

        // ---- Seeing ------------------------------------------------------------
        void LookForEnemies()
        {
            if (kid.Blinded) { target = null; return; }   // hot sauce in the eyes
            Kid best = null;
            float bestDist = Tuning.BotSightRange;
            bool justHit = Time.time - kid.LastHitTime < 1.5f;
            foreach (var other in Kid.All)
            {
                if (!other.Alive || other.Team == kid.Team) continue;
                Vector3 to = other.transform.position - transform.position;
                float dist = to.magnitude;
                if (dist > bestDist) continue;
                // Bots see in front of them, unless something just hit them.
                // A revealed enemy gets noticed wherever they are (the bot still needs a clear view).
                // Bots also hear: a running kid, a toy firing or a reload nearby makes them look.
                bool heard = GameAudio.HeardBy(other, transform.position);
                if (!justHit && !heard && !other.Revealed && Vector3.Angle(transform.forward, to) > Tuning.BotSightAngle) continue;
                if (!CanSee(other)) continue;
                best = other;
                bestDist = dist;
            }
            if (best != null && best != target)
            {
                target = best;
                targetSeenAt = Time.time;
                reaction = Random.Range(Tuning.BotReactionMin, Tuning.BotReactionMax);
                aimNoise = Random.insideUnitSphere;
            }
            else if (best == null && target != null && !CanSee(target))
            {
                target = null;
            }
            // Heard someone we can't see: turn and watch that way for a moment.
            if (best == null)
                foreach (var other in Kid.All)
                {
                    if (!other.Alive || other.Team == kid.Team || !GameAudio.HeardBy(other, transform.position)) continue;
                    Vector3 at;
                    if (GameAudio.LastNoiseOf(other, out at, 0.5f))
                    {
                        Vector3 d = at - transform.position;
                        listenYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                        listenUntil = Time.time + 2.5f;
                    }
                    break;
                }
        }

        bool CanSee(Kid other)
        {
            Vector3 eye = kid.Eye.position;
            foreach (float h in new[] { 1.6f, 1.0f })
            {
                Vector3 point = other.transform.position + Vector3.up * (other.Crouching ? h * 0.65f : h);
                if (HeroWorld.CloudBlocks(eye, point)) continue;   // stink clouds work like smoke
                Vector3 dir = point - eye;
                var c = WaterShots.Trace(eye, dir.normalized, dir.magnitude + 0.5f, kid);
                if (c.Zone != null && c.Zone.Owner == other) return true;
            }
            return false;
        }

        // ---- Fighting ----------------------------------------------------------
        void Fight()
        {
            // Don't stand still in the open: strafe side to side at walking speed (walking
            // keeps aim steady), sometimes crouch, and back off toward cover when nearly Soaked.
            if (Time.time > crouchUntil && Random.value < 0.004f) crouchUntil = Time.time + 1.2f;
            kid.SetCrouch(Time.time < crouchUntil);
            FightMove();
            if (kid.Primary != null && !kid.UsingPrimary) kid.SwitchTo(true);
            kid.Zoomed = kid.Current.Def.ZoomFov > 0f;
            // Dye Raid: fight with clear water (dye only soaks half), if there's any left.
            if (RoundManager.Instance.DyeRaid && kid.DyeLoaded && !kid.Reloading && kid.ClearTank >= Kid.UnitsPerShot(kid.Current.Def))
                kid.SwapNozzle();

            Vector3 eye = kid.Eye.position;
            Vector3 aimPoint = target.transform.position + Vector3.up * (target.Crouching ? 0.8f : 1.15f);
            float dist = Vector3.Distance(eye, aimPoint);

            // Aim error: shrinks the longer the bot has been tracking you.
            float tracking = Mathf.Clamp01((Time.time - targetSeenAt) / 2f);
            float errDeg = Tuning.BotAimErrorDegrees * Mathf.Lerp(1.4f, 0.4f, tracking);
            if (kid.Rattled) errDeg *= 2.5f;
            if (kid.Disoriented) errDeg *= 3f;
            aimPoint += aimNoise * Mathf.Tan(errDeg * Mathf.Deg2Rad) * dist;
            if (Random.value < 0.05f) aimNoise = Random.insideUnitSphere;

            Vector3 dir = (aimPoint - eye).normalized;
            var toy = kid.Current.Def;
            if (toy.Flies) dir = LobAim(eye, aimPoint, toy.FlightSpeed, toy.FlightGravity);

            // Turn toward the aim direction smoothly.
            Quaternion want = Quaternion.LookRotation(dir);
            Vector3 e = want.eulerAngles;
            float wantPitch = e.x > 180f ? e.x - 360f : e.x;
            yaw = Mathf.MoveTowardsAngle(yaw, e.y, 360f * Time.deltaTime);
            pitch = Mathf.MoveTowards(pitch, wantPitch, 360f * Time.deltaTime);
            kid.SetLook(yaw, pitch);

            bool reacted = Time.time - targetSeenAt >= reaction;
            bool onTarget = Vector3.Angle(kid.AimDirection, dir) < 6f;
            if (reacted && onTarget && kid.Current.Ammo > 0)
                kid.TryFire(kid.AimDirection, Random.value < 0.35f); // the pistol needs clicks, so "click" now and then
        }

        float strafeSign = 1f, strafeFlipAt;

        void FightMove()
        {
            if (kid.Crouching) { kid.Move(Vector3.zero, 0f, false); return; }
            if (Time.time >= strafeFlipAt)
            {
                strafeSign = Random.value < 0.5f ? -1f : 1f;
                strafeFlipAt = Time.time + Random.Range(0.5f, 1.3f);
            }
            Vector3 dir = transform.right * strafeSign;
            if (kid.WetStage >= 3 && target != null)
            {
                // Nearly out: back away from them, still squirting.
                Vector3 away = transform.position - target.transform.position; away.y = 0f;
                dir = (away.normalized + dir * 0.5f).normalized;
            }
            // Don't strafe into a wall: flip instead.
            if (!NavGraph.SpotIsFree(transform.position + dir * 0.9f))
            {
                strafeSign = -strafeSign;
                dir = -dir;
                if (!NavGraph.SpotIsFree(transform.position + dir * 0.9f)) { kid.Move(Vector3.zero, 0f, false); return; }
            }
            kid.Move(dir, Tuning.WalkSpeed, false);
        }

        /// For arcing toys: how high to aim so the water lands on the target.
        static Vector3 LobAim(Vector3 from, Vector3 to, float speed, float gravity)
        {
            Vector3 d = to - from;
            Vector3 flat = new Vector3(d.x, 0f, d.z);
            float x = flat.magnitude;
            float y = d.y;
            float v2 = speed * speed;
            float root = v2 * v2 - gravity * (gravity * x * x + 2f * y * v2);
            if (root < 0f || x < 0.01f) return d.normalized;
            float angle = Mathf.Atan((v2 - Mathf.Sqrt(root)) / (gravity * x));
            return (flat.normalized * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)).normalized;
        }

        // ---- Dye Raid -----------------------------------------------------------
        bool guard;       // stays home and protects our half
        int crewIndex;
        bool pushing;     // attackers: done grouping up, going in
        bool wasOut;
        float meetSince = -1f;

        void DoDyeJob(RoundManager rm)
        {
            var dye = rm.Dye;
            Team other = TeamInfo.Other(kid.Team);
            float unit = Kid.UnitsPerShot(kid.Current.Def);
            bool dry = kid.Current.Ammo == 0 && !kid.Reloading;

            // Out of clear water and no dye job to do: top up at the nearest spigot.
            if (dry && !kid.DyeLoaded && kid.ClearTank < unit)
            {
                Vector3 sp = Nearest(dye.Spigots, transform.position);
                if (Arrive(sp, Tuning.SpigotReach * 0.6f)) { kid.WantsInteract = true; StandAndLookAround(); }
                return;
            }

            if (guard)
            {
                if (kid.DyeLoaded && !kid.Reloading) kid.SwapNozzle();
                var home = dye.MostThreatenedHome(kid.Team);
                if (home == null) home = dye.Goal(other, crewIndex == 0 ? ObjectiveKind.SoakIt : ObjectiveKind.Targets);
                if (home == null) { StandAndLookAround(); return; }
                // Rinse the laundry if they've started dyeing it.
                if (home.Kind == ObjectiveKind.SoakIt && home.Progress > 0.02f && !home.Done)
                {
                    Vector3 spot = home.Center - home.Facing * 6f + SideOf(home) * (crewIndex == 0 ? 2.5f : -2.5f);
                    if (Arrive(spot, 2.5f)) SquirtAt(home.AimPoint().Value, home);
                    return;
                }
                Vector3 hold = home.Center - home.Facing * 5f + SideOf(home) * (crewIndex == 0 ? 4f : -4f);
                if (Arrive(hold, 1.5f)) StandAndLookAround();
                return;
            }

            // Attackers: go dye the goal the crew is working on. The last kid on the crew
            // lurks: goes for the OTHER goal alone, so the defenders have to split.
            var goal = dye.PlanFor(kid.Team);
            if (crewIndex == 4)
            {
                var a = dye.Goal(kid.Team, ObjectiveKind.SoakIt); var b = dye.Goal(kid.Team, ObjectiveKind.Targets);
                var other2 = goal == a ? b : a;
                if (other2 != null && !other2.Done) goal = other2;
            }
            bool haveDye = kid.DyeTank >= unit || (kid.DyeLoaded && kid.Current.Ammo > 0);
            if (!haveDye)
            {
                // No dye left: back to spawn to refill (if the barrel has any), else go hunting with clear water.
                if (dye.Barrel[(int)kid.Team] >= 5f && kid.DyeSplit > 0)
                {
                    if (Arrive(dye.SpawnCenter(kid.Team), 3f)) StandAndLookAround();
                    return;
                }
                goal = null;
            }
            if (goal == null)
            {
                // Both place-goals done (or no dye): hunt for tag-outs in their half.
                if (Arrive(Vector3.Lerp(dye.SpawnCenter(other), rm.Map.Center, 0.4f), 3f)) StandAndLookAround();
                return;
            }
            Vector3? aim = goal.AimPoint();
            if (aim == null) return;
            // Group up first: the main push waits at a meeting point until 2 of them are there
            // (or 12 s pass), then goes in together.
            if (crewIndex != 4 && !pushing)
            {
                Vector3 meet = Vector3.Lerp(dye.SpawnCenter(kid.Team), goal.Center, 0.55f);
                meet = rm.Map.Nav.Nodes.Count > 0 ? NearestNode(rm, meet) : meet;
                if (meetSince < 0f) meetSince = Time.time;
                int there = 0;
                foreach (var k in rm.Kids)
                    if (k.Team == kid.Team && k.Alive && Vector3.Distance(k.transform.position, meet) < 8f) there++;
                if (there >= 2 || Time.time - meetSince > 12f) pushing = true;
                else { if (Arrive(meet, 3f)) StandAndLookAround(); return; }
            }
            Vector3 stand = goal.Center + goal.Facing * 8f + SideOf(goal) * ((crewIndex - 3) * 3f);
            float d = Vector3.Distance(Flat(transform.position), Flat(goal.Center));
            if (d < 14f && CanHit(aim.Value, goal))
            {
                if (!kid.DyeLoaded && !kid.Reloading) kid.SwapNozzle();
                kid.Move(Vector3.zero, 0f, false);
                SquirtAt(aim.Value, goal);
                return;
            }
            Arrive(stand, 2f);
        }

        static Vector3 SideOf(DyeObjective o) { return Vector3.Cross(Vector3.up, o.Facing).normalized; }

        static Vector3 Nearest(List<Vector3> spots, Vector3 from)
        {
            Vector3 best = from; float bd = float.MaxValue;
            foreach (var p in spots) { float d = (p - from).sqrMagnitude; if (d < bd) { bd = d; best = p; } }
            return best;
        }

        /// Walk toward a spot; true once there.
        bool Arrive(Vector3 dest, float within)
        {
            Vector3 to = dest - transform.position;
            if (new Vector2(to.x, to.z).magnitude <= within && Mathf.Abs(to.y) < 2f) return true;
            WalkTo(dest);
            return false;
        }

        bool CanHit(Vector3 point, DyeObjective goal)
        {
            Vector3 eye = kid.Eye.position, d = point - eye;
            var c = WaterShots.Trace(eye, d.normalized, d.magnitude + 0.6f, kid);
            return c.Target != null && c.Target.Objective == goal;
        }

        /// Turn toward a point and squirt it (goals: the laundry, a bucket).
        void SquirtAt(Vector3 point, DyeObjective goal)
        {
            Vector3 eye = kid.Eye.position;
            var toy = kid.Current.Def;
            Vector3 dir = toy.Flies ? LobAim(eye, point, toy.FlightSpeed, toy.FlightGravity) : (point - eye).normalized;
            Vector3 e = Quaternion.LookRotation(dir).eulerAngles;
            float wantPitch = e.x > 180f ? e.x - 360f : e.x;
            yaw = Mathf.MoveTowardsAngle(yaw, e.y, 300f * Time.deltaTime);
            pitch = Mathf.MoveTowards(pitch, wantPitch, 300f * Time.deltaTime);
            kid.SetLook(yaw, pitch);
            if (Vector3.Angle(kid.AimDirection, dir) < 4f && kid.Current.Ammo > 0)
                kid.TryFire(kid.AimDirection, Random.value < 0.35f);
        }

        // ---- Flag Rush ----------------------------------------------------------
        bool KeepChanneling(RoundManager rm)
        {
            if (Time.time - kid.LastHitTime < 1f) return false;     // being splashed: fight back instead
            var big = rm.Big;
            if (!rm.RolesDecided)
            {
                if (big.State != BigOneState.OnStand) return false;
                Vector3 d = big.Position - transform.position;
                return new Vector2(d.x, d.z).magnitude <= Tuning.FlagReach * 0.8f && IAmClosestOnCrewTo(big.Position, rm);
            }
            return big.Carrier == kid && kid.Team == rm.Attackers && mySite != null && InPlantSpot();
        }

        bool InPlantSpot()
        {
            return mySite.Contains(transform.position) && Vector3.Distance(Flat(transform.position), Flat(mySite.Center)) < mySite.Radius * 0.6f;
        }

        void DoFlagJob(RoundManager rm)
        {
            var big = rm.Big;
            Vector3 dest;
            if (!rm.RolesDecided || mySite == null)
            {
                // The rush: the nearest kid on each crew goes for the flag, the others stand guard close by.
                if (big.State != BigOneState.OnStand) { StandAndLookAround(); return; }
                if (IAmClosestOnCrewTo(big.Position, rm)) dest = big.Position;
                else
                {
                    int i = rm.Kids.FindAll(k => k.Team == kid.Team).IndexOf(kid);
                    float a = i * 72f * Mathf.Deg2Rad;
                    dest = big.Position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 6f;
                    dest = rm.Map.Nav.Nodes.Count > 0 ? NearestNode(rm, dest) : dest;
                }
            }
            else if (kid.Team == rm.Attackers)
            {
                if (big.Carrier == kid)
                {
                    dest = mySite.Center;
                    if (InPlantSpot()) { kid.WantsInteract = true; StandAndLookAround(); return; }
                }
                else if (big.State == BigOneState.Dropped && IAmClosestAttackerTo(big.Position, rm)) dest = big.Position;
                else dest = holdSpot;
            }
            else
            {
                // Two defenders chase the flag (the carrier, or where it fell); the rest hold the zone.
                int i = rm.Kids.FindAll(k => k.Team == kid.Team).IndexOf(kid);
                dest = i < 2 && (big.State == BigOneState.Carried || big.State == BigOneState.Dropped) ? big.Position : holdSpot;
            }

            Vector3 toDest = dest - transform.position;
            if (new Vector2(toDest.x, toDest.z).magnitude <= 1.2f && Mathf.Abs(toDest.y) < 2f)
            {
                kid.WantsInteract = !rm.RolesDecided && big.State == BigOneState.OnStand && IAmClosestOnCrewTo(big.Position, rm);
                StandAndLookAround();
                return;
            }
            WalkTo(dest);
        }

        static Vector3 NearestNode(RoundManager rm, Vector3 p)
        {
            Vector3 best = p;
            float bd = float.MaxValue;
            foreach (var n in rm.Map.Nav.Nodes)
            {
                float d = (n - p).sqrMagnitude;
                if (d < bd) { bd = d; best = n; }
            }
            return best;
        }

        /// Am I the closest kid still in on my crew (counting you, the player) to this point?
        bool IAmClosestOnCrewTo(Vector3 p, RoundManager rm)
        {
            float mine = Vector3.Distance(transform.position, p);
            foreach (var k in rm.Kids)
            {
                if (k == kid || !k.Alive || k.Team != kid.Team) continue;
                if (k.IsHuman && rm.GrabProgress(k) < 0f) continue;   // you count only while you're holding E on it
                if (Vector3.Distance(k.transform.position, p) < mine) return false;
            }
            return true;
        }

        // ---- Doing their job when no enemy is in sight --------------------------
        void DoJob(RoundManager rm)
        {
            if (rm.FlagRush) { DoFlagJob(rm); return; }
            if (rm.DyeRaid) { DoDyeJob(rm); return; }
            var big = rm.Big;
            Vector3 dest;
            bool interactWhenThere = false;

            if (kid.Team == rm.Attackers)
            {
                if (big.Carrier == kid)
                {
                    dest = mySite.Center;
                    if (mySite.Contains(transform.position) && Vector3.Distance(Flat(transform.position), Flat(mySite.Center)) < mySite.Radius * 0.6f)
                    {
                        kid.WantsInteract = true;      // plant!
                        StandAndLookAround();
                        return;
                    }
                }
                else if (big.State == BigOneState.Dropped && IAmClosestAttackerTo(big.Position, rm))
                    dest = big.Position;
                else if (big.State == BigOneState.Planted)
                    dest = big.Position + (holdSpot - mySite.Center).normalized * 5f;
                else
                    dest = holdSpot;
            }
            else
            {
                if (big.State == BigOneState.Planted)
                {
                    dest = big.Position;
                    interactWhenThere = true;
                }
                else if (rm.HotSite != null && rm.HotSite != mySite)
                {
                    mySite = rm.HotSite;
                    holdSpot = mySite.HoldSpots[Random.Range(0, mySite.HoldSpots.Count)];
                    dest = holdSpot;
                }
                else dest = holdSpot;
            }

            float arrive = interactWhenThere ? Tuning.DisarmReach * 0.6f : 1.2f;
            Vector3 toDest = dest - transform.position;
            if (new Vector2(toDest.x, toDest.z).magnitude <= arrive && Mathf.Abs(toDest.y) < 2f)
            {
                kid.WantsInteract = interactWhenThere;
                StandAndLookAround();
                return;
            }
            WalkTo(dest);
        }

        bool IAmClosestAttackerTo(Vector3 p, RoundManager rm)
        {
            float mine = Vector3.Distance(transform.position, p);
            foreach (var k in rm.Kids)
            {
                if (k == kid || !k.Alive || k.Team != kid.Team || k.IsHuman) continue;
                if (Vector3.Distance(k.transform.position, p) < mine) return false;
            }
            return true;
        }

        float listenYaw, listenUntil;   // turning toward a sound we heard

        void StandAndLookAround()
        {
            kid.Move(Vector3.zero, 0f, false);
            if (Time.time < listenUntil)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, listenYaw, 240f * Time.deltaTime);
                pitch = Mathf.MoveTowards(pitch, 0f, 60f * Time.deltaTime);
                return;
            }
            if (Time.time >= nextLookAround)
            {
                nextLookAround = Time.time + Random.Range(1.5f, 3.5f);
                // Mostly watch the direction enemies come from.
                var rm = RoundManager.Instance;
                float baseYaw = rm.TwoEnded ? rm.Map.FacingOf(kid.Team) : kid.Team == rm.Defenders ? rm.Map.DefenderFacing : rm.Map.AttackerFacing;
                lookYawTarget = baseYaw + Random.Range(-70f, 70f);
            }
            yaw = Mathf.MoveTowardsAngle(yaw, lookYawTarget, 120f * Time.deltaTime);
            pitch = Mathf.MoveTowards(pitch, 0f, 60f * Time.deltaTime);
        }
        float lookYawTarget;

        // ---- Walking along stepping stones --------------------------------------
        void WalkTo(Vector3 dest)
        {
            var nav = RoundManager.Instance.Map.Nav;
            if (!hasGoal || (dest - goal).sqrMagnitude > 4f || Time.time > repathAt || pathIndex >= path.Count)
            {
                goal = dest;
                hasGoal = true;
                path = nav.FindPath(transform.position, dest);
                pathIndex = 0;
                repathAt = Time.time + 4f;
            }
            if (path.Count == 0) return;

            Vector3 next = path[pathIndex];
            Vector3 to = next - transform.position;
            Vector2 flat = new Vector2(to.x, to.z);
            if (flat.magnitude < 0.9f && Mathf.Abs(to.y) < 1.6f)
            {
                pathIndex++;
                if (pathIndex >= path.Count) return;
                next = path[pathIndex];
                to = next - transform.position;
            }
            to.y = 0f;
            Vector3 dir = to.normalized;

            // Unstick: if we've barely moved for a while, hop and re-plan.
            if (Time.time > jumpAt)
            {
                if ((transform.position - lastPos).magnitude < 0.3f) stuckTimer += 0.5f;
                else stuckTimer = 0f;
                lastPos = transform.position;
                jumpAt = Time.time + 0.5f;
            }
            bool jump = false;
            if (stuckTimer >= 1f)
            {
                jump = true;
                dir = Quaternion.Euler(0f, Random.Range(-90f, 90f), 0f) * dir;
                repathAt = 0f;
                stuckTimer = 0f;
            }

            kid.Move(dir, Tuning.BotSpeed, jump);
            if (dir.sqrMagnitude > 0.01f)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(dir).eulerAngles.y, 300f * Time.deltaTime);
                pitch = Mathf.MoveTowards(pitch, 0f, 90f * Time.deltaTime);
            }
        }

        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }
    }
}
