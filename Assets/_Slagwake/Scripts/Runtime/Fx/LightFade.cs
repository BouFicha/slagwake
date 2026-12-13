using UnityEngine;

namespace Slagwake
{
    /// <summary>A light that flashes on when enabled and fades out (explosions).</summary>
    [RequireComponent(typeof(Light))]
    public sealed class LightFade : MonoBehaviour
    {
        [SerializeField] float duration = 0.8f;

        Light lamp;
        float start, age;

        void Awake()
        {
            lamp = GetComponent<Light>();
            start = lamp.intensity;
        }

        void OnEnable() => age = 0f;

        void Update()
        {
            age += Time.deltaTime;
            var k = Mathf.Clamp01(1f - age / duration);
            lamp.intensity = start * k * k;
        }
    }
}
