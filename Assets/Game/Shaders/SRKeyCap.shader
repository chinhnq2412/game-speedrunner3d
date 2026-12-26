// The keys. One mesh for each piece of road; what a key shows now comes from a small texture with two texels for each key,
// read in the vertex stage. See UNITY_PLAN.md section 4.2 and DevTools/formats.md sections 2 to 4.
Shader "SR/KeyCap"
{
    Properties
    {
        [NoScaleOffset] _SRKeyState("State of the keys (written at run time)", 2D) = "black" {}
        [NoScaleOffset] _Legends("Legend atlas, distance field", 2D) = "black" {}
        [NoScaleOffset] _Noise("Snow noise", 2D) = "gray" {}
        _Amber("Amber", Color) = (1, 0.643, 0.071, 1)
        _Coral("Coral", Color) = (1, 0.31, 0.29, 1)
        _Aqua("Aqua", Color) = (0.122, 0.784, 0.89, 1)
        _Cream("Cream", Color) = (1, 0.957, 0.871, 1)
        _Ink("Ink", Color) = (0.133, 0.102, 0.333, 1)
        _Lit("Letter of a pressed key", Color) = (1, 0.878, 0.4, 1)
        _Snow("Snow", Color) = (0.953, 0.969, 1, 1)
        _Track("Track", Color) = (0.584, 0.569, 0.776, 1)
        _BankCell("Bank mark: cell, metres, range, end of the ink band", Vector) = (32, 2, 0.64, 0.3)
        _GoCell("Go mark: cell, metres, range", Vector) = (33, 2.2, 0.704, 0)
        _Picture("Pictures of 1 m fade between these distances; share of their colour that the key takes then: signs, white", Vector) = (13, 19, 0.6, 0.2)
        _Legend("Letters: metres of a cell, range, outline of pictures in metres, mip bias", Vector) = (1, 0.32, 0.08, -0.6)
        _NoiseScale("Snow noise: repeats in a metre on caps and in seams", Vector) = (0.4, 0.92, 0, 0)
        _Distant("Seams and rims fade into the road between these distances", Vector) = (24, 54, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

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
                half4 _Amber;
                half4 _Coral;
                half4 _Aqua;
                half4 _Cream;
                half4 _Ink;
                half4 _Lit;
                half4 _Snow;
                half4 _Track;
                float4 _BankCell;
                float4 _GoCell;
                float4 _Picture;
                float4 _Legend;
                float4 _NoiseScale;
                float4 _Distant;
            CBUFFER_END

            TEXTURE2D_FLOAT(_SRKeyState);
            TEXTURE2D(_Legends);
            SAMPLER(sampler_Legends);
            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 colour : COLOR;           // sRGB; alpha: distance to the outline, 1 = 2.55 m
                float4 key : TEXCOORD0;         // legend x and z in metres, slot, part (+8 middle detail, +16 flat strip)
                                                // flat seams of the middle detail: x, y and alpha are the colour of the far strip
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;       // linear colour, distance to the outline in metres
                half3 normal : TEXCOORD2;
                float2 legend : TEXCOORD3;
                nointerpolation half4 light : TEXCOORD4;    // amber, coral, path light, shoulder light
                nointerpolation half4 sign : TEXCOORD5;     // cell, colour of the legend, strength, dwell or cleared seam
                nointerpolation half part : TEXCOORD6;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float part = input.key.w;
                float far = part > 15.5 ? 2.0 : part > 7.5 ? 1.0 : 0.0;
                part -= far * 8.0;
                uint slot = (uint)(input.key.z + 0.5);
                uint2 texel = uint2((slot & 31u) * 2u, slot >> 5);
                half4 a = LOAD_TEXTURE2D(_SRKeyState, texel);
                half4 b = LOAD_TEXTURE2D(_SRKeyState, texel + uint2(1u, 0u));
                float3 positionOS = input.positionOS;
                if (part < 3.5)
                {
                    // The cap sinks straight down in the space of its chunk, so on the ramp it sinks into the slope.
                    positionOS.y -= far < 1.5 ? a.r * 0.1 : 0.0;
                }
                else
                {
                    // Alpha is 1 at the cap and 0 in the middle of the seam. The flat seams of the middle detail stay as they are:
                    // their alpha belongs to a colour.
                    positionOS.y = far > 0.5 ? positionOS.y : SRSeamHeight(positionOS.y, input.colour.a, b.a);
                }

                float3 positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.colour = half4(SRToLinear(input.colour.rgb), input.colour.a * half(2.55));
                // The normal stays as it is on level road. On the ramp of zone 3 a key would turn from the low sun and lose the
                // colour that the owner chose for it.
                output.normal = half3(input.normalOS);
                output.legend = input.key.xy;
                half shoulder = half(floor(a.a * 255.0 + 0.5));
                half rim = shoulder > half(127.5) ? (shoulder - half(128.0)) / half(127.0) : half(0.0);
                half path = shoulder > half(127.5) ? half(0.0) : shoulder / half(127.0);
                output.light = far > 1.5 ? half4(0.0, 0.0, 0.0, 0.0) : half4(a.g, a.b, path, rim);
                output.sign = half4(floor(b.r * 255.0 + 0.5) - 1.0, floor(b.g * 255.0 + 0.5), far > 1.5 ? 0.0 : b.b, b.a);
                output.part = half(part + far * 8.0);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 positionWS = input.place.xyz;
                half far = input.part > half(15.5) ? half(2.0) : input.part > half(7.5) ? half(1.0) : half(0.0);
                float away = distance(positionWS.xz, _SRRunner.xz);

                SRKeyState key;
                key.amber = input.light.x;
                key.coral = input.light.y;
                key.path = input.light.z;
                key.rim = input.light.w;
                key.glyph = input.sign.x;
                key.inkKind = input.sign.y;
                key.strength = input.sign.z;
                key.extra = input.sign.w;

                float3 normal = normalize(input.normal);
                SRKeyPoint p;
                p.colour = input.colour.rgb;
                p.part = input.part - far * half(8.0);
                p.edge = input.colour.a;
                // Differences from pixel to pixel in full precision: with halfs they turn into steps on a phone, and SPIR-V forbids them.
                p.pixel = half(max(fwidth(float(input.colour.a)), 0.002));
                bool isSeam = p.part > half(3.5);
                bool isFlatSeam = isSeam && far > half(0.5);
                p.grain = SRSnowGrain(TEXTURE2D_ARGS(_Noise, sampler_Noise), positionWS * (isSeam ? _NoiseScale.y : _NoiseScale.x), normal);
                p.strip = isFlatSeam ? SRToLinear(half3(input.legend, input.colour.a / half(2.55))) : p.colour;

                // A picture fades where its lines would break into blocks, a large one later, and the key takes a part of its colour.
                bool bank = abs(key.glyph - _BankCell.x) < 0.5;
                float4 cell = float4(key.glyph, _Legend.x, _Legend.y, 0.0);
                cell = bank ? _BankCell : cell;
                cell = abs(key.glyph - _GoCell.x) < 0.5 ? _GoCell : cell;
                p.picture = bank ? half(1.0) : half(1.0 - smoothstep(_Picture.x, _Picture.y, away / cell.y));
                p.tint = half2(_Picture.zw);
                float2 inCell = clamp(input.legend / cell.y + 0.5, 0.004, 0.996);
                float row = floor(cell.x / 8.0 + 0.01);
                float2 uv = (float2(cell.x - row * 8.0, row) + inCell) / 8.0;
                float legend = SAMPLE_TEXTURE2D_BIAS(_Legends, sampler_Legends, uv, _Legend.w).r;
                p.legend = half(legend);
                p.legendPixel = half(clamp(length(float2(ddx(legend), ddy(legend))), 0.004, 0.6));
                p.outline = half(_Legend.z / cell.z);
                p.letter = half(_SRLetter.x);
                p.shown = half(1.0 - smoothstep(_SRLetter.y, _SRLetter.z, away));
                p.distant = far > half(1.5) ? half(1.0) : half(smoothstep(_Distant.x, _Distant.y, away));
                p.band = bank ? half(_BankCell.w) : half(0.0);
                p.ring = half(frac(atan2(input.legend.x, input.legend.y) * 0.15915494 + 1.0));

                // Without a dish the middle detail knows no distance to the edge; thin snow would cover the whole top there.
                p.edge = far > half(0.5) && p.part > half(1.5) ? half(0.42) : p.edge;
                p.edge = isFlatSeam ? half(0.0) : p.edge;

                SRKeyPaint paint;
                paint.amber = _Amber.rgb;
                paint.coral = _Coral.rgb;
                paint.aqua = _Aqua.rgb;
                paint.cream = _Cream.rgb;
                paint.ink = _Ink.rgb;
                paint.lit = _Lit.rgb;
                paint.snow = _Snow.rgb;
                paint.track = _Track.rgb;

                SRSurface surface = SRKeySurface(paint, key, p);
                SRLight light = SRMainLight(positionWS);
                float3 toCamera = GetWorldSpaceNormalizeViewDir(positionWS);
                half3 colour = SRKeyLight(surface, light, normal, toCamera);
                return half4(SRFog(colour, positionWS, half(input.place.w)), 1.0);
            }
            ENDHLSL
        }
    }
}
