Shader "Hidden/Custom/ScreenDistortHDRP"
{
    Properties
    {
        _DistortTex ("Distortion (RG) + Mask (RGB)", 2D) = "gray" {}
        _Strength  ("Strength", Range(0,0.1)) = 0.02
        _TilingOffset ("Tiling (xy) Offset (zw)", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags{ "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "FullscreenDistort"
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            // Fullscreen helpers (triangle + UVs)
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            // Source = camera color buffer (we'll bind it from C#)
            TEXTURE2D_X(_SourceTex);
            SAMPLER(sampler_SourceTex);

            TEXTURE2D(_DistortTex);
            SAMPLER(sampler_DistortTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _TilingOffset;  // xy = tiling, zw = offset
                float  _Strength;
            CBUFFER_END

            // Blit.hlsl provides:
            // struct Varyings { float4 positionCS : SV_POSITION; float2 texcoord : TEXCOORD0; };

            half4 Frag(Varyings i) : SV_Target
            {
                // Fullscreen UV
                float2 uv = GetFullScreenTriangleTexCoord(i.texcoord);
                float2 muv = uv * _TilingOffset.xy + _TilingOffset.zw;

                // Distortion texture:
                //   RG = direction (encoded -1..1), use if present
                //   Luminance = mask (white=distort, black=ignore)
                float4 d = SAMPLE_TEXTURE2D(_DistortTex, sampler_DistortTex, muv);
                float2 dir = d.rg * 2.0 - 1.0;                         // direction from RG
                float  mask = saturate(dot(d.rgb, float3(0.299,0.587,0.114))); // treat white as “more distortion”

                float2 offset = dir * (_Strength * mask);

                // Sample camera color at offset UV
                half4 col = SAMPLE_TEXTURE2D_X(_SourceTex, sampler_SourceTex, uv + offset);

                // Alpha = mask so you can stack or debug if needed
                return half4(col.rgb, mask);
            }
            ENDHLSL
        }
    }
}
