using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace EndlessCrowd
{
    /// <summary>
    /// Time of day driven by distance, different every run. The phases always follow the sky's natural order
    /// (sunset, night, dawn, day, then sunset again), but each run starts at a random phase and every phase is held
    /// for a random number of metres from its own range before blending into the next. Drives the sun light,
    /// trilight ambient, fog and the sky shader's global colours (no material is modified). Updates only when the
    /// whole-metre distance changes.
    /// </summary>
    public sealed class DayNightCycle : MonoBehaviour
    {
        const float MinimumLightIntensity = 0.65f;

        [Serializable]
        public struct Phase
        {
            public string Name;
            [Tooltip("Metres this phase is fully shown for; each time it comes round, a length in this range is picked.")]
            public Vector2 HoldMeters;
            [Tooltip("A run may open in this phase.")]
            public bool CanStartRun;
            public Color SkyTop, SkyHorizon, SkyBottom, SunDisc;
            [Tooltip("Direction of the sun (or moon) disc in the sky.")]
            public Vector3 SunDiscDirection;
            [Tooltip("Strength of the soft glow around the disc (1 = the sky material's own glow).")]
            [Range(0f, 1f)] public float SunGlow;
            public Color Fog;
            public Color AmbientSky, AmbientEquator, AmbientGround;
            public Color Light;
            public float LightIntensity;
            [Tooltip("Sun pitch (degrees). The yaw stays fixed so shadows always fall toward the camera.")]
            public float LightPitch;
            [Range(0f, 1f)] public float ShadowStrength;
        }

        static readonly int SkyTopId = Shader.PropertyToID("_EC_SkyTop");
        static readonly int SkyHorizonId = Shader.PropertyToID("_EC_SkyHorizon");
        static readonly int SkyBottomId = Shader.PropertyToID("_EC_SkyBottom");
        static readonly int SkySunId = Shader.PropertyToID("_EC_SkySun");
        static readonly int SkySunDirId = Shader.PropertyToID("_EC_SkySunDir");
        static readonly int SkyBlendId = Shader.PropertyToID("_EC_SkyBlend");
        static readonly int SkyGlowId = Shader.PropertyToID("_EC_SkyGlow");

        [SerializeField] ChaseTuning tuning;
        [SerializeField] RunEvents events;
        [SerializeField] Light sun;
        [SerializeField] float sunYaw = 160f;
        [Tooltip("In the sky's order; after the last comes the first again.")]
        [SerializeField] Phase[] phases = new Phase[0];
        [Tooltip("Metres over which one phase blends into the next (random in this range).")]
        [SerializeField] Vector2 blendMeters = new(90f, 130f);

        // The schedule is built lazily as the run goes on: the current phase, where its hold ends, and where the
        // blend into the next phase ends.
        int current;
        float holdEnd, blendEnd;

        void Awake()
        {
            events.DistanceChanged += OnDistanceChanged;
            events.StateChanged += OnStateChanged;
            Shader.SetGlobalFloat(SkyBlendId, 1f);
            NewSchedule();
            Apply(0f);
        }

        void OnDestroy()
        {
            events.DistanceChanged -= OnDistanceChanged;
            events.StateChanged -= OnStateChanged;
            Shader.SetGlobalFloat(SkyBlendId, 0f); // edit mode shows the sky material's own colours again
        }

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Ready) return;
            NewSchedule();
            Apply(0f);
        }

        void OnDistanceChanged(int meters) => Apply(meters);

        void NewSchedule()
        {
            if (phases.Length == 0) return;
            current = PickStart();
            // Open somewhere inside the first phase so even the same phase doesn't always last as long.
            holdEnd = Sample(phases[current].HoldMeters) * UnityEngine.Random.Range(0.5f, 1f);
            blendEnd = holdEnd + Sample(blendMeters);
        }

        int PickStart()
        {
            int count = 0;
            for (int i = 0; i < phases.Length; i++) if (phases[i].CanStartRun) count++;
            if (count == 0) return 0;
            int pick = UnityEngine.Random.Range(0, count);
            for (int i = 0; i < phases.Length; i++)
                if (phases[i].CanStartRun && pick-- == 0) return i;
            return 0;
        }

        static float Sample(Vector2 range) => UnityEngine.Random.Range(range.x, Mathf.Max(range.x, range.y));

        void Apply(float meters)
        {
            if (phases.Length == 0) return;
            if (!tuning.DayNightCycle) meters = 0f;
            while (meters > blendEnd)
            {
                current = (current + 1) % phases.Length;
                holdEnd = blendEnd + Sample(phases[current].HoldMeters);
                blendEnd = holdEnd + Sample(blendMeters);
            }
            float blend = meters <= holdEnd ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(holdEnd, blendEnd, meters));
            var p = phases[current];
            var q = phases[(current + 1) % phases.Length];

            Shader.SetGlobalColor(SkyTopId, Color.Lerp(p.SkyTop, q.SkyTop, blend));
            Shader.SetGlobalColor(SkyHorizonId, Color.Lerp(p.SkyHorizon, q.SkyHorizon, blend));
            Shader.SetGlobalColor(SkyBottomId, Color.Lerp(p.SkyBottom, q.SkyBottom, blend));
            Shader.SetGlobalColor(SkySunId, Color.Lerp(p.SunDisc, q.SunDisc, blend));
            Shader.SetGlobalVector(SkySunDirId, Vector3.Slerp(p.SunDiscDirection.normalized, q.SunDiscDirection.normalized, blend));
            Shader.SetGlobalFloat(SkyGlowId, Mathf.Lerp(p.SunGlow, q.SunGlow, blend));

            RenderSettings.fogColor = Color.Lerp(p.Fog, q.Fog, blend);
            RenderSettings.ambientSkyColor = Color.Lerp(p.AmbientSky, q.AmbientSky, blend);
            RenderSettings.ambientEquatorColor = Color.Lerp(p.AmbientEquator, q.AmbientEquator, blend);
            RenderSettings.ambientGroundColor = Color.Lerp(p.AmbientGround, q.AmbientGround, blend);
            RenderSettings.ambientProbe = Trilight(RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor,
                RenderSettings.ambientGroundColor);

            sun.color = Color.Lerp(p.Light, q.Light, blend);
            sun.intensity = Mathf.Max(MinimumLightIntensity, Mathf.Lerp(p.LightIntensity, q.LightIntensity, blend));
            sun.shadowStrength = Mathf.Lerp(p.ShadowStrength, q.ShadowStrength, blend);
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(p.LightPitch, q.LightPitch, blend), sunYaw, 0f);
        }

        /// <summary>
        /// The ambient light probe for a sky/equator/ground gradient, matching what Unity bakes for Trilight
        /// ambient (weights fitted against Unity's own probe). Rebuilt here because changing the trilight colours
        /// at runtime doesn't refresh the probe URP lights with.
        /// </summary>
        static SphericalHarmonicsL2 Trilight(Color sky, Color equator, Color ground)
        {
            Color s = sky.linear, e = equator.linear, g = ground.linear;
            var sh = new SphericalHarmonicsL2();
            for (int c = 0; c < 3; c++)
            {
                float curve = s[c] + g[c] - 2f * e[c];
                sh[c, 0] = 0.168f * (s[c] + g[c]) + 0.664f * e[c];
                sh[c, 1] = 0.272f * (s[c] - g[c]);
                sh[c, 6] = -0.028f * curve;
                sh[c, 8] = -0.08f * curve;
            }
            return sh;
        }
    }
}
