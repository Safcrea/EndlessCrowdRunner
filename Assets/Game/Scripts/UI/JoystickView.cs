using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>Draws the floating stick from the input driver's events. Own canvas, no per-frame work.</summary>
    public sealed class JoystickView : MonoBehaviour
    {
        [SerializeField] PlayerInputDriver input;
        [SerializeField] RectTransform canvasRect;
        [SerializeField] RectTransform ring;
        [SerializeField] RectTransform knob;
        [SerializeField] Image ringImage;
        [SerializeField] Image knobImage;
        [Tooltip("Idle position as a fraction of the screen.")]
        [SerializeField] Vector2 idleViewport = new(0.5f, 0.17f);

        void Awake() => input.StickChanged += Show;

        void OnDestroy() => input.StickChanged -= Show;

        void Start() => Show(false, Vector2.zero, Vector2.zero);

        void Show(bool active, Vector2 ringScreen, Vector2 knobScreen)
        {
            var idle = new Vector2(Screen.width * idleViewport.x, Screen.height * idleViewport.y);
            ring.anchoredPosition = ToCanvas(active ? ringScreen : idle);
            knob.anchoredPosition = ToCanvas(active ? knobScreen : idle);
            float a = active ? 1f : 0.55f;
            ringImage.color = new Color(1f, 1f, 1f, 0.5f * a);
            knobImage.color = new Color(1f, 1f, 1f, 0.45f * a);
        }

        Vector2 ToCanvas(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local);
            return local + canvasRect.rect.size * 0.5f;
        }
    }
}
