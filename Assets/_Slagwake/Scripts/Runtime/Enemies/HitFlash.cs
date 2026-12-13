using UnityEngine;

namespace Slagwake
{
    /// <summary>Flashes the enemy's materials white for a moment when it takes damage: the clearest "I hit it" signal.</summary>
    [RequireComponent(typeof(Health))]
    public sealed class HitFlash : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] float duration = 0.07f;
        [SerializeField] Color flash = new Color(2.5f, 2.5f, 2.5f);

        Renderer[] renderers;
        MaterialPropertyBlock block;
        float left;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            block = new MaterialPropertyBlock();
            GetComponent<Health>().Damaged += (_, __) => Set(duration);
        }

        void OnDisable() => Set(0f);

        void Update()
        {
            if (left <= 0f) return;
            left -= Time.unscaledDeltaTime; // flash is visible even during hit-stop
            if (left <= 0f) Set(0f);
        }

        void Set(float seconds)
        {
            left = seconds;
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (seconds > 0f)
                {
                    block.SetColor(BaseColor, flash);
                    block.SetColor(EmissionColor, flash);
                    r.SetPropertyBlock(block);
                }
                else r.SetPropertyBlock(null);
            }
        }
    }
}
