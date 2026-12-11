using System;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// The player's saved progress between runs: gold coins, shop upgrades, missions and the sound/vibration
    /// switches. One scene object that systems and views reference; it raises <see cref="Changed"/> after any
    /// change so the menus refresh only then.
    /// </summary>
    public sealed class Progression : MonoBehaviour
    {
        const string SoundKey = "EndlessCrowd.Sound";
        const string HapticsKey = "EndlessCrowd.Haptics";
        const string UpgradeKey = "EndlessCrowd.Upgrade.";
        const string CoachKey = "EndlessCrowd.CoachedDodges";

        [SerializeField] MetaTuning meta;

        readonly CoinWallet wallet = new();
        MissionBoard missions;

        public event Action Changed;

        public MetaTuning Meta => meta;
        public int Coins => wallet.Total;
        public MissionBoard Missions => missions ??= new MissionBoard(meta);
        public bool SoundOn => PlayerPrefs.GetInt(SoundKey, 1) == 1;
        public bool HapticsOn => PlayerPrefs.GetInt(HapticsKey, 1) == 1;
        /// <summary>Dives dodged while the dive coach was still teaching (it stops after a few).</summary>
        public int CoachedDodges => PlayerPrefs.GetInt(CoachKey, 0);

        public void AddCoachedDodge()
        {
            PlayerPrefs.SetInt(CoachKey, CoachedDodges + 1);
            PlayerPrefs.Save();
        }

        public int Level(UpgradeKind kind) => Mathf.Clamp(PlayerPrefs.GetInt(UpgradeKey + kind), 0, meta.MaxUpgradeLevel);

        /// <summary>Price of the next level, or -1 at the top level.</summary>
        public int NextCost(UpgradeKind kind)
        {
            int level = Level(kind);
            return level >= meta.MaxUpgradeLevel ? -1 : meta.UpgradeCosts[level];
        }

        public bool TryBuy(UpgradeKind kind)
        {
            int cost = NextCost(kind);
            if (cost < 0 || !wallet.TrySpend(cost)) return false;
            PlayerPrefs.SetInt(UpgradeKey + kind, Level(kind) + 1);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Extra power-up length (m) bought in the shop.</summary>
        public float BonusMeters(UpgradeKind kind) =>
            Level(kind) * (kind == UpgradeKind.SpeedBoost ? meta.BoostMetersPerLevel : meta.MagnetMetersPerLevel);

        public void ToggleSound() => Toggle(SoundKey, SoundOn);
        public void ToggleHaptics() => Toggle(HapticsKey, HapticsOn);

        /// <summary>
        /// Banks a finished run: its coins, then mission progress (whose rewards are banked too).
        /// Returns the coins earned from missions; the completed ones are in <see cref="MissionBoard.Completed"/>.
        /// </summary>
        public int BankRun(in RunSummary run)
        {
            wallet.Deposit(run.Coins);
            int reward = Missions.Evaluate(run);
            wallet.Deposit(reward);
            Changed?.Invoke();
            return reward;
        }

        void Toggle(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 0 : 1);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
