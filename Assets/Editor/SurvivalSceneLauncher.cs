using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelSurvival
{
    public static class SurvivalSceneLauncher
    {
        const string ScenePath = "Assets/Scenes/Survival.unity";

        [InitializeOnLoadMethod]
        static void QueueDefaultScene()
        {
            EditorApplication.delayCall += OpenDefaultScene;
        }

        static void OpenDefaultScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount > 1) return;
            var scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && (!string.IsNullOrEmpty(scene.path) || scene.isDirty)) return;
            TryOpenSurvivalScene();
        }

        [MenuItem("Pixel Survival/Play game", priority = 0)]
        public static void PlayGame()
        {
            if (TryOpenSurvivalScene()) EditorApplication.isPlaying = true;
        }

        [MenuItem("Pixel Survival/Open game scene", priority = 1)]
        public static void OpenSurvivalScene() => TryOpenSurvivalScene();

        static bool TryOpenSurvivalScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return false;
            if (SceneManager.GetActiveScene().path == ScenePath) return true;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                Debug.LogError($"Pixel Platform Survival: missing scene at {ScenePath}.");
                return false;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single).IsValid();
        }
    }
}
