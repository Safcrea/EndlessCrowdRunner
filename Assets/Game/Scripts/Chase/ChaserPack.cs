using System;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// The pack of chasers. Every chaser is a scene instance reused across runs: the pack never goes away,
    /// chasers that fall far behind come back from just off-screen, one extra chaser joins every 100 m,
    /// and every catch is a visible dive that touched the coin.
    /// </summary>
    [DefaultExecutionOrder(100)] // LateUpdate after RunController (50), so respawns are separated in the same frame
    public sealed class ChaserPack : MonoBehaviour
    {
        [SerializeField] ChaseTuning tuning;
        [SerializeField] RunEvents events;
        [SerializeField] RollingCoin coin;
        [SerializeField] ColliderLookup lookup;
        [Tooltip("Scene chasers, inactive until needed. Index i of each array is the same chaser.")]
        [SerializeField] Runner[] runners = new Runner[0];
        [SerializeField] RivalBrain[] brains = new RivalBrain[0];
        [SerializeField] RunnerAppearance[] appearances = new RunnerAppearance[0];

        bool[] diveOpen;
        System.Random random;
        int spawned;
        float noDiveSeconds;

        // Domino pile-ups waiting to happen: who goes down, when, and whether the player started it.
        struct Domino { public Runner Runner; public float At; public bool ByPlayer; }
        readonly Domino[] dominoes = new Domino[24];
        int dominoCount;

        /// <summary>A chaser fell over (prop, pile-up or ground after a dive).</summary>
        public event Action<Runner> ChaserTumbled;
        /// <summary>A dive missed: the player's skill moment.</summary>
        public event Action Dodged;

        /// <summary>Chasers in play this run (the first ActiveCount entries).</summary>
        public int ActiveCount { get; private set; }
        public Runner this[int index] => runners[index];
        public float Distance { get; private set; }
        public bool DivesAllowed { get; private set; }
        /// <summary>
        /// True while the coin is speed-boosting: no dives, no respawns, no reinforcements, so the pack falls behind.
        /// When it ends, stragglers respawn just off-screen and the chase resumes.
        /// </summary>
        public bool Suspended { get; private set; }
        public Runner Catcher { get; private set; }

        void Awake()
        {
            diveOpen = new bool[runners.Length];
            for (int i = 0; i < runners.Length; i++)
            {
                lookup.Register(runners[i]);
                runners[i].Tumbled += OnRunnerTumbled;
                brains[i].Dived += OnDived;
                brains[i].WindingUp += OnWindingUp;
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i]) runners[i].Tumbled -= OnRunnerTumbled;
                if (brains[i])
                {
                    brains[i].Dived -= OnDived;
                    brains[i].WindingUp -= OnWindingUp;
                }
            }
        }

        /// <summary>
        /// Returns every chaser to the pool and lines up the opening pack behind the coin. Rookies (best under
        /// RookieBestBelow) get the pack further back and a longer no-dive opening.
        /// </summary>
        public void ResetRun(int seed, bool rookie)
        {
            dominoCount = 0;
            noDiveSeconds = rookie ? Mathf.Max(tuning.NoDiveSeconds, tuning.RookieNoDiveSeconds) : tuning.NoDiveSeconds;
            var behind = rookie ? tuning.RookieStartBehind : tuning.StartBehind;
            for (int i = 0; i < ActiveCount; i++) runners[i].Despawn();
            Array.Clear(diveOpen, 0, diveOpen.Length);
            random = new System.Random(seed);
            ActiveCount = spawned = 0;
            Distance = 0f;
            DivesAllowed = false;
            Suspended = false;
            Catcher = null;

            var at = coin.transform.position;
            int count = Mathf.Min(tuning.ChasersAt(0f), runners.Length);
            for (int i = 0; i < count; i++)
            {
                float row = count == 1 ? 0.5f : i / (float)(count - 1);
                float x = Mathf.Lerp(-tuning.FanOutWidth, tuning.FanOutWidth, row) + RandomRange(-0.25f, 0.25f);
                float z = at.z - ChaseTuning.Sample(behind, (float)random.NextDouble());
                SpawnAt(new Vector3(x, 0f, z), startRunning: false, speed: 0f);
            }
        }

        /// <summary>
        /// Advances the pack for one frame of a run: start, respawns, reinforcements and dive catches.
        /// Returns true when a dive touched the coin (see <see cref="Catcher"/>).
        /// </summary>
        public bool Tick(Vector3 coinPosition, float distance, float activeTime)
        {
            Distance = distance;
            DivesAllowed = !Suspended && activeTime >= noDiveSeconds;

            // The opening pack waits a moment before it starts running.
            if (activeTime >= tuning.StartWait)
                for (int i = 0; i < ActiveCount; i++)
                    if (runners[i].State == RunnerState.Stopped) runners[i].StartRunning(0f);

            bool caught = false;
            for (int i = 0; i < ActiveCount; i++)
            {
                var runner = runners[i];
                if (Suspended) { /* boosting: let them fall behind */ }
                else if (runner.State == RunnerState.Running && coinPosition.z - runner.transform.position.z > tuning.RespawnGap)
                    Respawn(i, coinPosition);

                if (!diveOpen[i]) continue;
                if (runner.IsDiving && runner.DiveAge <= tuning.DiveCatchWindow)
                {
                    if (!caught && coin.HeightAboveGround < tuning.SafeAirHeight
                        && runner.Body.TouchesAny(coinPosition, RollingCoin.Radius))
                    {
                        caught = true;
                        Catcher = runner;
                    }
                }
                else
                {
                    diveOpen[i] = false;
                    Dodged?.Invoke();
                }
            }

            if (!Suspended && ActiveCount < Mathf.Min(tuning.ChasersAt(distance), runners.Length))
            {
                float z = coinPosition.z - ChaseTuning.Sample(tuning.RespawnBehind, (float)random.NextDouble());
                SpawnAt(new Vector3(RandomLaneNear(coinPosition.x), 0f, z), startRunning: true,
                    speed: Mathf.Max(0f, coin.CurrentForwardSpeed));
            }
            return caught;
        }

        public void SetSuspended(bool suspended) => Suspended = suspended;

        // Every frame, in every state (also the catch slow-motion and the result screen), after the runners moved.
        void LateUpdate()
        {
            TopplePending();
            KeepBodiesApart();
        }

        /// <summary>
        /// Domino pile-up: a chaser that trips takes down any running chaser right behind it, a beat later (more for
        /// further back), and each of those takes down the next. Chasers that just got up are immune.
        /// </summary>
        void QueueDominoes(Runner fallen)
        {
            Vector3 at = fallen.transform.position;
            for (int i = 0; i < ActiveCount; i++)
            {
                var runner = runners[i];
                if (runner == fallen || runner.State != RunnerState.Running || runner.JustGotUp) continue;
                Vector3 delta = at - runner.transform.position; // positive z: this runner is behind the fallen one
                if (delta.z < 0.15f || delta.z > tuning.DominoReach || Mathf.Abs(delta.x) > tuning.DominoWidth) continue;
                if (IsQueued(runner) || dominoCount == dominoes.Length) continue;
                dominoes[dominoCount++] = new Domino
                {
                    Runner = runner,
                    At = Time.time + tuning.DominoDelay * (0.6f + delta.z / Mathf.Max(0.1f, tuning.DominoReach)),
                    ByPlayer = fallen.TumbleCausedByPlayer,
                };
            }
        }

        bool IsQueued(Runner runner)
        {
            for (int i = 0; i < dominoCount; i++)
                if (dominoes[i].Runner == runner) return true;
            return false;
        }

        void TopplePending()
        {
            for (int i = dominoCount - 1; i >= 0; i--)
            {
                if (Time.time < dominoes[i].At) continue;
                var domino = dominoes[i];
                dominoes[i] = dominoes[--dominoCount];
                // Tumbling raises Tumbled, which may queue the next one in line.
                if (domino.Runner.State == RunnerState.Running) domino.Runner.Tumble(domino.ByPlayer);
            }
        }

        /// <summary>
        /// Chasers are solid to each other: any two standing or running bodies closer than two body radii are
        /// pushed apart (a runner directly behind another gets held back, one alongside gets shoved sideways).
        /// </summary>
        void KeepBodiesApart()
        {
            float minimum = tuning.ChaserBodyRadius * 2f;
            float minimumSquared = minimum * minimum;
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < ActiveCount; i++)
                {
                    var a = runners[i];
                    if (a.State == RunnerState.Tumbling) continue;
                    for (int j = i + 1; j < ActiveCount; j++)
                    {
                        var b = runners[j];
                        if (b.State == RunnerState.Tumbling) continue;
                        Vector3 delta = b.transform.position - a.transform.position;
                        delta.y = 0f;
                        float squared = delta.sqrMagnitude;
                        if (squared >= minimumSquared) continue;
                        float gap = Mathf.Sqrt(squared);
                        Vector3 direction = gap > 1e-3f ? delta / gap : new Vector3(i < j ? 1f : -1f, 0f, 0f);
                        Vector3 push = direction * ((minimum - gap) * 0.5f);
                        a.Nudge(-push);
                        b.Nudge(push);
                    }
                }
            }
        }

        /// <summary>The catch freezes the chase: no more dives.</summary>
        public void OnCatch() => DivesAllowed = false;

        /// <summary>Revive: every chaser, the catcher too, is put back on its feet off-screen behind the coin.</summary>
        public void Scatter()
        {
            Catcher = null;
            dominoCount = 0;
            Array.Clear(diveOpen, 0, diveOpen.Length);
            DivesAllowed = false;
            Vector3 coinPosition = coin.transform.position;
            for (int i = 0; i < ActiveCount; i++) Respawn(i, coinPosition);
        }

        /// <summary>Everyone but the catcher stops where they are for the result screen.</summary>
        public void StopAllButCatcher()
        {
            for (int i = 0; i < ActiveCount; i++)
                if (runners[i] != Catcher) runners[i].Stop();
        }

        /// <summary>Sideways push that keeps close runners from stacking on one line.</summary>
        internal float Separation(Runner runner)
        {
            float push = 0f;
            var pos = runner.transform.position;
            for (int i = 0; i < ActiveCount; i++)
            {
                Runner other = runners[i];
                if (other == runner || other.State != RunnerState.Running) continue;
                Vector3 delta = pos - other.transform.position;
                if (Mathf.Abs(delta.z) >= 1.25f || Mathf.Abs(delta.x) >= 0.75f) continue;
                float side = Mathf.Abs(delta.x) > 0.04f ? Mathf.Sign(delta.x)
                    : runner.GetInstanceID() < other.GetInstanceID() ? -1f : 1f;
                push += side * (1f - Mathf.Abs(delta.x) / 0.75f) * (1f - Mathf.Abs(delta.z) / 1.25f);
            }
            return Mathf.Clamp(push, -1f, 1f) * 0.32f;
        }

        void SpawnAt(Vector3 position, bool startRunning, float speed)
        {
            int i = ActiveCount++;
            spawned++;
            runners[i].Spawn(position);
            var appearance = appearances[i];
            appearance.Apply(spawned, random.Next(appearance.HairColorCount), random.Next(appearance.StyleCount));
            brains[i].Configure((RivalType)(spawned % 3), random);
            diveOpen[i] = false;
            if (startRunning) runners[i].StartRunning(speed);
        }

        /// <summary>A chaser left more than RespawnGap behind comes back 22-26 m behind the coin, at the coin's speed.</summary>
        void Respawn(int i, Vector3 coinPosition)
        {
            float z = coinPosition.z - ChaseTuning.Sample(tuning.RespawnBehind, (float)random.NextDouble());
            runners[i].ResetTo(new Vector3(RandomLaneNear(coinPosition.x), 0f, z), Mathf.Max(0f, coin.CurrentForwardSpeed));
            brains[i].OnRespawn();
            diveOpen[i] = false;
        }

        float RandomLaneNear(float x) => Mathf.Clamp(x + RandomRange(-tuning.FanOutWidth, tuning.FanOutWidth),
            -Track.RunnerHalfWidth, Track.RunnerHalfWidth);

        float RandomRange(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

        void OnDived(RivalBrain brain)
        {
            for (int i = 0; i < ActiveCount; i++)
                if (brains[i] == brain) diveOpen[i] = true;
        }

        void OnWindingUp(RivalBrain brain)
        {
            if (DivesAllowed) events.RaiseDiveWarned(brain.Runner.transform.position);
        }

        void OnRunnerTumbled(Runner runner)
        {
            QueueDominoes(runner);
            ChaserTumbled?.Invoke(runner);
        }
    }
}
