using System;
using UnityEngine;

namespace Slagwake
{
    [Serializable]
    public sealed class SpawnGroup
    {
        public Enemy prefab;
        public int count = 3;
        [Tooltip("Seconds between each enemy of this group.")]
        public float interval = 0.4f;
    }

    [Serializable]
    public sealed class Wave
    {
        public float delayBefore = 1.5f;
        public SpawnGroup[] groups = Array.Empty<SpawnGroup>();
    }

    [CreateAssetMenu(menuName = "Slagwake/Wave Set", fileName = "Waves")]
    public sealed class WaveSet : ScriptableObject
    {
        public Wave[] waves = Array.Empty<Wave>();
    }
}
