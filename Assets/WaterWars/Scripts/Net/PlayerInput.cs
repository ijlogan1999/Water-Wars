// PlayerInput.cs
// ---------------------------------------------------------------------------
// One frame of "what the person at the keyboard wants": where they look,
// which way they walk, which buttons are down. PlayerController fills one of
// these in every frame.
//
//   * Playing alone, or hosting: it is acted on right away (KidDriver.Apply).
//   * Joined a friend's game: it is sent to the host about 60 times a second,
//     and the host acts on it there, for your kid (NetPlayerDriver).
//
// Buttons you tap (jump, reload, ability...) are sent as counters that go up by
// one per tap. The host compares each counter with the last one it saw, so a
// tap is never missed or done twice, even if a packet gets lost on the way.
// ---------------------------------------------------------------------------

using UnityEngine;

namespace WaterWars
{
    public struct PlayerInput
    {
        public float Yaw, Pitch;
        public int MoveX, MoveZ;     // -1, 0 or 1: strafe left/right, back/forward
        public bool Crouch, Walk, Interact, Fire, Aim;
        public bool MenuOpen;        // a menu is up: stand still and do nothing
        public byte Jump, FirePress, Reload, SwitchMain, SwitchSide, Ability, Ultimate, Balloon, HeroAction, AltFire, Drop, Nozzle;
        public byte TeleportAck;     // the last "you were moved" number this computer has seen from the host

        public void Write(NetWriter w)
        {
            w.Angle(Yaw);
            w.Angle(Pitch);
            w.SByte(MoveX);
            w.SByte(MoveZ);
            w.Byte((Crouch ? 1 : 0) | (Walk ? 2 : 0) | (Interact ? 4 : 0) | (Fire ? 8 : 0) | (Aim ? 16 : 0) | (MenuOpen ? 32 : 0));
            w.Byte(Jump); w.Byte(FirePress); w.Byte(Reload); w.Byte(SwitchMain); w.Byte(SwitchSide);
            w.Byte(Ability); w.Byte(Ultimate); w.Byte(Balloon); w.Byte(HeroAction); w.Byte(AltFire); w.Byte(Drop); w.Byte(Nozzle);
            w.Byte(TeleportAck);
        }

        public static PlayerInput Read(NetReader r)
        {
            var i = new PlayerInput();
            i.Yaw = r.Angle();
            i.Pitch = Mathf.Clamp(r.Angle(), -88f, 88f);
            i.MoveX = Mathf.Clamp(r.SByte(), -1, 1);
            i.MoveZ = Mathf.Clamp(r.SByte(), -1, 1);
            int f = r.Byte();
            i.Crouch = (f & 1) != 0; i.Walk = (f & 2) != 0; i.Interact = (f & 4) != 0;
            i.Fire = (f & 8) != 0; i.Aim = (f & 16) != 0; i.MenuOpen = (f & 32) != 0;
            i.Jump = (byte)r.Byte(); i.FirePress = (byte)r.Byte(); i.Reload = (byte)r.Byte();
            i.SwitchMain = (byte)r.Byte(); i.SwitchSide = (byte)r.Byte();
            i.Ability = (byte)r.Byte(); i.Ultimate = (byte)r.Byte(); i.Balloon = (byte)r.Byte();
            i.HeroAction = (byte)r.Byte(); i.AltFire = (byte)r.Byte(); i.Drop = (byte)r.Byte(); i.Nozzle = (byte)r.Byte();
            i.TeleportAck = (byte)r.Byte();
            return i;
        }
    }

    public static class KidDriver
    {
        /// Make a kid do what the input says, for one frame. `seen` is the input from the
        /// frame before (to spot new taps); it is updated here.
        public static void Apply(Kid kid, PlayerInput input, ref PlayerInput seen, RoundManager rm, bool applyLook)
        {
            var last = seen;
            seen = input;
            // Dye Raid [Z]: in the allowance phase or while waiting to come back, pick how much
            // dye to carry; in a round, swap the nozzle between clear and dye.
            if (input.Nozzle != last.Nozzle && rm.DyeRaid)
            {
                if (rm.Phase == Phase.Buy || !kid.Alive) kid.CycleDyeSplit();
                else if (rm.Phase == Phase.Play) kid.SwapNozzle();
            }
            if (!kid.Alive) return;
            if (input.MenuOpen) { kid.WantsInteract = false; kid.Move(Vector3.zero, 0f, false); return; }

            // ---- Looking ----------------------------------------------------
            // Right-click scopes in with sniper toys.
            var def = kid.Current.Def;
            kid.Zoomed = def.ZoomFov > 0f && input.Aim && !kid.Reloading;
            if (applyLook) kid.SetLook(input.Yaw, input.Pitch);

            // ---- Interact (grab / plant / disarm): hold E. You can't move while doing it.
            kid.WantsInteract = input.Interact;
            bool busy = rm.IsInteracting(kid);

            // ---- Moving -------------------------------------------------------
            kid.SetCrouch(input.Crouch);
            Vector3 wish = Vector3.zero;
            if (!rm.MovementLocked && !busy)
                wish = kid.transform.forward * input.MoveZ + kid.transform.right * input.MoveX;
            float speed = kid.Crouching ? Tuning.CrouchSpeed : input.Walk ? Tuning.WalkSpeed : Tuning.RunSpeed;
            kid.Move(wish, speed, !rm.MovementLocked && !busy && input.Jump != last.Jump);

            // ---- Toys -----------------------------------------------------------
            if (input.SwitchMain != last.SwitchMain) kid.SwitchTo(true);
            if (input.SwitchSide != last.SwitchSide) kid.SwitchTo(false);
            if (input.Reload != last.Reload) kid.StartReload();
            bool firePressed = input.FirePress != last.FirePress;
            if (!busy && (input.Fire || firePressed)) kid.TryFire(kid.AimDirection, firePressed);
            if (input.Ability != last.Ability) kid.TryUseAbility(kid.AimDirection);
            if (input.Ultimate != last.Ultimate) kid.TryUseUltimate(kid.AimDirection);
            if (input.Balloon != last.Balloon) kid.ThrowBalloon(kid.AimDirection);
            if (input.HeroAction != last.HeroAction) kid.TryHeroAction(kid.AimDirection);
            if (def.ZoomFov <= 0f && input.AltFire != last.AltFire) kid.TryAltFire(kid.AimDirection);

            // ---- Drop the Big One / the flag for a teammate -------------------------
            if (input.Drop != last.Drop && rm.Big.Carrier == kid && rm.Phase == Phase.Play)
            {
                rm.Big.Drop(kid.transform.position + kid.transform.forward * 1.8f);
                rm.AddFeed(kid.DisplayName + (rm.FlagRush ? " dropped the flag" : " dropped the Big One"));
            }
        }
    }

    /// HOST: sits on a kid that a friend is playing, and moves it with the keys
    /// their computer sends (the same way PlayerController moves your own kid).
    public class NetPlayerDriver : MonoBehaviour
    {
        PlayerInput Latest;   // newest input from the friend's computer
        PlayerInput seen;
        bool started;
        Kid kid;

        /// NetGame hands over each input as it arrives.
        public void Receive(PlayerInput input)
        {
            // The very first one only sets the starting point, so old button taps aren't replayed.
            if (!started) { seen = input; started = true; }
            Latest = input;
        }

        void Awake() { kid = GetComponent<Kid>(); }

        void Update()
        {
            var rm = RoundManager.Instance;
            if (rm == null || kid == null) return;
            // After the referee moves this kid (new round, Twin Switch), ignore where the friend
            // was looking until their computer has caught up with the move.
            bool lookIsFresh = Latest.TeleportAck == (byte)(kid.TeleportCount & 255);
            KidDriver.Apply(kid, Latest, ref seen, rm, lookIsFresh);
        }
    }
}
