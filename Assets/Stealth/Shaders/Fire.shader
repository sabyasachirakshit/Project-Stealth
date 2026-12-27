Shader "Stealth/Fire"
{
    // Burning gas and its smoke on ordinary particles. Every particle starts as white-hot gas, cools through orange
    // to red, and what is left is smoke. The shape comes from moving noise, so no two puffs look alike.
    Properties
    {
        _Heat ("Heat at birth", Range(0, 2)) = 1
        _Cool ("How fast it cools", Range(0.2, 6)) = 1.6
        _Glow ("Brightness", Range(0, 40)) = 14
        _Smoke ("Smoke left behind", Range(0, 1)) = 0.8
        _Flame ("1 = licking flame", Range(0, 1)) = 0
        _SmokeColor ("Smoke colour", Color) = (0.055, 0.050, 0.046, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Heat, _Cool, _Glow, _Smoke, _Flame;
            float4 _SmokeColor;
            CBUFFER_END
            struct A { float3 p : POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; };   // uv, age 0..1, own random number
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; float eye : TEXCOORD1; };
            V vert(A i) { V o; float3 w = TransformObjectToWorld(i.p); o.p = TransformWorldToHClip(w); o.c = i.c; o.uv = i.uv; o.eye = -TransformWorldToView(w).z; return o; }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            float Fbm(float2 p) { float s = 0, a = 0.5; [unroll] for (int i = 0; i < 5; i++) { s += a * Noise(p); p = p * 2.07 + 13.1; a *= 0.5; } return s; }

            half4 frag(V i) : SV_Target
            {
                float age = saturate(i.uv.z), id = i.uv.w * 61.7;
                float2 q = i.uv.xy * 2 - 1;
                float t = fmod(_Time.y, 600);
                // curl the picture with its own noise
                float2 flow = _Flame > 0.5 ? float2(0, -t * 1.7) : float2(0, -age * 1.1);
                float2 warp = float2(Fbm(q * 1.5 + id + flow), Fbm(q * 1.5 + id + 7.7 + flow)) - 0.5;
                float n = Fbm(q * 2.1 + warp * 1.6 + id * 1.3 + flow * 1.4);
                float2 s = q;
                if (_Flame > 0.5) { s.x *= 1.15 + 0.9 * saturate(q.y * 0.5 + 0.5); s.y = q.y * 0.9 + 0.18; }
                float body = 1 - length(s) + (n - 0.5) * 1.25 - age * 0.35;
                float shape = smoothstep(0.02, 0.42, body);
                if (shape <= 0.003) discard;
                // hottest inside and early
                float heat = saturate(body * 1.35 + (n - 0.5) * 0.7) * _Heat * exp(-age * age * _Cool * 2.2) * (_Flame > 0.5 ? 1 - age * 0.6 : 1);
                float3 fire = saturate(float3(heat * 2.3, heat * heat * 1.15, heat * heat * heat * heat * 0.45));
                float burn = smoothstep(0.10, 0.45, heat);
                float soft = saturate((LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.p)), _ZBufferParams) - i.eye) * 1.4) * saturate((i.eye - 0.15) * 2);
                // smoke is lit by the sky, and from inside while something still burns
                Light sun = GetMainLight();
                float3 light = SampleSH(float3(0, 1, 0)) * 0.9 + sun.color * 0.30;
                float3 smoke = _SmokeColor.rgb * i.c.rgb * light * (0.65 + 0.7 * n) + float3(1.0, 0.32, 0.07) * (0.30 * heat);
                float a = shape * i.c.a * soft;
                float cover = a * lerp(_Smoke * smoothstep(1, 0.45, age), 1, burn);
                float3 c = smoke * cover + fire * _Glow * burn * a * (0.75 + 0.5 * n);
                return half4(c, saturate(cover));
            }
            ENDHLSL
        }
    }
}
