using UnityEngine;

namespace Slagwake
{
    /// <summary>Makes the held weapon feel physical: sway with look, bob with running, kick, landing dip, reload dip, slide tilt.</summary>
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
        [SerializeField] float slideTiltDegrees = 14f;

        PlayerController player;
        Vector3 basePos, sway;
        Quaternion baseRot;
        float kick, kickVel, dip, dipVel, bobPhase, bobWeight, tilt, reloadLeft, reloadTime;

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
            if ((e & (MoveEvents.Jumped | MoveEvents.AirJumped)) != 0) dip -= landDip * 0.5f;
            if ((e & MoveEvents.Dashed) != 0) kick += 0.03f;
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
            var bobbing = motor.Grounded && !motor.Sliding && flat > 0.5f;
            bobWeight = Mathf.Lerp(bobWeight, bobbing ? 1f : 0f, smooth);
            bobPhase += flat * bobStepsPerMetre * Mathf.PI * dt;
            var bob = new Vector3(Mathf.Cos(bobPhase) * bobAmount, -Mathf.Abs(Mathf.Sin(bobPhase)) * bobAmount, 0f) * bobWeight;

            kick = Mathf.SmoothDamp(kick, 0f, ref kickVel, kickReturnTime, Mathf.Infinity, dt);
            dip = Mathf.SmoothDamp(dip, 0f, ref dipVel, 0.12f, Mathf.Infinity, dt);
            tilt = Mathf.Lerp(tilt, motor.Sliding ? slideTiltDegrees : 0f, smooth);

            var reloadAngle = 0f;
            if (reloadLeft > 0f)
            {
                reloadLeft -= dt;
                reloadAngle = Mathf.Sin(Mathf.PI * (1f - Mathf.Max(0f, reloadLeft) / reloadTime)) * reloadDipDegrees;
            }

            transform.localPosition = basePos + sway + bob + new Vector3(0f, -dip, -kick);
            transform.localRotation = baseRot * Quaternion.Euler(kick * -45f + reloadAngle, sway.x * 30f, sway.x * -60f + tilt);
        }
    }
}
