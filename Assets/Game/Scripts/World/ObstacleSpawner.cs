using System;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>Places planned props from per-variant pools, and returns them when their chunk scrolls away.</summary>
    public sealed class ObstacleSpawner : MonoBehaviour
    {
        static readonly int KindCount = Enum.GetValues(typeof(ObstacleKind)).Length;

        [SerializeField] TerrainHeightField terrain;
        [SerializeField] ColliderLookup lookup;
        [SerializeField] RollingCoin coin;
        [SerializeField] RunEvents events;
        [Tooltip("Bends the flower bushes and flushes birds from them.")]
        [SerializeField] BushLife bushLife;
        [Tooltip("One pool per prop prefab. Several prefabs of one kind are variants (the boulders).")]
        [SerializeField] PrefabPool<Obstacle>[] pools = new PrefabPool<Obstacle>[0];

        int[][] poolsByKind;

        void Awake()
        {
            var counts = new int[KindCount];
            foreach (var pool in pools) counts[(int)pool.Prefab.Kind]++;
            poolsByKind = new int[KindCount][];
            for (int k = 0; k < KindCount; k++) poolsByKind[k] = new int[counts[k]];

            Array.Clear(counts, 0, counts.Length);
            for (int i = 0; i < pools.Length; i++)
            {
                int index = i;
                int kind = (int)pools[i].Prefab.Kind;
                poolsByKind[kind][counts[kind]++] = i;
                pools[i].Prewarm(transform, obstacle =>
                {
                    obstacle.PoolIndex = index;
                    lookup.Register(obstacle);
                });
            }
        }

        void OnEnable() => coin.Smashed += OnSmashed;

        void OnDisable() => coin.Smashed -= OnSmashed;

        /// <summary>A boosting coin burst through a prop (the coin already hid it): splinters in the prop's colour.</summary>
        void OnSmashed(Obstacle obstacle)
        {
            var color = obstacle.Kind switch
            {
                ObstacleKind.HayBale => Palette.Hay,
                ObstacleKind.LogShort or ObstacleKind.LogLong or ObstacleKind.OrchardCrate or ObstacleKind.OrchardBranch => Palette.Bark,
                _ => Palette.Boulder,
            };
            events.RaisePuff(obstacle.TopBounds.center, color, 12);
        }

        public void Spawn(in PlannedProp prop, TrackChunk chunk)
        {
            var kind = prop.Z >= Track.OrchardFull ? prop.Kind switch
            {
                ObstacleKind.HayBale => ObstacleKind.OrchardCrate,
                ObstacleKind.LogShort => ObstacleKind.OrchardBranch,
                _ => prop.Kind,
            } : prop.Kind;
            int[] variants = poolsByKind[(int)kind];
            if (variants.Length == 0) variants = poolsByKind[(int)prop.Kind];
            if (variants.Length == 0) return;
            var obstacle = pools[variants[prop.Variant % variants.Length]].Get();
            var slope = Quaternion.FromToRotation(Vector3.up, terrain.Normal(prop.X, prop.Z));
            var position = new Vector3(prop.X, terrain.Height(prop.X, prop.Z) - 0.025f, prop.Z);
            obstacle.Place(position, slope * Quaternion.Euler(0f, prop.Yaw, 0f), prop.Scale);
            if (obstacle.Soft) bushLife.Add(obstacle);
            chunk.Props.Add(obstacle);
        }

        public void ReleaseAll(TrackChunk chunk)
        {
            var props = chunk.Props;
            for (int i = 0; i < props.Count; i++)
            {
                if (props[i].Soft) bushLife.Remove(props[i]);
                pools[props[i].PoolIndex].Release(props[i]);
            }
            props.Clear();
        }
    }
}
