using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// The front beyond the hills: now and then a gun flashes low on the horizon (a shadowless directional light
    /// from that side) and its thunder rolls in seconds later, muffled by distance.
    /// </summary>
    public sealed class DistantGuns : MonoBehaviour
    {
        public Light glow;
        public AudioSource thunder;
        public AudioClip[] booms;
        public float glowIntensity = 0.4f;
        [Tooltip("Seconds between guns; keep the shortest above the longest sound delay.")]
        public Vector2 interval = new Vector2(5f, 15f);
        public Vector2 soundDelay = new Vector2(1.5f, 4f);

        float next, flashAt = -100f, boomAt = -1f;

        void OnEnable()
        {
            next = Time.time + Random.Range(1f, interval.x);
            if (glow) glow.enabled = false;
        }

        void Update()
        {
            var t = Time.time;
            if (t >= next)
            {
                flashAt = t;
                boomAt = t + Random.Range(soundDelay.x, soundDelay.y);
                next = t + Random.Range(interval.x, interval.y);
            }
            if (glow)
            {
                var age = t - flashAt;
                var k = age < 0.8f ? Mathf.Exp(-age * 6f) * (0.6f + 0.4f * Mathf.PerlinNoise(age * 25f, flashAt)) : 0f;
                glow.enabled = k > 0.01f;
                glow.intensity = glowIntensity * k;
            }
            if (boomAt >= 0f && t >= boomAt && thunder && booms.Length > 0)
            {
                boomAt = -1f;
                thunder.pitch = Random.Range(0.55f, 0.8f);
                thunder.PlayOneShot(booms[Random.Range(0, booms.Length)], Random.Range(0.5f, 1f));
            }
        }
    }
}
