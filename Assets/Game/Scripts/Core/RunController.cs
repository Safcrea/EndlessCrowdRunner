using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Owns the flow of a run (Ready, Running, Catching, Offer, Over), pause and time scale, and the frame order of
    /// the chase systems. Once per run a catch can be undone with a rewarded ad (the Offer state). Restarting resets
    /// every system in place; the scene is never reloaded.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class RunController : MonoBehaviour
    {
        const float RestartDelay = 0.65f;

        [SerializeField] ChaseTuning tuning;
        [SerializeField] RunEvents events;
        [SerializeField] RollingCoin coin;
        [SerializeField] PlayerInputDriver input;
        [SerializeField] TrackStreamer track;
        [SerializeField] ChaserPack pack;
        [SerializeField] ChasePressureMonitor pressure;
        [SerializeField] RunFeedback feedback;
        [SerializeField] ChaseCamera cameraRig;
        [SerializeField] BestMarker bestMarker;
        [SerializeField] CollectibleField collectibles;
        [SerializeField] PowerupController powerups;
        [SerializeField] Progression progression;
        [SerializeField] RewardedAds ads;
        [SerializeField] ScreenButton reviveButton;
        [SerializeField] ScreenButton declineButton;
        [Tooltip("0 = a new random course every run.")]
        [SerializeField] int fixedSeed;

        readonly BestScoreStore bestStore = new();
        float startZ, distance, activeTime, stateTimer, hitStop, hitStopLength, hitStopScale, hold = 1f;
        int shownMeters, bestAtStart;
        bool revived;

        public GameState State { get; private set; } = GameState.Ready;
        public bool Paused { get; private set; }
        public float Distance => distance;
        public float ActiveTime => activeTime;

        void OnEnable()
        {
            input.Tapped += OnTapped;
            input.PauseRequested += TogglePause;
            events.PowerupCollected += OnPowerupCollected;
            events.TripScored += OnTripScored;
            reviveButton.Clicked += OnReviveClicked;
            declineButton.Clicked += Conclude;
        }

        void OnDisable()
        {
            input.Tapped -= OnTapped;
            input.PauseRequested -= TogglePause;
            events.PowerupCollected -= OnPowerupCollected;
            events.TripScored -= OnTripScored;
            reviveButton.Clicked -= OnReviveClicked;
            declineButton.Clicked -= Conclude;
        }

        void Start() => PrepareRun();

        void PrepareRun()
        {
            SetTimeScale(1f);
            hitStop = 0f;
            hold = 1f;
            SetPaused(false);
            int seed = fixedSeed != 0 ? fixedSeed : Random.Range(1, 99999);
            distance = activeTime = stateTimer = startZ = 0f;
            shownMeters = 0;
            revived = false;
            bestAtStart = bestStore.Best;

            powerups.ResetRun();
            collectibles.ResetRun();
            coin.ResetRun(0f);
            track.ResetRun(seed);
            pack.ResetRun(seed, bestAtStart < tuning.RookieBestBelow);
            pressure.ResetRun();
            feedback.ResetRun(bestAtStart);
            bestMarker.Hide();
            cameraRig.ResetView();
            input.SteeringEnabled = false;

            events.RaiseDistanceChanged(0);
            SetState(GameState.Ready);
        }

        void OnTapped()
        {
            if (Paused) return;
            if (State == GameState.Ready) Begin();
            else if (State == GameState.Over && stateTimer > RestartDelay) PrepareRun();
        }

        void Begin()
        {
            startZ = coin.transform.position.z;
            input.SteeringEnabled = true;
            coin.Paused = false;
            feedback.OnRunStarted();
            if (tuning.ShowBestMarker && bestAtStart >= 25) bestMarker.Show(startZ + bestAtStart);
            SetState(GameState.Running);
        }

        void Update()
        {
            if (Paused) return;
            if (hitStop > 0f && State == GameState.Running)
            {
                // Ease out of the hit-stop on real time.
                hitStop -= Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(1f - hitStop / Mathf.Max(0.01f, hitStopLength));
                SetTimeScale(hitStop > 0f ? Mathf.Lerp(hitStopScale, hold, k * k * k) : hold);
            }
            else if (State == GameState.Running && Time.timeScale != hold)
            {
                // Held slow motion (the dive coach) eases in and out quickly on real time.
                SetTimeScale(Mathf.MoveTowards(Time.timeScale, hold, Time.unscaledDeltaTime * 5f));
            }
            if (State == GameState.Running) return;
            // The offer's countdown waits while the ad plays.
            if (State != GameState.Offer || !ads.Showing) stateTimer += Time.unscaledDeltaTime;
            if (State == GameState.Catching && stateTimer >= tuning.CatchSlowSeconds) Finish();
            else if (State == GameState.Offer && stateTimer >= progression.Meta.ReviveOfferSeconds) Conclude();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (State != GameState.Running || Paused || dt <= 0f) return;
            activeTime += dt;
            Vector3 position = coin.transform.position;
            distance = Mathf.Max(distance, position.z - startZ);
            int meters = Mathf.Max(0, Mathf.FloorToInt(distance));
            if (meters != shownMeters)
            {
                int step = Mathf.Max(1, tuning.MilestoneEvery);
                bool milestone = meters / step > shownMeters / step;
                shownMeters = meters;
                events.RaiseDistanceChanged(meters);
                if (milestone) events.RaiseMilestone(meters / step * step);
            }

            powerups.Tick(distance);
            bool caught = pack.Tick(position, distance, activeTime);
            var metrics = pressure.Measure(position, distance, activeTime, caught);
            feedback.Tick(dt, position, distance, activeTime, metrics);
            if (caught) BeginCatch(position);
        }

        /// <summary>A power-up grab freezes the action for a beat: the "got it!" moment.</summary>
        void OnPowerupCollected(CollectibleKind kind, Vector3 position)
        {
            HitStop(tuning.PowerupHitStop, tuning.PowerupHitStopScale);
        }

        /// <summary>A big trip chain gets the same freeze-frame beat, a little softer.</summary>
        void OnTripScored(Vector3 position, int chain, int bonus)
        {
            var meta = progression.Meta;
            if (chain >= meta.TripChainSlowMoFrom) HitStop(meta.TripChainHitStop, meta.TripChainHitStopScale);
        }

        /// <summary>Holds the run in slow motion until <see cref="ReleaseSlowMotion"/> (the dive coach).</summary>
        public void HoldSlowMotion(float scale)
        {
            if (State == GameState.Running && !Paused) hold = Mathf.Clamp(scale, 0.05f, 1f);
        }

        public void ReleaseSlowMotion() => hold = 1f;

        void HitStop(float seconds, float scale)
        {
            if (State != GameState.Running || Paused || seconds <= 0f) return;
            hitStop = hitStopLength = seconds;
            hitStopScale = scale;
            SetTimeScale(scale);
        }

        void BeginCatch(Vector3 coinPosition)
        {
            hitStop = 0f;
            hold = 1f;
            stateTimer = 0f;
            input.SteeringEnabled = false;
            coin.Paused = true;
            pack.OnCatch();
            powerups.OnCatch();
            SetTimeScale(tuning.CatchSlowMotion);
            cameraRig.FocusCatch(true);
            feedback.OnCaught(coinPosition);
            SetState(GameState.Catching);
        }

        /// <summary>End of the catch slow-motion: offer the revive if this run still has one, else the result.</summary>
        void Finish()
        {
            stateTimer = 0f;
            SetTimeScale(1f);
            cameraRig.FocusCatch(false);
            pack.StopAllButCatcher();
            if (!revived && distance >= progression.Meta.ReviveMinMeters) SetState(GameState.Offer);
            else Conclude();
        }

        void OnReviveClicked()
        {
            if (State != GameState.Offer || ads.Showing) return;
            ads.Show(OnAdDone);
        }

        void OnAdDone(bool rewarded)
        {
            if (State != GameState.Offer) return;
            if (rewarded) Revive();
            else Conclude();
        }

        /// <summary>
        /// Second chance: the pack is thrown back off-screen and the coin rolls on behind a golden shield
        /// (a short speed boost: smashes props, no dives) before the chase resumes.
        /// </summary>
        void Revive()
        {
            revived = true;
            stateTimer = 0f;
            pack.Scatter();
            input.SteeringEnabled = true;
            coin.Paused = false;
            feedback.OnRunStarted();
            SetState(GameState.Running);
            powerups.StartShield(progression.Meta.ReviveShieldMeters);
            events.RaiseRevived();
        }

        /// <summary>The run is over for good: bank it and show the result card.</summary>
        void Conclude()
        {
            if (State != GameState.Offer && State != GameState.Catching) return;
            stateTimer = 0f;
            int best = bestStore.Submit(Mathf.FloorToInt(distance));
            var summary = feedback.Summarize(distance, best, pressure.Metrics.SecondsSinceImpact, collectibles.RunCoins, 0);
            progression.BankRun(summary);
            SetState(GameState.Over);
            events.RaiseRunFinished(summary.WithCoins(collectibles.RunCoins, progression.Coins));
        }

        void TogglePause()
        {
            if (State == GameState.Running) SetPaused(!Paused);
        }

        void SetPaused(bool paused)
        {
            if (Paused == paused) return;
            Paused = paused;
            input.Paused = paused;
            hitStop = 0f;
            SetTimeScale(paused ? 0f : 1f);
            events.RaisePauseChanged(paused);
        }

        void SetState(GameState state)
        {
            State = state;
            events.RaiseStateChanged(state);
        }

        static void SetTimeScale(float scale)
        {
            Time.timeScale = scale;
            Time.fixedDeltaTime = 0.02f * Mathf.Max(0.05f, scale);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && State == GameState.Running) SetPaused(true);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && !Application.isEditor && State == GameState.Running) SetPaused(true);
        }
    }
}
