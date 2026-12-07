using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// The "Dodged!" / "Close call!" pill. It lives on its own canvas so its animation never rebuilds the rest
    /// of the HUD, and its Update only runs while a popup is showing.
    /// </summary>
    public sealed class PopupView : MonoBehaviour
    {
        const float Duration = 0.9f;

        [SerializeField] RunEvents events;
        [SerializeField] RectTransform pill;
        [SerializeField] Text label;
        [SerializeField] CanvasGroup group;

        float timer;

        void Awake()
        {
            events.PopupRequested += Show;
            events.StateChanged += OnStateChanged;
            group.alpha = 0f;
            enabled = false;
        }

        void OnDestroy()
        {
            events.PopupRequested -= Show;
            events.StateChanged -= OnStateChanged;
        }

        void Show(string text)
        {
            label.text = text;
            timer = Duration;
            group.alpha = 1f;
            enabled = true;
        }

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Ready) return;
            timer = 0f;
            group.alpha = 0f;
            enabled = false;
        }

        void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer <= 0f)
            {
                group.alpha = 0f;
                enabled = false;
                return;
            }
            float k = 1f - timer / Duration;
            float scale = k < 0.15f ? Mathf.Lerp(0.6f, 1.12f, k / 0.15f) : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((k - 0.15f) / 0.15f));
            pill.localScale = new Vector3(scale, scale, 1f);
            group.alpha = k < 0.75f ? 1f : Mathf.Lerp(1f, 0f, (k - 0.75f) / 0.25f);
        }
    }
}
