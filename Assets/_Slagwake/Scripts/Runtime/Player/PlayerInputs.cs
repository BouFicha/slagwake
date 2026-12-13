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
        bool AltFireHeld { get; }
        bool JumpPressed { get; }
        bool DashPressed { get; }
        bool SlideHeld { get; }
        bool ReloadPressed { get; }
        bool InteractPressed { get; }
        bool PausePressed { get; }
    }

    /// <summary>The Player action map from InputSystem_Actions, read by name.</summary>
    public sealed class PlayerInputs : IPlayerInput
    {
        readonly InputAction move, look, fire, altFire, jump, dash, slide, reload, interact, pause;

        public PlayerInputs(InputActionAsset asset)
        {
            var map = asset.FindActionMap("Player", throwIfNotFound: true);
            move = map.FindAction("Move", true);
            look = map.FindAction("Look", true);
            fire = map.FindAction("Fire", true);
            altFire = map.FindAction("AltFire", true);
            jump = map.FindAction("Jump", true);
            dash = map.FindAction("Dash", true);
            slide = map.FindAction("Slide", true);
            reload = map.FindAction("Reload", true);
            interact = map.FindAction("Interact", true);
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
        public bool AltFireHeld => altFire.IsPressed();
        public bool JumpPressed => jump.WasPressedThisFrame();
        public bool DashPressed => dash.WasPressedThisFrame();
        public bool SlideHeld => slide.IsPressed();
        public bool ReloadPressed => reload.WasPressedThisFrame();
        public bool InteractPressed => interact.WasPressedThisFrame();
        public bool PausePressed => pause.WasPressedThisFrame();
    }
}
