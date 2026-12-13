using UnityEngine;

namespace Slagwake
{
    /// <summary>Kill every soldier in a group (children of the given roots, or listed).</summary>
    public sealed class ClearObjective : Objective
    {
        public SoldierAI[] soldiers = new SoldierAI[0];

        public override ObjectiveKind Kind => ObjectiveKind.Clear;

        int Remaining
        {
            get
            {
                var n = 0;
                foreach (var s in soldiers)
                    if (s && s.isActiveAndEnabled && s.State != SoldierState.Dead) n++;
                return n;
            }
        }

        public override bool Tick(PlayerController player, float dt) => Remaining == 0;

        public override string Status => $"{text}  ({Remaining} left)";
    }
}
