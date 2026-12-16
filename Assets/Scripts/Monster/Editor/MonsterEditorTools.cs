#if UNITY_EDITOR
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class MonsterEditorTools
{
    private const string MonsterPrefabPath = "Assets/MonsterMutant/Prefab/CobbMonster.prefab";
    private const string TestScenePath = "Assets/Scenes/MonsterTestScene.unity";

    [MenuItem("Tools/Cobb Monster/Rebuild Asylum Navigation")]
    public static void RebuildAsylumNavigation()
    {
        var map = SceneManager.GetSceneByPath("Assets/Abandoned_Asylum/Show.unity");
        var gameplay = SceneManager.GetSceneByPath(TestScenePath);
        var surface = Object.FindAnyObjectByType<NavMeshSurface>();
        if (Application.isPlaying || !map.isLoaded || !gameplay.isLoaded || SceneManager.sceneCount != 2 ||
            surface == null || surface.gameObject.scene != gameplay || surface.navMeshData == null)
        {
            Debug.LogError("Откройте вместе Show и MonsterTestScene в режиме редактирования.");
            return;
        }

        // Moving leaves carve the mesh at runtime. Keep the entire doorway walkable at bake time.
        var ignores = new List<NavMeshBuildMarkup>();
        foreach (var door in Object.FindObjectsByType<DoorOpen>())
            ignores.Add(new NavMeshBuildMarkup { root = door.transform, ignoreFromBuild = true });
        foreach (var player in Object.FindObjectsByType<CharacterController>())
            ignores.Add(new NavMeshBuildMarkup { root = player.transform, ignoreFromBuild = true });

        var sources = new List<NavMeshBuildSource>();
        UnityEngine.AI.NavMeshBuilder.CollectSources((Transform)null, surface.layerMask,
            NavMeshCollectGeometry.PhysicsColliders, 0, ignores, sources);
        var settings = surface.GetBuildSettings();
        settings.agentRadius = .32f;
        settings.agentHeight = 1.85f;
        settings.overrideVoxelSize = true;
        settings.voxelSize = .065f;
        var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources,
            new Bounds(Vector3.zero, new Vector3(86, 32, 86)), Vector3.zero, Quaternion.identity);
        if (data == null)
        {
            Debug.LogError("Не удалось построить NavMesh для больницы.");
            return;
        }

        var asset = surface.navMeshData;
        surface.RemoveData();
        try
        {
            Undo.RegisterCompleteObjectUndo(asset, "Rebuild Asylum Navigation");
            data.name = asset.name;
            EditorUtility.CopySerialized(data, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
        finally
        {
            Object.DestroyImmediate(data);
            surface.AddData();
        }
    }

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

        if (Object.FindAnyObjectByType<MonsterPhaseManager>() == null)
        {
            GameObject managerObj = new GameObject("MonsterPhaseManager");
            managerObj.AddComponent<MonsterPhaseManager>();
            Undo.RegisterCreatedObjectUndo(managerObj, "Create MonsterPhaseManager");
        }

        Selection.activeGameObject = monsterObj;
        Debug.Log("[MonsterEditorTools] CobbMonster и MonsterPhaseManager добавлены на сцену. Не забудь запечь NavMesh (или добавить RuntimeNavMeshBaker).");
    }

    [MenuItem("Tools/Cobb Monster/Add Runtime NavMesh Baker")]
    public static void AddRuntimeNavMeshBaker()
    {
        if (Object.FindAnyObjectByType<RuntimeNavMeshBaker>() != null)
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
