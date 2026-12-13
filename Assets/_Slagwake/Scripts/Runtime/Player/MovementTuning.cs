using System;
using UnityEngine;

namespace Slagwake
{
    /// <summary>Every movement number. Plain class so tests can build one; the asset below wraps it for the editor.</summary>
    [Serializable]
    public sealed class MovementTuning
    {
        [Header("Ground")]
        public float walkSpeed = 4.2f;
        public float sprintSpeed = 6.8f;
        public float crouchSpeed = 2.2f;
        [Tooltip("Speed multiplier while aiming down sights.")]
        public float aimSpeedScale = 0.6f;
        public float groundAccel = 38f;
        public float groundDecel = 30f;

        [Header("Air")]
        public float airAccel = 6f;
        public float gravity = -22f;
        public float maxFallSpeed = 40f;
        public float jumpHeight = 1.0f;
        public float coyoteTime = 0.1f;
        public float jumpBuffer = 0.1f;

        [Header("Footsteps (metres between steps)")]
        public float walkStride = 1.8f;
        public float sprintStride = 2.5f;
        public float crouchStride = 1.1f;

        [Header("Body and camera")]
        public float standHeight = 1.8f;
        public float crouchHeight = 1.15f;
        public float eyeHeight = 1.65f;
        public float crouchEyeHeight = 1.0f;
        [Tooltip("Extra horizontal degrees while sprinting.")]
        public float sprintFovKick = 6f;
        [Tooltip("Camera bob height while walking, metres.")]
        public float headBob = 0.022f;
        public float mouseSensitivity = 0.08f;
        public float gamepadLookSpeed = 200f;

        public float JumpVelocity => Mathf.Sqrt(2f * -gravity * jumpHeight);
    }
}
