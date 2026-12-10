using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// The start screen's meta panel: saved coins, the three missions, the shop button and the sound/vibration
    /// switches. Refreshes only when progress changes or the start screen comes back.
    /// </summary>
    public sealed class MenuView : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] Progression progression;
        [Tooltip("The shop button's label, which also shows the saved coins.")]
        [SerializeField] Text coinsText;
        [SerializeField] Text[] missionLabels = new Text[MissionBoard.Slots];
        [SerializeField] Text[] missionProgress = new Text[MissionBoard.Slots];
        [SerializeField] ScreenButton soundButton;
        [SerializeField] Text soundLabel;
        [SerializeField] ScreenButton hapticsButton;
        [SerializeField] Text hapticsLabel;

        void Awake()
        {
            events.StateChanged += OnStateChanged;
            progression.Changed += Refresh;
            soundButton.Clicked += progression.ToggleSound;
            hapticsButton.Clicked += progression.ToggleHaptics;
        }

        void Start() => Refresh();

        void OnDestroy()
        {
            events.StateChanged -= OnStateChanged;
            progression.Changed -= Refresh;
            soundButton.Clicked -= progression.ToggleSound;
            hapticsButton.Clicked -= progression.ToggleHaptics;
        }

        void OnStateChanged(GameState state)
        {
            if (state == GameState.Ready) Refresh();
        }

        void Refresh()
        {
            coinsText.text = $"SHOP   <color=#FFE27A>{progression.Coins} coins</color>";
            var board = progression.Missions;
            for (int i = 0; i < MissionBoard.Slots; i++)
            {
                var m = board[i];
                missionLabels[i].text = MissionBoard.Label(m);
                missionProgress[i].text = MissionBoard.ProgressText(m);
            }
            soundLabel.text = progression.SoundOn ? "Sound: On" : "Sound: Off";
            hapticsLabel.text = progression.HapticsOn ? "Vibration: On" : "Vibration: Off";
        }
    }
}
