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

        [Header("Moving parts, the working hand and spent cases (all optional)")]
        [SerializeField] WeaponRig rig;
        [SerializeField] ShellEjector shells;
        [SerializeField] Transform ejectPort;
        [SerializeField] Camera viewCamera;

        public WeaponData Data => data;
        public WeaponState State { get; private set; }
        /// <summary>This frame's move (bolt cycle, reload, slide kick): the holder adds its offset to the gun.</summary>
        public WeaponMoves.Pose Pose { get; private set; }
        public event Action Fired;
        /// <summary>A shot that dealt damage. The HUD shows a hit marker, or a kill marker when Killed.</summary>
        public event Action<HitResult> HitConfirmed;

        PlayerController player;
        CameraRig cameraRig;
        ViewmodelMotion motion;
        Renderer[] renderers;
        float muzzleLightLeft, cyclePrev = 1f, reloadPrev = 1f, sinceShot = 10f;
        bool visible = true, chamberSpent;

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

            sinceShot += dt;
            Pose = data.action == WeaponAction.Bolt ? BoltMoves() : SlideMoves();
            if (rig) rig.Apply(Pose);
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
            cyclePrev = 0f;
            sinceShot = 0f;
            chamberSpent = data.action == WeaponAction.Bolt;
            if (data.action == WeaponAction.Slide) Eject(); // the slide throws the case with the shot
            Fired?.Invoke();
        }

        void OnReloadStarted() => reloadPrev = 0f;

        /// <summary>Rifle: the reload wins over the bolt cycle (emptying the clip goes straight into loading).</summary>
        WeaponMoves.Pose BoltMoves()
        {
            if (State.Reloading)
            {
                var r = State.Reload01;
                if (WeaponMoves.Crossed(reloadPrev, r, WeaponMoves.LoadOpenAt)) Play(data.boltOpenClip, 1f);
                if (WeaponMoves.Crossed(reloadPrev, r, WeaponMoves.LoadEjectAt) && chamberSpent) Eject();
                if (WeaponMoves.Crossed(reloadPrev, r, WeaponMoves.LoadClipAt)) Play(data.loadClip, 1f);
                if (WeaponMoves.Crossed(reloadPrev, r, WeaponMoves.LoadCloseAt)) Play(data.boltCloseClip, 1f);
                reloadPrev = r;
                cyclePrev = 1f;
                return WeaponMoves.RifleReload(r);
            }
            if (!State.Cycling || cyclePrev >= 1f) return WeaponMoves.Rest;
            var c = State.Cycle01;
            if (WeaponMoves.Crossed(cyclePrev, c, WeaponMoves.BoltOpenAt)) Play(data.boltOpenClip, Random.Range(0.97f, 1.03f));
            if (WeaponMoves.Crossed(cyclePrev, c, WeaponMoves.BoltEjectAt)) Eject();
            if (WeaponMoves.Crossed(cyclePrev, c, WeaponMoves.BoltCloseAt)) Play(data.boltCloseClip, Random.Range(0.97f, 1.03f));
            cyclePrev = c;
            return WeaponMoves.BoltCycle(c);
        }

        /// <summary>Pistol: the slide kicks with each shot and locks back on the last round until the reload lets it go.</summary>
        WeaponMoves.Pose SlideMoves()
        {
            var p = WeaponMoves.Rest;
            var r = State.Reloading ? State.Reload01 : 1f;
            if (State.Reloading)
            {
                if (WeaponMoves.Crossed(reloadPrev, r, WeaponMoves.MagOutAt)) Play(data.unloadClip, 1f);
                if (WeaponMoves.Crossed(reloadPrev, r, WeaponMoves.MagInAt)) Play(data.loadClip, 1f);
                if (WeaponMoves.Crossed(reloadPrev, r, WeaponMoves.SlideReleaseAt)) Play(data.releaseClip, 1f);
                reloadPrev = r;
                p = WeaponMoves.PistolReload(r);
            }
            var locked = State.Ammo == 0 && (!State.Reloading || r < WeaponMoves.SlideReleaseAt);
            p.Slide = locked ? 1f : WeaponMoves.SlideKick(Mathf.Clamp01(sinceShot / 0.11f));
            return p;
        }

        void Eject()
        {
            chamberSpent = false;
            if (shells && player) shells.Eject(ejectPort, viewCamera, player.Camera, player.Motor.Velocity);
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
