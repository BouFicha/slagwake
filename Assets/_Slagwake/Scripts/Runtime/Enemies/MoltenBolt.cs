using UnityEngine;

namespace Slagwake
{
    /// <summary>A slow glowing enemy shot. Slow on purpose: you're meant to see it and move.</summary>
    public sealed class MoltenBolt : PooledFx
    {
        [SerializeField] float radius = 0.2f;
        [SerializeField] PooledFx impactFx;

        Vector3 velocity;
        float damage;
        GameObject source;

        public void Launch(Vector3 direction, float speed, float boltDamage, GameObject owner)
        {
            velocity = direction.normalized * speed;
            damage = boltDamage;
            source = owner;
            transform.rotation = Quaternion.LookRotation(velocity);
        }

        protected override void Update()
        {
            var step = velocity * Time.deltaTime;
            var dist = step.magnitude;
            if (dist > 0f && Physics.SphereCast(transform.position, radius, step / dist, out var hit, dist,
                    Layers.EnemyShots, QueryTriggerInteraction.Ignore))
            {
                var target = hit.collider.GetComponentInParent<IDamageable>();
                target?.TakeHit(new Hit
                {
                    Damage = damage, Point = hit.point, Normal = hit.normal, Direction = velocity.normalized, Source = source,
                });
                FxPool.Spawn(impactFx, hit.point, Quaternion.LookRotation(hit.normal));
                Release();
                return;
            }
            transform.position += step;
            base.Update(); // lifetime
        }
    }
}
