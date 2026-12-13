using UnityEngine;

namespace Slagwake
{
    public enum FireStep { None, TelegraphStarted, Fire }

    /// <summary>Drone decisions with no Unity objects: where to fly and when to shoot.</summary>
    public static class DroneBrain
    {
        /// <summary>Hold a ring around the target at preferred range, circle it, keep hover height over the ground.</summary>
        public static Vector3 DesiredVelocity(DroneTuning t, Vector3 self, Vector3 target, float groundY, float strafeSign)
        {
            var flat = new Vector3(target.x - self.x, 0f, target.z - self.z);
            var dist = flat.magnitude;
            var toward = dist > 0.001f ? flat / dist : Vector3.forward;

            var radial = dist > t.preferredRange + t.rangeTolerance ? 1f
                : dist < t.preferredRange - t.rangeTolerance ? -1f : 0f;
            var tangent = Vector3.Cross(Vector3.up, toward) * strafeSign;
            var climb = Mathf.Clamp((groundY + t.hoverHeight - self.y) * 1.5f, -1f, 1f);

            return toward * (radial * t.moveSpeed) + tangent * t.strafeSpeed + Vector3.up * (climb * t.moveSpeed * 0.6f);
        }
    }

    /// <summary>Wait, telegraph, fire, repeat. Only counts down while the drone can see its target.</summary>
    public sealed class FireCycle
    {
        float timer;
        bool telegraphing;

        public bool Telegraphing => telegraphing;

        public FireCycle(float firstDelay) => timer = firstDelay;

        public FireStep Tick(float dt, bool canSee, float nextInterval, float telegraphTime)
        {
            if (telegraphing)
            {
                timer -= dt;
                if (timer > 0f) return FireStep.None;
                telegraphing = false;
                timer = nextInterval;
                return FireStep.Fire;
            }
            if (!canSee) return FireStep.None;
            timer -= dt;
            if (timer > 0f) return FireStep.None;
            telegraphing = true;
            timer = telegraphTime;
            return FireStep.TelegraphStarted;
        }
    }
}
