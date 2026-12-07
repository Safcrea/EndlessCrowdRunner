using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Fits its RectTransform to Screen.safeArea (notches, rounded corners). Re-applies only when the canvas
    /// reports a size change, instead of checking every frame.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        [SerializeField] RectTransform target;
        Rect applied;

        void OnEnable() => Apply();

        void OnRectTransformDimensionsChange() => Apply();

        void Apply()
        {
            var safe = Screen.safeArea;
            if (safe == applied || Screen.width <= 0 || Screen.height <= 0 || !target) return;
            applied = safe;
            target.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            target.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        }
    }
}
