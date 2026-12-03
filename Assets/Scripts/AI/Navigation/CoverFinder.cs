using UnityEngine;
using UnityEngine.AI;

namespace AIPlayground.AI.Navigation
{
    /// <summary>
    /// Finds the best reachable cover point that blocks line of sight from a threat.
    /// Candidates come from <see cref="CoverPoint"/> markers, are snapped to the NavMesh,
    /// tested with a raycast towards the threat and scored by path length and danger.
    /// </summary>
    public static class CoverFinder
    {
        private const float CoverEyeHeight = 1.2f;
        private static readonly NavMeshPath Path = new();

        public static CoverPoint FindBest(Vector3 agentPosition, Vector3 threatEye, Object agent,
            float maxSearchDistance = 25f, float minThreatDistance = 4f)
        {
            CoverPoint best = null;
            var bestScore = float.MaxValue;

            foreach (var point in CoverPoint.Instances)
            {
                if (!point.IsFreeFor(agent))
                    continue;

                var position = point.Position;
                if ((position - agentPosition).sqrMagnitude > maxSearchDistance * maxSearchDistance)
                    continue;

                var threatDistance = Vector3.Distance(position, threatEye);
                if (threatDistance < minThreatDistance)
                    continue;

                if (!IsHiddenFrom(position, threatEye))
                    continue;

                if (!NavMesh.SamplePosition(position, out var hit, 0.6f, NavMesh.AllAreas))
                    continue;

                var pathLength = PathLength(agentPosition, hit.position);
                if (pathLength < 0f)
                    continue;

                // Prefer short paths; penalize running towards the threat.
                var towardsThreat = Vector3.Dot((hit.position - agentPosition).normalized, (threatEye - agentPosition).normalized);
                var score = pathLength + Mathf.Max(0f, towardsThreat) * 6f - Mathf.Min(threatDistance, 15f) * 0.3f;

                if (score < bestScore)
                {
                    bestScore = score;
                    best = point;
                }
            }

            return best;
        }

        public static bool IsHiddenFrom(Vector3 groundPosition, Vector3 threatEye)
        {
            var eye = groundPosition + Vector3.up * CoverEyeHeight;
            return Physics.Linecast(eye, threatEye, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                   && hit.collider.GetComponentInParent<UnityEngine.CharacterController>() == null
                   && hit.collider.GetComponentInParent<NavMeshAgent>() == null;
        }

        /// <returns>Path length in meters or -1 when there is no complete path.</returns>
        public static float PathLength(Vector3 from, Vector3 to)
        {
            if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, Path) || Path.status != NavMeshPathStatus.PathComplete)
                return -1f;

            var length = 0f;
            var corners = Path.corners;
            for (var i = 1; i < corners.Length; i++)
                length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }
    }
}
