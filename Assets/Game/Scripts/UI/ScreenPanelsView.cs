using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>Start, pause and result screens, driven by run events. The result hint pulses only while shown.</summary>
    public sealed class ScreenPanelsView : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] GameObject startPanel;
        [SerializeField] GameObject pausePanel;
        [SerializeField] GameObject resultPanel;
        [SerializeField] Text resultTitle;
        [SerializeField] Text resultStats;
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
            resultStats.text = $"{run.Meters} m   <color=#E39A26>+{run.Coins} coins</color>\n<size=36>{run.Cause}</size>\n" +
                $"<size=40>Chasers {run.Chasers}   Best {run.Best} m{escaped}\nCoins saved {run.CoinTotal}</size>";
            SetActive(resultPanel, true);
            enabled = true;
        }

        void Update() => resultHint.alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);

        static void SetActive(GameObject panel, bool active)
        {
            if (panel.activeSelf != active) panel.SetActive(active);
        }
    }
}
