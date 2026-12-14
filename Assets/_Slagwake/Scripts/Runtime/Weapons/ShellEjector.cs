using System.Collections.Generic;
using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// Spent cases thrown from the gun in hand. The gun draws in its own narrower-angle camera, so each case starts in
    /// the world where the ejection port appears on screen, then flies, bounces and tinks as a real world object.
    /// Sits on a world-space mesh particle system outside the viewmodel.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class ShellEjector : MonoBehaviour
    {
        [SerializeField] AudioSource source;
        [SerializeField] AudioClip[] tinks;
        [SerializeField] float speed = 2.6f;
        [Tooltip("Spread of the throw direction (0 = always along the port's forward).")]
        [SerializeField] float scatter = 0.22f;

        readonly List<ParticleCollisionEvent> hits = new List<ParticleCollisionEvent>();
        ParticleSystem system;
        float lastTink;

        void Awake() => system = GetComponent<ParticleSystem>();

        /// <summary>Throw one case from port (a viewmodel transform whose forward is the throw), seen through viewCam.</summary>
        public void Eject(Transform port, Camera viewCam, Camera worldCam, Vector3 inherit)
        {
            if (!port || !viewCam || !worldCam) return;
            var at = worldCam.ScreenToWorldPoint(viewCam.WorldToScreenPoint(port.position));
            var dir = (port.forward + Random.insideUnitSphere * scatter).normalized;
            system.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                applyShapeToPosition = false,
                velocity = dir * speed * Random.Range(0.85f, 1.15f) + inherit,
                rotation3D = (port.rotation * Quaternion.Euler(Random.Range(-20f, 20f), Random.Range(-20f, 20f), 0f)).eulerAngles,
            }, 1);
        }

        void OnParticleCollision(GameObject other)
        {
            var n = system.GetCollisionEvents(other, hits);
            for (var i = 0; i < n; i++)
            {
                var v = hits[i].velocity.magnitude;
                if (v < 0.5f || Time.time - lastTink < 0.04f || tinks == null || tinks.Length == 0 || !source) continue;
                lastTink = Time.time;
                source.transform.position = hits[i].intersection;
                source.pitch = Random.Range(0.9f, 1.15f);
                source.PlayOneShot(tinks[Random.Range(0, tinks.Length)], Mathf.Clamp01(v / 3f));
            }
        }
    }
}
