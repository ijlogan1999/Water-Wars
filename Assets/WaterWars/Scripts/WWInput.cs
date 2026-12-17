// WWInput.cs
// ---------------------------------------------------------------------------
// One small place that reads the keyboard, mouse and controller.
//
// CONTROLLER (Xbox / PlayStation / Switch Pro pads, through Unity's Input System):
//   Left stick   move (push it part way to walk)     Right stick  look
//   RT / R2      squirt                              LT / L2      scope / sidearm extra
//   A / Cross    jump                                B / Circle   crouch (hold)
//   X / Square   tap: reload, hold: grab / plant / refill
//   Y / Triangle hero ultimate (in the allowance phase: buy menu)
//   LB / L1      hero ability                        RB / R1      hero action
//   D-pad up     water balloon                       D-pad down   drop
//   D-pad left   main toy                            D-pad right  sidearm
//   R3 (click)   Dye Raid: swap nozzle / pick dye    L3 (hold)    walk
//   Start        menu                                View / Share scoreboard (hold)
//   In menus:    D-pad or left stick moves, A picks, B goes back.
//
// Unity has two ways to read input: the old "Input Manager" and the newer
// "Input System" package. Depending on your project settings, only one of
// them may be switched on. This file works with either, so the game runs no
// matter which one Unity picked. Everything else in the game just asks
// WWInput "is W held?" and doesn't care how.
// ---------------------------------------------------------------------------

using UnityEngine;
#if ENABLE_INPUT_SYSTEM && WW_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace WaterWars
{
    public enum WWKey
    {
        W, A, S, D, Space, LeftCtrl, C, LeftShift, R, E, Q, G, B, Tab, Escape, Enter,
        Alpha1, Alpha2, LeftBracket, RightBracket, X, F, V, F1, Z, F2
    }

    public static class WWInput
    {
#if ENABLE_INPUT_SYSTEM && WW_INPUT_SYSTEM
        // ---- New Input System -------------------------------------------
        static Key ToKey(WWKey k)
        {
            switch (k)
            {
                case WWKey.W: return Key.W;
                case WWKey.A: return Key.A;
                case WWKey.S: return Key.S;
                case WWKey.D: return Key.D;
                case WWKey.Space: return Key.Space;
                case WWKey.LeftCtrl: return Key.LeftCtrl;
                case WWKey.C: return Key.C;
                case WWKey.LeftShift: return Key.LeftShift;
                case WWKey.R: return Key.R;
                case WWKey.E: return Key.E;
                case WWKey.Q: return Key.Q;
                case WWKey.G: return Key.G;
                case WWKey.B: return Key.B;
                case WWKey.Tab: return Key.Tab;
                case WWKey.Escape: return Key.Escape;
                case WWKey.Enter: return Key.Enter;
                case WWKey.Alpha1: return Key.Digit1;
                case WWKey.Alpha2: return Key.Digit2;
                case WWKey.LeftBracket: return Key.LeftBracket;
                case WWKey.X: return Key.X;
                case WWKey.F: return Key.F;
                case WWKey.V: return Key.V;
                case WWKey.F1: return Key.F1;
                case WWKey.Z: return Key.Z;
                case WWKey.F2: return Key.F2;
                default: return Key.RightBracket;
            }
        }


        // ---- Controller -------------------------------------------------
        /// True when the last thing you touched was the controller (menus then show a
        /// highlighted button, and aim assist is on).
        public static bool PadActive { get; private set; }
        static int padFrame = -1;
        static float xDownAt = -1f;
        static bool xTapped;

        static Gamepad Pad { get { return Gamepad.current; } }

        /// Once a frame: notice which device you're using, and turn X taps into reloads.
        static void PadTick()
        {
            if (padFrame == Time.frameCount) return;
            padFrame = Time.frameCount;
            var p = Pad;
            if (p != null)
            {
                bool touched = p.leftStick.ReadValue().sqrMagnitude > 0.1f || p.rightStick.ReadValue().sqrMagnitude > 0.1f
                    || p.rightTrigger.isPressed || p.leftTrigger.isPressed || p.buttonSouth.isPressed || p.buttonEast.isPressed
                    || p.buttonWest.isPressed || p.buttonNorth.isPressed || p.startButton.isPressed || p.dpad.ReadValue().sqrMagnitude > 0.1f;
                if (touched) PadActive = true;
                xTapped = false;
                if (p.buttonWest.wasPressedThisFrame) xDownAt = Time.unscaledTime;
                if (p.buttonWest.wasReleasedThisFrame && xDownAt >= 0f && Time.unscaledTime - xDownAt < Tuning.PadTapSeconds) xTapped = true;
            }
            if ((Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 4f) || (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame))
                PadActive = false;
        }

        static bool PadHeld(WWKey k)
        {
            var p = Pad; if (p == null) return false;
            Vector2 m = p.leftStick.ReadValue();
            switch (k)
            {
                case WWKey.W: return m.y > 0.5f;
                case WWKey.S: return m.y < -0.5f;
                case WWKey.D: return m.x > 0.5f;
                case WWKey.A: return m.x < -0.5f;
                case WWKey.LeftShift: return p.leftStickButton.isPressed || (m.magnitude > 0.2f && m.magnitude < Tuning.PadWalkBelow);
                case WWKey.Space: return p.buttonSouth.isPressed;
                case WWKey.LeftCtrl: return p.buttonEast.isPressed;
                case WWKey.E: return p.buttonWest.isPressed && Time.unscaledTime - xDownAt >= Tuning.PadTapSeconds;
                case WWKey.Tab: return p.selectButton.isPressed;
                default: return false;
            }
        }

        static bool PadPressed(WWKey k)
        {
            var p = Pad; if (p == null) return false;
            PadTick();
            switch (k)
            {
                case WWKey.Space: return p.buttonSouth.wasPressedThisFrame;
                case WWKey.R: return xTapped;
                case WWKey.Q: return p.leftShoulder.wasPressedThisFrame;
                case WWKey.V: return p.rightShoulder.wasPressedThisFrame;
                case WWKey.X: case WWKey.B: return p.buttonNorth.wasPressedThisFrame;
                case WWKey.F: return p.dpad.up.wasPressedThisFrame;
                case WWKey.G: return p.dpad.down.wasPressedThisFrame;
                case WWKey.Alpha1: return p.dpad.left.wasPressedThisFrame;
                case WWKey.Alpha2: return p.dpad.right.wasPressedThisFrame;
                case WWKey.Z: case WWKey.F2: return p.rightStickButton.wasPressedThisFrame;
                case WWKey.Escape: return p.startButton.wasPressedThisFrame;
                default: return false;
            }
        }

        /// Right stick look this frame, in degrees (already scaled by time and the response curve).
        public static Vector2 PadLook()
        {
            var p = Pad; if (p == null) return Vector2.zero;
            PadTick();
            Vector2 v = p.rightStick.ReadValue();
            float m = v.magnitude;
            if (m < Tuning.PadDeadZone) return Vector2.zero;
            float t = Mathf.Clamp01((m - Tuning.PadDeadZone) / (1f - Tuning.PadDeadZone));
            float speed = Mathf.Pow(t, Tuning.PadLookCurve) * Tuning.PadLookDegreesPerSecond;
            // Full tilt held for a moment turns faster, so you can spin round.
            if (t > 0.95f) { fullTilt += Time.deltaTime; speed *= 1f + Mathf.Clamp01((fullTilt - 0.25f) / 0.4f) * (Tuning.PadTurnBoost - 1f); }
            else fullTilt = 0f;
            return v / m * speed * Time.deltaTime;
        }
        static float fullTilt;

        /// Menus: which way the D-pad or left stick was just pushed (one step at a time).
        public static Vector2Int PadMenuMove()
        {
            var p = Pad; if (p == null) return Vector2Int.zero;
            Vector2 d = p.dpad.ReadValue() + p.leftStick.ReadValue();
            Vector2Int want = Mathf.Abs(d.x) > Mathf.Abs(d.y)
                ? new Vector2Int(d.x > 0.5f ? 1 : d.x < -0.5f ? -1 : 0, 0)
                : new Vector2Int(0, d.y > 0.5f ? -1 : d.y < -0.5f ? 1 : 0);   // screen rows go down
            if (want == Vector2Int.zero) { menuHeld = Vector2Int.zero; return want; }
            if (want != menuHeld) { menuHeld = want; menuNext = Time.unscaledTime + 0.4f; return want; }
            if (Time.unscaledTime >= menuNext) { menuNext = Time.unscaledTime + 0.12f; return want; }
            return Vector2Int.zero;
        }
        static Vector2Int menuHeld; static float menuNext;
        public static bool PadMenuPick() { return Pad != null && Pad.buttonSouth.wasPressedThisFrame; }
        public static bool PadMenuBack() { return Pad != null && Pad.buttonEast.wasPressedThisFrame; }

        public static bool Held(WWKey k) { PadTick(); return (Keyboard.current != null && Keyboard.current[ToKey(k)].isPressed) || PadHeld(k); }
        public static bool Pressed(WWKey k) { PadTick(); return (Keyboard.current != null && Keyboard.current[ToKey(k)].wasPressedThisFrame) || PadPressed(k); }
        public static bool FireHeld() { return (Mouse.current != null && Mouse.current.leftButton.isPressed) || (Pad != null && Pad.rightTrigger.isPressed); }
        public static bool FirePressed() { return (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) || (Pad != null && Pad.rightTrigger.wasPressedThisFrame); }
        public static bool AimHeld() { return (Mouse.current != null && Mouse.current.rightButton.isPressed) || (Pad != null && Pad.leftTrigger.isPressed); }
        public static bool AimPressed() { return (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) || (Pad != null && Pad.leftTrigger.wasPressedThisFrame); }
        // The new system reports mouse movement in pixels; scale it to feel like the old system.
        public static Vector2 MouseDelta() { return Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.05f : Vector2.zero; }
#else
        // ---- Old Input Manager ------------------------------------------
        static KeyCode ToKey(WWKey k)
        {
            switch (k)
            {
                case WWKey.W: return KeyCode.W;
                case WWKey.A: return KeyCode.A;
                case WWKey.S: return KeyCode.S;
                case WWKey.D: return KeyCode.D;
                case WWKey.Space: return KeyCode.Space;
                case WWKey.LeftCtrl: return KeyCode.LeftControl;
                case WWKey.C: return KeyCode.C;
                case WWKey.LeftShift: return KeyCode.LeftShift;
                case WWKey.R: return KeyCode.R;
                case WWKey.E: return KeyCode.E;
                case WWKey.Q: return KeyCode.Q;
                case WWKey.G: return KeyCode.G;
                case WWKey.B: return KeyCode.B;
                case WWKey.Tab: return KeyCode.Tab;
                case WWKey.Escape: return KeyCode.Escape;
                case WWKey.Enter: return KeyCode.Return;
                case WWKey.Alpha1: return KeyCode.Alpha1;
                case WWKey.Alpha2: return KeyCode.Alpha2;
                case WWKey.LeftBracket: return KeyCode.LeftBracket;
                case WWKey.X: return KeyCode.X;
                case WWKey.F: return KeyCode.F;
                case WWKey.V: return KeyCode.V;
                case WWKey.F1: return KeyCode.F1;
                case WWKey.Z: return KeyCode.Z;
                case WWKey.F2: return KeyCode.F2;
                default: return KeyCode.RightBracket;
            }
        }

        public static bool Held(WWKey k) { return Input.GetKey(ToKey(k)); }
        public static bool Pressed(WWKey k) { return Input.GetKeyDown(ToKey(k)); }
        public static bool FireHeld() { return Input.GetMouseButton(0); }
        public static bool FirePressed() { return Input.GetMouseButtonDown(0); }
        public static bool AimHeld() { return Input.GetMouseButton(1); }
        public static bool AimPressed() { return Input.GetMouseButtonDown(1); }
        public static Vector2 MouseDelta() { return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")); }
        // Controllers need the Input System package (Unity 6 projects have it on by default).
        public static bool PadActive { get { return false; } }
        public static Vector2 PadLook() { return Vector2.zero; }
        public static Vector2Int PadMenuMove() { return Vector2Int.zero; }
        public static bool PadMenuPick() { return false; }
        public static bool PadMenuBack() { return false; }
#endif
    }
}
