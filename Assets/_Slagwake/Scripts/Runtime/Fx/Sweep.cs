using UnityEngine;

namespace Slagwake
{
    /// <summary>Swings a searchlight (or anything) back and forth around its up axis.</summary>
    public sealed class Sweep : MonoBehaviour
    {
        public float arc = 70f;
        public float period = 9f;
        public float phase;

        Quaternion start;

        void Awake() => start = transform.localRotation;

        void Update()
        {
            var a = Mathf.Sin((Time.time / period + phase) * Mathf.PI * 2f) * arc * 0.5f;
            transform.localRotation = Quaternion.AngleAxis(a, Vector3.up) * start;
        }
    }
}
