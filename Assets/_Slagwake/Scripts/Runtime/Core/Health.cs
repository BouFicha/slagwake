using System;
using UnityEngine;

namespace Slagwake
{
    /// <summary>Health for the player and enemies. Raises events; other components react (flinch, HUD, death).</summary>
    public sealed class Health : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] float max = 100f;

        public HealthPool Pool { get; private set; }
        public event Action<Hit, HitResult> Damaged;
        public event Action<Hit> Died;
        public event Action<float> Healed;

        void Awake() => Pool = new HealthPool(max);

        /// <summary>For spawners that set health from data before enabling the object.</summary>
        public void Configure(float maxHealth)
        {
            max = maxHealth;
            Pool = new HealthPool(maxHealth);
        }

        public void ResetHealth() => Pool.Reset();

        public HitResult TakeHit(in Hit hit)
        {
            var dealt = Pool.Apply(hit.Damage);
            if (dealt <= 0f) return HitResult.None;
            var result = new HitResult(dealt, Pool.Dead);
            Damaged?.Invoke(hit, result);
            if (result.Killed) Died?.Invoke(hit);
            return result;
        }

        public void Heal(float amount)
        {
            var healed = Pool.Heal(amount);
            if (healed > 0f) Healed?.Invoke(healed);
        }
    }
}
