#ifndef SPEEDRUNNER_URP_INCLUDED
#define SPEEDRUNNER_URP_INCLUDED

// The bridge between SRCore.hlsl and the Universal Render Pipeline (17.3): light, fog and the globals of the key floor.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "SRCore.hlsl"

// Written by KeyFloor once a frame. xyz: world point of Tavi.
float4 _SRRunner;

// x: strength of the letters at the present speed, y and z: distances between which they fade.
float4 _SRLetter;

// Written by AreaStreamer: 0 full colours, 1 grey. A knock-out takes some of the colour out of the world, never out of the interface.
half _SRSoften;

// The ambient colours are the three of the Lighting window (mode Gradient). URP itself sends them to every shader, in
// linear values. The sun is the main light. Together they are 1.0 on a face that looks up, as sr-palette.json lays down.
SRLight SRMainLight(float3 positionWS)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS), positionWS, half4(1.0, 1.0, 1.0, 1.0));
    SRLight light;
    light.direction = sun.direction;
    light.sun = sun.color;
    light.shadow = half(sun.shadowAttenuation * sun.distanceAttenuation);
    light.up = half3(unity_AmbientSky.rgb);
    light.side = half3(unity_AmbientEquator.rgb);
    light.down = half3(unity_AmbientGround.rgb);
    return light;
}

half3 SRFog(half3 colour, float3 positionWS, half vertexFog)
{
    half3 shown = MixFog(colour, InitializeInputDataFog(float4(positionWS, 1.0), vertexFog));
    return lerp(shown, dot(shown, half3(0.2126, 0.7152, 0.0722)).xxx, _SRSoften);
}

// The snow noise: value 0 to 1, slopes -1 to 1 along x and z, finer value 0 to 1.
half4 SRGrain(half4 texel)
{
    return half4(texel.r, texel.g * half(2.0) - half(1.0), texel.b * half(2.0) - half(1.0), texel.a);
}

// Reads the snow noise from above, and on steep snow from the sides as well: from above alone it would be drawn out to streaks.
half4 SRSnowGrain(TEXTURE2D_PARAM(noise, noiseSampler), float3 place, float3 normal)
{
    float3 along = ddx(place);
    float3 across = ddy(place);
    half4 grain = SAMPLE_TEXTURE2D(noise, noiseSampler, place.xz);
    float steep = 1.0 - smoothstep(0.62, 0.86, abs(normal.y));
    UNITY_BRANCH
    if (steep > 0.01)
    {
        float2 share = normal.xz * normal.xz;
        share /= max(share.x + share.y, 0.0001);
        half4 fromX = SAMPLE_TEXTURE2D_GRAD(noise, noiseSampler, place.zy, along.zy, across.zy);
        half4 fromZ = SAMPLE_TEXTURE2D_GRAD(noise, noiseSampler, place.xy, along.xy, across.xy);
        grain = lerp(grain, half4(fromX.rbga * half(share.x) + fromZ * half(share.y)), half(steep));
    }

    return SRGrain(grain);
}

#endif
