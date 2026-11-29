// The world-wide fog: unexplored land drawn as an old map. One plane over the whole world reads a small
// mask (one texel per hex cell, R = how far the land is revealed, 0 to 1), blurred with a few taps so the
// edges are soft. Where it is still hidden it shows parchment, faint ink (hex outlines and glyphs) and a
// slow drifting grain; at the reveal boundary a noisy threshold leaves a thin scorched edge.
Shader "KnowledgeEmpire/Parchment Fog"
{
    Properties
    {
        _Mask ("Reveal mask (one texel per cell)", 2D) = "black" {}
        _MaskST ("Plane UV to mask UV (scale xy, offset zw)", Vector) = (1, 1, 0, 0)
        _Ink ("Ink drawing (alpha)", 2D) = "black" {}
        _Noise ("Grain noise", 2D) = "gray" {}
        _Paper ("Parchment", Color) = (0.86, 0.78, 0.6, 1)
        _InkColor ("Ink", Color) = (0.33, 0.24, 0.15, 1)
        _Scorch ("Scorched edge", Color) = (0.25, 0.12, 0.04, 1)
        _GrainSpeed ("Grain drift speed", Float) = 0.015
        _NoiseScale ("Grain scale (per plane UV)", Float) = 9
        _TexelSize ("Mask texel size (xy)", Vector) = (0.01, 0.01, 0, 0)
        _PlaneRect ("Plane world rect (min x, min z, size x, size z)", Vector) = (0, 0, 1, 1)
        _GroundY ("Height the mask and ink are projected to", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            TEXTURE2D(_Ink); SAMPLER(sampler_Ink);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                float4 _MaskST;
                float4 _Mask_ST;
                float4 _Ink_ST;
                float4 _Noise_ST;
                half4 _Paper;
                half4 _InkColor;
                half4 _Scorch;
                float _GrainSpeed;
                float _NoiseScale;
                float4 _TexelSize;
                float4 _PlaneRect;
                float _GroundY;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                return output;
            }

            // Bilinear taps around the cell: soft edges with no hard texel squares.
            half Reveal(float2 maskUV)
            {
                float2 t = _TexelSize.xy;
                half sum = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, maskUV).r * 4;
                sum += SAMPLE_TEXTURE2D(_Mask, sampler_Mask, maskUV + float2(t.x, 0)).r;
                sum += SAMPLE_TEXTURE2D(_Mask, sampler_Mask, maskUV - float2(t.x, 0)).r;
                sum += SAMPLE_TEXTURE2D(_Mask, sampler_Mask, maskUV + float2(0, t.y)).r;
                sum += SAMPLE_TEXTURE2D(_Mask, sampler_Mask, maskUV - float2(0, t.y)).r;
                sum += SAMPLE_TEXTURE2D(_Mask, sampler_Mask, maskUV + t * 0.7).r;
                sum += SAMPLE_TEXTURE2D(_Mask, sampler_Mask, maskUV - t * 0.7).r;
                return sum / 10;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Follow the view ray down to the land, so the reveal and the ink sit over the cells they belong to.
                float3 ray = input.positionWS - _WorldSpaceCameraPos;
                float3 ground = input.positionWS + ray * ((_GroundY - input.positionWS.y) / min(ray.y, -1e-4));
                float2 uv = (ground.xz - _PlaneRect.xy) / _PlaneRect.zw;
                float2 maskUV = uv * _MaskST.xy + _MaskST.zw;
                half reveal = Reveal(maskUV);
                float2 grainUV = input.uv * _NoiseScale + float2(_Time.y * _GrainSpeed, _Time.y * _GrainSpeed * 0.6);
                half grain = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, grainUV).r;
                half coarse = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, input.uv * (_NoiseScale * 0.23)).r;
                // A noisy threshold breaks the boundary; the band just inside it is the scorched edge.
                half hidden = (1 - reveal) + (coarse - 0.5) * 0.45;
                half alpha = smoothstep(0.42, 0.52, hidden);
                half edge = smoothstep(0.38, 0.47, hidden) * (1 - smoothstep(0.5, 0.62, hidden));
                half ink = SAMPLE_TEXTURE2D(_Ink, sampler_Ink, uv).a;
                half3 paper = _Paper.rgb * (0.9 + 0.2 * grain) * (0.94 + 0.12 * coarse);
                half3 inked = lerp(paper, _InkColor.rgb, ink * 0.75);
                half3 colour = lerp(inked, _Scorch.rgb, edge * 0.85);
                // G marks fogged tiles: plain opaque parchment there, never a soft or scorched edge.
                half cap = smoothstep(0.55, 0.7, SAMPLE_TEXTURE2D(_Mask, sampler_Mask, maskUV).g);
                colour = lerp(colour, inked, cap);
                return half4(colour, saturate(max(max(alpha, edge * 0.9), cap)));
            }
            ENDHLSL
        }
    }
}
