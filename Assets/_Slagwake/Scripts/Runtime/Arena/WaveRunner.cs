using System;
using System.Collections.Generic;

namespace Slagwake
{
    [Flags]
    public enum WaveEvents { None = 0, WaveStarted = 1, Cleared = 2 }

    /// <summary>
    /// Arena pacing with no Unity objects: wait, spawn a wave's enemies one by one, wait until they're dead, next wave.
    /// </summary>
    public sealed class WaveRunner
    {
        enum Phase { Waiting, Spawning, Fighting, Cleared }

        readonly Wave[] waves;
        readonly Queue<SpawnGroup> pending = new Queue<SpawnGroup>();
        Phase phase;
        float timer;

        public int WaveIndex { get; private set; }
        public int WaveCount => waves.Length;
        public bool IsCleared => phase == Phase.Cleared;
        public int PendingSpawns => pending.Count;

        public WaveRunner(Wave[] waves)
        {
            this.waves = waves ?? Array.Empty<Wave>();
            phase = this.waves.Length == 0 ? Phase.Cleared : Phase.Waiting;
            if (phase == Phase.Waiting) timer = this.waves[0].delayBefore;
        }

        /// <param name="alive">Enemies of this arena still alive.</param>
        /// <param name="spawns">Groups to spawn one enemy from this tick (filled, not cleared).</param>
        public WaveEvents Tick(float dt, int alive, List<SpawnGroup> spawns)
        {
            var ev = WaveEvents.None;
            switch (phase)
            {
                case Phase.Waiting:
                    timer -= dt;
                    if (timer > 0f) break;
                    foreach (var g in waves[WaveIndex].groups)
                        for (var i = 0; i < g.count; i++) pending.Enqueue(g);
                    phase = Phase.Spawning;
                    timer = 0f;
                    ev |= WaveEvents.WaveStarted;
                    goto case Phase.Spawning;

                case Phase.Spawning:
                    timer -= dt;
                    while (timer <= 0f && pending.Count > 0)
                    {
                        var g = pending.Dequeue();
                        spawns.Add(g);
                        timer += Math.Max(0f, g.interval);
                    }
                    if (pending.Count == 0) phase = Phase.Fighting;
                    break;

                case Phase.Fighting:
                    if (alive > 0) break;
                    WaveIndex++;
                    if (WaveIndex >= waves.Length)
                    {
                        phase = Phase.Cleared;
                        WaveIndex = waves.Length - 1;
                        ev |= WaveEvents.Cleared;
                    }
                    else
                    {
                        phase = Phase.Waiting;
                        timer = waves[WaveIndex].delayBefore;
                    }
                    break;
            }
            return ev;
        }
    }
}
