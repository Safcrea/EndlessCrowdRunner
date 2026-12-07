using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>Frame pacing and screen settings applied once when the game scene loads.</summary>
    public sealed class MobileRuntimeSettings : MonoBehaviour
    {
        [SerializeField] int targetFrameRate = 60;
        [SerializeField] bool keepScreenOn = true;

        void Awake()
        {
            Application.targetFrameRate = targetFrameRate;
            if (keepScreenOn) Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}
