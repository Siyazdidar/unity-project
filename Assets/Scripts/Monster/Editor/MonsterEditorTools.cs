#if UNITY_EDITOR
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
        Debug.Log("[MonsterEditorTools] CobbMonster и MonsterPhaseManager добавлены на сцену. Не забудь запечь NavMesh (или добавить RuntimeNavMeshBaker).");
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
