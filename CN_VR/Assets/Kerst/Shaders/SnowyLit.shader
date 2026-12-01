// URP/Lit met een sneeuwlaag op alles wat naar boven wijst (daken, stoepen, takken, auto's).
// Gebruikt exact dezelfde materiaal-eigenschappen (en dezelfde UnityPerMaterial-buffer) als URP/Lit,
// dus een materiaal kan zonder verlies heen en weer tussen "Universal Render Pipeline/Lit" en deze shader,
// en de SRP Batcher blijft werken. Gebakken lightmaps blijven gewoon gelden: de sneeuw vangt het lantaarnlicht.
//
// De sneeuw-instellingen hergebruiken ongebruikte Lit-eigenschappen:
//   _ClearCoatMask        = hoeveel sneeuw (0 = geen, 1 = ook op schuine vlakken)
//   _ClearCoatSmoothness  = kale plekken (0 = dicht pak sneeuw, 1 = veel ondergrond zichtbaar)
//   _DetailAlbedoMapScale = schaal van de ruis in wereldmeters
//   _DetailAlbedoMap      = ruistextuur (R = grote vlekken, G = fijne korrel)
Shader "CN/SnowyLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}
        _BumpScale("Normal Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}
        _Parallax("Parallax (unused)", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Height Map (unused)", 2D) = "black" {}
        _OcclusionStrength("Occlusion", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}

        [Header(Sneeuw)]
        _ClearCoatMask("Sneeuw: hoeveelheid", Range(0.0, 1.0)) = 0.85
        _ClearCoatSmoothness("Sneeuw: kale plekken", Range(0.0, 1.0)) = 0.15
        _DetailAlbedoMapScale("Sneeuw: ruisschaal", Range(0.01, 2.0)) = 0.25
        _DetailAlbedoMap("Sneeuw: ruis (R vlekken, G korrel)", 2D) = "gray" {}

        [HideInInspector] _DetailMask("Detail Mask", 2D) = "white" {}
        [HideInInspector] _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        [HideInInspector] [Normal] _DetailNormalMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _Surface("__surface", Float) = 0.0
        [HideInInspector] _Blend("__blend", Float) = 0.0
        [HideInInspector] _Cull("__cull", Float) = 2.0
        [HideInInspector] [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
        [HideInInspector] [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        [HideInInspector] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [HideInInspector] _EnvironmentReflections("Environment Reflections", Float) = 1.0
        [HideInInspector] _WorkflowMode("WorkflowMode", Float) = 1.0
        [HideInInspector] _QueueOffset("Queue offset", Float) = 0.0
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]
            AlphaToMask[_AlphaToMask]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex LitPassVertex
            #pragma fragment SnowLitFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
            #pragma shader_feature_local_fragment _SPECULAR_SETUP

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            // De sneeuw gebruikt de wereldpositie voor de ruis, dus die moet altijd mee naar de fragment shader.
            #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            void SnowLitFragment(
                Varyings input
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData;
                InitializeStandardLitSurfaceData(input.uv, surfaceData);

                // ---- Sneeuw ----
                half amount = _ClearCoatMask;
                half up = normalize(input.normalWS.xyz).y;
                float2 nuv = input.positionWS.xz * _DetailAlbedoMapScale;
                half3 n1 = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, nuv).rgb;
                half nBig = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, nuv * 0.173 + 0.37).r;
                // Vanaf welke helling er sneeuw blijft liggen; de ruis maakt de rand rafelig.
                half threshold = lerp(1.05h, 0.2h, amount);
                half snow = smoothstep(threshold - 0.12h, threshold + 0.12h, up + (n1.r - 0.5h) * 0.3h);
                // Kale plekken (platgereden weg, weggewaaide sneeuw).
                half bare = smoothstep(0.42h, 0.62h, nBig * 0.65h + n1.r * 0.35h);
                snow *= saturate(1.0h - bare * _ClearCoatSmoothness * 1.6h) * step(0.001h, amount);

                half3 snowColor = half3(0.80h, 0.85h, 0.93h) * (0.86h + 0.2h * n1.g);
                surfaceData.albedo = lerp(surfaceData.albedo, snowColor, snow);
                surfaceData.metallic *= (1.0h - snow);
                surfaceData.specular = lerp(surfaceData.specular, half3(0.04h, 0.04h, 0.04h), snow);
                surfaceData.smoothness = lerp(surfaceData.smoothness, 0.22h + 0.2h * n1.g, snow);
                surfaceData.emission *= (1.0h - snow);
                // Zwakke blauwe gloed: sneeuw blijft in het donker leesbaar, zoals onder maanlicht.
                surfaceData.emission += snow * half3(0.018h, 0.026h, 0.044h);
                surfaceData.normalTS = normalize(lerp(surfaceData.normalTS, half3(0.0h, 0.0h, 1.0h), snow * 0.85h));

                InputData inputData;
                InitializeInputData(input, surfaceData.normalTS, inputData);
                SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

                InitializeBakedGIData(input, inputData);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));
                outColor = color;

            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
    }

    FallBack "Universal Render Pipeline/Lit"
}
