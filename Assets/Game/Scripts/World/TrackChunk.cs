using System.Collections.Generic;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// One 40 m course slice. Its terrain, boundary and both kinds of scenery are authored in the prefab.
    /// The scene holds one chunk per terrain tile; <see cref="TrackStreamer"/> moves them ahead of the coin.
    /// </summary>
    public sealed class TrackChunk : MonoBehaviour
    {
        [SerializeField] MeshRenderer terrainSurface;
        [SerializeField] Material meadowSurface;
        [SerializeField] Material transitionSurface;
        [SerializeField] Material canyonSurface;
        [SerializeField] GameObject meadowDressing;
        [SerializeField] GameObject meadowCover;
        [SerializeField] GameObject transitionDressing;
        [SerializeField] GameObject canyonDressing;
        [SerializeField] Material orchardTransitionSurface;
        [SerializeField] Material orchardSurface;
        [SerializeField] GameObject orchardTransitionDressing;
        [SerializeField] GameObject orchardDressing;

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
            ApplyScenery(startZ);
            gameObject.SetActive(true);
        }

        void ApplyScenery(float startZ)
        {
            bool meadow = startZ < Track.CanyonStart;
            bool transition = !meadow && startZ < Track.CanyonFull;
            bool orchard = orchardDressing && startZ >= Track.OrchardStart;
            bool orchardTransition = orchard && startZ < Track.OrchardFull;
            terrainSurface.sharedMaterial = orchard
                ? orchardTransition ? orchardTransitionSurface : orchardSurface
                : meadow ? meadowSurface : transition ? transitionSurface : canyonSurface;
            meadowDressing.SetActive(meadow);
            meadowCover.SetActive(meadow);
            bool canyon = !meadow && !orchard;
            canyonDressing.SetActive(canyon && (!transition || transitionDressing == canyonDressing));
            if (transitionDressing != canyonDressing)
                transitionDressing.SetActive(canyon && transition);
            if (orchardDressing)
            {
                orchardDressing.SetActive(orchard && (!orchardTransition || orchardTransitionDressing == orchardDressing));
                if (orchardTransitionDressing != orchardDressing)
                    orchardTransitionDressing.SetActive(orchardTransition);
            }
        }

        public void Hide()
        {
            InUse = false;
            gameObject.SetActive(false);
        }
    }
}
