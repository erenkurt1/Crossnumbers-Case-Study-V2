using Crossnumbers.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Crossnumbers.EditorTools
{
    public static class SceneRecoveryTools
    {
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        private const string MainScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Tools/Crossnumbers/Open Sample Scene (Safe)")]
        public static void OpenSampleSceneSafe()
        {
            if (!System.IO.File.Exists(SampleScenePath))
            {
                EditorUtility.DisplayDialog("Crossnumbers", "SampleScene not found at Assets/Scenes/SampleScene.unity", "OK");
                return;
            }

            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);
            EnsureBootstrapInActiveScene();
            EditorUtility.DisplayDialog("Crossnumbers", "SampleScene opened successfully.", "OK");
        }

        [MenuItem("Tools/Crossnumbers/Create Fresh Main Scene")]
        public static void CreateFreshMainScene()
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            scene.name = "Main";

            EnsureBootstrapInActiveScene();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), MainScenePath);
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            EditorUtility.DisplayDialog("Crossnumbers", "Fresh Main scene created at Assets/Scenes/Main.unity", "OK");
        }

        private static void EnsureBootstrapInActiveScene()
        {
            var existing = Object.FindObjectOfType<GameBootstrap>();
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                return;
            }

            var bootstrapGo = new GameObject("GameBootstrap");
            bootstrapGo.AddComponent<GameBootstrap>();
            Selection.activeGameObject = bootstrapGo;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }
    }
}
