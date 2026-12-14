using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// Makes the held weapon feel physical, on damped springs: it lags behind the look and settles with a little
    /// overshoot, leans into strafing, bobs in a figure eight with each step (harder when sprinting), breathes when
    /// still, dips and bounces on landing, and snaps back from each shot. Sway and bob shrink while aiming.
    /// </summary>
    public sealed class ViewmodelMotion : MonoBehaviour
    {
        [Header("Look sway (per degree a second of turning)")]
        [SerializeField] float swayMetres = 0.00005f;
        [SerializeField] float swayDegrees = 0.007f;
        [SerializeField] float maxSwayMetres = 0.035f;
        [SerializeField] float maxSwayDegrees = 6f;

        [Header("Walking")]
        [SerializeField] float bobMetres = 0.009f;
        [SerializeField] float bobDegrees = 1.1f;
        [SerializeField] float stepsPerMetre = 0.55f;
        [SerializeField] float sprintBob = 2.3f;
        [SerializeField] float strafeRollDegrees = 1.4f;

        [Header("Breathing")]
        [SerializeField] float breathMetres = 0.0012f;
        [SerializeField] float breathDegrees = 0.35f;
        [SerializeField] float breathRate = 1.5f;

        [Header("Springs: stiffness, damping")]
        [SerializeField] Vector2 swaySpring = new Vector2(170f, 17f);
        [SerializeField] Vector2 recoilSpring = new Vector2(420f, 21f);
        [SerializeField] Vector2 landSpring = new Vector2(190f, 13f);
        [SerializeField] Vector2 poseSpring = new Vector2(110f, 21f);

        [Header("Kicks")]
        [SerializeField] float landDipPerMetrePerSecond = 0.07f;
        [SerializeField] float recoilBack = 34f;
        [SerializeField] float recoilUp = 6f;
        [SerializeField] float recoilPitch = 2600f;
        [SerializeField] float recoilRoll = 900f;

        /// <summary>0 = hip, 1 = aiming: sway and bob fade out.</summary>
        public float AimWeight { get; set; }

        PlayerController player;
        Vector3 basePos;
        Quaternion baseRot;
        Spring3 swayPos, swayRot, recoilPos, recoilRot, landPos, landRot, posePos, poseRot;
        float bobPhase, bobWeight, sprintWeight, time;

        void Awake()
        {
            basePos = transform.localPosition;
            baseRot = transform.localRotation;
            player = GetComponentInParent<PlayerController>();
        }

        void OnEnable() { if (player) player.Moved += OnMoved; }
        void OnDisable() { if (player) player.Moved -= OnMoved; }

        /// <summary>A shot: the gun snaps back and up, rolls a little, and springs home past rest.</summary>
        public void Kick(float metres)
        {
            recoilPos.Impulse(new Vector3(0f, recoilUp, -recoilBack) * metres);
            recoilRot.Impulse(new Vector3(-recoilPitch, Random.Range(-0.3f, 0.3f) * recoilPitch, Random.Range(-1f, 1f) * recoilRoll) * metres);
        }

        /// <summary>A shove from outside (weapon raised, hit taken): velocities in metres and degrees a second.</summary>
        public void Impulse(Vector3 position, Vector3 degrees)
        {
            posePos.Impulse(position);
            poseRot.Impulse(degrees);
        }

        void OnMoved(MoveEvents e)
        {
            if ((e & MoveEvents.Landed) != 0)
            {
                var v = Mathf.Min(player.Motor.LandingSpeed, 12f) * landDipPerMetrePerSecond;
                landPos.Impulse(new Vector3(0f, -v, 0f));
                landRot.Impulse(new Vector3(v * 300f, 0f, Random.Range(-1f, 1f) * v * 120f));
            }
            if ((e & MoveEvents.Jumped) != 0)
            {
                landPos.Impulse(new Vector3(0f, -0.25f, 0f));
                landRot.Impulse(new Vector3(-30f, 0f, 0f));
            }
        }

        void LateUpdate()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f || !player) return;
            var motor = player.Motor;
            time += dt;
            var calm = 1f - 0.85f * AimWeight;

            // look: the gun trails the turn, rolls into it, and springs back when the turn stops
            var turn = player.LookDelta / dt;
            var swayTargetPos = Vector3.ClampMagnitude(new Vector3(-turn.x, -turn.y, 0f) * swayMetres, maxSwayMetres);
            var swayTargetRot = Vector3.ClampMagnitude(new Vector3(turn.y * 0.6f, -turn.x, -turn.x * 1.2f) * swayDegrees, maxSwayDegrees);
            swayPos.Step(swayTargetPos, swaySpring.x, swaySpring.y, dt);
            swayRot.Step(swayTargetRot, swaySpring.x, swaySpring.y, dt);

            // movement: lean into strafes, pull in when running forward, crouch tucks the gun in
            var local = player.transform.InverseTransformDirection(motor.Velocity);
            var flat = new Vector2(local.x, local.z).magnitude;
            sprintWeight = Mathf.MoveTowards(sprintWeight, motor.Sprinting ? 1f : 0f, dt * 4f);
            var crouch = motor.Crouching ? 1f : 0f;
            posePos.Step(new Vector3(-0.004f * local.x - 0.012f * crouch, -0.008f * crouch, -0.0025f * Mathf.Max(0f, local.z)),
                poseSpring.x, poseSpring.y, dt);
            poseRot.Step(new Vector3(0f, 0f, -strafeRollDegrees * local.x + 5f * crouch), poseSpring.x, poseSpring.y, dt);

            // steps: a figure eight, side to side once per two steps and up and down with each
            var bobbing = motor.Grounded && flat > 0.4f;
            bobWeight = Mathf.MoveTowards(bobWeight, bobbing ? Mathf.Clamp01(flat / 4f) : 0f, dt * 4f);
            bobPhase += flat * stepsPerMetre * Mathf.PI * dt;
            var amp = bobWeight * Mathf.Lerp(1f, sprintBob, sprintWeight);
            var sx = Mathf.Sin(bobPhase);
            var sy = Mathf.Sin(bobPhase * 2f);
            var bobPos = new Vector3(sx * bobMetres, -Mathf.Abs(sy) * bobMetres * 0.8f, 0f) * amp;
            var bobRot = new Vector3(sy * bobDegrees * 0.6f, sx * bobDegrees * 0.5f, sx * bobDegrees) * amp;

            // breathing when still
            var still = 1f - bobWeight;
            var b = time * breathRate;
            var breathPos = new Vector3(Mathf.Sin(b * 0.5f) * 0.5f, Mathf.Sin(b), 0f) * (breathMetres * still);
            var breathRot = new Vector3(Mathf.Sin(b + 0.6f), Mathf.Sin(b * 0.5f + 1.3f) * 0.6f, 0f) * (breathDegrees * still);

            recoilPos.Step(Vector3.zero, recoilSpring.x, recoilSpring.y, dt);
            recoilRot.Step(Vector3.zero, recoilSpring.x, recoilSpring.y, dt);
            landPos.Step(Vector3.zero, landSpring.x, landSpring.y, dt);
            landRot.Step(Vector3.zero, landSpring.x, landSpring.y, dt);

            var recoilScale = 1f - 0.45f * AimWeight;
            transform.localPosition = basePos + (swayPos.Value + bobPos + breathPos) * calm + posePos.Value * Mathf.Lerp(1f, 0.4f, AimWeight)
                                      + recoilPos.Value * recoilScale + landPos.Value * calm;
            transform.localRotation = baseRot * Quaternion.Euler((swayRot.Value + bobRot + breathRot) * calm
                                                                 + poseRot.Value * Mathf.Lerp(1f, 0.3f, AimWeight)
                                                                 + recoilRot.Value * recoilScale + landRot.Value * calm);
        }
    }
}
