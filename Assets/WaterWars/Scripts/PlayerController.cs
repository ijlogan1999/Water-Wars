// PlayerController.cs
// ---------------------------------------------------------------------------
// Turns your mouse and keyboard into actions for your Kid, and sets up the
// first-person camera and the toy you see in your hands.
//
// Controls:
//   Mouse        look around          Left click   squirt
//   W A S D      move                 R            reload
//   Space        jump                 1 / 2        Soaker / Squirt Pistol
//   Ctrl or C    crouch (steadier)    Q            hero ability
//   X            hero ultimate        F            throw a water balloon
//   V            hero action (the Bully's shove, the Twins' switch)
//   Right click  scope in, or your hero sidearm's extra (refill, nozzle...)
//   Shift        walk (steadier)      E (hold)     grab / plant the flag (Flag Rush), plant / disarm (Big Splash)
//   G            drop the Big One (the flag in Flag Rush)     B   buy menu (allowance phase)
//   Enter        skip the allowance phase          Tab   scoreboard
//   Esc          free the mouse / settings / play with friends
//
// Online (see Net/PlayerInput.cs): this script only gathers what you want to do
// into a PlayerInput. Hosting or alone, that is acted on at once. In a friend's
// game it is sent to their computer, which moves your kid for you.
//
// When you're Soaked, the camera follows a teammate who's still in (click to
// switch who you watch).
// ---------------------------------------------------------------------------

using UnityEngine;

namespace WaterWars
{
    public class PlayerController : MonoBehaviour
    {
        public static float MouseSensitivity = Tuning.DefaultMouseSensitivity;
        public static float PadSensitivity = 1f;   // controller look speed (Esc menu: Slower / Faster changes both)

        public Camera Cam { get; private set; }
        public bool BuyMenuOpen;
        public bool CursorFree;   // Esc menu
        public Kid Spectating { get; private set; }

        Kid kid;
        PlayerInput input, seenInput;   // what you want to do this frame, and last frame (see Net/PlayerInput.cs)
        System.Action onFired;
        float yaw, pitch;
        Transform viewToy;
        float kick;
        float recoil;   // camera kick: degrees your view is pushed up right now (settles back)
        int spectateIndex;
        int seenTeleports;
        bool spectating;

        void Start()
        {
            kid = GetComponent<Kid>();

            var camGo = new GameObject("Player Camera");
            camGo.transform.SetParent(kid.Eye, false);
            Cam = camGo.AddComponent<Camera>();
            Cam.fieldOfView = Tuning.FieldOfView;
            Cam.nearClipPlane = 0.05f;
            camGo.AddComponent<AudioListener>();
            camGo.tag = "MainCamera";
            camGo.AddComponent<PostLook>();
            if (RenderSettings.skybox == null)
            {
                // No sky in this scene: paint a plain summer-sky color behind everything.
                Cam.clearFlags = CameraClearFlags.SolidColor;
                Cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            }

            // The water toy you see in your hands (rebuilt whenever you switch toys).
            viewToy = new GameObject("View Toy").transform;
            viewToy.SetParent(camGo.transform, false);

            onFired = () =>
            {
                kick = 1f;
                // (Your toy's sound is played by GameAudio when the water leaves it.)
                var toy = kid.Current != null ? kid.Current.Def : null;
                if (toy != null)
                {
                    float k = Tuning.CameraKickDegrees * (toy.Category == "Sniper" ? 4f : toy.Pellets > 1 ? 2.5f : 1f);
                    recoil = Mathf.Min(recoil + k, 6f);
                }
            };
            kid.OnFired += onFired;
            yaw = transform.eulerAngles.y;
        }

        /// Online, the kid you play can change (switching crews on the hero screen). The old
        /// kid's PlayerController is removed, and takes its camera with it.
        void OnDestroy()
        {
            if (kid != null && onFired != null) kid.OnFired -= onFired;
            if (Cam != null) Destroy(Cam.gameObject);
        }

        void Update()
        {
            var rm = RoundManager.Instance;
            if (rm == null) return;

            // Keep our look angles in sync when the round manager teleports us to a spawn.
            if (kid.TeleportCount != seenTeleports) { seenTeleports = kid.TeleportCount; yaw = transform.eulerAngles.y; pitch = 0f; }

            // ---- Menus and the mouse cursor ---------------------------------
            PadNav.Tick();   // controller: move the highlight between menu buttons
            bool typing = Hud.OnlineMenuOpen;   // typing an address: letters aren't hotkeys
            if (WWInput.Pressed(WWKey.Escape)) { CursorFree = !CursorFree; BuyMenuOpen = false; Hud.OnlineMenuOpen = false; }
            if (WWInput.PadMenuBack() && (CursorFree || BuyMenuOpen || Hud.OnlineMenuOpen)) { CursorFree = false; BuyMenuOpen = false; Hud.OnlineMenuOpen = false; }
            if (WWInput.Pressed(WWKey.B) && rm.Phase == Phase.Buy && kid.Alive && !typing) BuyMenuOpen = !BuyMenuOpen;
            if (rm.Phase != Phase.Buy) BuyMenuOpen = false;
            if (WWInput.Pressed(WWKey.Enter) && !typing) rm.SkipBuyPhase();

            bool wantCursor = CursorFree || BuyMenuOpen || Hud.OnlineMenuOpen || rm.Phase == Phase.HeroSelect || rm.Phase == Phase.MatchOver;
            Cursor.lockState = wantCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = wantCursor;

            UpdateViewToy();

            // Everything you want your kid to do this frame goes into `input`. Alone or hosting
            // it is acted on right here; in a friend's game it is sent to their computer.
            input.MenuOpen = wantCursor;
            input.TeleportAck = (byte)(kid.TeleportCount & 255);
            bool zoomed = false;
            if (kid.Alive && spectating) StopSpectating();
            if (!kid.Alive) { Spectate(); if (WWInput.Pressed(WWKey.Z)) input.Nozzle++; }
            else if (!wantCursor)
            {
                // ---- Looking ----------------------------------------------------
                // Right-click scopes in with sniper toys. Aim slows down while zoomed.
                var def = kid.Current.Def;
                input.Aim = WWInput.AimHeld();
                zoomed = def.ZoomFov > 0f && input.Aim && !kid.Reloading;
                float wantFov = zoomed ? def.ZoomFov : Tuning.FieldOfView;
                Cam.fieldOfView = Mathf.MoveTowards(Cam.fieldOfView, wantFov, Time.deltaTime * 400f);
                Vector2 look = WWInput.MouseDelta() * MouseSensitivity * (Cam.fieldOfView / Tuning.FieldOfView);
                Vector2 padLook = WWInput.PadLook() * PadSensitivity * (Cam.fieldOfView / Tuning.FieldOfView);
                if (WWInput.PadActive && Tuning.AimAssist) padLook = AimAssist(padLook);
                look += padLook;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, -88f, 88f);
                // Disoriented (barked at, shoved): your view sways on its own.
                if (kid.Disoriented)
                {
                    yaw += Mathf.Sin(Time.time * 5.3f) * 40f * Time.deltaTime;
                    pitch = Mathf.Clamp(pitch + Mathf.Sin(Time.time * 3.7f) * 25f * Time.deltaTime, -88f, 88f);
                }
                recoil = Mathf.MoveTowards(recoil, 0f, Tuning.CameraSettlePerSecond * Time.deltaTime);
                input.Yaw = yaw;
                input.Pitch = Mathf.Clamp(pitch - recoil, -88f, 88f);   // the kick pushes your view (and aim) up

                // ---- Keys and buttons -----------------------------------------------
                input.Interact = WWInput.Held(WWKey.E);                                   // grab / plant / disarm
                input.Crouch = WWInput.Held(WWKey.LeftCtrl) || WWInput.Held(WWKey.C);
                input.Walk = WWInput.Held(WWKey.LeftShift);
                input.MoveZ = (WWInput.Held(WWKey.W) ? 1 : 0) - (WWInput.Held(WWKey.S) ? 1 : 0);
                input.MoveX = (WWInput.Held(WWKey.D) ? 1 : 0) - (WWInput.Held(WWKey.A) ? 1 : 0);
                input.Fire = WWInput.FireHeld();
                if (WWInput.Pressed(WWKey.Space)) input.Jump++;
                if (WWInput.FirePressed()) input.FirePress++;
                if (WWInput.Pressed(WWKey.Alpha1)) input.SwitchMain++;
                if (WWInput.Pressed(WWKey.Alpha2)) input.SwitchSide++;
                if (WWInput.Pressed(WWKey.R)) input.Reload++;
                if (WWInput.Pressed(WWKey.Q)) input.Ability++;
                if (WWInput.Pressed(WWKey.X)) input.Ultimate++;
                if (WWInput.Pressed(WWKey.F)) input.Balloon++;
                if (WWInput.Pressed(WWKey.V)) input.HeroAction++;
                if (WWInput.AimPressed()) input.AltFire++;
                if (WWInput.Pressed(WWKey.G)) input.Drop++;
                if (WWInput.Pressed(WWKey.Z)) input.Nozzle++;                             // Dye Raid: dye split / nozzle                               // drop the flag for a teammate
            }

            if (Net.IsClient)
            {
                // The host moves your kid. Turn your own view right away so the mouse never feels late.
                if (kid.Alive && !wantCursor) kid.SetLook(input.Yaw, input.Pitch);
                kid.Zoomed = zoomed;   // show the scope right away too
                Net.Game.SetInput(input);
            }
            else KidDriver.Apply(kid, input, ref seenInput, rm, true);

            // ---- Settings: [ and ] change mouse sensitivity ---------------------
            if (WWInput.Pressed(WWKey.LeftBracket)) MouseSensitivity = Mathf.Max(0.2f, MouseSensitivity - 0.2f);
            if (WWInput.Pressed(WWKey.RightBracket)) MouseSensitivity += 0.2f;
        }

        /// Controller aim assist: over an enemy you can see, your look slows down, and while
        /// you move or turn your aim drifts with them a little. It never turns you on its own
        /// when you hold still, and it never helps the mouse.
        Vector2 AimAssist(Vector2 look)
        {
            var rm = RoundManager.Instance;
            Vector3 eye = Cam.transform.position, fwd = Cam.transform.forward;
            Kid best = null; float bestAngle = Tuning.AimAssistDegrees; Vector3 bestPoint = Vector3.zero;
            foreach (var k in rm.Kids)
            {
                if (k == null || k == kid || !k.Alive || k.Team == kid.Team) continue;
                Vector3 chest = k.transform.position + Vector3.up * 1.1f;
                Vector3 to = chest - eye;
                float d = to.magnitude;
                if (d > Tuning.AimAssistRange || d < 0.5f) continue;
                // The cone is a bit wider up close, so a kid right in front of you still counts.
                float a = Vector3.Angle(fwd, to) - Mathf.Clamp(8f / d, 0f, 4f);
                if (a > bestAngle) continue;
                if (Physics.Linecast(eye, chest, out RaycastHit hit, Shapes.ShotMask, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Kid>() != k) continue;
                best = k; bestAngle = a; bestPoint = chest;
            }
            if (best == null) return look;
            look *= Tuning.AimAssistSlowdown;
            // How much you're doing yourself (turning or moving): the pull is a share of that.
            float effort = Mathf.Clamp01(look.magnitude / (Tuning.PadLookDegreesPerSecond * 0.3f * Time.deltaTime + 1e-4f))
                         + (input.MoveX != 0 || input.MoveZ != 0 ? 0.6f : 0f);
            if (effort <= 0.01f) return look;
            Vector3 dir = (bestPoint - eye).normalized;
            float wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float wantPitch = -Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float dy = Mathf.DeltaAngle(yaw, wantYaw), dp = Mathf.DeltaAngle(pitch - recoil, wantPitch);
            float step = Tuning.AimAssistPull * Mathf.Clamp01(effort) * 10f * Time.deltaTime;   // share of the gap closed this frame
            look.x += dy * step;
            look.y -= dp * step;
            return look;
        }

        void UpdateViewToy()
        {
            if (viewToy == null) return;
            var def = kid.Current.Def;
            if (def != shownToy) { BuildViewModel(def); shownToy = def; }
            viewToy.gameObject.SetActive(kid.Alive && !kid.Zoomed);
            kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 8f);
            float reloadDip = kid.Reloading ? Mathf.Sin(kid.ReloadProgress * Mathf.PI) * 0.12f : 0f;
            float bob = Mathf.Sin(Time.time * 9f) * 0.008f * Mathf.Clamp01(kid.HorizontalSpeed / Tuning.RunSpeed);
            viewToy.localPosition = new Vector3(0.2f, -0.2f - reloadDip + bob, 0.4f - kick * 0.06f);
            viewToy.localRotation = Quaternion.Euler(-kick * 6f + reloadDip * 200f, 0f, 0f);
        }

        ToyDef shownToy;

        /// A grey-box stand-in for the toy: a grip, a body, a barrel, and maybe a tank.
        /// Ian's Blender models will replace these.
        void BuildViewModel(ToyDef def)
        {
            for (int i = viewToy.childCount - 1; i >= 0; i--) Destroy(viewToy.GetChild(i).gameObject);
            MakeOneToy(def, Vector3.zero);
            if (def.ViewTwin) MakeOneToy(def, new Vector3(-0.4f, 0f, 0f)); // the second one, in your left hand
        }

        void MakeOneToy(ToyDef def, Vector3 offset)
        {
            var holder = new GameObject(def.Name).transform;
            holder.SetParent(viewToy, false);
            holder.localPosition = offset;
            float len = def.ViewLength;
            var model = ArtKit.Toy(holder, def, len * 1.15f);
            if (model != null)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return;
            }
            Part(holder, "Grip", new Vector3(0f, -0.07f, -0.02f), new Vector3(0.05f, 0.12f, 0.06f), def.ViewColor * 0.7f);
            Part(holder, "Body", new Vector3(0f, 0f, len * 0.25f), new Vector3(0.08f, 0.08f, len * 0.6f), def.ViewColor);
            Part(holder, "Barrel", new Vector3(0f, 0.01f, len * 0.65f), new Vector3(0.035f, 0.035f, len * 0.4f), def.ViewColor * 0.8f);
            if (def.ViewTank)
                Part(holder, "Tank", new Vector3(0f, 0.08f, len * 0.2f), new Vector3(0.1f, 0.09f, len * 0.4f), new Color(0.6f, 0.85f, 1f));
            if (def.ZoomFov > 0f)
                Part(holder, "Scope", new Vector3(0f, 0.07f, len * 0.3f), new Vector3(0.04f, 0.04f, 0.16f), new Color(0.15f, 0.15f, 0.15f));
        }

        static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Color c)
        {
            c.a = 1f;
            var p = Shapes.Box(name, Vector3.zero, size, c, parent, false);
            p.transform.localPosition = pos;
            p.transform.localRotation = Quaternion.identity;
            p.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---- Watching a teammate while you sit on the curb ---------------------
        // F2 while you're out: a free camera to watch the bots (WASD, mouse, Space up, C down).
        bool freeCam;
        float freeYaw, freePitch;

        void FreeCamera()
        {
            Spectating = null;
            if (Cam.transform.parent != null) { Cam.transform.SetParent(null, true); freeYaw = Cam.transform.eulerAngles.y; freePitch = 30f; }
            Vector2 look = WWInput.MouseDelta() * MouseSensitivity;
            freeYaw += look.x;
            freePitch = Mathf.Clamp(freePitch - look.y, -89f, 89f);
            Cam.transform.rotation = Quaternion.Euler(freePitch, freeYaw, 0f);
            Vector3 move = Cam.transform.forward * ((WWInput.Held(WWKey.W) ? 1 : 0) - (WWInput.Held(WWKey.S) ? 1 : 0))
                         + Cam.transform.right * ((WWInput.Held(WWKey.D) ? 1 : 0) - (WWInput.Held(WWKey.A) ? 1 : 0))
                         + Vector3.up * ((WWInput.Held(WWKey.Space) ? 1 : 0) - (WWInput.Held(WWKey.C) ? 1 : 0));
            float speed = WWInput.Held(WWKey.LeftShift) ? 40f : 15f;
            Cam.transform.position += move * speed * Time.deltaTime;
        }

        void Spectate()
        {
            var rm = RoundManager.Instance;
            spectating = true;
            Cam.fieldOfView = Tuning.FieldOfView;
            if (WWInput.Pressed(WWKey.F2)) freeCam = !freeCam;
            if (freeCam) { FreeCamera(); return; }
            var mates = rm.Kids.FindAll(k => k.Team == kid.Team && k.Alive && k != kid);
            if (WWInput.FirePressed()) spectateIndex++;
            if (mates.Count == 0)
            {
                // Nobody left: watch from high above the middle of the map.
                Spectating = null;
                Cam.transform.SetParent(transform.parent, false);
                Cam.transform.position = rm.Map.Center + new Vector3(0f, 60f, -40f);
                Cam.transform.rotation = Quaternion.Euler(60f, 0f, 0f);
                return;
            }
            var target = mates[spectateIndex % mates.Count];
            if (target != Spectating)
            {
                Spectating = target;
                Cam.transform.SetParent(target.Eye, false);
                Cam.transform.localPosition = new Vector3(0f, 0.6f, -2.8f); // a little behind their head
                Cam.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            }
        }

        void StopSpectating()
        {
            spectating = false;
            freeCam = false;
            Spectating = null;
            Cam.transform.SetParent(kid.Eye, false);
            Cam.transform.localPosition = Vector3.zero;
            Cam.transform.localRotation = Quaternion.identity;
        }
    }
}
