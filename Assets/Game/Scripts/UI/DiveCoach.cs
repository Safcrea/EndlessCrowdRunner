using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// Teaches the one skill the game needs: when a chaser crouches, cut sideways. Until the player has dodged a few
    /// dives (ever), each dive crouch slows the run right down and shows "Cut sideways!" with an arrow away from the
    /// diver, until the player cuts, the dive goes, or a couple of real seconds pass. After that it never shows again.
    /// Update runs only while coaching or fading out.
    /// </summary>
    public sealed class DiveCoach : MonoBehaviour
    {
        [SerializeField] ChaseTuning tuning;
        [SerializeField] RunEvents events;
        [SerializeField] Progression progression;
        [SerializeField] RunController run;
        [SerializeField] RollingCoin coin;
        [SerializeField] CanvasGroup prompt;
        [SerializeField] RectTransform arrowLeft;
        [SerializeField] RectTransform arrowRight;
        [Tooltip("The cut counts once the coin moves sideways at this share of its top sideways speed.")]
        [SerializeField, Range(0.1f, 1f)] float cutShare = 0.55f;

        float age = -1f, lastCoach = -99f, fade;
        int direction;
        bool coaching;

        void Awake()
        {
            prompt.alpha = 0f;
            prompt.gameObject.SetActive(false);
            events.DiveWarned += OnDiveWarned;
            events.Dodged += OnDodged;
            events.StateChanged += OnStateChanged;
            enabled = false;
        }

        void OnDestroy()
        {
            events.DiveWarned -= OnDiveWarned;
            events.Dodged -= OnDodged;
            events.StateChanged -= OnStateChanged;
        }

        bool StillTeaching => progression.CoachedDodges < tuning.CoachUntilDodges;

        void OnDiveWarned(Vector3 diver)
        {
            if (coaching || !StillTeaching || run.State != GameState.Running || run.Paused) return;
            if (Time.time - lastCoach < tuning.CoachGap) return;
            float x = coin.transform.position.x;
            // Away from the diver; straight behind, towards the middle of the track.
            direction = Mathf.Abs(x - diver.x) > 0.3f ? (x > diver.x ? 1 : -1) : (x > 0f ? -1 : 1);
            coaching = true;
            age = 0f;
            lastCoach = Time.time;
            run.HoldSlowMotion(tuning.CoachSlowMotion);
            arrowLeft.gameObject.SetActive(direction < 0);
            arrowRight.gameObject.SetActive(direction > 0);
            prompt.gameObject.SetActive(true);
            enabled = true;
        }

        void OnDodged()
        {
            if (StillTeaching) progression.AddCoachedDodge();
        }

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Running) Stop();
        }

        void Stop()
        {
            if (!coaching) return;
            coaching = false;
            run.ReleaseSlowMotion();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (coaching)
            {
                age += dt;
                bool cut = age > 0.15f && Mathf.Abs(coin.Velocity.x) >= cutShare * tuning.LateralSpeed;
                if (cut || age >= tuning.CoachMaxSeconds || run.Paused) Stop();
            }
            fade = Mathf.MoveTowards(fade, coaching ? 1f : 0f, dt * (coaching ? 8f : 4f));
            prompt.alpha = fade;
            // The arrow nudges outwards in a quick beat.
            float nudge = 18f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7f));
            var arrow = direction < 0 ? arrowLeft : arrowRight;
            var p = arrow.anchoredPosition;
            p.x = direction * (250f + nudge);
            arrow.anchoredPosition = p;
            if (!coaching && fade <= 0f)
            {
                prompt.gameObject.SetActive(false);
                enabled = false;
            }
        }
    }
}
