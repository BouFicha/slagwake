using UnityEngine;

namespace Slagwake
{
    /// <summary>Keeps falling snow or ash over the camera; the flakes themselves fall in world space.</summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        public float height = 12f;

        Transform cam;

        void LateUpdate()
        {
            if (!cam)
            {
                var c = Camera.main;
                if (!c) return;
                cam = c.transform;
            }
            transform.position = cam.position + Vector3.up * height;
        }
    }
}
