using System;
using UnityEngine;

namespace Slagwake
{
    /// <summary>Gunfire and shouts. Soldiers within the radius hear it and come to look.</summary>
    public static class Noise
    {
        public static event Action<Vector3, float> Heard;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Heard = null;

        public static void Emit(Vector3 at, float radius) => Heard?.Invoke(at, radius);
    }
}
