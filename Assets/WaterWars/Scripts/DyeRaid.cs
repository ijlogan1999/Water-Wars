// DyeRaid.cs
// ---------------------------------------------------------------------------
// DYE RAID: the attack/defend mode (Tuning.Mode = GameMode.DyeRaid).
//
// Both crews attack at the same time. Each crew has 3 goals, and the first crew
// to finish 2 of them wins the round:
//
//   1. SOAK IT      Hose the other crew's laundry line (white bedsheets) with
//                   your crew's DYE until it's 100% your color. The other crew
//                   can rinse it with clear water (slower than you dye it).
//   2. TARGETS      Fill the 4 buckets on posts in the other crew's half with
//                   your DYE. A full bucket tips over and stays done. A half-
//                   full bucket slowly leaks if nobody tops it up.
//   3. TAG OUT      Soak out 4 enemy lives while they're mostly YOUR color
//                   (more of your dye on them than clear water).
//
// Water: every kid carries a backpack tank (100). Before leaving spawn you pick
// how much of it is dye (0 / 25 / 50 / 75; press Z during the allowance phase).
// Dye is weaker in a fight (half soak) but it's the only thing that counts for
// goals. Press Z in a round to swap your nozzle between clear and dye.
//   * Clear water refills at the spigots (hold E next to one).
//   * Dye refills only in your own spawn, from your crew's dye barrel, which is
//     limited each round. If one kid takes a lot, the others get less.
//
// Lives: you have 2. Soaked on your first one, you're back in your spawn after
// a few seconds with a fresh tank. A crew with no lives left loses the round.
// Time runs out: the crew with more goals done wins (then: more progress).
//
// All the numbers are in Tuning.cs under "Dye Raid".
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using UnityEngine;

namespace WaterWars
{
    public enum ObjectiveKind { SoakIt, Targets, TagOut }

    /// Put on a collider that is part of a goal (the sheets, a bucket), so water knows it hit it.
    public class DyeTarget : MonoBehaviour
    {
        public DyeObjective Objective;
        public int Part;
    }

    /// One of a crew's goals that sits somewhere on the map.
    public abstract class DyeObjective : MonoBehaviour
    {
        public Team Owner;          // the crew that has to complete it (it sits in the OTHER crew's half)
        public ObjectiveKind Kind;
        public Vector3 Center;
        public Vector3 Facing;      // which way it faces (toward the crew that attacks it)
        public bool Done { get; protected set; }

        /// 0 to 1.
        public abstract float Progress { get; }
        public abstract string Name { get; }
        public abstract string StatusText { get; }
        public abstract void Build();
        public abstract void ResetForRound();
        /// Water hit part of it. Dye from the owner fills it; clear water from the other crew rinses it.
        public abstract void TakeWater(float soak, Kid shooter, bool dye, int part);
        public virtual void Tick(float dt) { }
        /// Where a bot should squirt to make progress (null = nothing left to do).
        public abstract Vector3? AimPoint();
        public abstract void NetWrite(NetWriter w);
        public abstract void NetRead(NetReader r);

        protected static Color Team(Team t) { return TeamInfo.Color(t); }
    }

    // =========================================================================
    // SOAK IT: a laundry line of white bedsheets
    // =========================================================================
    public class SoakItObjective : DyeObjective
    {
        float amount;   // 0..Tuning.SoakItNeeds
        Material sheetMat;
        static readonly Color White = new Color(0.95f, 0.95f, 0.93f);

        public override float Progress { get { return Mathf.Clamp01(amount / Tuning.SoakItNeeds); } }
        public override string Name { get { return "Soak It"; } }
        public override string StatusText { get { return Done ? "done" : Mathf.FloorToInt(Progress * 100f) + "%"; } }

        public override void Build()
        {
            Vector3 side = Vector3.Cross(Vector3.up, Facing).normalized;
            var rot = Quaternion.LookRotation(Facing, Vector3.up);
            foreach (int s in new[] { -1, 1 })
            {
                var post = Shapes.BoxOnGround("Laundry Post", Center + side * 2.4f * s, new Vector3(0.14f, 2.6f, 0.14f), new Color(0.5f, 0.5f, 0.52f), transform);
                post.transform.rotation = rot;
            }
            var line = Shapes.Box("Laundry Line", Center + Vector3.up * 2.5f, new Vector3(4.9f, 0.03f, 0.03f), Color.white, transform, false);
            line.transform.rotation = rot;
            var sheet = Shapes.Box("Bedsheets", Center + Vector3.up * 1.45f, new Vector3(4.4f, 2f, 0.1f), White, transform);
            sheet.transform.rotation = rot;
            sheetMat = Shapes.UniqueMat(White);
            sheet.GetComponent<Renderer>().sharedMaterial = sheetMat;
            var t = sheet.AddComponent<DyeTarget>();
            t.Objective = this;
            Refresh();
        }

        public override void ResetForRound() { amount = 0f; Done = false; Refresh(); }

        public override void TakeWater(float soak, Kid shooter, bool dye, int part)
        {
            if (Done || shooter == null || Net.IsClient) return;
            if (dye && shooter.Team == Owner) { amount += soak; shooter.LastDyedGoalAt = Time.time; }
            else if (!dye && shooter.Team != Owner) amount -= soak * Tuning.RinseFactor;   // the other crew rinses it
            else return;
            amount = Mathf.Clamp(amount, 0f, Tuning.SoakItNeeds);
            if (amount >= Tuning.SoakItNeeds)
            {
                Done = true;
                var rm = RoundManager.Instance;
                if (rm != null) rm.AddFeed(TeamInfo.Name(Owner) + " soaked the laundry!");
            }
            Refresh();
        }

        void Refresh()
        {
            if (sheetMat == null) return;
            // The sheets take on the crew's color in steps you can read from far away.
            float p = Done ? 1f : Mathf.Floor(Progress * 10f) / 10f;
            sheetMat.color = Color.Lerp(White, Team(Owner), p * 0.9f);
        }

        public override Vector3? AimPoint() { return Done ? (Vector3?)null : Center + Vector3.up * 1.4f; }

        public override void NetWrite(NetWriter w) { w.UShort(Mathf.RoundToInt(amount * 10f)); w.Bool(Done); }
        public override void NetRead(NetReader r)
        {
            float a = r.UShort() / 10f; bool d = r.Bool();
            if (r.Bad) return;
            if (!Mathf.Approximately(a, amount) || d != Done) { amount = a; Done = d; Refresh(); }
        }
    }

    // =========================================================================
    // TARGETS: four buckets on posts, filled with dye
    // =========================================================================
    public class TargetsObjective : DyeObjective
    {
        const int Count = 4;
        readonly float[] fill = new float[Count];        // 0..1
        readonly float[] lastHit = new float[Count];
        readonly Transform[] buckets = new Transform[Count];
        readonly Material[] mats = new Material[Count];
        readonly Vector3[] spots = new Vector3[Count];
        static readonly Color Empty = new Color(0.78f, 0.78f, 0.8f);

        public int Tipped { get { int n = 0; for (int i = 0; i < Count; i++) if (fill[i] >= 1f) n++; return n; } }
        public override float Progress { get { float s = 0f; for (int i = 0; i < Count; i++) s += Mathf.Clamp01(fill[i]); return s / Count; } }
        public override string Name { get { return "Targets"; } }
        public override string StatusText { get { return Done ? "done" : Tipped + "/" + Count; } }

        public override void Build()
        {
            Vector3 side = Vector3.Cross(Vector3.up, Facing).normalized;
            for (int i = 0; i < Count; i++)
            {
                // Spread around the yard: two near, two far, offset so one spot can't see all four.
                float a = (45f + 90f * i) * Mathf.Deg2Rad;
                Vector3 dir = side * Mathf.Cos(a) + Facing * Mathf.Sin(a);
                // As far out as fits (4.8 m), closer in if a wall or hedge is in the way.
                Vector3 at = Center + dir * 1.6f;
                foreach (float r in new[] { 4.8f, 3.6f, 2.6f })
                    if (NavGraph.SpotIsFree(Center + dir * r + Vector3.up * 0.1f) && NavGraph.PathIsClear(Center + Vector3.up * 0.1f, Center + dir * r + Vector3.up * 0.1f))
                    { at = Center + dir * r; break; }
                spots[i] = at;
                Shapes.BoxOnGround("Target Post", at, new Vector3(0.16f, 1.7f, 0.16f), new Color(0.55f, 0.4f, 0.28f), transform);
                var b = Shapes.Box("Target Bucket", at + Vector3.up * 2.0f, new Vector3(0.75f, 0.6f, 0.75f), Empty, transform);
                mats[i] = Shapes.UniqueMat(Empty);
                b.GetComponent<Renderer>().sharedMaterial = mats[i];
                var t = b.AddComponent<DyeTarget>();
                t.Objective = this;
                t.Part = i;
                buckets[i] = b.transform;
            }
            Refresh();
        }

        public override void ResetForRound()
        {
            for (int i = 0; i < Count; i++) { fill[i] = 0f; lastHit[i] = -99f; }
            Done = false;
            Refresh();
        }

        public override void TakeWater(float soak, Kid shooter, bool dye, int part)
        {
            if (Done || shooter == null || Net.IsClient || part < 0 || part >= Count) return;
            if (!dye || shooter.Team != Owner || fill[part] >= 1f) return;
            fill[part] = Mathf.Min(1f, fill[part] + soak / Tuning.BucketNeeds);
            shooter.LastDyedGoalAt = Time.time;
            lastHit[part] = Time.time;
            if (fill[part] >= 1f && Tipped == Count)
            {
                Done = true;
                var rm = RoundManager.Instance;
                if (rm != null) rm.AddFeed(TeamInfo.Name(Owner) + " tipped every bucket!");
            }
            Refresh();
        }

        public override void Tick(float dt)
        {
            if (Done || Net.IsClient) return;
            bool changed = false;
            for (int i = 0; i < Count; i++)
                if (fill[i] > 0f && fill[i] < 1f && Time.time - lastHit[i] > 4f)
                {
                    fill[i] = Mathf.Max(0f, fill[i] - Tuning.BucketLeakPerSecond * dt);
                    changed = true;
                }
            if (changed) Refresh();
        }

        void Refresh()
        {
            Vector3 side = Vector3.Cross(Vector3.up, Facing).normalized;
            for (int i = 0; i < Count; i++)
            {
                if (mats[i] == null) continue;
                bool tipped = fill[i] >= 1f;
                mats[i].color = tipped ? Team(Owner) : Color.Lerp(Empty, Team(Owner), Mathf.Floor(fill[i] * 4f) / 4f * 0.7f);
                buckets[i].rotation = tipped ? Quaternion.AngleAxis(100f, side) : Quaternion.identity;
                buckets[i].position = spots[i] + Vector3.up * (tipped ? 1.85f : 2.0f);
            }
        }

        public override Vector3? AimPoint()
        {
            if (Done) return null;
            // The fullest bucket that isn't tipped yet: finish what's started.
            int best = -1;
            for (int i = 0; i < Count; i++) if (fill[i] < 1f && (best < 0 || fill[i] > fill[best])) best = i;
            return best < 0 ? (Vector3?)null : spots[best] + Vector3.up * 2.0f;
        }

        public override void NetWrite(NetWriter w) { for (int i = 0; i < Count; i++) w.Unit(fill[i], 1f); w.Bool(Done); }
        public override void NetRead(NetReader r)
        {
            var f = new float[Count];
            for (int i = 0; i < Count; i++) f[i] = r.Unit(1f);
            bool d = r.Bool();
            if (r.Bad) return;
            for (int i = 0; i < Count; i++) fill[i] = f[i] >= 0.999f ? 1f : f[i];
            Done = d;
            Refresh();
        }
    }

    // =========================================================================
    // The referee's Dye Raid rules (RoundManager hands these over when the mode is on)
    // =========================================================================
    public class DyeRaidRules
    {
        readonly RoundManager rm;
        /// Every goal on the map: Orange's Soak It, Orange's Targets, Teal's Soak It, Teal's Targets.
        public readonly List<DyeObjective> Objectives = new List<DyeObjective>();
        public readonly int[] TagOuts = new int[2];
        public readonly float[] Barrel = new float[2];   // dye left in each crew's barrel this round
        public readonly List<Vector3> Spigots = new List<Vector3>();
        readonly Vector3[] spawnCenter = new Vector3[2];
        /// Bots: which of its two place-goals each crew is pushing first this round.
        readonly int[] plan = new int[2];

        public DyeRaidRules(RoundManager rm, Transform world)
        {
            this.rm = rm;
            var map = rm.Map;
            for (int t = 0; t < 2; t++)
            {
                var spots = map.SpawnsOf((Team)t);
                Vector3 c = Vector3.zero;
                foreach (var p in spots) c += p;
                spawnCenter[t] = spots.Count > 0 ? c / spots.Count : map.Center;
            }

            var root = new GameObject("Dye Raid").transform;
            root.SetParent(world, false);
            var taken = new List<Vector3>();
            foreach (Team owner in new[] { Team.Orange, Team.Teal })
            {
                Vector3 s, u, v; float len, half;
                Axis(map, owner, out s, out u, out v, out len, out half);
                // The two place-goals sit deep in the enemy half, one in each side lane, so the
                // middle of the map is a place you cross, not where the goals are.
                for (int i = 0; i < 2; i++)
                {
                    Vector3 want = s + u * (len * Tuning.ObjectiveDepth) + v * (half * Tuning.ObjectiveSpread * (i == 0 ? 1f : -1f));
                    var hand = map.Def.DyeGoals;   // drawn on the map (letters 3 4 5 6)?
                    if (hand != null && hand.Length == 4)
                    {
                        Vector2 g = hand[(owner == Team.Orange ? 0 : 2) + i];
                        want = new Vector3(g.x, 0f, g.y);
                    }
                    Vector3 at = OpenPlace(map, want, hand != null ? 6f : 18f, taken);
                    DyeObjective o = i == 0
                        ? (DyeObjective)new GameObject(TeamInfo.Name(owner) + " Soak It").AddComponent<SoakItObjective>()
                        : new GameObject(TeamInfo.Name(owner) + " Targets").AddComponent<TargetsObjective>();
                    o.transform.SetParent(root, false);
                    o.Owner = owner;
                    o.Kind = i == 0 ? ObjectiveKind.SoakIt : ObjectiveKind.Targets;
                    o.Center = new Vector3(at.x, at.y, at.z);
                    o.Facing = -u;   // faces back toward the crew attacking it
                    o.Build();
                    Objectives.Add(o);
                }
            }
            // Two spigots in each half, out on the side lanes (placed after every goal, so they
            // never land on one).
            foreach (Team owner in new[] { Team.Orange, Team.Teal })
            {
                Vector3 s, u, v; float len, half;
                Axis(map, owner, out s, out u, out v, out len, out half);
                for (int i = 0; i < 2; i++)
                {
                    Vector3 want = s + u * (len * 0.3f) + v * (half * 0.65f * (i == 0 ? 1f : -1f));
                    Vector3 at = OpenPlace(map, want, 12f, taken);
                    Spigots.Add(at);
                    Shapes.BoxOnGround("Spigot", at + Vector3.up * 0f, new Vector3(0.3f, 0.9f, 0.3f), new Color(0.45f, 0.47f, 0.5f), root);
                    Shapes.Box("Spigot Tap", at + Vector3.up * 0.95f, new Vector3(0.22f, 0.12f, 0.22f), new Color(0.2f, 0.45f, 0.95f), root, false);
                }
            }
            Physics.SyncTransforms();
        }

        /// The line from this crew's spawn to the other's: start, forward, sideways, length, half the map's width.
        void Axis(MapData map, Team owner, out Vector3 s, out Vector3 u, out Vector3 v, out float len, out float half)
        {
            s = spawnCenter[(int)owner];
            Vector3 e = spawnCenter[(int)TeamInfo.Other(owner)];
            u = e - s; u.y = 0f;
            len = u.magnitude;
            u /= Mathf.Max(0.01f, len);
            v = new Vector3(-u.z, 0f, u.x);
            half = HalfWidth(map, v);
        }

        static float HalfWidth(MapData map, Vector3 across)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var n in map.Nav.Nodes)
            {
                float d = Vector3.Dot(n - map.Center, across);
                lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d);
            }
            return lo < hi ? (hi - lo) * 0.5f : 30f;
        }

        /// The most open stepping stone near a point (so a goal sits in a yard, not a side path).
        /// Same answer on every computer, so friends online see the goals in the same places.
        static Vector3 OpenPlace(MapData map, Vector3 want, float search, List<Vector3> taken)
        {
            var nodes = map.Nav.Nodes;
            Vector3 best = want;
            float bestScore = float.MinValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                if (n.y > 0.6f) continue;   // on the ground, not up in a treehouse
                float d = Vector3.Distance(new Vector3(n.x, 0f, n.z), new Vector3(want.x, 0f, want.z));
                if (d > search) continue;
                bool clash = false;
                foreach (var t in taken) if ((Flat(t) - Flat(n)).sqrMagnitude < 16f * 16f) clash = true;
                if (clash) continue;   // keep goals and spigots well apart
                int open = 0;
                for (int j = 0; j < nodes.Count; j++)
                    if ((nodes[j] - n).sqrMagnitude < 30f) open++;
                float score = open * 0.5f - d * 0.6f;
                if (score > bestScore) { bestScore = score; best = n; }
            }
            best.y = 0f;
            taken.Add(best);
            return best;
        }

        public Vector3 SpawnCenter(Team t) { return spawnCenter[(int)t]; }

        public List<DyeObjective> GoalsOf(Team t) { return Objectives.FindAll(o => o.Owner == t); }
        public DyeObjective Goal(Team owner, ObjectiveKind kind) { return Objectives.Find(o => o.Owner == owner && o.Kind == kind); }
        public bool TagOutDone(Team t) { return TagOuts[(int)t] >= Tuning.TagOutsNeeded; }

        public int DoneCount(Team t)
        {
            int n = TagOutDone(t) ? 1 : 0;
            foreach (var o in Objectives) if (o.Owner == t && o.Done) n++;
            return n;
        }

        float TotalProgress(Team t)
        {
            float p = Mathf.Clamp01((float)TagOuts[(int)t] / Tuning.TagOutsNeeded);
            foreach (var o in Objectives) if (o.Owner == t) p += o.Progress;
            return p;
        }

        /// Bots: the place-goal this crew is going after right now (null = both done).
        public DyeObjective PlanFor(Team t)
        {
            var first = Goal(t, plan[(int)t] == 0 ? ObjectiveKind.SoakIt : ObjectiveKind.Targets);
            var second = Goal(t, plan[(int)t] == 0 ? ObjectiveKind.Targets : ObjectiveKind.SoakIt);
            if (first != null && !first.Done) return first;
            if (second != null && !second.Done) return second;
            return null;
        }

        /// The other crew's goal in MY half that is in the most danger (what guards should watch).
        public DyeObjective MostThreatenedHome(Team me)
        {
            DyeObjective best = null;
            foreach (var o in Objectives)
                if (o.Owner != me && !o.Done && (best == null || o.Progress > best.Progress)) best = o;
            return best;
        }

        // ---- Round flow -----------------------------------------------------------
        public void StartRound()
        {
            foreach (var o in Objectives) o.ResetForRound();
            TagOuts[0] = TagOuts[1] = 0;
            Barrel[0] = Barrel[1] = Tuning.TeamDyeBarrel;
            plan[0] = Random.Range(0, 2);
            plan[1] = Random.Range(0, 2);
            foreach (var k in rm.Kids)
            {
                k.LivesLeft = Tuning.LivesPerRound;
                k.RespawnAt = -1f;
                k.DyeTank = 0f;
                k.ClearTank = 0f;
                k.DyeLoaded = false;
            }
        }

        /// The allowance phase ended: everyone fills their tank with the split they picked.
        public void FillTanks()
        {
            foreach (var k in rm.Kids) FillTank(k);
        }

        void FillTank(Kid k)
        {
            int t = (int)k.Team;
            float dye = Mathf.Min(k.DyeSplit, Barrel[t]);
            Barrel[t] -= dye;
            k.DyeTank = dye;
            k.ClearTank = Tuning.TankUnits - k.DyeSplit;
            k.DyeLoaded = false;
        }

        public void UpdatePlay(float dt)
        {
            foreach (var o in Objectives) o.Tick(dt);

            foreach (var k in rm.Kids)
            {
                // Back in after being soaked, if there's a life left.
                if (k.IsOut)
                {
                    if (k.RespawnAt > 0f && Time.time >= k.RespawnAt) Respawn(k);
                    continue;
                }
                // Your own spawn tops up your tank (dye from the crew's barrel).
                Vector3 home = spawnCenter[(int)k.Team];
                if ((k.transform.position - home).sqrMagnitude < Tuning.SpawnRefillRadius * Tuning.SpawnRefillRadius)
                {
                    int t = (int)k.Team;
                    float wantDye = Mathf.Max(0f, k.DyeSplit - k.DyeTank);
                    float take = Mathf.Min(wantDye, Barrel[t], Tuning.SpawnRefillPerSecond * dt);
                    k.DyeTank += take;
                    Barrel[t] -= take;
                    k.ClearTank = Mathf.Min(Tuning.TankUnits - k.DyeTank, k.ClearTank + Tuning.SpawnRefillPerSecond * dt);
                }
                // Hold E at a spigot for clear water.
                if (k.WantsInteract)
                    foreach (var s in Spigots)
                        if ((Flat(k.transform.position) - Flat(s)).sqrMagnitude < Tuning.SpigotReach * Tuning.SpigotReach)
                        {
                            k.ClearTank = Mathf.Min(Tuning.TankUnits - k.DyeTank, k.ClearTank + Tuning.SpigotPerSecond * dt);
                            break;
                        }
            }

            if (rm.Phase != Phase.Play) return;

            // Two goals done: that crew wins the round right away.
            for (int t = 0; t < 2; t++)
                if (DoneCount((Team)t) >= 2)
                {
                    rm.EndRound((Team)t, TeamInfo.Name((Team)t) + " finished 2 goals!");
                    return;
                }

            // A crew with nobody in and no lives left loses.
            bool orangeGone = CrewGone(Team.Orange), tealGone = CrewGone(Team.Teal);
            if (orangeGone || tealGone)
            {
                if (orangeGone && tealGone) rm.EndRoundDraw("Both crews ran out of kids.");
                else
                {
                    Team winner = orangeGone ? Team.Teal : Team.Orange;
                    rm.EndRound(winner, "The " + TeamInfo.Name(TeamInfo.Other(winner)) + " ran out of lives!");
                }
                return;
            }

            rm.TickClock(dt);
            if (rm.PhaseTimeLeft <= 0f) TimeUp();
        }

        void TimeUp()
        {
            int o = DoneCount(Team.Orange), t = DoneCount(Team.Teal);
            if (o != t) { Team w = o > t ? Team.Orange : Team.Teal; rm.EndRound(w, "Time! " + TeamInfo.Name(w) + " had more goals done."); return; }
            float po = TotalProgress(Team.Orange), pt = TotalProgress(Team.Teal);
            if (Mathf.Abs(po - pt) < 0.02f) { rm.EndRoundDraw("Time! Dead even."); return; }
            Team win = po > pt ? Team.Orange : Team.Teal;
            rm.EndRound(win, "Time! " + TeamInfo.Name(win) + " was further along.");
        }

        bool CrewGone(Team t)
        {
            foreach (var k in rm.Kids)
                if (k.Team == t && (k.Alive || k.RespawnAt > 0f)) return false;
            return true;
        }

        /// RoundManager tells us a kid was soaked (already sent to the curb).
        public void OnKidSoaked(Kid victim, Kid attacker)
        {
            // Tag Out: soaked while mostly the attacker's color.
            if (attacker != null && attacker.Team != victim.Team && victim.DyeSoak >= victim.Soak * 0.5f - 0.01f && victim.DyeSoak > 0f)
            {
                int t = (int)attacker.Team;
                bool wasDone = TagOutDone(attacker.Team);
                TagOuts[t]++;
                rm.AddFeed(attacker.DisplayName + " TAGGED OUT " + victim.DisplayName + " (" + Mathf.Min(TagOuts[t], Tuning.TagOutsNeeded) + "/" + Tuning.TagOutsNeeded + ")");
                if (!wasDone && TagOutDone(attacker.Team)) rm.AddFeed(TeamInfo.Name(attacker.Team) + " finished Tag Out!");
            }
            victim.LivesLeft = Mathf.Max(0, victim.LivesLeft - 1);
            victim.RespawnAt = victim.LivesLeft > 0 ? Time.time + Tuning.RespawnSeconds : -1f;
        }

        void Respawn(Kid k)
        {
            var spots = rm.Map.SpawnsOf(k.Team);
            int i = rm.Kids.FindAll(x => x.Team == k.Team).IndexOf(k);
            k.Respawn(spots[Mathf.Max(0, i) % spots.Count], rm.Map.FacingOf(k.Team));
            k.RespawnAt = -1f;
            FillTank(k);
            Hud.ToastFor(k, "Back in! Lives left: " + k.LivesLeft);
        }

        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }

        // ---- Online -------------------------------------------------------------
        public void NetWrite(NetWriter w)
        {
            foreach (var o in Objectives) o.NetWrite(w);
            w.Byte(TagOuts[0]); w.Byte(TagOuts[1]);
            w.UShort(Mathf.RoundToInt(Barrel[0])); w.UShort(Mathf.RoundToInt(Barrel[1]));
        }

        public void NetRead(NetReader r)
        {
            foreach (var o in Objectives) o.NetRead(r);
            int a = r.Byte(), b = r.Byte(), c = r.UShort(), d = r.UShort();
            if (r.Bad) return;
            TagOuts[0] = a; TagOuts[1] = b; Barrel[0] = c; Barrel[1] = d;
        }
    }
}
