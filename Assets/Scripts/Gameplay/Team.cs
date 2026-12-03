using UnityEngine;

namespace AIPlayground.Gameplay
{
    public enum TeamId
    {
        Player,
        Enemy
    }

    public class Team : MonoBehaviour
    {
        public TeamId id;

        /// <summary>Point other agents aim at / look for (chest height).</summary>
        public Vector3 AimPoint => transform.position + Vector3.up * 1.3f;
    }
}
