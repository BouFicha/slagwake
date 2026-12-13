using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Slagwake
{
    /// <summary>
    /// A hitscan gun held by the player. Shoots from the camera centre (what you aim at is what you hit);
    /// the tracer starts at the muzzle so it looks right.
    /// </summary>
    public sealed class HitscanWeapon : MonoBehaviour
    {
        const float MuzzleLightTime = 0.045f;

        [SerializeField] WeaponData data;
        [SerializeField] Transform muzzle;
        [SerializeField] CameraRig cameraRig;
        [SerializeField] ViewmodelMotion viewmodel;
        [SerializeField] ParticleSystem muzzleFlash;
        [SerializeField] Light muzzleLight;
        [SerializeField] AudioSource audioSource;
        [SerializeField] LayerMask hitMask = Layers.PlayerShots;

        public WeaponData Data => data;
        public WeaponState State { get; private set; }
        public event Action Fired;
        /// <summary>A shot that dealt damage. The HUD shows a hit marker, or a kill marker when Killed.</summary>
        public event Action<HitResult> HitConfirmed;

        PlayerController player;
        float muzzleLightLeft;

        void Awake()
        {
            State = new WeaponState(data.tuning);
            player = GetComponentInParent<PlayerController>();
            if (muzzleLight) muzzleLight.enabled = false;
            FxPool.Warm(data.tracer, 8);
            FxPool.Warm(data.impactFx, 8);
            FxPool.Warm(data.enemyImpactFx, 8);
        }

        void Update()
        {
            if (GameTime.Paused) return;
            var dt = Time.deltaTime;
            State.Tick(dt);

            var input = player.Inputs;
            if (input.ReloadPressed && State.StartReload()) OnReloadStarted();

            switch (State.Trigger(input.FirePressed, input.FireHeld))
            {
                case TriggerResult.Fired:
                    Fire();
                    if (State.Reloading) OnReloadStarted(); // emptied the magazine: auto-reload
                    break;
                case TriggerResult.Empty:
                    Play(data.emptyClip, 1f);
                    OnReloadStarted();
                    break;
            }

            if (muzzleLight && muzzleLightLeft > 0f)
            {
                muzzleLightLeft -= Time.unscaledDeltaTime;
                muzzleLight.enabled = muzzleLightLeft > 0f;
            }
        }

        void Fire()
        {
            var t = data.tuning;
            var cam = player.Camera.transform;
            var dir = Spread(cam, t.spreadDegrees);
            Vector3 end;

            if (Physics.Raycast(cam.position, dir, out var hit, t.range, hitMask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var target = hit.collider.GetComponentInParent<IDamageable>();
                var result = HitResult.None;
                if (target != null)
                {
                    result = target.TakeHit(new Hit
                    {
                        Damage = t.damage, Point = hit.point, Normal = hit.normal, Direction = dir,
                        Source = player.gameObject,
                    });
                }

                var impact = target != null && data.enemyImpactFx ? data.enemyImpactFx : data.impactFx;
                FxPool.Spawn(impact, hit.point, Quaternion.LookRotation(hit.normal));

                if (result.Dealt > 0f)
                {
                    HitConfirmed?.Invoke(result);
                    GameTime.HitStop(result.Killed ? t.hitStopOnKill : t.hitStopOnHit);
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
            cameraRig.Kick(new Vector2(t.recoilPitch, Random.Range(-t.recoilYaw, t.recoilYaw)));
            cameraRig.AddTrauma(t.fireTrauma);
            if (viewmodel) viewmodel.Kick(t.viewKick);
            Play(data.fireClip, Random.Range(0.95f, 1.05f));
            Fired?.Invoke();
        }

        void OnReloadStarted()
        {
            Play(data.reloadClip, 1f);
            if (viewmodel) viewmodel.Reload(data.tuning.reloadTime);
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
