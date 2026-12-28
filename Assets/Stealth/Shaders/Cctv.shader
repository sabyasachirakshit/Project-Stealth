Shader "Stealth/Cctv"
{
    // Makes a clean picture look like a cheap night camera: little colour, scan lines, noise, dark corners.
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Glitch ("Glitch", Range(0, 1)) = 0
        _Gain ("Gain", Float) = 2.6
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _Color; float _Glitch, _Gain;
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            V vert(appdata_full i) { V o; o.p = UnityObjectToClipPos(i.vertex); o.uv = i.texcoord.xy; o.c = i.color * _Color; return o; }
            float H(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float4 frag(V i) : SV_Target
            {
                float t = floor(_Time.y * 24);
                float2 q = i.uv * 2 - 1;
                float2 uv = 0.5 + q * (1 + 0.035 * dot(q, q)) * 0.5 / 1.03;
                float band = step(0.985 - _Glitch * 0.4, H(float2(floor(uv.y * 36), t)));
                uv.x += (H(float2(floor(uv.y * 240), t)) - 0.5) * (0.0016 + band * (0.012 + 0.16 * _Glitch));
                float3 c = float3(tex2D(_MainTex, uv + float2(0.0012, 0)).r, tex2D(_MainTex, uv).g, tex2D(_MainTex, uv - float2(0.0012, 0)).b);
                float g = dot(c, float3(0.3, 0.59, 0.11));
                c = lerp(g.xxx * float3(0.86, 1.0, 0.94), c, 0.28) * _Gain;
                c = pow(max(c, 0), 1.25);
                c = c / (0.55 + c) * 1.12;
                c += (H(uv * 700 + t) - 0.5) * (0.07 + _Glitch * 0.8);
                c *= 0.90 + 0.10 * sin(uv.y * 1200);
                c *= 1 + 0.05 * smoothstep(0.06, 0, abs(frac(uv.y - _Time.y * 0.11) - 0.5));
                c *= 1 - 0.42 * dot(q, q) * 0.5;
                if (any(uv < 0) || any(uv > 1)) c = 0;
                return float4(max(c, 0.012), i.c.a);
            }
            ENDHLSL
        }
    }
}
