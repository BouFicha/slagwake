using NUnit.Framework;

namespace Slagwake.Tests
{
    public class WeaponStateTests
    {
        static WeaponTuning Semi() => new WeaponTuning { automatic = false, fireInterval = 0.1f, inputBuffer = 0.12f, magazine = 3, reserve = 30, reloadTime = 1f };

        [Test]
        public void Fire_UsesAmmo_AndRespectsFireInterval()
        {
            var w = new WeaponState(Semi());
            Assert.AreEqual(TriggerResult.Fired, w.Trigger(true, true));
            Assert.AreEqual(2, w.Ammo);
            w.Tick(0.05f);
            Assert.AreEqual(TriggerResult.None, w.Trigger(false, true), "held, semi-auto: no second shot");
        }

        [Test]
        public void EarlyClick_IsBuffered_NotEaten()
        {
            var w = new WeaponState(Semi());
            w.Trigger(true, true);
            w.Tick(0.05f);
            Assert.AreEqual(TriggerResult.None, w.Trigger(true, true), "still cooling down");
            w.Tick(0.06f);
            Assert.AreEqual(TriggerResult.Fired, w.Trigger(false, false), "buffered click fires when ready");
        }

        [Test]
        public void BufferedClick_Expires()
        {
            var w = new WeaponState(new WeaponTuning { fireInterval = 0.5f, inputBuffer = 0.1f, magazine = 5 });
            w.Trigger(true, true);
            w.Tick(0.2f);
            w.Trigger(true, true);
            w.Tick(0.4f);
            Assert.AreEqual(TriggerResult.None, w.Trigger(false, false));
        }

        [Test]
        public void Automatic_FiresWhileHeld()
        {
            var t = Semi();
            t.automatic = true;
            var w = new WeaponState(t);
            w.Trigger(true, true);
            w.Tick(0.11f);
            Assert.AreEqual(TriggerResult.Fired, w.Trigger(false, true));
        }

        [Test]
        public void LastShot_AutoReloads_AndRefills()
        {
            var w = new WeaponState(Semi());
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(TriggerResult.Fired, w.Trigger(true, true));
                w.Tick(0.11f);
            }
            Assert.IsTrue(w.Reloading);
            Assert.AreEqual(TriggerResult.None, w.Trigger(true, true), "can't fire mid-reload");
            w.Tick(1f);
            Assert.IsFalse(w.Reloading);
            Assert.AreEqual(3, w.Ammo);
        }

        [Test]
        public void EmptyTrigger_StartsReload_WhenAutoReloadIsOff()
        {
            var t = Semi();
            t.autoReloadWhenEmpty = false;
            t.magazine = 1;
            var w = new WeaponState(t);
            w.Trigger(true, true);
            w.Tick(0.2f);
            Assert.AreEqual(TriggerResult.Empty, w.Trigger(true, true));
            Assert.IsTrue(w.Reloading);
        }

        [Test]
        public void Reload_RefusedWhenFull()
        {
            var w = new WeaponState(Semi());
            Assert.IsFalse(w.StartReload());
        }

        [Test]
        public void Reload_TakesRoundsFromReserve()
        {
            var t = Semi();
            t.reserve = 4;
            var w = new WeaponState(t);
            w.Trigger(true, true);
            w.Tick(0.11f);
            w.Trigger(true, true);
            Assert.IsTrue(w.StartReload());
            w.Tick(1.01f);
            Assert.AreEqual(3, w.Ammo);
            Assert.AreEqual(2, w.Reserve);
        }

        [Test]
        public void Reload_PartialWhenReserveRunsLow_AndRefusedWhenEmpty()
        {
            var t = Semi();
            t.reserve = 1;
            t.autoReloadWhenEmpty = false;
            var w = new WeaponState(t);
            for (var i = 0; i < 3; i++) { w.Trigger(true, true); w.Tick(0.11f); }
            Assert.IsTrue(w.StartReload());
            w.Tick(1.01f);
            Assert.AreEqual(1, w.Ammo);
            Assert.AreEqual(0, w.Reserve);
            w.Trigger(true, true);
            w.Tick(0.11f);
            Assert.IsFalse(w.StartReload(), "nothing left to load");
        }

        [Test]
        public void CancelReload_DoesNotRefill()
        {
            var w = new WeaponState(Semi());
            w.Trigger(true, true);
            w.StartReload();
            w.CancelReload();
            w.Tick(2f);
            Assert.AreEqual(2, w.Ammo);
            Assert.IsFalse(w.Reloading);
        }

        [Test]
        public void AddReserve_StopsAtTheCap()
        {
            var w = new WeaponState(Semi());
            Assert.AreEqual(5, w.AddReserve(20, 35));
            Assert.AreEqual(35, w.Reserve);
        }
    }
}
