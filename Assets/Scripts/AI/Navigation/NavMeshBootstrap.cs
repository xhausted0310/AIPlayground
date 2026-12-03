using Unity.AI.Navigation;
using UnityEngine;

namespace AIPlayground.AI.Navigation
{
    /// <summary>Safety net: bakes the NavMesh at runtime if the scene was saved without baked data.</summary>
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(NavMeshSurface))]
    public class NavMeshBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            var surface = GetComponent<NavMeshSurface>();
            if (surface.navMeshData == null)
            {
                Debug.LogWarning("[AIPlayground] NavMesh was not baked, building it at runtime.");
                surface.BuildNavMesh();
            }
        }
    }
}
