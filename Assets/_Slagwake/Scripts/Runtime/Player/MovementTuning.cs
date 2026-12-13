using System;
using UnityEngine;

namespace Slagwake
{
    /// <summary>Every movement number. Plain class so tests can build one; the asset below wraps it for the editor.</summary>
    [Serializable]
    public sealed class MovementTuning
    {
        [Header("Run (always fast: there is no sprint key)")]
        public float runSpeed = 9.5f;
        public float groundAccel = 90f;
        public float groundDecel = 70f;
        [Tooltip("How fast speed above runSpeed bleeds off on the ground, so dash and slide-jump momentum carries.")]
        public float overspeedDecel = 18f;

        [Header("Air")]
        public float airAccel = 30f;
        public float gravity = -32f;
        public float maxFallSpeed = 45f;
        public float jumpHeight = 1.6f;
        public float airJumpHeight = 1.25f;
        public int airJumps = 1;
        public float coyoteTime = 0.12f;
        public float jumpBuffer = 0.12f;

        [Header("Dash")]
        public float dashSpeed = 27f;
        public float dashDuration = 0.14f;
        public float dashCooldown = 0.75f;
        public float dashExitSpeed = 14f;

        [Header("Slide")]
        public float slideMinSpeed = 6f;
        public float slideBoost = 4.5f;
        public float slideMaxSpeed = 17f;
        public float slideFriction = 5f;
        public float slideSteer = 2.5f;

        [Header("Body and camera")]
        public float standHeight = 1.8f;
        public float slideHeight = 0.9f;
        public float eyeHeight = 1.62f;
        public float slideEyeHeight = 0.75f;
        [Tooltip("Horizontal field of view in degrees.")]
        public float baseFov = 100f;
        public float maxFovKick = 12f;
        public float mouseSensitivity = 0.08f;
        public float gamepadLookSpeed = 220f;

        public float JumpVelocity => Mathf.Sqrt(2f * -gravity * jumpHeight);
        public float AirJumpVelocity => Mathf.Sqrt(2f * -gravity * airJumpHeight);
    }

    [CreateAssetMenu(menuName = "Slagwake/Movement Settings", fileName = "MovementSettings")]
    public sealed class MovementSettings : ScriptableObject
    {
        public MovementTuning tuning = new MovementTuning();
    }
}
