using System;

namespace Slagwake
{
    public enum TriggerResult { None, Fired, Empty }

    /// <summary>Ammo, reserve, fire rate, input buffer and reload. No Unity objects, so it's unit-tested.</summary>
    public sealed class WeaponState
    {
        readonly WeaponTuning t;
        float cooldown, buffered, reloadLeft;

        public int Ammo { get; private set; }
        public int Reserve { get; private set; }
        public int Magazine => t.magazine;
        public bool Reloading => reloadLeft > 0f;
        /// <summary>True while the gun can't fire yet after a shot (bolt cycling, slide returning).</summary>
        public bool Cycling => cooldown > 0f;
        /// <summary>0 right after a shot, 1 when the gun is ready again.</summary>
        public float Cycle01 => Cycling ? 1f - cooldown / t.fireInterval : 1f;
        /// <summary>0 at reload start, 1 when done.</summary>
        public float Reload01 => Reloading ? 1f - reloadLeft / t.reloadTime : 1f;

        public WeaponState(WeaponTuning tuning)
        {
            t = tuning ?? throw new ArgumentNullException(nameof(tuning));
            Ammo = t.magazine;
            Reserve = t.reserve;
        }

        public void Tick(float dt)
        {
            cooldown -= dt;
            buffered -= dt;
            if (!Reloading) return;
            reloadLeft -= dt;
            if (reloadLeft > 0f) return;
            var take = Math.Min(t.magazine - Ammo, Reserve);
            Ammo += take;
            Reserve -= take;
        }

        public TriggerResult Trigger(bool pressed, bool held)
        {
            if (pressed) buffered = t.inputBuffer;
            var wants = buffered > 0f || (t.automatic && held);
            if (!wants || Reloading) return TriggerResult.None;
            if (Ammo <= 0)
            {
                buffered = 0f;
                if (!pressed) return TriggerResult.None;
                StartReload();
                return TriggerResult.Empty;
            }
            if (cooldown > 0f) return TriggerResult.None;

            Ammo--;
            cooldown = t.fireInterval;
            buffered = 0f;
            if (Ammo == 0 && t.autoReloadWhenEmpty) StartReload();
            return TriggerResult.Fired;
        }

        public bool StartReload()
        {
            if (Reloading || Ammo >= t.magazine || Reserve <= 0) return false;
            reloadLeft = t.reloadTime;
            return true;
        }

        /// <summary>Stop a reload without refilling (switching weapons mid-reload).</summary>
        public void CancelReload() => reloadLeft = 0f;

        /// <summary>Pick up spare rounds. Returns how many were taken.</summary>
        public int AddReserve(int rounds, int max)
        {
            var take = Math.Max(0, Math.Min(rounds, max - Reserve));
            Reserve += take;
            return take;
        }
    }
}
