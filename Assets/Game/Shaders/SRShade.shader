// The soft shade right below a runner: it holds the feet to the ground where the sun shadow falls behind the body. One card for
// each runner lies on the road. UV0: xy 0 to 1 on the card, z 1 when a foot is down and 0 in the middle of a stride. The alpha of
// the vertex colour is the strength. A shade without red belongs to a danger: with the setting "Clear dangers" it is stronger.
Shader "SR/Shade"
{
    Properties
    {
        _Ink("Colour of the shade", Color) = (0.13, 0.1, 0.33, 1)
        _Lift("Metres that the card is drawn nearer than it lies, so piled snow does not cut it", Range(0, 0.3)) = 0.1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }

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
                half4 _Ink;
                float _Lift;
            CBUFFER_END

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
                half4 card : TEXCOORD1;         // place from -1 to 1, foot down, strength
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);

                // Same place on the screen, but the depth of a point a little nearer to the camera.
                float4 nearer = TransformWorldToHClip(positionWS + normalize(_WorldSpaceCameraPos - positionWS) * _Lift);
                output.positionCS.z = nearer.z / nearer.w * output.positionCS.w;
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                half strength = input.colour.a * (half(1.0) + half(0.25) * _SRClear * (half(1.0) - input.colour.r));
                output.card = half4(input.card.xy * 2.0 - 1.0, input.card.z, strength);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half cover = saturate(SRContactShadow(input.card.xy, input.card.z) * input.card.w);
                return half4(SRFog(_Ink.rgb, input.place.xyz, half(input.place.w)), cover);
            }
            ENDHLSL
        }
    }
}
