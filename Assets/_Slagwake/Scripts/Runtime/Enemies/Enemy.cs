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
        public Health Health { get; private set; }
        /// <summary>Any enemy died. Spawners count it, the run awards slag.</summary>
        public static event Action<Enemy> AnyDied;
        public event Action<Enemy> Died;

        internal IObjectPool<Enemy> Owner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => AnyDied = null;

        void Awake()
        {
            Health = GetComponent<Health>();
            Health.Configure(data.maxHealth);
            Health.Died += OnDied;
        }

        void OnEnable() => Health.ResetHealth();

        void OnDied(Hit hit)
        {
            FxPool.Spawn(data.deathFx, transform.position, Quaternion.LookRotation(-hit.Direction));
            if (data.deathClip) AudioSource.PlayClipAtPoint(data.deathClip, transform.position);
            Died?.Invoke(this);
            AnyDied?.Invoke(this);
            if (Owner != null) Owner.Release(this);
            else gameObject.SetActive(false);
        }
    }
}
