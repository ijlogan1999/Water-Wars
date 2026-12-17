// WaterShots.cs
// ---------------------------------------------------------------------------
// What happens when water leaves a toy.
//
//   * Every toy shoots real water. Each shot is a blob that flies forward and
//     falls with gravity, with a stream of water trailing behind it. Toys you
//     hold the trigger on fire blobs so close together that the trails join
//     into one unbroken jet, which bends when you sweep it around.
//   * High-pressure toys (pistols, rifles, snipers) are fast and nearly flat.
//     Soakers, cans and buckets are slower and lob. Either way the water takes
//     a moment to arrive, and whatever it touches first gets wet.
//   * Where water lands it splashes off the surface, and leaves a wet patch
//     that slowly dries. Hose one spot and it grows into a puddle. On a wall it
//     runs down.
//   * Past a toy's FalloffStart distance the stream breaks up into drops: that
//     is the same point where it starts doing less soak.
//   * Water balloons burst and soak everyone nearby.
//
// Hits to the head count double, legs count 0.75 (see HitZone in Kid.cs).
// Water from your own crew just splashes off them: no friendly fire.
//
// (The old "instant" shots are still here. Set Tuning.AllWaterFlies to false
// to get them back.)
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WaterWars
{
    public static class WaterShots
    {
        public static readonly Color WaterColor = new Color(0.55f, 0.85f, 1f);
        /// The same color, a bit see-through: what flying water and drops are drawn with.
        public static readonly Color WaterLook = new Color(0.55f, 0.85f, 1f, 0.72f);
        static readonly RaycastHit[] hitBuffer = new RaycastHit[32];

        /// Turn a direction by a small random amount (shot spread).
        public static Vector3 Wobble(Vector3 dir, float degrees)
        {
            if (degrees <= 0f) return dir.normalized;
            Vector2 r = Random.insideUnitCircle * degrees;
            Quaternion q = Quaternion.LookRotation(dir);
            return (q * Quaternion.Euler(r.y, r.x, 0f)) * Vector3.forward;
        }

        /// What a water trace touched first.
        public struct Contact
        {
            public bool Hit;          // touched anything at all
            public Vector3 Point;
            public Vector3 Normal;    // which way the surface it touched is facing
            public HitZone Zone;      // non-null if it touched a kid's body part
            public Soakable Thing;    // non-null if it touched a hero gadget (butler, fan, Jenny, Toy Wall)
            public DyeTarget Target;  // non-null if it touched a Dye Raid goal (the laundry, a bucket)
        }

        /// Trace a line and find the first thing that counts, skipping the shooter's own body
        /// and anyone already Soaked.
        public static Contact Trace(Vector3 from, Vector3 dir, float distance, Kid shooter)
        {
            var result = new Contact();
            int count = Physics.RaycastNonAlloc(from, dir, hitBuffer, distance, Shapes.ShotMask, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var h = hitBuffer[i];
                if (h.distance >= best) continue;
                var zone = h.collider.GetComponent<HitZone>();
                Soakable thing = null;
                if (zone != null)
                {
                    if (zone.Owner == shooter || zone.Owner.IsOut) continue;
                }
                else
                {
                    thing = h.collider.GetComponentInParent<Soakable>();
                    // See-through gadgets (the butler, Jenny) only stop the other crew's water.
                    if (h.collider.isTrigger && (thing == null || (shooter != null && thing.Team == shooter.Team))) continue;
                }
                best = h.distance;
                result.Hit = true;
                result.Point = h.point;
                result.Normal = h.normal;
                result.Zone = zone;
                result.Thing = thing;
                result.Target = zone == null ? h.collider.GetComponent<DyeTarget>() : null;
            }
            return result;
        }

        /// Wet a kid if they're on the other crew. Returns true if soak was applied.
        /// How much a shot still soaks after flying this far (1 up to FalloffStart, fading to
        /// Tuning.SoakAtMaxRange at the toy's max range).
        public static float DistanceFactor(float traveled, float range, float falloffStart)
        {
            if (traveled <= falloffStart) return 1f;
            return Mathf.Lerp(1f, Tuning.SoakAtMaxRange, Mathf.InverseLerp(falloffStart, Mathf.Max(range, falloffStart + 0.1f), traveled));
        }

        public static bool Soak(Kid shooter, HitZone zone, float baseSoak, float traveled, float range, float falloffStart, bool dye = false)
        {
            var victim = zone.Owner;
            if (victim.IsOut || (shooter != null && victim.Team == shooter.Team)) return false;
            float amount = baseSoak * zone.Multiplier;
            if (dye) amount *= Tuning.DyeSoakFactor;   // Dye Raid: dye is weaker in a fight
            // Far shots lose punch, smoothly: full soak up to FalloffStart, then fading to
            // Tuning.SoakAtMaxRange at the toy's max range.
            amount *= DistanceFactor(traveled, range, falloffStart);
            victim.TakeSoak(amount, shooter, shooter != null ? shooter.transform.position : zone.transform.position, dye);
            Hud.HitMarkerFor(shooter, zone.Zone == HitZoneType.Head, amount, zone.transform.position, victim.IsOut);
            // A big splash on whoever got hit, so everyone can see the hit land.
            Vector3 back = shooter != null ? (shooter.transform.position - victim.transform.position).normalized : Vector3.up;
            Splash(zone.transform.position, dye && shooter != null ? TeamInfo.Color(shooter.Team) : WaterColor, 10, 2.5f, back);
            if (shooter != null && shooter.Kit != null) shooter.Kit.OnShotHit(victim, zone.Zone == HitZoneType.Head);
            return true;
        }

        // ---- Real water from a toy ------------------------------------------
        /// One shot of water from a toy: a blob with a stream behind it. It starts at the
        /// shooter's eye (so it lands where the crosshair says) but is DRAWN coming out of
        /// the toy in their hands, and the two meet a few meters out.
        public static WaterGlob LaunchToyShot(Kid shooter, Vector3 eye, Vector3 dir, ToyDef toy)
        {
            // Dye Raid: with the dye nozzle on, the water is your crew's color.
            bool dye = shooter != null && shooter.DyeLoaded;
            Color look = dye ? DyeLook(shooter.Team) : WaterLook;
            var glob = WaterGlob.TakeToyShot(eye, toy.WaterSize, look);   // reused from earlier shots when it can
            glob.Dye = dye;
            glob.Look = look;
            glob.Shooter = shooter;
            glob.Velocity = dir * toy.FlightSpeed;
            glob.Gravity = toy.FlightGravity;
            glob.SoakPerHit = toy.SoakPerHit;
            glob.Range = toy.Range;
            glob.FalloffStart = toy.FalloffStart;
            glob.Tail = toy.StreamSeconds;
            glob.Begin();
            glob.Launched();
            return glob;
        }

        /// A crew's dye, as flying water.
        public static Color DyeLook(Team t) { var c = TeamInfo.Color(t); return new Color(c.r, c.g, c.b, 0.85f); }

        /// Where a kid's toy is, compared to their eye. Water is drawn starting from here.
        public static Vector3 MuzzleOffset(Kid shooter)
        {
            if (shooter == null || shooter.Eye == null) return Vector3.zero;
            return shooter.IsPlayer
                ? shooter.Eye.right * 0.18f - shooter.Eye.up * 0.15f
                : shooter.Eye.right * 0.2f - shooter.Eye.up * 0.3f;
        }

        // ---- Instant toys (only when Tuning.AllWaterFlies is false) ----------
        public static void Instant(Kid shooter, Vector3 origin, Vector3 dir, ToyDef toy, bool drawStreak = true)
        {
            var c = Trace(origin, dir, toy.Range, shooter);
            Vector3 end = c.Hit ? c.Point : origin + dir * toy.Range;
            if (c.Zone != null) Soak(shooter, c.Zone, toy.SoakPerHit, Vector3.Distance(origin, end), toy.Range, toy.FalloffStart);
            else if (c.Thing != null) c.Thing.TakeSoak(toy.SoakPerHit, shooter);
            else if (c.Target != null) c.Target.Objective.TakeWater(toy.SoakPerHit, shooter, shooter != null && shooter.DyeLoaded, c.Target.Part);
            if (c.Hit) Splash(end, WaterColor, toy.Pellets > 1 ? 2 : 5, 2f, c.Normal);
            if (c.Hit && c.Zone == null && c.Thing == null) WetSpot.Add(end, c.Normal, 0.3f);

            // Draw a short-lived streak. For you, start it a bit to the right and below
            // the eye, where your toy is, so it doesn't cover the crosshair.
            if (drawStreak || Random.value < 0.4f)
            {
                DrawStreak(shooter, origin, dir, end);
                Net.Streak(shooter, origin, dir, end);   // online: draw it on your friends' screens too
            }
        }

        /// The quick line of water an instant toy draws.
        public static void DrawStreak(Kid shooter, Vector3 origin, Vector3 dir, Vector3 end)
        {
            Vector3 start = origin + dir * 0.5f;
            if (shooter != null && shooter.IsPlayer)
                start += shooter.Eye.right * 0.18f - shooter.Eye.up * 0.15f;
            Streak.Make(start, end);
        }

        // ---- Thrown things: balloons, stink bombs ----------------------------
        public static WaterGlob LaunchGlob(Kid shooter, Vector3 position, Vector3 velocity, float gravity, float soakPerHit,
            float range, float falloffStart, float splashRadius, float size)
        {
            var go = Shapes.Ball("Water", position, size, splashRadius > 0f ? new Color(0.35f, 0.6f, 1f) : WaterColor, null);
            var glob = go.AddComponent<WaterGlob>();
            glob.Shooter = shooter;
            glob.Velocity = velocity;
            glob.Gravity = gravity;
            glob.SoakPerHit = soakPerHit;
            glob.Range = range;
            glob.FalloffStart = falloffStart;
            glob.SplashRadius = splashRadius;
            return glob;
        }

        /// Soak every enemy within `radius` of a point (balloon bursts). Less soak at the edge.
        public static void AreaSoak(Kid shooter, Vector3 center, float radius, float soakCenter, float soakEdge)
        {
            var hitKids = new HashSet<Kid>();
            foreach (var k in Kid.All)
            {
                if (k.IsOut || hitKids.Contains(k)) continue;
                if (shooter != null && k.Team == shooter.Team) continue;
                Vector3 chest = k.transform.position + Vector3.up * 1f;
                float d = Vector3.Distance(center, chest);
                if (d > radius) continue;
                // Walls protect you from a burst on the other side.
                if (Physics.Linecast(center + Vector3.up * 0.2f, chest, Shapes.ShotMask, QueryTriggerInteraction.Ignore)) continue;
                hitKids.Add(k);
                float amount = Mathf.Lerp(soakCenter, soakEdge, d / radius);
                k.TakeSoak(amount, shooter, center);
                Hud.HitMarkerFor(shooter, false, amount, chest, k.IsOut);
            }
            // Hero gadgets caught in the burst.
            foreach (var t in Soakable.All.ToArray())
            {
                if (t == null || (shooter != null && t.Team == shooter.Team)) continue;
                float d = Vector3.Distance(center, t.transform.position + Vector3.up * 0.5f);
                if (d <= radius + 0.5f) t.TakeSoak(Mathf.Lerp(soakCenter, soakEdge, Mathf.Clamp01(d / radius)), shooter);
            }
        }

        /// A burst of droplets (pure decoration). They spray away from the surface that was
        /// hit: `normal` is the way that surface faces (leave it out for "straight up").
        public static void Splash(Vector3 at, Color color, int drops, float power, Vector3 normal = default(Vector3))
        {
            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            Net.Splash(at, color, drops, power, normal);   // online: splash on your friends' screens too
            var mat = Shapes.WaterMat(new Color(color.r, color.g, color.b, 0.8f));
            for (int i = 0; i < drops; i++)
            {
                Vector3 v = (Random.insideUnitSphere * 0.9f + normal * 0.8f + Vector3.up * 0.4f) * power * Random.Range(0.45f, 1f);
                Drop(at + normal * 0.03f, v, Random.Range(0.04f, 0.11f), mat, Random.Range(0.4f, 0.7f));
            }
        }

        /// One loose drop of water, on this computer only.
        /// (Drops are reused from a pool, not made and thrown away: hundreds a second would
        /// make the game stutter, worst of all on consoles.)
        public static Droplet Drop(Vector3 at, Vector3 velocity, float size, Material mat = null, float life = 0.5f)
        {
            var drop = Droplet.Take(at, size, mat != null ? mat : Shapes.WaterMat(WaterLook));
            drop.Velocity = velocity;
            drop.Life = life;
            drop.Lands = false;
            drop.Restart();
            return drop;
        }

        /// A drip falling off a wet kid. It leaves a small wet dot where it lands.
        public static void Drip(Vector3 from)
        {
            RaycastHit ground;
            if (!Physics.Raycast(from, Vector3.down, out ground, 6f, Shapes.ShotMask, QueryTriggerInteraction.Ignore)) return;
            var drop = Drop(from, Vector3.zero, Random.Range(0.035f, 0.06f), null, 2f);
            drop.LandAt = ground.point;
            drop.LandNormal = ground.normal;
            drop.Lands = true;
        }
    }

    /// A flying blob of water. A toy's shot has a stream trailing behind it (Tail > 0);
    /// a water balloon or stink bomb is just the blob. It follows a smooth curve:
    /// forward at its starting speed, pulled down by gravity.
    public class WaterGlob : MonoBehaviour
    {
        public Kid Shooter;
        public Vector3 Velocity;   // set this before it starts flying; after that it's kept up to date
        public float Gravity;
        public float SoakPerHit;
        public float Range;
        public float FalloffStart;
        public float SplashRadius; // > 0 means it's a balloon that bursts in an area
        public float Tail;         // seconds of stream trailing behind it. 0 = just a blob.
        public System.Action<Vector3> OnBurst;  // extra effects where it lands (hot sauce, stink bombs)
        public bool Dye;                        // Dye Raid: crew-colored dye, not clear water
        public Color Look = WaterShots.WaterLook;   // the color it's drawn in

        /// Online, on a computer that joined a game: this blob is only a picture of one the
        /// host is flying for real. It flies the same way but never soaks anyone.
        public bool PictureOnly;

        // ---- Reusing toy shots (a hose fires 10+ a second; making and throwing away that
        // many objects stutters the game, worst on consoles) ----------------------------
        static readonly Stack<WaterGlob> spare = new Stack<WaterGlob>();
        const int MaxSpare = 200;
        bool pooled, launched;

        /// A toy shot: an old one from the spare pile, or a new one.
        public static WaterGlob TakeToyShot(Vector3 at, float size, Color look)
        {
            while (spare.Count > 0)
            {
                var g = spare.Pop();
                if (g == null) continue;   // destroyed with the map
                g.transform.SetPositionAndRotation(at, Quaternion.identity);
                g.transform.localScale = Vector3.one * size;
                var r = g.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = Shapes.WaterMat(look); r.enabled = true; }
                g.gameObject.SetActive(true);
                return g;
            }
            var glob = Shapes.Blob("Water", at, size, Shapes.WaterMat(look)).AddComponent<WaterGlob>();
            glob.pooled = true;
            return glob;
        }

        /// Put a used shot back on the spare pile, as good as new.
        void Release()
        {
            if (!pooled || spare.Count >= MaxSpare) { Destroy(gameObject); return; }
            begun = launched = false;
            age = traveled = 0f; endAge = -1f;
            Shooter = null; OnBurst = null; PictureOnly = false; Dye = false; SplashRadius = 0f;
            Look = WaterShots.WaterLook;
            if (line != null) line.enabled = false;
            gameObject.SetActive(false);
            spare.Push(this);
        }

        const int TailPoints = 8;
        const float MergeMeters = 6f;   // how far out the drawn water lines up with the crosshair

        bool begun;
        Vector3 start, startVelocity, muzzle;
        float speed, size;
        float age;
        float endAge = -1f;    // when it landed (the stream behind it keeps arriving for a moment)
        float traveled;
        Renderer head;
        LineRenderer line;

        /// Where it started and how fast (what online friends need to draw the same blob).
        public Vector3 StartPosition { get { return begun ? start : transform.position; } }
        public Vector3 StartVelocity { get { return begun ? startVelocity : Velocity; } }
        public float Size { get { return begun ? size : transform.localScale.x; } }

        /// Lock in where it starts and get it ready to draw. Called right away for toy
        /// shots; thrown things call it on their first frame (after their color is set).
        public void Begin()
        {
            if (begun) return;
            begun = true;
            start = transform.position;
            startVelocity = Velocity;
            speed = Mathf.Max(0.01f, Velocity.magnitude);
            size = transform.localScale.x;
            head = GetComponent<Renderer>();
            if (Tail > 0f)
            {
                muzzle = WaterShots.MuzzleOffset(Shooter);
                if (line == null)
                {
                    var go = new GameObject("Stream");
                    go.transform.SetParent(transform, false);
                    line = go.AddComponent<LineRenderer>();
                }
                line.useWorldSpace = true;
                line.positionCount = TailPoints;
                line.numCapVertices = 3;
                line.sharedMaterial = Shapes.LineMat();
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                var c = Look;
                line.startColor = new Color(c.r, c.g, c.b, 0.3f);   // the old end of the stream is fainter
                line.endColor = new Color(c.r, c.g, c.b, 0.85f);
                Draw();
            }
        }

        void Start() { Launched(); }

        /// Its first moment in flight: the sound, and telling online friends about it. Toy
        /// shots call this as they are fired (a reused one gets no second Start); thrown
        /// things wait for Start, so their final color is known (hot sauce, stink bombs).
        public void Launched()
        {
            if (launched) return;
            launched = true;
            Begin();
            if (Tail > 0f) GameAudio.ToyFired(Shooter, start);   // every computer hears the toy
            if (!PictureOnly) Net.Glob(this);
        }

        /// Where the water is after flying for `t` seconds.
        Vector3 At(float t) { return start + startVelocity * t + Vector3.down * (0.5f * Gravity * t * t); }

        /// The same spot, nudged toward the toy in the shooter's hands while it is still close.
        Vector3 Shown(float t)
        {
            if (Tail <= 0f) return At(t);
            float near = 1f - Mathf.SmoothStep(0f, 1f, speed * t / MergeMeters);
            return At(t) + muzzle * near;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (endAge >= 0f)
            {
                // Already landed: let the rest of the stream finish arriving, then go.
                age += dt;
                if (age - Tail > endAge) Release();
                else Draw();
                return;
            }

            Vector3 from = At(age);
            float newAge = age + dt;
            Vector3 to = At(newAge);
            Vector3 step = to - from;
            float len = step.magnitude;
            if (len > 0.0001f)
            {
                var c = WaterShots.Trace(from, step / len, len, Shooter);
                if (c.Hit)
                {
                    float part = Vector3.Distance(from, c.Point) / len;
                    traveled += len * part;
                    age += dt * part;
                    Land(c);
                    return;
                }
            }
            age = newAge;
            traveled += len;
            Velocity = startVelocity + Vector3.down * (Gravity * age);

            if (traveled > Range || age > 4f || to.y < -5f)
            {
                // Out of puff: the water has broken up into mist and does nothing.
                if (!PictureOnly && OnBurst != null) OnBurst(to);
                if (Tail > 0f)
                    for (int i = 0; i < 3; i++)
                        WaterShots.Drop(to, Velocity * 0.25f + Random.insideUnitSphere * 1.5f, Random.Range(0.03f, 0.06f), null, 0.35f);
                Finish();
                return;
            }

            // Past the falloff distance a stream starts shedding drops.
            if (Tail > 0f && traveled > FalloffStart && Random.value < dt * 14f)
                WaterShots.Drop(Shown(age) + Random.insideUnitSphere * 0.08f, Velocity * 0.5f + Random.insideUnitSphere, Random.Range(0.03f, 0.06f), null, 0.3f);

            Draw();
        }

        void Land(WaterShots.Contact c)
        {
            bool world = c.Zone == null && c.Thing == null && c.Target == null;   // a wall, the ground, a car...
            if (world && SplashRadius > 0f) WetSpot.Add(c.Point, c.Normal, 2.6f);
            else if (world && Tail > 0f) WetSpot.Add(c.Point, c.Normal, 0.16f + size * 2.2f);

            if (!PictureOnly)
            {
                if (OnBurst != null) OnBurst(c.Point);
                if (SplashRadius > 0f)
                {
                    WaterShots.AreaSoak(Shooter, c.Point, SplashRadius, 45f, 20f);
                    WaterShots.Splash(c.Point, WaterShots.WaterColor, 22, 4.5f, c.Normal);
                }
                else
                {
                    if (c.Zone != null && SoakPerHit > 0f) WaterShots.Soak(Shooter, c.Zone, SoakPerHit, traveled, Range, FalloffStart, Dye);
                    else if (c.Thing != null && SoakPerHit > 0f) c.Thing.TakeSoak(SoakPerHit, Shooter);
                    else if (c.Target != null && SoakPerHit > 0f)
                        c.Target.Objective.TakeWater(SoakPerHit * WaterShots.DistanceFactor(traveled, Range, FalloffStart), Shooter, Dye, c.Target.Part);
                    // Fast water splashes harder.
                    WaterShots.Splash(c.Point, Dye ? new Color(Look.r, Look.g, Look.b, 1f) : WaterShots.WaterColor, size > 0.15f ? 7 : 4, Mathf.Clamp(speed * 0.045f, 1.4f, 4f), c.Normal);
                }
            }
            Finish();
        }

        void Finish()
        {
            if (Tail <= 0f) { Release(); return; }
            endAge = age;
            Draw();
        }

        void Draw()
        {
            float headAge = endAge >= 0f ? endAge : age;
            transform.position = Shown(headAge);
            if (Tail <= 0f) return;

            // The blob at the front stretches out along the way it is flying.
            Vector3 v = startVelocity + Vector3.down * (Gravity * headAge);
            if (v.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(v);
            transform.localScale = new Vector3(size, size, size * (1f + Mathf.Min(v.magnitude * 0.03f, 2.5f)));
            if (head != null) head.enabled = endAge < 0f && speed * age > 0.6f;

            // The stream behind it: the path it just flew, drawn as a curved line.
            // (Not the first half meter: that would be inside the shooter's face.)
            float tailAge = Mathf.Max(0.5f / speed, age - Tail);
            if (tailAge >= headAge) { line.enabled = false; return; }
            line.enabled = true;
            float thin = traveled > FalloffStart ? 0.6f : 1f;
            line.startWidth = size * 0.4f * thin;
            line.endWidth = size * 0.9f * thin;
            for (int i = 0; i < TailPoints; i++)
                line.SetPosition(i, Shown(Mathf.Lerp(tailAge, headAge, i / (TailPoints - 1f))));
        }
    }

    /// A single decorative droplet that flies, falls and shrinks away.
    public class Droplet : MonoBehaviour
    {
        public Vector3 Velocity;
        public float Life = 0.5f;
        public bool Lands;          // a drip: it falls until it reaches LandAt and leaves a wet dot
        public Vector3 LandAt, LandNormal;
        float left = -1f;
        Vector3 startScale;
        Renderer rend;

        static readonly Stack<Droplet> spare = new Stack<Droplet>();
        const int MaxSpare = 400;

        /// A drop from the pool (or a new one if the pool is empty).
        public static Droplet Take(Vector3 at, float size, Material mat)
        {
            Droplet d = null;
            while (spare.Count > 0 && d == null) d = spare.Pop();   // (skip any destroyed with their map)
            if (d == null)
            {
                var go = Shapes.Blob("Drop", at, size, mat);
                d = go.AddComponent<Droplet>();
                d.rend = go.GetComponent<Renderer>();
            }
            else
            {
                d.transform.position = at;
                d.transform.localScale = Vector3.one * size;
                d.gameObject.SetActive(true);
            }
            if (d.rend != null && d.rend.sharedMaterial != mat) d.rend.sharedMaterial = mat;
            return d;
        }

        public void Restart() { startScale = transform.localScale; left = Life; }

        void Release()
        {
            if (spare.Count >= MaxSpare) { Destroy(gameObject); return; }
            gameObject.SetActive(false);
            spare.Push(this);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            left -= dt;
            if (left <= 0f) { Release(); return; }
            Velocity += Vector3.down * 12f * dt;
            transform.position += Velocity * dt;
            if (Lands)
            {
                if (transform.position.y <= LandAt.y)
                {
                    WetSpot.Add(LandAt, LandNormal, 0.11f);
                    Release();
                }
                return;
            }
            transform.localScale = startScale * Mathf.Clamp01(left / Life * 1.5f);
        }
    }

    /// A wet patch where water landed. It dries up over a few seconds. More water on the
    /// same spot makes it bigger (a puddle) and wet again. On a wall, it runs down.
    public class WetSpot : MonoBehaviour
    {
        static readonly List<WetSpot> all = new List<WetSpot>();
        static readonly Color look = new Color(0.04f, 0.09f, 0.2f, 0.5f);
        static MaterialPropertyBlock block;

        Vector3 at, normal, down;
        float size, wet, run;
        bool onWall;
        Renderer rend;

        public static void Add(Vector3 point, Vector3 surfaceNormal, float size)
        {
            if (Tuning.MaxWetSpots <= 0) return;
            if (surfaceNormal.sqrMagnitude < 0.01f) surfaceNormal = Vector3.up;
            surfaceNormal.Normalize();

            // Landed on (or right next to) a patch that is already there? Grow that one.
            WetSpot oldest = null;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var s = all[i];
                if (s == null) { all.RemoveAt(i); continue; }
                if (oldest == null || s.wet < oldest.wet) oldest = s;
                if (Vector3.Dot(s.normal, surfaceNormal) < 0.9f) continue;
                if ((s.at - point).sqrMagnitude > Mathf.Pow(Mathf.Max(0.22f, s.size * 0.45f), 2f)) continue;
                s.size = Mathf.Min(Mathf.Max(Tuning.WetSpotMaxSize, size), Mathf.Sqrt(s.size * s.size + size * size * 0.6f));
                s.at = Vector3.Lerp(s.at, point, 0.15f);
                s.wet = 1f;
                s.Place();
                return;
            }

            WetSpot spot;
            if (all.Count >= Tuning.MaxWetSpots && oldest != null) spot = oldest;   // too many: reuse the driest one
            else
            {
                var go = Shapes.Disc("Wet Spot", point, Shapes.WaterMat(look));
                spot = go.AddComponent<WetSpot>();
                spot.rend = go.GetComponent<Renderer>();
                all.Add(spot);
            }
            spot.at = point;
            spot.normal = surfaceNormal;
            spot.size = size;
            spot.wet = 1f;
            spot.run = 0f;
            spot.onWall = Mathf.Abs(surfaceNormal.y) < 0.5f;
            spot.down = Vector3.ProjectOnPlane(Vector3.down, surfaceNormal).normalized;
            spot.Place();
        }

        void Update()
        {
            wet -= Time.deltaTime / Mathf.Max(0.5f, Tuning.WetSpotSeconds);
            if (wet <= 0f) { all.Remove(this); Destroy(gameObject); return; }
            if (onWall && wet > 0.5f) run = Mathf.Min(run + Time.deltaTime * 0.35f, Mathf.Min(0.6f, size * 1.5f));   // runs down the wall
            Place();
        }

        void Place()
        {
            float across = size * (0.7f + 0.3f * wet) * Mathf.SmoothStep(0f, 1f, wet * 5f);   // the last bit shrinks away
            // Lift it a hair off the surface (each one a slightly different hair) so patches don't flicker.
            float lift = 0.012f + (GetInstanceID() & 7) * 0.0006f;
            if (onWall && down.sqrMagnitude > 0.5f)
            {
                transform.rotation = Quaternion.LookRotation(down, normal);
                transform.position = at + normal * lift + down * (run * 0.5f);
                transform.localScale = new Vector3(across, 0.002f, across + run);
            }
            else
            {
                transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
                transform.position = at + normal * lift;
                transform.localScale = new Vector3(across, 0.002f, across);
            }
            if (block == null) block = new MaterialPropertyBlock();
            float a = look.a * Mathf.SmoothStep(0f, 1f, wet * 2.5f);
            // (The color is multiplied by how see-through it is: that's how this kind of material fades.)
            block.SetColor("_Color", new Color(look.r, look.g, look.b, a));
            rend.SetPropertyBlock(block);
        }
    }

    /// The quick streak an instant toy draws.
    public class Streak : MonoBehaviour
    {
        float life = 0.07f;

        public static void Make(Vector3 from, Vector3 to)
        {
            var go = new GameObject("Streak");
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startWidth = 0.05f;
            line.endWidth = 0.09f;
            line.sharedMaterial = Shapes.Mat(WaterShots.WaterColor);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<Streak>();
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f) Destroy(gameObject);
        }
    }
}
