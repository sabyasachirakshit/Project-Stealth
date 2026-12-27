Shader "Stealth/XRay"
{
    // Outline glow for tagged guards, drawn only where something hides them.
    Properties { [HDR] _Color ("Color", Color) = (1, 0.25, 0.12, 1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+50" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "XRay"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            // Guards you can see mark their pixels (GuardMask); the glow skips those and never adds up.
            Stencil { Ref 32 ReadMask 32 WriteMask 32 Comp NotEqual Pass Replace }
            ZWrite Off
            ZTest Greater
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target
            {
                // Only where something else is well in front of him; his own arms and vest do not count.
                float scene = LinearEyeDepth(SampleSceneDepth(i.p.xy / _ScaledScreenParams.xy), _ZBufferParams);
                clip(i.p.w - scene - 0.75);
                half rim = 1 - saturate(dot(normalize(i.n), normalize(GetWorldSpaceViewDir(i.w))));
                return half4(_Color.rgb, _Color.a * (0.45 + rim * 0.4));
            }
            ENDHLSL
        }
    }
}
