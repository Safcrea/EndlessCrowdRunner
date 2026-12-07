// White outline around the parts of the player's coin that a chaser's body hides (like seeing a player's outline
// through a wall). Nothing is filled in: the chasers stay solid and only the coin's edge shows through them.
//  1. Mask: the coin's whole screen silhouette marks stencil bit 8 (no colour, no depth test).
//  2. Outline: the silhouette grown by a few pixels around the coin's centre draws white only where
//     stencil bit 8 is clear (outside the coin) AND bit 4 is set (a chaser pixel, written by ChaserLit)
//     AND that chaser is in front of the coin (ZTest Greater).
// URP draws SRPDefaultUnlit before UniversalForward for the same object, which gives the pass order.
Shader "EndlessCrowd/CoinOccludedOutline"
{
    Properties
    {
        _OutlineColor ("Outline", Color) = (1, 1, 1, 1)
        _OutlineWidth ("Outline Width (pixels at 1920 tall)", Range(1, 16)) = 6
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+60" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; };
        ENDHLSL

        Pass
        {
            Name "CoinMask"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Always
            ZWrite Off
            ColorMask 0
            Cull Off
            Stencil { Ref 8 WriteMask 8 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "OccludedOutline"
            Tags { "LightMode" = "UniversalForward" }
            ZTest Greater
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 4 ReadMask 12 Comp Equal }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            // Grows the silhouette by a constant number of pixels, outward from the coin's centre on screen
            // (the coin is convex, so this traces an even ring; face normals of the faceted mesh would tear).
            Varyings vert(Attributes v)
            {
                Varyings o;
                float4 positionCS = TransformObjectToHClip(v.positionOS.xyz);
                float4 centerCS = TransformObjectToHClip(float3(0, 0, 0));
                float2 pixels = _ScaledScreenParams.xy * 0.5;
                float2 p = positionCS.xy / positionCS.w * pixels;
                float2 c = centerCS.xy / centerCS.w * pixels;
                float2 d = p - c;
                float len = max(length(d), 1e-3);
                float grow = _OutlineWidth * _ScaledScreenParams.y / 1920.0;
                p = c + d * ((len + grow) / len);
                positionCS.xy = p / pixels * positionCS.w;
                o.positionCS = positionCS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return _OutlineColor; }
            ENDHLSL
        }
    }
    Fallback Off
}
