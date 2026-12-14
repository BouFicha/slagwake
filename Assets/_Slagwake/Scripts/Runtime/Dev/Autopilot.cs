using UnityEngine;
using UnityEngine.AI;

namespace Slagwake
{
    /// <summary>
    /// A bot that plays a mission with the same inputs a person has: walks the NavMesh to the current objective,
    /// fights soldiers it can see (aims with limited turn speed, raises the sights at range, fires when on target),
    /// holds Interact at objectives, and unsticks itself. Used to record gameplay and as a smoke test.
    /// Enabled with the -sw-autopilot command-line flag (see DevBoot).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class Autopilot : MonoBehaviour, IPlayerInput
    {
        const float TurnSpeed = 300f;   // degrees per second
        const float AimGain = 8f;
        const float FireCone = 1.1f;    // degrees
        const int SightMask = ~((1 << Layers.Player) | (1 << Layers.Enemy) | (1 << Layers.Projectile));

        Vector2 move, look;
        bool fire, aim, jump, sprint, interact, weapon2;
        PlayerController bound;
        readonly NavMeshPath path = new NavMeshPath();
        Vector3 lastPos;
        float stuckFor, repathAt, strafe = 1f, strafeTimer;
        int corner;

        public Vector2 Move => move;
        public Vector2 LookDegrees(float mouseSensitivity, float gamepadSpeed, float unscaledDt) => look;
        public bool FirePressed => fire;
        public bool FireHeld => fire;
        public bool AimHeld => aim;
        public bool JumpPressed => jump;
        public bool SprintHeld => sprint;
        public bool CrouchHeld => false;
        public bool ReloadPressed => false;
        public bool InteractHeld => interact;
        public bool Weapon1Pressed => false;
        public bool Weapon2Pressed => weapon2;
        public bool SwitchWeaponPressed => false;
        public bool PausePressed => false;

        void Update()
        {
            var player = PlayerController.Current;
            if (!player) return;
            if (bound != player)
            {
                player.UseInput(this);
                bound = player;
                lastPos = player.transform.position;
            }
            var dt = Time.deltaTime;
            fire = jump = sprint = interact = weapon2 = false;
            move = look = Vector2.zero;
            if (dt <= 0f) return;

            var mission = MissionDirector.Current;
            if (mission && mission.Over)
            {
                fire = !mission.Won; // failed: press Fire to try again
                return;
            }
            var cam = player.Camera.transform;
            var holder = player.GetComponentInChildren<WeaponHolder>();
            var enemy = VisibleEnemy(cam.position, 70f);
            var objective = mission ? mission.Objective : null;

            Vector3 lookAt;
            var wantMove = Vector3.zero;
            if (enemy)
            {
                var dist = Vector3.Distance(cam.position, enemy.transform.position);
                lookAt = enemy.transform.position + Vector3.up * (dist < 15f ? 1.62f : 1.25f);
                aim = dist > 9f && !(holder && holder.Current.State.Cycling); // come off the scope to work the bolt
                strafeTimer -= dt;
                if (strafeTimer <= 0f)
                {
                    strafe = -strafe;
                    strafeTimer = Random.Range(0.8f, 2f);
                }
                wantMove = player.transform.right * strafe * (aim ? 0.6f : 1f);
            }
            else
            {
                aim = false;
                var goal = objective ? objective.Marker.position : player.transform.position;
                if (objective is ClearObjective clear)
                    foreach (var s in clear.soldiers)
                        if (s && s.State != SoldierState.Dead) { goal = s.transform.position; break; }
                var steer = Steer(player.transform.position, goal);
                wantMove = steer;
                var near = objective && (objective.Marker.position - cam.position).magnitude < 3f;
                lookAt = near && objective.Kind == ObjectiveKind.Use ? objective.Marker.position
                    : cam.position + (steer.sqrMagnitude > 0.01f ? steer : player.transform.forward) * 10f;
                interact = near && objective.Kind == ObjectiveKind.Use;
                if (interact) wantMove = Vector3.zero;
                sprint = steer.sqrMagnitude > 0.01f && !interact;
            }

            // turn toward the point at a capped speed
            var dir = (lookAt - cam.position).normalized;
            var fwd = cam.forward;
            var yawErr = Vector3.SignedAngle(new Vector3(fwd.x, 0f, fwd.z), new Vector3(dir.x, 0f, dir.z), Vector3.up);
            var pitchErr = (Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f))) * Mathf.Rad2Deg;
            var maxTurn = TurnSpeed * dt;
            look = new Vector2(Mathf.Clamp(yawErr * AimGain * dt, -maxTurn, maxTurn), Mathf.Clamp(-pitchErr * AimGain * dt, -maxTurn, maxTurn));
            // look is scaled by sensitivity downstream; undo that so the bot turns the same at any setting
            var scale = player.LookScale * GameSettings.Sensitivity;
            if (scale > 0.01f) look /= scale;

            if (enemy && holder)
            {
                var ready = !holder.Current.Data.tuning.scoped || !aim || holder.Aim01 > 0.98f;
                fire = ready && Mathf.Abs(yawErr) < FireCone && Mathf.Abs(pitchErr) < FireCone;
                var s = holder.Current.State;
                if (s.Ammo == 0 && s.Reserve == 0) weapon2 = true;
            }

            move = new Vector2(Vector3.Dot(wantMove, player.transform.right), Vector3.Dot(wantMove, player.transform.forward));
            Unstick(player, wantMove, dt);
        }

        /// <summary>Direction along the NavMesh path to goal, flat, length 0..1.</summary>
        Vector3 Steer(Vector3 from, Vector3 goal)
        {
            if (Time.time >= repathAt || path.corners.Length == 0)
            {
                repathAt = Time.time + 0.5f;
                if (NavMesh.SamplePosition(from, out var a, 3f, NavMesh.AllAreas) && NavMesh.SamplePosition(goal, out var b, 4f, NavMesh.AllAreas))
                    NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
                corner = 1;
            }
            var corners = path.corners;
            while (corner < corners.Length && Flat(corners[corner] - from).magnitude < 0.8f) corner++;
            var target = corner < corners.Length ? corners[corner] : goal;
            var d = Flat(target - from);
            if (corner >= corners.Length && d.magnitude < 1.2f) return Vector3.zero;
            return d.normalized;
        }

        void Unstick(PlayerController player, Vector3 wantMove, float dt)
        {
            var p = player.transform.position;
            if (wantMove.sqrMagnitude > 0.1f && (p - lastPos).magnitude < 0.6f * dt) stuckFor += dt;
            else stuckFor = 0f;
            lastPos = p;
            if (stuckFor > 1.2f)
            {
                jump = true;
                move = new Vector2(strafe, -0.3f);
                repathAt = 0f;
                if (stuckFor > 3f) stuckFor = 0f;
            }
        }

        static SoldierAI VisibleEnemy(Vector3 eye, float range)
        {
            SoldierAI best = null;
            var bestD = range * range;
            foreach (var s in SoldierAI.All)
            {
                if (!s || s.State == SoldierState.Dead) continue;
                var target = s.transform.position + Vector3.up * 1.3f;
                var d = (target - eye).sqrMagnitude;
                if (d >= bestD || Physics.Linecast(eye, target, SightMask, QueryTriggerInteraction.Ignore)) continue;
                bestD = d;
                best = s;
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
