using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>Persists the best distance.</summary>
    public sealed class BestScoreStore
    {
        const string Key = "EndlessCrowd.BestDistance";

        public int Best => PlayerPrefs.GetInt(Key);

        /// <summary>Saves <paramref name="meters"/> if it beats the record and returns the (new) best.</summary>
        public int Submit(int meters)
        {
            int best = Best;
            if (meters <= best) return best;
            PlayerPrefs.SetInt(Key, meters);
            PlayerPrefs.Save();
            return meters;
        }
    }
}
