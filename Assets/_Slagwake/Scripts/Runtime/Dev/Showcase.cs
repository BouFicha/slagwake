using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// A scripted pair of hands for filming the weapons (-sw-showcase): the player stands still and works through
    /// shots, the bolt, a clip reload, a switch, the pistol and a sprint on a fixed timetable while the view drifts a
    /// little, as if held. Dev and trailer footage only.
    /// </summary>
    public sealed class Showcase : MonoBehaviour, IPlayerInput
    {
        // (second, action): F fire, A aim, a stop aiming, R reload, 1 rifle, 2 pistol, S sprint, s stop sprinting
        static readonly (float at, char act)[] Timetable =
        {
            (1.2f, 'F'), (2.8f, 'F'), (4.4f, 'F'), (6.0f, 'R'), (9.4f, 'A'), (10.2f, 'F'), (10.3f, 'a'),
            (12.2f, '2'), (13.4f, 'F'), (13.8f, 'F'), (14.2f, 'F'), (14.6f, 'F'), (15.4f, 'R'), (17.8f, 'F'),
            (18.6f, '1'), (19.8f, 'S'), (21.8f, 's'), (22.8f, 'F'),
        };

        PlayerController bound;
        Vector2 look;
        float time;
        int next;
        bool aim, sprint, fire, reload, rifle, pistol;

        public Vector2 Move => sprint ? Vector2.up : Vector2.zero;
        public Vector2 LookDegrees(float mouseSensitivity, float gamepadSpeed, float unscaledDt) => look;
        public bool FirePressed => fire;
        public bool FireHeld => fire;
        public bool AimHeld => aim;
        public bool JumpPressed => false;
        public bool SprintHeld => sprint;
        public bool CrouchHeld => false;
        public bool ReloadPressed => reload;
        public bool InteractHeld => false;
        public bool Weapon1Pressed => rifle;
        public bool Weapon2Pressed => pistol;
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
                time = 0f;
                next = 0;
            }
            fire = reload = rifle = pistol = false;
            var dt = Time.deltaTime;
            time += dt;
            for (; next < Timetable.Length && time >= Timetable[next].at; next++)
            {
                switch (Timetable[next].act)
                {
                    case 'F': fire = true; break;
                    case 'A': aim = true; break;
                    case 'a': aim = false; break;
                    case 'R': reload = true; break;
                    case '1': rifle = true; break;
                    case '2': pistol = true; break;
                    case 'S': sprint = true; break;
                    case 's': sprint = false; break;
                }
            }
            // a slow handheld drift; look is scaled by sensitivity downstream, so undo that
            look = new Vector2(Mathf.Sin(time * 0.37f) * 3f, Mathf.Sin(time * 0.29f + 1f) * 1.2f) * dt;
            var scale = player.LookScale * GameSettings.Sensitivity;
            if (scale > 0.01f) look /= scale;
        }
    }
}
