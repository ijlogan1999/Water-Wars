// GameAudio.cs
// ---------------------------------------------------------------------------
// Sounds you can play by: every toy makes its own noise where it is fired,
// running kids make footsteps, reloading gurgles, and getting hit splashes.
// Everyone hears these from where they happen (left/right, near/far), so you
// can hear a fight around the corner or a kid running up behind you.
//
// Walking (Shift) and crouching are silent, like the genre: that's how you
// sneak.
//
// Bots hear too: a noise lets a bot notice an enemy it isn't facing
// (BotBrain.LookForEnemies asks GameAudio.HeardBy).
//
// All the sounds are made in code for now. To use a real recording instead,
// put a sound file in Assets/WaterWars/Resources/Sounds/ named after the sound
// (for example "Toy Garden Hose Nozzle", "Step Grass", "Reload", "Splash On You")
// and it is used instead, with no code change.
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using UnityEngine;

namespace WaterWars
{
    public enum Surface { Grass, Hard, Wood }

    public static class GameAudio
    {
        // ---- How loud things are and how far they carry ---------------------
        const float ToyHearMeters = 45f;      // a toy firing carries this far
        const float StepHearMeters = 22f;     // a running kid's footsteps
        const float ReloadHearMeters = 12f;
        const float StepEveryMeters = 2.1f;   // distance between footsteps when running

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static Transform poolRoot;

        // What bots can hear: the last noise each kid made.
        struct Noise { public float Time; public float Radius; public Vector3 At; }
        static readonly Dictionary<Kid, Noise> lastNoise = new Dictionary<Kid, Noise>();
        static readonly Dictionary<Kid, float> lastToySound = new Dictionary<Kid, float>();

        // =====================================================================
        // What the game calls
        // =====================================================================

        /// A toy fired. Called for every shot of water that flies (on every computer, so
        /// friends online hear it too). Spray toys fire many drops at once: one sound only.
        public static void ToyFired(Kid shooter, Vector3 at)
        {
            if (shooter == null) return;
            float last;
            if (lastToySound.TryGetValue(shooter, out last) && Time.time - last < 0.045f) return;
            lastToySound[shooter] = Time.time;
            var def = shooter.Current != null ? shooter.Current.Def : null;
            if (def == null) return;
            MakeNoise(shooter, at, ToyHearMeters);
            float volume = def.Category == "Sniper" ? 1f : def.Category == "Heavy" ? 0.55f : def.ShotsPerSecond > 5f ? 0.5f : 0.75f;
            Play("Toy " + def.Name, () => MakeToyClip(def), at, volume, ToyHearMeters, shooter.IsPlayer, Random.Range(0.94f, 1.06f));
        }

        /// One footstep of a running kid.
        public static void Step(Kid kid, Surface surface)
        {
            Vector3 at = kid.transform.position;
            MakeNoise(kid, at, StepHearMeters);
            string name = "Step " + surface;
            Play(name, () => MakeStepClip(surface), at, kid.IsPlayer ? 0.18f : 0.7f, StepHearMeters, kid.IsPlayer, Random.Range(0.85f, 1.15f));
        }

        /// A kid started reloading (glug glug).
        public static void Reload(Kid kid)
        {
            MakeNoise(kid, kid.transform.position, ReloadHearMeters);
            Play("Reload", () => Hud.MakeTone("Reload", 0.45f, 260f, 520f, 0.25f, 11f), kid.transform.position + Vector3.up,
                 kid.IsPlayer ? 0.35f : 0.6f, ReloadHearMeters, kid.IsPlayer, 1f);
        }

        /// YOU got splashed: a wet slap, louder for big hits. (Only on your own computer.)
        public static void HitOnYou(float amount, bool soakedOut)
        {
            Play(soakedOut ? "Soaked Out" : "Splash On You",
                 () => soakedOut ? Hud.MakeTone("Soaked Out", 0.7f, 500f, 120f, 0.7f) : Hud.MakeTone("Splash On You", 0.16f, 700f, 180f, 0.9f),
                 Vector3.zero, Mathf.Clamp(0.35f + amount / 60f, 0.35f, 1f), 0f, true, Random.Range(0.9f, 1.1f));
        }

        /// Water landing on something nearby (a quiet splat).
        public static void Splat(Vector3 at, float volume)
        {
            Play("Splat", () => Hud.MakeTone("Splat", 0.08f, 500f, 150f, 0.95f), at, volume, 18f, false, Random.Range(0.8f, 1.2f));
        }

        /// Bots: did this listener hear `other` in the last moment?
        public static bool HeardBy(Kid other, Vector3 listener)
        {
            Noise n;
            if (!lastNoise.TryGetValue(other, out n)) return false;
            if (Time.time - n.Time > 0.5f) return false;
            return (n.At - listener).sqrMagnitude < n.Radius * n.Radius;
        }

        /// Where a kid last made a noise (for bots turning toward a sound).
        public static bool LastNoiseOf(Kid other, out Vector3 at, float within)
        {
            Noise n;
            at = Vector3.zero;
            if (!lastNoise.TryGetValue(other, out n) || Time.time - n.Time > within) return false;
            at = n.At;
            return true;
        }

        static void MakeNoise(Kid k, Vector3 at, float radius)
        {
            lastNoise[k] = new Noise { Time = Time.time, Radius = radius, At = at };
        }

        // =====================================================================
        // Footsteps: Kid.Update calls this every frame for every kid.
        // =====================================================================
        public class StepTracker
        {
            Vector3 last;
            float walked;
            bool started;

            public void Tick(Kid kid)
            {
                Vector3 p = kid.transform.position;
                if (!started) { last = p; started = true; return; }
                Vector3 d = p - last;
                last = p;
                float dt = Mathf.Max(Time.deltaTime, 0.0001f);
                float flat = new Vector2(d.x, d.z).magnitude;
                // Only running makes noise. Walking, crouching, being on the curb: silent.
                if (!kid.Alive || kid.Crouching || flat / dt < Tuning.WalkSpeed + 0.6f || flat > 3f) { walked = Mathf.Min(walked, StepEveryMeters * 0.5f); return; }
                if (Mathf.Abs(d.y) > 0.25f) return;   // in the air
                walked += flat;
                if (walked < StepEveryMeters) return;
                walked = 0f;
                Step(kid, SurfaceUnder(p));
            }
        }

        static readonly RaycastHit[] down = new RaycastHit[4];
        public static Surface SurfaceUnder(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.5f, Vector3.down, down, 1.5f, Shapes.WalkMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            string name = null;
            for (int i = 0; i < n; i++)
                if (down[i].distance < best) { best = down[i].distance; name = down[i].collider.name; }
            if (name == null) return Surface.Grass;
            if (Has(name, "Deck", "Wood", "Porch", "Bridge", "Fort", "Crate", "Pallet", "Dock", "Tree House", "Treehouse", "Stage")) return Surface.Wood;
            if (Has(name, "Street", "Road", "Sidewalk", "Drive", "Court", "Concrete", "Asphalt", "Path", "Lot", "Patio", "Garage", "Floor")) return Surface.Hard;
            return Surface.Grass;
        }

        static bool Has(string name, params string[] words)
        {
            foreach (var w in words) if (name.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // =====================================================================
        // Playing a sound
        // =====================================================================
        static void Play(string name, System.Func<AudioClip> make, Vector3 at, float volume, float hearMeters, bool flat, float pitch)
        {
            var clip = Clip(name, make);
            if (clip == null) return;
            var src = FreeSource();
            if (src == null) return;
            src.transform.position = at;
            src.spatialBlend = flat ? 0f : 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 2f;
            src.maxDistance = Mathf.Max(3f, hearMeters);
            src.dopplerLevel = 0f;
            src.pitch = pitch;
            src.volume = volume;
            src.clip = clip;
            src.Play();
        }

        static AudioClip Clip(string name, System.Func<AudioClip> make)
        {
            AudioClip c;
            if (clips.TryGetValue(name, out c) && c != null) return c;
            c = Resources.Load<AudioClip>("Sounds/" + name);   // a real recording, if one has been added
            if (c == null) c = make();
            clips[name] = c;
            return c;
        }

        /// Reuse a small set of speakers instead of making a new one per sound.
        static AudioSource FreeSource()
        {
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                if (pool[i] == null) { pool.RemoveAt(i); continue; }
                if (!pool[i].isPlaying) return pool[i];
            }
            if (pool.Count >= 48) return null;   // too many at once: skip the quietest idea of a sound
            if (poolRoot == null) poolRoot = new GameObject("Sounds").transform;
            var go = new GameObject("Sound");
            go.transform.SetParent(poolRoot, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            pool.Add(src);
            return src;
        }

        // =====================================================================
        // Sounds made in code
        // =====================================================================
        /// Each kind of toy sounds different: pistols click-hiss, motor toys buzz, pump
        /// toys "pshh", buckets and cans slosh, snipers thunk, the hose rushes.
        static AudioClip MakeToyClip(ToyDef def)
        {
            switch (def.Category)
            {
                case "Sniper": return Hud.MakeTone("Toy " + def.Name, 0.32f, 240f, 70f, 0.55f);
                case "Shotgun": return Hud.MakeTone("Toy " + def.Name, 0.28f, 420f, 160f, 0.92f);
                case "Heavy": return Hud.MakeTone("Toy " + def.Name, 0.11f, 900f, 700f, 0.97f);
                case "SMG": return def.HoldToFire ? Hud.MakeTone("Toy " + def.Name, 0.08f, 180f, 150f, 0.5f, 40f)
                                                  : Hud.MakeTone("Toy " + def.Name, 0.1f, 1300f, 600f, 0.8f);
                case "Rifle": return Hud.MakeTone("Toy " + def.Name, 0.12f, 1600f + def.Cost * 10f, 700f, 0.82f);
                default:
                    if (def.Pellets > 1) return Hud.MakeTone("Toy " + def.Name, 0.12f, 2600f, 1800f, 0.97f);   // spray bottle mist
                    return Hud.MakeTone("Toy " + def.Name, 0.09f, 2200f + def.SoakPerHit * 10f, 900f, 0.8f);
            }
        }

        static AudioClip MakeStepClip(Surface s)
        {
            switch (s)
            {
                case Surface.Hard: return Hud.MakeTone("Step Hard", 0.06f, 260f, 120f, 0.6f);
                case Surface.Wood: return Hud.MakeTone("Step Wood", 0.09f, 180f, 110f, 0.35f);
                default: return Hud.MakeTone("Step Grass", 0.08f, 900f, 400f, 0.97f);
            }
        }
    }
}
