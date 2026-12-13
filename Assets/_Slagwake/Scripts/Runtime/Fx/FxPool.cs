using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;

namespace Slagwake
{
    /// <summary>One pool per effect prefab. Nothing is instantiated during combat once the pools are warm.</summary>
    public static class FxPool
    {
        static readonly Dictionary<PooledFx, ObjectPool<PooledFx>> pools = new Dictionary<PooledFx, ObjectPool<PooledFx>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pools.Clear(); // works with "Enter Play Mode without domain reload"
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        static void OnSceneUnloaded(Scene _) => pools.Clear(); // pooled objects died with the scene

        public static T Spawn<T>(T prefab, Vector3 position, Quaternion rotation) where T : PooledFx
        {
            if (!prefab) return null;
            var item = PoolFor(prefab).Get();
            item.transform.SetPositionAndRotation(position, rotation);
            item.Play();
            return (T)item;
        }

        /// <summary>Instantiate and park some copies up front, so the first shots don't hitch. Plays nothing.</summary>
        public static void Warm(PooledFx prefab, int count)
        {
            if (!prefab) return;
            var pool = PoolFor(prefab);
            var items = new List<PooledFx>(count);
            for (var i = 0; i < count; i++) items.Add(pool.Get());
            foreach (var i in items) pool.Release(i);
        }

        static ObjectPool<PooledFx> PoolFor(PooledFx prefab)
        {
            if (pools.TryGetValue(prefab, out var pool)) return pool;
            ObjectPool<PooledFx> created = null;
            created = new ObjectPool<PooledFx>(
                () =>
                {
                    var fx = Object.Instantiate(prefab);
                    fx.Owner = created;
                    return fx;
                },
                fx => fx.gameObject.SetActive(true),
                fx => fx.gameObject.SetActive(false),
                fx => { if (fx) Object.Destroy(fx.gameObject); },
                collectionCheck: false, defaultCapacity: 16, maxSize: 256);
            pools[prefab] = created;
            return created;
        }
    }
}
