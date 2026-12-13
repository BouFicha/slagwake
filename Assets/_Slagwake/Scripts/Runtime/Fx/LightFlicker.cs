using UnityEngine;

namespace Slagwake
{
    /// <summary>Fire and furnace light: intensity wanders with noise around its starting value.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class LightFlicker : MonoBehaviour
    {
        public float amount = 0.35f;
        public float speed = 6f;

        Light lamp;
        float baseIntensity, seed;

        void Awake()
        {
            lamp = GetComponent<Light>();
            baseIntensity = lamp.intensity;
            seed = Random.value * 100f;
        }

        void Update() => lamp.intensity = baseIntensity * (1f + (Mathf.PerlinNoise(seed, Time.time * speed) - 0.5f) * 2f * amount);
    }
}
