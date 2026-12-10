using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// Gold coins this run (top-right), made to feel good: each picked-up coin flies from where it was grabbed into
    /// the counter, and the number only ticks up when it lands, with a pop of the number, a flip of the icon and a
    /// warm flash. Quick streaks build up a bigger pop. Bonus coins (trip chains) land at once with a "+N" tag.
    /// The flyers are a fixed set of scene images; when they are all in the air the count updates directly.
    /// Update runs only while something is animating.
    /// </summary>
    public sealed class CoinCounterView : MonoBehaviour
    {
        const int CachedLabels = 2048;
        static readonly string[] Labels = new string[CachedLabels];

        [SerializeField] RunEvents events;
        [SerializeField] Camera worldCamera;
        [SerializeField] RectTransform canvasRect;
        [SerializeField] Text count;
        [SerializeField] RectTransform icon;
        [SerializeField] RectTransform[] flyers = new RectTransform[0];
        [SerializeField] Text bonusTag;
        [SerializeField] Color flashColor = new(1f, 0.78f, 0.2f);
        [Tooltip("Flight time from the pick-up to the counter (s).")]
        [SerializeField] float flightTime = 0.42f;

        Color baseColor;
        RectTransform countRect;
        Vector2[] flyFrom;
        float[] flyAge;
        int target, shown, inFlight;
        float punch, streak, lastLand, bonusAge = 99f;

        void Awake()
        {
            baseColor = count.color;
            countRect = count.rectTransform;
            flyFrom = new Vector2[flyers.Length];
            flyAge = new float[flyers.Length];
            for (int i = 0; i < flyers.Length; i++) flyers[i].gameObject.SetActive(false);
            bonusTag.enabled = false;
            events.CoinsChanged += OnCoinsChanged;
            events.SparkleRequested += OnCoinPicked;
            events.TripScored += OnTrip;
            enabled = false;
        }

        void OnDestroy()
        {
            events.CoinsChanged -= OnCoinsChanged;
            events.SparkleRequested -= OnCoinPicked;
            events.TripScored -= OnTrip;
        }

        void OnCoinsChanged(int coins)
        {
            if (coins <= 0)
            {
                // New run: clear everything still in the air.
                for (int i = 0; i < flyers.Length; i++)
                    if (flyAge[i] >= 0f && flyers[i].gameObject.activeSelf) flyers[i].gameObject.SetActive(false);
                target = shown = inFlight = 0;
                punch = streak = 0f;
                Show(0);
                return;
            }
            target = coins;
            // Coins that are still flying land later; anything else (bonus coins, no free flyer) shows now.
            int landed = Mathf.Max(shown, target - inFlight);
            if (landed != shown) Land(landed - shown);
        }

        /// <summary>A gold coin was grabbed at this world position: send a flyer from there to the counter.</summary>
        void OnCoinPicked(Vector3 world)
        {
            int slot = FreeFlyer();
            if (slot < 0) return;
            var screen = worldCamera.WorldToScreenPoint(world);
            if (screen.z <= 0f) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local);
            flyFrom[slot] = local;
            flyAge[slot] = 0f;
            flyers[slot].anchoredPosition = local;
            flyers[slot].gameObject.SetActive(true);
            inFlight++; // the CoinsChanged that follows leaves this coin uncounted until it lands
            enabled = true;
        }

        void OnTrip(Vector3 position, int chain, int bonus)
        {
            if (bonus <= 0) return;
            bonusTag.text = "+" + bonus;
            bonusTag.enabled = true;
            bonusAge = 0f;
            streak = Mathf.Min(streak + 0.5f, 1f);
            enabled = true;
        }

        int FreeFlyer()
        {
            for (int i = 0; i < flyers.Length; i++)
                if (!flyers[i].gameObject.activeSelf) return i;
            return -1;
        }

        void Land(int amount)
        {
            shown = Mathf.Min(shown + amount, target);
            Show(shown);
            float now = Time.unscaledTime;
            streak = now - lastLand < 0.5f ? Mathf.Min(streak + 0.12f, 1f) : 0f;
            lastLand = now;
            punch = 1f;
            enabled = true;
        }

        void Show(int coins) => count.text = coins < CachedLabels ? Labels[coins] ??= coins.ToString() : coins.ToString();

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool busy = false;

            // Flyers: a quick arc that speeds up into the icon and shrinks as it arrives.
            Vector2 to = IconLocal();
            for (int i = 0; i < flyers.Length; i++)
            {
                var flyer = flyers[i];
                if (!flyer.gameObject.activeSelf) continue;
                flyAge[i] += dt;
                float t = Mathf.Clamp01(flyAge[i] / flightTime);
                if (t >= 1f)
                {
                    flyer.gameObject.SetActive(false);
                    inFlight = Mathf.Max(0, inFlight - 1);
                    if (shown < target) Land(1);
                    continue;
                }
                float e = t * t;
                Vector2 from = flyFrom[i];
                Vector2 side = new(0f, 160f * Mathf.Sin(t * Mathf.PI) * (1f - t));
                flyer.anchoredPosition = Vector2.LerpUnclamped(from, to, e) + side;
                float size = Mathf.Lerp(1.15f, 0.7f, e);
                flyer.localScale = new Vector3(size * Mathf.Abs(Mathf.Cos(flyAge[i] * 14f)) * 0.6f + size * 0.4f, size, 1f);
                busy = true;
            }

            // The pop: number and icon bounce, icon does a half flip, colour flashes warm. Streaks pop harder.
            punch = Mathf.MoveTowards(punch, 0f, dt * 5f);
            float kick = punch * punch * (0.22f + 0.2f * streak);
            countRect.localScale = new Vector3(1f + kick, 1f + kick, 1f);
            float flip = Mathf.Cos((1f - punch) * Mathf.PI);
            icon.localScale = new Vector3((1f + kick * 1.2f) * Mathf.Lerp(1f, Mathf.Abs(flip), punch), 1f + kick * 1.2f, 1f);
            // A snap flash (no blend: halfway between the HUD teal and gold reads as olive).
            count.color = punch > 0.55f ? flashColor : baseColor;
            if (punch > 0f) busy = true;
            else if (Time.unscaledTime - lastLand > 0.5f) streak = 0f;

            // "+N" bonus tag rises and fades under the counter.
            if (bonusTag.enabled)
            {
                bonusAge += dt;
                float k = bonusAge / 0.9f;
                if (k >= 1f) bonusTag.enabled = false;
                else
                {
                    var c = bonusTag.color;
                    c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                    bonusTag.color = c;
                    bonusTag.rectTransform.anchoredPosition = new Vector2(0f, -70f + 40f * Mathf.Sqrt(k));
                    float s = 1f + 0.4f * Mathf.Max(0f, 1f - k * 5f);
                    bonusTag.rectTransform.localScale = new Vector3(s, s, 1f);
                    busy = true;
                }
            }

            if (!busy) enabled = false;
        }

        Vector2 IconLocal()
        {
            var screen = RectTransformUtility.WorldToScreenPoint(null, icon.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local);
            return local;
        }
    }
}
