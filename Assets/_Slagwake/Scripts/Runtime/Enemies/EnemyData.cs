using System;
using UnityEngine;

namespace Slagwake
{
    /// <summary>What every enemy has. Each enemy type adds its own tuning in a subclass.</summary>
    public abstract class EnemyData : ScriptableObject
    {
        public string displayName;
        public float maxHealth = 60f;
        public PooledFx deathFx;
        public AudioClip deathClip;
        public int slag = 5;
    }

    [Serializable]
    public sealed class DroneTuning
    {
        [Header("Movement")]
        public float hoverHeight = 3.6f;
        public float preferredRange = 13f;
        public float rangeTolerance = 3f;
        public float moveSpeed = 7f;
        public float strafeSpeed = 6.5f;
        public float acceleration = 16f;
        public Vector2 strafeSwitchSeconds = new Vector2(1.1f, 2.6f);
        public float separation = 3f;

        [Header("Attack")]
        public float firstShotDelay = 1.2f;
        public float fireInterval = 1.9f;
        public float fireIntervalJitter = 0.5f;
        [Tooltip("The eye glows bright this long before each shot, so the player can react.")]
        public float telegraphTime = 0.45f;
        public float boltSpeed = 17f;
        public float boltDamage = 12f;

        [Header("Reactions")]
        public float flinchImpulse = 5f;
        public float flinchDamping = 6f;
    }

    [CreateAssetMenu(menuName = "Slagwake/Enemies/Scrap Drone", fileName = "ScrapDrone")]
    public sealed class DroneData : EnemyData
    {
        public DroneTuning tuning = new DroneTuning();
        public MoltenBolt bolt;
        public AudioClip telegraphClip;
        public AudioClip fireClip;
    }
}
