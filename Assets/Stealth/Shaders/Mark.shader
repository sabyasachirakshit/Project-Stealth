Shader "Stealth/Mark"
{
    // Dirt, cracks, tyre tracks, oil and old paint laid over whatever is underneath.
    // Grey (0.5) changes nothing, darker darkens, lighter brightens, so every mark is lit exactly like the surface below it.
    Properties { _MainTex ("Marks", 2D) = "grey" {} _Strength ("Strength", Range(0, 1)) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-95" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor SrcColor, Zero One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float _Strength;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D_X(_FogOver); SAMPLER(sampler_FogOver);
            float _FogOverOn;
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; float2 k : TEXCOORD1; };  // k: strength
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float k : TEXCOORD1; float3 w : TEXCOORD2; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p); o.p = TransformWorldToHClip(o.w); o.uv = i.uv; o.k = i.k.x; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                float k = i.k * _Strength * smoothstep(75, 50, distance(i.w, _WorldSpaceCameraPos));
                if (_FogOverOn > 0.5) k *= SAMPLE_TEXTURE2D_X_LOD(_FogOver, sampler_FogOver, GetNormalizedScreenSpaceUV(i.p), 0).a; // fog hides them too
                return half4(lerp(0.5, c, k), 0);
            }
            ENDHLSL
        }
    }
}
