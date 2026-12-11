using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Every game sound, driven by run events: coin pick-ups (pitch climbs during a streak), power-ups, trips,
    /// the dive crouch (an audible warning), dodges, milestones, the catch, the revive, menu presses, and a
    /// heartbeat that speeds up as the pack closes in. Plays through a fixed set of scene voices (round-robin),
    /// never creating sources at runtime. Update runs only while the heartbeat is beating.
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] Progression progression;
        [SerializeField] PlayerInputDriver input;
        [SerializeField] AudioSource[] voices = new AudioSource[0];
        [SerializeField] AudioClip coin, powerup, trip, diveWarning, dodge, milestone, caught, revive, button, heartbeat, tick, tally, flutter;
        [Tooltip("Danger level at which the heartbeat starts, and the beat interval from there to full danger (s).")]
        [SerializeField] float heartbeatFrom = 0.45f;
        [SerializeField] Vector2 heartbeatInterval = new(0.85f, 0.42f);

        int nextVoice, lastCoins;
        float coinStreakUntil, coinPitch = 1f, danger, beatTimer;
        bool running;

        void Awake()
        {
            events.CoinsChanged += OnCoins;
            events.PowerupCollected += OnPowerup;
            events.TripScored += OnTrip;
            events.DiveWarned += OnDiveWarned;
            events.Dodged += OnDodged;
            events.MilestoneReached += OnMilestone;
            events.StateChanged += OnStateChanged;
            events.Revived += OnRevived;
            events.CoinTallied += OnCoinTallied;
            events.BirdsFlushed += OnBirds;
            events.DangerChanged += OnDanger;
            input.ButtonPressed += OnButton;
            progression.Changed += ApplyVolume;
            ApplyVolume();
            enabled = false;
        }

        void OnDestroy()
        {
            events.CoinsChanged -= OnCoins;
            events.PowerupCollected -= OnPowerup;
            events.TripScored -= OnTrip;
            events.DiveWarned -= OnDiveWarned;
            events.Dodged -= OnDodged;
            events.MilestoneReached -= OnMilestone;
            events.StateChanged -= OnStateChanged;
            events.Revived -= OnRevived;
            events.CoinTallied -= OnCoinTallied;
            events.BirdsFlushed -= OnBirds;
            events.DangerChanged -= OnDanger;
            input.ButtonPressed -= OnButton;
            progression.Changed -= ApplyVolume;
        }

        void ApplyVolume() => AudioListener.volume = progression.SoundOn ? 1f : 0f;

        void OnCoins(int coins)
        {
            bool gained = coins > lastCoins;
            lastCoins = coins;
            if (!gained) return;
            // A quick run of pick-ups climbs in pitch, then settles.
            float now = Time.unscaledTime;
            coinPitch = now < coinStreakUntil ? Mathf.Min(coinPitch + 0.045f, 1.6f) : 1f;
            coinStreakUntil = now + 0.6f;
            Play(coin, 0.55f, coinPitch);
        }

        void OnPowerup(CollectibleKind kind, Vector3 position) => Play(powerup, 0.9f, 1f);
        void OnTrip(Vector3 position, int chain, int bonus) => Play(trip, 0.8f, 1f + 0.06f * Mathf.Min(chain - 1, 5));
        void OnDiveWarned(Vector3 position) => Play(diveWarning, 0.5f, Random.Range(0.95f, 1.08f));
        void OnDodged() => Play(dodge, 0.7f, Random.Range(0.95f, 1.05f));
        void OnMilestone(int meters) => Play(milestone, 0.75f, 1f);
        void OnRevived() => Play(revive, 0.9f, 1f);
        void OnButton() => Play(button, 0.6f, 1f);
        void OnBirds(Vector3 position, Vector3 away) => Play(flutter, 0.45f, Random.Range(0.92f, 1.12f));

        // Result-card count: soft ticks climbing in pitch, then a chime when it lands.
        void OnCoinTallied(float progress, bool done)
        {
            if (done) Play(tally, 0.7f, 1f);
            else Play(tick, 0.3f, Mathf.Lerp(0.9f, 1.45f, progress));
        }

        void OnStateChanged(GameState state)
        {
            running = state == GameState.Running;
            if (state == GameState.Catching) Play(caught, 0.9f, 1f);
            if (state == GameState.Ready) lastCoins = 0;
            UpdateHeartbeat();
        }

        void OnDanger(float level, bool critical)
        {
            danger = level;
            UpdateHeartbeat();
        }

        void UpdateHeartbeat()
        {
            bool beating = running && danger >= heartbeatFrom;
            if (beating == enabled) return;
            enabled = beating;
            beatTimer = 0f;
        }

        void Update()
        {
            beatTimer -= Time.deltaTime;
            if (beatTimer > 0f) return;
            float k = Mathf.InverseLerp(heartbeatFrom, 1f, danger);
            beatTimer = Mathf.Lerp(heartbeatInterval.x, heartbeatInterval.y, k);
            Play(heartbeat, Mathf.Lerp(0.35f, 0.8f, k), 1f);
        }

        void Play(AudioClip clip, float volume, float pitch)
        {
            if (!clip || voices.Length == 0 || !progression.SoundOn) return;
            var voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume);
        }
    }
}
