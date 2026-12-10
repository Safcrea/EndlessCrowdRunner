using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>The player's saved gold coins, spent in the shop. Saved once per run or purchase, not per coin.</summary>
    public sealed class CoinWallet
    {
        const string Key = "EndlessCrowd.GoldCoins";

        public int Total => PlayerPrefs.GetInt(Key);

        /// <summary>Adds coins and returns the new total.</summary>
        public int Deposit(int coins)
        {
            int total = Total + Mathf.Max(0, coins);
            if (coins <= 0) return total;
            PlayerPrefs.SetInt(Key, total);
            PlayerPrefs.Save();
            return total;
        }

        public bool TrySpend(int coins)
        {
            int total = Total;
            if (coins < 0 || total < coins) return false;
            PlayerPrefs.SetInt(Key, total - coins);
            PlayerPrefs.Save();
            return true;
        }
    }
}
