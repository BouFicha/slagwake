using UnityEngine;

namespace Slagwake
{
    /// <summary>When enabled, waits, then switches targets on (a timed charge going off) and shakes the camera
    /// by distance.</summary>
    public sealed class DelayedActivate : MonoBehaviour
    {
        public float delay = 5f;
        public GameObject[] targets = new GameObject[0];
        public float shake = 0.8f;
        public float shakeRange = 60f;

        float left;

        void OnEnable() => left = delay;

        void Update()
        {
            if (left <= 0f) return;
            left -= Time.deltaTime;
            if (left > 0f) return;
            foreach (var t in targets) if (t) t.SetActive(true);
            var player = PlayerController.Current;
            if (!player || shake <= 0f) return;
            var d = Vector3.Distance(player.transform.position, transform.position);
            var rig = player.Camera ? player.Camera.GetComponent<CameraRig>() : null;
            if (rig && d < shakeRange) rig.AddTrauma(shake * (1f - d / shakeRange));
        }
    }
}
