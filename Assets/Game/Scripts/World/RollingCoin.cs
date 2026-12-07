using System;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// The player's coin. It rolls forward by itself (top speed with no input), steers sideways much faster
    /// than the chasers can. Hard contacts reflect momentum along the prop's actual surface normal,
    /// so rounded upper surfaces can launch the coin and glancing contacts deflect it. Bushes apply drag.
    /// The visual (scaled 1.85x) and the trail are authored in the Coin prefab.
    /// </summary>
    public sealed class RollingCoin : MonoBehaviour
    {
        public const float VisualScale = 1.85f;
        const float MeshRadius = 0.34f;
        public const float Radius = MeshRadius * VisualScale;

        const float MaxStep = 1f / 90f;
        const float Gravity = 10.5f;
        const float ContactSkin = 0.015f;
        const float MaxBackwardSpeed = 6f;
        const float LiftThreshold = 3f;
        const float FullLiftSpeed = 10f;
        const float LogLiftHeight = 1.85f;
        const float HayLiftHeight = 0.9f;
        const int LogGroundReboundLimit = 2;
        const float GroundReboundRetention = 0.54f;
        const float MinGroundReboundSpeed = 1.65f;
        const float MaxGroundReboundSpeed = 4.8f;

        [SerializeField] ChaseTuning tuning;
        [SerializeField] TerrainHeightField terrain;
        [SerializeField] ColliderLookup lookup;
        [SerializeField] Transform visual;
        [SerializeField] TrailRenderer trail;

        /// <summary>Raised on each new contact with a prop (hard hits and entering a bush).</summary>
        public event Action<ObstacleKind> Impacted;
        /// <summary>Raised when a speed-boosting coin smashes through a hard prop.</summary>
        public event Action<Obstacle> Smashed;

        float boost = 1f;
        bool smashing;

        public Vector2 Steering { get; set; }
        public bool Paused { get; set; } = true;
        public float CurrentForwardSpeed => forwardVelocity;
        public Vector3 Velocity { get; private set; }
        public int ImpactCount { get; private set; }
        /// <summary>Kind of prop behind the most recent impact (for the result screen's "why").</summary>
        public ObstacleKind LastImpactKind { get; private set; }
        /// <summary>Speed into the prop on the most recent hard impact (m/s, 9.5 = full head-on).</summary>
        public float LastImpactSpeed { get; private set; }
        public float HeightAboveGround => transform.position.y - GroundCenterHeight(transform.position.x, transform.position.z);

        readonly RaycastHit[] hits = new RaycastHit[32];
        Collider contactSurface, brushSurface;
        Quaternion wheelFrame;
        bool grounded;
        int logLandingsRemaining;
        float lateralVelocity, forwardVelocity, verticalVelocity, lean, spin, rollRate;

        /// <summary>Places the coin at rest, paused, with no input: like the cheese, it rolls off from a standstill.</summary>
        /// <summary>Speed boost: multiplies the coin's forward speed; optionally smashes props instead of bouncing.</summary>
        public void SetBoost(float multiplier, bool smashProps)
        {
            boost = Mathf.Max(1f, multiplier);
            smashing = smashProps && boost > 1f;
        }

        public bool Boosting => boost > 1f;

        public void ResetRun(float z)
        {
            boost = 1f;
            smashing = false;
            Paused = true;
            Steering = Vector2.zero;
            lateralVelocity = verticalVelocity = forwardVelocity = lean = spin = rollRate = 0f;
            Velocity = Vector3.zero;
            ImpactCount = 0;
            grounded = true;
            logLandingsRemaining = 0;
            contactSurface = brushSurface = null;
            wheelFrame = Quaternion.identity;
            transform.position = new Vector3(0f, GroundCenterHeight(0f, z), z);
            visual.localRotation = wheelFrame;
            trail.emitting = false;
            trail.Clear();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool moving = !Paused && dt > 0f;
            if (moving)
            {
                int steps = Mathf.CeilToInt(dt / MaxStep);
                Vector3 position = transform.position;
                for (int i = 0; i < steps; i++)
                    position = Advance(position, dt / steps);

                Velocity = (position - transform.position) / dt;
                transform.position = position;
                visual.localRotation = wheelFrame * Quaternion.AngleAxis(spin, Vector3.right);
            }

            if (!moving) Velocity = Vector3.zero;
            bool emit = !Paused;
            if (trail.emitting != emit) trail.emitting = emit;
        }

        /// <summary>Forward speed the coin settles at for the current input.</summary>
        float TargetForwardSpeed()
        {
            float top = Steering.y >= 0f
                ? Mathf.Lerp(tuning.TopSpeed, tuning.BoostSpeed, Steering.y)
                : Mathf.Lerp(tuning.TopSpeed, tuning.BrakeSpeed, -Steering.y);
            float weave = Mathf.Abs(lateralVelocity) / Mathf.Max(0.1f, tuning.LateralSpeed);
            return (top - tuning.WeaveLoss * Mathf.Clamp01(weave)) * boost;
        }

        Vector3 Advance(Vector3 from, float dt)
        {
            if (Cleared(brushSurface, from)) brushSurface = null;
            if (Cleared(contactSurface, from)) contactSurface = null;

            float steeringAcceleration = grounded ? tuning.LateralAccel : tuning.LateralAccel * 0.35f;
            lateralVelocity = Mathf.MoveTowards(lateralVelocity, Steering.x * tuning.LateralSpeed, steeringAcceleration * dt);
            if (Mathf.Abs(from.x) >= Track.RunnerHalfWidth && from.x * lateralVelocity > 0f)
                lateralVelocity = 0f;

            if (brushSurface && !smashing)
            {
                float crawl = 1.5f * tuning.Speed; // never stuck inside a bush, just slow
                forwardVelocity = forwardVelocity > crawl
                    ? Mathf.Max(crawl, forwardVelocity - tuning.Drag * dt)
                    : Mathf.MoveTowards(forwardVelocity, crawl, tuning.ForwardAccel * dt);
            }
            else
                forwardVelocity = Mathf.MoveTowards(forwardVelocity, TargetForwardSpeed(), tuning.ForwardAccel * (smashing ? 2.5f : 1f) * dt);

            lean = Mathf.MoveTowards(lean, -Steering.x * 24f, 105f * dt);
            float yaw = Mathf.Atan2(lateralVelocity, Mathf.Max(0.5f, Mathf.Abs(forwardVelocity))) * Mathf.Rad2Deg;
            wheelFrame = Quaternion.Euler(0f, yaw, 0f) * Quaternion.AngleAxis(lean, Vector3.forward);

            var velocity = new Vector3(lateralVelocity, verticalVelocity, forwardVelocity);
            Vector3 to = Predict(from, velocity, dt);
            Vector3 travel = to - from;
            float distance = travel.magnitude;
            if (distance > 0f && FindImpact(from, travel / distance, distance, out var hit, out var obstacle))
            {
                float contactTime = dt * hit.distance / distance;
                float remaining = dt - contactTime;
                if (!grounded)
                {
                    verticalVelocity -= Gravity * contactTime;
                    velocity.y = verticalVelocity;
                }
                Vector3 contact = from + travel * (Mathf.Max(0f, hit.distance - ContactSkin) / distance);
                velocity = ResolveImpact(hit, obstacle, velocity, contact);
                to = Predict(contact, velocity, remaining);
                if (!grounded) verticalVelocity = velocity.y - Gravity * remaining;
            }
            else if (!grounded)
            {
                verticalVelocity -= Gravity * dt;
            }

            if (!grounded && verticalVelocity <= 0f)
            {
                float floor = GroundCenterHeight(to.x, to.z);
                if (to.y <= floor)
                {
                    to.y = floor;
                    if (logLandingsRemaining > 0)
                    {
                        float slopeSpeed = GroundSlopeSpeed(to.x, to.z);
                        float approachSpeed = slopeSpeed - verticalVelocity;
                        if (--logLandingsRemaining > 0 && approachSpeed >= MinGroundReboundSpeed)
                        {
                            verticalVelocity = slopeSpeed + Mathf.Min(MaxGroundReboundSpeed, approachSpeed * GroundReboundRetention);
                        }
                        else SettleOnGround();
                    }
                    else if (verticalVelocity < -5f) verticalVelocity *= -0.20f;
                    else SettleOnGround();
                }
            }

            if (grounded)
                rollRate = Mathf.Sign(forwardVelocity) * Vector3.Distance(from, to) / (Radius * dt);
            spin = Mathf.Repeat(spin + rollRate * Mathf.Rad2Deg * dt, 360f);
            return to;
        }

        void SettleOnGround()
        {
            grounded = true;
            verticalVelocity = 0f;
            logLandingsRemaining = 0;
        }

        float GroundSlopeSpeed(float x, float z)
        {
            Vector3 normal = terrain.Normal(x, z);
            return -(normal.x * lateralVelocity + normal.z * forwardVelocity) / normal.y;
        }

        Vector3 Predict(Vector3 from, Vector3 velocity, float dt)
        {
            var to = from + velocity * dt;
            to.x = Mathf.Clamp(to.x, -Track.RunnerHalfWidth, Track.RunnerHalfWidth);
            to.y = grounded ? GroundCenterHeight(to.x, to.z) : to.y - 0.5f * Gravity * dt * dt;
            return to;
        }

        static bool Cleared(Collider surface, Vector3 position)
        {
            const float clearance = Radius + 0.25f;
            return !surface || (surface.ClosestPoint(position) - position).sqrMagnitude > clearance * clearance;
        }

        float GroundCenterHeight(float x, float z)
        {
            var normal = terrain.Normal(x, z);
            float axleAlongNormal = Mathf.Abs(Vector3.Dot(wheelFrame * Vector3.right, normal));
            float radialAlongNormal = Mathf.Sqrt(Mathf.Max(0f, 1f - axleAlongNormal * axleAlongNormal));
            // The Blender coin has a wide central rim and a narrower beveled shoulder.
            float support = Mathf.Max(Radius * radialAlongNormal + 0.04f * VisualScale * axleAlongNormal,
                0.31f * VisualScale * radialAlongNormal + 0.057f * VisualScale * axleAlongNormal);
            return terrain.Height(x, z) + support / normal.y;
        }

        bool FindImpact(Vector3 from, Vector3 direction, float distance, out RaycastHit impact, out Obstacle obstacle)
        {
            int count = Physics.SphereCastNonAlloc(from, Radius, direction, hits, distance,
                GameLayers.ObstacleMask, QueryTriggerInteraction.Collide);
            impact = default;
            obstacle = null;
            float closest = distance;
            for (int i = 0; i < count; i++)
            {
                var candidate = hits[i];
                if (candidate.distance > closest || candidate.collider == brushSurface
                    || Vector3.Dot(direction, candidate.normal) >= -0.01f
                    || !lookup.TryGetObstacle(candidate.collider, out var prop))
                    continue;

                impact = candidate;
                obstacle = prop;
                closest = candidate.distance;
            }
            return obstacle != null;
        }

        Vector3 ResolveImpact(RaycastHit hit, Obstacle obstacle, Vector3 incoming, Vector3 contact)
        {
            if (obstacle.Soft)
            {
                // Bushes are soft: you roll through, but they drag you down while you're inside.
                if (hit.collider != brushSurface)
                {
                    ImpactCount++;
                    LastImpactKind = obstacle.Kind;
                    LastImpactSpeed = 0f;
                    Impacted?.Invoke(obstacle.Kind);
                }
                brushSurface = hit.collider;
                return incoming;
            }

            if (smashing)
            {
                // Boosting: burst straight through and keep most of the speed.
                hit.collider.gameObject.SetActive(false);
                Smashed?.Invoke(obstacle);
                return new Vector3(incoming.x, incoming.y, incoming.z * 0.92f);
            }

            Vector3 normal = hit.normal.normalized;
            if (normal.sqrMagnitude < 1e-4f) return incoming;
            float into = Vector3.Dot(incoming, normal);
            bool fresh = hit.collider != contactSurface;
            Vector3 reflected = incoming;
            if (into < 0f)
            {
                Vector3 along = incoming - normal * into;
                float keep = fresh ? tuning.GlancingKeep : 0.985f;
                reflected = along * keep - normal * into * tuning.ImpactRestitution;
            }
            if (fresh)
            {
                ImpactCount++;
                LastImpactKind = obstacle.Kind;
                LastImpactSpeed = Mathf.Max(0f, -into);
                contactSurface = hit.collider;
                Impacted?.Invoke(obstacle.Kind);
            }

            lateralVelocity = reflected.x;
            forwardVelocity = Mathf.Max(-MaxBackwardSpeed * tuning.Speed, reflected.z);
            verticalVelocity = reflected.y;

            bool isLog = obstacle.Kind is ObstacleKind.LogShort or ObstacleKind.LogLong or ObstacleKind.OrchardBranch;
            float liftHeight = isLog ? LogLiftHeight : obstacle.Kind == ObstacleKind.HayBale ? HayLiftHeight : 0f;
            if (fresh && grounded && liftHeight > 0f && LastImpactSpeed > LiftThreshold)
            {
                // Add lift on strong hits, even if the side of an upright bale has a level normal.
                float lift = Mathf.InverseLerp(LiftThreshold, FullLiftSpeed, LastImpactSpeed);
                float launchSpeed = Mathf.Sqrt(2f * Gravity * liftHeight * lift);
                if (obstacle.Kind == ObstacleKind.HayBale && lift > 0.5f
                    && Mathf.Abs(lateralVelocity) < tuning.LateralSpeed * 0.25f)
                {
                    // A centered rebound needs a way around the tall bale when forward drive resumes.
                    float openSide = contact.x > 0f ? -1f : 1f;
                    lateralVelocity = openSide * tuning.LateralSpeed;
                }

                float uphillSpeed = Mathf.Max(0f, GroundSlopeSpeed(contact.x, contact.z));
                verticalVelocity = Mathf.Max(verticalVelocity, launchSpeed + uphillSpeed);
            }

            if (verticalVelocity > 0.1f)
            {
                grounded = false;
                if (fresh && isLog) logLandingsRemaining = LogGroundReboundLimit + 1;
            }
            return new Vector3(lateralVelocity, verticalVelocity, forwardVelocity);
        }
    }
}
