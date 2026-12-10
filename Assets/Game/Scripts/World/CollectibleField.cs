using System;
using System.Collections.Generic;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Owns every gold coin and power-up on the course: spawns them from pools when a chunk appears, spins and
    /// bobs the ones near the camera in one loop, pulls coins in while a magnet is active, and picks things up by
    /// distance to the rolling coin (no colliders, no per-item Update).
    /// </summary>
    public sealed class CollectibleField : MonoBehaviour
    {
        const float AnimateAhead = 140f;
        const float AnimateBehind = 12f;
        const float MagnetPullSpeed = 14f;
        static readonly int KindCount = Enum.GetValues(typeof(CollectibleKind)).Length;

        [SerializeField] ChaseTuning tuning;
        [SerializeField] TerrainHeightField terrain;
        [SerializeField] RollingCoin coin;
        [SerializeField] RunEvents events;
        [Tooltip("One pool per kind, in CollectibleKind order: gold coin, speed boost, magnet.")]
        [SerializeField] PrefabPool<Collectible>[] pools = new PrefabPool<Collectible>[0];
        [SerializeField] float coinSpinSpeed = 220f;
        [SerializeField] float powerupSpinSpeed = 90f;
        [SerializeField] float powerupHover = 1.05f;
        [SerializeField] float bobHeight = 0.14f;

        readonly List<Collectible> live = new(256);
        int[] poolByKind;
        float spin;
        bool magnet;

        /// <summary>Something was picked up (power-ups are handled by <see cref="PowerupController"/>).</summary>
        public event Action<CollectibleKind> PickedUp;

        public int RunCoins { get; private set; }

        void Awake()
        {
            poolByKind = new int[KindCount];
            for (int k = 0; k < KindCount; k++) poolByKind[k] = -1;
            for (int i = 0; i < pools.Length; i++)
            {
                int index = i;
                poolByKind[(int)pools[i].Prefab.Kind] = i;
                pools[i].Prewarm(transform, item => item.PoolIndex = index);
            }
        }

        void OnEnable() => events.TripScored += OnTripScored;

        void OnDisable() => events.TripScored -= OnTripScored;

        /// <summary>Trip-chain bonus coins count as this run's coins.</summary>
        void OnTripScored(Vector3 position, int chain, int bonus)
        {
            if (bonus <= 0) return;
            RunCoins += bonus;
            events.RaiseCoinsChanged(RunCoins);
        }

        public void ResetRun()
        {
            RunCoins = 0;
            magnet = false;
            events.RaiseCoinsChanged(0);
        }

        public void SetMagnet(bool active) => magnet = active;

        public void Spawn(in PlannedPickup pickup, TrackChunk chunk)
        {
            int pool = poolByKind[(int)pickup.Kind];
            if (pool < 0) return;
            var item = pools[pool].Get();
            float hover = pickup.Kind == CollectibleKind.GoldCoin ? tuning.CoinHover : powerupHover;
            var home = new Vector3(pickup.X, terrain.Height(pickup.X, pickup.Z) + hover, pickup.Z);
            item.transform.SetPositionAndRotation(home, Quaternion.identity);
            item.Home = home;
            item.Attracted = false;
            item.LiveIndex = live.Count;
            live.Add(item);
            chunk.Pickups.Add(item);
        }

        public void ReleaseAll(TrackChunk chunk)
        {
            var items = chunk.Pickups;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].LiveIndex >= 0) RemoveLive(items[i]);
                pools[items[i].PoolIndex].Release(items[i]);
            }
            items.Clear();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            spin = Mathf.Repeat(spin + coinSpinSpeed * dt, 360f);
            var coinSpin = Quaternion.Euler(0f, spin, 0f);
            var powerupSpin = Quaternion.Euler(0f, spin * powerupSpinSpeed / coinSpinSpeed, 0f);
            float bob = Mathf.Sin(Time.time * 3f) * bobHeight;
            float pulse = 1f + 0.1f * Mathf.Sin(Time.time * 7f);

            Vector3 coinPosition = coin.transform.position;
            bool collecting = !coin.Paused;
            float pickupSquared = tuning.PickupRadius * tuning.PickupRadius;
            float magnetSquared = tuning.MagnetRadius * tuning.MagnetRadius;
            float pull = (MagnetPullSpeed + Mathf.Max(0f, coin.CurrentForwardSpeed)) * dt;

            // Backwards, because picking something up swaps the last live item into its slot.
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var item = live[i];
                Vector3 home = item.Home;
                float dz = home.z - coinPosition.z;
                if (dz > AnimateAhead || dz < -AnimateBehind) continue;

                bool isCoin = item.Kind == CollectibleKind.GoldCoin;
                Vector3 position;
                if (item.Attracted)
                {
                    position = Vector3.MoveTowards(item.transform.position, coinPosition, pull);
                }
                else
                {
                    position = isCoin ? home : home + new Vector3(0f, bob, 0f);
                    if (collecting && magnet && isCoin && dz > -1f)
                    {
                        float dx = home.x - coinPosition.x;
                        if (dx * dx + dz * dz < magnetSquared) item.Attracted = true;
                    }
                }
                item.transform.SetPositionAndRotation(position, isCoin ? coinSpin : powerupSpin);
                if (!isCoin)
                {
                    // Power-ups breathe, and swell as you close in: they should look worth the detour.
                    float near = 1f + 0.35f * Mathf.Clamp01(1f - dz / 30f);
                    float size = pulse * near;
                    item.transform.localScale = new Vector3(size, size, size);
                }
                if (collecting && (position - coinPosition).sqrMagnitude < pickupSquared) PickUp(item, position);
            }
        }

        void PickUp(Collectible item, Vector3 position)
        {
            RemoveLive(item);
            item.gameObject.SetActive(false); // returned to its pool when its chunk scrolls away
            if (item.Kind == CollectibleKind.GoldCoin)
            {
                RunCoins++;
                events.RaiseSparkle(position); // first, so the HUD knows this coin is flying in before the count changes
                events.RaiseCoinsChanged(RunCoins);
            }
            else
            {
                events.RaisePowerupCollected(item.Kind, position);
            }
            PickedUp?.Invoke(item.Kind);
        }

        void RemoveLive(Collectible item)
        {
            int index = item.LiveIndex;
            int last = live.Count - 1;
            var moved = live[last];
            live[index] = moved;
            moved.LiveIndex = index;
            live.RemoveAt(last);
            item.LiveIndex = -1;
        }
    }
}
