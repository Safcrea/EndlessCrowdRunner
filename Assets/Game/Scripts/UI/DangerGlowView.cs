using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// Warm glow along the bottom edge (the crowd comes from behind, the bottom of the portrait frame) that
    /// follows the nearest real threat. Own canvas; Update runs only while the glow is visible or changing.
    /// </summary>
    public sealed class DangerGlowView : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] ChaseTuning tuning;
        [SerializeField] Image glow;
        [SerializeField] Color warm = new(1f, 0.478f, 0.239f);
        [SerializeField] Color hot = new(0.910f, 0.149f, 0.227f);

        float target, level;
        bool critical, paused, over;

        void Awake()
        {
            events.DangerChanged += OnDangerChanged;
            events.PauseChanged += OnPauseChanged;
            events.StateChanged += OnStateChanged;
            Apply();
            enabled = false;
        }

        void OnDestroy()
        {
            events.DangerChanged -= OnDangerChanged;
            events.PauseChanged -= OnPauseChanged;
            events.StateChanged -= OnStateChanged;
        }

        void OnDangerChanged(float danger, bool isCritical)
        {
            target = Mathf.Clamp01(danger);
            critical = isCritical;
            enabled = true;
        }

        void OnPauseChanged(bool isPaused)
        {
            paused = isPaused;
            enabled = true;
        }

        void OnStateChanged(GameState state)
        {
            over = state == GameState.Over;
            enabled = true;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float goal = tuning.DangerGlow && !paused && !over ? target : 0f;
            // Rise quickly so a threat is felt immediately, ease off slowly so relief reads as an exhale.
            level = Mathf.MoveTowards(level, goal, (goal > level ? 3.5f : 0.9f) * dt);
            Apply();
            if (level <= 0f && goal <= 0f) enabled = false;
        }

        void Apply()
        {
            float pulse = critical ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 11f) : 0f;
            var c = Color.Lerp(warm, hot, Mathf.Max(level * level, pulse * level));
            c.a = tuning.DangerGlowStrength * level * (critical ? Mathf.Lerp(0.8f, 1.1f, pulse) : 1f);
            if (c != glow.color) glow.color = c;
            bool visible = c.a > 0.001f;
            if (glow.enabled != visible) glow.enabled = visible;
        }
    }
}
