using System;
using UnityEngine;

namespace Slagwake
{
    public struct MoveInput
    {
        /// <summary>World-space wish direction on the ground plane, length 0..1.</summary>
        public Vector3 Wish;
        /// <summary>Where the player looks, flat. Sprint only counts when moving this way.</summary>
        public Vector3 Facing;
        public bool JumpPressed;
        public bool SprintHeld;
        public bool CrouchHeld;
        public bool Aiming;
    }

    [Flags]
    public enum MoveEvents
    {
        None = 0,
        Jumped = 1,
        Landed = 2,
        CrouchStarted = 4,
        CrouchEnded = 8,
        Footstep = 16,
    }

    /// <summary>
    /// Grounded movement rules with no Unity objects: walk, sprint, crouch, jump, slower while aiming.
    /// PlayerController feeds it input and ground state and moves the CharacterController.
    /// </summary>
    public sealed class MovementMotor
    {
        const float GroundStick = -2f;

        readonly MovementTuning t;
        float coyote, buffer, stride;

        public Vector3 Velocity;
        public bool Grounded { get; private set; }
        public bool Crouching { get; private set; }
        public bool Sprinting { get; private set; }
        /// <summary>Downward speed at the last landing, for camera dip and sound volume.</summary>
        public float LandingSpeed { get; private set; }

        public MovementMotor(MovementTuning tuning) => t = tuning ?? throw new ArgumentNullException(nameof(tuning));

        public void HitCeiling()
        {
            if (Velocity.y > 0f) Velocity.y = 0f;
        }

        /// <param name="roomToStand">False when something is overhead, so a crouching player stays down.</param>
        public MoveEvents Step(in MoveInput input, bool grounded, bool roomToStand, float dt)
        {
            var ev = MoveEvents.None;
            var fallSpeed = -Velocity.y;
            grounded &= Velocity.y <= 0.01f; // still rising from a jump: not grounded yet

            if (grounded && !Grounded)
            {
                ev |= MoveEvents.Landed;
                LandingSpeed = fallSpeed;
            }
            Grounded = grounded;
            coyote = grounded ? t.coyoteTime : coyote - dt;
            buffer = input.JumpPressed ? t.jumpBuffer : buffer - dt;

            // Crouch: hold to stay down; stand up only when there is room.
            var wantCrouch = input.CrouchHeld && grounded;
            if (wantCrouch && !Crouching) { Crouching = true; ev |= MoveEvents.CrouchStarted; }
            else if (!input.CrouchHeld && Crouching && roomToStand) { Crouching = false; ev |= MoveEvents.CrouchEnded; }

            var wish = Flat(input.Wish);
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            var forward = Flat(input.Facing).normalized;
            if (grounded)
                Sprinting = input.SprintHeld && !Crouching && !input.Aiming && Vector3.Dot(wish, forward) > 0.5f;

            var speed = Crouching ? t.crouchSpeed : Sprinting ? t.sprintSpeed : t.walkSpeed;
            if (input.Aiming) speed *= t.aimSpeedScale;

            var h = Flat(Velocity);
            var vy = Velocity.y;
            if (grounded)
            {
                var rate = wish.sqrMagnitude > 0.01f ? t.groundAccel : t.groundDecel;
                h = Vector3.MoveTowards(h, wish * speed, rate * dt);
            }
            else
            {
                // Air: a little steering, never faster than you left the ground (or walk speed).
                var cap = Mathf.Max(h.magnitude, t.walkSpeed);
                h += wish * (t.airAccel * dt);
                if (h.magnitude > cap) h = h.normalized * cap;
            }

            if (grounded && vy < 0f) vy = GroundStick;
            if (buffer > 0f && (grounded || coyote > 0f) && !Crouching)
            {
                buffer = coyote = 0f;
                vy = t.JumpVelocity;
                ev |= MoveEvents.Jumped;
            }
            if (!grounded || (ev & MoveEvents.Jumped) != 0)
                vy = Mathf.Max(vy + t.gravity * dt, -t.maxFallSpeed);

            // Footsteps: one event per stride of ground covered.
            if (grounded)
            {
                stride += h.magnitude * dt;
                var length = Crouching ? t.crouchStride : Sprinting ? t.sprintStride : t.walkStride;
                if (stride >= length)
                {
                    stride -= length;
                    ev |= MoveEvents.Footstep;
                }
            }

            Velocity = new Vector3(h.x, vy, h.z);
            return ev;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
