using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;

namespace Slagwake
{
    /// <summary>One pool per enemy prefab, so waves never instantiate mid-fight once warm.</summary>
    public static class EnemyPool
    {
        static readonly Dictionary<Enemy, ObjectPool<Enemy>> pools = new Dictionary<Enemy, ObjectPool<Enemy>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pools.Clear();
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        static void OnSceneUnloaded(Scene _) => pools.Clear();

        public static Enemy Spawn(Enemy prefab, Vector3 position, Quaternion rotation)
        {
            var pool = PoolFor(prefab);
            var e = pool.Get();
            e.transform.SetPositionAndRotation(position, rotation);
            e.gameObject.SetActive(true); // OnEnable resets health and behaviour at the new position
            return e;
        }

        public static void Warm(Enemy prefab, int count)
        {
            var pool = PoolFor(prefab);
            var items = new List<Enemy>(count);
            for (var i = 0; i < count; i++) items.Add(pool.Get());
            foreach (var e in items) pool.Release(e);
        }

        static ObjectPool<Enemy> PoolFor(Enemy prefab)
        {
            if (pools.TryGetValue(prefab, out var pool)) return pool;
            ObjectPool<Enemy> created = null;
            created = new ObjectPool<Enemy>(
                () =>
                {
                    var e = Object.Instantiate(prefab);
                    e.gameObject.SetActive(false);
                    e.Owner = created;
                    return e;
                },
                actionOnGet: null, // Spawn activates after positioning
                actionOnRelease: e => e.gameObject.SetActive(false),
                actionOnDestroy: e => { if (e) Object.Destroy(e.gameObject); },
                collectionCheck: false, defaultCapacity: 8, maxSize: 64);
            pools[prefab] = created;
            return created;
        }
    }
}
