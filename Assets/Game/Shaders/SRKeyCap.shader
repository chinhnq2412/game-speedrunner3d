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
        _OnBelts("Keys of this part of the road lie on belts (written at run time)", Float) = 0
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
            #pragma multi_compile_vertex _ _MOVES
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
                float _OnBelts;
            CBUFFER_END

            TEXTURE2D_FLOAT(_SRKeyState);
            TEXTURE2D(_Legends);
            SAMPLER(sampler_Legends);
            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            #if defined(_MOVES)
            // Four for each block: first slot, the one behind the last, and the ways of the first two belts; metres by which the keys of the three
            // lanes stand beside their places, and the way of the third belt; along the world, where the block begins, where the slot of its
            // roller ends, and where the block ends; the height of the road where the block begins, and its rise for each metre. A way counts from
            // 0 to 25 m: after that the snow noise repeats.
            float4 _SRBelts[16];

            // Six keys in a row, two in each lane. The first and the last row dip under the comb where their key comes or goes, and end there: they
            // never reach into the slot or under the keys of the rest. No snow stands up through the lips and the combs, nor just before them.
            // Two zones have belts and count their slots alike: a block moves nothing that does not lie on it.
            float3 SROnBelt(float3 at, float slot, out float way)
            {
                way = 0.0;
                for (int i = 0; i < 4; i++)
                {
                    float4 range = _SRBelts[i * 4];
                    float4 rests = _SRBelts[i * 4 + 1];
                    float3 span = _SRBelts[i * 4 + 2].xyz;
                    float2 road = _SRBelts[i * 4 + 3].xy;
                    float within = slot - range.x;
                    if (within > -0.5 && slot < range.y - 0.5 && at.z > span.x - 2.0 && at.z < span.z + 2.0)
                    {
                        float row = floor(within / 6.0 + 0.01);
                        float lane = floor((within - row * 6.0) * 0.5 + 0.01);
                        float rest = lane < 0.5 ? rests.x : lane < 1.5 ? rests.y : rests.z;
                        bool last = slot > range.y - 6.5;
                        way = lane < 0.5 ? range.z : lane < 1.5 ? range.w : rests.w;
                        float place = at.z;
                        at.z += rest;
                        at.y -= 0.15 * max(row < 0.5 ? -rest : last ? rest : 0.0, 0.0);
                        at.z = row < 0.5 ? max(at.z, span.y + 0.1) : last ? min(at.z, span.z - 0.1) : at.z;
                        at.y += (at.z - place) * road.y;
                    }

                    bool covered = (at.z > span.x - 0.7 && at.z < span.x + 0.1) || (at.z > span.y && at.z < span.y + 1.7) || (at.z > span.z - 1.3 && at.z < span.z + 0.1);
                    at.y = covered ? min(at.y, road.x + (at.z - span.x) * road.y - 0.01) : at.y;
                }

                return at;
            }

            // A key of a road that falls away. It shakes, then tips over its own middle and drops for 1.2 s, each one a little otherwise. In the
            // last quarter it shrinks to nothing, for there is no cloud near enough to hide in.
            // own: way across and along the road from the middle of the key to the point, metres; fall: 1 to 63 it shakes, 64 to 255 it falls.
            float3 SRFalling(float3 positionOS, float2 own, float slot, float fall, inout float3 normalOS)
            {
                float dice = frac(slot * 0.618034) - 0.5;
                float seconds = max(fall - 64.0, 0.0) * (1.2 / 191.0);
                float turn = seconds * (dice * 5.0 + sign(dice) * 0.7);
                float size = saturate((1.2 - seconds) / 0.3);
                float s = sin(turn);
                float c = cos(turn);
                float high = positionOS.y + 0.15;
                positionOS.x += own.x * (size - 1.0);
                positionOS.z += (own.y * c - high * s) * size - own.y;
                positionOS.y = (high * c + own.y * s) * size - 0.15 - 4.9 * seconds * seconds;
                positionOS.y += fall < 63.5 ? sin(_SRSeconds * 56.0 + slot * 2.4) * 0.014 * (fall / 63.0) * (1.0 - _SRLetter.w) : 0.0;
                normalOS.yz = float2(normalOS.y * c + normalOS.z * s, normalOS.z * c - normalOS.y * s);
                return positionOS;
            }
            #endif

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 normalOS : NORMAL;       // w: way along the road from the middle of the key, 1 = 1.27 m, where the road falls away;
                                                // x of its flat seams: the way across, 1 = 1.62 m
                half4 colour : COLOR;           // sRGB; alpha: distance to the outline, 1 = 2.55 m
                float4 key : TEXCOORD0;         // legend x and z in metres, slot, part (0 to 5; +8 middle detail, +16 flat strip)
                                                // flat seams of the middle detail: x, y and alpha are the colour of the far strip
                                                // where the road falls away x is the way across from the middle of the key on all other parts
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;       // linear colour, distance to the outline in metres
                half3 normal : TEXCOORD2;
                float4 legend : TEXCOORD3;      // metres on the key; the way of its belt, which its snow has gone with it; metres from the runner
                nointerpolation half4 light : TEXCOORD4;    // amber, coral, path light, shoulder light
                nointerpolation half4 sign : TEXCOORD5;     // cell, colour of the legend, strength, dwell or cleared seam
                nointerpolation half2 part : TEXCOORD6;     // part, how near the fall of the key is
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

                // 8: the last byte is the fall; 16: the key comes back and has no coral.
                float ink = floor(b.g * 255.0 + 0.5);
                bool rises = ink > 15.5;
                ink -= rises ? 16.0 : 0.0;
                float fall = ink > 7.5 ? floor(b.a * 255.0 + 0.5) : 0.0;
                ink -= ink > 7.5 ? 8.0 : 0.0;
                half extra = fall > 0.5 ? half(0.0) : b.a;
                float3 positionOS = input.positionOS;
                if (part < 3.5)
                {
                    // The cap sinks straight down in the space of its chunk, so on the ramp it sinks into the slope.
                    positionOS.y -= far < 1.5 ? a.r * 0.1 : 0.0;
                }
                else if (part < 4.5)
                {
                    // Alpha is 1 at the cap and 0 in the middle of the seam. The flat seams of the middle detail stay as they are:
                    // their alpha belongs to a colour.
                    positionOS.y = far > 0.5 ? positionOS.y : SRSeamHeight(positionOS.y, input.colour.a, extra);
                }

                float3 normalOS = input.normalOS.xyz;
                #if defined(_MOVES)
                bool flatSeam = far > 0.5 && part > 3.5 && part < 4.5;
                float2 own = float2(flatSeam ? normalOS.x * 1.62 : input.key.x, input.normalOS.w * 1.27);
                normalOS.x = flatSeam ? 0.0 : normalOS.x;
                positionOS = fall > 0.5 ? SRFalling(positionOS, own, input.key.z, fall, normalOS) : positionOS;
                #endif
                float3 positionWS = TransformObjectToWorld(positionOS);
                float way = 0.0;
                #if defined(_MOVES)
                positionWS = _OnBelts > 0.5 ? SROnBelt(positionWS, input.key.z, way) : positionWS;
                #endif
                output.positionCS = TransformWorldToHClip(positionWS);
                #if defined(_MOVES)
                // What has fallen stays out of the picture.
                output.positionCS = fall > 254.5 ? float4(0.0, 0.0, -2.0, 1.0) : output.positionCS;
                #endif
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.colour = half4(SRToLinear(input.colour.rgb), input.colour.a * half(2.55));
                // The normal stays as it is on level road. On the ramp of zone 3 a key would turn from the low sun and lose the
                // colour that the owner chose for it.
                output.normal = half3(normalOS);
                // Straight across a triangle: what fades with the distance begins 12 m away, where a key is small against it.
                output.legend = float4(input.key.xy, way, distance(positionWS.xz, _SRRunner.xz));
                half shoulder = half(floor(a.a * 255.0 + 0.5));
                half rim = shoulder > half(127.5) ? (shoulder - half(128.0)) / half(127.0) : half(0.0);
                half path = shoulder > half(127.5) ? half(0.0) : shoulder / half(127.0);
                output.light = far > 1.5 ? half4(0.0, 0.0, 0.0, 0.0) : half4(a.g, a.b, path, rim);
                output.sign = half4(floor(b.r * 255.0 + 0.5) - 1.0, ink, far > 1.5 ? 0.0 : b.b, extra);
                output.part = half2(part + far * 8.0, rises ? 0.0 : saturate(fall / 63.0));
                #if defined(_MOVES)
                // A white chevron is the sign of a belt that runs back. Upside down it would look like a tick, which says "go" on the lamps, so
                // the key shows the arrow to the left, cell 29, turned towards the runner.
                bool back = abs(output.sign.x - 26.0) < 0.5 && abs(output.sign.y - 1.0) < 0.5 && part < 3.5;
                output.sign.x = back ? half(29.0) : output.sign.x;
                output.legend.xy = back ? output.legend.yx : output.legend.xy;
                #endif
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 positionWS = input.place.xyz;
                half far = input.part.x > half(15.5) ? half(2.0) : input.part.x > half(7.5) ? half(1.0) : half(0.0);
                float away = input.legend.w;

                SRKeyState key;
                key.amber = input.light.x;
                key.coral = input.light.y;
                key.path = input.light.z;
                key.rim = input.light.w;
                key.glyph = input.sign.x;
                key.inkKind = input.sign.y;
                key.strength = input.sign.z;
                key.extra = input.sign.w;
                key.falls = input.part.y;

                float3 normal = normalize(input.normal);
                SRKeyPoint p;
                p.colour = input.colour.rgb;
                p.part = input.part.x - far * half(8.0);
                p.edge = input.colour.a;
                // Differences from pixel to pixel in full precision: with halfs they turn into steps on a phone, and SPIR-V forbids them.
                p.pixel = half(max(fwidth(float(input.colour.a)), 0.002));
                bool isSeam = p.part > half(3.5) && p.part < half(4.5);
                bool isFlatSeam = isSeam && far > half(0.5);
                p.strip = isFlatSeam ? SRToLinear(half3(input.legend.xy, input.colour.a / half(2.55))) : p.colour;

                // Without a dish the middle detail knows no distance to the edge; thin snow would cover the whole top there.
                p.edge = far > half(0.5) && p.part > half(1.5) && p.part < half(4.5) ? half(0.42) : p.edge;
                p.edge = isFlatSeam ? half(0.0) : p.edge;

                // Snow lies in the seams and on the outer 0.39 m of a cap: see SRKeySnow. Everywhere else the noise is read at one and the same
                // point, for one texel costs a phone much less than a slanting footprint. The same goes for the letters below. Four pixels are read
                // together: if one of them has snow, all of them take the real point, or its noise would come from the coarsest picture.
                bool hasSnow = isSeam || (p.part > half(0.5) && p.part < half(1.5)) ||
                    (p.part > half(1.5) && p.part < half(3.5) && far < half(0.5) && p.edge - p.pixel < half(0.41));
                float3 grainAt = (positionWS - float3(0.0, 0.0, input.legend.z)) * (isSeam ? _NoiseScale.y : _NoiseScale.x);
                p.grain = SRSnowGrain(TEXTURE2D_ARGS(_Noise, sampler_Noise), hasSnow ? grainAt : float3(0.0, 0.0, 0.0), normal);

                // A picture fades where its lines would break into blocks, a large one later, and the key takes a part of its colour.
                bool bank = abs(key.glyph - _BankCell.x) < 0.5;
                float4 cell = float4(key.glyph, _Legend.x, _Legend.y, 0.0);
                cell = bank ? _BankCell : cell;
                cell = abs(key.glyph - _GoCell.x) < 0.5 ? _GoCell : cell;
                p.picture = bank ? half(1.0) : half(1.0 - smoothstep(_Picture.x, _Picture.y, away / cell.y));
                p.tint = half2(_Picture.zw);
                p.letter = half(_SRLetter.x);
                p.shown = half(1.0 - smoothstep(_SRLetter.y, _SRLetter.z, away));
                bool isWritten = p.part > half(1.5) && p.part < half(3.5) && key.glyph > half(-0.5) && key.strength > half(0.0) &&
                    (key.inkKind < half(0.5) ? p.shown : p.picture) > half(0.0);
                float2 inCell = clamp(input.legend.xy / cell.y + 0.5, 0.004, 0.996);
                float row = floor(cell.x / 8.0 + 0.01);
                float2 uv = isWritten ? (float2(cell.x - row * 8.0, row) + inCell) / 8.0 : float2(0.0, 0.0);
                float legend = SAMPLE_TEXTURE2D_BIAS(_Legends, sampler_Legends, uv, _Legend.w).r;
                p.legend = half(legend);
                p.legendPixel = half(clamp(length(float2(ddx(legend), ddy(legend))), 0.004, 0.6));
                p.outline = half(_Legend.z / cell.z);
                p.distant = far > half(1.5) ? half(1.0) : half(smoothstep(_Distant.x, _Distant.y, away));
                p.band = bank ? half(_BankCell.w) : half(0.0);
                p.middle = input.legend.xy;

                SRKeyPaint paint;
                paint.amber = _Amber.rgb;
                paint.coral = _Coral.rgb;
                paint.aqua = _Aqua.rgb;
                paint.cream = _Cream.rgb;
                paint.ink = _Ink.rgb;
                paint.lit = _Lit.rgb;
                paint.snow = _Snow.rgb;
                paint.track = _Track.rgb;
                paint.clear = _SRClear;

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
