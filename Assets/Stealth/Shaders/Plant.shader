Shader "Stealth/Plant"
{
    // URP Lit for things that grow. Trees lean and their needles tremble; grass bows to the wind and to your legs.
    Properties
    {
        [MainTexture] _BaseMap ("Base", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.1
        _Cutoff ("Cutoff", Range(0, 1)) = 0.4
        _ClearCoatMask ("Lean (m at 10 m height)", Range(0, 2)) = 0.3
        _ClearCoatSmoothness ("Tremble (m)", Range(0, 0.2)) = 0.02
        _Parallax ("1 = grass", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [HideInInspector] _AlphaClip ("Clip", Float) = 0
        [HideInInspector] _Metallic ("Metallic", Float) = 0
        [HideInInspector] _SpecColor ("Spec", Color) = (0.2, 0.2, 0.2, 1)
        [HideInInspector][HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        [HideInInspector] _OcclusionStrength ("Occlusion", Float) = 1
        [HideInInspector] _DetailAlbedoMapScale ("DA", Float) = 1
        [HideInInspector] _DetailNormalMapScale ("DN", Float) = 1
        [HideInInspector] _DetailAlbedoMap ("DAM", 2D) = "linearGrey" {}
    }
    HLSLINCLUDE
    #pragma target 4.5
    ENDHLSL
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            // leaves do not shine like plastic
            #define _SPECULARHIGHLIGHTS_OFF
            #define _ENVIRONMENTREFLECTIONS_OFF
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "Assets/Stealth/Shaders/Wind.hlsl"
            Varyings Vert(Attributes input) { UNITY_SETUP_INSTANCE_ID(input); input.positionOS.xyz = Sway(input.positionOS.xyz); return LitPassVertex(input); }
            // Needles let light through. Look towards the sun and the rims of the boughs light up.
            void Frag(Varyings input, out half4 colour : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
            #endif
            )
            {
                LitPassFragment(input, colour
                #ifdef _WRITE_RENDERING_LAYERS
                    , layers
                #endif
                );
                #if defined(_ALPHATEST_ON) && defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half through = pow(saturate(dot(V, -normalize(sun.direction + input.normalWS * 0.30))), 5) * 0.42 + 0.05 * saturate(dot(-input.normalWS, sun.direction));
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half3 glow = base * half3(1.15, 1.25, 0.45) * sun.color * (sun.shadowAttenuation * through);
                colour.rgb += glow * exp(-distance(input.positionWS, _WorldSpaceCameraPos) * 0.012);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            #include "Assets/Stealth/Shaders/Wind.hlsl"
            Varyings Vert(Attributes input) { UNITY_SETUP_INSTANCE_ID(input); input.positionOS.xyz = Sway(input.positionOS.xyz); return ShadowPassVertex(input); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            #include "Assets/Stealth/Shaders/Wind.hlsl"
            Varyings Vert(Attributes input) { UNITY_SETUP_INSTANCE_ID(input); input.position.xyz = Sway(input.position.xyz); return DepthOnlyVertex(input); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _NORMALMAP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            #include "Assets/Stealth/Shaders/Wind.hlsl"
            Varyings Vert(Attributes input) { UNITY_SETUP_INSTANCE_ID(input); input.positionOS.xyz = Sway(input.positionOS.xyz); return DepthNormalsVertex(input); }
            ENDHLSL
        }
    }
}
