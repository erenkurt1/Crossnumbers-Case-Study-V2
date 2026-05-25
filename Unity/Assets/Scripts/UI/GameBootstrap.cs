using Crossnumbers.V2.Core;
using Crossnumbers.V2.UI;
using UnityEngine;

namespace Crossnumbers.UI
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            UiEventSystemBootstrap.EnsureExists();
            var manager = gameObject.GetComponent<GameManager>();
            if (manager == null)
            {
                manager = gameObject.AddComponent<GameManager>();
            }

            manager.Initialize();
            Debug.Log("Crossnumbers runtime initialized.");
        }
    }
}
