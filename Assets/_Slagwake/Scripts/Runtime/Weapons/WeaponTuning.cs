using System;
using UnityEngine;

namespace Slagwake
{
    [Serializable]
    public sealed class WeaponTuning
    {
        [Header("Damage")]
        public float damage = 24f;
        public float range = 200f;
        [Tooltip("Half-angle of the random spread cone, degrees.")]
        public float spreadDegrees = 0.35f;

        [Header("Rate and ammo")]
        public bool automatic;
        [Tooltip("Seconds between shots.")]
        public float fireInterval = 0.13f;
        [Tooltip("A press this long before the gun is ready still fires: semi-auto never eats a click.")]
        public float inputBuffer = 0.12f;
        public int magazine = 14;
        public float reloadTime = 1.0f;
        public bool autoReloadWhenEmpty = true;

        [Header("Feel")]
        public float recoilPitch = 1.8f;
        public float recoilYaw = 0.45f;
        public float viewKick = 0.045f;
        public float fireTrauma = 0.07f;
        public float killTrauma = 0.22f;
        public float hitStopOnHit = 0.012f;
        public float hitStopOnKill = 0.055f;
    }
}
