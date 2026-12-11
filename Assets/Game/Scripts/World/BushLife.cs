using System.Collections.Generic;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Makes the flower bushes alive: they lean away from the coin and from chasers pushing through, then wobble
    /// back on a spring, and some of them flush a few birds as the coin comes up to them. Only bushes near the
    /// coin are touched each frame. Bushes are registered by <see cref="ObstacleSpawner"/> as they are placed.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class BushLife : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] RollingCoin coin;
        [SerializeField] ChaserPack pack;
        [Tooltip("Something closer than this (m, from the bush centre) bends it.")]
        [SerializeField] float bendRadius = 2f;
        [Tooltip("Lean at the closest approach (degrees).")]
        [SerializeField] float maxLean = 24f;
        [SerializeField] float stiffness = 90f;
        [SerializeField] float damping = 7f;
        [Tooltip("Share of bushes that hold birds.")]
        [SerializeField, Range(0f, 1f)] float birdChance = 0.4f;
        [Tooltip("Birds go up when the coin is this far short of the bush (m)...")]
        [SerializeField] float flushAhead = 4f;
        [Tooltip("...and within this sideways distance (m).")]
        [SerializeField] float flushSide = 4.5f;

        struct Bush
        {
            public Obstacle Prop;
            public Quaternion Upright;
            public Vector2 Lean, Velocity; // lean direction and size in degrees, on the ground plane (x, z)
            public bool Birds, Moving;
        }

        const float MaxStep = 1f / 60f;

        readonly List<Bush> bushes = new(96);

        /// <summary>A bush was placed (call after it is positioned).</summary>
        public void Add(Obstacle prop) => bushes.Add(new Bush
        {
            Prop = prop,
            Upright = prop.transform.rotation,
            Birds = Random.value < birdChance,
        });

        /// <summary>A bush went back to its pool.</summary>
        public void Remove(Obstacle prop)
        {
            for (int i = bushes.Count - 1; i >= 0; i--)
            {
                if (bushes[i].Prop != prop) continue;
                if (bushes[i].Moving) prop.transform.rotation = bushes[i].Upright;
                bushes[i] = bushes[^1];
                bushes.RemoveAt(bushes.Count - 1);
                return;
            }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 c = coin.transform.position;
            float radiusSquared = bendRadius * bendRadius;
            for (int i = 0; i < bushes.Count; i++)
            {
                var bush = bushes[i];
                var t = bush.Prop.transform;
                Vector3 p = t.position;
                float dz = p.z - c.z;
                if (!bush.Moving && (dz < -4f || dz > flushAhead + 1f)) continue;
                if (!bush.Prop.gameObject.activeInHierarchy) continue;

                // Birds: once, as the coin comes up to the bush.
                if (bush.Birds && !coin.Paused && dz > 0f && dz < flushAhead && Mathf.Abs(p.x - c.x) < flushSide)
                {
                    bush.Birds = false;
                    float side = p.x >= c.x ? 1f : -1f;
                    events.RaiseBirdsFlushed(bush.Prop.TopBounds.center + Vector3.up * 0.3f, new Vector3(side, 0f, 0f));
                }

                // Lean away from whatever is pushing through: the coin, and running chasers.
                Vector2 push = Push(p, c, radiusSquared);
                for (int r = 0; r < pack.ActiveCount; r++)
                {
                    var runner = pack[r];
                    if (runner.State == RunnerState.Running) push += 0.7f * Push(p, runner.transform.position, radiusSquared);
                }
                Vector2 target = Vector2.ClampMagnitude(push, 1f) * maxLean;
                // Small fixed steps so a long frame (a hitch) can't make the spring blow up.
                for (float left = dt; left > 0f; left -= MaxStep)
                {
                    float step = Mathf.Min(left, MaxStep);
                    bush.Velocity += ((target - bush.Lean) * stiffness - bush.Velocity * damping) * step;
                    bush.Lean = Vector2.ClampMagnitude(bush.Lean + bush.Velocity * step, maxLean * 1.4f);
                }

                bool moving = bush.Lean.sqrMagnitude > 0.05f || bush.Velocity.sqrMagnitude > 0.5f || target != Vector2.zero;
                if (moving)
                {
                    float angle = bush.Lean.magnitude;
                    var axis = new Vector3(bush.Lean.y, 0f, -bush.Lean.x) / Mathf.Max(1e-4f, angle);
                    t.rotation = Quaternion.AngleAxis(angle, axis) * bush.Upright;
                }
                else if (bush.Moving)
                {
                    t.rotation = bush.Upright;
                    bush.Lean = bush.Velocity = Vector2.zero;
                }
                bush.Moving = moving;
                bushes[i] = bush;
            }
        }

        /// <summary>Lean direction (away from <paramref name="from"/>) scaled by how close it is.</summary>
        static Vector2 Push(Vector3 bush, Vector3 from, float radiusSquared)
        {
            var d = new Vector2(bush.x - from.x, (bush.z - from.z) * 0.6f);
            float squared = d.sqrMagnitude;
            if (squared >= radiusSquared) return Vector2.zero;
            float distance = Mathf.Sqrt(squared);
            float strength = 1f - distance / Mathf.Sqrt(radiusSquared);
            Vector2 away = distance > 0.05f ? d / distance : Vector2.right;
            return away * strength * 1.6f;
        }
    }
}
