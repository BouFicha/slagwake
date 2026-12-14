using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// A damped spring chasing a target. Under-damped, it overshoots and settles: that overshoot is what makes
    /// recoil, landings and weapon sway read as weight instead of a linear slide.
    /// </summary>
    public struct Spring3
    {
        const float MaxStep = 1f / 120f; // fixed substeps keep stiff springs stable at low frame rates

        public Vector3 Value;
        public Vector3 Velocity;

        public void Step(Vector3 target, float stiffness, float damping, float dt)
        {
            while (dt > 0f)
            {
                var h = Mathf.Min(dt, MaxStep);
                Velocity += (stiffness * (target - Value) - damping * Velocity) * h;
                Value += Velocity * h;
                dt -= h;
            }
        }

        public void Impulse(Vector3 velocity) => Velocity += velocity;
    }
}
