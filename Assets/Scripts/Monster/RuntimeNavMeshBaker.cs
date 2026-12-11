using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Automatically bakes a NavMesh at runtime on Awake, cleanly excluding all DoorOpen leaves
/// so monsters can path through doorways and open closed doors instead of hitting invisible walls.
/// Also provides a startup check to auto-repair stale baked NavMeshSurface data blocked by doors.
/// </summary>
[DefaultExecutionOrder(-100)]
public class RuntimeNavMeshBaker : MonoBehaviour
{
    public LayerMask includedLayers = ~0;
    public CollectObjects collectObjects = CollectObjects.All;
    public bool forceRebuildOnStart = true;
    public bool overrideDoorwayVoxelSize = true;
    public float doorwayVoxelSize = 0.09f;

    private static int lastValidatedSceneHandle = -1;
    private NavMeshSurface surface;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetSceneCache()
    {
        lastValidatedSceneHandle = -1;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        lastValidatedSceneHandle = -1;
    }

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

        if (overrideDoorwayVoxelSize)
        {
            surface.overrideVoxelSize = true;
            surface.voxelSize = doorwayVoxelSize;
        }

        if (forceRebuildOnStart || !HasAnyNavMesh())
        {
            BuildNavMeshIgnoringDoors(surface);
            lastValidatedSceneHandle = gameObject.scene.handle;
        }
    }

    /// <summary>
    /// Builds a NavMeshSurface while temporarily disabling all DoorOpen leaf colliders
    /// and marking every DoorOpen with NavMeshModifier (ignoreFromBuild = true).
    /// </summary>
    public static void BuildNavMeshIgnoringDoors(NavMeshSurface targetSurface)
    {
        if (targetSurface == null)
        {
            return;
        }

        DoorOpen[] doors = FindObjectsByType<DoorOpen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        List<Collider> disabledColliders = new List<Collider>(doors.Length * 2);
        List<NavMeshObstacle> disabledObstacles = new List<NavMeshObstacle>(doors.Length);

        for (int i = 0; i < doors.Length; i++)
        {
            DoorOpen door = doors[i];
            if (door == null)
            {
                continue;
            }

            door.EnsureNavMeshIgnore();

            Collider[] cols = door.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++)
            {
                if (cols[c] != null && cols[c].enabled)
                {
                    cols[c].enabled = false;
                    disabledColliders.Add(cols[c]);
                }
            }

            NavMeshObstacle[] obstacles = door.GetComponentsInChildren<NavMeshObstacle>(true);
            for (int o = 0; o < obstacles.Length; o++)
            {
                if (obstacles[o] != null && obstacles[o].enabled)
                {
                    obstacles[o].enabled = false;
                    disabledObstacles.Add(obstacles[o]);
                }
            }
        }

        try
        {
            targetSurface.BuildNavMesh();
        }
        finally
        {
            for (int i = 0; i < disabledColliders.Count; i++)
            {
                if (disabledColliders[i] != null)
                {
                    disabledColliders[i].enabled = true;
                }
            }

            for (int i = 0; i < disabledObstacles.Count; i++)
            {
                if (disabledObstacles[i] != null)
                {
                    disabledObstacles[i].enabled = true;
                }
            }
        }
    }

    /// <summary>
    /// Called by MonsterBrain on Start. If the scene has a manually baked NavMeshSurface
    /// whose doorway navmesh was accidentally carved out by closed doors, rebuilds it cleanly once.
    /// </summary>
    public static void EnsureSceneNavMeshPassesThroughDoors()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (lastValidatedSceneHandle == activeScene.handle)
        {
            return;
        }

        lastValidatedSceneHandle = activeScene.handle;

        DoorOpen[] doors = FindObjectsByType<DoorOpen>(FindObjectsSortMode.None);
        if (doors.Length == 0)
        {
            return;
        }

        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i] != null)
            {
                doors[i].EnsureNavMeshIgnore();
            }
        }

        if (!AreAnyDoorwaysBlockedOnNavMesh(doors))
        {
            return;
        }

        NavMeshSurface[] surfaces = FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None);
        for (int i = 0; i < surfaces.Length; i++)
        {
            NavMeshSurface s = surfaces[i];
            if (s == null || !s.enabled)
            {
                continue;
            }

            s.overrideVoxelSize = true;
            s.voxelSize = Mathf.Min(s.voxelSize > 0.01f ? s.voxelSize : 0.09f, 0.09f);
            BuildNavMeshIgnoringDoors(s);
        }
    }

    private static bool AreAnyDoorwaysBlockedOnNavMesh(DoorOpen[] doors)
    {
        int checkedCount = 0;
        for (int i = 0; i < doors.Length && checkedCount < 8; i++)
        {
            DoorOpen door = doors[i];
            if (door == null)
            {
                continue;
            }

            Collider col = door.GetComponentInChildren<Collider>();
            if (col == null)
            {
                continue;
            }

            Bounds b = col.bounds;
            Vector3 center = new Vector3(b.center.x, b.min.y + 0.15f, b.center.z);
            Vector3 normal = b.size.x < b.size.z ? Vector3.right : Vector3.forward;

            Vector3 sideA = center + normal * 0.9f;
            Vector3 sideB = center - normal * 0.9f;

            if (!NavMesh.SamplePosition(sideA, out NavMeshHit hitA, 1.5f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(sideB, out NavMeshHit hitB, 1.5f, NavMesh.AllAreas))
            {
                continue;
            }

            checkedCount++;
            if (NavMesh.Raycast(hitA.position, hitB.position, out _, NavMesh.AllAreas))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasAnyNavMesh()
    {
        return NavMesh.SamplePosition(Vector3.zero, out _, 100f, NavMesh.AllAreas);
    }
}
