using UnityEngine;

namespace Slagwake
{
    /// <summary>Makes the held weapon feel physical: sway with look, bob with walking, kick, landing dip, reload dip.
    /// Sway and bob shrink while aiming down sights.</summary>
    public sealed class ViewmodelMotion : MonoBehaviour
    {
        [SerializeField] float swayPerDegree = 0.0016f;
        [SerializeField] float maxSway = 0.05f;
        [SerializeField] float swaySharpness = 12f;
        [SerializeField] float bobAmount = 0.011f;
        [SerializeField] float bobStepsPerMetre = 0.55f;
        [SerializeField] float landDip = 0.045f;
        [SerializeField] float kickReturnTime = 0.07f;
        [SerializeField] float reloadDipDegrees = 38f;

        /// <summary>0 = hip, 1 = aiming: sway and bob fade out.</summary>
        public float AimWeight { get; set; }

        PlayerController player;
        Vector3 basePos, sway;
        Quaternion baseRot;
        float kick, kickVel, dip, dipVel, bobPhase, bobWeight, reloadLeft, reloadTime;

        void Awake()
        {
            basePos = transform.localPosition;
            baseRot = transform.localRotation;
            player = GetComponentInParent<PlayerController>();
        }

        void OnEnable() { if (player) player.Moved += OnMoved; }
        void OnDisable() { if (player) player.Moved -= OnMoved; }

        public void Kick(float metres) => kick += metres;

        public void Reload(float seconds)
        {
            reloadTime = reloadLeft = Mathf.Max(0.01f, seconds);
        }

        void OnMoved(MoveEvents e)
        {
            if ((e & MoveEvents.Landed) != 0) dip += landDip;
            if ((e & MoveEvents.Jumped) != 0) dip -= landDip * 0.5f;
        }

        void LateUpdate()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f || !player) return;
            var motor = player.Motor;
            var smooth = 1f - Mathf.Exp(-swaySharpness * dt);

            var look = player.LookDelta;
            var targetSway = Vector3.ClampMagnitude(new Vector3(-look.x, -look.y, 0f) * swayPerDegree, maxSway);
            sway = Vector3.Lerp(sway, targetSway, smooth);

            var flat = new Vector3(motor.Velocity.x, 0f, motor.Velocity.z).magnitude;
            var bobbing = motor.Grounded && flat > 0.5f;
            bobWeight = Mathf.Lerp(bobWeight, bobbing ? 1f : 0f, smooth);
            bobPhase += flat * bobStepsPerMetre * Mathf.PI * dt;
            var bob = new Vector3(Mathf.Cos(bobPhase) * bobAmount, -Mathf.Abs(Mathf.Sin(bobPhase)) * bobAmount, 0f) * bobWeight;

            kick = Mathf.SmoothDamp(kick, 0f, ref kickVel, kickReturnTime, Mathf.Infinity, dt);
            dip = Mathf.SmoothDamp(dip, 0f, ref dipVel, 0.12f, Mathf.Infinity, dt);

            var reloadAngle = 0f;
            if (reloadLeft > 0f)
            {
                reloadLeft -= dt;
                reloadAngle = Mathf.Sin(Mathf.PI * (1f - Mathf.Max(0f, reloadLeft) / reloadTime)) * reloadDipDegrees;
            }

            var calm = 1f - 0.85f * AimWeight;
            transform.localPosition = basePos + (sway + bob) * calm + new Vector3(0f, -dip * calm, -kick);
            transform.localRotation = baseRot * Quaternion.Euler(kick * -45f * calm + reloadAngle, sway.x * 30f * calm, sway.x * -60f * calm);
        }
    }
}
