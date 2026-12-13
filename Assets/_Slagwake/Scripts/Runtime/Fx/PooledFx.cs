using UnityEngine;
using UnityEngine.Pool;

namespace Slagwake
{
    /// <summary>A short-lived effect (impact, tracer, explosion) that goes back to its pool when done.</summary>
    public class PooledFx : MonoBehaviour
    {
        [SerializeField] float lifetime = 1f;
        [Tooltip("Placed in a level and switched on by a mission event, rather than pooled.")]
        [SerializeField] bool playOnEnable;

        internal IObjectPool<PooledFx> Owner;
        ParticleSystem[] particles;
        AudioSource sound;
        float age;
        bool released;

        protected virtual void Awake()
        {
            particles = GetComponentsInChildren<ParticleSystem>(true);
            sound = GetComponent<AudioSource>();
        }

        void OnEnable()
        {
            if (playOnEnable) Play();
        }

        public virtual void Play()
        {
            age = 0f;
            released = false;
            foreach (var p in particles)
            {
                p.Clear(true);
                p.Play(true);
            }
            if (sound && sound.clip)
            {
                sound.pitch = Random.Range(0.92f, 1.08f);
                sound.Play();
            }
        }

        protected virtual void Update()
        {
            age += Time.deltaTime;
            if (age >= lifetime) Release();
        }

        public void Release()
        {
            if (released) return;
            released = true;
            if (Owner != null) Owner.Release(this);
            else Destroy(gameObject);
        }
    }
}
