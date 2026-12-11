using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Automatically bakes a NavMesh at runtime on Awake if the scene does not have baked NavMesh data yet.
/// Useful for lightweight test scenes and quick prototyping without manual Editor baking.
/// </summary>
[DefaultExecutionOrder(-100)]
public class RuntimeNavMeshBaker : MonoBehaviour
{
    public LayerMask includedLayers = ~0;
    public CollectObjects collectObjects = CollectObjects.All;
    public bool forceRebuildOnStart = true;

    private NavMeshSurface surface;

    private void Awake()
    {
        surface = GetComponent<NavMeshSurface>();
        if (surface == null)
        {
            surface = gameObject.AddComponent<NavMeshSurface>();
        }

        surface.collectObjects = collectObjects;
        surface.layerMask = includedLayers;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

        if (forceRebuildOnStart || !HasAnyNavMesh())
        {
            surface.BuildNavMesh();
        }
    }

    private static bool HasAnyNavMesh()
    {
        return NavMesh.SamplePosition(Vector3.zero, out _, 100f, NavMesh.AllAreas);
    }
}
