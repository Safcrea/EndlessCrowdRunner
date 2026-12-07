using UnityEngine;

namespace EndlessCrowd
{
    public enum ObstacleKind { LogShort, LogLong, HayBale, Boulder, Rock, FlowerBush, OrchardCrate, OrchardBranch }

    /// <summary>
    /// A pooled track prop (one prefab per mesh variant). Runners and the coin read it through
    /// <see cref="ColliderLookup"/> when a physics query hits its collider.
    /// </summary>
    public sealed class Obstacle : MonoBehaviour
    {
        const float HayEndRadius = 0.81f;
        const float HayShoulderRadius = 0.99f;
        const float HayShoulderDepth = 0.72f;
        static readonly Quaternion HayTilt = Quaternion.Euler(-16f, 0f, 0f) * Quaternion.Euler(-90f, 0f, 0f);

        [SerializeField] ObstacleKind kind;
        [Tooltip("Can be cleared with a jump (logs, small rocks).")]
        [SerializeField] bool jumpable;
        [Tooltip("Slows instead of tripping (flower bushes).")]
        [SerializeField] bool soft;
        [SerializeField] Collider shape;
        [Tooltip("Bounds of the render mesh in local space, used to seat hay bales on the slope.")]
        [SerializeField] Bounds meshBounds;

        public ObstacleKind Kind => kind;
        public bool Jumpable => jumpable;
        public bool Soft => soft;
        public Collider Shape => shape;
        public Bounds TopBounds => shape.bounds;
        public float TopY => shape.bounds.max.y;
        /// <summary>Index of the pool that owns this instance.</summary>
        public int PoolIndex { get; set; }

        /// <param name="position">Ground point under the prop.</param>
        /// <param name="rotation">Slope alignment times the prop's yaw.</param>
        public void Place(Vector3 position, Quaternion rotation, float scale)
        {
            if (kind == ObstacleKind.HayBale)
            {
                // The roll's axis is local Z. Seat its lower rim on the terrain even when canted.
                Vector3 groundUp = rotation * Vector3.up;
                rotation *= HayTilt;
                Vector3 normal = Vector3.Scale(Quaternion.Inverse(rotation) * groundUp, meshBounds.extents);
                float radial = new Vector2(normal.x, normal.y).magnitude;
                float axial = Mathf.Abs(normal.z);
                float support = Mathf.Max(axial + radial * HayEndRadius, axial * HayShoulderDepth + radial * HayShoulderRadius);
                position.y += (support * scale - 0.035f) / groundUp.y;
                position -= rotation * (meshBounds.center * scale);
            }
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = new Vector3(scale, scale, scale);
        }
    }
}
