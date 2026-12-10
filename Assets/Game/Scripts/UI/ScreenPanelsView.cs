using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// Start, pause and result screens, driven by run events. The result card adds a near-miss nudge ("12 m from
    /// your best!") and any missions the run completed; its coin line is <see cref="ResultCoinTallyView"/>.
    /// The result hint pulses only while shown.
    /// </summary>
    public sealed class ScreenPanelsView : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] Progression progression;
        [SerializeField] GameObject startPanel;
        [SerializeField] GameObject pausePanel;
        [SerializeField] GameObject resultPanel;
        [SerializeField] Text resultTitle;
        [SerializeField] Text resultStats;
        [SerializeField] Text resultNudge;
        [SerializeField] CanvasGroup resultHint;
        [SerializeField] Color titleColor = new(0.063f, 0.275f, 0.318f);
        [SerializeField] Color newBestColor = new(0.949f, 0.478f, 0.180f);

        void Awake()
        {
            events.StateChanged += OnStateChanged;
            events.PauseChanged += OnPauseChanged;
            events.RunFinished += OnRunFinished;
            enabled = false;
        }

        void OnDestroy()
        {
            events.StateChanged -= OnStateChanged;
            events.PauseChanged -= OnPauseChanged;
            events.RunFinished -= OnRunFinished;
        }

        void OnStateChanged(GameState state)
        {
            SetActive(startPanel, state == GameState.Ready);
            if (state != GameState.Over)
            {
                SetActive(resultPanel, false);
                enabled = false;
            }
        }

        void OnPauseChanged(bool paused) => SetActive(pausePanel, paused);

        void OnRunFinished(RunSummary run)
        {
            resultTitle.text = run.NewBest ? "New best!" : "Caught!";
            resultTitle.color = run.NewBest ? newBestColor : titleColor;
            string escaped = run.Escapes + run.Dodges > 0 ? $"\nDodges {run.Dodges}   Escapes {run.Escapes}" : "";
            // Coins have their own counting line (ResultCoinTallyView).
            resultStats.text = $"{run.Meters} m\n<size=36>{run.Cause}</size>\n" +
                $"<size=40>Chasers {run.Chasers}   Best {run.Best} m{escaped}</size>";
            resultNudge.text = (Nudge(run) + Missions()).TrimStart('\n');
            SetActive(resultPanel, true);
            enabled = true;
        }

        /// <summary>The "one more run" line: how close the best was, or how close the next place is.</summary>
        static string Nudge(in RunSummary run)
        {
            if (run.NewBest) return "";
            int toBest = run.Best - run.Meters;
            if (toBest > 0 && toBest <= Mathf.Max(20, run.Best / 5)) return $"Only {toBest} m from your best!";
            if (run.Meters < Track.CanyonStart && run.Meters >= Track.CanyonStart - 120)
                return $"The canyon is {Mathf.CeilToInt(Track.CanyonStart) - run.Meters} m further!";
            if (run.Meters < Track.OrchardStart && run.Meters >= Track.OrchardStart - 150)
                return $"The orchard is {Mathf.CeilToInt(Track.OrchardStart) - run.Meters} m further!";
            return "";
        }

        string Missions()
        {
            var done = progression.Missions.Completed;
            if (done.Count == 0) return "";
            var text = "";
            for (int i = 0; i < done.Count; i++) text += $"\n<color=#2E9E5B>Mission done: {done[i]}</color>";
            return text;
        }

        void Update() => resultHint.alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);

        static void SetActive(GameObject panel, bool active)
        {
            if (panel.activeSelf != active) panel.SetActive(active);
        }
    }
}
