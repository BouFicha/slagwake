using NUnit.Framework;
using UnityEngine;

namespace Slagwake.Tests
{
    public class MovementMotorTests
    {
        const float Dt = 1f / 120f;
        static readonly Vector3 Fwd = new Vector3(0, 0, 1);
        static readonly Vector3 Right = new Vector3(1, 0, 0);

        static MoveInput Input(Vector3 wish = default, bool jump = false, bool sprint = false, bool crouch = false,
            bool aim = false) =>
            new MoveInput { Wish = wish, Facing = Fwd, JumpPressed = jump, SprintHeld = sprint, CrouchHeld = crouch, Aiming = aim };

        static float Flat(MovementMotor m) => new Vector3(m.Velocity.x, 0, m.Velocity.z).magnitude;

        /// <summary>Simple ground at y=0: integrates height so jumps land.</summary>
        sealed class Sim
        {
            public readonly MovementMotor M;
            public float Y, MaxY;
            public bool Room = true;
            public MoveEvents All;
            public int Steps;
            public Sim(MovementTuning t) => M = new MovementMotor(t);
            public bool Grounded => Y <= 0f;

            public MoveEvents Step(MoveInput i)
            {
                var ev = M.Step(i, Grounded, Room, Dt);
                Y = Mathf.Max(0f, Y + M.Velocity.y * Dt);
                MaxY = Mathf.Max(MaxY, Y);
                All |= ev;
                if ((ev & MoveEvents.Footstep) != 0) Steps++;
                return ev;
            }

            public void Run(float seconds, MoveInput i)
            {
                for (var s = 0f; s < seconds; s += Dt) Step(i);
            }
        }

        [Test]
        public void Walk_ReachesWalkSpeed()
        {
            var t = new MovementTuning();
            var sim = new Sim(t);
            sim.Run(0.5f, Input(Fwd));
            Assert.AreEqual(t.walkSpeed, Flat(sim.M), 0.01f);
        }

        [Test]
        public void Walk_StopsWhenInputReleased()
        {
            var sim = new Sim(new MovementTuning());
            sim.Run(0.5f, Input(Fwd));
            sim.Run(0.5f, Input());
            Assert.AreEqual(0f, Flat(sim.M), 0.01f);
        }

        [Test]
        public void Sprint_IsFasterForward_ButNotSideways()
        {
            var t = new MovementTuning();
            var fwd = new Sim(t);
            fwd.Run(0.6f, Input(Fwd, sprint: true));
            Assert.AreEqual(t.sprintSpeed, Flat(fwd.M), 0.01f);
            Assert.IsTrue(fwd.M.Sprinting);

            var side = new Sim(t);
            side.Run(0.6f, Input(Right, sprint: true));
            Assert.AreEqual(t.walkSpeed, Flat(side.M), 0.01f);
            Assert.IsFalse(side.M.Sprinting);
        }

        [Test]
        public void Aiming_SlowsDown_AndCancelsSprint()
        {
            var t = new MovementTuning();
            var sim = new Sim(t);
            sim.Run(0.6f, Input(Fwd, sprint: true, aim: true));
            Assert.IsFalse(sim.M.Sprinting);
            Assert.AreEqual(t.walkSpeed * t.aimSpeedScale, Flat(sim.M), 0.01f);
        }

        [Test]
        public void Crouch_IsSlow_AndStaysDownUnderCover()
        {
            var t = new MovementTuning();
            var sim = new Sim(t);
            sim.Run(0.6f, Input(Fwd, crouch: true));
            Assert.IsTrue(sim.M.Crouching);
            Assert.AreEqual(t.crouchSpeed, Flat(sim.M), 0.01f);

            sim.Room = false;
            sim.Run(0.2f, Input(Fwd));
            Assert.IsTrue(sim.M.Crouching, "no room overhead: stay crouched");
            sim.Room = true;
            sim.Step(Input(Fwd));
            Assert.IsFalse(sim.M.Crouching);
        }

        [Test]
        public void Crouch_CannotSprint()
        {
            var sim = new Sim(new MovementTuning());
            sim.Run(0.6f, Input(Fwd, sprint: true, crouch: true));
            Assert.IsFalse(sim.M.Sprinting);
        }

        [Test]
        public void Jump_ReachesConfiguredHeight_AndLands()
        {
            var t = new MovementTuning();
            var sim = new Sim(t);
            sim.Step(Input());
            sim.Step(Input(jump: true));
            Assert.IsTrue((sim.All & MoveEvents.Jumped) != 0);
            sim.Run(1.5f, Input());
            Assert.AreEqual(t.jumpHeight, sim.MaxY, 0.05f);
            Assert.IsTrue((sim.All & MoveEvents.Landed) != 0);
            Assert.IsTrue(sim.Grounded);
        }

        [Test]
        public void Jump_WhileCrouched_DoesNothing()
        {
            var sim = new Sim(new MovementTuning());
            sim.Run(0.1f, Input(crouch: true));
            sim.Run(0.3f, Input(jump: true, crouch: true));
            Assert.IsTrue(sim.M.Crouching);
            Assert.AreEqual(0f, sim.MaxY, 1e-4f);
        }

        [Test]
        public void Jump_BufferedBeforeLanding_FiresOnLanding()
        {
            var t = new MovementTuning();
            var sim = new Sim(t);
            sim.Step(Input());
            sim.Step(Input(jump: true));
            // fall until just above the ground, then press jump early
            while (!(sim.M.Velocity.y < 0f && sim.Y < 0.05f)) sim.Step(Input());
            sim.Step(Input(jump: true));
            var jumps = 0;
            for (var i = 0; i < 20; i++)
                if ((sim.Step(Input()) & MoveEvents.Jumped) != 0) jumps++;
            Assert.AreEqual(1, jumps);
        }

        [Test]
        public void Air_SteeringNeverAddsSpeed()
        {
            var t = new MovementTuning();
            var sim = new Sim(t);
            sim.Run(0.5f, Input(Fwd, sprint: true));
            sim.Step(Input(Fwd, jump: true, sprint: true));
            var takeoff = Flat(sim.M);
            for (var i = 0; i < 30; i++)
            {
                sim.Step(Input((Fwd + Right).normalized));
                Assert.LessOrEqual(Flat(sim.M), takeoff + 1e-3f);
            }
        }

        [Test]
        public void Footsteps_OnePerStride()
        {
            var t = new MovementTuning();
            var sim = new Sim(t);
            sim.Run(5f, Input(Fwd));
            var distance = t.walkSpeed * 5f; // a little less: acceleration at the start
            Assert.AreEqual(distance / t.walkStride, sim.Steps, 1.5f);
        }
    }
}
