using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>Frames both fences at the coin's depth and tracks the grade independently of its hover.</summary>
    public sealed class ChaseCamera : MonoBehaviour
    {
        [SerializeField] Camera cam;
        [SerializeField] Transform target;
        [SerializeField] TerrainHeightField terrain;
        [SerializeField] RunEvents events;
        public float Height = 5.7f;
        public float Distance = 18.5f;
        [Tooltip("Looking further down lifts the action up the screen, leaving the bottom clear for the thumb.")]
        public float Pitch = 23f;
        public float BaseFov = 66f;
        public float FollowX = 0.10f;
        [Tooltip("Extra field of view while speed-boosting (degrees).")]
        public float BoostFov = 10f;

        Vector3 position;
        bool snapped, focusing, boosting;
        float zoom, boost, punch, shake;

        void OnEnable() => events.PowerupCollected += OnPowerupCollected;

        void OnDisable() => events.PowerupCollected -= OnPowerupCollected;

        /// <summary>A power-up grab: a quick zoom-in punch and a short shake (real time, unaffected by hit-stop).</summary>
        void OnPowerupCollected(CollectibleKind kind, Vector3 at)
        {
            punch = 1f;
            shake = 0.22f;
        }

        /// <summary>Speed boost: widen the view for a sense of speed.</summary>
        public void SetBoost(bool on) => boosting = on;

        /// <summary>Slow-motion catch: swing in close on the coin (runs on unscaled time).</summary>
        public void FocusCatch(bool on) => focusing = on;

        /// <summary>New run: jump straight to the framing instead of easing in from the last run.</summary>
        public void ResetView()
        {
            focusing = false;
            boosting = false;
            snapped = false;
            zoom = boost = punch = shake = 0f;
        }

        void LateUpdate()
        {
            var subject = target.position;
            float frameScale = Mathf.Max(1f, (9f / 16f) / cam.aspect);
            zoom = Mathf.MoveTowards(zoom, focusing ? 1f : 0f, Time.unscaledDeltaTime * (focusing ? 1.4f : 3f));
            float ease = zoom * zoom * (3f - 2f * zoom);
            var goal = new Vector3(Mathf.Lerp(subject.x * FollowX, subject.x, ease),
                terrain.Height(subject.x, subject.z) + Mathf.Lerp(Height, 2.6f, ease) * frameScale,
                subject.z - Mathf.Lerp(Distance, 6.5f, ease) * frameScale);
            if (!snapped)
            {
                position = goal;
                snapped = true;
            }

            float dt = Time.unscaledDeltaTime;
            position.x = Mathf.Lerp(position.x, goal.x, 1f - Mathf.Exp(-8f * dt));
            position.y = Mathf.Lerp(position.y, goal.y, 1f - Mathf.Exp(-6f * dt));
            position.z = focusing || zoom > 0f ? Mathf.Lerp(position.z, goal.z, 1f - Mathf.Exp(-8f * dt)) : goal.z;
            punch = Mathf.MoveTowards(punch, 0f, dt * 3.5f);
            shake = Mathf.MoveTowards(shake, 0f, dt * 0.9f);
            Vector3 jitter = shake > 0f
                ? new Vector3(Mathf.PerlinNoise(Time.unscaledTime * 31f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.unscaledTime * 29f) - 0.5f, 0f) * shake
                : Vector3.zero;
            transform.SetPositionAndRotation(position + jitter, Quaternion.Euler(Mathf.Lerp(Pitch, 12f, ease), 0f, 0f));
            boost = Mathf.MoveTowards(boost, boosting ? 1f : 0f, Time.unscaledDeltaTime * (boosting ? 3f : 1.2f));
            float kick = punch * punch * 7f; // zoom in briefly, then the boost FOV opens it back out
            float fov = Mathf.Lerp(BaseFov + BoostFov * boost * boost * (3f - 2f * boost) - kick, 52f, ease);
            if (cam.fieldOfView != fov) cam.fieldOfView = fov;
        }
    }
}
