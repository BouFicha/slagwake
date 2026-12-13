using System;

namespace Slagwake
{
    /// <summary>Health numbers with no Unity dependency, so the rules are unit-tested.</summary>
    [Serializable]
    public sealed class HealthPool
    {
        public float Max { get; }
        public float Current { get; private set; }
        public bool Dead => Current <= 0f;
        public float Fraction => Max > 0f ? Current / Max : 0f;

        public HealthPool(float max)
        {
            if (max <= 0f) throw new ArgumentOutOfRangeException(nameof(max), "Max health must be positive.");
            Max = max;
            Current = max;
        }

        /// <summary>Removes health. Returns how much was actually removed (0 once dead).</summary>
        public float Apply(float damage)
        {
            if (Dead || damage <= 0f || float.IsNaN(damage)) return 0f;
            var dealt = Math.Min(damage, Current);
            Current -= dealt;
            return dealt;
        }

        /// <summary>Adds health up to Max. Returns how much was added (0 when dead: no revives by healing).</summary>
        public float Heal(float amount)
        {
            if (Dead || amount <= 0f || float.IsNaN(amount)) return 0f;
            var healed = Math.Min(amount, Max - Current);
            Current += healed;
            return healed;
        }

        public void Reset() => Current = Max;
    }
}
