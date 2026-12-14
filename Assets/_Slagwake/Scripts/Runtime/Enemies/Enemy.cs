using System;
using UnityEngine;
using UnityEngine.Pool;

namespace Slagwake
{
    /// <summary>
    /// Shared enemy lifecycle: health from data, death effect, back to the pool.
    /// Behaviour (ScrapDrone, ...) sits next to it and resets itself in OnEnable.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class Enemy : MonoBehaviour
    {
        [SerializeField] EnemyData data;

        public EnemyData Data => data;
        Health health;
        /// <summary>Resolved on first use: sibling components (SoldierAI) may wake before this one.</summary>
        public Health Health => health ? health : health = GetComponent<Health>();
        /// <summary>Any enemy died. Spawners count it, the run awards slag.</summary>
        public static event Action<Enemy> AnyDied;
        public event Action<Enemy> Died;

        internal IObjectPool<Enemy> Owner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => AnyDied = null;

        void Awake()
        {
            Health.Configure(data.maxHealth);
            Health.Died += OnDied;
        }

        void OnEnable() => Health.ResetHealth();

        public bool Dead => Health.Pool.Dead;
        /// <summary>The shot (or blast) that killed him: where his body is pushed when it falls.</summary>
        public Hit LastHit { get; private set; }

        void OnDied(Hit hit)
        {
            LastHit = hit;
            if (data.deathFx) FxPool.Spawn(data.deathFx, transform.position, Quaternion.LookRotation(-hit.Direction));
            if (data.deathClip) AudioSource.PlayClipAtPoint(data.deathClip, transform.position);
            Died?.Invoke(this);
            AnyDied?.Invoke(this);
            if (data.keepCorpse) return; // the body stays; its behaviour plays the death
            if (Owner != null) Owner.Release(this);
            else gameObject.SetActive(false);
        }
    }
}
