using UnityEngine;
using UnityEngine.UI;

namespace Crossnumbers.V2.UI
{
    /// <summary>
    /// Keeps UI scale consistent for the 1080x1920 portrait reference when the display aspect changes.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class PortraitCanvasScaler : MonoBehaviour
    {
        private CanvasScaler _scaler;

        private void Awake()
        {
            _scaler = GetComponent<CanvasScaler>();
            Apply();
        }

        private void OnRectTransformDimensionsChange()
        {
            Apply();
        }

        private void Apply()
        {
            if (_scaler == null)
            {
                return;
            }

            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1080f, 1920f);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            var aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            const float portraitAspect = 1080f / 1920f;
            _scaler.matchWidthOrHeight = aspect >= portraitAspect ? 0f : 1f;
        }
    }
}
