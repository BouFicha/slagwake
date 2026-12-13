using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Slagwake
{
    /// <summary>
    /// A hitscan gun held by the player, driven by the WeaponHolder. Shoots from the camera centre (what you aim
    /// at is what you hit); the tracer starts at the muzzle so it looks right.
    /// </summary>
    public sealed class HitscanWeapon : MonoBehaviour
    {
        const float MuzzleLightTime = 0.05f;

        [SerializeField] WeaponData data;
        [SerializeField] Transform muzzle;
        [SerializeField] ParticleSystem muzzleFlash;
        [SerializeField] Light muzzleLight;
        [SerializeField] AudioSource audioSource;
        [SerializeField] LayerMask hitMask = Layers.PlayerShots;

        [Header("Viewmodel poses, local to the weapon holder")]
        public Vector3 hipPosition;
        public Vector3 hipEuler;
        public Vector3 aimPosition;
        public Vector3 aimEuler;

        [Header("Bolt action: shown while the bolt is back")]
        [SerializeField] GameObject boltOpen;
        [SerializeField] GameObject boltClosed;

        public WeaponData Data => data;
        public WeaponState State { get; private set; }
        public event Action Fired;
        /// <summary>A shot that dealt damage. The HUD shows a hit marker, or a kill marker when Killed.</summary>
        public event Action<HitResult> HitConfirmed;

        PlayerController player;
        CameraRig cameraRig;
        ViewmodelMotion motion;
        Renderer[] renderers;
        float muzzleLightLeft;
        bool visible = true;

        void Awake()
        {
            State = new WeaponState(data.tuning);
            renderers = GetComponentsInChildren<Renderer>(true);
            if (muzzleLight) muzzleLight.enabled = false;
            FxPool.Warm(data.tracer, 6);
            FxPool.Warm(data.impactFx, 8);
            FxPool.Warm(data.enemyImpactFx, 8);
        }

        internal void Bind(PlayerController p, CameraRig rig, ViewmodelMotion m)
        {
            player = p;
            cameraRig = rig;
            motion = m;
        }

        /// <summary>Hide the gun (scope overlay up) without disabling it.</summary>
        public void SetVisible(bool on)
        {
            if (on == visible) return;
            visible = on;
            foreach (var r in renderers) r.enabled = on;
        }

        /// <summary>One frame for the weapon in hand.</summary>
        internal void Tick(IPlayerInput input, bool allowFire, float aim01, float dt)
        {
            State.Tick(dt);
            if (allowFire && input.ReloadPressed && State.StartReload()) OnReloadStarted();

            switch (allowFire ? State.Trigger(input.FirePressed, input.FireHeld) : TriggerResult.None)
            {
                case TriggerResult.Fired:
                    Fire(aim01);
                    if (State.Reloading) OnReloadStarted(); // emptied the magazine: auto-reload
                    break;
                case TriggerResult.Empty:
                    Play(data.emptyClip, 1f);
                    if (State.Reloading) OnReloadStarted();
                    break;
            }

            if (boltOpen)
            {
                // the bolt is back for the middle of the cycle after each shot
                var open = State.Cycling && !State.Reloading;
                boltOpen.SetActive(open);
                if (boltClosed) boltClosed.SetActive(!open);
            }
            if (muzzleLight && muzzleLightLeft > 0f)
            {
                muzzleLightLeft -= Time.unscaledDeltaTime;
                muzzleLight.enabled = muzzleLightLeft > 0f;
            }
        }

        void Fire(float aim01)
        {
            var t = data.tuning;
            var cam = player.Camera.transform;
            var speed01 = Mathf.Clamp01(new Vector3(player.Motor.Velocity.x, 0f, player.Motor.Velocity.z).magnitude / player.Tuning.walkSpeed);
            var spread = Mathf.Lerp(t.hipSpread, t.aimSpread, aim01) + t.moveSpread * speed01 * (1f - 0.6f * aim01);
            if (!player.Motor.Grounded) spread += t.moveSpread;
            var dir = Spread(cam, spread);
            Vector3 end;

            if (Physics.Raycast(cam.position, dir, out var hit, t.range, hitMask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var target = hit.collider.GetComponentInParent<IDamageable>();
                var result = HitResult.None;
                if (target != null)
                {
                    var zone = hit.collider.GetComponent<HitZone>();
                    var damage = t.damage * (zone && zone.head ? t.headMultiplier : 1f);
                    result = target.TakeHit(new Hit
                    {
                        Damage = damage, Point = hit.point, Normal = hit.normal, Direction = dir,
                        Source = player.gameObject, Head = zone && zone.head,
                    });
                }
                var impact = target != null && data.enemyImpactFx ? data.enemyImpactFx : data.impactFx;
                FxPool.Spawn(impact, hit.point, Quaternion.LookRotation(hit.normal));
                if (target == null && hit.rigidbody) hit.rigidbody.AddForceAtPosition(dir * t.damage * 0.05f, hit.point, ForceMode.Impulse);

                if (result.Dealt > 0f)
                {
                    HitConfirmed?.Invoke(result);
                    if (result.Killed) cameraRig.AddTrauma(t.killTrauma);
                    Play(result.Killed ? data.killClip : data.hitClip, 1f);
                }
            }
            else end = cam.position + dir * t.range;

            var tracer = FxPool.Spawn(data.tracer, muzzle.position, Quaternion.identity);
            if (tracer) tracer.Set(muzzle.position, end);

            if (muzzleFlash) muzzleFlash.Play(true);
            if (muzzleLight)
            {
                muzzleLight.enabled = true;
                muzzleLightLeft = MuzzleLightTime;
            }
            var recoilScale = Mathf.Lerp(1f, 0.7f, aim01);
            cameraRig.Kick(new Vector2(t.recoilPitch, Random.Range(-t.recoilYaw, t.recoilYaw)) * recoilScale);
            cameraRig.AddTrauma(t.fireTrauma);
            if (motion) motion.Kick(t.viewKick);
            Play(data.fireClip, Random.Range(0.96f, 1.04f));
            if (data.cycleClip) Invoke(nameof(PlayCycle), Mathf.Min(0.35f, t.fireInterval * 0.4f));
            Fired?.Invoke();
        }

        void PlayCycle()
        {
            if (!State.Reloading) Play(data.cycleClip, 1f);
        }

        void OnReloadStarted()
        {
            Play(data.reloadClip, 1f);
            if (motion) motion.Reload(data.tuning.reloadTime);
        }

        void Play(AudioClip clip, float pitch)
        {
            if (!clip || !audioSource) return;
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip);
        }

        static Vector3 Spread(Transform cam, float degrees)
        {
            if (degrees <= 0f) return cam.forward;
            var r = Random.insideUnitCircle * Mathf.Tan(degrees * Mathf.Deg2Rad);
            return (cam.forward + cam.right * r.x + cam.up * r.y).normalized;
        }
    }
}
