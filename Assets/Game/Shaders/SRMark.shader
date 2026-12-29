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
        _Phase("Way of the chevrons besides that, 0 to 1", Float) = 0
        _Opacity("Opacity", Range(0, 1)) = 1
        _Lift("Vertex colour that fades out upwards: its opacity where it begins, and where it is full", Vector) = (3, 2, 0, 0)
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
                float _Phase;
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
                float4 at : TEXCOORD0;          // place in metres; a band may bring its own half width and half length
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;
                float4 at : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.colour = half4(SRToLinear(input.colour.rgb), input.colour.a);
                output.at = float4(input.at.xy, input.at.z > 0.0 ? input.at.zw : _Size.xy);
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
                paint.clear = _SRClear;
                float2 at = input.at.xy;
                float pixel = max(length(float4(ddx(at), ddy(at))) * 0.7071, 0.001);
                float4 colour = float4(input.colour);
                if (_Shape > half(1.5))
                {
                    colour = SRMarkBand(paint, at, input.at.zw, _Size.z, frac(_Time.y * float(_Flow) + _Phase), pixel);
                    colour.a *= float(input.colour.a);
                }
                else if (_Shape > half(0.5))
                {
                    colour = SRMarkRing(paint, at, _Size.x, _Size.y, _Size.z, pixel);
                }
                else
                {
                    // The light over the Bank key hangs above the heads: it must not paint the runners who wait beside it. It grows weaker
                    // with the height above its foot, so its own opacity tells that height on every plaza, however high the road is there.
                    colour.a *= smoothstep(-_Lift.x, -_Lift.y, -colour.a);
                }

                return half4(SRFog(half3(colour.rgb), input.place.xyz, half(input.place.w)), half(colour.a) * _Opacity);
            }
            ENDHLSL
        }
    }
}
