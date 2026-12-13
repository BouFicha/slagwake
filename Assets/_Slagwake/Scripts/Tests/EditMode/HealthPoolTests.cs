using NUnit.Framework;

namespace Slagwake.Tests
{
    public class HealthPoolTests
    {
        [Test]
        public void Damage_IsCappedAtRemainingHealth()
        {
            var h = new HealthPool(50);
            Assert.AreEqual(30, h.Apply(30));
            Assert.AreEqual(20, h.Apply(999));
            Assert.IsTrue(h.Dead);
        }

        [Test]
        public void DeadPool_IgnoresDamageAndHealing()
        {
            var h = new HealthPool(10);
            h.Apply(10);
            Assert.AreEqual(0, h.Apply(5));
            Assert.AreEqual(0, h.Heal(5));
            Assert.AreEqual(0, h.Current);
        }

        [Test]
        public void NegativeOrNaNDamage_DoesNothing()
        {
            var h = new HealthPool(10);
            Assert.AreEqual(0, h.Apply(-5));
            Assert.AreEqual(0, h.Apply(float.NaN));
            Assert.AreEqual(10, h.Current);
        }

        [Test]
        public void Heal_StopsAtMax()
        {
            var h = new HealthPool(100);
            h.Apply(30);
            Assert.AreEqual(30, h.Heal(80));
            Assert.AreEqual(1f, h.Fraction);
        }

        [Test]
        public void NonPositiveMax_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new HealthPool(0));
        }
    }
}
