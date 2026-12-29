// The face of a timing lamp. All lamps of a zone lie in one mesh and share one material; each may say something of its own. A lamp says the same in every zone:
// aqua with a tick: go now; amber with an hourglass: open, but too late to start; coral with a cross: the danger acts, and in its last half
// second an aqua ring fills round the lamp. The picture tells it without the colour. UV0.xy: 0 to 1 over the square around the face; UV0.z: number of the lamp.
// Over the belts it says which one helps: aqua with a double chevron now, amber next. UV0.w: 1 for a line of light that says the same.
Shader "SR/Lamp"
{
    Properties
    {
        [NoScaleOffset] _Legends("Legend atlas, distance field", 2D) = "black" {}
        _Go("Go now", Color) = (0.2, 0.85, 0.88, 1)
        _Late("Too late", Color) = (1, 0.65, 0.12, 1)
        _Stop("The danger acts", Color) = (1, 0.31, 0.29, 1)
        _Dark("Lamp without light", Color) = (0.2, 0.17, 0.42, 1)
        _Ink("Rim", Color) = (0.133, 0.102, 0.333, 1)
        _Sign("Picture", Color) = (1, 1, 1, 1)
        _Cells("Cells of tick, hourglass, cross and double chevron, -1 for none", Vector) = (-1, -1, -1, -1)
        _Says("Lamps 0 to 3: 0 dark, 1 go, 2 too late, 3 the danger acts, 4 this belt helps, 5 this one next, plus how full the ring is, below 1", Vector) = (0, 0, 0, 0)
        _SaysToo("Lamps 4 to 7", Vector) = (0, 0, 0, 0)
        _SaysLast("Lamps 8 to 11", Vector) = (0, 0, 0, 0)
        _Light("Strength of the light", Range(0, 2)) = 1.15
        _Bias("Mip bias", Range(-2, 0)) = -0.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SRUrp.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Go;
                half4 _Late;
                half4 _Stop;
                half4 _Dark;
                half4 _Ink;
                half4 _Sign;
                float4 _Cells;
                float4 _Says;
                float4 _SaysToo;
                float4 _SaysLast;
                half _Light;
                half _Bias;
            CBUFFER_END

            TEXTURE2D(_Legends);
            SAMPLER(sampler_Legends);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                float2 uv : TEXCOORD1;
                nointerpolation float3 says : TEXCOORD2;       // the sign, how full the ring is, 1 for a line
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.uv = input.uv.xy;
                uint lamp = min((uint)(input.uv.z + 0.5), 11u);
                float said = lamp < 4u ? _Says[lamp] : lamp < 8u ? _SaysToo[lamp - 4u] : _SaysLast[lamp - 8u];
                output.says = float3(floor(said + 0.001), frac(said + 0.001), input.uv.w);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 at = input.uv * 2.0 - 1.0;
                float r = length(at);
                float pixel = max(length(float2(ddx(r), ddy(r))), 0.002);

                float says = input.says.x;
                bool on = says > 0.5;
                half3 light = says < 1.5 ? _Go.rgb : says < 2.5 ? _Late.rgb : says < 3.5 ? _Stop.rgb : says < 4.5 ? _Go.rgb : _Late.rgb;

                // "Clear dangers" makes the lamp brighter to its rim and its ring wider.
                half3 colour = on ? light * (_Light * half(1.08 - 0.3 * r * r) * (half(1.0) + half(0.2) * _SRClear)) : _Dark.rgb;

                // The picture fills the middle. Its cell is read a little inside, so that no neighbour shows at its rim.
                float cell = says < 1.5 ? _Cells.x : says < 2.5 ? _Cells.y : says < 3.5 ? _Cells.z : _Cells.w;
                float row = floor(cell / 8.0);
                float2 inCell = clamp(at * 0.62 + 0.5, 0.02, 0.98);
                float value = SAMPLE_TEXTURE2D_BIAS(_Legends, sampler_Legends, (float2(cell - row * 8.0, row) + inCell) / 8.0, _Bias).r;
                half soft = half(clamp(length(float2(ddx(value), ddy(value))), 0.004, 0.6));
                on = on && cell > -0.5;
                colour = lerp(colour, _Ink.rgb, on ? SRInside(half(value), half(0.38), soft) : half(0.0));
                colour = lerp(colour, _Sign.rgb, on ? SRInside(half(value), half(0.5), soft) : half(0.0));

                // The ring fills clockwise from the top.
                float turn = frac(atan2(at.x, at.y) * 0.15915494 + 1.0);
                half rim = half(saturate((r - (0.80 - 0.1 * _SRClear)) / pixel + 0.5));
                half3 border = turn < input.says.y * 1.012 - 0.002 ? _Go.rgb * _Light : _Ink.rgb;
                colour = lerp(colour, border, rim);
                colour = input.says.z > 0.5 ? (says > 0.5 ? light * (_Light * (half(1.0) + half(0.2) * _SRClear)) : _Dark.rgb) : colour;
                return half4(SRFog(colour, input.place.xyz, half(input.place.w)), 1.0);
            }
            ENDHLSL
        }
    }
}
