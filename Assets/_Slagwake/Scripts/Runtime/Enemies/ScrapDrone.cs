using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// Hovers at range, circles the player, telegraphs with its eye, fires molten bolts.
    /// Flies with a non-kinematic Rigidbody (no gravity), so walls and other drones push it naturally.
    /// </summary>
    [RequireComponent(typeof(Enemy), typeof(Rigidbody))]
    public sealed class ScrapDrone : MonoBehaviour
    {
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] DroneData data;
        [SerializeField] Transform muzzle;
        [SerializeField] Renderer eye;
        [SerializeField] Light eyeLight;
        [SerializeField] AudioSource audioSource;
        [ColorUsage(false, true)] [SerializeField] Color eyeIdle = new Color(4f, 1.2f, 0.25f);
        [ColorUsage(false, true)] [SerializeField] Color eyeCharged = new Color(24f, 7f, 1.5f);

        Rigidbody body;
        FireCycle fire;
        Material eyeMaterial;
        Vector3 flinch;
        float strafeSign = 1f, strafeTimer, groundY, eyeLightBase;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            GetComponent<Health>().Damaged += OnDamaged;
            if (eye) eyeMaterial = eye.material; // one instance per drone, reused across pool spawns
            if (eyeLight) eyeLightBase = eyeLight.intensity;
        }

        void OnEnable()
        {
            var t = data.tuning;
            fire = new FireCycle(t.firstShotDelay + Random.Range(0f, t.fireIntervalJitter));
            flinch = Vector3.zero;
            strafeSign = Random.value < 0.5f ? -1f : 1f;
            strafeTimer = Random.Range(t.strafeSwitchSeconds.x, t.strafeSwitchSeconds.y);
            body.linearVelocity = Vector3.zero;
            SetEye(0f);
        }

        void Update()
        {
            var player = PlayerController.Current;
            if (!player) return;
            var t = data.tuning;
            var dt = Time.deltaTime;

            var aimPoint = player.Camera.transform.position;
            var toPlayer = aimPoint - transform.position;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), 1f - Mathf.Exp(-8f * dt));

            strafeTimer -= dt;
            if (strafeTimer <= 0f)
            {
                strafeSign = -strafeSign;
                strafeTimer = Random.Range(t.strafeSwitchSeconds.x, t.strafeSwitchSeconds.y);
            }

            var canSee = !Physics.Linecast(muzzle.position, aimPoint, ~((1 << Layers.Player) | (1 << Layers.Enemy) | (1 << Layers.Projectile)),
                QueryTriggerInteraction.Ignore);
            var interval = t.fireInterval + Random.Range(-t.fireIntervalJitter, t.fireIntervalJitter);
            switch (fire.Tick(dt, canSee, interval, t.telegraphTime))
            {
                case FireStep.TelegraphStarted:
                    Play(data.telegraphClip);
                    break;
                case FireStep.Fire:
                    Shoot(aimPoint);
                    break;
            }
            SetEye(fire.Telegraphing ? 1f : 0f);
        }

        void FixedUpdate()
        {
            var player = PlayerController.Current;
            if (!player) return;
            var t = data.tuning;
            if (Physics.Raycast(transform.position, Vector3.down, out var ground, 50f, ~((1 << Layers.Enemy) | (1 << Layers.Projectile) | (1 << Layers.Player)),
                    QueryTriggerInteraction.Ignore))
                groundY = ground.point.y;

            var desired = DroneBrain.DesiredVelocity(t, transform.position, player.transform.position, groundY, strafeSign)
                          + Separation(t.separation) + flinch;
            body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, desired, t.acceleration * Time.fixedDeltaTime);
            flinch = Vector3.MoveTowards(flinch, Vector3.zero, t.flinchDamping * t.flinchImpulse * Time.fixedDeltaTime);
        }

        static readonly Collider[] Nearby = new Collider[8];

        Vector3 Separation(float radius)
        {
            var push = Vector3.zero;
            var n = Physics.OverlapSphereNonAlloc(transform.position, radius, Nearby, 1 << Layers.Enemy, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < n; i++)
            {
                var away = transform.position - Nearby[i].transform.position;
                var d = away.magnitude;
                if (Nearby[i].attachedRigidbody == body || d < 0.001f) continue;
                push += away / d * (1f - d / radius) * 4f;
            }
            return push;
        }

        void Shoot(Vector3 aimPoint)
        {
            var t = data.tuning;
            var bolt = FxPool.Spawn(data.bolt, muzzle.position, Quaternion.identity);
            if (bolt) bolt.Launch(aimPoint - muzzle.position, t.boltSpeed, t.boltDamage, gameObject);
            Play(data.fireClip);
        }

        void OnDamaged(Hit hit, HitResult _)
        {
            flinch += hit.Direction.normalized * data.tuning.flinchImpulse;
            strafeSign = -strafeSign; // getting shot makes it juke
        }

        void SetEye(float charge)
        {
            if (eyeMaterial) eyeMaterial.SetColor(EmissionColor, Color.Lerp(eyeIdle, eyeCharged, charge));
            if (eyeLight) eyeLight.intensity = eyeLightBase * (1f + charge * 3f);
        }

        void Play(AudioClip clip)
        {
            if (clip && audioSource) audioSource.PlayOneShot(clip);
        }
    }
}
