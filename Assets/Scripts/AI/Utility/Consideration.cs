using System;
using UnityEngine;

namespace AIPlayground.AI.Utility
{
    /// <summary>One factor of a utility decision: an input read from the world plus a response curve.</summary>
    public class Consideration
    {
        public string Name { get; }
        public float LastScore { get; private set; }

        private readonly Func<float> _input;
        private readonly Func<float, float> _curve;

        public Consideration(string name, Func<float> input, Func<float, float> curve = null)
        {
            Name = name;
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _curve = curve ?? ResponseCurves.Linear;
        }

        public float Evaluate()
        {
            var x = Mathf.Clamp01(_input());
            LastScore = Mathf.Clamp01(_curve(x));
            return LastScore;
        }
    }
}
