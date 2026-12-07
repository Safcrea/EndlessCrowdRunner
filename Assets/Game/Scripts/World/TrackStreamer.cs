using System.Collections.Generic;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Keeps the course laid out around the coin. Chunk n always uses terrain tile n mod 12, and the scene owns
    /// exactly one chunk per tile, so recycling is just moving a chunk 480 m ahead and refilling its props.
    /// </summary>
    public sealed class TrackStreamer : MonoBehaviour
    {
        const float Ahead = 220f;
        const float Behind = 55f;

        [SerializeField] ChaseTuning tuning;
        [SerializeField] Transform follow;
        [Tooltip("One chunk per terrain tile, in tile order.")]
        [SerializeField] TrackChunk[] chunks = new TrackChunk[Track.TileCount];
        [SerializeField] ObstacleSpawner obstacles;
        [SerializeField] CollectibleField pickups;

        readonly CoursePlanner planner = new();
        readonly PickupPlanner pickupPlanner = new();
        readonly List<PlannedProp> planned = new(64);
        readonly List<PlannedPickup> plannedPickups = new(48);
        int nextIndex, oldestIndex;
        bool running;

        /// <summary>Clears the previous course and lays out a fresh one from <paramref name="seed"/>.</summary>
        public void ResetRun(int seed)
        {
            for (int i = 0; i < chunks.Length; i++)
                if (chunks[i].InUse) Recycle(chunks[i]);
            planner.Reset(tuning, seed);
            pickupPlanner.Reset(tuning, seed);
            nextIndex = oldestIndex = -1;
            running = true;
            Stream(follow.position.z);
        }

        void Update()
        {
            if (running) Stream(follow.position.z);
        }

        void Stream(float z)
        {
            while (nextIndex * Track.ChunkLength < z + Ahead) Show(nextIndex++);
            while (oldestIndex < nextIndex - 1 && (oldestIndex + 1) * Track.ChunkLength < z - Behind)
                Recycle(ChunkFor(oldestIndex++));
        }

        void Show(int index)
        {
            var chunk = ChunkFor(index);
            if (chunk.InUse)
            {
                // Only possible if the visible window were longer than 12 chunks.
                Debug.LogError($"[EndlessCrowd] Chunk for tile {index} is still in use.", chunk);
                Recycle(chunk);
            }
            float startZ = index * Track.ChunkLength;
            chunk.Show(startZ);
            planner.Take(startZ, startZ + Track.ChunkLength, planned);
            for (int i = 0; i < planned.Count; i++) obstacles.Spawn(planned[i], chunk);
            pickupPlanner.Plan(startZ, startZ + Track.ChunkLength, planned, plannedPickups);
            for (int i = 0; i < plannedPickups.Count; i++) pickups.Spawn(plannedPickups[i], chunk);
        }

        void Recycle(TrackChunk chunk)
        {
            obstacles.ReleaseAll(chunk);
            pickups.ReleaseAll(chunk);
            chunk.Hide();
        }

        TrackChunk ChunkFor(int index) => chunks[(index % chunks.Length + chunks.Length) % chunks.Length];
    }
}
