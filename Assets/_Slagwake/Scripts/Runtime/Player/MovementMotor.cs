using System;
using UnityEngine;

namespace Slagwake
{
    public struct MoveInput
    {
        /// <summary>World-space wish direction on the ground plane, length 0..1.</summary>
        public Vector3 Wish;
        /// <summary>Where the player looks; dash goes this way when there's no move input.</summary>
        public Vector3 Facing;
        public bool JumpPressed;
        public bool DashPressed;
        public bool SlideHeld;
    }

    [Flags]
    public enum MoveEvents
    {
        None = 0,
        Jumped = 1,
        AirJumped = 2,
        Dashed = 4,
        SlideStarted = 8,
        SlideEnded = 16,
        Landed = 32,
    }

    /// <summary>
    /// Movement rules with no Unity objects: velocity in, velocity out.
    /// PlayerController feeds it input and ground state and moves the CharacterController.
    /// </summary>
    public sealed class MovementMotor
    {
        const float GroundStick = -2f;

        readonly MovementTuning t;
        float coyote, buffer, dashTime, dashCooldown;
        Vector3 dashDir;

        public Vector3 Velocity;
        public bool Grounded { get; private set; }
        public bool Sliding { get; private set; }
        public bool Dashing => dashTime > 0f;
        public int AirJumpsLeft { get; private set; }
        /// <summary>0 = dash ready, 1 = just used. For the HUD.</summary>
        public float DashCooldown01 => t.dashCooldown > 0f ? Mathf.Clamp01(dashCooldown / t.dashCooldown) : 0f;

        public MovementMotor(MovementTuning tuning)
        {
            t = tuning ?? throw new ArgumentNullException(nameof(tuning));
            AirJumpsLeft = t.airJumps;
        }

        public void HitCeiling()
        {
            if (Velocity.y > 0f) Velocity.y = 0f;
        }

        public MoveEvents Step(in MoveInput input, bool grounded, float dt)
        {
            var ev = MoveEvents.None;
            grounded &= Velocity.y <= 0.01f; // still rising from a jump: not grounded yet

            if (grounded && !Grounded) ev |= MoveEvents.Landed;
            Grounded = grounded;
            if (grounded)
            {
                coyote = t.coyoteTime;
                AirJumpsLeft = t.airJumps;
            }
            else coyote -= dt;
            buffer = input.JumpPressed ? t.jumpBuffer : buffer - dt;
            dashCooldown -= dt;

            var wish = Flat(input.Wish);
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            var h = Flat(Velocity);
            var vy = Velocity.y;

            // Dash: a short flat burst, then exit at dashExitSpeed so momentum carries.
            if (input.DashPressed && dashCooldown <= 0f)
            {
                dashDir = wish.sqrMagnitude > 0.01f ? wish.normalized : Flat(input.Facing).normalized;
                if (dashDir.sqrMagnitude < 0.01f) dashDir = Vector3.forward;
                dashTime = t.dashDuration;
                dashCooldown = t.dashCooldown;
                ev |= MoveEvents.Dashed;
                if (Sliding) { Sliding = false; ev |= MoveEvents.SlideEnded; }
            }
            if (dashTime > 0f)
            {
                dashTime -= dt;
                Velocity = dashDir * (dashTime > 0f ? t.dashSpeed : t.dashExitSpeed);
                return ev;
            }

            // Slide: needs speed to start; a boost up to a cap, then friction.
            var speed = h.magnitude;
            if (!Sliding && grounded && input.SlideHeld && speed >= t.slideMinSpeed)
            {
                Sliding = true;
                ev |= MoveEvents.SlideStarted;
                speed = Mathf.Min(speed + t.slideBoost, Mathf.Max(speed, t.slideMaxSpeed));
                h = h.normalized * speed;
            }
            else if (Sliding && (!input.SlideHeld || (grounded && speed < t.slideMinSpeed * 0.6f)))
            {
                Sliding = false;
                ev |= MoveEvents.SlideEnded;
            }

            if (Sliding && grounded)
            {
                speed = Mathf.Max(0f, speed - t.slideFriction * dt);
                var dir = h.normalized;
                if (wish.sqrMagnitude > 0.01f) dir = Vector3.Lerp(dir, wish.normalized, t.slideSteer * dt).normalized;
                h = dir * speed;
            }
            else if (grounded)
            {
                var target = wish * t.runSpeed;
                var rate = speed > t.runSpeed + 0.01f ? t.overspeedDecel
                    : wish.sqrMagnitude > 0.01f ? t.groundAccel : t.groundDecel;
                h = Vector3.MoveTowards(h, target, rate * dt);
            }
            else
            {
                // Air: steer freely, keep momentum above run speed, but never add to it.
                var cap = Mathf.Max(speed, t.runSpeed);
                h += wish * (t.airAccel * dt);
                if (h.magnitude > cap) h = h.normalized * cap;
            }

            // Vertical
            if (grounded && vy < 0f) vy = GroundStick;
            if (buffer > 0f && (grounded || coyote > 0f))
            {
                vy = t.JumpVelocity;
                buffer = coyote = 0f;
                ev |= MoveEvents.Jumped;
                if (Sliding) { Sliding = false; ev |= MoveEvents.SlideEnded; } // slide-jump keeps the speed
            }
            else if (input.JumpPressed && !grounded && AirJumpsLeft > 0)
            {
                vy = t.AirJumpVelocity;
                AirJumpsLeft--;
                buffer = 0f;
                ev |= MoveEvents.AirJumped;
                // An air jump lets you change direction without losing speed.
                if (wish.sqrMagnitude > 0.01f) h = wish.normalized * Mathf.Max(h.magnitude, t.runSpeed * wish.magnitude);
            }
            if (!grounded || (ev & (MoveEvents.Jumped | MoveEvents.AirJumped)) != 0)
                vy = Mathf.Max(vy + t.gravity * dt, -t.maxFallSpeed);

            Velocity = new Vector3(h.x, vy, h.z);
            return ev;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
