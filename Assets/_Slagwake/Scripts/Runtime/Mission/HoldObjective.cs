using UnityEngine;

namespace Slagwake
{
    /// <summary>Stay alive (and near the marker) for a time, while reinforcements come in.</summary>
    public sealed class HoldObjective : Objective
    {
        public float seconds = 60f;
        [Tooltip("0 = anywhere. Outside this radius the clock stops.")]
        public float radius = 25f;
        public WaveSpawner reinforcements;

        float left;

        public override ObjectiveKind Kind => ObjectiveKind.Hold;

        public override void Begin()
        {
            base.Begin();
            left = seconds;
            if (reinforcements)
            {
                reinforcements.gameObject.SetActive(true);
                reinforcements.Begin();
            }
        }

        public override bool Tick(PlayerController player, float dt)
        {
            var inside = radius <= 0f || (player.transform.position - Marker.position).sqrMagnitude <= radius * radius;
            if (inside) left -= dt;
            return left <= 0f;
        }

        public override void End()
        {
            base.End();
            if (reinforcements) reinforcements.enabled = false;
        }

        public override string Status
        {
            get
            {
                var s = Mathf.CeilToInt(Mathf.Max(0f, left));
                return $"{text}  {s / 60}:{s % 60:00}";
            }
        }
    }
}
