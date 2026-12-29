// Runners, props and buildings: vertex colours, one sun, three ambient colours, a small highlight. No texture.
// Vertex colours are stored as sRGB bytes. Alpha 1 is a lit surface; towards 0 it glows by itself (windows, light strips).
Shader "SR/VertexLit"
{
    Properties
    {
        _Tint("Tint", Color) = (1, 1, 1, 1)
        _Gloss("Highlight", Range(0, 1)) = 0.12
        _Power("Sharpness of the highlight", Range(4, 128)) = 36
        _Rim("Light along the outline", Range(0, 1)) = 0.12
        _Fill("Snow light on the side of the camera", Range(0, 1)) = 0.35
        _Glow("Strength of glowing parts", Range(0, 2)) = 1
        _Flash("Flash: colour, and its share in alpha", Color) = (1, 1, 1, 0)
        _Opacity("Opacity, as a fine pattern of holes", Range(0, 1)) = 1
        _Veil("Share of the colour of the fog, near the camera too", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Hidden side", Float) = 2

        // With the keyword _SR_SLOTS: colours (sRGB, alpha as above) of the parts whose UV0.x is 0, 1, 2 or 3; -1 keeps its own.
        [HideInInspector] _Slot0("Slot 0", Vector) = (1, 1, 1, 1)
        [HideInInspector] _Slot1("Slot 1", Vector) = (1, 1, 1, 1)
        [HideInInspector] _Slot2("Slot 2", Vector) = (1, 1, 1, 1)
        [HideInInspector] _Slot3("Slot 3", Vector) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "SRUrp.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half4 _Flash;
            half4 _Slot0;
            half4 _Slot1;
            half4 _Slot2;
            half4 _Slot3;
            half _Gloss;
            half _Power;
            half _Rim;
            half _Fill;
            half _Glow;
            half _Opacity;
            half _Veil;
            float _Cull;
        CBUFFER_END

        // Runners near the camera and Klonk behind Tavi let the picture through. Holes keep them opaque: they need no sorting and
        // still hide what is behind them in the right order. Only their material has the keyword: a shader that may cut holes takes
        // the early depth test from a phone, and town and props never fade.
        void SRFade(float4 positionCS)
        {
        #ifdef _SR_FADES
            clip(_Opacity - 0.998 * InterleavedGradientNoise(positionCS.xy, 0) - 0.001);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma shader_feature_local_fragment _SR_FADES
            #pragma shader_feature_local_vertex _SR_SLOTS
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 colour : COLOR;
            #ifdef _SR_SLOTS
                float2 data : TEXCOORD0;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 place : TEXCOORD0;       // world point, vertex fog
                half4 colour : TEXCOORD1;
                half3 normal : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.place = float4(positionWS, ComputeFogFactor(output.positionCS.z));
                half4 colour = input.colour;
            #ifdef _SR_SLOTS
                float slot = input.data.x;
                colour = slot < -0.5 ? colour : slot < 0.5 ? _Slot0 : slot < 1.5 ? _Slot1 : slot < 2.5 ? _Slot2 : _Slot3;
            #else
                colour = SRCityWindow(colour, _SRCity);
            #endif
                output.colour = half4(SRToLinear(colour.rgb) * _Tint.rgb, colour.a);
                output.normal = half3(TransformObjectToWorldNormal(input.normalOS));
                return output;
            }

            half4 Fragment(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                SRFade(input.positionCS);
                float3 positionWS = input.place.xyz;
                float3 normal = normalize(float3(input.normal)) * (front ? 1.0 : -1.0);
                float3 toCamera = GetWorldSpaceNormalizeViewDir(positionWS);
                SRLight light = SRMainLight(positionWS);
                half grazing = half(1.0 - saturate(dot(normal, toCamera)));
                half3 lit = input.colour.rgb * SRDiffuse(light, normal);
                // The runners are seen from behind and against the sun; the snow around them throws light back at the camera side.
                lit += input.colour.rgb * light.up * (_Fill * saturate(half(dot(normal, toCamera))));
                lit += light.sun * (SRGlint(light, normal, toCamera, _Power) * _Gloss);
                lit += light.up * (grazing * grazing * grazing * _Rim * saturate(half(normal.y) * half(0.5) + half(0.6)));
                half3 colour = lerp(input.colour.rgb * _Glow, lit, input.colour.a);
                colour = lerp(colour, _Flash.rgb, _Flash.a);
                colour = lerp(colour, half3(unity_FogColor.rgb), _Veil);
                return half4(SRFog(colour, positionWS, half(input.place.w)), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma shader_feature_local_fragment _SR_FADES
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection)));
            }

            half4 Fragment(float4 positionCS : SV_POSITION) : SV_Target
            {
                SRFade(positionCS);
                return 0;
            }
            ENDHLSL
        }
    }
}
