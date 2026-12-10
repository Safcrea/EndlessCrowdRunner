using System;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Rewarded-ad gateway used by the revive. No ad network is installed yet: until one is, this stand-in
    /// "plays" a short fake ad and always grants the reward, so the whole flow can be played and tuned.
    /// Swap the body of <see cref="Show"/> for the network's call (LevelPlay, AdMob...) and keep the callback contract:
    /// <c>done(true)</c> only when the reward was earned, <c>done(false)</c> on skip, failure or no fill.
    /// </summary>
    public sealed class RewardedAds : MonoBehaviour
    {
        [Tooltip("Length of the stand-in ad (real seconds).")]
        [SerializeField] float fakeAdSeconds = 0.6f;

        Action<bool> pending;
        float timer;

        public bool Showing => pending != null;

        void Awake() => enabled = false;

        public void Show(Action<bool> done)
        {
            if (pending != null) return;
            pending = done;
            timer = fakeAdSeconds;
            enabled = true;
        }

        void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            enabled = false;
            var done = pending;
            pending = null;
            done?.Invoke(true);
        }
    }
}
