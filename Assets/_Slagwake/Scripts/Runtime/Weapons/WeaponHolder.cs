using System;
using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// The player's hands: which weapon is out, aiming down sights, lowering the gun to sprint or switch.
    /// Sits under the camera with ViewmodelMotion; each weapon is a child posed between its hip and aim poses.
    /// </summary>
    public sealed class WeaponHolder : MonoBehaviour
    {
        [SerializeField] HitscanWeapon[] weapons;
        [SerializeField] CameraRig cameraRig;
        [SerializeField] float switchTime = 0.5f;

        public HitscanWeapon Current => weapons[current];
        public HitscanWeapon[] Weapons => weapons;
        /// <summary>0 = hip, 1 = fully aimed.</summary>
        public float Aim01 { get; private set; }
        /// <summary>The scope overlay is up (the HUD draws it, the gun is hidden).</summary>
        public bool Scoped => Current.Data.tuning.scoped && Aim01 > 0.97f;
        public event Action<HitscanWeapon> Switched;

        PlayerController player;
        ViewmodelMotion motion;
        int current, pending = -1;
        float lower01, sprint01;

        void Awake()
        {
            player = GetComponentInParent<PlayerController>();
            motion = GetComponent<ViewmodelMotion>();
            for (var i = 0; i < weapons.Length; i++)
            {
                weapons[i].Bind(player, cameraRig, motion);
                weapons[i].gameObject.SetActive(i == current);
            }
        }

        void Update()
        {
            var dt = Time.deltaTime;
            if (GameTime.Paused || dt <= 0f) return;
            var input = player.Inputs;
            var frozen = player.Frozen;

            if (pending < 0 && !frozen)
            {
                var want = input.Weapon1Pressed ? 0 : input.Weapon2Pressed ? 1 : input.SwitchWeaponPressed ? (current + 1) % weapons.Length : -1;
                if (want >= 0 && want < weapons.Length && want != current) Select(want);
            }
            lower01 = Mathf.MoveTowards(lower01, pending >= 0 ? 1f : 0f, dt * 2f / switchTime);
            if (pending >= 0 && lower01 >= 1f)
            {
                Current.gameObject.SetActive(false);
                current = pending;
                pending = -1;
                Current.gameObject.SetActive(true);
                Switched?.Invoke(Current);
            }

            var t = Current.Data.tuning;
            var sprinting = player.Motor.Sprinting;
            sprint01 = Mathf.MoveTowards(sprint01, sprinting ? 1f : 0f, dt * 5f);
            var wantAim = !frozen && input.AimHeld && !sprinting && lower01 < 0.1f && !Current.State.Reloading;
            Aim01 = Mathf.MoveTowards(Aim01, wantAim ? 1f : 0f, dt / Mathf.Max(0.01f, t.aimTime));
            var ease = Aim01 * Aim01 * (3f - 2f * Aim01);

            player.Aiming = Aim01 > 0.5f;
            player.FovScale = Mathf.Lerp(1f, t.aimFovScale, Scoped ? 1f : ease * (t.scoped ? 0.3f : 1f));
            player.LookScale = Scoped ? t.aimFovScale * 1.2f : Mathf.Lerp(1f, 0.75f, ease);
            Current.SetVisible(!Scoped);

            var allowFire = !frozen && sprint01 < 0.3f && lower01 < 0.05f;
            Current.Tick(input, allowFire, Aim01, dt);
            if (motion) motion.AimWeight = ease;

            // pose: hip <-> sights, then lowered for switching and swung aside for sprinting
            var w = Current.transform;
            var pos = Vector3.Lerp(Current.hipPosition, Current.aimPosition, ease);
            var rot = Quaternion.Slerp(Quaternion.Euler(Current.hipEuler), Quaternion.Euler(Current.aimEuler), ease);
            pos += new Vector3(-0.03f, -0.06f, -0.03f) * sprint01 + new Vector3(0f, -0.28f, -0.05f) * lower01;
            rot = Quaternion.Euler(18f * sprint01 + 50f * lower01, -28f * sprint01, 14f * sprint01) * rot;
            w.localPosition = pos;
            w.localRotation = rot;
        }

        void Select(int index)
        {
            Current.State.CancelReload();
            pending = index;
        }
    }
}
