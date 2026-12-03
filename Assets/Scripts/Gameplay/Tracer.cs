using UnityEngine;

namespace AIPlayground.Gameplay
{
    /// <summary>Short-lived line that visualizes a hitscan shot.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public class Tracer : MonoBehaviour
    {
        private const float Lifetime = 0.06f;
        private static Material _material;

        public static void Spawn(Vector3 from, Vector3 to, Color color)
        {
            var go = new GameObject("Tracer");
            var line = go.AddComponent<LineRenderer>();
            if (_material == null)
                _material = new Material(Shader.Find("Sprites/Default"));

            line.sharedMaterial = _material;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startWidth = 0.06f;
            line.endWidth = 0.02f;
            line.startColor = color;
            line.endColor = color;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<Tracer>();
            Destroy(go, Lifetime);
        }
    }
}
