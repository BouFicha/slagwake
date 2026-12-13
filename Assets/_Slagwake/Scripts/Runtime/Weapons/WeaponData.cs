using UnityEngine;

namespace Slagwake
{
    [CreateAssetMenu(menuName = "Slagwake/Weapon", fileName = "Weapon")]
    public sealed class WeaponData : ScriptableObject
    {
        public string displayName = "Weapon";
        public WeaponTuning tuning = new WeaponTuning();

        [Header("Effects (pooled)")]
        public Tracer tracer;
        public PooledFx impactFx;
        public PooledFx enemyImpactFx;

        [Header("Audio")]
        public AudioClip fireClip;
        public AudioClip hitClip;
        public AudioClip killClip;
        public AudioClip reloadClip;
        public AudioClip emptyClip;
        [Tooltip("Bolt or slide working after each shot.")]
        public AudioClip cycleClip;
    }
}
