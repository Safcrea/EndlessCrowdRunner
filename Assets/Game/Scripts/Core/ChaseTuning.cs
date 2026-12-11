using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Every number behind the chase, kept in one asset (Assets/Game/Data/ChaseTuning.asset) that every system references.
    /// Design rule: you can't outrun the chasers, only out-turn them. They are a little faster forward,
    /// you are ~40% faster sideways, and the props are what they run into.
    /// Defaults follow the reference ("Runaway Cheese") measurements, adapted to the coin and the portrait track.
    /// </summary>
    [CreateAssetMenu(menuName = "EndlessCrowd/Chase Tuning")]
    public sealed class ChaseTuning : ScriptableObject
    {
        [Header("Overall")]
        [Tooltip("Multiplies every speed and acceleration (coin and chasers). Timing windows (dive crouch, " +
                 "catch window, ground times) stay in real seconds, so reactions stay fair at higher speed.")]
        [Range(0.5f, 2.5f)] public float GameSpeed = 1.5f;

        [Header("Coin (player), values at Game Speed 1")]
        [Tooltip("Forward speed with no input (m/s).")]
        public float CoinTopSpeed = 9.48f;
        [Tooltip("Forward speed holding UP. Only slows how fast the chasers close; it never outruns them.")]
        public float CoinBoostSpeed = 9.90f;
        [Tooltip("Forward speed holding DOWN. Braking does not help: they catch up, or overshoot and turn back.")]
        public float CoinBrakeSpeed = 7.0f;
        public float CoinForwardAccel = 6.5f;
        [Tooltip("Sideways speed. ~40% faster than the chasers: this is what every escape uses.")]
        public float CoinLateralSpeed = 4.5f;
        public float CoinLateralAccel = 22f;
        [Tooltip("Top speed lost at full sideways speed (9.48 -> 9.15). Weaving is useful but never free.")]
        public float WeaveSpeedLoss = 0.33f;
        [Tooltip("Share of the speed into a prop that bounces back. 0.28 turns a 9.5 m/s head-on hit into -2.7 m/s.")]
        [Range(0f, 1f)] public float ImpactRestitution = 0.28f;
        [Tooltip("Speed kept along the surface on a glancing hit.")]
        [Range(0f, 1f)] public float GlancingKeep = 0.8f;
        [Tooltip("Deceleration while inside a flower bush (m/s^2).")]
        public float BushDrag = 6f;
        [Tooltip("Above this height (m) the coin cannot be caught: bumps and bounces are escapes.")]
        public float SafeAirHeight = 0.8f;

        [Header("Chasers: speed relative to the coin")]
        [Tooltip("Top speed cap at 0 m, rising per metre travelled.")]
        public float ChaserCapBase = 10.4f;
        public float ChaserCapPerMeter = 0.001f;
        [Tooltip("Chasers aim for the coin's speed plus this margin (never above the cap).")]
        public float ChaserMarginBase = 1.3f;
        public float ChaserMarginPerMeter = 0.0005f;
        public float ChaserAccel = 7f;
        public float ChaserLateralSpeed = 3.2f;
        public float ChaserLateralAccel = 15f;
        [Range(0f, 1f)] public float ChaserBushSpeed = 0.55f;
        [Tooltip("How fast a chaser loses speed inside a flower bush (m/s^2).")]
        public float ChaserBushDrag = 18f;
        [Tooltip("Chasers are solid to each other: centres never get closer than twice this (m).")]
        public float ChaserBodyRadius = 0.31f;
        [Tooltip("A chaser further back than this gets CatchUpBoost on top of its speed.")]
        public float CatchUpGap = 10f;
        public float CatchUpBoost = 3f;
        [Tooltip("A chaser further back than this respawns RespawnBehind metres behind the coin, at the coin's speed.")]
        public float RespawnGap = 30f;
        public Vector2 RespawnBehind = new(22f, 26f);
        [Tooltip("A chaser that ends up ahead of the coin stops, turns and walks back at this speed.")]
        public float AheadWalkBack = 1.5f;
        [Tooltip("Far chasers fan out up to this many metres either side; within FunnelGap they line up on the coin.")]
        public float FanOutWidth = 3f;
        public float FunnelGap = 2f;
        [Tooltip("Chance (per chaser, per obstacle, fixed) of noticing an obstacle and steering round it.")]
        public Vector2 Skill = new(0.3f, 0.9f);
        public float ObstacleLookAhead = 6f;
        [Tooltip("Seconds on the ground after tripping on a prop.")]
        public Vector2 TripGroundTime = new(2f, 3f);
        public float GetUpSeconds = 0.6f;

        [Header("Easy start (new players): eases into the full chase by EaseUntil")]
        [Tooltip("Metres over which the opening help fades out. Past this the chase is exactly as hard as without it.")]
        public float EaseUntil = 500f;
        [Tooltip("Opening pack size; rises to StartChasers by EaseUntil (plus the usual one per MetersPerExtraChaser).")]
        public int EasyStartChasers = 4;
        [Tooltip("Dive crouch (the warning) at 0 m, shrinking to DiveWindup by EaseUntil. Human reaction is ~0.25 s.")]
        public float EasyDiveWindup = 0.4f;

        [Header("Rookies: players whose best is under RookieBestBelow get a gentler opening")]
        public int RookieBestBelow = 300;
        [Tooltip("Rookies: the opening pack stands this far behind the coin (m), instead of StartBehind.")]
        public Vector2 RookieStartBehind = new(7f, 9f);
        [Tooltip("Rookies: no dives for this long (s), instead of NoDiveSeconds.")]
        public float RookieNoDiveSeconds = 7.5f;
        [Tooltip("Dive coach: slow motion and a \"Cut sideways!\" prompt on the dive crouch, until the player has " +
                 "dodged this many dives (ever).")]
        public int CoachUntilDodges = 3;
        [Range(0.05f, 1f)] public float CoachSlowMotion = 0.3f;
        [Tooltip("Longest a coaching slow-motion lasts (real seconds).")]
        public float CoachMaxSeconds = 2.2f;
        [Tooltip("Shortest gap between two coachings (game seconds).")]
        public float CoachGap = 3f;

        [Header("Domino pile-ups")]
        [Tooltip("A chaser that trips takes down a running chaser right behind it: up to this far back (m)...")]
        public float DominoReach = 2.4f;
        [Tooltip("...and this far to either side (m).")]
        public float DominoWidth = 0.85f;
        [Tooltip("Delay before the one behind goes down (s, more for further back), so the cascade reads.")]
        public float DominoDelay = 0.12f;

        [Header("Chaser count")]
        public int StartChasers = 6;
        [Tooltip("One extra chaser every this many metres.")]
        public float MetersPerExtraChaser = 100f;
        public int MaxChasers = 12;
        [Tooltip("The opening pack stands this far behind the coin (m)...")]
        public Vector2 StartBehind = new(3f, 4f);
        [Tooltip("...and waits this long before running (s).")]
        public float StartWait = 1f;
        [Tooltip("No dives at all for the first seconds of a run.")]
        public float NoDiveSeconds = 5f;

        [Header("Dive (telegraphed, then committed)")]
        public float DiveRangeBehind = 3f;
        public float DiveRangeSide = 2.2f;
        [Tooltip("Crouch before the leap: the player's warning, once the easy start is over (see EasyDiveWindup).")]
        public float DiveWindup = 0.2f;
        [Tooltip("The leap aims where the coin will be this many seconds later.")]
        public float DiveLead = 0.42f;
        [Tooltip("Share of the coin's sideways motion the leap predicts. A sharp cut during the crouch makes it miss.")]
        [Range(0f, 1f)] public float DiveLateralPrediction = 0.7f;
        [Tooltip("Hands, arms, head or torso touching the coin within this window is a catch.")]
        public float DiveCatchWindow = 0.77f;
        [Tooltip("Seconds on the ground after a missed dive.")]
        public Vector2 DiveGroundTime = new(2f, 3f);
        public float DiveCooldown = 0.8f;

        [Header("Catch moment")]
        [Range(0.05f, 1f)] public float CatchSlowMotion = 0.25f;
        [Tooltip("Real-time seconds of slow motion and zoom before the result card.")]
        public float CatchSlowSeconds = 2.2f;

        [Header("Course: random strips")]
        public float FirstObstacle = 25f;
        [Tooltip("Tutorial window: until this distance no hard prop sits in the coin's starting lane, so a new player " +
                 "gets ~8-10 s of running before the first real threat (the pack reaching dive range).")]
        public float OpeningClearLaneUntil = 70f;
        public float StripLength = 4f;
        [Tooltip("Chance of an obstacle in a strip: start value, reaching 100% at ObstacleChanceFullAt metres.")]
        [Range(0f, 1f)] public float ObstacleChanceStart = 0.6f;
        public float ObstacleChanceFullAt = 200f;
        [Tooltip("Chance of a second obstacle in the strip = distance / this.")]
        public float SecondChanceFullAt = 600f;
        [Tooltip("Scales both chances. The reference track is 16 m wide; this one is ~11 m, so 0.68 keeps the same blocked share.")]
        [Range(0.1f, 1.5f)] public float DensityScale = 0.68f;
        [Tooltip("Type mix weights: rock, bush, log, hay bale.")]
        public Vector4 TypeWeights = new(30f, 25f, 25f, 20f);
        [Tooltip("Fairness: every strip keeps a clear lane at least this wide (m) through hard props.")]
        public float MinFreeLane = 2f;

        [Header("Course: set pieces and breathers")]
        public bool UseSetPieces = true;
        [Tooltip("Length of random course between set pieces (m) over distance.")]
        public AnimationCurve RandomStretch = AnimationCurve.EaseInOut(0, 70, 800, 45);
        [Tooltip("Sparse breather after each set piece (m) over distance: ~5-8 s at first, shorter later.")]
        public AnimationCurve BreatherLength = AnimationCurve.EaseInOut(0, 60, 800, 38);
        [Range(0f, 1f)] public float BreatherDensity = 0.15f;

        [Header("Gold coins (collectibles)")]
        [Tooltip("No coins before this distance (m).")]
        public float CoinsStartAt = 25f;
        [Tooltip("Coins come in short lines with empty meadow between them: this is the gap (m) after each line.")]
        public Vector2 CoinLineGap = new(38f, 75f);
        public Vector2Int CoinsPerLine = new(5, 9);
        [Tooltip("No coins this close (m) to a power-up, so the power-up stands alone.")]
        public float PowerupClearance = 14f;
        [Tooltip("Gap between coins in a line (m).")]
        public float CoinSpacing = 1.8f;
        [Tooltip("Coin centre height above the ground (m); coins follow every bump.")]
        public float CoinHover = 0.75f;
        [Tooltip("The rolling coin picks up anything closer than this (m, centre to centre).")]
        public float PickupRadius = 0.95f;

        [Header("Power-ups (rare: a prize, not a pickup)")]
        [Tooltip("The first power-up: after the opening, so a typical run sees one and has to earn it.")]
        public float FirstPowerupAt = 150f;
        [Tooltip("Gap to the next power-up early in a run (m)...")]
        public Vector2 PowerupGapEarly = new(300f, 360f);
        [Tooltip("...widening to this by PowerupGapRampTo metres, so long runs don't snowball.")]
        public Vector2 PowerupGapLate = new(420f, 520f);
        public float PowerupGapRampTo = 1500f;
        [Tooltip("Share of power-ups that are speed boosts (the strongest: an escape). The rest are magnets.")]
        [Range(0f, 1f)] public float SpeedBoostShare = 0.4f;
        [Tooltip("Chance the next power-up repeats the previous kind (low: they alternate).")]
        [Range(0f, 1f)] public float RepeatKindChance = 0.2f;
        [Tooltip("A speed boost lasts this many metres; the pack falls behind, then comes back.")]
        public Vector2 BoostDistance = new(70f, 90f);
        [Tooltip("Coin speed multiplier while boosting. Chasers top out near 1.1x, so 1.75x leaves them behind.")]
        public float BoostSpeedMultiplier = 1.75f;
        [Tooltip("While boosting the coin smashes through props instead of bouncing off them.")]
        public bool BoostSmashesProps = true;
        [Tooltip("A magnet pulls in coins for this many metres.")]
        public float MagnetDistance = 60f;
        [Tooltip("Magnet reach (m, ground distance).")]
        public float MagnetRadius = 6.5f;
        [Tooltip("Grabbing a power-up freezes the action for a beat (real seconds) at this time scale.")]
        public float PowerupHitStop = 0.14f;
        [Range(0.02f, 1f)] public float PowerupHitStopScale = 0.12f;

        [Header("Milestones and time of day")]
        [Tooltip("Every this many metres the distance counter pops and flashes white.")]
        public int MilestoneEvery = 200;
        [Tooltip("Time of day follows distance, in a random schedule each run. Phase lengths are on the Sun's DayNightCycle.")]
        public bool DayNightCycle = true;

        [Header("Pressure and diagnostics")]
        [Tooltip("Effective gaps in metres for entering Medium, High and Critical.")]
        public Vector3 PressureGaps = new(13f, 6f, 2.2f);

        [Header("Player feedback (presentation only, never changes the chase)")]
        [Tooltip("Warm glow along the bottom edge, where the crowd comes from, that follows the nearest real threat.")]
        public bool DangerGlow = true;
        [Range(0f, 1f)] public float DangerGlowStrength = 0.6f;
        [Tooltip("A danger spell counts as an escape if the nearest threat got this close (effective metres)...")]
        [Min(0f)] public float EscapeDangerGap = 7.5f;
        [Tooltip("...and as a close call if it got this close.")]
        [Min(0f)] public float CloseCallGap = 3f;
        [Tooltip("Seconds of Low pressure (real breathing room) before the escape is celebrated.")]
        [Min(0f)] public float EscapeConfirmSeconds = 0.6f;
        [Min(0f)] public float EscapeCooldown = 4f;
        public bool ShowBestMarker = true;

        [Header("Debug (development builds only)")]
        public bool ShowDebug;
        public bool ShowHistory = true;

        internal static float Sample(Vector2 range, float t) => Mathf.Lerp(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y), t);

        // Effective values with Game Speed applied (use these at runtime, not the raw fields).
        internal float Speed => Mathf.Max(0.1f, GameSpeed);
        internal float TopSpeed => CoinTopSpeed * Speed;
        internal float BoostSpeed => CoinBoostSpeed * Speed;
        internal float BrakeSpeed => CoinBrakeSpeed * Speed;
        internal float ForwardAccel => CoinForwardAccel * Speed;
        internal float LateralSpeed => CoinLateralSpeed * Speed;
        internal float LateralAccel => CoinLateralAccel * Speed;
        internal float WeaveLoss => WeaveSpeedLoss * Speed;
        internal float Drag => BushDrag * Speed;
        internal float ChaserAccelNow => ChaserAccel * Speed;
        internal float ChaserLateralSpeedNow => ChaserLateralSpeed * Speed;
        internal float ChaserLateralAccelNow => ChaserLateralAccel * Speed;
        internal float CatchUpBoostNow => CatchUpBoost * Speed;
        internal float ChaserBushDragNow => ChaserBushDrag * Speed;
        internal float WalkBackNow => AheadWalkBack * Speed;
        internal float LookAheadNow => ObstacleLookAhead * Speed;
        internal float CapAt(float meters) => (ChaserCapBase + ChaserCapPerMeter * Mathf.Max(0f, meters)) * Speed;
        internal float MarginAt(float meters) => (ChaserMarginBase + ChaserMarginPerMeter * Mathf.Max(0f, meters)) * Speed;
        internal float Ease(float meters) => Mathf.Clamp01(Mathf.Max(0f, meters) / Mathf.Max(1f, EaseUntil));
        internal float DiveWindupAt(float meters) => Mathf.Lerp(Mathf.Max(DiveWindup, EasyDiveWindup), DiveWindup, Ease(meters));
        internal int ChasersAt(float meters)
        {
            int opening = Mathf.RoundToInt(Mathf.Lerp(Mathf.Min(EasyStartChasers, StartChasers), StartChasers, Ease(meters)));
            int extra = Mathf.FloorToInt(Mathf.Max(0f, meters) / Mathf.Max(1f, MetersPerExtraChaser));
            return Mathf.Clamp(opening + extra, 1, Mathf.Max(1, MaxChasers));
        }
    }

    public enum ChasePressure { Low, Medium, High, Critical }

    public struct ChaseMetrics
    {
        public float PlayerSpeed, FastestSpeed, AverageSpeed, NearestGap, AverageGap, ClosingSpeed, TimeToReach;
        /// <summary>Lateral- and height-weighted gap to the most dangerous capable runner (drives Pressure).</summary>
        public float ThreatGap;
        /// <summary>Ground distance to the nearest chaser in any state, including ones on the ground about to get up.</summary>
        public float NearestAnyGap;
        public float Distance, Survival, Pace, SecondsSinceImpact, Throttle;
        public int Active, Disabled, RecentFalls, RecentImpacts;
        public ChasePressure Pressure;
    }
}
