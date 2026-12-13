using UnityEngine;

namespace Slagwake
{
    /// <summary>One hit: who dealt it, how much, and where it landed.</summary>
    public struct Hit
    {
        public float Damage;
        public Vector3 Point;
        public Vector3 Normal;
        public Vector3 Direction;
        public GameObject Source;
        /// <summary>Landed on a head HitZone.</summary>
        public bool Head;
    }

    public readonly struct HitResult
    {
        public readonly float Dealt;
        public readonly bool Killed;

        public HitResult(float dealt, bool killed)
        {
            Dealt = dealt;
            Killed = killed;
        }

        public static readonly HitResult None = new HitResult(0f, false);
    }

    /// <summary>Anything a shot can hurt. Look it up with GetComponentInParent from the collider hit.</summary>
    public interface IDamageable
    {
        HitResult TakeHit(in Hit hit);
    }
}
