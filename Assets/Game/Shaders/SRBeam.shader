// A beam of light in the air: the one over the lit Crown. It adds light to what lies behind it, and takes a little of that away, or gold over a
// dark violet sky would turn grey. It is strongest where the eye looks through the most of it, so its sides are soft. The opacity of the vertex
// colour tells how much light is left at a height; the normals point away from the axis.
Shader "SR/Beam"
{
    Properties
    {
        _Colour("Light", Color) = (1, 0.788, 0.235, 1)
        _Strength("Light for each part of the opacity", Range(0, 4)) = 2
        _Cover("Share of the background that it hides, for each part of the opacity", Range(0, 4)) = 3
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+50" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SRUrp.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Colour;
                half _Strength;
                half _Cover;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 beam : TEXCOORD1;         // normal, opacity
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.beam = half4(TransformObjectToWorldNormal(input.normalOS), input.colour.a);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 positionWS = input.place.xyz;
                half through = saturate(half(dot(normalize(float3(input.beam.xyz)), GetWorldSpaceNormalizeViewDir(positionWS))));
                half share = input.beam.w * through;

                // Fog takes light away and adds none of its own: it lies in the background already.
                half fog = half(input.place.w);
                half3 none = SRFog(half3(0.0, 0.0, 0.0), positionWS, fog);
                half3 light = SRFog(_Colour.rgb, positionWS, fog) - none;
                half clear = (SRFog(half3(1.0, 1.0, 1.0), positionWS, fog) - none).g;
                return half4(max(light, half(0.0)) * (_Strength * share), saturate(_Cover * share * clear));
            }
            ENDHLSL
        }
    }
}
