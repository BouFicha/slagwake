using UnityEngine;

namespace Slagwake
{
    [CreateAssetMenu(menuName = "Slagwake/Movement Settings", fileName = "MovementSettings")]
    public sealed class MovementSettings : ScriptableObject
    {
        public MovementTuning tuning = new MovementTuning();
    }
}
