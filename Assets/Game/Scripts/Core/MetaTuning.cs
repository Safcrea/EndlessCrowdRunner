using System;
using UnityEngine;

namespace EndlessCrowd
{
    public enum UpgradeKind { SpeedBoost, Magnet }

    /// <summary>What a mission asks for. "Run" goals count within one run; "Total" goals add up across runs.</summary>
    public enum MissionGoal { RunDistance, CoinsInRun, TripChain, TripTotal, DodgeTotal, PowerupTotal, CoinsTotal }

    /// <summary>
    /// Every number outside the chase itself: the revive, shop prices and the mission pool
    /// (Assets/Game/Data/MetaTuning.asset).
    /// </summary>
    [CreateAssetMenu(menuName = "EndlessCrowd/Meta Tuning")]
    public sealed class MetaTuning : ScriptableObject
    {
        [Serializable]
        public struct MissionTemplate
        {
            public MissionGoal Goal;
            [Tooltip("Target per tier; the tier rises as the player completes missions.")]
            public int[] Targets;
        }

        [Header("Revive (one per run)")]
        [Tooltip("Seconds the 'Second chance?' offer stays up before the result card.")]
        public float ReviveOfferSeconds = 5f;
        [Tooltip("After a revive the coin is shielded (smashes props, no dives) for this many metres.")]
        public float ReviveShieldMeters = 70f;
        [Tooltip("Runs shorter than this get no revive offer (an early slip just restarts).")]
        public float ReviveMinMeters = 60f;

        [Header("Shop upgrades")]
        [Tooltip("Price of each level; the number of entries is the top level.")]
        public int[] UpgradeCosts = { 150, 300, 600, 1000, 1600 };
        [Tooltip("Metres each Speed Boost level adds.")]
        public float BoostMetersPerLevel = 10f;
        [Tooltip("Metres each Magnet level adds.")]
        public float MagnetMetersPerLevel = 10f;

        [Header("Trip chains")]
        [Tooltip("Bonus coins per chaser beyond the first in a trip chain (x2 = 1 extra, x3 = 2 extra...).")]
        public int TripChainBonusPerExtra = 1;
        [Tooltip("From this chain length a trip freezes the action for a beat.")]
        public int TripChainSlowMoFrom = 3;
        public float TripChainHitStop = 0.18f;
        [Range(0.02f, 1f)] public float TripChainHitStopScale = 0.25f;

        [Header("Missions (three at a time)")]
        public int MissionRewardBase = 40;
        public int MissionRewardPerTier = 30;
        [Tooltip("Completed missions per tier step.")]
        public int MissionsPerTier = 3;
        public MissionTemplate[] Missions =
        {
            new() { Goal = MissionGoal.RunDistance, Targets = new[] { 150, 250, 400, 600, 760, 1000, 1500 } },
            new() { Goal = MissionGoal.CoinsInRun, Targets = new[] { 15, 30, 50, 80, 120 } },
            new() { Goal = MissionGoal.TripChain, Targets = new[] { 2, 3, 4, 5 } },
            new() { Goal = MissionGoal.TripTotal, Targets = new[] { 10, 25, 50, 100, 200 } },
            new() { Goal = MissionGoal.DodgeTotal, Targets = new[] { 5, 15, 30, 60 } },
            new() { Goal = MissionGoal.PowerupTotal, Targets = new[] { 2, 5, 10, 20 } },
            new() { Goal = MissionGoal.CoinsTotal, Targets = new[] { 50, 150, 300, 600, 1000 } },
        };

        internal int MaxUpgradeLevel => UpgradeCosts.Length;
        internal int MissionReward(int tier) => MissionRewardBase + MissionRewardPerTier * Mathf.Max(0, tier);
    }
}
