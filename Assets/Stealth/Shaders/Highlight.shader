Shader "Stealth/Highlight"
{
    // What a grenade will reach: a warm rim over the things themselves (_Line = 0), and the dotted path and circle (_Line = 1).
    Properties
    {
        [HDR] _Color ("Colour", Color) = (3, 1.2, 0.2, 1)
        _Line ("Line", Float) = 0
        _Dash ("Metres per dash", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+40" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Line, _Dash;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float2 uv : TEXCOORD2; half4 c : COLOR; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.c = i.c; return o;
            }
            half4 frag(V i) : SV_Target
            {
                if (_Line > 0.5)
                {
                    float across = abs(i.uv.y * 2 - 1);
                    float run = frac(i.uv.x / _Dash - _Time.y * 1.6);
                    float dash = _Dash > 0 ? smoothstep(0.62, 0.52, run) * smoothstep(0, 0.08, run) : 1;
                    return half4(_Color.rgb, i.c.a * dash * smoothstep(1, 0.55, across));
                }
                half rim = 1 - saturate(abs(dot(normalize(i.n), normalize(GetWorldSpaceViewDir(i.w)))));
                half beat = 0.75 + 0.25 * sin(_Time.y * 7);
                return half4(_Color.rgb, (0.10 + 0.75 * rim * rim) * beat);
            }
            ENDHLSL
        }
    }
}
