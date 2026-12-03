using System;
using UnityEngine;

namespace AIPlayground.Gameplay
{
    /// <summary>Global "sound" bus: gunshots are broadcast and listeners decide if they hear them.</summary>
    public static class NoiseSystem
    {
        public static event Action<Vector3, float, GameObject> NoiseMade;

        public static void Emit(Vector3 position, float radius, GameObject source) =>
            NoiseMade?.Invoke(position, radius, source);
    }
}
