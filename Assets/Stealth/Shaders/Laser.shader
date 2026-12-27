Shader "Stealth/Laser"
{
    // Beam (uv.x across, uv.y metres along) and dot (_Dot = 1). Rain and mist make the beam sparkle.
    Properties { [HDR] _Color ("Colour", Color) = (4, 0.1, 0.1, 1) _Dot ("Dot", Float) = 0 _Over ("Depth test", Float) = 4 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+30" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest [_Over]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Dot, _Over;
            CBUFFER_END
            float _RainAmount;
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; return o; }
            float H(float n) { return frac(sin(n * 91.7) * 43758.5453); }
            half4 frag(V i) : SV_Target
            {
                if (_Dot > 0.5)
                {
                    float2 q = i.uv * 2 - 1;
                    float r = length(q);
                    float speckle = 0.75 + 0.5 * H(floor(i.uv.x * 26) + 57 * floor(i.uv.y * 26) + floor(_Time.y * 14));
                    float core = smoothstep(0.30, 0.10, r), halo = pow(saturate(1 - r), 3) * 0.30;
                    float3 c = _Color.rgb * (core * 1.6 * speckle + halo) + core * core * 0.9;
                    return half4(c, 0);
                }
                float across = abs(i.uv.x * 2 - 1);
                float line_ = pow(saturate(1 - across), 2.2);
                float along = i.uv.y;
                float cell = floor(along * 34), tick = floor(_Time.y * 22);
                float drops = step(1 - 0.10 * _RainAmount, H(cell + tick * 13.1)) * 2.4;
                float mist = 0.5 + 0.5 * sin(along * 1.7 + _Time.y * 0.9) * sin(along * 0.61 - _Time.y * 0.4);
                float fade = exp(-along * 0.035) * smoothstep(0, 0.12, along);
                return half4(_Color.rgb * line_ * fade * (0.100 + 0.080 * mist + drops * 0.16), 0);
            }
            ENDHLSL
        }
    }
}
