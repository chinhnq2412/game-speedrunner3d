// Puffs of loose snow on cards that face the camera. The torn lump on a card is lit like a body, so a puff has a bright and a
// blue side. UV0: xy 0 to 1 on the card, z a random number, w age from 0 to 1, or -1 to -2 for a firm
// lump that flies with its crumbs, or -3 to -4 for a streak of powder. The vertex colour tints (sRGB) and its alpha is the opacity. With _Shape 0 the card shows _BaseMap instead, for small pictures.
Shader "SR/Particle"
{
    Properties
    {
        [Enum(Picture, 0, Puff, 1)] _Shape("Shape", Float) = 1
        [NoScaleOffset] _BaseMap("Picture", 2D) = "white" {}
        [NoScaleOffset] _Noise("Snow noise", 2D) = "gray" {}
        _Shade("Colour of the shaded side", Color) = (0.79, 0.8, 0.96, 1)
        _Lit("Share of the light", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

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
                half4 _Shade;
                half _Shape;
                half _Lit;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 colour : COLOR;
                float4 card : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;
                float4 card : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.colour = half4(SRToLinear(input.colour.rgb), input.colour.a);
                output.card = input.card;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 positionWS = input.place.xyz;
                half4 colour = input.colour;
                float3 normal = float3(0.0, 1.0, 0.0);
                if (_Shape > half(0.5))
                {
                    float2 at = input.card.xy * 2.0 - 1.0;
                    float2 shift = float2(frac(input.card.z * 7.31), frac(input.card.z * 3.17));
                    half4 grain = SRGrain(SAMPLE_TEXTURE2D(_Noise, sampler_Noise, input.card.xy * 0.30 + shift));
                    half4 fine = SRGrain(SAMPLE_TEXTURE2D(_Noise, sampler_Noise, input.card.xy * 0.85 + shift.yx));
                    // Every puff lies differently: the lumps turn with the random number, the light does not.
                    float turn = input.card.z * 6.2831853;
                    float2x2 spin = float2x2(cos(turn), -sin(turn), sin(turn), cos(turn));
                    SRPuff puff;
                    if (input.card.w < -2.5)
                    {
                        // The noise is read along the threads of the fan, so they run together at the heel.
                        float2 thread = float2(at.x / (0.30 + 0.70 * input.card.y), input.card.y);
                        half4 threads = SRGrain(SAMPLE_TEXTURE2D(_Noise, sampler_Noise, thread * float2(0.75, 0.03) + shift));
                        half4 single = SRGrain(SAMPLE_TEXTURE2D(_Noise, sampler_Noise, thread * float2(1.7, 0.06) + shift.yx));
                        puff = SRStreakShape(float2(at.x, input.card.y), threads, single, half(saturate(-3.0 - input.card.w)), input.card.z);
                    }
                    else if (input.card.w < -0.5)
                    {
                        puff = SRCrumbShape(mul(spin, at), grain, fine, half(saturate(-1.0 - input.card.w)), input.card.z);
                        puff.normal.xy = mul(puff.normal.xy, spin);
                    }
                    else
                    {
                        puff = SRPuffShape(mul(spin, at), grain, fine, half(saturate(input.card.w)), input.card.z);
                        puff.normal.xy = mul(puff.normal.xy, spin);
                    }

                    colour.a *= puff.cover;
                    colour.rgb *= lerp(_Shade.rgb, half3(1.0, 1.0, 1.0), puff.deep);
                    normal = normalize(mul((float3x3)UNITY_MATRIX_I_V, puff.normal));
                }
                else
                {
                    colour *= SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.card.xy);
                }

                clip(colour.a - 0.004);
                Light sun = GetMainLight();
                SRLight light;
                light.direction = sun.direction;
                light.sun = sun.color;
                light.shadow = half(1.0);
                light.up = half3(unity_AmbientSky.rgb);
                light.side = half3(unity_AmbientEquator.rgb);
                light.down = half3(unity_AmbientGround.rgb);
                half3 lit = colour.rgb * SRPuffLight(light, normal, _Shade.rgb);
                colour.rgb = lerp(colour.rgb, lit, _Lit);
                return half4(SRFog(colour.rgb, positionWS, half(input.place.w)), colour.a);
            }
            ENDHLSL
        }
    }
}
