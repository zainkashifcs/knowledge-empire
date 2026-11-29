// The sea and the river: two layers of grain noise drifting in different directions over world XZ,
// stepped into a few flat bands for the pixel look. Slightly see-through, so the sandy shallows under
// the surface read lighter than the deep. _Speed 0 holds it still (Reduce motion).
Shader "KnowledgeEmpire/Terrain Water"
{
    Properties
    {
        _Noise ("Grain noise", 2D) = "gray" {}
        _Deep ("Deep colour", Color) = (0.13, 0.33, 0.5, 0.82)
        _Light ("Light colour", Color) = (0.45, 0.7, 0.82, 0.82)
        _Speed ("Drift speed", Float) = 0.04
        _Scale ("Noise per world unit", Float) = 0.18
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-40" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                float4 _Noise_ST;
                half4 _Deep;
                half4 _Light;
                float _Speed;
                float _Scale;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 world : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(ws);
                output.world = ws.xz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.world * _Scale;
                float t = _Time.y * _Speed;
                half a = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv + float2(t, t * 0.4)).r;
                half b = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * 1.7 + float2(-t * 0.7, t)).r;
                half v = floor(saturate((a + b) * 0.5 * 1.6 - 0.3) * 4) / 4;
                return lerp(_Deep, _Light, v);
            }
            ENDHLSL
        }
    }
}
