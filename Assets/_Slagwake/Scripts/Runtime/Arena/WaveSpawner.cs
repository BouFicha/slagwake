using System;
using System.Collections.Generic;
using UnityEngine;

namespace Slagwake
{
    /// <summary>Runs an arena's waves: picks spawn points away from the player, telegraphs, spawns pooled enemies.</summary>
    public sealed class WaveSpawner : MonoBehaviour
    {
        [SerializeField] WaveSet waves;
        [SerializeField] Transform[] spawnPoints;
        [Tooltip("Plays at the spawn point (molten flash) so the player sees where enemies arrive.")]
        [SerializeField] PooledFx spawnFx;
        [SerializeField] float minDistanceFromPlayer = 10f;
        [SerializeField] bool startOnAwake = true;

        public event Action<int, int> WaveStarted; // index, total
        public event Action Cleared;
        public int Alive => alive.Count;
        public WaveRunner Runner { get; private set; }
        public Wave CurrentWave => Runner != null && waves.waves.Length > 0 ? waves.waves[Runner.WaveIndex] : null;

        readonly HashSet<Enemy> alive = new HashSet<Enemy>();
        readonly List<SpawnGroup> toSpawn = new List<SpawnGroup>();

        void Awake()
        {
            // Warm each prefab's pool to its largest wave count, so nothing instantiates mid-fight.
            var most = new Dictionary<Enemy, int>();
            foreach (var w in waves.waves)
            foreach (var g in w.groups)
                if (g.prefab) most[g.prefab] = Math.Max(most.TryGetValue(g.prefab, out var c) ? c : 0, g.count);
            foreach (var kv in most) EnemyPool.Warm(kv.Key, kv.Value);
            FxPool.Warm(spawnFx, 4);
            if (startOnAwake) Begin();
        }

        public void Begin() => Runner = new WaveRunner(waves.waves);

        void Update()
        {
            if (Runner == null || Runner.IsCleared) return;
            toSpawn.Clear();
            var ev = Runner.Tick(Time.deltaTime, alive.Count, toSpawn);
            if ((ev & WaveEvents.WaveStarted) != 0) WaveStarted?.Invoke(Runner.WaveIndex, Runner.WaveCount);
            foreach (var g in toSpawn) Spawn(g.prefab);
            if ((ev & WaveEvents.Cleared) != 0) Cleared?.Invoke();
        }

        void Spawn(Enemy prefab)
        {
            if (!prefab) return;
            var point = PickPoint();
            FxPool.Spawn(spawnFx, point.position, point.rotation);
            var e = EnemyPool.Spawn(prefab, point.position, point.rotation);
            alive.Add(e);
            e.Died -= OnDied;
            e.Died += OnDied;
        }

        void OnDied(Enemy e) => alive.Remove(e);

        Transform PickPoint()
        {
            var player = PlayerController.Current ? PlayerController.Current.transform.position : Vector3.zero;
            Transform best = spawnPoints[0];
            var bestScore = float.MinValue;
            foreach (var p in spawnPoints)
            {
                var d = Vector3.Distance(p.position, player);
                // far enough is good, then random so spawns don't repeat
                var score = (d >= minDistanceFromPlayer ? 100f : d) + UnityEngine.Random.value * 30f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }
    }
}
