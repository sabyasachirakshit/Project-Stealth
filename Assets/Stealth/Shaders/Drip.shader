Shader "Stealth/Drip"
{
    // Water running off the edges of roofs. One mesh for the whole base; every drop finds its own time.
    Properties { _Alpha ("Strength", Range(0, 2)) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+19" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            float _Alpha;
            CBUFFER_END
            struct A { float3 at : POSITION; float2 uv : TEXCOORD0; float2 info : TEXCOORD1; };  // info: seed, height of the fall
            struct V { float4 p : SV_POSITION; float3 uvA : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert(A i)
            {
                V o = (V)0;
                float3 cam = _WorldSpaceCameraPos;
                float period = 0.55 + 1.5 * frac(i.info.x * 7.31), life = fmod(_Time.y, 3600) / period + i.info.x * 9;
                float n = floor(life), t = (life - n) * period, fall = sqrt(2 * i.info.y / 9.8);
                float3 p = i.at;
                p.xz += (Hash2(float2(i.info.x * 91, n)) - 0.5) * 0.30;
                float speed = 9.8 * t;
                p.y -= 4.9 * t * t;
                p.xz += _RainWind.xz * t * 0.12;
                float dist = distance(p, cam);
                float3 side = normalize(cross(float3(0, 1, 0), p - cam) + 1e-5);
                float thin = 0.006, wide = max(thin, dist * 0.0013), len = 0.022 + speed * 0.028;
                float3 w = p + float3(0, 1, 0) * (i.uv.y - 0.5) * len + side * (i.uv.x - 0.5) * wide;
                float a = saturate(thin / wide * 1.5) * smoothstep(34, 22, dist);
                bool off = t > fall || a < 0.01 || frac(i.info.x * 3.7) > _RainAmount;
                o.p = off ? float4(2, 2, 2, 1) : TransformWorldToHClip(w);
                o.uvA = float3(i.uv, a);
                o.w = p;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 e = i.uvA.xy * 2 - 1;
                float shape = (1 - e.x * e.x) * smoothstep(1, 0.3, abs(e.y));
                float3 view = normalize(_WorldSpaceCameraPos - i.w);
                Light moon = GetMainLight();
                float3 light = SampleSH(float3(0, 1, 0)) * 0.7 + moon.color * 0.35 * (0.4 + Phase(dot(-view, moon.direction), 0.5) * 5);
                light += LampLight(i.w, GetNormalizedScreenSpaceUV(i.p), view, 0.4, false) * 0.7;
                float a = shape * i.uvA.z * 1.1 * _Alpha;
                return half4(min(light, 14) * a, a * 0.3);
            }
            ENDHLSL
        }
    }
}
