using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Short vibrations. Android uses the system Vibrator with a duration and strength (the Java objects are
    /// fetched once and reused); iOS only has the one standard buzz, so it is kept for strong moments.
    /// </summary>
    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static AndroidJavaClass effect;
        static int sdk = -1;
        static readonly object[] durationArgs = new object[1];
        static readonly object[] effectArgs = new object[2];
        static readonly object[] vibrateArgs = new object[1];
#endif

        /// <param name="milliseconds">How long.</param>
        /// <param name="strength">0-1 (Android 8+).</param>
        public static void Pulse(int milliseconds, float strength)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (vibrator == null)
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    using var version = new AndroidJavaClass("android.os.Build$VERSION");
                    sdk = version.GetStatic<int>("SDK_INT");
                    if (sdk >= 26) effect = new AndroidJavaClass("android.os.VibrationEffect");
                }
                if (vibrator == null) return;
                if (sdk >= 26)
                {
                    effectArgs[0] = (long)milliseconds;
                    effectArgs[1] = Mathf.Clamp(Mathf.RoundToInt(strength * 255f), 1, 255);
                    using var oneShot = effect.CallStatic<AndroidJavaObject>("createOneShot", effectArgs);
                    vibrateArgs[0] = oneShot;
                    vibrator.Call("vibrate", vibrateArgs);
                }
                else
                {
                    durationArgs[0] = (long)milliseconds;
                    vibrator.Call("vibrate", durationArgs);
                }
            }
            catch (System.Exception)
            {
                // No vibrator or no permission: stay silent.
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (strength >= 0.7f) Handheld.Vibrate();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // Referencing Handheld.Vibrate makes Unity add the VIBRATE permission to the Android manifest.
        internal static void Fallback() => Handheld.Vibrate();
#endif
    }
}
