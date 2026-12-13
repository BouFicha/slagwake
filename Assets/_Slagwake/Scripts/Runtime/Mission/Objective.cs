using System;
using UnityEngine;

namespace Slagwake
{
    /// <summary>One line on the radio, shown as a subtitle.</summary>
    [Serializable]
    public struct RadioLine
    {
        public string speaker;
        [TextArea] public string text;
        [Tooltip("Seconds after the previous line (or the trigger) before this one.")]
        public float delay;
    }

    public enum ObjectiveKind { Reach, Use, Clear, Hold }

    /// <summary>
    /// One step of a mission. MissionDirector runs them in order: Begin, Tick until done, then the next.
    /// Radio lines play when it starts and when it is done.
    /// </summary>
    public abstract class Objective : MonoBehaviour
    {
        [TextArea] public string text;
        [Tooltip("Where the compass points. Defaults to this transform.")]
        public Transform marker;
        public RadioLine[] onStart = Array.Empty<RadioLine>();
        public RadioLine[] onDone = Array.Empty<RadioLine>();
        [Tooltip("Turned on when this objective starts (reinforcements, scripted events).")]
        public GameObject[] activateOnStart = Array.Empty<GameObject>();
        [Tooltip("Turned on when it is done (explosion effects, opened gates).")]
        public GameObject[] activateOnDone = Array.Empty<GameObject>();
        [Tooltip("Turned off when it is done (the gate that blew open, the barrier that moved).")]
        public GameObject[] deactivateOnDone = Array.Empty<GameObject>();

        public abstract ObjectiveKind Kind { get; }
        public Transform Marker => marker ? marker : transform;

        public virtual void Begin()
        {
            foreach (var g in activateOnStart) if (g) g.SetActive(true);
        }

        /// <summary>Returns true when the objective is complete.</summary>
        public abstract bool Tick(PlayerController player, float dt);

        public virtual void End()
        {
            foreach (var g in activateOnDone) if (g) g.SetActive(true);
            foreach (var g in deactivateOnDone) if (g) g.SetActive(false);
        }

        /// <summary>Text for the objective line; can include live progress.</summary>
        public virtual string Status => text;
    }
}
