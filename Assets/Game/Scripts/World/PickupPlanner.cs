using System.Collections.Generic;
using UnityEngine;

namespace EndlessCrowd
{
    public struct PlannedPickup
    {
        public CollectibleKind Kind;
        public float X, Z;
    }

    /// <summary>
    /// Lays out gold-coin lines and power-ups for one chunk, after its props are known, so nothing sits inside a
    /// log or bale. Coins come in short lines (straight, a lane change, or a gentle weave) with long stretches of
    /// empty meadow between them, so the screen stays readable and the chase stays the focus. Power-ups stand
    /// alone (no coins nearby) a little off the clear lane, so grabbing one is a deliberate move.
    /// </summary>
    public sealed class PickupPlanner
    {
        enum Shape { Straight, Diagonal, Weave }

        const float Inner = Track.RunnerHalfWidth - 0.5f;
        const float ChunkMargin = 2f;

        ChaseTuning t;
        System.Random rng;
        float nextPowerupAt, nextLineAt, lastPowerupZ = float.NegativeInfinity;
        CollectibleKind? lastKind;
        readonly List<Vector2> lineBuffer = new(16);

        public void Reset(ChaseTuning tuning, int seed)
        {
            t = tuning;
            rng = new System.Random(unchecked(seed * 17 + 0x2c1b));
            nextPowerupAt = t.FirstPowerupAt;
            nextLineAt = t.CoinsStartAt;
            lastPowerupZ = float.NegativeInfinity;
            lastKind = null;
        }

        /// <param name="props">Props already placed in this chunk (to keep pickups out of them).</param>
        public void Plan(float startZ, float endZ, List<PlannedProp> props, List<PlannedPickup> output)
        {
            output.Clear();
            if (nextPowerupAt >= startZ + ChunkMargin && nextPowerupAt < endZ - ChunkMargin)
            {
                if (PlacePowerup(nextPowerupAt, props, output))
                {
                    lastPowerupZ = nextPowerupAt;
                    nextPowerupAt += PowerupGap(nextPowerupAt);
                }
                else nextPowerupAt += 12f; // no clear spot among the props here: try a little further on
            }
            else if (nextPowerupAt < endZ) nextPowerupAt = endZ + ChunkMargin; // fell on a chunk seam: next chunk

            // Coin lines follow one rhythm across chunks: a short line, then a long empty stretch.
            float limit = endZ - ChunkMargin;
            float spacing = Mathf.Max(0.8f, t.CoinSpacing);
            while (true)
            {
                float z = Mathf.Max(nextLineAt, startZ + ChunkMargin);
                // Leave the power-up on its own.
                if (Mathf.Abs(z - lastPowerupZ) < t.PowerupClearance) z = lastPowerupZ + t.PowerupClearance;
                if (z >= limit) break;
                int count = rng.Next(t.CoinsPerLine.x, t.CoinsPerLine.y + 1);
                int fits = Mathf.FloorToInt((limit - z) / spacing) + 1;
                if (fits < Mathf.Min(4, count))
                {
                    nextLineAt = endZ + ChunkMargin; // too little room left: start the line in the next chunk
                    break;
                }
                count = Mathf.Min(count, fits);
                float lineEnd = z + (count - 1) * spacing;
                // Stop short of the next power-up too (it may sit in the next chunk).
                count = StopShortOf(lastPowerupZ, z, lineEnd, count, spacing);
                count = StopShortOf(nextPowerupAt, z, lineEnd, count, spacing);
                if (count >= 3) PlaceLine(z, count, spacing, props, output);
                nextLineAt = z + (Mathf.Max(count, 1) - 1) * spacing + ChaseTuning.Sample(t.CoinLineGap, R());
            }
        }

        int StopShortOf(float powerupZ, float z, float lineEnd, int count, float spacing)
        {
            if (powerupZ <= z - t.PowerupClearance || powerupZ >= lineEnd + t.PowerupClearance) return count;
            return Mathf.Min(count, Mathf.Max(0, Mathf.FloorToInt((powerupZ - t.PowerupClearance - z) / spacing) + 1));
        }

        void PlaceLine(float zStart, int count, float spacing, List<PlannedProp> props, List<PlannedPickup> output)
        {
            var shape = (Shape)rng.Next(3);

            // Try a few lanes; keep the one with the fewest coins blocked by props.
            int bestBlocked = int.MaxValue;
            float bestX = 0f, bestShift = 0f;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                float x = Mathf.Lerp(-Inner + 1f, Inner - 1f, R());
                float shift = shape == Shape.Diagonal ? (x > 0f ? -1f : 1f) * Mathf.Lerp(2f, 3.5f, R()) : 0f;
                int blocked = BuildLine(x, shift, shape, zStart, count, spacing, props);
                if (blocked >= bestBlocked) continue;
                bestBlocked = blocked;
                bestX = x;
                bestShift = shift;
                if (blocked == 0) break;
            }
            BuildLine(bestX, bestShift, shape, zStart, count, spacing, props);
            foreach (var p in lineBuffer) output.Add(new PlannedPickup { Kind = CollectibleKind.GoldCoin, X = p.x, Z = p.y });
        }

        /// <summary>Fills lineBuffer with the unblocked coins of one candidate line and returns how many were blocked.</summary>
        int BuildLine(float x0, float shift, Shape shape, float zStart, int count, float spacing, List<PlannedProp> props)
        {
            lineBuffer.Clear();
            int blocked = 0;
            for (int i = 0; i < count; i++)
            {
                float k = count > 1 ? i / (count - 1f) : 0f;
                float x = shape switch
                {
                    Shape.Diagonal => x0 + shift * Mathf.SmoothStep(0f, 1f, k),
                    Shape.Weave => x0 + Mathf.Sin(k * Mathf.PI * 2f) * 1.2f,
                    _ => x0,
                };
                x = Mathf.Clamp(x, -Inner, Inner);
                float z = zStart + i * spacing;
                if (Blocked(x, z, props)) blocked++;
                else lineBuffer.Add(new Vector2(x, z));
            }
            return blocked;
        }

        /// <summary>Power-ups get rarer the further you run, so long runs don't snowball into a stream of escapes.</summary>
        float PowerupGap(float z)
        {
            float late = Mathf.Clamp01(z / Mathf.Max(1f, t.PowerupGapRampTo));
            float r = R();
            return Mathf.Lerp(ChaseTuning.Sample(t.PowerupGapEarly, r), ChaseTuning.Sample(t.PowerupGapLate, r), late);
        }

        /// <summary>
        /// Mostly alternates kinds while keeping speed boosts (the strongest) the rarer one overall: a repeat happens
        /// with RepeatKindChance, and the switch odds are set so boosts settle at SpeedBoostShare of all power-ups.
        /// </summary>
        CollectibleKind NextKind()
        {
            float share = Mathf.Clamp(t.SpeedBoostShare, 0.05f, 0.95f);
            float repeat = Mathf.Clamp(t.RepeatKindChance, 0f, 0.95f);
            float boostChance = lastKind switch
            {
                CollectibleKind.SpeedBoost => repeat,
                CollectibleKind.Magnet => Mathf.Clamp01(share * (1f - repeat) / (1f - share)),
                _ => share,
            };
            return R() < boostChance ? CollectibleKind.SpeedBoost : CollectibleKind.Magnet;
        }

        bool PlacePowerup(float z, List<PlannedProp> props, List<PlannedPickup> output)
        {
            var kind = NextKind();
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float side = R() < 0.5f ? -1f : 1f;
                float x = side * Mathf.Lerp(1.5f, Inner, R());
                if (Blocked(x, z, props, 1.2f)) continue;
                output.Add(new PlannedPickup { Kind = kind, X = x, Z = z });
                lastKind = kind;
                return true;
            }
            return false;
        }

        static bool Blocked(float x, float z, List<PlannedProp> props, float margin = 0.5f)
        {
            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                if (p.Kind == ObstacleKind.FlowerBush) continue; // coins may sit over a bush: it's a risk, not a wall
                if (Mathf.Abs(p.Z - z) < 1.4f + margin && Mathf.Abs(p.X - x) < CoursePlanner.HalfWidth(p.Kind, p.Scale) + margin)
                    return true;
            }
            return false;
        }

        float R() => (float)rng.NextDouble();
    }
}
