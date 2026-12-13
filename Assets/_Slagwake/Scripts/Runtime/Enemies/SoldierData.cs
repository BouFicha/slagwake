using System;
using UnityEngine;

namespace Slagwake
{
    [Serializable]
    public sealed class SoldierTuning
    {
        [Header("Movement (m/s)")]
        public float walkSpeed = 1.6f;
        public float runSpeed = 4.0f;
        public float turnSpeed = 300f;

        [Header("Senses")]
        public float sightRange = 45f;
        [Tooltip("Full width of the view cone while calm, degrees. Alerted soldiers see all around.")]
        public float sightAngle = 120f;
        public float hearingRange = 45f;
        [Tooltip("Seconds without sight of the player before searching his last known position.")]
        public float loseSightTime = 4f;

        [Header("Shooting")]
        [Tooltip("Seconds from first sight to first shot (halved when already alerted).")]
        public float reactionTime = 0.8f;
        public float shotInterval = 0.11f;
        public Vector2Int burst = new Vector2Int(3, 5);
        public Vector2 burstPause = new Vector2(0.9f, 1.9f);
        public float damage = 8f;
        [Tooltip("Spread half-angle in degrees at rest; grows with range and with the player's speed.")]
        public float spread = 1.8f;
        public float spreadPerMetre = 0.03f;
        public float spreadVsMovingTarget = 1.2f;

        [Header("Positioning")]
        public Vector2 repositionInterval = new Vector2(3f, 6.5f);
        public Vector2 preferredRange = new Vector2(8f, 26f);
        [Tooltip("Seconds a hit stops him shooting.")]
        public float flinchTime = 0.35f;
    }

    [CreateAssetMenu(menuName = "Slagwake/Soldier", fileName = "Soldier")]
    public sealed class SoldierData : EnemyData
    {
        public SoldierTuning tuning = new SoldierTuning();
        public AudioClip fireClip;
        public Tracer tracer;
        public PooledFx impactFx;
    }
}
