using System;

namespace Slagwake
{
    public enum SoldierState { Patrol, Alert, Combat, Search, Dead }

    /// <summary>
    /// A soldier's decisions with no Unity objects: when he notices the player, when he shoots (reaction time,
    /// bursts, pauses), when he loses track and searches, when he moves. SoldierAI turns them into motion.
    /// </summary>
    public sealed class SoldierBrain
    {
        readonly SoldierTuning t;
        readonly Random rng;
        float reaction, shotTimer, pauseTimer, lostTimer, repositionTimer, flinch;
        int burstLeft;

        public SoldierState State { get; private set; }
        public bool Aiming => State == SoldierState.Combat;

        public SoldierBrain(SoldierTuning tuning, int seed)
        {
            t = tuning ?? throw new ArgumentNullException(nameof(tuning));
            rng = new Random(seed);
            burstLeft = NextBurst();
            repositionTimer = Range(t.repositionInterval.x, t.repositionInterval.y);
        }

        /// <summary>One AI step. Returns true when a shot should be fired now.</summary>
        /// <param name="sees">Clear line of sight to the player inside the senses.</param>
        /// <param name="alerted">Heard gunfire, was shot, or a comrade raised the alarm.</param>
        public bool Tick(float dt, bool sees, bool alerted)
        {
            if (State == SoldierState.Dead) return false;
            flinch -= dt;
            if (sees)
            {
                if (State != SoldierState.Combat)
                {
                    reaction = State == SoldierState.Patrol ? t.reactionTime : t.reactionTime * 0.5f;
                    State = SoldierState.Combat;
                }
                lostTimer = 0f;
            }
            else if (State == SoldierState.Combat)
            {
                lostTimer += dt;
                if (lostTimer > t.loseSightTime) State = SoldierState.Search;
            }
            else if (alerted && State == SoldierState.Patrol) State = SoldierState.Alert;

            if (State != SoldierState.Combat) return false;
            if (reaction > 0f)
            {
                reaction -= dt;
                return false;
            }
            if (pauseTimer > 0f)
            {
                pauseTimer -= dt;
                if (pauseTimer <= 0f) burstLeft = NextBurst();
                return false;
            }
            shotTimer -= dt;
            if (shotTimer > 0f || !sees || flinch > 0f) return false;
            shotTimer = t.shotInterval;
            if (--burstLeft <= 0) pauseTimer = Range(t.burstPause.x, t.burstPause.y);
            return true;
        }

        /// <summary>Time to move to a new firing position (only in combat).</summary>
        public bool WantsReposition(float dt)
        {
            if (State != SoldierState.Combat) return false;
            repositionTimer -= dt;
            if (repositionTimer > 0f) return false;
            repositionTimer = Range(t.repositionInterval.x, t.repositionInterval.y);
            return true;
        }

        /// <summary>He was hit: stop shooting for a moment, and know where the player is.</summary>
        public void Hurt()
        {
            flinch = t.flinchTime;
            if (State == SoldierState.Patrol) State = SoldierState.Alert;
        }

        /// <summary>He reached the last known position without finding anyone: stay alert.</summary>
        public void SearchDone()
        {
            if (State == SoldierState.Search) State = SoldierState.Alert;
        }

        public void Die() => State = SoldierState.Dead;

        int NextBurst() => rng.Next(t.burst.x, t.burst.y + 1);
        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}
