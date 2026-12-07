Shader "EndlessCrowd/Canyon Terrain"
{
    Properties
    {
        [MainTexture] _BaseMap("Meadow", 2D) = "white" {}
        [MainColor] _BaseColor("Terracotta", Color) = (1, 1, 1, 1)
        [HideInInspector] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex LitPassVertexSimple
            #pragma fragment CanyonFragment
            #pragma shader_feature_local_fragment _CANYON_SOLID
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitForwardPass.hlsl"

            half4 CanyonFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surface = (SurfaceData)0;
                #if defined(_CANYON_SOLID)
                    surface.albedo = _BaseColor.rgb;
                #else
                    // The terrain tile's second UV coordinate spans the existing 40 m chunk.
                    float strip = (input.uv.y - _BaseMap_ST.w) / _BaseMap_ST.y;
                    half3 grass = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                    surface.albedo = lerp(grass, _BaseColor.rgb, smoothstep(0.0, 1.0, strip));
                #endif
                surface.normalTS = half3(0, 0, 1);
                surface.alpha = surface.occlusion = 1;

                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                InitializeBakedGIData(input, data);
                half4 color = UniversalFragmentBlinnPhong(data, surface);
                color.rgb = MixFog(color.rgb, data.fogCoord);
                return color;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Simple Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Simple Lit/DepthNormals"
    }
}
