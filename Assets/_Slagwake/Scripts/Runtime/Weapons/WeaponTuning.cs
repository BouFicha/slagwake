using System;
using UnityEngine;

namespace Slagwake
{
    [Serializable]
    public sealed class WeaponTuning
    {
        [Header("Damage")]
        public float damage = 34f;
        [Tooltip("Damage multiplier for head hits (HitZone).")]
        public float headMultiplier = 2.2f;
        public float range = 300f;

        [Header("Accuracy (half-angle of the random cone, degrees)")]
        public float hipSpread = 1.2f;
        public float aimSpread = 0.1f;
        [Tooltip("Extra spread at full walking speed.")]
        public float moveSpread = 1.5f;

        [Header("Rate and ammo")]
        public bool automatic;
        [Tooltip("Seconds between shots (for a bolt action: the bolt cycle).")]
        public float fireInterval = 0.16f;
        [Tooltip("A press this long before the gun is ready still fires: semi-auto never eats a click.")]
        public float inputBuffer = 0.12f;
        public int magazine = 8;
        [Tooltip("Spare rounds carried at the start of a mission.")]
        public int reserve = 32;
        public float reloadTime = 1.6f;
        public bool autoReloadWhenEmpty = true;

        [Header("Aiming")]
        [Tooltip("Seconds to raise the sights.")]
        public float aimTime = 0.2f;
        [Tooltip("Field of view multiplier when fully aimed: 0.3 is about a 3.5x scope.")]
        public float aimFovScale = 0.85f;
        [Tooltip("Show the scope overlay and hide the gun when fully aimed.")]
        public bool scoped;

        [Header("Feel")]
        public float recoilPitch = 2f;
        public float recoilYaw = 0.5f;
        public float viewKick = 0.03f;
        public float fireTrauma = 0.08f;
        public float killTrauma = 0.1f;
    }
}
