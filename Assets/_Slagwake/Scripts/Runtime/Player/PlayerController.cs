using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Slagwake
{
    /// <summary>
    /// First-person body. Hierarchy: Player (this, CharacterController, Health) > CameraPivot (pitch, eye height)
    /// > Camera (CameraRig: recoil and shake) > Viewmodel.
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
        /// <summary>Raised after each move step that had an event (jump, dash, landing...), for audio and viewmodel.</summary>
        public event Action<MoveEvents> Moved;
        /// <summary>Look input this frame in degrees, for viewmodel sway.</summary>
        public Vector2 LookDelta { get; private set; }

        CharacterController body;
        float yaw, pitch, eye;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            var t = settings.tuning;
            Motor = new MovementMotor(t);
            Inputs = new PlayerInputs(actions ? actions : InputSystem.actions);
            yaw = transform.eulerAngles.y;
            eye = t.eyeHeight;
            SetHeight(t.standHeight);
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

        void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f) return; // paused
            var t = settings.tuning;

            LookDelta = Inputs.LookDegrees(t.mouseSensitivity, t.gamepadLookSpeed, Time.unscaledDeltaTime);
            yaw += LookDelta.x;
            pitch = Mathf.Clamp(pitch - LookDelta.y, -89f, 89f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            var m = Inputs.Move;
            var input = new MoveInput
            {
                Wish = transform.right * m.x + transform.forward * m.y,
                Facing = transform.forward,
                JumpPressed = Inputs.JumpPressed,
                DashPressed = Inputs.DashPressed,
                SlideHeld = Inputs.SlideHeld,
            };
            var ev = Motor.Step(input, body.isGrounded, dt);
            if ((body.Move(Motor.Velocity * dt) & CollisionFlags.Above) != 0) Motor.HitCeiling();

            // Crouch the capsule while sliding; only stand up when there is room.
            var target = Motor.Sliding || !RoomToStand(t.standHeight) ? t.slideHeight : t.standHeight;
            SetHeight(Mathf.MoveTowards(body.height, target, 10f * dt));
            eye = Mathf.Lerp(eye, Motor.Sliding ? t.slideEyeHeight : t.eyeHeight, 1f - Mathf.Exp(-14f * dt));
            cameraPivot.localPosition = new Vector3(0f, eye, 0f);

            // FOV widens with speed above run speed: dash and slide feel fast.
            var flat = new Vector3(Motor.Velocity.x, 0f, Motor.Velocity.z).magnitude;
            var kick = Mathf.InverseLerp(t.runSpeed, t.dashSpeed, flat) * t.maxFovKick;
            var vfov = Camera.HorizontalToVerticalFieldOfView(t.baseFov + kick, playerCamera.aspect);
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, vfov, 1f - Mathf.Exp(-10f * dt));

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
                ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
