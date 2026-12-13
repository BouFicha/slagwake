using UnityEngine;

namespace Slagwake
{
    [CreateAssetMenu(menuName = "Slagwake/Enemies/Scrap Drone", fileName = "ScrapDrone")]
    public sealed class DroneData : EnemyData
    {
        public DroneTuning tuning = new DroneTuning();
        public MoltenBolt bolt;
        public AudioClip telegraphClip;
        public AudioClip fireClip;
    }
}
