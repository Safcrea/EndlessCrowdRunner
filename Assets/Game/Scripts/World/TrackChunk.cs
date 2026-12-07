using System.Collections.Generic;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// One 40 m slice of the meadow: terrain, fences and dressing are baked into the prefab.
    /// The scene holds one chunk per terrain tile; <see cref="TrackStreamer"/> moves them ahead of the coin.
    /// </summary>
    public sealed class TrackChunk : MonoBehaviour
    {
        readonly List<Obstacle> props = new(48);
        readonly List<Collectible> pickups = new(40);

        public float StartZ { get; private set; }
        public bool InUse { get; private set; }
        public List<Obstacle> Props => props;
        public List<Collectible> Pickups => pickups;

        public void Show(float startZ)
        {
            StartZ = startZ;
            InUse = true;
            transform.position = new Vector3(0f, 0f, startZ);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            InUse = false;
            gameObject.SetActive(false);
        }
    }
}
