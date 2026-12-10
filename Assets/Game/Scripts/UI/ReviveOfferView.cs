using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// "Second chance?": shown in the Offer state with a draining countdown bar (paused while the ad plays) and a
    /// pulsing revive button. Own canvas; Update runs only while shown.
    /// </summary>
    public sealed class ReviveOfferView : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] MetaTuning meta;
        [SerializeField] RewardedAds ads;
        [SerializeField] GameObject panel;
        [SerializeField] RectTransform countdownFill;
        [SerializeField] RectTransform reviveButton;
        [SerializeField] Text reviveLabel;

        float timer;

        void Awake()
        {
            events.StateChanged += OnStateChanged;
            panel.SetActive(false);
            enabled = false;
        }

        void OnDestroy() => events.StateChanged -= OnStateChanged;

        void OnStateChanged(GameState state)
        {
            bool show = state == GameState.Offer;
            if (panel.activeSelf != show) panel.SetActive(show);
            enabled = show;
            timer = 0f;
        }

        void Update()
        {
            if (!ads.Showing) timer += Time.unscaledDeltaTime;
            float left = Mathf.Clamp01(1f - timer / Mathf.Max(0.1f, meta.ReviveOfferSeconds));
            countdownFill.localScale = new Vector3(left, 1f, 1f);
            float pulse = ads.Showing ? 1f : 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 7f);
            reviveButton.localScale = new Vector3(pulse, pulse, 1f);
            reviveLabel.text = ads.Showing ? "Loading..." : "Watch ad: Revive";
        }
    }
}
