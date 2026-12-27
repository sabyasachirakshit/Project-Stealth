Shader "Hidden/Stealth/VolumetricFog"
{
    // 0: walk through the air at low resolution and add up light. 1, 2: smooth it. 3: lay it over the picture.
    HLSLINCLUDE
    #pragma target 4.5
    #include "Assets/Stealth/Shaders/StealthLights.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
    float4 _FogShape;   // density, ground height, falloff height, reach
    float4 _FogLight;   // moon, lamps, sky, dry-room share
    float4 _FogColor;
    float4 _FogTexel;   // 1/w, 1/h, w, h of the low-res picture
    TEXTURE2D_X(_FogLow);
    SAMPLER(sampler_FogLow);
    float _FogSteps;
    // Everything beyond the fog counts as equally far, so leaves in the distance do not tear the beam apart.
    float Eye(float2 uv) { return min(LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), _FogShape.w); }

    float Hash3(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
    float Noise3(float3 p)
    {
        float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
        return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1,0,0)), f.x), lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                    lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x), lerp(Hash3(i + float3(0,1,1)), Hash3(i + 1), f.x), f.y), f.z);
    }

    float4 March(Varyings input) : SV_Target
    {
        float2 uv = input.texcoord;
        float raw = SampleSceneDepth(uv);
        float3 end = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
        float3 cam = _WorldSpaceCameraPos, ray = end - cam;
        float full = length(ray);
        ray /= max(full, 1e-4);
        if (raw == UNITY_RAW_FAR_CLIP_VALUE)
        {
            // Open sky. The mirror camera has a slanted far plane, so only the near one gives a true direction.
            ray = normalize(ComputeWorldSpacePosition(uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP) - cam);
            if (dot(ray, -UNITY_MATRIX_V[2].xyz) < 0) ray = -ray;
            full = 1e4;
        }
        float reach = min(full, _FogShape.w);
        const int steps = (int)_FogSteps;
        float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);
        float3 light = 0;
        float through = 1, before = 0;
        Light moon = GetMainLight();
        float moonPhase = Phase(dot(ray, moon.direction), 0.55) * 12.566 * 0.35;
        float3 sky = SampleSH(float3(0, 0.6, 0)) * _FogLight.z;
        float drift = fmod(_Time.y, 3600);
        [loop] for (int s = 0; s < steps; s++)
        {
            float k = (s + jitter) / steps;
            float at = reach * k * k;
            float next = reach * ((s + 1.0) / steps) * ((s + 1.0) / steps);
            float len = next - before;
            before = next;
            float3 p = cam + ray * at;
            float density = _FogShape.x * exp(-max(0, p.y - _FogShape.y) / _FogShape.z);
            if (p.y < -1.2) density = 0; // the mirror camera looks up from under the ground
            density *= 0.45 + 1.1 * Noise3(p * float3(0.085, 0.17, 0.085) + float3(drift * 0.05, 0, drift * 0.03));
            if (p.y < RoofHeight(p.xz) - 0.6) density *= _FogLight.w; // hardly any indoors
            float3 here = sky + moon.color * (_FogLight.x * moonPhase * SampleMainLightRealtimeShadow(TransformWorldToShadowCoord(p, false), false));
            here += LampLight(p, uv, -ray, 0.35, true) * _FogLight.y;
            float gone = exp(-density * len);
            light += here * _FogColor.rgb * (through * (1 - gone));
            through *= gone;
        }
        return float4(min(light, 20), through);
    }

    float4 Smooth(float2 uv, float2 dir)
    {
        float centre = Eye(uv);
        float4 sum = 0; float total = 0;
        const float w[4] = { 1, 0.8, 0.45, 0.18 };
        [unroll] for (int i = -3; i <= 3; i++)
        {
            float2 u = uv + dir * i * 1.35;
            float d = Eye(u), k = w[abs(i)] * saturate(1.05 - abs(d - centre) / (0.06 * centre + 0.15));
            sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, u, 0) * k;
            total += k;
        }
        return sum / max(total, 1e-3);
    }
    float4 SmoothX(Varyings i) : SV_Target { return Smooth(i.texcoord, float2(_FogTexel.x, 0)); }
    float4 SmoothY(Varyings i) : SV_Target { return Smooth(i.texcoord, float2(0, _FogTexel.y)); }

    float4 Lay(Varyings i) : SV_Target
    {
        // pick the low-res neighbours that lie at the same depth, so edges stay clean
        float2 uv = i.texcoord, grid = uv * _FogTexel.zw - 0.5, base = floor(grid), f = grid - base;
        float centre = Eye(uv);
        float4 sum = 0; float total = 0;
        [unroll] for (int y = 0; y < 2; y++)
        [unroll] for (int x = 0; x < 2; x++)
        {
            float2 u = (base + float2(x, y) + 0.5) * _FogTexel.xy;
            float b = (x ? f.x : 1 - f.x) * (y ? f.y : 1 - f.y) + 0.02;
            float k = b / (0.02 + abs(Eye(u) - centre) / centre);
            sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, u, 0) * k;
            total += k;
        }
        return sum / total;
    }

    // ---- Narrow beams: the exact piece of every view ray inside the cone, at full resolution. No grain, no smearing.
    #define MAX_BEAMS 8
    float4 _BeamPlace[MAX_BEAMS];   // where it starts, range
    float4 _BeamAim[MAX_BEAMS];     // direction, cosine of half the angle
    float4 _BeamColour[MAX_BEAMS];  // colour times intensity, number of the light
    float4 _BeamLens[MAX_BEAMS];    // how far the tip of the cone lies behind the glass, slope of the real light
    int _BeamCount;
    float _BeamPower;

    // From where to where is the ray o + t r inside the cone?
    bool InCone(float3 o, float3 r, float3 aim, float cosine, float range, float stop, out float2 t)
    {
        t = 0;
        float c2 = cosine * cosine, rd = dot(r, aim), od = dot(o, aim), offs = dot(o, r), oo = dot(o, o);
        float a = rd * rd - c2, b = rd * od - c2 * offs, c = od * od - c2 * oo, disc = b * b - a * c;
        if (a < 0)
        {
            if (disc <= 0) return false;
            float s = sqrt(disc);
            t = float2((-b + s) / a, (-b - s) / a);
            if (od + rd * (t.x + t.y) * 0.5 <= 0) return false; // the cone's mirror image behind the lamp
        }
        else
        {
            float s = sqrt(max(disc, 0));
            a = max(a, 1e-6);
            t = rd > 0 ? float2((-b + s) / a, 1e5) : float2(-1e5, (-b - s) / a);
        }
        float ball = offs * offs - oo + range * range;
        if (ball <= 0) return false;
        ball = sqrt(ball);
        t = float2(max(max(t.x, -offs - ball), 0.02), min(min(t.y, -offs + ball), stop));
        return t.y > t.x;
    }

    float4 Beams(Varyings input) : SV_Target
    {
        float2 uv = input.texcoord;
        float raw = SampleSceneDepth(uv);
        float3 cam = _WorldSpaceCameraPos, ray = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP) - cam;
        float full = length(ray);
        ray /= max(full, 1e-4);
        if (raw == UNITY_RAW_FAR_CLIP_VALUE)
        {
            ray = normalize(ComputeWorldSpacePosition(uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP) - cam);
            if (dot(ray, -UNITY_MATRIX_V[2].xyz) < 0) ray = -ray;
            full = 1e4;
        }
        float grain = InterleavedGradientNoise(input.positionCS.xy, 0) - 0.5, drift = fmod(_Time.y, 3600);
        float3 light = 0;
        [loop] for (int i = 0; i < _BeamCount; i++)
        {
            float3 o = cam - _BeamPlace[i].xyz, aim = _BeamAim[i].xyz;
            float range = _BeamPlace[i].w, cosine = _BeamAim[i].w, slope = sqrt(1 - cosine * cosine) / cosine;

            // The lamp itself: a small round glare, strongest when it points at you.
            float back = _BeamLens[i].x;
            float3 glass = o - aim * back;
            float ahead = -dot(glass, ray), miss = length(glass + ray * max(ahead, 0));
            if (ahead > 0 && ahead < full + 0.5)
                light += _BeamColour[i].rgb * (0.00022 * exp(-miss * miss * 22) + 0.00004 * exp(-miss * miss * 2.5)) * (0.25 + 3 * pow(saturate(dot(-ray, aim)), 6));

            float2 t;
            if (!InCone(o, ray, aim, cosine, range + back, full, t)) continue;
            const int steps = 20;
            float len = (t.y - t.x) / steps, shake = grain * saturate(len * 0.5 - 0.15);
            float phase = min(Phase(-dot(ray, aim), 0.5) * 12.566, 3);
            float sum = 0;
            [loop] for (int s = 0; s < steps; s++)
            {
                float3 q = o + ray * (t.x + (s + 0.5 + shake) * len);
                float wide = max(dot(q, aim), 0.01), h = wide - back;
                if (h < 0) continue;
                float3 off = q - aim * wide;
                float out1 = length(off), side = out1 / (wide * slope);
                float fade = saturate(1 - h / range);
                float power = fade * fade / (h * h + 30) * (1 - smoothstep(0.86, 1, side)) * (0.45 + 0.75 * exp(-side * side * 3.5));
                if (power <= 0) continue;
                float3 p = _BeamPlace[i].xyz + q, inside = p - off * saturate(1 - 0.94 * h * _BeamLens[i].y / max(out1, 1e-3)); // the shadow map only covers the real light
                float haze = 0.62 + 0.76 * Noise3(p * 0.32 + float3(drift * 0.22, -drift * 0.06, drift * 0.13));
                #if defined(_ADDITIONAL_LIGHTS)
                power *= SampleAdditionalLightRealtimeShadow((int)_BeamColour[i].w, inside, -aim);
                #endif
                sum += power * haze;
            }
            light += _BeamColour[i].rgb * (sum * len * phase);
        }
        return float4(min(light * _BeamPower * _FogColor.rgb, 12), 1);
    }

    // ---- Sun rays: the bright sky around the sun, smeared outward from it. Whatever stands in between cuts its shadow into the light.
    float4 _SunAim;   // direction to the sun, strength
    float4 _SunAt;    // where it is on the screen, width / height
    float4 _SunTint;
    float4 SunMask(Varyings i) : SV_Target
    {
        float2 uv = i.texcoord;
        if (SampleSceneDepth(uv) != UNITY_RAW_FAR_CLIP_VALUE) return 0;
        float3 ray = normalize(ComputeWorldSpacePosition(uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos);
        if (dot(ray, -UNITY_MATRIX_V[2].xyz) < 0) ray = -ray;
        float c = saturate(dot(ray, _SunAim.xyz));
        return float4(_SunTint.rgb * (0.30 * pow(c, 10) + 0.9 * pow(c, 60) + 3 * pow(c, 900)), 1);
    }
    float4 Spread(float2 uv, float reach)
    {
        float2 step = (_SunAt.xy - uv) * reach / 12;
        float4 sum = 0; float w = 1, total = 0;
        [unroll] for (int k = 0; k < 12; k++)
        {
            float2 u = uv + step * k;
            float inside = (u.x > 0 && u.x < 1 && u.y > 0 && u.y < 1) ? 1 : 0;
            sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(u), 0) * w * inside;
            total += w; w *= 0.94;
        }
        return sum / total;
    }
    float4 SpreadFar(Varyings i) : SV_Target { return Spread(i.texcoord, 0.80); }
    float4 SpreadNear(Varyings i) : SV_Target { return Spread(i.texcoord, 0.80 / 12); }
    float4 SunLay(Varyings i) : SV_Target { return float4(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord, 0).rgb * _SunAim.w, 1); }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            Name "March"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment March
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            ENDHLSL
        }
        Pass
        {
            Name "Smooth X"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment SmoothX
            ENDHLSL
        }
        Pass
        {
            Name "Smooth Y"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment SmoothY
            ENDHLSL
        }
        Pass
        {
            Name "Lay over"
            Blend One SrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Lay
            ENDHLSL
        }
        Pass
        {
            Name "Beams"
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Beams
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            ENDHLSL
        }
        Pass
        {
            Name "Sun mask"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment SunMask
            ENDHLSL
        }
        Pass
        {
            Name "Sun spread far"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment SpreadFar
            ENDHLSL
        }
        Pass
        {
            Name "Sun spread near"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment SpreadNear
            ENDHLSL
        }
        Pass
        {
            Name "Sun lay over"
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment SunLay
            ENDHLSL
        }
    }
}
