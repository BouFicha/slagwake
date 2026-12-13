using UnityEngine;

namespace Slagwake
{
    /// <summary>What every enemy has. Each enemy type adds its own tuning in a subclass.</summary>
    public abstract class EnemyData : ScriptableObject
    {
        public string displayName;
        public float maxHealth = 100f;
        public PooledFx deathFx;
        public AudioClip deathClip;
        [Tooltip("Leave the body where it fell instead of returning it to the pool.")]
        public bool keepCorpse = true;
    }
}
