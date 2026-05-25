using UnityEngine;

namespace Crossnumbers.UI
{
    public static class AutoBootstrapInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureBootstrapExists()
        {
            var existing = Object.FindFirstObjectByType<GameBootstrap>();
            if (existing != null) return;

            var go = new GameObject("GameBootstrap");
            go.AddComponent<GameBootstrap>();
            Debug.Log("Auto-created GameBootstrap in scene.");
        }
    }
}
