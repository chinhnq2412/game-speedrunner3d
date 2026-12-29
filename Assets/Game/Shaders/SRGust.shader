// The wind made visible: white ribbons that run across the deck, and grains of snow that fly with them. One mesh for each fan column.
// UV0: x way along a ribbon from the fan to its end, 0 to 1; y a random number; z 0 for a ribbon, 1 for a grain.
// UV1, only for a grain: xy corner of its card in metres, z the way it flies along world X in metres, w how far it bobs up and down.
// The vertex colour tints (sRGB), its alpha is the opacity.
Shader "SR/Gust"
{
    Properties
    {
        _Blow("Strength, 0 calm, 1 a gust", Range(0, 1)) = 0
        _Clock("Seconds of the wind", Float) = 0
        _Pace("Runs of a ribbon or a grain in a second", Float) = 1.1
        _Still("Nothing runs: the ribbons only come and go", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SRUrp.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Clock;
                float _Pace;
                half _Blow;
                half _Still;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 colour : COLOR;
                float4 kind : TEXCOORD0;
                float4 card : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;
                float2 run : TEXCOORD2;         // way along the ribbon, and where its head is; the head of a grain lies far ahead
            };

            Varyings Vertex(Attributes input)
            {
                float run = frac(input.kind.y + _Pace * _Clock * (0.8 + 0.4 * frac(input.kind.y * 7.31)));
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                half4 colour = input.colour;
                float2 along = float2(input.kind.x, lerp(-0.1, 1.7, run));
                if (input.kind.z > 0.5)
                {
                    float3 middle = positionWS - float3(input.card.xy, 0.0);
                    middle.x += input.card.z * run;
                    middle.y += input.card.w * sin(6.2831853 * (run + input.kind.y));
                    float3 right = UNITY_MATRIX_I_V._m00_m10_m20;
                    float3 up = UNITY_MATRIX_I_V._m01_m11_m21;
                    positionWS = middle + right * input.card.x + up * input.card.y;
                    colour.a *= half(saturate(6.0 * run) * saturate(4.0 * (1.0 - run))) * (half(1.0) - _Still);
                    along = float2(0.0, 0.3);
                }

                Varyings output;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.colour = half4(SRToLinear(colour.rgb), colour.a * _Blow);
                output.run = lerp(along, float2(0.0, 0.3), float(_Still));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // The head of a run is sharp and its tail long. "Clear dangers" makes all of it denser.
                float behind = input.run.y - input.run.x;
                half seen = half(smoothstep(0.0, 0.06, behind) * (1.0 - smoothstep(0.35, 0.75, behind)));
                half alpha = saturate(input.colour.a * seen * (half(1.0) + half(0.6) * _SRClear));
                clip(alpha - 0.004);
                return half4(SRFog(input.colour.rgb, input.place.xyz, half(input.place.w)), alpha);
            }
            ENDHLSL
        }
    }
}
