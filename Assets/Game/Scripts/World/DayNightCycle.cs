using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace EndlessCrowd
{
    /// <summary>
    /// Time of day driven by distance. Each phase (sunset, night, dawn, day) is held fully over its own range of
    /// metres and blends into the next in between; the whole cycle then loops. By default the run opens at sunset,
    /// night falls by 500 m and lasts to 650 m, then dawn and day follow. Drives the sun light, trilight ambient,
    /// fog and the sky shader's global colours (no material is modified). Updates only when the whole-metre
    /// distance changes.
    /// </summary>
    public sealed class DayNightCycle : MonoBehaviour
    {
        const float MinimumLightIntensity = 0.65f;

        [Serializable]
        public struct Phase
        {
            public string Name;
            [Tooltip("Distance range (m) over which this phase is fully shown. In between phases the look blends.")]
            public Vector2 FullRange;
            public Color SkyTop, SkyHorizon, SkyBottom, SunDisc;
            [Tooltip("Direction of the sun (or moon) disc in the sky.")]
            public Vector3 SunDiscDirection;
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

        [SerializeField] ChaseTuning tuning;
        [SerializeField] RunEvents events;
        [SerializeField] Light sun;
        [SerializeField] float sunYaw = 160f;
        [Tooltip("In order; the first must start at 0. After the last, the look blends back into the first by Cycle Length.")]
        [SerializeField] Phase[] phases = new Phase[0];
        [Tooltip("Distance (m) after which the cycle repeats.")]
        [SerializeField] float cycleLength = 1500f;

        void Awake()
        {
            events.DistanceChanged += OnDistanceChanged;
            Shader.SetGlobalFloat(SkyBlendId, 1f);
            Apply(0f);
        }

        void OnDestroy()
        {
            events.DistanceChanged -= OnDistanceChanged;
            Shader.SetGlobalFloat(SkyBlendId, 0f); // edit mode shows the sky material's own colours again
        }

        void OnDistanceChanged(int meters) => Apply(tuning.DayNightCycle ? meters : 0f);

        void Apply(float meters)
        {
            if (phases.Length == 0) return;
            float d = Mathf.Repeat(meters, Mathf.Max(1f, cycleLength));
            int a = 0, b = 0;
            float blend = 0f;
            for (int i = 0; i < phases.Length; i++)
            {
                var range = phases[i].FullRange;
                float nextStart = i + 1 < phases.Length ? phases[i + 1].FullRange.x : cycleLength;
                if (d < range.x) continue;
                a = i;
                b = (i + 1) % phases.Length;
                // Inside the phase's own range: hold it. Past it: blend toward the next phase.
                blend = d <= range.y ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(range.y, nextStart, d));
            }
            var p = phases[a];
            var q = phases[b];

            Shader.SetGlobalColor(SkyTopId, Color.Lerp(p.SkyTop, q.SkyTop, blend));
            Shader.SetGlobalColor(SkyHorizonId, Color.Lerp(p.SkyHorizon, q.SkyHorizon, blend));
            Shader.SetGlobalColor(SkyBottomId, Color.Lerp(p.SkyBottom, q.SkyBottom, blend));
            Shader.SetGlobalColor(SkySunId, Color.Lerp(p.SunDisc, q.SunDisc, blend));
            Shader.SetGlobalVector(SkySunDirId, Vector3.Slerp(p.SunDiscDirection.normalized, q.SunDiscDirection.normalized, blend));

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
