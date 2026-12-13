using NUnit.Framework;
using UnityEngine;

namespace Slagwake.Tests
{
    public class SoldierBrainTests
    {
        const float Dt = 1f / 60f;

        static SoldierTuning T() => new SoldierTuning
        {
            reactionTime = 0.5f, shotInterval = 0.1f, burst = new Vector2Int(3, 3), burstPause = new Vector2(1f, 1f),
            loseSightTime = 2f, flinchTime = 0.3f,
        };

        static int Shots(SoldierBrain b, float seconds, bool sees, bool alerted = false)
        {
            var n = 0;
            for (var s = 0f; s < seconds; s += Dt)
                if (b.Tick(Dt, sees, alerted)) n++;
            return n;
        }

        [Test]
        public void WaitsReactionTime_BeforeFirstShot()
        {
            var b = new SoldierBrain(T(), 1);
            Assert.AreEqual(0, Shots(b, 0.45f, true));
            Assert.AreEqual(SoldierState.Combat, b.State);
            Assert.Greater(Shots(b, 0.2f, true), 0);
        }

        [Test]
        public void FiresInBursts_ThenPauses()
        {
            var b = new SoldierBrain(T(), 1);
            Shots(b, 0.5f, true);
            Assert.AreEqual(3, Shots(b, 0.6f, true), "one burst of three");
            Assert.AreEqual(0, Shots(b, 0.5f, true), "then a pause");
        }

        [Test]
        public void NeverShoots_WithoutLineOfSight()
        {
            var b = new SoldierBrain(T(), 1);
            Shots(b, 0.6f, true);
            Assert.AreEqual(0, Shots(b, 1f, false));
        }

        [Test]
        public void Gunfire_Alerts_AndAlertedSoldiersReactFaster()
        {
            var b = new SoldierBrain(T(), 1);
            b.Tick(Dt, false, true);
            Assert.AreEqual(SoldierState.Alert, b.State);
            Assert.Greater(Shots(b, 0.3f, true), 0, "half reaction time when already alert");
        }

        [Test]
        public void LosingSight_LeadsToSearch_ThenAlert()
        {
            var b = new SoldierBrain(T(), 1);
            Shots(b, 0.6f, true);
            Shots(b, 2.1f, false);
            Assert.AreEqual(SoldierState.Search, b.State);
            b.SearchDone();
            Assert.AreEqual(SoldierState.Alert, b.State);
        }

        [Test]
        public void BeingHit_StopsShootingBriefly()
        {
            var b = new SoldierBrain(T(), 1);
            Shots(b, 0.5f, true);
            b.Hurt();
            Assert.AreEqual(0, Shots(b, 0.25f, true));
        }

        [Test]
        public void Dead_DoesNothing()
        {
            var b = new SoldierBrain(T(), 1);
            b.Die();
            Assert.AreEqual(0, Shots(b, 2f, true));
            Assert.IsFalse(b.WantsReposition(10f));
        }
    }
}
