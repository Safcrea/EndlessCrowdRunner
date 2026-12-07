using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>Distance and best-distance labels. Updates only when the whole-metre value changes.</summary>
    public sealed class DistanceView : MonoBehaviour
    {
        const int CachedLabels = 4096;
        static readonly string[] MeterLabels = new string[CachedLabels];

        [SerializeField] RunEvents events;
        [SerializeField] Text distanceText;
        [SerializeField] Text bestText;
        [SerializeField] Color bestColor = new(0.063f, 0.275f, 0.318f, 0.75f);
        [SerializeField] Color beatenColor = new(0.949f, 0.478f, 0.180f);
        [Tooltip("Milestone pop: how big the counter grows, and for how long (real seconds).")]
        [SerializeField] float popScale = 1.55f;
        [SerializeField] float popTime = 0.6f;

        Color distanceColor;
        float pop = -1f;

        void Awake()
        {
            events.DistanceChanged += ShowDistance;
            events.BestChanged += ShowBest;
            events.MilestoneReached += Celebrate;
            distanceColor = distanceText.color;
            enabled = false;
        }

        void OnDestroy()
        {
            events.DistanceChanged -= ShowDistance;
            events.BestChanged -= ShowBest;
            events.MilestoneReached -= Celebrate;
        }

        /// <summary>Every milestone: the counter pops up big, flashes white, and settles back.</summary>
        void Celebrate(int meters)
        {
            pop = 0f;
            enabled = true;
        }

        void Update()
        {
            pop += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(pop / popTime);
            // Up fast (first 25%), then a soft bounce back down.
            float up = k < 0.25f ? Mathf.SmoothStep(0f, 1f, k / 0.25f) : 1f - EaseOutBack((k - 0.25f) / 0.75f);
            float scale = Mathf.LerpUnclamped(1f, popScale, up);
            var rect = distanceText.rectTransform;
            rect.localScale = new Vector3(scale, scale, 1f);
            // White flash: strobe twice, then back to the normal colour.
            float flash = k < 0.6f ? (Mathf.Sin(k / 0.6f * Mathf.PI * 4f) > -0.2f ? 1f - k / 0.6f * 0.5f : 0f) : 0f;
            distanceText.color = Color.Lerp(distanceColor, Color.white, flash);
            if (k < 1f) return;
            rect.localScale = Vector3.one;
            distanceText.color = distanceColor;
            enabled = false;
        }

        static float EaseOutBack(float t)
        {
            const float c = 1.70158f;
            t -= 1f;
            return 1f + (c + 1f) * t * t * t + c * t * t;
        }

        void ShowDistance(int meters) => distanceText.text = Meters(meters);

        void ShowBest(int best, bool beaten)
        {
            bestText.text = beaten ? "New best!" : best > 0 ? "Best " + Meters(best) : string.Empty;
            bestText.color = beaten ? beatenColor : bestColor;
        }

        /// <summary>"123 m", built once per value and reused, so the counter does not allocate every metre.</summary>
        static string Meters(int meters)
        {
            if (meters < 0) meters = 0;
            if (meters >= CachedLabels) return meters + " m";
            return MeterLabels[meters] ??= meters + " m";
        }
    }
}
