using UnityEngine;

namespace Slagwake
{
    /// <summary>Launches the player straight up (keeping their run speed) when they step on it.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class JumpPad : MonoBehaviour
    {
        [SerializeField] float launchHeight = 7f;
        [SerializeField] AudioSource sound;

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponent<PlayerController>();
            if (!player) return;
            var motor = player.Motor;
            var g = player.Tuning.gravity;
            motor.Velocity.y = Mathf.Sqrt(2f * -g * launchHeight);
            if (sound) sound.Play();
        }
    }
}
