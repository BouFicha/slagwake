using UnityEngine;
using UnityEngine.InputSystem;

namespace Slagwake
{
    /// <summary>What the player asks for this frame. Real devices or the autopilot provide it.</summary>
    public interface IPlayerInput
    {
        Vector2 Move { get; }
        Vector2 LookDegrees(float mouseSensitivity, float gamepadSpeed, float unscaledDt);
        bool FirePressed { get; }
        bool FireHeld { get; }
        bool AimHeld { get; }
        bool JumpPressed { get; }
        bool SprintHeld { get; }
        bool CrouchHeld { get; }
        bool ReloadPressed { get; }
        bool InteractHeld { get; }
        bool Weapon1Pressed { get; }
        bool Weapon2Pressed { get; }
        bool SwitchWeaponPressed { get; }
        bool PausePressed { get; }
    }

    /// <summary>The Player action map from InputSystem_Actions, read by name.</summary>
    public sealed class PlayerInputs : IPlayerInput
    {
        readonly InputAction move, look, fire, aim, jump, sprint, crouch, reload, interact, weapon1, weapon2, switchWeapon, pause;

        public PlayerInputs(InputActionAsset asset)
        {
            var map = asset.FindActionMap("Player", throwIfNotFound: true);
            move = map.FindAction("Move", true);
            look = map.FindAction("Look", true);
            fire = map.FindAction("Fire", true);
            aim = map.FindAction("Aim", true);
            jump = map.FindAction("Jump", true);
            sprint = map.FindAction("Sprint", true);
            crouch = map.FindAction("Crouch", true);
            reload = map.FindAction("Reload", true);
            interact = map.FindAction("Interact", true);
            weapon1 = map.FindAction("Weapon1", true);
            weapon2 = map.FindAction("Weapon2", true);
            switchWeapon = map.FindAction("SwitchWeapon", true);
            pause = map.FindAction("Pause", true);
            map.Enable();
        }

        public Vector2 Move => move.ReadValue<Vector2>();

        /// <summary>Degrees to turn this frame. Mouse deltas are already per-frame; sticks are a rate.</summary>
        public Vector2 LookDegrees(float mouseSensitivity, float gamepadSpeed, float unscaledDt)
        {
            var v = look.ReadValue<Vector2>();
            return look.activeControl?.device is Gamepad ? v * (gamepadSpeed * unscaledDt) : v * mouseSensitivity;
        }

        public bool FirePressed => fire.WasPressedThisFrame();
        public bool FireHeld => fire.IsPressed();
        public bool AimHeld => aim.IsPressed();
        public bool JumpPressed => jump.WasPressedThisFrame();
        public bool SprintHeld => sprint.IsPressed();
        public bool CrouchHeld => crouch.IsPressed();
        public bool ReloadPressed => reload.WasPressedThisFrame();
        public bool InteractHeld => interact.IsPressed();
        public bool Weapon1Pressed => weapon1.WasPressedThisFrame();
        public bool Weapon2Pressed => weapon2.WasPressedThisFrame();
        public bool SwitchWeaponPressed => switchWeapon.WasPressedThisFrame();
        public bool PausePressed => pause.WasPressedThisFrame();
    }
}
