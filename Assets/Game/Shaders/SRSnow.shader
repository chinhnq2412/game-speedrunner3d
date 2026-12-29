// Open snow, snow between and beside the keys, and the painted sides of the decks. Vertex colours are sRGB; alpha 1 is snow.
Shader "SR/Snow"
{
    Properties
    {
        [NoScaleOffset] _Noise("Snow noise", 2D) = "gray" {}
        _Fine("Fine grain: repeats in a metre", Float) = 0.45
        _Wide("Wide waves: repeats in a metre", Float) = 0.055
        _GrainFade("Fine grain fades between these distances", Vector) = (8, 32, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SRUrp.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Fine;
                float _Wide;
                float4 _GrainFade;
            CBUFFER_END

            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 normalOS : NORMAL;       // the fourth value is 1 on loose snow
                half4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;
                half4 normal : TEXCOORD2;       // normal, loose snow
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.colour = half4(SRToLinear(input.colour.rgb), input.colour.a);
                output.normal = half4(TransformObjectToWorldNormal(input.normalOS.xyz), saturate(input.normalOS.w));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 positionWS = input.place.xyz;
                float3 normal = normalize(input.normal.xyz);
                float loose = input.normal.w;
                float3 toCamera = _WorldSpaceCameraPos - positionWS;
                half near = half(1.0 - smoothstep(_GrainFade.x, _GrainFade.y, length(toCamera)));

                // From afar the fine grain counts for nothing: there it is read at one and the same point, see SRKeyCap.shader.
                float3 grainAt = near + loose > 0.0 ? positionWS * lerp(_Fine, 2.4, loose) : float3(0.0, 0.0, 0.0);
                half4 grain = SRSnowGrain(TEXTURE2D_ARGS(_Noise, sampler_Noise), grainAt, normal);
                half4 wide = SRSnowGrain(TEXTURE2D_ARGS(_Noise, sampler_Noise), positionWS * lerp(_Wide, 0.95, loose) + 0.37, normal);
                half3 colour = SRSnowGround(input.colour.rgb, input.colour.a, grain, wide, near, half(loose), SRMainLight(positionWS), normal);
                return half4(SRFog(colour, positionWS, half(input.place.w)), 1.0);
            }
            ENDHLSL
        }
    }
}
