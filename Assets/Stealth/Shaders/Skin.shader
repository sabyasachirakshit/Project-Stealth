Shader "Stealth/Skin"
{
    // URP Lit plus light that soaks into skin: a soft red edge where light ends, and a glow through thin parts.
    // Mask map: blue = how much is skin, green = occlusion, alpha = smoothness.
    Properties
    {
        [MainTexture] _BaseMap ("Base", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _OcclusionMap ("Mask", 2D) = "white" {}
        _MetallicGlossMap ("Smoothness (A)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _OcclusionStrength ("Occlusion", Range(0, 1)) = 1
        _ClearCoatMask ("Scatter", Range(0, 1)) = 1
        [HideInInspector] _Metallic ("Metallic", Float) = 0
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
        [HideInInspector] _SpecColor ("Spec", Color) = (0.2, 0.2, 0.2, 1)
        [HideInInspector][HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        [HideInInspector] _Parallax ("Parallax", Float) = 0
        [HideInInspector] _ClearCoatSmoothness ("CCS", Float) = 0
        [HideInInspector] _DetailAlbedoMapScale ("DA", Float) = 1
        [HideInInspector] _DetailNormalMapScale ("DN", Float) = 1
        [HideInInspector] _DetailAlbedoMap ("DAM", 2D) = "linearGrey" {}
        [HideInInspector] _Blend ("Blend", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex LitPassVertex
            #pragma fragment SkinFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            half3 Scatter(Light light, half3 n, half3 v, half3 albedo, half amount)
            {
                half ndl = dot(n, light.direction);
                half3 w = half3(0.42, 0.16, 0.09) * amount;
                half3 soft = saturate((ndl + w) / (1 + w)) / (1 + w * 0.6);
                half3 extra = max(0, soft - saturate(ndl));
                half through = pow(saturate(dot(v, -normalize(light.direction + n * 0.35))), 5) * 0.30 * amount;
                half shade = lerp(light.shadowAttenuation, 1, 0.15);
                return albedo * light.color * (light.distanceAttenuation * shade) * (extra + through * half3(1, 0.28, 0.14));
            }

            half4 SkinFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SurfaceData s;
                InitializeStandardLitSurfaceData(input.uv, s);
                half skin = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.uv).b * _ClearCoatMask;
                s.metallic = 0;
                s.clearCoatMask = 0;
                InputData inputData;
                InitializeInputData(input, s.normalTS, inputData);
                InitializeBakedGIData(input, inputData);
                half4 c = UniversalFragmentPBR(inputData, s, false, true, false, false, true, false, true);
                if (skin > 0.01)
                {
                    half4 shadowMask = CalculateShadowMask(inputData);
                    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, s, false);
                    uint layers = GetMeshRenderingLayer();
                    half3 n = inputData.normalWS, v = inputData.viewDirectionWS;
                    Light mainLight = GetMainLight(inputData, shadowMask, ao, true, false);
                    half3 add = 0;
                    if (IsMatchingLightLayer(mainLight, layers)) add += Scatter(mainLight, n, v, s.albedo, skin);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao, true, false);
                        if (IsMatchingLightLayer(light, layers)) add += Scatter(light, n, v, s.albedo, skin);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao, true, false);
                        if (IsMatchingLightLayer(light, layers)) add += Scatter(light, n, v, s.albedo, skin);
                    LIGHT_LOOP_END
                #endif
                    // light from the sky also spreads a little inside the skin
                    add += s.albedo * inputData.bakedGI * half3(0.16, 0.05, 0.03) * skin;
                    c.rgb += add * s.occlusion;
                }
                c.rgb = BlendDistanceFog(c.rgb, input.positionCS);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
