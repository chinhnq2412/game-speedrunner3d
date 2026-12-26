// Flat warnings on the floor: the ring under Klonk's boot, the band in front of a tyre, or any flat mesh with vertex colours.
// Drawn after the snow of the feet, so snow never covers a danger. UV0 of the mesh is the place in metres from its middle
// (x right, y along the road); a square a little larger than the mark is enough for a ring or a band.
Shader "SR/Mark"
{
    Properties
    {
        [Enum(VertexColour, 0, Ring, 1, Band, 2)] _Shape("Shape", Float) = 1
        _Body("Body", Color) = (1, 0.31, 0.29, 1)
        _Edge("Line", Color) = (0.133, 0.102, 0.333, 1)
        _Tooth("Teeth", Color) = (1, 1, 1, 1)
        _Size("Ring: radius, width of the ring, teeth. Band: half width, half length, distance of the chevrons. Metres", Vector) = (3, 0.42, 26, 0)
        _Fill("Cover of the inside", Range(0, 1)) = 0.24
        _Progress("Time run off, 0 to 1", Range(0, 1)) = 0
        _Flow("Speed of the chevrons", Float) = 1.2
        _Opacity("Opacity", Range(0, 1)) = 1
        _Lift("Vertex colour: height in metres at which it begins, and at which it is full", Vector) = (-2, -1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+50" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero OneMinusSrcAlpha
            ZWrite Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SRUrp.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Body;
                half4 _Edge;
                half4 _Tooth;
                float4 _Size;
                float4 _Lift;
                half _Shape;
                half _Fill;
                half _Progress;
                half _Flow;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 colour : COLOR;
                float2 at : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;
                float2 at : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.colour = half4(SRToLinear(input.colour.rgb), input.colour.a);
                output.at = input.at;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                SRMarkPaint paint;
                paint.body = _Body.rgb;
                paint.edge = _Edge.rgb;
                paint.tooth = _Tooth.rgb;
                paint.fill = _Fill;
                paint.progress = _Progress;
                float pixel = max(length(float4(ddx(input.at), ddy(input.at))) * 0.7071, 0.001);
                float4 colour = float4(input.colour);
                if (_Shape > half(1.5))
                {
                    colour = SRMarkBand(paint, input.at, _Size.xy, _Size.z, frac(_Time.y * float(_Flow)), pixel);
                }
                else if (_Shape > half(0.5))
                {
                    colour = SRMarkRing(paint, input.at, _Size.x, _Size.y, _Size.z, pixel);
                }
                else
                {
                    // The light over the Bank key hangs above the heads: it must not paint the runners who wait beside it.
                    colour.a *= smoothstep(_Lift.x, _Lift.y, input.place.y);
                }

                return half4(SRFog(half3(colour.rgb), input.place.xyz, half(input.place.w)), half(colour.a) * _Opacity);
            }
            ENDHLSL
        }
    }
}
