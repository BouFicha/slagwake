using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// A bot that plays with the same inputs a person has: aims with limited turn speed, strafes to keep range,
    /// shoots when on target, dashes away from incoming bolts, jumps now and then. Used to record gameplay and
    /// as a smoke test. Enabled with the -sw-autopilot command-line flag (see DevBoot).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class Autopilot : MonoBehaviour, IPlayerInput
    {
        const float TurnSpeed = 420f;      // degrees per second, roughly a quick human flick
        const float AimGain = 9f;
        const float FireCone = 2.2f;       // degrees
        const float PreferredRange = 11f;

        Vector2 move, look;
        bool fire, jump, dash;
        float strafe = 1f, strafeTimer, jumpTimer = 3f, airJumpAt = -1f;
        PlayerController bound;

        public Vector2 Move => move;
        public Vector2 LookDegrees(float mouseSensitivity, float gamepadSpeed, float unscaledDt) => look;
        public bool FirePressed => fire;
        public bool FireHeld => fire;
        public bool AltFireHeld => false;
        public bool JumpPressed => jump;
        public bool DashPressed => dash;
        public bool SlideHeld => false;
        public bool ReloadPressed => false;
        public bool InteractPressed => false;
        public bool PausePressed => false;

        void Update()
        {
            var player = PlayerController.Current;
            if (!player) return;
            if (bound != player)
            {
                player.UseInput(this);
                bound = player;
            }
            var dt = Time.deltaTime;
            fire = jump = dash = false;
            move = Vector2.zero;
            look = Vector2.zero;

            var cam = player.Camera.transform;
            var pos = player.transform.position;
            var target = NearestEnemy(cam.position);

            // aim: turn toward the target at a capped speed, then fire when the crosshair is on it
            var aimDir = target ? (target.position - cam.position).normalized : new Vector3(-pos.x, 0f, 10f - pos.z).normalized;
            var fwd = cam.forward;
            var yawErr = Vector3.SignedAngle(new Vector3(fwd.x, 0f, fwd.z), new Vector3(aimDir.x, 0f, aimDir.z), Vector3.up);
            var pitchErr = (Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(aimDir.y, -1f, 1f))) * Mathf.Rad2Deg;
            var maxTurn = TurnSpeed * dt;
            look = new Vector2(Mathf.Clamp(yawErr * AimGain * dt, -maxTurn, maxTurn),
                Mathf.Clamp(-pitchErr * AimGain * dt, -maxTurn, maxTurn));
            if (target && Mathf.Abs(yawErr) < FireCone && Mathf.Abs(pitchErr) < FireCone && CanSee(cam.position, target.position))
                fire = true;

            // move: circle-strafe, hold range, stay on the spawn side of the trench and off the walls
            strafeTimer -= dt;
            if (strafeTimer <= 0f)
            {
                strafe = -strafe;
                strafeTimer = Random.Range(1.1f, 2.3f);
            }
            var forward = 0f;
            if (target)
            {
                var dist = Vector3.Distance(pos, target.position);
                forward = dist > PreferredRange + 3f ? 1f : dist < PreferredRange - 3f ? -1f : 0f;
            }
            var world = player.transform.right * strafe + player.transform.forward * forward;
            var keepOut = Vector3.zero;
            if (pos.z > -1f) keepOut.z -= 1.5f;                 // the molten trench starts at z = 2
            if (pos.z < -18f) keepOut.z += 1f;
            if (Mathf.Abs(pos.x) > 16f) keepOut.x -= Mathf.Sign(pos.x);
            world = (world + keepOut).normalized;
            if (pos.z > -3f && world.z > 0f) world.z = -0.6f; // never step toward the molten trench (z 2..6)
            var inTrench = pos.y < -0.2f;
            if (inTrench) world = Vector3.back;
            move = new Vector2(Vector3.Dot(world, player.transform.right), Vector3.Dot(world, player.transform.forward));

            // dodge: dash sideways when a bolt is about to hit
            if (inTrench && player.Motor.Grounded) jump = true;
            if (IncomingBolt(cam.position) && player.Motor.DashCooldown01 <= 0f && pos.z < -4f)
            {
                dash = true;
                move = new Vector2(strafe, 0f);
            }

            // hop now and then, sometimes a double jump
            jumpTimer -= dt;
            if (jumpTimer <= 0f && player.Motor.Grounded)
            {
                jump = true;
                jumpTimer = Random.Range(2.5f, 5f);
                airJumpAt = Random.value < 0.5f ? Time.time + 0.35f : -1f;
            }
            else if (airJumpAt > 0f && Time.time >= airJumpAt)
            {
                jump = true;
                airJumpAt = -1f;
            }
        }

        static Transform NearestEnemy(Vector3 from)
        {
            Transform best = null;
            var bestD = float.MaxValue;
            foreach (var e in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
            {
                var d = (e.transform.position - from).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = e.transform;
                }
            }
            return best;
        }

        static bool CanSee(Vector3 from, Vector3 to) =>
            !Physics.Linecast(from, to, ~((1 << Layers.Player) | (1 << Layers.Enemy) | (1 << Layers.Projectile)),
                QueryTriggerInteraction.Ignore);

        static bool IncomingBolt(Vector3 eye)
        {
            foreach (var b in FindObjectsByType<MoltenBolt>(FindObjectsSortMode.None))
            {
                var to = eye - b.transform.position;
                if (to.sqrMagnitude < 64f && Vector3.Dot(b.transform.forward, to.normalized) > 0.92f) return true;
            }
            return false;
        }
    }
}
