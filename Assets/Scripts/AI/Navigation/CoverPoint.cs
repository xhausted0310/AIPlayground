using System.Collections.Generic;
using UnityEngine;

namespace AIPlayground.AI.Navigation
{
    /// <summary>A hand-placed (or generated) spot next to an obstacle that an agent may hide behind.</summary>
    public class CoverPoint : MonoBehaviour
    {
        private static readonly List<CoverPoint> All = new();
        public static IReadOnlyList<CoverPoint> Instances => All;

        public Object Occupant { get; private set; }
        public Vector3 Position => transform.position;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public bool IsFreeFor(Object agent) => Occupant == null || Occupant == agent;

        public bool TryClaim(Object agent)
        {
            if (!IsFreeFor(agent))
                return false;
            Occupant = agent;
            return true;
        }

        public void Release(Object agent)
        {
            if (Occupant == agent)
                Occupant = null;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Occupant != null ? new Color(1f, 0.4f, 0f) : new Color(0.2f, 0.8f, 1f);
            Gizmos.DrawSphere(transform.position + Vector3.up * 0.1f, 0.2f);
        }
    }
}
