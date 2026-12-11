using System;
using UnityEngine;

namespace EndlessCrowd
{
    public enum RunnerState { Stopped, Running, Tumbling }

    /// <summary>
    /// Chaser movement: auto-run forward, steer sideways, tumble into a ragdoll on a hard hit, and the
    /// committed ragdoll dive. Steering comes from <see cref="RivalBrain"/> via <see cref="Steer"/>.
    /// Instances live in the scene and are reused by <see cref="ChaserPack"/>.
    /// </summary>
    public sealed class Runner : MonoBehaviour
    {
        const float GraceTime = 0.48f;
        const float BushLinger = 0.3f;
        static readonly Vector3 ProbeOffset = new(0f, 0.85f, 0.1f);
        static readonly Vector3 ProbeHalfExtents = new(0.26f, 0.78f, 0.22f);
        static readonly Color LeafColor = new(0.44f, 0.64f, 0.35f);

        [SerializeField] RunnerBody body;
        [SerializeField] TerrainHeightField terrain;
        [SerializeField] ColliderLookup lookup;
        [SerializeField] RunEvents events;

        [NonSerialized] public float Steer;
        /// <summary>True during the dive crouch (the player's warning).</summary>
        [NonSerialized] public bool Windup;
        [NonSerialized] public float BaseSpeed = 7f;
        [NonSerialized] public float MaxSpeed = 12f;
        /// <summary>Lowest forward speed; negative lets a chaser that overshot the coin walk back.</summary>
        [NonSerialized] public float MinSpeed;
        /// <summary>Speed multiplier while inside a soft prop (flower bush).</summary>
        [NonSerialized] public float SlowFactor = 0.78f;

        float acceleration = 4f, deceleration = 7f, turning = 12f, lateralSpeed = 5f;
        float tumbleDuration = 2.5f, recoveryDuration = 0.65f, secondaryImpact = 3f, bushDrag = 18f;
        float momentum, slowTimer, recoverTimer, graceTimer, tumbleTimer, diveStart;
        Obstacle lastBush;
        readonly Collider[] overlaps = new Collider[24];
        readonly RaycastHit[] sweeps = new RaycastHit[24];

        public event Action<Runner> Tumbled;

        public RunnerBody Body => body;
        public RunnerState State { get; private set; } = RunnerState.Stopped;
        public bool IsDiving { get; private set; }
        public float DiveAge => IsDiving ? Time.time - diveStart : float.PositiveInfinity;
        public float CurrentSpeed { get; private set; }
        public float LateralVelocity { get; private set; }
        public float LateralSpeed => lateralSpeed;
        public bool Grounded => State != RunnerState.Tumbling;
        public bool Recovering => recoverTimer > 0f || slowTimer > 0f || graceTimer > 0f;
        public bool TumbleCausedByPlayer { get; private set; }
        /// <summary>Just got back up: can't be knocked down again yet.</summary>
        public bool JustGotUp => graceTimer > 0f;

        internal void ConfigureMotion(float accelerate, float brake, float turn, float lateral,
            float tumbleTime, float recoveryTime, float secondarySpeed, float bushDeceleration)
        {
            bushDrag = Mathf.Max(0.1f, bushDeceleration);
            acceleration = Mathf.Max(0.1f, accelerate);
            deceleration = Mathf.Max(0.1f, brake);
            turning = Mathf.Max(0.1f, turn);
            lateralSpeed = Mathf.Max(0f, lateral);
            tumbleDuration = Mathf.Max(0.15f, tumbleTime);
            recoveryDuration = Mathf.Max(0f, recoveryTime);
            secondaryImpact = Mathf.Max(0f, secondarySpeed);
        }

        /// <summary>Takes this runner out of the pool, standing still at <paramref name="position"/>.</summary>
        public void Spawn(Vector3 position)
        {
            gameObject.SetActive(true);
            PlaceStanding(position, RunnerState.Stopped, 0f);
        }

        /// <summary>Returns this runner to the pool.</summary>
        public void Despawn()
        {
            if (body.IsRagdoll) body.SetRagdoll(false, Vector3.zero);
            State = RunnerState.Stopped;
            gameObject.SetActive(false);
        }

        public void StartRunning(float entrySpeed = 0f)
        {
            if (State != RunnerState.Stopped) return;
            CurrentSpeed = Mathf.Clamp(entrySpeed, 0f, MaxSpeed);
            State = RunnerState.Running;
        }

        public void Stop()
        {
            if (State == RunnerState.Tumbling) GetUp();
            State = RunnerState.Stopped;
            Steer = CurrentSpeed = LateralVelocity = 0f;
            var pos = transform.position;
            pos.y = terrain.Height(pos.x, pos.z);
            transform.position = pos;
        }

        /// <summary>Puts the runner back on its feet at a new spot (respawn), already running.</summary>
        public void ResetTo(Vector3 position, float speed) => PlaceStanding(position, RunnerState.Running, speed);

        void PlaceStanding(Vector3 position, RunnerState state, float speed)
        {
            if (body.IsRagdoll) body.SetRagdoll(false, Vector3.zero);
            IsDiving = Windup = false;
            State = state;
            position.y = terrain.Height(position.x, position.z);
            transform.position = position;
            CurrentSpeed = state == RunnerState.Running ? Mathf.Clamp(speed, MinSpeed, MaxSpeed) : 0f;
            Steer = LateralVelocity = momentum = 0f;
            slowTimer = recoverTimer = graceTimer = tumbleTimer = 0f;
            lastBush = null;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            switch (State)
            {
                case RunnerState.Stopped:
                    body.Animate(RunnerPose.Idle, 0f, dt);
                    return;
                case RunnerState.Tumbling:
                    tumbleTimer -= dt;
                    if (tumbleTimer <= 0f) GetUp();
                    return;
            }

            slowTimer -= dt;
            recoverTimer -= dt;
            graceTimer -= dt;

            momentum = Mathf.Clamp(Mathf.MoveTowards(momentum, 0f, 0.3f * dt), -2f, 4f);
            float speed = BaseSpeed + momentum;
            bool inBush = slowTimer > 0f;
            if (inBush) speed *= SlowFactor;
            if (recoverTimer > 0f) speed *= Mathf.Lerp(1f, 0.52f, recoverTimer / Mathf.Max(0.01f, recoveryDuration));
            speed = Mathf.Clamp(speed, MinSpeed, MaxSpeed);
            // A bush grabs hard: the chaser bogs down within a few steps instead of easing off.
            float rate = speed > CurrentSpeed ? acceleration : inBush ? Mathf.Max(deceleration, bushDrag) : deceleration;
            CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, speed, rate * dt);
            LateralVelocity = Mathf.MoveTowards(LateralVelocity, Steer * lateralSpeed, turning * dt);

            var p = transform.position;
            var from = p;
            float nextX = p.x + LateralVelocity * dt;
            p.x = Mathf.Clamp(nextX, -Track.RunnerHalfWidth, Track.RunnerHalfWidth);
            if (p.x != nextX) LateralVelocity = 0f;
            p.z += CurrentSpeed * dt;
            p.y = terrain.Height(p.x, p.z);
            transform.position = p;

            // Walking back (overshot the coin) turns the runner around.
            float facing = CurrentSpeed < -0.2f
                ? Mathf.Atan2(LateralVelocity, CurrentSpeed) * Mathf.Rad2Deg
                : Mathf.Atan2(LateralVelocity, Mathf.Max(1f, CurrentSpeed)) * Mathf.Rad2Deg;
            body.Face(facing, dt);
            body.Animate(Windup ? RunnerPose.Windup : RunnerPose.Run, CurrentSpeed, dt);

            CheckCollisions(from, p);
        }

        /// <summary>Pushes this runner by <paramref name="offset"/> on the ground (the pack keeps bodies apart).</summary>
        public void Nudge(Vector3 offset)
        {
            var p = transform.position;
            p.x = Mathf.Clamp(p.x + offset.x, -Track.RunnerHalfWidth, Track.RunnerHalfWidth);
            p.z += offset.z;
            p.y = terrain.Height(p.x, p.z);
            transform.position = p;
        }

        /// <summary>
        /// Sweeps the body from last frame's position to this one, so a fast chaser cannot step over a thin log
        /// between frames. Chasers never jump: any hard prop in the way trips them (except while getting up).
        /// </summary>
        void CheckCollisions(Vector3 from, Vector3 to)
        {
            Vector3 travel = to - from;
            travel.y = 0f;
            float length = travel.magnitude;
            nearestWall = float.PositiveInfinity;
            wall = null;
            touchedBush = false;

            if (length > 1e-4f)
            {
                int n = Physics.BoxCastNonAlloc(from + ProbeOffset, ProbeHalfExtents, travel / length, sweeps,
                    Quaternion.identity, length, GameLayers.RunnerContactMask, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n; i++) Consider(sweeps[i].collider, sweeps[i].distance);
            }
            else
            {
                int n = Physics.OverlapBoxNonAlloc(to + ProbeOffset, ProbeHalfExtents, overlaps, Quaternion.identity,
                    GameLayers.RunnerContactMask, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n; i++) Consider(overlaps[i], 0f);
            }

            if (touchedBush) slowTimer = BushLinger;
            if (wall == null || State != RunnerState.Running) return;
            if (graceTimer <= 0f)
            {
                // Stop at the prop instead of tumbling from beyond it.
                if (length > 1e-4f) PlaceAt(from + travel * (Mathf.Max(0f, nearestWall - 0.05f) / length));
                Tumble(false, CurrentSpeed);
            }
            else if (nearestWall > 0f && length > 1e-4f)
            {
                // Just got up: don't trip again straight away, but don't walk through the prop either.
                // Stop against it; the brain steers round. (Distance 0 means it got up inside one: let it walk out.)
                PlaceAt(from + travel * (Mathf.Max(0f, nearestWall - 0.05f) / length));
                CurrentSpeed = Mathf.Min(CurrentSpeed, 1.5f);
            }
        }

        float nearestWall;
        Obstacle wall;
        bool touchedBush;

        void Consider(Collider col, float distance)
        {
            if (lookup.TryGetObstacle(col, out var ob))
            {
                if (ob.Soft)
                {
                    touchedBush = true;
                    if (ob != lastBush)
                    {
                        lastBush = ob;
                        events.RaisePuff(transform.position + Vector3.up * 0.6f, LeafColor, 4);
                    }
                }
                else if (distance < nearestWall)
                {
                    nearestWall = distance;
                    wall = ob;
                }
                return;
            }
            if (State != RunnerState.Running || graceTimer > 0f) return;
            var rb = col.attachedRigidbody;
            if (lookup.TryGetRunner(rb, out var other) && other != this && other.State == RunnerState.Tumbling)
            {
                var incoming = new Vector3(LateralVelocity, 0f, CurrentSpeed);
                float impact = (incoming - rb.linearVelocity).magnitude;
                if (impact >= secondaryImpact) Tumble(other.TumbleCausedByPlayer, impact);
            }
        }

        void PlaceAt(Vector3 position)
        {
            position.y = terrain.Height(position.x, position.z);
            transform.position = position;
        }

        public void Tumble(bool causedByPlayer, float impactSpeed = -1f)
        {
            if (State != RunnerState.Running) return;
            Windup = false;
            State = RunnerState.Tumbling;
            TumbleCausedByPlayer = causedByPlayer;
            float severity = Mathf.InverseLerp(2f, 10f, impactSpeed < 0f ? CurrentSpeed : impactSpeed);
            tumbleTimer = tumbleDuration;
            var vel = new Vector3(LateralVelocity * 0.6f, Mathf.Lerp(1.4f, 3.2f, severity), CurrentSpeed * 0.69f);
            body.SetRagdoll(true, vel);
            CurrentSpeed = LateralVelocity = momentum = 0f;
            Tumbled?.Invoke(this);
        }

        /// <summary>
        /// The committed leap: the whole body becomes a ragdoll thrown at <paramref name="launch"/>.
        /// A miss leaves the chaser on the ground for <paramref name="groundTime"/> seconds, then it gets up.
        /// </summary>
        public void DiveAt(Vector3 launch, float groundTime)
        {
            if (State != RunnerState.Running) return;
            Windup = false;
            State = RunnerState.Tumbling;
            IsDiving = true;
            diveStart = Time.time;
            TumbleCausedByPlayer = false;
            tumbleTimer = Mathf.Max(0.3f, groundTime);
            body.SetRagdoll(true, launch, 0.15f);
            body.PelvisBody.AddTorque(body.transform.right * 6f, ForceMode.VelocityChange);
            CurrentSpeed = LateralVelocity = momentum = 0f;
        }

        void GetUp()
        {
            IsDiving = false;
            var pel = body.Pelvis.position;
            body.SetRagdoll(false, Vector3.zero);
            var p = transform.position;
            p.x = Mathf.Clamp(pel.x, -Track.RunnerHalfWidth, Track.RunnerHalfWidth);
            p.z = pel.z;
            p.y = terrain.Height(p.x, p.z);
            transform.position = p;
            State = RunnerState.Running;
            recoverTimer = recoveryDuration;
            graceTimer = GraceTime;
            events.RaiseDust(p + Vector3.up * 0.4f);
        }
    }
}
