using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// The soldier's body goes limp when he dies. Each main bone carries a rigidbody and a collider that sleep while
    /// the animator drives him (kinematic, collider off); at death the animator lets go, joints tie the bones at the
    /// pose he died in, and the killing shot pushes the part it hit. After a while the body freezes where it lies.
    /// Restore puts everything back for the enemy pool.
    /// </summary>
    public sealed class Ragdoll : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [Tooltip("The bone bodies, root (hips) first; each one's parent body is in parents at the same index (-1 for the root).")]
        [SerializeField] Rigidbody[] bodies;
        [SerializeField] int[] parents;
        [Tooltip("Twist and swing limits per body (degrees), around the pose at death.")]
        [SerializeField] Vector2[] limits;
        [Tooltip("Each body's bone direction (local): the twist axis of its joint.")]
        [SerializeField] Vector3[] axes;
        [SerializeField] float settleSeconds = 8f;

        Collider[] limbs;
        Transform[] bones;
        Vector3[] restPos;
        Quaternion[] restRot;
        CharacterJoint[] joints;
        float limpAt = -1f;

        /// <summary>The body is down and moving under physics.</summary>
        public bool Limp => limpAt >= 0f;

        void Awake() => Init();

        void Init()
        {
            if (limbs != null) return;
            limbs = new Collider[bodies.Length];
            for (var i = 0; i < bodies.Length; i++) limbs[i] = bodies[i].GetComponent<Collider>();
            bones = animator.GetComponentsInChildren<Transform>(true);
            restPos = new Vector3[bones.Length];
            restRot = new Quaternion[bones.Length];
            for (var i = 0; i < bones.Length; i++)
            {
                restPos[i] = bones[i].localPosition;
                restRot[i] = bones[i].localRotation;
            }
            joints = new CharacterJoint[bodies.Length];
            Sleep();
        }

        /// <summary>The ragdoll's own colliders (the AI leaves these alone).</summary>
        public bool Owns(Collider c)
        {
            Init();
            foreach (var l in limbs)
                if (l == c) return true;
            return false;
        }

        void Sleep()
        {
            foreach (var b in bodies)
            {
                b.isKinematic = true;
                b.interpolation = RigidbodyInterpolation.None;
            }
            foreach (var c in limbs) c.enabled = false;
        }

        /// <summary>Let go: the body falls from the pose it is in, carried on by velocity and pushed at point by impulse.</summary>
        public void GoLimp(Vector3 point, Vector3 impulse, Vector3 velocity)
        {
            Init();
            if (Limp) return;
            animator.enabled = false;
            for (var i = 0; i < bodies.Length; i++)
            {
                if (parents[i] < 0 || joints[i]) continue;
                var j = bodies[i].gameObject.AddComponent<CharacterJoint>();
                j.connectedBody = bodies[parents[i]];
                j.enablePreprocessing = false;
                j.axis = axes[i];
                j.swingAxis = Vector3.Cross(axes[i], Mathf.Abs(axes[i].x) < 0.9f ? Vector3.right : Vector3.up).normalized;
                var l = limits[i];
                j.lowTwistLimit = new SoftJointLimit { limit = -l.x };
                j.highTwistLimit = new SoftJointLimit { limit = l.x };
                j.swing1Limit = new SoftJointLimit { limit = l.y };
                j.swing2Limit = new SoftJointLimit { limit = l.y };
                joints[i] = j;
            }
            foreach (var c in limbs) c.enabled = true;
            var nearest = bodies[0];
            var best = float.MaxValue;
            foreach (var b in bodies)
            {
                b.isKinematic = false;
                b.interpolation = RigidbodyInterpolation.Interpolate;
                b.linearVelocity = velocity;
                b.angularVelocity = Vector3.zero;
                var d = (b.worldCenterOfMass - point).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = b;
                }
            }
            nearest.AddForceAtPosition(impulse, point, ForceMode.Impulse);
            limpAt = Time.time;
        }

        void Update()
        {
            if (!Limp || Time.time - limpAt < settleSeconds) return;
            limpAt = -1f; // settled: freeze where he lies, free the physics
            foreach (var j in joints)
                if (j) Destroy(j);
            Sleep();
        }

        /// <summary>Back on his feet for the pool: joints gone, bones in their rest pose, the animator driving.</summary>
        public void Restore()
        {
            Init();
            limpAt = -1f;
            for (var i = 0; i < joints.Length; i++)
            {
                if (joints[i]) Destroy(joints[i]);
                joints[i] = null;
            }
            Sleep();
            for (var i = 0; i < bones.Length; i++) bones[i].SetLocalPositionAndRotation(restPos[i], restRot[i]);
            animator.enabled = true;
        }
    }
}
