using System.Collections.Generic;

namespace AIPlayground.AI.Utility
{
    /// <summary>
    /// Picks the highest scoring action. The currently active action gets a small
    /// bonus (inertia) so the agent does not flicker between two close options.
    /// </summary>
    public class UtilityReasoner
    {
        public float Inertia { get; set; } = 0.1f;
        public IReadOnlyList<UtilityAction> Actions => _actions;

        private readonly List<UtilityAction> _actions = new();

        public UtilityReasoner Add(UtilityAction action)
        {
            _actions.Add(action);
            return this;
        }

        /// <returns>Index of the best action, or -1 when every action scored zero.</returns>
        public int SelectBest(int currentIndex)
        {
            var best = -1;
            var bestScore = 0f;

            for (var i = 0; i < _actions.Count; i++)
            {
                var score = _actions[i].Score();
                if (i == currentIndex && score > 0f)
                    score += Inertia;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            return best;
        }
    }
}
