using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>Streaks rushing past the camera while speed-boosting. Turns its particle emission on and off by event.</summary>
    public sealed class SpeedLinesFx : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] ParticleSystem lines;

        void Awake()
        {
            events.PowerupChanged += OnPowerupChanged;
            events.StateChanged += OnStateChanged;
        }

        void OnDestroy()
        {
            events.PowerupChanged -= OnPowerupChanged;
            events.StateChanged -= OnStateChanged;
        }

        void OnPowerupChanged(CollectibleKind kind, bool active, float left)
        {
            if (kind != CollectibleKind.SpeedBoost) return;
            if (active && !lines.isEmitting) lines.Play();
            else if (!active && lines.isEmitting) lines.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void OnStateChanged(GameState state)
        {
            if (state == GameState.Ready) lines.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
