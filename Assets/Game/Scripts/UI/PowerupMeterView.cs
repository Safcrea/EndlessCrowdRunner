using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// One row per power-up (speed boost, magnet) with a bar that runs down with the distance left. A row pops in
    /// when its power-up starts and blinks in the last quarter as a warning. Own canvas; Update runs only while a
    /// row is popping or blinking.
    /// </summary>
    public sealed class PowerupMeterView : MonoBehaviour
    {
        const float LowShare = 0.25f;

        [SerializeField] RunEvents events;
        [SerializeField] CanvasGroup boostRow;
        [SerializeField] RectTransform boostFill;
        [SerializeField] CanvasGroup magnetRow;
        [SerializeField] RectTransform magnetFill;

        float boostLeft, magnetLeft, boostPop, magnetPop;

        void Awake()
        {
            events.PowerupChanged += Show;
            boostRow.gameObject.SetActive(false);
            magnetRow.gameObject.SetActive(false);
            enabled = false;
        }

        void OnDestroy() => events.PowerupChanged -= Show;

        void Show(CollectibleKind kind, bool active, float left)
        {
            bool magnet = kind == CollectibleKind.Magnet;
            var row = magnet ? magnetRow : boostRow;
            if (active && !row.gameObject.activeSelf)
            {
                if (magnet) magnetPop = 1f;
                else boostPop = 1f;
            }
            if (row.gameObject.activeSelf != active) row.gameObject.SetActive(active);
            if (!active) return;
            (magnet ? magnetFill : boostFill).localScale = new Vector3(Mathf.Clamp01(left), 1f, 1f);
            if (magnet) magnetLeft = left;
            else boostLeft = left;
            enabled = true;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool busy = Animate(boostRow, ref boostPop, boostLeft, dt);
            busy |= Animate(magnetRow, ref magnetPop, magnetLeft, dt);
            if (!busy) enabled = false;
        }

        static bool Animate(CanvasGroup row, ref float pop, float left, float dt)
        {
            if (!row.gameObject.activeSelf) return false;
            pop = Mathf.MoveTowards(pop, 0f, dt * 3f);
            float scale = 1f + 0.35f * pop * pop;
            row.transform.localScale = new Vector3(scale, scale, 1f);
            bool low = left < LowShare;
            row.alpha = low ? 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9f)) : 1f;
            return pop > 0f || low;
        }
    }
}
