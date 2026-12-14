using NUnit.Framework;
using UnityEngine;

namespace Slagwake.Tests
{
    public class WeaponFeelTests
    {
        // ---------------------------------------------------------------- springs

        [Test]
        public void Spring_SettlesOnTarget()
        {
            var s = new Spring3();
            for (var i = 0; i < 120; i++) s.Step(Vector3.one, 300f, 30f, 1f / 60f);
            Assert.Less((s.Value - Vector3.one).magnitude, 1e-3f);
        }

        [Test]
        public void Spring_Underdamped_OvershootsOnce_ThenSettles()
        {
            var s = new Spring3();
            s.Impulse(new Vector3(0f, 0f, -2f));
            var min = 0f;
            var max = 0f;
            for (var i = 0; i < 240; i++)
            {
                s.Step(Vector3.zero, 400f, 16f, 1f / 120f);
                min = Mathf.Min(min, s.Value.z);
                max = Mathf.Max(max, s.Value.z);
            }
            Assert.Less(min, -0.03f, "kicked back");
            Assert.Greater(max, 0.002f, "swings past rest: the snap that sells recoil");
            Assert.Less(Mathf.Abs(s.Value.z), 1e-3f);
        }

        [Test]
        public void Spring_StableWithLongFrames()
        {
            var s = new Spring3();
            for (var i = 0; i < 20; i++) s.Step(Vector3.one, 900f, 40f, 0.25f);
            Assert.Less((s.Value - Vector3.one).magnitude, 0.01f, "substeps keep a hitch from blowing it up");
        }

        // ---------------------------------------------------------------- weapon moves

        static void AssertRest(WeaponMoves.Pose p, string what)
        {
            Assert.Less(p.Position.magnitude, 1e-4f, what + " position");
            Assert.Less(p.Euler.magnitude, 0.01f, what + " angles");
            Assert.AreEqual(0f, p.BoltLift, 1e-4f, what + " bolt lift");
            Assert.AreEqual(0f, p.BoltBack, 1e-4f, what + " bolt back");
            Assert.AreEqual(0f, p.Magazine, 1e-4f, what + " magazine");
            Assert.AreEqual(ClipState.None, p.Clip, what + " clip");
            Assert.IsTrue(p.HandBlend < 1e-4f ? p.HandFrom == HandSpot.Grip : p.HandTo == HandSpot.Grip, what + " hand on the grip");
        }

        [Test]
        public void Moves_StartAndEndAtRest()
        {
            foreach (var t in new[] { 0f, 1f })
            {
                AssertRest(WeaponMoves.BoltCycle(t), $"bolt cycle t={t}");
                AssertRest(WeaponMoves.RifleReload(t), $"rifle reload t={t}");
                AssertRest(WeaponMoves.PistolReload(t), $"pistol reload t={t}");
            }
            Assert.AreEqual(0f, WeaponMoves.SlideKick(0f), 1e-4f);
            Assert.AreEqual(0f, WeaponMoves.SlideKick(1f), 1e-4f);
            AssertRest(WeaponMoves.Lower(0f), "raised");
        }

        [Test]
        public void BoltCycle_HandOnKnob_WhileTheBoltMoves()
        {
            for (var t = 0f; t <= 1f; t += 0.01f)
            {
                var p = WeaponMoves.BoltCycle(t);
                if (p.BoltLift > 0.001f || p.BoltBack > 0.001f)
                    Assert.IsTrue(p.HandFrom == HandSpot.Bolt && p.HandTo == HandSpot.Bolt, $"hand on the knob at t={t}");
                Assert.IsFalse(p.BoltBack > 0.01f && p.BoltLift < 0.99f, $"the bolt only slides with the handle up, t={t}");
            }
            Assert.AreEqual(1f, WeaponMoves.BoltCycle(WeaponMoves.BoltEjectAt).BoltBack, 0.15f, "the case leaves near full travel");
        }

        [Test]
        public void RifleReload_RoundsGoDown_OnlyWithTheClipSeatedAndTheBoltOpen()
        {
            var seated = false;
            for (var t = 0f; t <= 1f; t += 0.005f)
            {
                var p = WeaponMoves.RifleReload(t);
                if (p.Clip == ClipState.Seated)
                {
                    seated = true;
                    Assert.Greater(p.BoltBack, 0.99f, $"bolt open while the clip is in the guide, t={t}");
                }
                if (p.RoundsDown > 0f && p.RoundsDown < 1f) Assert.AreEqual(ClipState.Seated, p.Clip, $"t={t}");
            }
            Assert.IsTrue(seated);
        }

        [Test]
        public void Crossed_FiresOncePerPass()
        {
            Assert.IsTrue(WeaponMoves.Crossed(0.39f, 0.41f, WeaponMoves.BoltEjectAt));
            Assert.IsFalse(WeaponMoves.Crossed(0.41f, 0.45f, WeaponMoves.BoltEjectAt));
            Assert.IsFalse(WeaponMoves.Crossed(0.30f, 0.39f, WeaponMoves.BoltEjectAt));
        }

        // ---------------------------------------------------------------- arm IK

        static Vector3 Rotate(Quaternion q, Vector3 pivot, Vector3 p) => pivot + q * (p - pivot);

        [Test]
        public void ArmIK_WristReachesTarget_BonesKeepTheirLength_ElbowTowardPole()
        {
            var a = new Vector3(0.2f, -0.2f, -0.1f);
            var b = new Vector3(0.25f, -0.4f, 0.12f);
            var c = new Vector3(0.12f, -0.3f, 0.35f);
            var target = new Vector3(0.05f, -0.12f, 0.3f);
            var pole = new Vector3(0.6f, -0.6f, 0.1f);
            ArmIK.Solve(a, b, c, target, pole, out var upper, out var lower);
            var b2 = Rotate(upper, a, b);
            var c2 = Rotate(lower, b2, Rotate(upper, a, c));
            Assert.Less((c2 - target).magnitude, 1e-4f, "wrist on target");
            Assert.AreEqual((b - a).magnitude, (b2 - a).magnitude, 1e-4f);
            Assert.AreEqual((c - b).magnitude, (c2 - b2).magnitude, 1e-4f);
            var dir = (target - a).normalized;
            var elbowSide = (b2 - a) - dir * Vector3.Dot(b2 - a, dir);
            var poleSide = (pole - a) - dir * Vector3.Dot(pole - a, dir);
            Assert.Greater(Vector3.Dot(elbowSide, poleSide), 0f, "elbow bends toward the pole");
        }

        [Test]
        public void ArmIK_OutOfReach_StretchesStraightTowardTarget()
        {
            var a = Vector3.zero;
            var b = new Vector3(0f, -0.27f, 0f);
            var c = new Vector3(0.2f, -0.4f, 0f);
            var target = new Vector3(0f, 0f, 2f);
            ArmIK.Solve(a, b, c, target, new Vector3(1f, 0f, 0f), out var upper, out var lower);
            var c2 = Rotate(lower, Rotate(upper, a, b), Rotate(upper, a, c));
            Assert.Greater(Vector3.Dot(c2.normalized, Vector3.forward), 0.999f);
        }

        [Test]
        public void ArmIK_AtRest_ChangesNothing()
        {
            var a = new Vector3(0.2f, -0.2f, -0.1f);
            var b = new Vector3(0.25f, -0.4f, 0.12f);
            var c = new Vector3(0.12f, -0.3f, 0.35f);
            ArmIK.Solve(a, b, c, c, a + (b - a) * 2f, out var upper, out var lower);
            Assert.Less((Rotate(upper, a, b) - b).magnitude, 1e-3f);
            Assert.Less((Rotate(lower, b, c) - c).magnitude, 1e-3f);
        }
    }
}
