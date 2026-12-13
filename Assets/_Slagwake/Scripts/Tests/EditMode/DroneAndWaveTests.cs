using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Slagwake.Tests
{
    public class DroneBrainTests
    {
        static readonly DroneTuning T = new DroneTuning();

        [Test]
        public void FarAway_ClosesIn()
        {
            var v = DroneBrain.DesiredVelocity(T, new Vector3(0, T.hoverHeight, 0), new Vector3(0, 0, 40), 0f, 1f);
            Assert.Greater(v.z, 0f);
        }

        [Test]
        public void TooClose_BacksOff()
        {
            var v = DroneBrain.DesiredVelocity(T, new Vector3(0, T.hoverHeight, 0), new Vector3(0, 0, 2), 0f, 1f);
            Assert.Less(v.z, 0f);
        }

        [Test]
        public void AtRange_OnlyCircles()
        {
            var v = DroneBrain.DesiredVelocity(T, new Vector3(0, T.hoverHeight, 0), new Vector3(0, 0, T.preferredRange), 0f, 1f);
            Assert.AreEqual(0f, v.z, 1e-4f);
            Assert.AreEqual(T.strafeSpeed, Mathf.Abs(v.x), 1e-4f);
            Assert.AreEqual(0f, v.y, 1e-4f, "already at hover height");
        }

        [Test]
        public void BelowHoverHeight_Climbs()
        {
            var v = DroneBrain.DesiredVelocity(T, new Vector3(0, 0.5f, 0), new Vector3(0, 0, T.preferredRange), 0f, 1f);
            Assert.Greater(v.y, 0f);
        }
    }

    public class FireCycleTests
    {
        [Test]
        public void Telegraphs_ThenFires_ThenWaitsTheInterval()
        {
            var f = new FireCycle(1f);
            Assert.AreEqual(FireStep.None, f.Tick(0.5f, true, 2f, 0.4f));
            Assert.AreEqual(FireStep.TelegraphStarted, f.Tick(0.6f, true, 2f, 0.4f));
            Assert.AreEqual(FireStep.None, f.Tick(0.2f, true, 2f, 0.4f));
            Assert.AreEqual(FireStep.Fire, f.Tick(0.25f, true, 2f, 0.4f));
            Assert.AreEqual(FireStep.None, f.Tick(1.5f, true, 2f, 0.4f));
            Assert.AreEqual(FireStep.TelegraphStarted, f.Tick(0.6f, true, 2f, 0.4f));
        }

        [Test]
        public void NoLineOfSight_PausesTheCountdown()
        {
            var f = new FireCycle(1f);
            Assert.AreEqual(FireStep.None, f.Tick(5f, false, 2f, 0.4f));
            Assert.AreEqual(FireStep.None, f.Tick(0.9f, true, 2f, 0.4f));
        }
    }

    public class WaveRunnerTests
    {
        static Wave W(float delay, params (int count, float interval)[] groups)
        {
            var w = new Wave { delayBefore = delay, groups = new SpawnGroup[groups.Length] };
            for (var i = 0; i < groups.Length; i++) w.groups[i] = new SpawnGroup { count = groups[i].count, interval = groups[i].interval };
            return w;
        }

        [Test]
        public void WaitsDelay_ThenSpawnsOneByOne()
        {
            var r = new WaveRunner(new[] { W(1f, (3, 0.5f)) });
            var s = new List<SpawnGroup>();
            Assert.AreEqual(WaveEvents.None, r.Tick(0.9f, 0, s));
            Assert.AreEqual(WaveEvents.WaveStarted, r.Tick(0.2f, 0, s));
            Assert.AreEqual(1, s.Count, "first enemy right away");
            r.Tick(0.5f, 1, s);
            r.Tick(0.5f, 2, s);
            Assert.AreEqual(3, s.Count);
        }

        [Test]
        public void NextWave_OnlyAfterAllDead_ThenCleared()
        {
            var r = new WaveRunner(new[] { W(0f, (1, 0f)), W(0f, (2, 0f)) });
            var s = new List<SpawnGroup>();
            r.Tick(0.01f, 0, s);
            Assert.AreEqual(1, s.Count);
            Assert.AreEqual(WaveEvents.None, r.Tick(5f, 1, s), "still one alive");
            r.Tick(0.01f, 0, s); // wave 1 dead -> waiting for wave 2
            Assert.AreEqual(WaveEvents.WaveStarted, r.Tick(0.01f, 0, s));
            Assert.AreEqual(3, s.Count, "both of wave 2 at once with interval 0");
            r.Tick(0.01f, 2, s);
            Assert.AreEqual(WaveEvents.Cleared, r.Tick(0.01f, 0, s));
            Assert.IsTrue(r.IsCleared);
        }

        [Test]
        public void NoWaves_IsClearedImmediately()
        {
            Assert.IsTrue(new WaveRunner(new Wave[0]).IsCleared);
        }
    }
}
