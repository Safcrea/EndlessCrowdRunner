using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Test-only player bot for balancing. Not in the scene by default: add it to the Game object, assign its
    /// references, and it takes over from the touch input.
    /// Steers toward the lane with the most clear space ahead and cuts sideways when a chaser starts its dive
    /// crouch, roughly how a decent human plays. Reaction delay is configurable.
    /// </summary>
    [AddComponentMenu("EndlessCrowd/Debug/Auto Pilot")]
    public sealed class AutoPilot : MonoBehaviour
    {
        [SerializeField] RollingCoin coin;
        [SerializeField] PlayerInputDriver input;
        [SerializeField] ChaserPack pack;
        [SerializeField] ColliderLookup lookup;

        [Tooltip("Seconds between noticing something and reacting (a human is ~0.2-0.3 s).")]
        public float Reaction = 0.22f;
        public float LookAhead = 22f;

        readonly RaycastHit[] hits = new RaycastHit[16];
        float cutTimer, cutDir, plannedX, decideTimer, pendingCut = -1f, pendingDir;

        void OnEnable()
        {
            input.enabled = false;
            plannedX = coin.transform.position.x;
        }

        void OnDisable()
        {
            if (input) input.enabled = true;
        }

        void Update()
        {
            if (coin.Paused) return;
            float dt = Time.deltaTime;
            var p = coin.transform.position;

            // Dodge: a crouching chaser close behind -> cut away after the reaction delay.
            if (pendingCut < 0f && cutTimer <= 0f)
                for (int i = 0; i < pack.ActiveCount; i++)
                {
                    var r = pack[i];
                    if (!r.Windup) continue;
                    float dz = p.z - r.transform.position.z;
                    if (dz < -3.5f || dz > 4f) continue;
                    float away = p.x - r.transform.position.x;
                    pendingDir = Mathf.Abs(p.x) > 3.9f ? -Mathf.Sign(p.x) : (Mathf.Abs(away) < 0.25f ? (p.x > 0f ? -1f : 1f) : Mathf.Sign(away));
                    pendingCut = Reaction;
                    break;
                }
            if (pendingCut >= 0f)
            {
                pendingCut -= dt;
                if (pendingCut < 0f)
                {
                    cutDir = pendingDir;
                    cutTimer = 0.4f;
                }
            }

            float steer;
            if (cutTimer > 0f)
            {
                cutTimer -= dt;
                steer = cutDir;
            }
            else
            {
                decideTimer -= dt;
                if (decideTimer <= 0f)
                {
                    decideTimer = Reaction;
                    plannedX = BestLane(p);
                }
                steer = Mathf.Clamp((plannedX - p.x) * 1.4f, -1f, 1f);
            }
            coin.Steering = new Vector2(steer, 0f);
        }

        float BestLane(Vector3 p)
        {
            float bestX = p.x, bestScore = float.MinValue;
            for (float x = -4.8f; x <= 4.81f; x += 0.6f)
            {
                float free = LookAhead;
                var origin = new Vector3(x, p.y, p.z + 0.4f);
                int n = Physics.SphereCastNonAlloc(origin, 0.62f, Vector3.forward, hits, LookAhead,
                    GameLayers.ObstacleMask, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n; i++)
                {
                    if (!lookup.TryGetObstacle(hits[i].collider, out var o)) continue;
                    float d = o.Soft ? hits[i].distance + 6f : hits[i].distance;
                    free = Mathf.Min(free, d);
                }
                // Reaching a lane takes time: prefer near lanes unless a far one is much clearer.
                float score = free - Mathf.Abs(x - p.x) * 1.1f;
                if (score > bestScore) { bestScore = score; bestX = x; }
            }
            return bestX;
        }
    }
}
