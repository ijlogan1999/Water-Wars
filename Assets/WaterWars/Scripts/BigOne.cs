// BigOne.cs
// ---------------------------------------------------------------------------
// The Big One: a giant, overfilled water balloon. One attacker carries it on
// their back. If that kid gets Soaked, it drops on the ground and any attacker
// can grab it by walking over it (or press G to drop it for a teammate).
//
// Planting (attackers): stand inside site A or B and hold E for 4 seconds.
// Then a 40-second fuse starts and the balloon slowly swells up.
// Disarming (defenders): stand next to it and hold E for 7 seconds. Once you
// pass the halfway checkpoint (3.5 s), letting go doesn't lose that progress.
//
// FLAG RUSH: the Big One is the flag (for now it looks like a plain flag on a
// pole, for testing; it can be rethemed later). It starts each round sitting on a stand
// in the middle of the map (OnStand). Hold E next to it for 6 seconds to grab
// it; your crew attacks. Plant it in the other crew's zone (hold E for 7
// seconds) and your crew wins the round right away: no fuse, no disarm. Only attackers can
// pick it up after it is dropped.
//
// The RoundManager decides who is holding E and calls the methods here.
// ---------------------------------------------------------------------------

using UnityEngine;

namespace WaterWars
{
    public enum BigOneState { Carried, Dropped, Planted, Burst, Disarmed, OnStand }

    public class BigOne : MonoBehaviour
    {
        public BigOneState State { get; private set; }
        public Kid Carrier { get; private set; }
        public Site PlantedAt { get; private set; }
        public float FuseLeft { get; private set; }
        public float DisarmProgress;   // seconds of disarming done
        public Vector3 Position { get { return Carrier != null ? Carrier.transform.position : transform.position; } }

        Transform balloon;
        Transform launcher;
        Transform flag;       // Flag Rush: a plain flag on a pole instead of the balloon
        bool flagLook;
        float wobble;

        public static BigOne Create(Transform parent)
        {
            var go = new GameObject("The Big One");
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<BigOne>();
            b.balloon = Shapes.Ball("Balloon", Vector3.zero, 1f, new Color(0.2f, 0.45f, 1f), go.transform).transform;
            // The "launcher" stand you hook it onto when planting.
            b.launcher = Shapes.Box("Launcher", Vector3.zero, new Vector3(1.2f, 0.5f, 1.2f), new Color(0.85f, 0.85f, 0.2f), go.transform, false).transform;
            b.launcher.gameObject.SetActive(false);
            // A plain flag on a pole (Flag Rush). Its pivot is the bottom of the pole.
            b.flag = new GameObject("Flag").transform;
            b.flag.SetParent(go.transform, false);
            Shapes.Box("Flag Pole", new Vector3(0f, 1.2f, 0f), new Vector3(0.08f, 2.4f, 0.08f), new Color(0.75f, 0.75f, 0.78f), b.flag, false);
            Shapes.Box("Flag Cloth", new Vector3(0.47f, 2.05f, 0f), new Vector3(0.9f, 0.6f, 0.04f), new Color(1f, 0.85f, 0.1f), b.flag, false);
            b.flag.gameObject.SetActive(false);
            return b;
        }

        public void GiveTo(Kid kid)
        {
            State = BigOneState.Carried;
            Carrier = kid;
            PlantedAt = null;
            DisarmProgress = 0f;
            launcher.gameObject.SetActive(false);
            balloon.gameObject.SetActive(true);
            transform.SetParent(kid.BackSlot, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            balloon.localPosition = Vector3.zero;
            balloon.localScale = Vector3.one * 0.55f;
            // Don't block your own view with the balloon on your back.
            var r = balloon.GetComponent<Renderer>();
            r.shadowCastingMode = kid.IsPlayer ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            ApplyFlagLook();
        }

        /// Flag Rush: show a flag on a pole instead of the balloon, placed for the current state.
        void ApplyFlagLook()
        {
            if (!flagLook) { flag.gameObject.SetActive(false); return; }
            balloon.gameObject.SetActive(false);
            flag.gameObject.SetActive(State != BigOneState.Burst);
            flag.localRotation = Quaternion.identity;
            flag.localScale = Vector3.one;
            if (State == BigOneState.Carried) { flag.localPosition = Vector3.down * 0.7f; flag.localScale = Vector3.one * 0.8f; }  // sticking up from the carrier's back
            else if (State == BigOneState.OnStand || State == BigOneState.Planted) flag.localPosition = Vector3.up * 0.5f;     // on the stand
            else flag.localPosition = Vector3.zero;                                                                          // stuck in the ground where it fell
            // Don't block your own view with the flag on your back.
            var mode = State == BigOneState.Carried && Carrier != null && Carrier.IsPlayer
                ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (var r in flag.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = mode;
        }

        /// Flag Rush: put it back on its stand in the middle of the map (start of each round).
        public void PlaceOnStand(Vector3 at)
        {
            State = BigOneState.OnStand;
            Carrier = null;
            PlantedAt = null;
            DisarmProgress = 0f;
            transform.SetParent(null, true);
            transform.position = at;
            transform.rotation = Quaternion.identity;
            launcher.gameObject.SetActive(true);          // the stand
            launcher.localPosition = Vector3.up * 0.25f;
            balloon.gameObject.SetActive(true);
            balloon.localPosition = Vector3.up * 1.1f;
            balloon.localScale = Vector3.one * 1f;
            balloon.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            flagLook = true;    // only Flag Rush puts it on a stand, so from now on it's a flag
            ApplyFlagLook();
        }

        void Update()
        {
            // Bob gently on the stand so it is easy to spot from across the park.
            if (State != BigOneState.OnStand) return;
            wobble += Time.deltaTime * 2f;
            if (flagLook) flag.localRotation = Quaternion.Euler(0f, Mathf.Sin(wobble) * 20f, 0f);   // flutter
            else balloon.localPosition = Vector3.up * (1.1f + Mathf.Sin(wobble) * 0.08f);
        }

        public void Drop(Vector3 at)
        {
            State = BigOneState.Dropped;
            Carrier = null;
            transform.SetParent(null, true);
            // Drop it on the ground under the kid.
            RaycastHit hit;
            if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out hit, 10f, Shapes.ShotMask, QueryTriggerInteraction.Ignore))
                at = hit.point;
            transform.position = at;
            transform.rotation = Quaternion.identity;
            balloon.localPosition = Vector3.up * 0.4f;
            balloon.localScale = Vector3.one * 0.8f;
            balloon.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            ApplyFlagLook();
        }

        public void Plant(Site site, Vector3 at)
        {
            Drop(at);
            State = BigOneState.Planted;
            PlantedAt = site;
            FuseLeft = Tuning.FuseSeconds;
            DisarmProgress = 0f;
            launcher.gameObject.SetActive(true);
            launcher.localPosition = Vector3.up * 0.25f;
            balloon.localPosition = Vector3.up * 1.1f;
            ApplyFlagLook();
        }

        /// Online, on a computer that joined: the host says where the flag / Big One is and
        /// what state it is in. Do the same thing here so it looks the same.
        public void NetApply(BigOneState state, Kid carrier, Vector3 at, Site site, float fuse, float disarm)
        {
            if (state != State || carrier != Carrier)
            {
                switch (state)
                {
                    case BigOneState.Carried: if (carrier != null) GiveTo(carrier); break;
                    case BigOneState.OnStand: PlaceOnStand(at); break;
                    case BigOneState.Dropped: Drop(at); break;
                    case BigOneState.Planted: Plant(site, at); break;
                    case BigOneState.Burst: MarkBurst(); break;
                    case BigOneState.Disarmed: MarkDisarmed(); break;
                }
                State = state;
            }
            if (State != BigOneState.Carried) transform.position = at;
            DisarmProgress = disarm;
            if (State == BigOneState.Planted)
            {
                float dt = Mathf.Max(0f, FuseLeft - fuse);   // swell up by however much the fuse burned
                FuseLeft = fuse + dt;
                if (!flagLook) TickFuse(dt);
            }
            FuseLeft = fuse;
        }

        /// Call when "who is you" changes, so the thing on your own back doesn't block your view.
        public void RefreshLook()
        {
            if (State == BigOneState.Carried && Carrier != null) GiveTo(Carrier);
        }

        public void MarkBurst() { State = BigOneState.Burst; balloon.gameObject.SetActive(false); ApplyFlagLook(); }
        public void MarkDisarmed() { State = BigOneState.Disarmed; balloon.localScale = Vector3.one * 0.6f; }

        /// Counts the fuse down. Returns true the moment it bursts.
        public bool TickFuse(float dt)
        {
            if (State != BigOneState.Planted) return false;
            FuseLeft -= dt;
            // Swell up and wobble faster as the fuse runs out.
            float t = 1f - Mathf.Clamp01(FuseLeft / Tuning.FuseSeconds);
            wobble += dt * Mathf.Lerp(2f, 14f, t);
            float s = Mathf.Lerp(1.2f, 2.4f, t) * (1f + Mathf.Sin(wobble) * 0.04f);
            balloon.localScale = new Vector3(s, s * 1.1f, s);
            balloon.localPosition = Vector3.up * (0.5f + s * 0.55f);
            return FuseLeft <= 0f;
        }
    }
}
