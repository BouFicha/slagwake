using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// The only place that writes Time.timeScale, so hit-stop and pause can't fight.
    /// </summary>
    public sealed class GameTime : MonoBehaviour
    {
        const float HitStopScale = 0.03f;

        static GameTime instance;
        static float hitStopUntil;
        static bool paused;

        public static bool Paused
        {
            get => paused;
            set
            {
                paused = value;
                Apply();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            hitStopUntil = 0f;
            paused = false;
            Time.timeScale = 1f;
        }

        /// <summary>Freeze the game for a few hundredths of a second so a hit lands hard.</summary>
        public static void HitStop(float seconds)
        {
            if (seconds <= 0f) return;
            if (!instance) instance = new GameObject(nameof(GameTime)).AddComponent<GameTime>();
            hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + seconds);
            Apply();
        }

        void Update()
        {
            if (hitStopUntil > 0f && Time.unscaledTime >= hitStopUntil)
            {
                hitStopUntil = 0f;
                Apply();
            }
        }

        static void Apply() => Time.timeScale = paused ? 0f : hitStopUntil > 0f ? HitStopScale : 1f;
    }
}
