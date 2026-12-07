using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// The "you earned it" moment when a power-up is grabbed: a full-screen colour flash and a title that stamps
    /// in big and settles, with a one-line promise of what it does. Own canvas; Update runs only while showing.
    /// </summary>
    public sealed class PowerupBannerView : MonoBehaviour
    {
        const float FlashTime = 0.35f;
        const float StampTime = 0.22f;
        const float HoldTime = 1.1f;
        const float FadeTime = 0.3f;

        [SerializeField] RunEvents events;
        [SerializeField] Image flash;
        [SerializeField] RectTransform banner;
        [SerializeField] CanvasGroup bannerGroup;
        [SerializeField] Text title;
        [SerializeField] Text subtitle;
        [SerializeField] Color boostColor = new(1f, 0.71f, 0.2f);
        [SerializeField] Color magnetColor = new(0.91f, 0.27f, 0.24f);

        float age = float.PositiveInfinity;
        Color flashColor;

        void Awake()
        {
            events.PowerupCollected += Show;
            events.StateChanged += OnStateChanged;
            Hide();
        }

        void OnDestroy()
        {
            events.PowerupCollected -= Show;
            events.StateChanged -= OnStateChanged;
        }

        void Show(CollectibleKind kind, Vector3 position)
        {
            bool magnet = kind == CollectibleKind.Magnet;
            flashColor = magnet ? magnetColor : boostColor;
            title.text = magnet ? "MAGNET!" : "SPEED BOOST!";
            title.color = flashColor;
            subtitle.text = magnet ? "Coins fly to you" : "Smash through everything!";
            age = 0f;
            flash.enabled = true;
            enabled = true;
        }

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Running) Hide();
        }

        void Hide()
        {
            age = float.PositiveInfinity;
            flash.enabled = false;
            bannerGroup.alpha = 0f;
            enabled = false;
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;

            float f = Mathf.Clamp01(1f - age / FlashTime);
            var c = flashColor;
            c.a = 0.45f * f * f;
            flash.color = c;
            if (f <= 0f && flash.enabled) flash.enabled = false;

            // Stamp: in big, overshoot slightly smaller, settle; then hold and fade.
            float s = age < StampTime
                ? Mathf.Lerp(2.2f, 0.92f, EaseOut(age / StampTime))
                : Mathf.Lerp(0.92f, 1f, Mathf.Clamp01((age - StampTime) / 0.12f));
            banner.localScale = new Vector3(s, s, 1f);
            float end = StampTime + HoldTime;
            bannerGroup.alpha = age < end ? Mathf.Clamp01(age / 0.06f) : Mathf.Clamp01(1f - (age - end) / FadeTime);
            if (age >= end + FadeTime) Hide();
        }

        static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
    }
}
