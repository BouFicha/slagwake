using UnityEngine;

namespace Slagwake
{
    /// <summary>The menu's slow push across the valley: drifts from a to b and back, with a little sway.</summary>
    public sealed class MenuCamera : MonoBehaviour
    {
        public Vector3 a, b;
        public Vector3 lookAt;
        public float period = 90f;

        void Update()
        {
            var t = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime / period * Mathf.PI * 2f);
            transform.position = Vector3.Lerp(a, b, t) + new Vector3(0f, Mathf.Sin(Time.unscaledTime * 0.21f) * 0.4f, 0f);
            var look = lookAt + new Vector3(Mathf.Sin(Time.unscaledTime * 0.13f) * 3f, 0f, 0f);
            transform.rotation = Quaternion.LookRotation(look - transform.position);
        }
    }
}
