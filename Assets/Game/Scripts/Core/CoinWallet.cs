using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// The player's saved gold coins, spent later in the shop on other rolling objects (cheese slice and so on).
    /// Saved once per run, not per coin.
    /// </summary>
    public sealed class CoinWallet
    {
        const string Key = "EndlessCrowd.GoldCoins";

        public int Total => PlayerPrefs.GetInt(Key);

        /// <summary>Adds a run's coins and returns the new total.</summary>
        public int Deposit(int coins)
        {
            int total = Total + Mathf.Max(0, coins);
            if (coins <= 0) return total;
            PlayerPrefs.SetInt(Key, total);
            PlayerPrefs.Save();
            return total;
        }
    }
}
