using UnityEngine;

namespace Slagwake
{
    /// <summary>Recoil and screen shake on the camera, layered on top of the pivot's aim.</summary>
    public sealed class CameraRig : MonoBehaviour
    {
        [Tooltip("Recoil spring: stiffness, damping. Kicks rise over a few frames and settle without a hard stop.")]
        [SerializeField] Vector2 recoilSpring = new Vector2(500f, 34f);
        [Tooltip("A kick of 1 degree peaks near this many degrees with the spring above.")]
        [SerializeField] float kickToVelocity = 52f;
        [SerializeField] float maxShakeDegrees = 2.2f;
        [SerializeField] float shakeFrequency = 24f;
        [SerializeField] float traumaDecay = 1.8f;

        Spring3 recoil;
        float trauma;

        /// <summary>Extra degrees (x pitch down, y right, z roll left) set each frame, e.g. working the bolt behind a scope.</summary>
        public Vector3 Sway { get; set; }

        /// <summary>x = degrees up, y = degrees sideways. Springs back on its own.</summary>
        public void Kick(Vector2 degrees) => recoil.Impulse(new Vector3(degrees.x, degrees.y, 0f) * kickToVelocity);

        /// <summary>0..1. Shake strength is trauma squared, so small hits stay subtle.</summary>
        public void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        void LateUpdate()
        {
            var dt = Time.deltaTime;
            recoil.Step(Vector3.zero, recoilSpring.x, recoilSpring.y, dt);
            var r = recoil.Value;
            var s = trauma * trauma * maxShakeDegrees;
            var time = Time.time * shakeFrequency;
            var sx = (Mathf.PerlinNoise(time, 0.1f) * 2f - 1f) * s;
            var sy = (Mathf.PerlinNoise(0.7f, time) * 2f - 1f) * s;
            var sz = (Mathf.PerlinNoise(time, 3.3f) * 2f - 1f) * s * 0.5f;
            transform.localRotation = Quaternion.Euler(-r.x + sx + Sway.x, r.y + sy + Sway.y, sz + Sway.z);
            trauma = Mathf.Max(0f, trauma - traumaDecay * dt);
        }
    }
}
