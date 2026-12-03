using System;
using UnityEngine;

namespace AIPlayground.AI.Utility
{
    /// <summary>
    /// Response curves map a normalized input (0..1) to a normalized score (0..1).
    /// </summary>
    public static class ResponseCurves
    {
        public static readonly Func<float, float> Linear = x => x;
        public static readonly Func<float, float> InverseLinear = x => 1f - x;
        public static readonly Func<float, float> Quadratic = x => x * x;
        public static readonly Func<float, float> InverseQuadratic = x => (1f - x) * (1f - x);

        /// <summary>S-curve centered at <paramref name="midpoint"/>. Higher steepness = sharper switch.</summary>
        public static Func<float, float> Logistic(float midpoint, float steepness = 10f) =>
            x => 1f / (1f + Mathf.Exp(-steepness * (x - midpoint)));

        /// <summary>Mirrored S-curve: high below <paramref name="midpoint"/>, low above.</summary>
        public static Func<float, float> InverseLogistic(float midpoint, float steepness = 10f) =>
            x => 1f - 1f / (1f + Mathf.Exp(-steepness * (x - midpoint)));

        public static Func<float, float> Step(float threshold) => x => x >= threshold ? 1f : 0f;

        /// <summary>Keeps the result within [min, max] so a single factor never fully vetoes or dominates.</summary>
        public static Func<float, float> Range(Func<float, float> curve, float min, float max) =>
            x => Mathf.Lerp(min, max, curve(x));
    }
}
