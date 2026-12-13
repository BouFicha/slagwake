using UnityEngine;

namespace Slagwake
{
    /// <summary>Footsteps on each stride, a thud on landing, a grunt when hurt.</summary>
    public sealed class PlayerAudio : MonoBehaviour
    {
        [SerializeField] AudioSource source;
        [SerializeField] AudioClip[] steps;
        [SerializeField] AudioClip land;
        [SerializeField] AudioClip hurt;

        PlayerController player;
        int last = -1;

        void Awake()
        {
            player = GetComponent<PlayerController>();
            GetComponent<Health>().Damaged += (_, r) => { if (hurt && r.Dealt >= 5f) source.PlayOneShot(hurt, 0.8f); };
        }

        void OnEnable() => player.Moved += OnMoved;
        void OnDisable() => player.Moved -= OnMoved;

        void OnMoved(MoveEvents e)
        {
            if ((e & MoveEvents.Footstep) != 0 && steps != null && steps.Length > 0)
            {
                var i = Random.Range(0, steps.Length);
                if (i == last) i = (i + 1) % steps.Length;
                last = i;
                source.pitch = Random.Range(0.92f, 1.08f);
                var loud = player.Motor.Crouching ? 0.35f : player.Motor.Sprinting ? 1f : 0.7f;
                source.PlayOneShot(steps[i], loud);
            }
            if ((e & MoveEvents.Landed) != 0 && land)
                source.PlayOneShot(land, Mathf.Clamp01(player.Motor.LandingSpeed / 8f));
        }
    }
}
