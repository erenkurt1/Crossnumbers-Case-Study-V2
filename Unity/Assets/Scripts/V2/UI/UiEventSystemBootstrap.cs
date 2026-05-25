using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace Crossnumbers.V2.UI
{
    /// <summary>
    /// Ensures UI clicks and drags work at runtime (requires EventSystem + correct input module).
    /// </summary>
    public static class UiEventSystemBootstrap
    {
        public static void EnsureExists()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }
    }
}
