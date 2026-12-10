using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// Draws the floating stick from the input driver's events, only during a run (the menus own the bottom of the
    /// screen otherwise). The stick is small and fades to a faint outline just after a touch, so a thumb on it
    /// hides little and nothing draws the eye. Own canvas; Update runs only while fading.
    /// </summary>
    public sealed class JoystickView : MonoBehaviour
    {
        [SerializeField] PlayerInputDriver input;
        [SerializeField] RunEvents events;
        [SerializeField] RectTransform canvasRect;
        [SerializeField] RectTransform ring;
        [SerializeField] RectTransform knob;
        [SerializeField] Image ringImage;
        [SerializeField] Image knobImage;
        [Tooltip("Idle position as a fraction of the screen.")]
        [SerializeField] Vector2 idleViewport = new(0.5f, 0.17f);

        [Tooltip("Opacity once faded, as a share of full.")]
        [SerializeField] float restingAlpha = 0.28f;
        [SerializeField] float fadeDelay = 0.25f;
        [SerializeField] float fadeTime = 0.5f;

        float touchTime;
        bool wasActive;

        void Awake()
        {
            enabled = false;
            input.StickChanged += Show;
            events.StateChanged += OnStateChanged;
        }

        void OnDestroy()
        {
            input.StickChanged -= Show;
            events.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(GameState state)
        {
            bool visible = state == GameState.Running;
            ringImage.enabled = knobImage.enabled = visible;
        }

        void Start() => Show(false, Vector2.zero, Vector2.zero);

        void Show(bool active, Vector2 ringScreen, Vector2 knobScreen)
        {
            var idle = new Vector2(Screen.width * idleViewport.x, Screen.height * idleViewport.y);
            ring.anchoredPosition = ToCanvas(active ? ringScreen : idle);
            knob.anchoredPosition = ToCanvas(active ? knobScreen : idle);
            if (active && !wasActive) touchTime = Time.unscaledTime;
            wasActive = active;
            Fade(active ? 1f : restingAlpha);
            enabled = active;
        }

        void Update() => Fade(1f - (1f - restingAlpha) * Mathf.Clamp01((Time.unscaledTime - touchTime - fadeDelay) / fadeTime));

        void Fade(float a)
        {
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
