// The sky: zenith, horizon and the haze below, blended by the view direction only. It is the gradient sky of the kit with one more
// number: how high above the horizon the colour of the upper sky is reached. The road looks down on the world, so a picture of a
// run shows only the lowest ten degrees of the sky; a golden hour has to turn blue within them. At night a moon stands in it, and stars.
Shader "SR/Sky"
{
    Properties
    {
        _Zenith("Upper sky", Color) = (0.25, 0.55, 0.93, 1)
        _Horizon("Horizon", Color) = (0.78, 0.91, 1, 1)
        _Below("Below", Color) = (0.47, 0.74, 0.96, 1)
        _Reach("Sine of the height at which the upper sky is reached", Range(0.1, 1)) = 1
        _SkyPower("Sky falloff", Range(0.2, 3)) = 0.7
        _BelowPower("Below falloff", Range(0.2, 3)) = 0.8
        _Moon("Direction of the moon; w: how much of it is seen", Vector) = (0, 0.2, 1, 0)
        _MoonColour("Moon", Color) = (0.93, 0.95, 1, 1)
        _MoonHalf("Half its width in degrees", Range(0.2, 6)) = 1.9
        _Stars("How much of the stars is seen", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" }

        Pass
        {
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
                half4 _Below;
                float _Reach;
                half _SkyPower;
                half _BelowPower;
                float4 _Moon;
                half4 _MoonColour;
                float _MoonHalf;
                half _Stars;
            CBUFFER_END

            // The stars are soft balls, one at a chance place in every cell of a grid of cubes: the sky is a sphere through that grid and shows
            // where it cuts them. A ball that is hardly cut is faint and not small, so none is ever thinner than a pixel, and none flickers
            // while the camera turns. They hang on the direction alone: nothing moves with the road. No texture, one chance number a pixel.
            #define SR_STAR_GRID 30.0
            #define SR_STAR_HALF 0.105

            float3 SRStarAt(float3 cell)
            {
                float3 p = frac(cell * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            half SRStars(float3 direction, float height)
            {
                float3 at = direction * SR_STAR_GRID;
                float3 cell = floor(at);
                float3 away = at - cell - lerp(SR_STAR_HALF, 1.0 - SR_STAR_HALF, SRStarAt(cell));
                half seen = half(saturate(1.0 - dot(away, away) / (SR_STAR_HALF * SR_STAR_HALF)));
                return seen * seen * half(smoothstep(0.05, 0.22, height));
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float height = direction.y;
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, half(pow(saturate(height / _Reach), _SkyPower)));
                half3 haze = lerp(_Horizon.rgb, _Below.rgb, half(pow(saturate(-height), _BelowPower)));

                // Away from the middle of the moon in half widths of it. Full precision: the cosine of two degrees is 0.9994.
                float away = length(direction - _Moon.xyz) / radians(_MoonHalf);
                half glow = half(saturate(1.0 - away / 7.0));
                half moon = half(1.0 - smoothstep(0.96, 1.04, away)) + 0.22 * glow * glow;
                if (_Stars > half(0.0))
                {
                    // Twice their light: the middle of a star is white, its edge stays soft.
                    sky = lerp(sky, _MoonColour.rgb, saturate(half(2.0) * SRStars(direction, height)) * _Stars);
                }

                sky = lerp(sky, _MoonColour.rgb, saturate(moon) * half(_Moon.w));
                return half4(height >= 0.0 ? sky : haze, 1.0);
            }
            ENDHLSL
        }
    }
}
