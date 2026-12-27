Shader "Stealth/Splash"
{
    // Little crowns of water where rain lands on the ground, roofs and crates.
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+15" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            struct A { float3 seed : POSITION; float2 uv : TEXCOORD0; float2 rnd : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; float4 uvT : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert(A i)
            {
                V o = (V)0;
                const float box = 19;
                float3 cam = _WorldSpaceCameraPos;
                float t = fmod(_Time.y, 3600) * (2.6 + i.rnd.x) + i.rnd.y * 9;
                float cycle = floor(t), f = t - cycle;
                float2 at = Hash2(i.seed.xy * 91.7 + cycle * float2(3.17, 7.31)) * box;
                at = cam.xz + (frac((at - cam.xz) / box) - 0.5) * box;
                float y = RoofHeight(at);
                float3 p = float3(at.x, y, at.y);
                float3 to = p - cam;
                float dist = length(to);
                float3 side = normalize(cross(float3(0, 1, 0), to));
                float size = (0.030 + 0.030 * i.rnd.x) * (0.45 + 0.8 * f);
                float3 w = p + side * (i.uv.x - 0.5) * size * 2 + float3(0, 1, 0) * (i.uv.y * size * 1.3 + 0.004);
                float a = (1 - f) * smoothstep(9.4, 6, dist);
                bool dry = y < -500 || i.rnd.x > _RainAmount || cam.y - y > 8 || y > cam.y + 1;
                o.p = dry || a < 0.01 ? float4(2, 2, 2, 1) : TransformWorldToHClip(w);
                o.uvT = float4(i.uv * float2(2, 1) - float2(1, 0), f, a);
                o.w = p + float3(0, 0.05, 0);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 q = i.uvT.xy; float f = i.uvT.z;
                // five droplets thrown outwards, and a low rim
                float s = 0;
                [unroll] for (int k = -2; k <= 2; k++)
                {
                    float x = k * 0.36 * (0.35 + f), h = (1 - k * k * 0.10) * f * (1.5 - f) * 0.9 + 0.04;
                    float2 d = (q - float2(x, h)) * float2(1, 1.3);
                    s += smoothstep(0.0075, 0.001, dot(d, d));
                }
                s += smoothstep(0.10, 0.02, abs(q.y - 0.05)) * smoothstep(1, 0.6, abs(q.x)) * 0.5;
                float3 view = normalize(_WorldSpaceCameraPos - i.w);
                float3 light = SampleSH(float3(0, 1, 0)) * 0.7 + GetMainLight().color * 0.3 + LampLight(i.w, GetNormalizedScreenSpaceUV(i.p), view, 0.3, false) * 0.6;
                float a = saturate(s) * i.uvT.w * 0.55;
                return half4(min(light, 10) * a, a * 0.4);
            }
            ENDHLSL
        }
    }
}
