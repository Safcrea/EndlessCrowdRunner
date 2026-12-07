using UnityEngine;

namespace EndlessCrowd
{
    public enum CollectibleKind { GoldCoin, SpeedBoost, Magnet }

    /// <summary>
    /// A pooled pickup on the course: a gold coin or a power-up. It has no collider and no Update of its own;
    /// <see cref="CollectibleField"/> animates it and checks pickups by distance.
    /// </summary>
    public sealed class Collectible : MonoBehaviour
    {
        [SerializeField] CollectibleKind kind;

        public CollectibleKind Kind => kind;
        /// <summary>Resting position (on the ground plus hover); the bob and the magnet pull start from here.</summary>
        public Vector3 Home { get; set; }
        public bool Attracted { get; set; }
        public int PoolIndex { get; set; }
        /// <summary>Slot in the field's live list, or -1 once picked up.</summary>
        public int LiveIndex { get; set; } = -1;
    }
}
