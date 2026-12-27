#ifndef STEALTH_WIND
#define STEALTH_WIND
// Shared by every pass of a plant, so its shadow and depth move exactly like the plant.
float4 _RainWind;     // xz: metres per second, set by Weather
float4 _PlayerFeet;   // xyz, w: 1 while walking the ground

float3 Sway(float3 positionOS)
{
    float3 w = TransformObjectToWorld(positionOS);
    float3 root = TransformObjectToWorld(float3(0, 0, 0));
    float h = max(0, w.y - root.y);
    float t = fmod(_Time.y, 3600);
    float2 wind = _RainWind.xz;
    float speed = length(wind);
    float2 dir = speed > 0.01 ? wind / speed : float2(1, 0);
    // gusts roll over the base in the direction of the wind
    float roll = dot(root.xz, dir) * 0.045 - t * 0.42;
    float gust = 0.5 + 0.5 * sin(roll) * sin(roll * 0.43 + 1.7);
    float own = frac(sin(dot(root.xz, float2(12.99, 78.23))) * 43758.5) * 6.283;
    if (_Parallax > 0.5)
    {
        float bend = h * (0.10 + 0.34 * gust) * (0.75 + 0.35 * sin(t * (2.2 + gust) + own));
        w.xz += dir * bend * _ClearCoatMask;
        w.xz += _ClearCoatSmoothness * h * float2(sin(t * 7.3 + w.x * 9 + own), cos(t * 6.1 + w.z * 9));
        float2 away = root.xz - _PlayerFeet.xz;
        float d = length(away);
        if (d < 0.95 && abs(root.y - _PlayerFeet.y) < 1.2) w.xz += away / max(d, 0.05) * (0.95 - d) * 0.75 * min(h, 0.6) * _PlayerFeet.w, w.y -= (0.95 - d) * h * 0.35 * _PlayerFeet.w;
        w.y -= bend * bend * 0.6;
    }
    else
    {
        float k = pow(h * 0.1, 1.7);
        float lean = _ClearCoatMask * k * (0.25 + 0.75 * gust) * (0.7 + 0.3 * sin(t * 1.15 + own));
        w.xz += dir * lean;
        w.x += _ClearCoatMask * k * 0.25 * sin(t * 0.83 + own * 1.7);
        float reach = saturate(length(positionOS.xz) * 0.45); // branch tips move more than the trunk
        w += _ClearCoatSmoothness * reach * (0.4 + gust) * float3(sin(t * 3.1 + w.x * 1.3 + w.y), 0.8 * sin(t * 2.7 + w.z * 1.7 + own), cos(t * 3.4 + w.z * 1.1));
    }
    return TransformWorldToObject(w);
}
#endif
