using UnityEngine;

namespace SHIC.UI
{
    [RequireComponent(typeof(RectTransform))]
    public class SeekUISafeArea : MonoBehaviour
    {
        private void OnEnable() { Apply(); }
        private void Update() { Apply(); }
        private void Apply()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var rect = (RectTransform)transform;
            Rect safe = Screen.safeArea;
            rect.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            rect.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
