using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Layered music: three stems of the same loop start together on the audio clock and never drift, and only
    /// their volumes change. The base plays all the time (quieter in the menus); the danger layer (drums, driving
    /// bass) swells as the pack closes in; the boost layer (lead melody) comes in during a speed boost.
    /// Muted with the other sounds by the Sound switch (AudioListener volume).
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] AudioSource baseLayer;
        [SerializeField] AudioSource dangerLayer;
        [SerializeField] AudioSource boostLayer;
        [SerializeField] float menuVolume = 0.32f;
        [SerializeField] float runVolume = 0.45f;
        [SerializeField] float caughtVolume = 0.14f;
        [SerializeField] float dangerVolume = 0.5f;
        [SerializeField] float boostVolume = 0.45f;
        [Tooltip("Danger level (0-1) where the danger layer starts, and where it is full.")]
        [SerializeField] Vector2 dangerRange = new(0.2f, 0.8f);

        GameState state;
        float danger;
        bool boosting, paused;

        void Awake()
        {
            events.StateChanged += OnStateChanged;
            events.DangerChanged += OnDanger;
            events.PowerupChanged += OnPowerup;
            events.PauseChanged += OnPause;
        }

        void OnDestroy()
        {
            events.StateChanged -= OnStateChanged;
            events.DangerChanged -= OnDanger;
            events.PowerupChanged -= OnPowerup;
            events.PauseChanged -= OnPause;
        }

        void Start()
        {
            // Same clip length, same start sample: the layers stay locked together for good.
            double at = AudioSettings.dspTime + 0.2;
            foreach (var layer in new[] { baseLayer, dangerLayer, boostLayer })
            {
                layer.loop = true;
                layer.volume = 0f;
                layer.PlayScheduled(at);
            }
        }

        void OnStateChanged(GameState s)
        {
            state = s;
            if (s != GameState.Running) boosting = false;
        }

        void OnDanger(float level, bool critical) => danger = level;
        void OnPause(bool on) => paused = on;

        void OnPowerup(CollectibleKind kind, bool active, float left)
        {
            if (kind == CollectibleKind.SpeedBoost) boosting = active;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool running = state == GameState.Running;
            float main = running ? runVolume : state == GameState.Catching || state == GameState.Offer ? caughtVolume : menuVolume;
            if (paused) main *= 0.4f;
            float threat = running && !paused && !boosting ? Mathf.InverseLerp(dangerRange.x, dangerRange.y, danger) : 0f;
            Fade(baseLayer, main, 0.6f, dt);
            Fade(dangerLayer, threat * dangerVolume, threat > dangerLayer.volume / Mathf.Max(0.01f, dangerVolume) ? 1.2f : 0.35f, dt);
            Fade(boostLayer, running && boosting && !paused ? boostVolume : 0f, boosting ? 2f : 0.5f, dt);
        }

        static void Fade(AudioSource layer, float target, float speed, float dt)
        {
            float v = Mathf.MoveTowards(layer.volume, target, speed * dt);
            if (v != layer.volume) layer.volume = v;
        }
    }
}
