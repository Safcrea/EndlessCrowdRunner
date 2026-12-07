using System.Collections.Generic;
using UnityEngine;

namespace EndlessCrowd
{
    public struct PlannedProp
    {
        public ObstacleKind Kind;
        /// <summary>Which prefab of the kind to use (the boulders have three).</summary>
        public int Variant;
        public float X, Z, Scale, Yaw;
    }

    /// <summary>
    /// Lays out the course ahead of the coin, in world metres from the start line.
    /// Random 4 m strips (density rises with distance) alternate with authored set pieces and short breathers,
    /// and a fairness guard keeps a clear lane through hard props in every strip.
    ///
    /// Spacing rule behind the set pieces: a sideways move of d metres takes ~d/4.5 + 0.2 s for the coin but
    /// ~d/3.2 + 0.2 s for a chaser, so ~3 m of shift every 8-10 m of travel is makeable for you and not for them.
    /// Reused across runs (<see cref="Reset"/>) and allocation-free while planning.
    /// </summary>
    public sealed class CoursePlanner
    {
        enum Stretch { Random, Breather }
        enum Piece { TripWire, LogGate, Slalom, BushFunnel }

        sealed class ByLeftEdge : IComparer<Vector2>
        {
            public static readonly ByLeftEdge Instance = new();
            public int Compare(Vector2 a, Vector2 b) => a.x.CompareTo(b.x);
        }

        ChaseTuning t;
        System.Random rng;
        readonly List<PlannedProp> pending = new(128);
        readonly List<PlannedProp> recent = new(32); // hard props near the planning front, for the fairness guard
        readonly List<Vector2> blocks = new(32);
        readonly List<Piece> unlocked = new(4);
        float plannedTo, stretchEnd;
        Stretch stretch = Stretch.Random;
        Piece? lastPiece;
        PlannedProp? lastHay;

        const float Edge = Track.RunnerHalfWidth;
        const float Inner = Track.RunnerHalfWidth - 0.35f;

        /// <summary>Starts a new course for a new run.</summary>
        public void Reset(ChaseTuning tuning, int seed)
        {
            t = tuning;
            rng = new System.Random(unchecked(seed * 31 + 0x5bd1));
            pending.Clear();
            recent.Clear();
            stretch = Stretch.Random;
            lastPiece = null;
            lastHay = null;
            plannedTo = Mathf.Max(0f, t.FirstObstacle);
            stretchEnd = plannedTo + Mathf.Max(8f, t.RandomStretch.Evaluate(plannedTo));
        }

        /// <summary>Moves every planned prop with z in [from, to) into <paramref name="output"/> and forgets older ones.</summary>
        public void Take(float from, float to, List<PlannedProp> output)
        {
            output.Clear();
            Plan(to);
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (pending[i].Z >= to) continue;
                if (pending[i].Z >= from) output.Add(pending[i]);
                int last = pending.Count - 1;
                pending[i] = pending[last];
                pending.RemoveAt(last);
            }
        }

        void Plan(float until)
        {
            float strip = Mathf.Max(1f, t.StripLength);
            while (plannedTo < until)
            {
                if (stretch == Stretch.Random && plannedTo >= stretchEnd && t.UseSetPieces)
                {
                    plannedTo += PlaceSetPiece(plannedTo);
                    stretch = Stretch.Breather;
                    stretchEnd = plannedTo + Mathf.Max(8f, t.BreatherLength.Evaluate(plannedTo));
                    continue;
                }
                if (stretch == Stretch.Breather && plannedTo >= stretchEnd)
                {
                    stretch = Stretch.Random;
                    stretchEnd = plannedTo + Mathf.Max(8f, t.RandomStretch.Evaluate(plannedTo));
                }
                PlaceStrip(plannedTo, stretch == Stretch.Breather ? t.BreatherDensity : 1f);
                plannedTo += strip;
            }
        }

        // ------------------------------------------------------------------ random strips

        void PlaceStrip(float z0, float densityScale)
        {
            float p1 = Mathf.Lerp(t.ObstacleChanceStart, 1f, z0 / Mathf.Max(1f, t.ObstacleChanceFullAt));
            float p2 = Mathf.Clamp01(z0 / Mathf.Max(1f, t.SecondChanceFullAt));
            float scale = t.DensityScale * densityScale;
            float strip = Mathf.Max(1f, t.StripLength);
            if (R() < p1 * scale) TryPlace(RandomKind(), z0 + R() * strip);
            if (R() < p2 * scale) TryPlace(RandomKind(), z0 + R() * strip);
        }

        ObstacleKind RandomKind()
        {
            var w = t.TypeWeights;
            float total = Mathf.Max(0.001f, w.x + w.y + w.z + w.w);
            float roll = R() * total;
            if ((roll -= w.x) < 0f) return R() < 0.55f ? ObstacleKind.Boulder : ObstacleKind.Rock; // rocks r 0.3-0.7
            if ((roll -= w.y) < 0f) return ObstacleKind.FlowerBush;
            if ((roll -= w.z) < 0f) return R() < 0.5f ? ObstacleKind.LogShort : ObstacleKind.LogLong;
            return ObstacleKind.HayBale;
        }

        void TryPlace(ObstacleKind kind, float z)
        {
            float scale = kind == ObstacleKind.FlowerBush ? Mathf.Lerp(0.85f, 1.45f, R()) : 1f;
            bool hay = kind == ObstacleKind.HayBale;
            float half = HalfWidth(kind, scale);
            float hayGap = lastHay.HasValue ? z - lastHay.Value.Z : float.PositiveInfinity;
            if (hay && hayGap < 4f) return;
            bool staggered = hay && hayGap < 11f && R() < 0.38f;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                float x = hay ? HayOffset(half, staggered) : Mathf.Lerp(-Inner + half * 0.5f, Inner - half * 0.5f, R());
                var prop = Make(kind, x, z, scale);
                if (!Fits(prop)) continue;
                Add(prop);
                if (hay) lastHay = prop;
                return;
            }
        }

        float HayOffset(float halfWidth, bool staggered)
        {
            float limit = Inner - halfWidth;
            if (staggered)
            {
                float previous = lastHay.Value.X;
                float offset = Mathf.Clamp(Mathf.Abs(previous) + Mathf.Lerp(-1.25f, -0.5f, R()), 1.35f, limit);
                return Mathf.Sign(previous) * offset;
            }

            // Most bales sit near a shoulder, with occasional single bales nearer the centre.
            float magnitude = R() < 0.18f ? Mathf.Lerp(0.45f, 2.35f, R()) : Mathf.Lerp(2.65f, limit, R());
            return (R() < 0.5f ? -1f : 1f) * magnitude;
        }

        /// <summary>Fairness guard: never overlap another prop, and keep a MinFreeLane gap through hard props.</summary>
        bool Fits(PlannedProp prop)
        {
            float half = HalfWidth(prop.Kind, prop.Scale);
            blocks.Clear();
            foreach (var other in recent)
            {
                float otherHalf = HalfWidth(other.Kind, other.Scale);
                if (Mathf.Abs(other.Z - prop.Z) < 1.6f && Mathf.Abs(other.X - prop.X) < half + otherHalf + 0.2f)
                    return false;
                if (!IsSoft(other.Kind) && Mathf.Abs(other.Z - prop.Z) < t.StripLength)
                    blocks.Add(new Vector2(other.X - otherHalf, other.X + otherHalf));
            }
            if (IsSoft(prop.Kind)) return true;
            // Opening tutorial window: keep the starting lane (the coin is ~1 m wide, centred on x = 0) clear.
            if (prop.Z < t.OpeningClearLaneUntil && Mathf.Abs(prop.X) - half < 1.1f) return false;
            blocks.Add(new Vector2(prop.X - half, prop.X + half));
            return LargestGap() >= t.MinFreeLane;
        }

        float LargestGap()
        {
            blocks.Sort(ByLeftEdge.Instance);
            float cursor = -Edge, best = 0f;
            foreach (var b in blocks)
            {
                best = Mathf.Max(best, b.x - cursor);
                cursor = Mathf.Max(cursor, b.y);
            }
            return Mathf.Max(best, Edge - cursor);
        }

        // ------------------------------------------------------------------ set pieces

        /// <summary>Places one readable set piece starting at z0 and returns its length.</summary>
        float PlaceSetPiece(float z0)
        {
            unlocked.Clear();
            unlocked.Add(Piece.TripWire);
            unlocked.Add(Piece.LogGate);
            if (z0 >= 120f) { unlocked.Add(Piece.Slalom); unlocked.Add(Piece.BushFunnel); }
            if (lastPiece.HasValue) unlocked.Remove(lastPiece.Value);
            var piece = unlocked[rng.Next(unlocked.Count)];
            lastPiece = piece;
            float side = R() < 0.5f ? -1f : 1f;
            recent.Clear();

            switch (piece)
            {
                case Piece.TripWire:
                {
                    // A long log from one fence inward: clip its end and the lined-up pack runs into it.
                    float half = HalfWidth(ObstacleKind.LogLong, 1f);
                    Add(Make(ObstacleKind.LogLong, side * (Edge - half - 0.15f), z0 + 4f, 1f));
                    Add(Make(ObstacleKind.LogLong, -side * (Edge - half - 0.15f), z0 + 14f, 1f));
                    return 18f;
                }
                case Piece.LogGate:
                {
                    // Two logs with a 2 m gap between them.
                    float gap = 2f;
                    float half = HalfWidth(ObstacleKind.LogShort, 1f);
                    float cx = Mathf.Lerp(-1.8f, 1.8f, R());
                    Add(Make(ObstacleKind.LogShort, cx - gap * 0.5f - half, z0 + 4f, 1f));
                    Add(Make(ObstacleKind.LogShort, cx + gap * 0.5f + half, z0 + 4f, 1f));
                    return 10f;
                }
                case Piece.Slalom:
                {
                    // Rocks alternating +-2.7 m every 9 m: you keep up with the zig-zag, the pack doesn't.
                    for (int i = 0; i < 4; i++)
                        Add(Make(ObstacleKind.Boulder, side * (i % 2 == 0 ? 2.7f : -2.7f), z0 + 3f + i * 9f, 1f));
                    return 34f;
                }
                default:
                {
                    // A clear 2.5 m lane between bushes: leaving it slows you and the pack, so it pulls a fanned-out pack back into a line.
                    float cx = Mathf.Lerp(-2f, 2f, R());
                    for (int row = 0; row < 3; row++)
                        for (int s = -1; s <= 1; s += 2)
                            for (int k = 0; k < 2; k++)
                            {
                                float x = cx + s * (1.25f + 0.85f + k * 1.7f);
                                if (Mathf.Abs(x) < Inner) Add(Make(ObstacleKind.FlowerBush, x, z0 + 2f + row * 4f, 1.05f));
                            }
                    return 14f;
                }
            }
        }

        // ------------------------------------------------------------------ helpers

        PlannedProp Make(ObstacleKind kind, float x, float z, float scale) => new()
        {
            Kind = kind,
            Variant = kind == ObstacleKind.Boulder ? rng.Next(3) : 0,
            X = Mathf.Clamp(x, -Inner, Inner),
            Z = z,
            Scale = scale,
            Yaw = kind switch
            {
                ObstacleKind.LogShort or ObstacleKind.LogLong => (R() - 0.5f) * 8f,
                ObstacleKind.HayBale => Mathf.Lerp(-38f, 38f, R()),
                _ => R() * 360f,
            },
        };

        void Add(PlannedProp prop)
        {
            pending.Add(prop);
            recent.Add(prop);
            for (int i = recent.Count - 1; i >= 0; i--)
                if (recent[i].Z < prop.Z - 8f) recent.RemoveAt(i);
        }

        static bool IsSoft(ObstacleKind kind) => kind == ObstacleKind.FlowerBush;

        /// <summary>Half the footprint across the track (m), matching the Blender props.</summary>
        internal static float HalfWidth(ObstacleKind kind, float scale) => scale * kind switch
        {
            ObstacleKind.LogShort => 1.1f,
            ObstacleKind.LogLong => 1.9f,
            ObstacleKind.HayBale => 0.78f,
            ObstacleKind.Boulder => 0.7f,
            ObstacleKind.Rock => 0.3f,
            _ => 0.81f,
        };

        float R() => (float)rng.NextDouble();
    }
}
