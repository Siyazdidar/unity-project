using UnityEngine;
using UnityEngine.SceneManagement;

// The environment and the playable characters live in separate scenes.
internal static class AsylumScenes
{
    private const string EnvironmentPath = "Assets/Abandoned_Asylum/Show.unity";
    private const string GameplayPath = "Assets/Scenes/MonsterTestScene.unity";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        SceneManager.sceneLoaded -= LoadCompanion;
        SceneManager.sceneLoaded += LoadCompanion;
        LoadCompanion(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void LoadCompanion(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;

        string path;
        if (scene.path == EnvironmentPath) path = GameplayPath;
        else if (scene.path == GameplayPath) path = EnvironmentPath;
        else return;

        if (!SceneManager.GetSceneByPath(path).IsValid())
            SceneManager.LoadScene(path, LoadSceneMode.Additive);
    }
}
