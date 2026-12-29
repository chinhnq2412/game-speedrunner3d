// The heads of the presses with their pistons, and the tabs that stand up beside them while they shake. All of a zone lie in one mesh, for
// they follow the one clock of the zone: one draw, and one more for the shadow map. POSITION is the place of a head that lies on the floor.
// UV0.x: number of the head. UV0.y: 1 for what moves with the head, 0 for the upper end of a piston, which stays in the gantry, so that the
// rod grows and shrinks by itself, and 2 for a tab, which is drawn standing and sinks into the snow. UV0.z: metres across the road from the
// middle of the head, round which it tilts. Vertex colours are stored as sRGB bytes; alpha as in SR/VertexLit.
Shader "SR/Press"
{
    Properties
    {
        _Gloss("Highlight", Range(0, 1)) = 0.3
        _Power("Sharpness of the highlight", Range(4, 128)) = 36
        _SnowLight("Light on the side of the camera", Range(0, 1)) = 0.35
        _Sinks("Metres that a tab sinks", Float) = 1.2
        _GoneWithin("Metres from the camera within which nothing is drawn, and from which on everything is", Vector) = (0.5, 1.7, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "SRUrp.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _Gloss;
            half _Power;
            half _SnowLight;
            float _Sinks;
            float4 _GoneWithin;
        CBUFFER_END

        // For each head: metres above the floor, tangent of its tilt round the axis of the road, opacity, and how far its tabs stand up. They
        // are one list for the whole game, which PressView writes: a list of a material would take it out of the batches of the pipeline.
        #define SR_HEADS 18
        float4 _SRHeads[SR_HEADS];

        float4 SRHead(float4 kind)
        {
            return _SRHeads[min((uint)(kind.x + 0.5), SR_HEADS - 1u)];
        }

        float3 SRPressed(float3 at, float4 kind, float4 head)
        {
            float moves = kind.y < 1.5 ? kind.y * (head.x + head.y * kind.z) : (head.w - 1.0) * _Sinks;
            return float3(at.x, at.y + moves, at.z);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 colour : COLOR;
                float4 kind : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;
                half4 normal : TEXCOORD2;       // w: opacity
            };

            Varyings Vertex(Attributes input)
            {
                float4 head = SRHead(input.kind);
                Varyings output;
                float3 positionWS = TransformObjectToWorld(SRPressed(input.positionOS, input.kind, head));
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                output.colour = half4(SRToLinear(input.colour.rgb), input.colour.a);
                output.normal = half4(half3(TransformObjectToWorldNormal(input.normalOS)), input.kind.y < 1.5 ? half(head.z) : half(1.0));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // The camera runs under the heads. What comes too near to it, and a head that lies between it and Tavi, gives way by the same
                // pattern of holes as Klonk.
                float3 positionWS = input.place.xyz;
                float away = distance(positionWS, _WorldSpaceCameraPos);
                float seen = min(float(input.normal.w), saturate((away - _GoneWithin.x) / (_GoneWithin.y - _GoneWithin.x)));
                clip(seen - 0.998 * InterleavedGradientNoise(input.positionCS.xy, 0) - 0.001);
                float3 normal = normalize(float3(input.normal.xyz));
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

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 kind : TEXCOORD0;
            };

            // The shadow takes no opacity: a head that gives way before the camera is still there.
            float4 Vertex(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(SRPressed(input.positionOS, input.kind, SRHead(input.kind)));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection)));
            }

            half4 Fragment() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
