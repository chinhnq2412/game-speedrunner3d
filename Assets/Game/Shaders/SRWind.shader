// What the wind moves and that is solid: the blades of the fans and the streamers. All of a zone lie in one mesh, because they all follow the
// one clock of the wind; so they cost one draw together, and nothing of them moves in the memory of the processor.
// POSITION is the place at rest: blades unturned, streamers lying straight out in the wind. UV1.xyz is the way from the hub or from the root
// of the band to the point, so that the place of the hub is known without storing it in the short numbers of a mesh; UV1.w is the heading of
// the axle in radians, 0 along +Z. UV0: x 0 for a blade and 1 for a streamer, y way along the band from 0 at the pole to 1, z a random number.
// Vertex colours are stored as sRGB bytes; alpha as in SR/VertexLit.
Shader "SR/Wind"
{
    Properties
    {
        _Turn("Turn of the blades in radians", Float) = 0
        _Fill("Wind in the streamers, 0 hanging, 1 straight out", Range(0, 1)) = 0
        _Clock("Seconds of the wind", Float) = 0
        _Hang("Angle of a hanging streamer in radians", Range(0, 1.57)) = 1.4
        _Sag("Angle of a flying one", Range(0, 0.5)) = 0.1
        _Gloss("Highlight", Range(0, 1)) = 0.2
        _Power("Sharpness of the highlight", Range(4, 128)) = 36
        _SnowLight("Snow light on the side of the camera", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SRUrp.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Turn;
                float _Fill;
                float _Clock;
                float _Hang;
                float _Sag;
                half _Gloss;
                half _Power;
                half _SnowLight;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 colour : COLOR;
                float4 kind : TEXCOORD0;
                float4 arm : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;
                half3 normal : TEXCOORD2;
            };

            float3 SRTurned(float3 v, float3 axis, float angle)
            {
                float s = sin(angle);
                float c = cos(angle);
                return v * c + cross(axis, v) * s + axis * (dot(axis, v) * (1.0 - c));
            }

            Varyings Vertex(Attributes input)
            {
                float t = input.kind.y;
                float3 axis = float3(sin(input.arm.w), 0.0, cos(input.arm.w));

                // A band that flies waves fast and little, one that hangs slowly and hardly at all. The wave runs from the pole to the tip.
                float wave = t * (0.05 + 0.13 * _Fill) * sin(6.5 * t - (1.5 + 11.5 * _Fill) * _Clock + input.kind.z);
                float side = t * _Fill * 0.12 * sin(7.0 * t - 10.0 * _Clock + 2.0 * input.kind.z);
                float drop = lerp(_Hang, _Sag * (1.0 + t), _Fill) + wave;
                bool band = input.kind.x > 0.5;
                float angle = band ? drop : _Turn;
                float3 arm = SRTurned(input.arm.xyz, axis, angle) + (band ? side * axis : float3(0.0, 0.0, 0.0));

                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS - input.arm.xyz + arm);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.colour = half4(SRToLinear(input.colour.rgb), input.colour.a);
                output.normal = half3(TransformObjectToWorldNormal(SRTurned(input.normalOS, axis, angle)));
                return output;
            }

            half4 Fragment(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 positionWS = input.place.xyz;
                float3 normal = normalize(float3(input.normal)) * (front ? 1.0 : -1.0);
                float3 toCamera = GetWorldSpaceNormalizeViewDir(positionWS);
                SRLight light = SRMainLight(positionWS);
                half3 lit = input.colour.rgb * SRDiffuse(light, normal);
                lit += input.colour.rgb * light.up * (_SnowLight * saturate(half(dot(normal, toCamera))));
                lit += light.sun * (SRGlint(light, normal, toCamera, _Power) * _Gloss);
                half3 colour = lerp(input.colour.rgb, lit, input.colour.a);
                return half4(SRFog(colour, positionWS, half(input.place.w)), 1.0);
            }
            ENDHLSL
        }
    }
}
