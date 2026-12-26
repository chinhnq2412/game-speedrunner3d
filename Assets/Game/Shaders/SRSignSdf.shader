// Letters, figures and emblems on gates, plates and boards, from the same distance field atlas as the keys. The mesh carries
// the UV of its cell in UV0; the vertex colour (sRGB) tints the picture. Lies flat on its board without flickering.
Shader "SR/SignSdf"
{
    Properties
    {
        [NoScaleOffset] _Legends("Legend atlas, distance field", 2D) = "black" {}
        _Ink("Picture", Color) = (1, 0.957, 0.871, 1)
        _Outline("Outline", Color) = (0.133, 0.102, 0.333, 1)
        _Width("Width of the outline in values of the field, 0 none", Range(0, 0.45)) = 0
        _Bias("Mip bias", Range(-2, 0)) = -0.6
        _Lit("Share of the light", Range(0, 1)) = 0.8
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+20" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SRUrp.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Ink;
                half4 _Outline;
                half _Width;
                half _Bias;
                half _Lit;
            CBUFFER_END

            TEXTURE2D(_Legends);
            SAMPLER(sampler_Legends);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 colour : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.colour = half4(SRToLinear(input.colour.rgb), input.colour.a);
                output.normal = half3(TransformObjectToWorldNormal(input.normalOS));
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 positionWS = input.place.xyz;
                // Differences from pixel to pixel in full precision: with halfs they turn into steps on a phone, and SPIR-V forbids them.
                float distance = SAMPLE_TEXTURE2D_BIAS(_Legends, sampler_Legends, input.uv, _Bias).r;
                half pixel = half(clamp(length(float2(ddx(distance), ddy(distance))), 0.004, 0.6));
                half value = half(distance);
                half fill = SRInside(value, half(0.5), pixel);
                half border = SRInside(value, half(0.5) - _Width, pixel);
                half3 colour = lerp(_Outline.rgb, _Ink.rgb * input.colour.rgb, fill);
                half cover = lerp(fill, border, step(half(0.001), _Width)) * input.colour.a;
                clip(cover - 0.004);
                half3 lit = colour * SRDiffuse(SRMainLight(positionWS), normalize(input.normal));
                colour = lerp(colour, lit, _Lit);
                return half4(SRFog(colour, positionWS, half(input.place.w)), cover);
            }
            ENDHLSL
        }
    }
}
