using UnityEngine;

namespace Slagwake
{
    /// <summary>How the gun is worked: a bolt by hand after each shot (loaded from clips), or a self-loading slide.</summary>
    public enum WeaponAction { Bolt, Slide }

    [CreateAssetMenu(menuName = "Slagwake/Weapon", fileName = "Weapon")]
    public sealed class WeaponData : ScriptableObject
    {
        public string displayName = "Weapon";
        public WeaponTuning tuning = new WeaponTuning();
        public WeaponAction action = WeaponAction.Slide;

        [Header("Effects (pooled)")]
        public Tracer tracer;
        public PooledFx impactFx;
        public PooledFx enemyImpactFx;

        [Header("Audio")]
        public AudioClip fireClip;
        public AudioClip hitClip;
        public AudioClip killClip;
        public AudioClip emptyClip;
        [Tooltip("Bolt handle up and the bolt drawn back.")]
        public AudioClip boltOpenClip;
        [Tooltip("Bolt run forward and the handle turned down.")]
        public AudioClip boltCloseClip;
        [Tooltip("A clip or magazine going in.")]
        public AudioClip loadClip;
        [Tooltip("The empty magazine dropping out.")]
        public AudioClip unloadClip;
        [Tooltip("The slide let go after a magazine change.")]
        public AudioClip releaseClip;
    }
}
