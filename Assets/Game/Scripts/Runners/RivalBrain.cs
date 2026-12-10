using System;
using UnityEngine;

namespace EndlessCrowd
{
    public enum RivalType { Jogger, Clumsy, Sprinter }

    /// <summary>
    /// One chaser. Forward: always a little faster than the coin (its speed + a margin, under a cap that rises
    /// with distance), with a catch-up boost when far behind. Sideways: slower than the coin, so a sharp cut
    /// leaves it lagging. Far back the pack fans out; close in, everyone lines up on the coin, which is what makes
    /// props you graze into traps. Obstacles: each chaser has a fixed chance to notice each one; the rest trip.
    /// Dive: a short crouch (the tell), then a committed ragdoll leap at where the coin will be.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class RivalBrain : MonoBehaviour
    {
        [SerializeField] Runner runner;
        [SerializeField] RollingCoin coin;
        [SerializeField] ChaserPack pack;
        [SerializeField] ChaseTuning tuning;
        [SerializeField] ColliderLookup lookup;

        System.Random random;
        float skill;
        float spread, windup = -1f, cooldown, obstacleThink, escapeX;
        uint noticeSeed;
        Obstacle escaping;
        readonly RaycastHit[] hits = new RaycastHit[12];

        /// <summary>Raised when this chaser commits to a dive (the catch window opens).</summary>
        public event Action<RivalBrain> Dived;
        /// <summary>Raised when this chaser starts its dive crouch (the player's warning).</summary>
        public event Action<RivalBrain> WindingUp;

        public RivalType Type { get; private set; }
        public Runner Runner => runner;

        /// <summary>Gives a freshly spawned chaser its personality for this run.</summary>
        public void Configure(RivalType type, System.Random rng)
        {
            Type = type;
            random = rng;
            windup = -1f;
            cooldown = obstacleThink = 0f;
            escaping = null;
            skill = ChaseTuning.Sample(tuning.Skill, (float)rng.NextDouble());
            if (type == RivalType.Clumsy) skill *= 0.75f;
            spread = Mathf.Lerp(-tuning.FanOutWidth, tuning.FanOutWidth, (float)rng.NextDouble());
            noticeSeed = (uint)rng.Next();
            runner.ConfigureMotion(tuning.ChaserAccelNow, tuning.ChaserAccelNow * 1.3f, tuning.ChaserLateralAccelNow,
                tuning.ChaserLateralSpeedNow, ChaseTuning.Sample(tuning.TripGroundTime, (float)rng.NextDouble()),
                tuning.GetUpSeconds, 3f, tuning.ChaserBushDragNow);
            runner.MinSpeed = -tuning.WalkBackNow;
            runner.SlowFactor = tuning.ChaserBushSpeed;
        }

        /// <summary>Called after a respawn so a fresh approach gets a fresh fan position.</summary>
        public void OnRespawn()
        {
            windup = -1f;
            cooldown = 0f;
            escaping = null;
            spread = Mathf.Lerp(-tuning.FanOutWidth, tuning.FanOutWidth, (float)random.NextDouble());
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (runner.State != RunnerState.Running)
            {
                windup = -1f;
                runner.Windup = false;
                return;
            }
            cooldown -= dt;

            Vector3 pos = transform.position;
            Vector3 target = coin.transform.position;
            float dz = target.z - pos.z; // positive: the chaser is behind the coin
            float dx = target.x - pos.x;

            // Forward: the coin's speed plus a margin, capped; a boost when left far behind.
            float meters = pack.Distance;
            float cap = tuning.CapAt(meters);
            float pace = dz < -0.4f
                ? -tuning.WalkBackNow // overshot: stop, turn round, walk back up and wait for it
                : Mathf.Min(Mathf.Max(0f, coin.CurrentForwardSpeed) + tuning.MarginAt(meters), cap);
            // While the coin is speed-boosting the pack runs flat out but gets no catch-up boost: it falls behind.
            if (dz > tuning.CatchUpGap && !pack.Suspended) pace += tuning.CatchUpBoostNow;
            runner.MaxSpeed = cap + tuning.CatchUpBoostNow;
            runner.BaseSpeed = pace;

            // Sideways: fan out when far, funnel onto the coin's exact line when close.
            float fan = Mathf.InverseLerp(tuning.FunnelGap, tuning.CatchUpGap, Mathf.Abs(dz));
            float laneX = target.x + spread * fan;

            obstacleThink -= dt;
            if (obstacleThink <= 0f)
            {
                obstacleThink = 0.08f;
                ReadObstacle(pos);
            }
            if (escaping && pos.z > escaping.TopBounds.max.z + 0.2f) escaping = null;
            float goal = escaping ? escapeX : laneX;
            // Close in they line up on the coin, but never steer into each other's bodies.
            float separate = pack.Separation(runner) * Mathf.Max(fan, 0.5f);
            runner.Steer = Mathf.Clamp((goal - pos.x) * 1.6f + separate, -1f, 1f);

            // Dive: telegraph, then commit.
            if (windup >= 0f)
            {
                windup += dt;
                if (windup >= tuning.DiveWindupAt(pack.Distance)) Launch();
                return;
            }
            if (cooldown > 0f || !pack.DivesAllowed || !runner.Grounded || runner.Recovering) return;
            bool lined = Mathf.Abs(dx) < tuning.DiveRangeSide;
            bool behind = dz > 0f && dz < tuning.DiveRangeBehind;
            bool waitingAhead = dz <= 0f && dz > -tuning.DiveRangeBehind && coin.Velocity.z > runner.CurrentSpeed + 0.5f;
            if (lined && (behind || waitingAhead) && coin.HeightAboveGround < tuning.SafeAirHeight)
            {
                windup = 0f;
                runner.Windup = true;
                WindingUp?.Invoke(this);
            }
        }

        void Launch()
        {
            windup = -1f;
            float lead = Mathf.Max(0.1f, tuning.DiveLead);
            Vector3 coinPos = coin.transform.position;
            Vector3 v = coin.Velocity;
            // Predicts the forward motion fully but only part of the sideways motion: a sharp cut makes it miss.
            Vector3 aim = coinPos + new Vector3(v.x * tuning.DiveLateralPrediction, 0f, v.z) * lead;
            Vector3 from = runner.Body.Pelvis.position;
            Vector3 flat = aim - from;
            flat.y = 0f;
            Vector3 launch = Vector3.ClampMagnitude(flat / lead, 16f * tuning.Speed);
            float gravity = -Physics.gravity.y;
            launch.y = (aim.y + 0.25f - from.y) / lead + 0.5f * gravity * lead;
            float groundTime = ChaseTuning.Sample(tuning.DiveGroundTime, (float)random.NextDouble());
            runner.DiveAt(launch, groundTime);
            cooldown = groundTime + tuning.GetUpSeconds + tuning.DiveCooldown;
            Dived?.Invoke(this);
        }

        void ReadObstacle(Vector3 pos)
        {
            if (escaping) return;
            var heading = new Vector3(runner.LateralVelocity * 0.6f, 0f, Mathf.Max(1f, Mathf.Abs(runner.CurrentSpeed))).normalized;
            int count = Physics.BoxCastNonAlloc(pos + Vector3.up * 0.45f, new Vector3(0.24f, 0.30f, 0.06f),
                heading, hits, Quaternion.identity, tuning.LookAheadNow, GameLayers.ObstacleMask, QueryTriggerInteraction.Collide);
            Obstacle nearest = null;
            float distance = tuning.LookAheadNow;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance >= distance || !lookup.TryGetObstacle(hits[i].collider, out var obstacle)
                    || obstacle.Soft) continue; // bushes only slow them down, so they plough straight through
                nearest = obstacle;
                distance = hits[i].distance;
            }
            if (!nearest || !Notices(nearest) || distance < 0.6f) return;

            var bounds = nearest.TopBounds;
            float left = bounds.min.x - 0.55f;
            float right = bounds.max.x + 0.55f;
            const float limit = Track.RunnerHalfWidth;
            bool leftOk = left > -limit;
            bool rightOk = right < limit;
            if (!leftOk && !rightOk) return;
            escapeX = leftOk && (!rightOk || Mathf.Abs(left - pos.x) < Mathf.Abs(right - pos.x)) ? left : right;
            escaping = nearest;
        }

        /// <summary>Fixed per chaser and obstacle, so the same chaser always reacts the same way to the same prop.</summary>
        bool Notices(Obstacle obstacle)
        {
            unchecked
            {
                uint h = noticeSeed ^ (uint)obstacle.GetInstanceID() * 2654435761u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return (h & 0xFFFF) / 65535f < skill;
            }
        }
    }
}
