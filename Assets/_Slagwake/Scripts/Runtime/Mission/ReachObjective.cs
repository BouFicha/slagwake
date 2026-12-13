using UnityEngine;

namespace Slagwake
{
    /// <summary>Get to a place.</summary>
    public sealed class ReachObjective : Objective
    {
        public float radius = 3f;

        public override ObjectiveKind Kind => ObjectiveKind.Reach;

        public override bool Tick(PlayerController player, float dt)
        {
            var d = player.transform.position - Marker.position;
            d.y *= 0.5f; // a little forgiving vertically (stairs, ramps)
            return d.sqrMagnitude <= radius * radius;
        }
    }
}
