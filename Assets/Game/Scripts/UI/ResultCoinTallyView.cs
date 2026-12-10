using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// The result card's coin line: once the card is up, the run's coins count up from zero (fast, easing out, at
    /// most about a second and a half) while the saved total climbs with them, then the number lands with a pop, a
    /// ring burst and a chime. Each counting step raises <see cref="RunEvents.CoinTallied"/> (sound, haptics);
    /// steps are spaced out so the ticks never turn into a buzz. Lives on an always-active object, since the
    /// result card is inactive until shown. Update runs only while counting or popping.
    /// </summary>
    public sealed class ResultCoinTallyView : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] Text count;
        [SerializeField] Text total;
        [SerializeField] RectTransform icon;
        [SerializeField] Image burst;
        [SerializeField] Color landColor = new(0.95f, 0.6f, 0.1f);
        [Tooltip("Wait after the card appears before counting (s).")]
        [SerializeField] float delay = 0.45f;
        [Tooltip("Counting time: base plus per coin, clamped (s).")]
        [SerializeField] float baseTime = 0.5f, perCoin = 0.006f, maxTime = 1.4f;
        [Tooltip("Shortest gap between two tick sounds (s).")]
        [SerializeField] float tickGap = 0.06f;

        Color baseColor;
        int coins, totalStart, shown;
        float age, duration, lastTick, pop;
        bool counting;

        void Awake()
        {
            baseColor = count.color;
            burst.enabled = false;
            events.RunFinished += OnRunFinished;
            events.StateChanged += OnStateChanged;
            enabled = false;
        }

        void OnDestroy()
        {
            events.RunFinished -= OnRunFinished;
            events.StateChanged -= OnStateChanged;
        }

        void OnRunFinished(RunSummary run)
        {
            coins = run.Coins;
            totalStart = Mathf.Max(0, run.CoinTotal - coins);
            shown = 0;
            age = 0f;
            pop = 0f;
            lastTick = -1f;
            duration = Mathf.Min(baseTime + perCoin * coins, maxTime);
            counting = coins > 0;
            ShowValues(0);
            count.color = baseColor;
            count.rectTransform.localScale = Vector3.one;
            icon.localScale = Vector3.one;
            burst.enabled = false;
            enabled = counting;
        }

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Over) enabled = counting = false;
        }

        void ShowValues(int value)
        {
            count.text = "+" + value;
            total.text = "Total " + (totalStart + value);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            age += dt;

            if (counting)
            {
                float t = Mathf.Clamp01((age - delay) / duration);
                if (t <= 0f) return;
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                int value = t >= 1f ? coins : Mathf.Min(coins, Mathf.FloorToInt(coins * eased));
                if (value != shown)
                {
                    shown = value;
                    ShowValues(value);
                    // A little nudge on the icon each step; a tick only when enough time has passed.
                    icon.localScale = new Vector3(1.12f, 1.12f, 1f);
                    if (t < 1f && age - lastTick >= tickGap)
                    {
                        lastTick = age;
                        events.RaiseCoinTallied(t, false);
                    }
                }
                else
                {
                    float s = Mathf.MoveTowards(icon.localScale.x, 1f, dt * 2f);
                    icon.localScale = new Vector3(s, s, 1f);
                }
                if (t >= 1f)
                {
                    counting = false;
                    pop = 1f;
                    burst.enabled = true;
                    events.RaiseCoinTallied(1f, true);
                }
                return;
            }

            // The landing: the number and icon pop and settle, the colour warms then cools, a ring spreads out.
            pop = Mathf.MoveTowards(pop, 0f, dt * 2.2f);
            float k = pop * pop;
            float bounce = 1f + 0.35f * k * Mathf.Cos((1f - pop) * 9f);
            count.rectTransform.localScale = new Vector3(bounce, bounce, 1f);
            icon.localScale = new Vector3(bounce, bounce, 1f);
            count.color = Color.Lerp(baseColor, landColor, pop);
            float ring = 1f - pop;
            float size = 1f + 1.6f * ring;
            burst.rectTransform.localScale = new Vector3(size, size, 1f);
            var c = burst.color;
            c.a = 0.85f * pop;
            burst.color = c;
            if (pop <= 0f)
            {
                burst.enabled = false;
                enabled = false;
            }
        }
    }
}
