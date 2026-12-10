// Pastel sky: vertical gradient plus a large soft sun (or moon) disc. Used as the skybox material.
// At runtime the day/night cycle drives it through global colours (_EC_Sky*) blended in by _EC_SkyBlend,
// so the material asset is never modified. With the blend at 0 (edit mode) the material colours show.
Shader "EndlessCrowd/GradientSky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.97, 0.56, 0.6, 1)
        _HorizonColor ("Horizon", Color) = (0.99, 0.67, 0.56, 1)
        _BottomColor ("Below Horizon", Color) = (0.9, 0.64, 0.69, 1)
        _SunColor ("Sun", Color) = (0.99, 0.91, 0.64, 1)
        _SunDir ("Sun Direction", Vector) = (0, 0.06, 1, 0)
        _SunSize ("Sun Angular Radius (rad)", Range(0.01, 0.4)) = 0.1
        _SunGlow ("Sun Glow", Range(0, 1)) = 0.45
        _GradientPower ("Gradient Power", Range(0.2, 3)) = 0.75
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _BottomColor;
                half4 _SunColor;
                float4 _SunDir;
                float _SunSize;
                float _SunGlow;
                float _GradientPower;
            CBUFFER_END

            // Day/night cycle globals (not material properties: set with Shader.SetGlobal*).
            half4 _EC_SkyTop;
            half4 _EC_SkyHorizon;
            half4 _EC_SkyBottom;
            half4 _EC_SkySun;
            float4 _EC_SkySunDir;
            float _EC_SkyBlend;
            float _EC_SkyGlow; // scales the sun/moon glow (1 = the material's own glow)

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 top = lerp(_TopColor.rgb, _EC_SkyTop.rgb, _EC_SkyBlend);
                half3 horizon = lerp(_HorizonColor.rgb, _EC_SkyHorizon.rgb, _EC_SkyBlend);
                half3 bottom = lerp(_BottomColor.rgb, _EC_SkyBottom.rgb, _EC_SkyBlend);
                half3 sun = lerp(_SunColor.rgb, _EC_SkySun.rgb, _EC_SkyBlend);
                float3 sunDir = lerp(_SunDir.xyz, _EC_SkySunDir.xyz, _EC_SkyBlend);

                float3 d = normalize(i.dir);
                float h = d.y;
                half3 col = h >= 0
                    ? lerp(horizon, top, saturate(pow(saturate(h * 2.4), _GradientPower)))
                    : lerp(horizon, bottom, saturate(-h * 8.0));

                float3 s = normalize(sunDir);
                float ang = acos(clamp(dot(d, s), -1.0, 1.0));
                float glow = pow(saturate(1.0 - ang / 0.8), 3.0) * _SunGlow * lerp(1.0, _EC_SkyGlow, _EC_SkyBlend);
                float disc = 1.0 - smoothstep(_SunSize - 0.004, _SunSize, ang);
                col = lerp(col, sun, saturate(glow));
                col = lerp(col, sun, disc);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
