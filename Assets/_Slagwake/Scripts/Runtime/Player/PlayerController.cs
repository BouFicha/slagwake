using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Slagwake
{
    /// <summary>
    /// First-person body. Hierarchy: Player (this, CharacterController, Health) > CameraPivot (pitch, eye height,
    /// head bob) > Camera (CameraRig: recoil and shake) > Weapons.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] MovementSettings settings;
        [SerializeField] Transform cameraPivot;
        [SerializeField] Camera playerCamera;
        [Tooltip("Leave empty to use the project-wide actions (InputSystem_Actions).")]
        [SerializeField] InputActionAsset actions;

        public static PlayerController Current { get; private set; }
        public MovementMotor Motor { get; private set; }
        public IPlayerInput Inputs { get; private set; }
        /// <summary>Swap the input source, e.g. to the autopilot.</summary>
        public void UseInput(IPlayerInput input) => Inputs = input;
        public Camera Camera => playerCamera;
        public MovementTuning Tuning => settings.tuning;
        /// <summary>Raised after each move step that had an event (footstep, jump, landing...), for audio and viewmodel.</summary>
        public event Action<MoveEvents> Moved;
        /// <summary>Look input this frame in degrees, for viewmodel sway.</summary>
        public Vector2 LookDelta { get; private set; }
        /// <summary>Set by the weapons each frame: true while aiming down sights.</summary>
        public bool Aiming { get; set; }
        /// <summary>Set by the weapons: field of view multiplier (scope zoom). 1 = none.</summary>
        public float FovScale { get; set; } = 1f;
        /// <summary>Look sensitivity multiplier from settings and scopes.</summary>
        public float LookScale { get; set; } = 1f;
        /// <summary>Movement and look are frozen (cutscene, menus, dead).</summary>
        public bool Frozen { get; set; }

        CharacterController body;
        float yaw, pitch, eye, bobPhase, bobWeight, dip, dipVelocity, sensitivity = 1f, fov = 95f;
        bool invertY;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            var t = settings.tuning;
            Motor = new MovementMotor(t);
            Inputs = new PlayerInputs(actions ? actions : InputSystem.actions);
            yaw = transform.eulerAngles.y;
            eye = t.eyeHeight;
            SetHeight(t.standHeight);
            ApplySettings();
        }

        /// <summary>Read sensitivity, field of view and invert from GameSettings (after the options menu changes them).</summary>
        public void ApplySettings()
        {
            sensitivity = GameSettings.Sensitivity;
            fov = GameSettings.Fov;
            invertY = GameSettings.InvertY;
        }

        void OnEnable()
        {
            Current = this;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Face a direction (spawns, scripted moments).</summary>
        public void LookAt(Vector3 worldDir)
        {
            yaw = Mathf.Atan2(worldDir.x, worldDir.z) * Mathf.Rad2Deg;
            pitch = -Mathf.Asin(Mathf.Clamp(worldDir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f) return; // paused
            var t = settings.tuning;

            var scale = LookScale * sensitivity;
            LookDelta = Frozen ? Vector2.zero
                : Inputs.LookDegrees(t.mouseSensitivity * scale, t.gamepadLookSpeed * scale, Time.unscaledDeltaTime);
            if (invertY) LookDelta = new Vector2(LookDelta.x, -LookDelta.y);
            yaw += LookDelta.x;
            pitch = Mathf.Clamp(pitch - LookDelta.y, -88f, 88f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var m = Frozen ? Vector2.zero : Inputs.Move;
            var input = new MoveInput
            {
                Wish = transform.right * m.x + transform.forward * m.y,
                Facing = transform.forward,
                JumpPressed = !Frozen && Inputs.JumpPressed,
                SprintHeld = !Frozen && Inputs.SprintHeld,
                CrouchHeld = !Frozen && Inputs.CrouchHeld,
                Aiming = Aiming,
            };
            var ev = Motor.Step(input, body.isGrounded, RoomToStand(t.standHeight), dt);
            if ((body.Move(Motor.Velocity * dt) & CollisionFlags.Above) != 0) Motor.HitCeiling();

            SetHeight(Mathf.MoveTowards(body.height, Motor.Crouching ? t.crouchHeight : t.standHeight, 4f * dt));
            eye = Mathf.Lerp(eye, Motor.Crouching ? t.crouchEyeHeight : t.eyeHeight, 1f - Mathf.Exp(-10f * dt));

            // Head bob follows the stride; landing dips the view by how hard you came down.
            var flat = new Vector3(Motor.Velocity.x, 0f, Motor.Velocity.z).magnitude;
            var stride = Motor.Crouching ? t.crouchStride : Motor.Sprinting ? t.sprintStride : t.walkStride;
            bobPhase += flat / stride * Mathf.PI * dt;
            bobWeight = Mathf.MoveTowards(bobWeight, Motor.Grounded && flat > 0.5f ? 1f : 0f, 4f * dt);
            var bob = Mathf.Abs(Mathf.Sin(bobPhase)) * t.headBob * bobWeight * (Motor.Sprinting ? 1.5f : 1f);
            if ((ev & MoveEvents.Landed) != 0) dip += Mathf.Clamp(Motor.LandingSpeed * 0.012f, 0f, 0.12f);
            dip = Mathf.SmoothDamp(dip, 0f, ref dipVelocity, 0.12f, Mathf.Infinity, dt);
            cameraPivot.localPosition = new Vector3(0f, eye - bob - dip, 0f);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, Mathf.Sin(bobPhase) * bobWeight * 0.35f);

            var hfov = (fov + (Motor.Sprinting ? t.sprintFovKick : 0f)) * FovScale;
            var vfov = Camera.HorizontalToVerticalFieldOfView(hfov, playerCamera.aspect);
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, vfov, 1f - Mathf.Exp(-14f * dt));

            if (ev != MoveEvents.None) Moved?.Invoke(ev);
        }

        void SetHeight(float h)
        {
            body.height = h;
            body.center = new Vector3(0f, h * 0.5f, 0f);
        }

        bool RoomToStand(float standHeight)
        {
            if (body.height >= standHeight - 0.01f) return true;
            var top = transform.position + Vector3.up * (body.height - body.radius);
            return !Physics.SphereCast(top, body.radius * 0.95f, Vector3.up, out _, standHeight - body.height + 0.05f,
                ~(1 << Layers.Player), QueryTriggerInteraction.Ignore);
        }
    }
}
