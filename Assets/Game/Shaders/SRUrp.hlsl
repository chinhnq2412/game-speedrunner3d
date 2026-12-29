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

// Written by KeyFloor: seconds of the game. They stand still in a pause and begin again after 2 pi, so a wave of whole turns goes on.
float _SRSeconds;

// Written by KeyFloor: 1 with the setting "Clear dangers". At 0 every mark looks as it does without this value.
half _SRClear;

// Written by OverdriveSigns. xyz: amber of the windows, as stored in a vertex colour; w: steps of the city that are lit.
float4 _SRCity;

// Written by AreaStreamer: 0 full colours, 1 grey. A knock-out takes some of the colour out of the world, never out of the interface.
half _SRSoften;

// Written by PressView. Press Hall: world Z of its beginning, its length, world height of its ceiling, half of its width. All 0 without a hall.
float4 _SRHall;

// Written by PressView. x: metres from one closed stretch of the ceiling to the next, y: length of a closed one, z: metres in which the light
// fades at its edges, w: 1 / x.
float4 _SRHallBays;

// How much of the sun is there in Press Hall: none under the closed ceiling, all of it under a skylight. Reckoned and not drawn into the shadow
// map, for that ends 40 m from the camera, and the floor further on would lie in the sun.
half SRSkylight(float3 positionWS)
{
    float m = positionWS.z - _SRHall.x;
    float nearest = min(m, _SRHall.y - m);
    if (nearest <= 0.0 || positionWS.y > _SRHall.z || abs(positionWS.x) > _SRHall.w)
    {
        return half(1.0);
    }

    float into = m - _SRHallBays.x * floor(m * _SRHallBays.w);
    float open = smoothstep(0.0, _SRHallBays.z, into - _SRHallBays.y) * smoothstep(0.0, _SRHallBays.z, _SRHallBays.x - into);
    return half(max(open, 1.0 - smoothstep(0.0, _SRHallBays.z, nearest)));
}

// The ambient colours are the three of the Lighting window (mode Gradient). URP itself sends them to every shader, in
// linear values. The sun is the main light. Together they are 1.0 on a face that looks up, as sr-palette.json lays down.
SRLight SRMainLight(float3 positionWS)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS), positionWS, half4(1.0, 1.0, 1.0, 1.0));
    SRLight light;
    light.direction = sun.direction;
    light.sun = sun.color;
    light.shadow = half(sun.shadowAttenuation * sun.distanceAttenuation) * SRSkylight(positionWS);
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
