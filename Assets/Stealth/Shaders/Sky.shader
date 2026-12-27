Shader "Stealth/Sky"
{
    // Night, sunset and day skies blended by the clock, with a flash inside the clouds when lightning strikes.
    Properties
    {
        [NoScaleOffset] _Night ("Night", Cube) = "black" {}
        [NoScaleOffset] _Dusk ("Dawn and dusk", Cube) = "grey" {}
        [NoScaleOffset] _Day ("Day", Cube) = "grey" {}
        _NightTint ("Night tint", Color) = (0.40, 0.52, 0.50, 1)
        _NightExposure ("Night exposure", Float) = 0.5
        _Rotation ("Rotation", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURECUBE(_Night); SAMPLER(sampler_Night);
            TEXTURECUBE(_Dusk); SAMPLER(sampler_Dusk);
            TEXTURECUBE(_Day); SAMPLER(sampler_Day);
            float4 _NightTint;
            float _NightExposure, _Rotation;
            float4 _SkyMix;      // night, dusk, day, set up by DayCycle (all zero = night)
            float4 _SkyOvercast; // rgb: cloud colour, a: how grey the rain makes it
            float _SkyFlash;
            float4 _SunDisc;     // direction to the sun, brightness
            float4 _SunDiscColor;
            float _SkyStorm;     // 0 clear, 1 a closed ceiling of rain clouds
            float H(float2 p) { p = frac(p * float2(0.1031, 0.1130)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float N2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
            float Fbm(float2 p) { float v = 0, a = 0.5; [unroll] for (int k = 0; k < 5; k++) { v += a * N2(p); p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 17.3; a *= 0.5; } return v; }
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.p = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float a = radians(_Rotation), s = sin(a), c = cos(a);
                float3 d = normalize(float3(c * i.d.x + s * i.d.z, i.d.y, -s * i.d.x + c * i.d.z));
                float3 mix = _SkyMix.xyz;
                if (dot(mix, 1) < 0.01) mix = float3(1, 0, 0);
                float3 night = SAMPLE_TEXTURECUBE_LOD(_Night, sampler_Night, d, 0).rgb * _NightTint.rgb * 4.5948 * _NightExposure;
                float3 dusk = SAMPLE_TEXTURECUBE_LOD(_Dusk, sampler_Dusk, d, 0).rgb;
                float3 day = SAMPLE_TEXTURECUBE_LOD(_Day, sampler_Day, d, 0).rgb * float3(1.02, 0.84, 0.98);
                float3 light = dusk * mix.y + day * mix.z;
                light = lerp(light, _SkyOvercast.rgb * (mix.y + mix.z), _SkyOvercast.a * saturate(1.15 - d.y * 0.5));
                float near = saturate(dot(normalize(i.d), _SunDisc.xyz));
                light += _SunDiscColor.rgb * _SunDisc.w * (smoothstep(0.99955, 0.99985, near) * 22 + 0.75 * pow(near, 220) + 0.22 * pow(near, 18)) * smoothstep(-0.03, 0.03, i.d.y);
                float cloud = saturate(0.35 + 0.65 * d.y);
                if (_SkyStorm > 0.001)
                {
                    // Clouds on a flat ceiling high above: they come at you and grow small towards the horizon.
                    float3 e = normalize(i.d);
                    float2 q = e.xz / max(0.07, e.y + 0.10) * 0.95 + _Time.y * float2(0.010, 0.006);
                    float2 curl = float2(Fbm(q * 0.8 + 3), Fbm(q * 0.8 + 9)) - 0.5;
                    float thick = Fbm(q * 1.15 + curl * 1.7), wisps = Fbm(q * 3.4 + curl * 3 - _Time.y * 0.012);
                    float body = smoothstep(0.30, 0.78, thick * 0.78 + wisps * 0.30);
                    float3 dark = float3(0.0085, 0.0105, 0.0140), pale = float3(0.030, 0.036, 0.046);        // night: only the lamps of the base reach them
                    float3 storm = lerp(pale, dark, body) * mix.x + lerp(_SkyOvercast.rgb * 0.62, _SkyOvercast.rgb * 0.17, body) * (mix.y + mix.z);
                    storm += float3(0.42, 0.50, 0.78) * _SkyFlash * (0.25 + 0.95 * (1 - body)) * cloud;        // lightning inside them
                    float shut = _SkyStorm * smoothstep(-0.06, 0.05, e.y);
                    return half4(lerp(night * mix.x + light, storm, shut), 1);
                }
                return half4(night * mix.x + light + float3(0.30, 0.36, 0.55) * _SkyFlash * cloud * (0.35 + 0.65 * mix.x), 1);
            }
            ENDHLSL
        }
    }
}
