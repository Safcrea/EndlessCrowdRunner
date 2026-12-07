using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>Gold coins picked up this run (top-right). Labels are built once per value and reused.</summary>
    public sealed class CoinCounterView : MonoBehaviour
    {
        const int CachedLabels = 2048;
        static readonly string[] Labels = new string[CachedLabels];

        [SerializeField] RunEvents events;
        [SerializeField] Text count;
        [SerializeField] RectTransform icon;

        float punch;

        void Awake()
        {
            events.CoinsChanged += Show;
            enabled = false;
        }

        void OnDestroy() => events.CoinsChanged -= Show;

        void Show(int coins)
        {
            count.text = coins < CachedLabels ? Labels[coins] ??= coins.ToString() : coins.ToString();
            if (coins <= 0) return;
            punch = 1f;
            enabled = true;
        }

        // A little bounce on the icon for each coin; idle otherwise.
        void Update()
        {
            punch = Mathf.MoveTowards(punch, 0f, Time.unscaledDeltaTime * 6f);
            float scale = 1f + 0.25f * punch * punch;
            icon.localScale = new Vector3(scale, scale, 1f);
            if (punch <= 0f) enabled = false;
        }
    }
}
