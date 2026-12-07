using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Turns the chase into things the player feels: danger glow, escapes, close calls, dodges, trips,
    /// passing the best distance, and the "why" on the result card. Presentation only: it raises events on
    /// <see cref="RunEvents"/> and never feeds back into the chase.
    /// </summary>
    public sealed class RunFeedback : MonoBehaviour
    {
        const float TripReportGap = 18f;
        const float DangerEpsilon = 0.004f;
        static readonly string[] TripChains =
            { "Trip!", "Trip!", "Trip x2!", "Trip x3!", "Trip x4!", "Trip x5!", "Trip x6!", "Trip x7!", "Trip x8!", "Trip x9!" };

        [SerializeField] ChaseTuning tuning;
        [SerializeField] RunEvents events;
        [SerializeField] RollingCoin coin;
        [SerializeField] ChaserPack pack;

        float activeTime, closestThisSpell, calmSince, lastEscape, lastTrip, lastDodge, throttleTrend, sentDanger;
        int bestAtStart, closeCalls, escapes, dodges, trips, tripChain;
        bool passedBest, sentCritical, running;

        public bool PassedBest => passedBest;

        void OnEnable()
        {
            pack.ChaserTumbled += OnChaserTumbled;
            pack.Dodged += OnDodged;
        }

        void OnDisable()
        {
            pack.ChaserTumbled -= OnChaserTumbled;
            pack.Dodged -= OnDodged;
        }

        public void ResetRun(int best)
        {
            bestAtStart = best;
            activeTime = throttleTrend = 0f;
            closestThisSpell = float.PositiveInfinity;
            calmSince = -1f;
            lastEscape = lastTrip = lastDodge = -10f;
            closeCalls = escapes = dodges = trips = tripChain = 0;
            passedBest = running = false;
            SendDanger(0f, false, force: true);
            events.RaiseBestChanged(bestAtStart, false);
        }

        public void OnRunStarted() => running = true;

        public void Tick(float dt, Vector3 coinPosition, float distance, float time, in ChaseMetrics m)
        {
            activeTime = time;
            throttleTrend = Mathf.Lerp(throttleTrend, coin.Steering.y, 1f - Mathf.Exp(-dt / 2.5f));

            if (tuning.DangerGlow)
            {
                var gaps = tuning.PressureGaps;
                float level = float.IsInfinity(m.ThreatGap) ? 0f
                    : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(gaps.z, gaps.x + 2f, m.ThreatGap));
                // No dives are possible in the opening seconds, so don't sound the alarm yet.
                level *= Mathf.SmoothStep(0f, 1f, activeTime / Mathf.Max(0.1f, tuning.NoDiveSeconds));
                SendDanger(level, m.Pressure == ChasePressure.Critical, force: false);
            }

            // Escape = a threat got dangerously close, and the player is back to real breathing room for a moment.
            // Chasers that are only knocked down right behind you don't count as breathing room.
            bool clear = m.Pressure == ChasePressure.Low && m.NearestAnyGap > tuning.EscapeDangerGap;
            if (!clear)
            {
                closestThisSpell = Mathf.Min(closestThisSpell, m.ThreatGap);
                calmSince = -1f;
            }
            else if (closestThisSpell <= tuning.EscapeDangerGap)
            {
                if (calmSince < 0f) calmSince = activeTime;
                if (activeTime - calmSince >= tuning.EscapeConfirmSeconds)
                {
                    bool close = closestThisSpell <= tuning.CloseCallGap;
                    escapes++;
                    if (close) closeCalls++;
                    if (activeTime - lastEscape >= tuning.EscapeCooldown)
                    {
                        events.RaisePopup(close ? "Close call!" : "Shook them off!");
                        events.RaiseCelebration(coinPosition + Vector3.up * 0.4f, close ? 10 : 5);
                        lastEscape = activeTime;
                    }
                    closestThisSpell = float.PositiveInfinity;
                    calmSince = -1f;
                }
            }
            else
            {
                closestThisSpell = float.PositiveInfinity;
            }

            if (!passedBest && bestAtStart > 0 && distance > bestAtStart)
            {
                passedBest = true;
                events.RaiseBestChanged(bestAtStart, true);
                events.RaisePopup("New best!");
                events.RaiseCelebration(coinPosition + Vector3.up * 0.4f, 16);
            }
        }

        public void OnCaught(Vector3 coinPosition)
        {
            running = false;
            SendDanger(1f, true, force: true);
            events.RaiseCelebration(coinPosition, 12);
        }

        public RunSummary Summarize(float distance, int best, float secondsSinceImpact, int coins, int coinTotal)
        {
            SendDanger(0f, false, force: true);
            bool newBest = passedBest || (bestAtStart == 0 && distance >= 25f);
            return new RunSummary(Mathf.FloorToInt(distance), best, pack.ActiveCount, newBest,
                CatchCause(secondsSinceImpact), escapes, dodges, coins, coinTotal);
        }

        string CatchCause(float sinceHit)
        {
            if (sinceHit < 2.5f)
            {
                bool headOn = coin.LastImpactSpeed > tuning.TopSpeed * 0.6f;
                return coin.LastImpactKind switch
                {
                    ObstacleKind.HayBale => headOn ? "Head-on into a hay bale" : "Clipping a hay bale cost you",
                    ObstacleKind.Boulder or ObstacleKind.Rock => headOn ? "Head-on into a rock" : "A rock knocked your speed down",
                    ObstacleKind.LogShort or ObstacleKind.LogLong => headOn ? "Straight into a log" : "That log slowed you down",
                    ObstacleKind.OrchardCrate => headOn ? "Straight into an apple crate" : "An apple crate slowed you down",
                    ObstacleKind.OrchardBranch => headOn ? "Straight into a fallen branch" : "A branch slowed you down",
                    ObstacleKind.FlowerBush => "The flower bush dragged you back",
                    _ => "A bump slowed you down",
                };
            }
            if (throttleTrend < -0.25f) return "Braking let them close in";
            if (Mathf.Abs(coin.Velocity.x) < 1f) return "Going straight lets them catch you: cut sideways!";
            return "They read your cut. Cut later, during the crouch";
        }

        void OnChaserTumbled(Runner runner)
        {
            if (!running) return;
            float gap = coin.transform.position.z - runner.transform.position.z;
            if (gap < 0f || gap > TripReportGap) return;
            trips++;
            tripChain = activeTime - lastTrip < 2f ? tripChain + 1 : 1;
            lastTrip = activeTime;
            events.RaisePopup(TripChains[Mathf.Min(tripChain, TripChains.Length - 1)]);
        }

        void OnDodged()
        {
            dodges++;
            if (activeTime - lastDodge <= 1.2f) return;
            events.RaisePopup("Dodged!");
            lastDodge = activeTime;
        }

        void SendDanger(float level, bool critical, bool force)
        {
            if (!force && critical == sentCritical && Mathf.Abs(level - sentDanger) < DangerEpsilon) return;
            sentDanger = level;
            sentCritical = critical;
            events.RaiseDangerChanged(level, critical);
        }
    }
}
