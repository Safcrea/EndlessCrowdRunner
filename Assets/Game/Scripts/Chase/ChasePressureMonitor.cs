using System.Collections.Generic;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Measures how close the chase is each frame (<see cref="ChaseMetrics"/>): gaps, closing speeds, the most
    /// dangerous chaser and a hysteresis pressure level. Read by the feedback layer and the debug overlay.
    /// </summary>
    public sealed class ChasePressureMonitor : MonoBehaviour
    {
        const float RecentWindow = 3f;
        const float TripReportGap = 18f;

        [SerializeField] ChaseTuning tuning;
        [SerializeField] RollingCoin coin;
        [SerializeField] ChaserPack pack;

        readonly Queue<float> falls = new(32);
        readonly Queue<float> impacts = new(32);
        float activeTime, lastImpact = float.NegativeInfinity;
        int pendingImpacts;

        public ChaseMetrics Metrics { get; private set; }

        void OnEnable()
        {
            coin.Impacted += OnCoinImpact;
            pack.ChaserTumbled += OnChaserTumbled;
        }

        void OnDisable()
        {
            coin.Impacted -= OnCoinImpact;
            pack.ChaserTumbled -= OnChaserTumbled;
        }

        public void ResetRun()
        {
            falls.Clear();
            impacts.Clear();
            activeTime = 0f;
            lastImpact = float.NegativeInfinity;
            pendingImpacts = 0;
            Metrics = default;
        }

        public ChaseMetrics Measure(Vector3 coinPosition, float distance, float time, bool caught)
        {
            activeTime = time;
            if (pendingImpacts > 0)
            {
                impacts.Enqueue(activeTime);
                lastImpact = activeTime;
                pendingImpacts = 0;
            }
            TrimRecent(falls);
            TrimRecent(impacts);

            var m = new ChaseMetrics
            {
                PlayerSpeed = coin.Velocity.z, Distance = distance, Survival = activeTime,
                Pace = tuning.CapAt(distance) / Mathf.Max(0.1f, tuning.ChaserCapBase),
                NearestGap = float.PositiveInfinity, TimeToReach = float.PositiveInfinity,
                SecondsSinceImpact = activeTime - lastImpact, Throttle = coin.Steering.y,
                RecentFalls = falls.Count, RecentImpacts = impacts.Count,
                NearestAnyGap = float.PositiveInfinity
            };
            float fastest = 0f, distanceSum = 0f, speedSum = 0f;
            int running = 0;
            float bestThreat = float.PositiveInfinity, bestEffectiveGap = float.PositiveInfinity;
            for (int i = 0; i < pack.ActiveCount; i++)
            {
                Runner runner = pack[i];
                var body = runner.State == RunnerState.Tumbling ? runner.Body.Pelvis.position : runner.transform.position;
                m.NearestAnyGap = Mathf.Min(m.NearestAnyGap,
                    new Vector2(coinPosition.x - body.x, coinPosition.z - body.z).magnitude);
                // Only a ragdoll is out of the chase; a runner that is slowed or getting up is still coming.
                if (runner.State != RunnerState.Running)
                {
                    m.Disabled++;
                    continue;
                }
                if (runner.Recovering) m.Disabled++;
                else m.Active++;
                running++;

                Vector3 gap = coinPosition - runner.transform.position;
                float groundGap = Mathf.Sqrt(gap.x * gap.x + gap.z * gap.z);
                distanceSum += groundGap;
                speedSum += runner.CurrentSpeed;
                fastest = Mathf.Max(fastest, runner.CurrentSpeed);
                m.NearestGap = Mathf.Min(m.NearestGap, groundGap);
                if (gap.z < -tuning.DiveRangeBehind) continue;

                float closing = runner.CurrentSpeed - m.PlayerSpeed;
                float effectiveGap = Mathf.Sqrt(gap.z * gap.z + 3f * gap.x * gap.x)
                    + Mathf.Max(0f, coin.HeightAboveGround - tuning.SafeAirHeight) * 4f;
                float threat = effectiveGap / (1f + Mathf.Clamp(closing, 0f, 3f) * 0.18f);
                if (threat >= bestThreat) continue;
                bestThreat = threat;
                bestEffectiveGap = effectiveGap;
                m.ClosingSpeed = closing;
                m.TimeToReach = closing > 0.15f
                    ? Mathf.Max(Mathf.Max(0f, gap.z - tuning.DiveRangeBehind) / closing,
                        Mathf.Abs(gap.x) / Mathf.Max(1f, runner.LateralSpeed))
                    : float.PositiveInfinity;
            }

            m.FastestSpeed = fastest;
            m.AverageSpeed = running > 0 ? speedSum / running : 0f;
            m.AverageGap = running > 0 ? distanceSum / running : float.PositiveInfinity;
            m.ThreatGap = bestEffectiveGap;
            m.Pressure = caught ? ChasePressure.Critical : Classify(bestEffectiveGap, m.TimeToReach, Metrics.Pressure);
            Metrics = m;
            return m;
        }

        ChasePressure Classify(float gap, float eta, ChasePressure previous)
        {
            var limits = tuning.PressureGaps;
            float critical = limits.z + (previous == ChasePressure.Critical ? 0.55f : 0f);
            float high = limits.y + (previous >= ChasePressure.High ? 0.85f : 0f);
            float medium = limits.x + (previous >= ChasePressure.Medium ? 1.25f : 0f);
            if (gap <= critical) return ChasePressure.Critical;
            if (gap <= high || (eta <= 1.6f && gap <= medium)) return ChasePressure.High;
            return gap <= medium ? ChasePressure.Medium : ChasePressure.Low;
        }

        void OnCoinImpact(ObstacleKind kind) => pendingImpacts++;

        void OnChaserTumbled(Runner runner)
        {
            float gap = coin.transform.position.z - runner.transform.position.z;
            if (gap >= 0f && gap <= TripReportGap) falls.Enqueue(activeTime);
        }

        void TrimRecent(Queue<float> times)
        {
            while (times.Count != 0 && activeTime - times.Peek() > RecentWindow) times.Dequeue();
        }
    }
}
