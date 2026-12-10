using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>Vibrations for the moments that matter: the dive crouch, trips, dodges, power-ups, milestones, the catch.</summary>
    public sealed class HapticsFeedback : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] Progression progression;

        void Awake()
        {
            events.DiveWarned += OnDiveWarned;
            events.TripScored += OnTrip;
            events.Dodged += OnDodged;
            events.PowerupCollected += OnPowerup;
            events.MilestoneReached += OnMilestone;
            events.StateChanged += OnStateChanged;
            events.Revived += OnRevived;
            events.CoinTallied += OnCoinTallied;
        }

        void OnDestroy()
        {
            events.DiveWarned -= OnDiveWarned;
            events.TripScored -= OnTrip;
            events.Dodged -= OnDodged;
            events.PowerupCollected -= OnPowerup;
            events.MilestoneReached -= OnMilestone;
            events.StateChanged -= OnStateChanged;
            events.Revived -= OnRevived;
            events.CoinTallied -= OnCoinTallied;
        }

        void OnDiveWarned(Vector3 position) => Pulse(12, 0.35f);
        void OnTrip(Vector3 position, int chain, int bonus) => Pulse(chain >= 3 ? 45 : 22, chain >= 3 ? 0.8f : 0.5f);
        void OnDodged() => Pulse(18, 0.4f);
        void OnPowerup(CollectibleKind kind, Vector3 position) => Pulse(60, 0.8f);
        void OnMilestone(int meters) => Pulse(30, 0.5f);
        void OnRevived() => Pulse(80, 0.9f);
        void OnCoinTallied(float progress, bool done) { if (done) Pulse(35, 0.6f); }

        void OnStateChanged(GameState state)
        {
            if (state == GameState.Catching) Pulse(120, 1f);
        }

        void Pulse(int milliseconds, float strength)
        {
            if (progression.HapticsOn) Haptics.Pulse(milliseconds, strength);
        }
    }
}
