using System;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>Offer: caught, and the one revive per run is on offer before the result card.</summary>
    public enum GameState { Ready, Running, Catching, Offer, Over }

    /// <summary>What the result card shows. Built once, when a run ends.</summary>
    public readonly struct RunSummary
    {
        public readonly int Meters, Best, Chasers, Escapes, Dodges, Coins, CoinTotal, Trips, BestChain, Powerups;
        public readonly bool NewBest;
        public readonly string Cause;

        public RunSummary(int meters, int best, int chasers, bool newBest, string cause, int escapes, int dodges,
            int trips, int bestChain, int powerups, int coins = 0, int coinTotal = 0)
        {
            Meters = meters;
            Best = best;
            Chasers = chasers;
            NewBest = newBest;
            Cause = cause;
            Escapes = escapes;
            Dodges = dodges;
            Trips = trips;
            BestChain = bestChain;
            Powerups = powerups;
            Coins = coins;
            CoinTotal = coinTotal;
        }

        public RunSummary WithCoins(int coins, int coinTotal) =>
            new(Meters, Best, Chasers, NewBest, Cause, Escapes, Dodges, Trips, BestChain, Powerups, coins, coinTotal);
    }

    /// <summary>
    /// Event channel between the run's logic and its presentation (HUD, VFX). Gameplay raises, views listen,
    /// and neither knows about the other. Listeners subscribe in Awake/OnEnable and unsubscribe in
    /// OnDestroy/OnDisable, so nothing outlives the scene.
    /// </summary>
    [CreateAssetMenu(menuName = "EndlessCrowd/Run Events")]
    public sealed class RunEvents : ScriptableObject
    {
        public event Action<GameState> StateChanged;
        public event Action<bool> PauseChanged;
        /// <summary>Whole metres run; raised only when the number changes.</summary>
        public event Action<int> DistanceChanged;
        /// <summary>Best distance at the start of the run, and whether this run has beaten it.</summary>
        public event Action<int, bool> BestChanged;
        public event Action<string> PopupRequested;
        /// <summary>0 = calm, 1 = about to be caught; true when a catch is imminent.</summary>
        public event Action<float, bool> DangerChanged;
        public event Action<RunSummary> RunFinished;
        /// <summary>Petal burst: position and particle count.</summary>
        public event Action<Vector3, int> CelebrationRequested;
        /// <summary>Dust puff where a runner got back up.</summary>
        public event Action<Vector3> DustRequested;
        /// <summary>A coloured puff (leaves from a bush, splinters from a smashed prop): position, colour, count.</summary>
        public event Action<Vector3, Color, int> PuffRequested;
        /// <summary>Glint where a gold coin was picked up.</summary>
        public event Action<Vector3> SparkleRequested;
        /// <summary>Gold coins picked up this run; raised on every change.</summary>
        public event Action<int> CoinsChanged;
        /// <summary>(power-up, active, share left 0..1). Raised when one starts, as it runs down, and when it ends.</summary>
        public event Action<CollectibleKind, bool, float> PowerupChanged;
        /// <summary>The player grabbed a power-up: the moment for hit-stop, flash, banner and burst.</summary>
        public event Action<CollectibleKind, Vector3> PowerupCollected;
        /// <summary>The run passed a milestone (every 200 m by default): metres reached.</summary>
        public event Action<int> MilestoneReached;
        /// <summary>A chaser near the coin tripped: where, the chain length (1 = single) and the bonus coins earned.</summary>
        public event Action<Vector3, int, int> TripScored;
        /// <summary>A dive missed.</summary>
        public event Action Dodged;
        /// <summary>A chaser started its dive crouch (the warning): where.</summary>
        public event Action<Vector3> DiveWarned;
        /// <summary>The revive was used: the run goes on behind a golden shield.</summary>
        public event Action Revived;
        /// <summary>The result card counted one step of the run's coins: progress 0..1, and true on the final step.</summary>
        public event Action<float, bool> CoinTallied;
        /// <summary>Birds burst out of a bush the coin is passing: where, and the sideways direction away from the coin.</summary>
        public event Action<Vector3, Vector3> BirdsFlushed;

        public void RaiseStateChanged(GameState state) => StateChanged?.Invoke(state);
        public void RaisePauseChanged(bool paused) => PauseChanged?.Invoke(paused);
        public void RaiseDistanceChanged(int meters) => DistanceChanged?.Invoke(meters);
        public void RaiseBestChanged(int best, bool beaten) => BestChanged?.Invoke(best, beaten);
        public void RaisePopup(string text) => PopupRequested?.Invoke(text);
        public void RaiseDangerChanged(float level, bool critical) => DangerChanged?.Invoke(level, critical);
        public void RaiseRunFinished(RunSummary summary) => RunFinished?.Invoke(summary);
        public void RaiseCelebration(Vector3 position, int count) => CelebrationRequested?.Invoke(position, count);
        public void RaiseDust(Vector3 position) => DustRequested?.Invoke(position);
        public void RaisePuff(Vector3 position, Color color, int count) => PuffRequested?.Invoke(position, color, count);
        public void RaiseSparkle(Vector3 position) => SparkleRequested?.Invoke(position);
        public void RaiseCoinsChanged(int coins) => CoinsChanged?.Invoke(coins);
        public void RaisePowerupChanged(CollectibleKind kind, bool active, float left) => PowerupChanged?.Invoke(kind, active, left);
        public void RaisePowerupCollected(CollectibleKind kind, Vector3 position) => PowerupCollected?.Invoke(kind, position);
        public void RaiseMilestone(int meters) => MilestoneReached?.Invoke(meters);
        public void RaiseTripScored(Vector3 position, int chain, int bonus) => TripScored?.Invoke(position, chain, bonus);
        public void RaiseDodged() => Dodged?.Invoke();
        public void RaiseDiveWarned(Vector3 position) => DiveWarned?.Invoke(position);
        public void RaiseRevived() => Revived?.Invoke();
        public void RaiseCoinTallied(float progress, bool done) => CoinTallied?.Invoke(progress, done);
        public void RaiseBirdsFlushed(Vector3 position, Vector3 away) => BirdsFlushed?.Invoke(position, away);
    }
}
