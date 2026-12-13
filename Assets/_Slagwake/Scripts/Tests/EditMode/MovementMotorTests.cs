using NUnit.Framework;
using UnityEngine;

namespace Slagwake.Tests
{
    public class MovementMotorTests
    {
        const float Dt = 1f / 120f;
        static readonly Vector3 Fwd = new Vector3(0, 0, 1);

        static MoveInput Input(Vector3 wish = default, bool jump = false, bool dash = false, bool slide = false) =>
            new MoveInput { Wish = wish, Facing = Fwd, JumpPressed = jump, DashPressed = dash, SlideHeld = slide };

        static float Flat(MovementMotor m) => new Vector3(m.Velocity.x, 0, m.Velocity.z).magnitude;

        /// <summary>Simple ground at y=0: integrates height so jumps land.</summary>
        sealed class Sim
        {
            public readonly MovementMotor M;
            public float Y;
            public Sim(MovementTuning t) => M = new MovementMotor(t);
            public bool Grounded => Y <= 0f;

            public MoveEvents Step(MoveInput i)
            {
                var ev = M.Step(i, Grounded, Dt);
                Y = Mathf.Max(0f, Y + M.Velocity.y * Dt);
                return ev;
            }

            public void Run(float seconds, MoveInput i)
            {
                for (var s = 0f; s < seconds; s += Dt) Step(i);
            }
        }

        [Test]
        public void Ground_ReachesRunSpeedQuickly()
        {
            var t = new MovementTuning();
            var sim = new Sim(t);
            sim.Run(0.2f, Input(Fwd));
            Assert.AreEqual(t.runSpeed, Flat(sim.M), 0.01f);
        }

        [Test]
        public void Ground_StopsWhenInputReleased()
        {
            var sim = new Sim(new MovementTuning());
            sim.Run(0.3f, Input(Fwd));
            sim.Run(0.3f, Input());
            Assert.AreEqual(0f, Flat(sim.M), 0.01f);
        }

        [Test]
        public void Jump_ReachesConfiguredHeight()
        {
            var t = new MovementTuning();
            var sim = new Sim(t);
            sim.Step(Input());
            Assert.IsTrue((sim.Step(Input(jump: true)) & MoveEvents.Jumped) != 0);
            var apex = 0f;
            for (var i = 0; i < 240; i++)
            {
                sim.Step(Input());
                apex = Mathf.Max(apex, sim.Y);
            }
            Assert.AreEqual(t.jumpHeight, apex, t.jumpHeight * 0.05f);
            Assert.IsTrue(sim.Grounded, "lands again");
        }

        [Test]
        public void CoyoteTime_AllowsGroundJumpJustAfterLeavingALedge()
        {
            var t = new MovementTuning();
            var m = new MovementMotor(t);
            m.Step(Input(), true, Dt);
            m.Step(Input(), false, t.coyoteTime * 0.5f);
            Assert.IsTrue((m.Step(Input(jump: true), false, Dt) & MoveEvents.Jumped) != 0);
            Assert.AreEqual(t.airJumps, m.AirJumpsLeft, "coyote jump does not spend the air jump");
        }

        [Test]
        public void AfterCoyoteTime_JumpBecomesAirJump()
        {
            var t = new MovementTuning();
            var m = new MovementMotor(t);
            m.Step(Input(), true, Dt);
            m.Step(Input(), false, t.coyoteTime + 0.05f);
            Assert.IsTrue((m.Step(Input(jump: true), false, Dt) & MoveEvents.AirJumped) != 0);
        }

        [Test]
        public void AirJumps_AreLimited()
        {
            var t = new MovementTuning { airJumps = 1 };
            var m = new MovementMotor(t);
            m.Step(Input(), false, 0.5f);
            Assert.IsTrue((m.Step(Input(jump: true), false, Dt) & MoveEvents.AirJumped) != 0);
            m.Step(Input(), false, 0.3f);
            Assert.AreEqual(MoveEvents.None, m.Step(Input(jump: true), false, Dt) & (MoveEvents.AirJumped | MoveEvents.Jumped));
        }

        [Test]
        public void JumpBuffer_JumpsOnLanding()
        {
            var t = new MovementTuning { airJumps = 0 };
            var m = new MovementMotor(t);
            m.Velocity = new Vector3(0, -5, 0);
            m.Step(Input(jump: true), false, t.jumpBuffer * 0.5f); // pressed just before landing
            Assert.IsTrue((m.Step(Input(), true, Dt) & MoveEvents.Jumped) != 0);
        }

        [Test]
        public void Dash_BurstsThenExitsAtExitSpeed_AndRespectsCooldown()
        {
            var t = new MovementTuning();
            var m = new MovementMotor(t);
            Assert.IsTrue((m.Step(Input(dash: true), true, Dt) & MoveEvents.Dashed) != 0);
            Assert.AreEqual(t.dashSpeed, Flat(m), 0.01f);
            Assert.AreEqual(Fwd, m.Velocity.normalized, "no input: dash goes where you look");
            for (var s = 0f; s < t.dashDuration; s += Dt) m.Step(Input(), true, Dt);
            Assert.IsFalse(m.Dashing);
            Assert.AreEqual(MoveEvents.None, m.Step(Input(dash: true), true, Dt) & MoveEvents.Dashed, "on cooldown");
        }

        [Test]
        public void Slide_NeedsSpeed_AndBoostIsCapped()
        {
            var t = new MovementTuning();
            var m = new MovementMotor(t);
            Assert.AreEqual(MoveEvents.None, m.Step(Input(slide: true), true, Dt) & MoveEvents.SlideStarted, "standing still");

            m.Velocity = Fwd * t.runSpeed;
            Assert.IsTrue((m.Step(Input(Fwd, slide: true), true, Dt) & MoveEvents.SlideStarted) != 0);
            Assert.Greater(Flat(m), t.runSpeed);

            m.Step(Input(Fwd), true, Dt); // release
            m.Velocity = Fwd * t.slideMaxSpeed;
            m.Step(Input(Fwd, slide: true), true, Dt);
            Assert.LessOrEqual(Flat(m), t.slideMaxSpeed + 0.01f, "re-sliding at max speed adds nothing");
        }

        [Test]
        public void SlideJump_KeepsMomentumInTheAir()
        {
            var t = new MovementTuning();
            var sim = new Sim(t);
            sim.M.Velocity = Fwd * t.runSpeed;
            sim.Step(Input(Fwd, slide: true));
            var before = Flat(sim.M);
            sim.Step(Input(Fwd, jump: true, slide: true));
            sim.Run(0.3f, Input(Fwd));
            Assert.AreEqual(before, Flat(sim.M), 0.05f);
        }

        [Test]
        public void AirControl_NeverAddsSpeedAboveTheCap()
        {
            var t = new MovementTuning();
            var m = new MovementMotor(t);
            m.Velocity = Fwd * 15f;
            for (var i = 0; i < 60; i++) m.Step(Input(Fwd), false, Dt);
            Assert.LessOrEqual(Flat(m), 15f + 0.001f);
        }

        [Test]
        public void FallSpeed_IsClamped()
        {
            var t = new MovementTuning();
            var m = new MovementMotor(t);
            for (var i = 0; i < 1000; i++) m.Step(Input(), false, Dt);
            Assert.AreEqual(-t.maxFallSpeed, m.Velocity.y, 0.01f);
        }
    }
}
