using System.Collections.Generic;
using UnityEngine;

namespace AIPlayground.AI.Utility
{
    /// <summary>
    /// A scored option. The score is the product of all considerations, corrected with
    /// the compensation factor from Dave Mark's "Infinite Axis Utility System" so actions
    /// with many considerations are not unfairly penalized, then multiplied by the weight.
    /// </summary>
    public class UtilityAction
    {
        public string Name { get; }
        public float Weight { get; }
        public float LastScore { get; private set; }
        public IReadOnlyList<Consideration> Considerations => _considerations;

        private readonly List<Consideration> _considerations = new();

        public UtilityAction(string name, float weight = 1f)
        {
            Name = name;
            Weight = weight;
        }

        public UtilityAction With(Consideration consideration)
        {
            _considerations.Add(consideration);
            return this;
        }

        public float Score()
        {
            if (_considerations.Count == 0)
            {
                LastScore = Weight;
                return LastScore;
            }

            var score = 1f;
            foreach (var consideration in _considerations)
            {
                score *= consideration.Evaluate();
                if (score <= 0f)
                    break;
            }

            var modification = 1f - 1f / _considerations.Count;
            var makeUp = (1f - score) * modification;
            score += makeUp * score;

            LastScore = Mathf.Clamp01(score) * Weight;
            return LastScore;
        }
    }
}
