using UnityEngine;

namespace Slagwake
{
    /// <summary>Health comes back after a few seconds without taking damage.</summary>
    [RequireComponent(typeof(Health))]
    public sealed class HealthRegen : MonoBehaviour
    {
        [SerializeField] float delay = 5f;
        [SerializeField] float perSecond = 22f;

        Health health;
        float quietFor;

        void Awake()
        {
            health = GetComponent<Health>();
            health.Damaged += (_, __) => quietFor = 0f;
        }

        void Update()
        {
            if (health.Pool.Dead) return;
            quietFor += Time.deltaTime;
            if (quietFor >= delay && health.Pool.Fraction < 1f) health.Heal(perSecond * Time.deltaTime);
        }
    }
}
