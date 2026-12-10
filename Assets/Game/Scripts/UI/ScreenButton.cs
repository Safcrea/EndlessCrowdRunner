using System;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// A tappable HUD rect. The HUD has no EventSystem or raycasters: <see cref="PlayerInputDriver"/> hit-tests the
    /// visible buttons itself and calls <see cref="Press"/>. A press gives a quick squash so it feels like a button;
    /// Update runs only during that squash.
    /// </summary>
    public sealed class ScreenButton : MonoBehaviour
    {
        const float SquashTime = 0.16f;

        [SerializeField] RectTransform rect;

        float age = float.PositiveInfinity;

        public event Action Clicked;

        public bool Visible => rect.gameObject.activeInHierarchy;

        void Awake() => enabled = false;

        public bool Contains(Vector2 screenPoint) => RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint, null);

        public void Press()
        {
            age = 0f;
            enabled = true;
            Clicked?.Invoke();
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(age / SquashTime);
            float s = 1f - 0.1f * Mathf.Sin(t * Mathf.PI);
            rect.localScale = new Vector3(s, s, 1f);
            if (t >= 1f) enabled = false;
        }

        void OnDisable()
        {
            age = float.PositiveInfinity;
            if (rect) rect.localScale = Vector3.one;
        }
    }
}
