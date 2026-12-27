Shader "Stealth/Rain"
{
    // One mesh of streaks that follows whatever camera is drawing. Streaks stop at the first roof.
    Properties { _Streak ("Streak length (m)", Float) = 0.42 _Alpha ("Strength", Range(0, 2)) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Assets/Stealth/Shaders/StealthLights.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Streak, _Alpha;
            CBUFFER_END
            struct A { float3 seed : POSITION; float2 uv : TEXCOORD0; float2 rnd : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; float3 uvA : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert(A i)
            {
                V o = (V)0;
                const float3 box = float3(26, 15, 26);
                float3 cam = _WorldSpaceCameraPos;
                float3 vel = float3(_RainWind.x, -(8.2 + 3 * i.rnd.x), _RainWind.z) + float3(i.rnd.y - 0.5, 0, i.rnd.x - 0.5) * 0.5;
                // wrapped on the way down only, so a drop never jumps sideways while you look at it
                float3 p = i.seed * box + float3(vel.x, vel.y, vel.z) * fmod(_Time.y, 3600);
                p = cam + (frac((p - cam) / box) - 0.5) * box;
                float dist = distance(p, cam);
                float3 dir = normalize(vel);
                float3 side = normalize(cross(dir, p - cam) + 1e-5);
                float thin = 0.0016, wide = max(thin, dist * 0.00095);
                float len = _Streak * (0.7 + 0.6 * i.rnd.y);
                float3 w = p + dir * (i.uv.y - 0.5) * len + side * (i.uv.x - 0.5) * wide;
                bool dry = p.y < RoofHeight(p.xz) + 0.03 || i.rnd.x > _RainAmount;
                float a = saturate(thin / wide * 1.35) * smoothstep(12.8, 8.5, dist) * smoothstep(0.35, 1.1, dist);
                o.p = dry || a <= 0.003 ? float4(2, 2, 2, 1) : TransformWorldToHClip(w);
                o.uvA = float3(i.uv, a);
                o.w = p;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 e = i.uvA.xy * 2 - 1;
                float shape = (1 - e.x * e.x) * smoothstep(1, 0.35, abs(e.y));
                float3 view = normalize(_WorldSpaceCameraPos - i.w);
                Light moon = GetMainLight();
                float3 light = SampleSH(float3(0, 1, 0)) * 0.55 + moon.color * 0.35 * (0.4 + Phase(dot(-view, moon.direction), 0.5) * 6);
                light += LampLight(i.w, GetNormalizedScreenSpaceUV(i.p), view, 0.45, false) * 0.55;
                float a = shape * i.uvA.z * 0.42 * _Alpha;
                return half4(min(light, 14) * a, a * 0.25);
            }
            ENDHLSL
        }
    }
}
