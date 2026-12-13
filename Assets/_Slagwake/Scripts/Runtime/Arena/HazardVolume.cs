using System.Collections.Generic;
using UnityEngine;

namespace Slagwake
{
    /// <summary>Molten metal: hurts anything damageable standing in it, in ticks so feedback isn't spammed.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class HazardVolume : MonoBehaviour
    {
        [SerializeField] float damagePerSecond = 40f;
        [SerializeField] float tick = 0.25f;

        readonly Dictionary<Collider, float> next = new Dictionary<Collider, float>();

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerStay(Collider other)
        {
            if (next.TryGetValue(other, out var t) && Time.time < t) return;
            next[other] = Time.time + tick;
            var target = other.GetComponentInParent<IDamageable>();
            target?.TakeHit(new Hit
            {
                Damage = damagePerSecond * tick, Point = other.transform.position, Normal = Vector3.up,
                Direction = Vector3.down, Source = gameObject,
            });
        }

        void OnTriggerExit(Collider other) => next.Remove(other);
    }
}
