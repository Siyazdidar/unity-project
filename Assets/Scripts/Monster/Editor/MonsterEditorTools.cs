#if UNITY_EDITOR
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MonsterEditorTools
{
    private const string MonsterPrefabPath = "Assets/MonsterMutant/Prefab/CobbMonster.prefab";
    private const string TestScenePath = "Assets/Scenes/MonsterTestScene.unity";

    [MenuItem("Tools/Cobb Monster/Spawn Monster + Manager In Scene")]
    public static void SpawnMonsterInCurrentScene()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabPath);
        if (prefab == null)
        {
            Debug.LogError($"[MonsterEditorTools] Не найден префаб по пути {MonsterPrefabPath}");
            return;
        }

        GameObject monsterObj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(monsterObj, "Spawn Cobb Monster");

        if (SceneView.lastActiveSceneView != null)
        {
            monsterObj.transform.position = SceneView.lastActiveSceneView.pivot;
        }

        if (Object.FindFirstObjectByType<MonsterPhaseManager>() == null)
        {
            GameObject managerObj = new GameObject("MonsterPhaseManager");
            managerObj.AddComponent<MonsterPhaseManager>();
            Undo.RegisterCreatedObjectUndo(managerObj, "Create MonsterPhaseManager");
        }

        Selection.activeGameObject = monsterObj;
        Debug.Log("[MonsterEditorTools] CobbMonster и MonsterPhaseManager добавлены на сцену. Используй 'Tools/Cobb Monster/Fix Doors & Bake NavMesh' или добавь RuntimeNavMeshBaker.");
    }

    [MenuItem("Tools/Cobb Monster/Fix Doors & Bake NavMesh")]
    public static void FixDoorsAndBakeNavMesh()
    {
        DoorOpen[] doors = Object.FindObjectsByType<DoorOpen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i] == null) continue;
            Undo.RecordObject(doors[i].gameObject, "Mark Door Ignore NavMesh");
            doors[i].EnsureNavMeshIgnore();
            EditorUtility.SetDirty(doors[i].gameObject);
        }

        NavMeshSurface[] surfaces = Object.FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None);
        if (surfaces.Length == 0)
        {
            GameObject navObj = new GameObject("NavMeshSurface_Asylum");
            NavMeshSurface newSurface = navObj.AddComponent<NavMeshSurface>();
            newSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            newSurface.overrideVoxelSize = true;
            newSurface.voxelSize = 0.09f;
            Undo.RegisterCreatedObjectUndo(navObj, "Create NavMeshSurface");
            surfaces = new[] { newSurface };
        }

        for (int i = 0; i < surfaces.Length; i++)
        {
            if (surfaces[i] == null) continue;
            surfaces[i].overrideVoxelSize = true;
            surfaces[i].voxelSize = 0.09f;
            RuntimeNavMeshBaker.BuildNavMeshIgnoringDoors(surfaces[i]);
            EditorUtility.SetDirty(surfaces[i]);
        }

        Debug.Log($"[MonsterEditorTools] Исключено дверей из NavMesh: {doors.Length}, перепечено поверхностей: {surfaces.Length}.");
    }

    [MenuItem("Tools/Cobb Monster/Add Runtime NavMesh Baker")]
    public static void AddRuntimeNavMeshBaker()
    {
        if (Object.FindFirstObjectByType<RuntimeNavMeshBaker>() != null)
        {
            Debug.Log("[MonsterEditorTools] RuntimeNavMeshBaker уже есть на сцене.");
            return;
        }

        GameObject bakerObj = new GameObject("RuntimeNavMeshBaker");
        bakerObj.AddComponent<RuntimeNavMeshBaker>();
        Undo.RegisterCreatedObjectUndo(bakerObj, "Add RuntimeNavMeshBaker");
        Selection.activeGameObject = bakerObj;
    }

    [MenuItem("Tools/Cobb Monster/Open Monster Test Scene")]
    public static void OpenTestScene()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            EditorSceneManager.OpenScene(TestScenePath);
        }
    }
}
#endif
