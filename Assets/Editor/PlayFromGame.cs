using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Pressing Play starts the game, whichever scene is open. The test scenes below still play themselves.
[InitializeOnLoad]
public static class PlayFromGame
{
    static PlayFromGame()
    {
        if (Application.isBatchMode) return; // the verify runs choose their own scene
        EditorApplication.delayCall += Apply;
        EditorSceneManager.activeSceneChangedInEditMode += (_, _) => Apply();
    }

    public static void Apply()
    {
        var open = SceneManager.GetActiveScene().name;
        EditorSceneManager.playModeStartScene = open is "UI_Preview" or "M0_Test"
            ? null
            : AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Game.unity");
    }
}
