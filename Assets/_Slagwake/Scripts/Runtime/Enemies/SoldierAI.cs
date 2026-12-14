using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Slagwake
{
    /// <summary>
    /// Turns SoldierBrain decisions into a soldier in the world: senses (sight cone, line of sight, gunfire),
    /// NavMesh movement between firing positions, facing, shooting with spread, animation, hit reactions, death.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Enemy))]
    public sealed class SoldierAI : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AimId = Animator.StringToHash("Aim");
        static readonly int FireId = Animator.StringToHash("Fire");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int DeadId = Animator.StringToHash("Dead");
        const int SightMask = ~((1 << Layers.Enemy) | (1 << Layers.Projectile) | (1 << Layers.Player));

        [SerializeField] SoldierData data;
        [SerializeField] Animator animator;
        [SerializeField] Transform eye;
        [SerializeField] Transform muzzle;
        [SerializeField] ParticleSystem muzzleFlash;
        [SerializeField] Light muzzleLight;
        [SerializeField] AudioSource voice;
        [Tooltip("Optional patrol route; without one he stands guard.")]
        public Transform[] patrol;
        [Tooltip("Starts the mission already alert (reinforcements).")]
        public bool startAlerted;

        public SoldierState State => brain?.State ?? SoldierState.Patrol;
        /// <summary>Every soldier alive in the scene, for the mission and the autopilot.</summary>
        public static readonly List<SoldierAI> All = new List<SoldierAI>();

        NavMeshAgent agent;
        Enemy enemy;
        SoldierBrain brain;
        Collider[] colliders;
        Ragdoll ragdoll;
        Vector3 lastKnown;
        bool alerted, hasLastKnown;
        int patrolIndex;
        float muzzleLightLeft, upperWeight = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            enemy = GetComponent<Enemy>();
            ragdoll = GetComponent<Ragdoll>();
            // his own hit colliders; the ragdoll's limbs sleep until he dies
            colliders = System.Array.FindAll(GetComponentsInChildren<Collider>(true), c => !ragdoll || !ragdoll.Owns(c));
            agent.updateRotation = false;
            enemy.Health.Damaged += OnDamaged;
            enemy.Died += OnDied;
            if (muzzleLight) muzzleLight.enabled = false;
            FxPool.Warm(data.tracer, 3);
            FxPool.Warm(data.impactFx, 3);
        }

        void OnEnable()
        {
            brain = new SoldierBrain(data.tuning, Random.Range(int.MinValue, int.MaxValue));
            alerted = startAlerted;
            All.Add(this);
            Noise.Heard += OnNoise;
            if (ragdoll) ragdoll.Restore();
            foreach (var c in colliders) c.enabled = true;
            if (agent.isOnNavMesh) agent.isStopped = false;
            if (animator) animator.SetBool(DeadId, false);
        }

        void OnDisable()
        {
            All.Remove(this);
            Noise.Heard -= OnNoise;
        }

        void OnNoise(Vector3 at, float radius)
        {
            if (brain.State == SoldierState.Dead) return;
            if ((at - transform.position).sqrMagnitude > Mathf.Min(radius, data.tuning.hearingRange) * Mathf.Min(radius, data.tuning.hearingRange)) return;
            alerted = true;
            lastKnown = at;
            hasLastKnown = true;
        }

        void OnDamaged(Hit hit, HitResult _)
        {
            brain.Hurt();
            alerted = true;
            if (hit.Source)
            {
                lastKnown = hit.Source.transform.position;
                hasLastKnown = true;
            }
            if (animator) animator.SetTrigger(HitId);
        }

        void OnDied(Enemy _)
        {
            brain.Die();
            var velocity = agent.enabled ? agent.velocity : Vector3.zero;
            if (agent.isOnNavMesh) agent.isStopped = true;
            agent.enabled = false;
            foreach (var c in colliders) c.enabled = false;
            if (animator) animator.SetBool(DeadId, true);
            if (ragdoll)
            {
                // the body drops from the pose he was in, pushed by the shot: harder for heavier rounds
                var hit = enemy.LastHit;
                var push = Mathf.Min(18f + hit.Damage * 0.25f, 60f);
                var dir = hit.Direction.sqrMagnitude > 0.01f ? hit.Direction.normalized : -transform.forward;
                ragdoll.GoLimp(hit.Point.sqrMagnitude > 0f ? hit.Point : transform.position + Vector3.up, dir * push, velocity);
            }
            All.Remove(this);
        }

        void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f || brain.State == SoldierState.Dead)
            {
                FadeUpperBody(0f, dt);
                return;
            }
            var player = PlayerController.Current;
            var t = data.tuning;
            var sees = false;
            Vector3 target = default;
            if (player && !player.GetComponent<Health>().Pool.Dead)
            {
                target = player.Camera.transform.position + Vector3.down * 0.35f; // chest
                sees = CanSee(target, brain.State != SoldierState.Patrol || alerted);
                if (sees)
                {
                    lastKnown = player.transform.position;
                    hasLastKnown = true;
                    if (brain.State != SoldierState.Combat) Noise.Emit(transform.position, 18f); // shouts to the squad
                }
            }

            if (brain.Tick(dt, sees, alerted)) Shoot(target, player);
            Move(dt, sees, player);
            Animate(dt);

            if (muzzleLight && muzzleLightLeft > 0f && (muzzleLightLeft -= dt) <= 0f) muzzleLight.enabled = false;
        }

        bool CanSee(Vector3 target, bool alert)
        {
            var from = eye ? eye.position : transform.position + Vector3.up * 1.6f;
            var to = target - from;
            if (to.magnitude > data.tuning.sightRange) return false;
            if (!alert && Vector3.Angle(transform.forward, new Vector3(to.x, 0f, to.z)) > data.tuning.sightAngle * 0.5f) return false;
            return !Physics.Linecast(from, target, SightMask, QueryTriggerInteraction.Ignore);
        }

        void Move(float dt, bool sees, PlayerController player)
        {
            if (!agent.isOnNavMesh) return;
            var t = data.tuning;
            switch (brain.State)
            {
                case SoldierState.Patrol:
                    agent.speed = t.walkSpeed;
                    if (patrol != null && patrol.Length > 0 && !agent.pathPending && agent.remainingDistance < 0.6f)
                    {
                        patrolIndex = (patrolIndex + 1) % patrol.Length;
                        agent.SetDestination(patrol[patrolIndex].position);
                    }
                    FaceAlong(agent.desiredVelocity, dt);
                    break;
                case SoldierState.Alert:
                case SoldierState.Search:
                    agent.speed = t.runSpeed;
                    if (hasLastKnown) agent.SetDestination(lastKnown);
                    if (!agent.pathPending && agent.remainingDistance < 1.5f)
                    {
                        hasLastKnown = false;
                        brain.SearchDone();
                        agent.ResetPath();
                    }
                    FaceAlong(agent.desiredVelocity.sqrMagnitude > 0.1f ? agent.desiredVelocity : (lastKnown - transform.position), dt);
                    break;
                case SoldierState.Combat:
                    agent.speed = t.runSpeed * 0.8f;
                    if (brain.WantsReposition(dt) && player) Reposition(player.transform.position);
                    if (player) FaceAlong(player.transform.position - transform.position, dt);
                    break;
            }
        }

        /// <summary>Pick a nearby NavMesh point at a good range that still has a line of fire.</summary>
        void Reposition(Vector3 playerPos)
        {
            var t = data.tuning;
            for (var i = 0; i < 8; i++)
            {
                var offset = Random.insideUnitCircle * 6f;
                var candidate = transform.position + new Vector3(offset.x, 0f, offset.y);
                if (!NavMesh.SamplePosition(candidate, out var hit, 2f, NavMesh.AllAreas)) continue;
                var d = Vector3.Distance(hit.position, playerPos);
                if (d < t.preferredRange.x || d > t.preferredRange.y) continue;
                if (Physics.Linecast(hit.position + Vector3.up * 1.5f, playerPos + Vector3.up * 1.4f, SightMask, QueryTriggerInteraction.Ignore))
                    continue;
                agent.SetDestination(hit.position);
                return;
            }
            // nothing better: close in a little if far, otherwise hold
            if (Vector3.Distance(transform.position, playerPos) > t.preferredRange.y) agent.SetDestination(playerPos);
        }

        void FaceAlong(Vector3 dir, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            var want = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, data.tuning.turnSpeed * dt);
        }

        void Shoot(Vector3 target, PlayerController player)
        {
            var t = data.tuning;
            var from = muzzle ? muzzle.position : eye.position;
            var dist = Vector3.Distance(from, target);
            var playerSpeed = player ? new Vector3(player.Motor.Velocity.x, 0f, player.Motor.Velocity.z).magnitude : 0f;
            var spread = t.spread + t.spreadPerMetre * dist + t.spreadVsMovingTarget * Mathf.Clamp01(playerSpeed / 4f)
                         + (player && player.Motor.Crouching ? 0.6f : 0f);
            var aim = (target - from).normalized;
            var r = Random.insideUnitCircle * Mathf.Tan(spread * Mathf.Deg2Rad);
            var right = Vector3.Cross(Vector3.up, aim).normalized;
            var dir = (aim + right * r.x + Vector3.Cross(aim, right) * r.y).normalized;

            var end = from + dir * 200f;
            if (Physics.Raycast(from, dir, out var hit, 200f, Layers.EnemyShots, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var victim = hit.collider.GetComponentInParent<IDamageable>();
                if (victim != null && hit.collider.gameObject.layer == Layers.Player)
                    victim.TakeHit(new Hit { Damage = t.damage, Point = hit.point, Normal = hit.normal, Direction = dir, Source = gameObject });
                else if (data.impactFx) FxPool.Spawn(data.impactFx, hit.point, Quaternion.LookRotation(hit.normal));
            }
            var tracer = FxPool.Spawn(data.tracer, from, Quaternion.identity);
            if (tracer) tracer.Set(from, end);
            if (muzzleFlash) muzzleFlash.Play(true);
            if (muzzleLight)
            {
                muzzleLight.enabled = true;
                muzzleLightLeft = 0.05f;
            }
            if (voice && data.fireClip)
            {
                voice.pitch = Random.Range(0.95f, 1.05f);
                voice.PlayOneShot(data.fireClip);
            }
            if (animator) animator.SetTrigger(FireId);
        }

        void Animate(float dt)
        {
            if (!animator) return;
            var v = agent.enabled ? agent.velocity : Vector3.zero;
            animator.SetFloat(SpeedId, new Vector3(v.x, 0f, v.z).magnitude, 0.1f, dt);
            animator.SetBool(AimId, brain.Aiming);
            FadeUpperBody(1f, dt);
        }

        void FadeUpperBody(float target, float dt)
        {
            if (!animator || animator.layerCount < 2) return;
            upperWeight = Mathf.MoveTowards(upperWeight, target, dt * 4f);
            animator.SetLayerWeight(1, upperWeight);
        }
    }
}
