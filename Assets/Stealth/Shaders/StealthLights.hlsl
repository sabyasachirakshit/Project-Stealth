#ifndef STEALTH_LIGHTS_INCLUDED
#define STEALTH_LIGHTS_INCLUDED
// Cheap light gathering for rain, splashes and fog: no surface, just how much light passes a point.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

TEXTURE2D(_RainHeight); SAMPLER(sampler_RainHeight);
float4 _RainArea;     // x0, z0, 1/width, 1/depth
float4 _RainWind;     // metres per second
float _RainAmount;

// Height of the highest roof or ground at a point; far below the ground where nothing was measured.
float RoofHeight(float2 xz)
{
    float2 uv = (xz - _RainArea.xy) * _RainArea.zw;
    if (any(uv < 0) || any(uv > 1)) return -1000;
    return SAMPLE_TEXTURE2D_LOD(_RainHeight, sampler_RainHeight, uv, 0).r;
}

float Hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }
float2 Hash2(float2 p) { return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453); }

float Phase(float c, float g) { float k = 1 + g * g - 2 * g * c; return (1 - g * g) / (12.566 * k * sqrt(k)); }

// Searchlights and other narrow beams are drawn sharply by the "Beams" pass, so the coarse fog leaves them out.
bool NarrowBeam(uint index)
{
#if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
    float4 a = _AdditionalLightsBuffer[index].attenuation;
#else
    float4 a = _AdditionalLightsAttenuation[index];
#endif
    return a.z > 0 && -a.w > 0.9655 * a.z;
}

// Sum of lamp light at a point. g: how strongly it scatters forward. shadows: 0 or 1.
float3 LampLight(float3 positionWS, float2 screenUV, float3 viewDir, float g, bool shadows)
{
    float3 sum = 0;
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = screenUV;
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        if (shadows && NarrowBeam(lightIndex)) continue;
        Light l = GetAdditionalLight(lightIndex, positionWS);
        if (l.distanceAttenuation > 0.0005)
        {
            float s = 1;
            if (shadows) s = SampleAdditionalLightRealtimeShadow(lightIndex, positionWS, l.direction);
            sum += l.color * (min(l.distanceAttenuation, 0.6) * s * Phase(dot(-viewDir, l.direction), g) * 12.566);
        }
    LIGHT_LOOP_END
#endif
    return sum;
}
#endif
