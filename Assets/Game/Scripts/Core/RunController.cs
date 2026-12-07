using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Owns the flow of a run (Ready, Running, Catching, Over), pause and time scale, and the frame order of the
    /// chase systems. Restarting resets every system in place; the scene is never reloaded.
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
        [Tooltip("0 = a new random course every run.")]
        [SerializeField] int fixedSeed;

        readonly BestScoreStore bestStore = new();
        readonly CoinWallet wallet = new();
        float startZ, distance, activeTime, stateTimer, hitStop;
        int shownMeters, bestAtStart;

        public GameState State { get; private set; } = GameState.Ready;
        public bool Paused { get; private set; }
        public float Distance => distance;
        public float ActiveTime => activeTime;

        void OnEnable()
        {
            input.Tapped += OnTapped;
            input.PauseRequested += TogglePause;
            events.PowerupCollected += OnPowerupCollected;
        }

        void OnDisable()
        {
            input.Tapped -= OnTapped;
            input.PauseRequested -= TogglePause;
            events.PowerupCollected -= OnPowerupCollected;
        }

        void Start() => PrepareRun();

        void PrepareRun()
        {
            SetTimeScale(1f);
            hitStop = 0f;
            SetPaused(false);
            int seed = fixedSeed != 0 ? fixedSeed : Random.Range(1, 99999);
            distance = activeTime = stateTimer = startZ = 0f;
            shownMeters = 0;
            bestAtStart = bestStore.Best;

            powerups.ResetRun();
            collectibles.ResetRun();
            coin.ResetRun(0f);
            track.ResetRun(seed);
            pack.ResetRun(seed);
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
                float k = Mathf.Clamp01(1f - hitStop / Mathf.Max(0.01f, tuning.PowerupHitStop));
                SetTimeScale(hitStop > 0f ? Mathf.Lerp(tuning.PowerupHitStopScale, 1f, k * k * k) : 1f);
            }
            if (State != GameState.Catching && State != GameState.Over) return;
            stateTimer += Time.unscaledDeltaTime;
            if (State == GameState.Catching && stateTimer >= tuning.CatchSlowSeconds) Finish();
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
            if (State != GameState.Running || Paused || tuning.PowerupHitStop <= 0f) return;
            hitStop = tuning.PowerupHitStop;
            SetTimeScale(tuning.PowerupHitStopScale);
        }

        void BeginCatch(Vector3 coinPosition)
        {
            hitStop = 0f;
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

        void Finish()
        {
            stateTimer = 0f;
            SetTimeScale(1f);
            cameraRig.FocusCatch(false);
            pack.StopAllButCatcher();
            int best = bestStore.Submit(Mathf.FloorToInt(distance));
            int coinTotal = wallet.Deposit(collectibles.RunCoins);
            SetState(GameState.Over);
            events.RaiseRunFinished(feedback.Summarize(distance, best, pressure.Metrics.SecondsSinceImpact,
                collectibles.RunCoins, coinTotal));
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
