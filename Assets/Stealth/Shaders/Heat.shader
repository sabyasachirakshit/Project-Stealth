Shader "Stealth/Heat"
{
    // Body heat for thermal vision: white-hot in the middle, orange at the edges.
    // Behind walls the same body shows as a dimmer, flatter shape, and fades out with distance.
    Properties
    {
        _Hot ("Hot", Range(0, 1)) = 1
        _Through ("Strength through walls", Range(0, 1)) = 0.72
        _Reach ("Reach through walls (m)", Float) = 85
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    CBUFFER_START(UnityPerMaterial)
    half _Hot, _Through;
    float _Reach;
    CBUFFER_END
    struct A { float4 p : POSITION; float3 n : NORMAL; };
    struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; };
    V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); return o; }
    half3 Ramp(half f)
    {
        half3 c = lerp(half3(0.55, 0.04, 0.28), half3(1.0, 0.36, 0.05), smoothstep(0.05, 0.4, f));
        c = lerp(c, half3(1.0, 0.86, 0.3), smoothstep(0.35, 0.72, f));
        return lerp(c, half3(1.0, 1.0, 0.92), smoothstep(0.7, 1.0, f));
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+450" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Through walls"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp NotEqual Pass Replace }
            ZWrite Off
            ZTest Greater
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                float dist = i.p.w;
                float scene = LinearEyeDepth(SampleSceneDepth(i.p.xy / _ScaledScreenParams.xy), _ZBufferParams);
                clip(dist - scene - 0.6); // his own arms and gear are not a wall
                half f = saturate(dot(normalize(i.n), normalize(GetWorldSpaceViewDir(i.w)))) * _Hot;
                half fade = saturate((_Reach - dist) / (_Reach * 0.35));
                return half4(Ramp(f * 0.72) * 1.25, _Through * fade);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Heat"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            ZTest LEqual
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                half f = saturate(dot(normalize(i.n), normalize(GetWorldSpaceViewDir(i.w)))) * _Hot;
                return half4(Ramp(f) * 1.5, 1);
            }
            ENDHLSL
        }
    }
}
