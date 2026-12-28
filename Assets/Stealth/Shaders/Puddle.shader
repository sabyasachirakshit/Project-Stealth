Shader "Stealth/Puddle"
{
    // Rain water standing in a broken patch of ground: wet edge, dark water, rings from the drops,
    // and a mirror picture from PlanarReflection.
    Properties { _Mirror ("Mirror strength", Range(0, 3)) = 2.2 _Mud ("Water colour", Color) = (0.022, 0.020, 0.017, 1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-90" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Assets/Stealth/Shaders/StealthLights.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Mud;
            float _Mirror;
            CBUFFER_END
            float _EyeExtra; // night vision: share of the light that only the goggles add
            TEXTURE2D(_MirrorTex); SAMPLER(sampler_MirrorTex);
            float _MirrorOn, _FogOverOn;
            TEXTURE2D_X(_FogOver);
            SAMPLER(sampler_FogOver);
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; float2 info : TEXCOORD1; };   // info: seed, radius
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; float2 info : TEXCOORD2; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p); o.p = TransformWorldToHClip(o.w); o.uv = i.uv; o.info = i.info; return o; }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash2(i).x, Hash2(i + float2(1, 0)).x, f.x), lerp(Hash2(i + float2(0, 1)).x, Hash2(i + 1).x, f.x), f.y);
            }
            float Fbm(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.13 + 7) * 0.28 + Noise(p * 4.7 + 3) * 0.17; }

            // Rings from drops: each cell gets a drop at its own time.
            float2 Rings(float2 p, float t)
            {
                float2 sum = 0;
                float2 c = floor(p);
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 cell = c + float2(x, y);
                    float2 h = Hash2(cell);
                    float life = t * (0.75 + 0.5 * h.x) + h.y * 7, n = floor(life), f = life - n;
                    float2 at = cell + 0.25 + 0.5 * Hash2(cell + n * 1.7), d = p - at;
                    float r = length(d) + 1e-4, edge = r - f * 0.95;
                    float wave = sin(edge * 34) * smoothstep(0.16, 0.0, abs(edge)) * (1 - f) * (1 - f);
                    sum += d / r * wave;
                }
                return sum;
            }

            half4 frag(V i) : SV_Target
            {
                float seed = i.info.x, radius = i.info.y;
                float2 q = i.uv * radius;
                float shape = 1 - length(i.uv) + (Fbm(q * 0.9 + seed) - 0.5) * 0.95;
                float crumbs = Fbm(q * 9 + seed * 3) - 0.5;
                float wet = smoothstep(0.03, 0.24, shape + crumbs * 0.10);
                float water = smoothstep(0.20, 0.245, shape + crumbs * 0.045);
                if (wet < 0.01) discard;

                float dist = distance(i.w, _WorldSpaceCameraPos);
                float t = fmod(_Time.y, 3600);
                float calm = smoothstep(30, 6, dist) * _RainAmount;
                float2 n2 = (Rings(i.w.xz * 5.5, t * 1.5) * 0.30 + Rings(i.w.xz * 8.7 + 31, t * 1.8) * 0.22) * calm;
                n2 += (float2(Noise(i.w.xz * 3 + t * 0.7), Noise(i.w.zx * 3 - t * 0.6)) - 0.5) * 0.030;
                float2 rough = float2(ddx_fine(crumbs), ddy_fine(crumbs)) * 0;
                float3 n = normalize(float3(n2.x * water + rough.x, 1, n2.y * water + rough.y));
                n = normalize(lerp(normalize(float3(crumbs * 0.8, 1, (Fbm(q * 9 + seed * 3 + 5) - 0.5) * 0.8)), n, water));

                float3 v = normalize(_WorldSpaceCameraPos - i.w);
                float2 screen = GetNormalizedScreenSpaceUV(i.p);
                float fresnel = 0.09 + 0.91 * pow(1 - saturate(dot(n, v)), 3.2);

                float3 sky = SampleSH(reflect(-v, n)) * 0.35 * (1 - _EyeExtra);
                float3 mirror = sky;
                if (_MirrorOn > 0.5)
                {
                    // the mirror camera is upside down, so its picture is flipped top to bottom
                    float2 uv = float2(screen.x, 1 - screen.y) + n2 * float2(0.10, 0.16) / (1 + dist * 0.12);
                    mirror = SAMPLE_TEXTURE2D_LOD(_MirrorTex, sampler_MirrorTex, uv, 0).rgb;
                }
                mirror = mirror * _Mirror + SampleSH(float3(0, 1, 0)) * 0.30 * (1 - _EyeExtra); // low clouds glow a little

                // highlights from the moon and lamps on the water and the wet rim
                float3 albedo = lerp(_Mud.rgb * 1.5, _Mud.rgb, water);
                float gloss = lerp(0.62, 0.93, water);
                BRDFData brdf;
                half alpha = 1;
                InitializeBRDFData(albedo, 0, half3(0, 0, 0), gloss, alpha, brdf);
                float3 lit = albedo * SampleSH(n);
                Light moon = GetMainLight(TransformWorldToShadowCoord(i.w));
                lit += LightingPhysicallyBased(brdf, moon, n, v);
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.w;
                inputData.normalizedScreenSpaceUV = screen;
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light l = GetAdditionalLight(lightIndex, i.w);
                    l.shadowAttenuation = SampleAdditionalLightRealtimeShadow(lightIndex, i.w, l.direction);
                    lit += LightingPhysicallyBased(brdf, l, n, v);
                LIGHT_LOOP_END
            #endif
                float3 c = min(lit, 6) + mirror * fresnel * lerp(0.18, 1, water);
                float a = lerp(0.40 * wet, lerp(0.38, 0.92, saturate(fresnel * 1.6)), water);
                c *= lerp(wet, 1, water);
                float3 fogged = BlendDistanceFog(c, i.p);
                c = lerp(c, fogged, 0.8);
                if (_FogOverOn > 0.5) { float4 air = SAMPLE_TEXTURE2D_X_LOD(_FogOver, sampler_FogOver, screen, 0); c = c * air.a + air.rgb; }
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
