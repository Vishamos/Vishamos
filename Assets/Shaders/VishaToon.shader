Shader "Vishamos/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)

        [Header(Shade)]
        _ShadeColor ("Shade Color", Color) = (0.65, 0.65, 0.75, 1)
        _ShadeThreshold ("Shade Threshold", Range(0, 1)) = 0.5
        _ShadeSoftness ("Shade Softness", Range(0.001, 0.5)) = 0.03
        _AmbientStrength ("Ambient Strength", Range(0, 1)) = 0.3

        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (0.1, 0.08, 0.12, 1)
        _OutlineWidth ("Outline Width", Range(0, 10)) = 1
        _OutlineDepthOffset ("Outline Depth Offset m", Range(0, 0.1)) = 0.02

        [Header(Rim)]
        _RimColor ("Rim Color (A = Strength)", Color) = (1, 1, 1, 0.5)
        _RimWidth ("Rim Width", Range(0, 1)) = 0.3
        _RimSoftness ("Rim Softness", Range(0.001, 0.5)) = 0.05
        [Enum(Normal, 0, Silhouette, 1)] _RimMode ("Rim Mode", Float) = 1
        _RimPixelWidth ("Rim Pixel Width (Silhouette)", Range(0, 20)) = 4
        _RimDepthThreshold ("Rim Depth Threshold m (Silhouette)", Float) = 0.1

        [Header(Color Mask)]
        [NoScaleOffset] _ColorMask0 ("Color Mask 0 (RGBA = Slot 0-3)", 2D) = "black" {}
        [NoScaleOffset] _ColorMask1 ("Color Mask 1 (RGBA = Slot 4-7)", 2D) = "black" {}
        _SlotColor0 ("Slot Color 0 (A = On)", Color) = (1, 1, 1, 0)
        _SlotColor1 ("Slot Color 1 (A = On)", Color) = (1, 1, 1, 0)
        _SlotColor2 ("Slot Color 2 (A = On)", Color) = (1, 1, 1, 0)
        _SlotColor3 ("Slot Color 3 (A = On)", Color) = (1, 1, 1, 0)
        _SlotColor4 ("Slot Color 4 (A = On)", Color) = (1, 1, 1, 0)
        _SlotColor5 ("Slot Color 5 (A = On)", Color) = (1, 1, 1, 0)
        _SlotColor6 ("Slot Color 6 (A = On)", Color) = (1, 1, 1, 0)
        _SlotColor7 ("Slot Color 7 (A = On)", Color) = (1, 1, 1, 0)

        [Header(Color Mask Shade Keep)]
        _SlotBase0 ("Slot Base 0 (RGB = Base Color, A = Keep Shade)", Color) = (1, 1, 1, 0)
        _SlotBase1 ("Slot Base 1 (RGB = Base Color, A = Keep Shade)", Color) = (1, 1, 1, 0)
        _SlotBase2 ("Slot Base 2 (RGB = Base Color, A = Keep Shade)", Color) = (1, 1, 1, 0)
        _SlotBase3 ("Slot Base 3 (RGB = Base Color, A = Keep Shade)", Color) = (1, 1, 1, 0)
        _SlotBase4 ("Slot Base 4 (RGB = Base Color, A = Keep Shade)", Color) = (1, 1, 1, 0)
        _SlotBase5 ("Slot Base 5 (RGB = Base Color, A = Keep Shade)", Color) = (1, 1, 1, 0)
        _SlotBase6 ("Slot Base 6 (RGB = Base Color, A = Keep Shade)", Color) = (1, 1, 1, 0)
        _SlotBase7 ("Slot Base 7 (RGB = Base Color, A = Keep Shade)", Color) = (1, 1, 1, 0)
        _SlotShadeRatioMax ("Slot Shade Ratio Max", Range(1, 4)) = 2

        [Header(Metal)]
        [NoScaleOffset] _MetalRoughMap ("Metal Rough Map (R = Metallic, G = Roughness, sRGB off)", 2D) = "black" {}
        _SpecPowerSmooth ("Spec Power Smooth", Range(1, 512)) = 128
        _SpecPowerRough ("Spec Power Rough", Range(1, 128)) = 8
        _SpecThreshold ("Spec Threshold", Range(0, 1)) = 0.5
        _SpecSoftness ("Spec Softness", Range(0, 0.5)) = 0.05
        _SpecStrength ("Spec Strength", Range(0, 4)) = 1
        _MetalDiffuseDarken ("Metal Diffuse Darken", Range(0, 1)) = 0.3
        _ReflStrength ("Reflection Strength", Range(0, 2)) = 0.5

        [Header(Hide Mask)]
        [NoScaleOffset] _HideMask ("Hide Mask (R > 0.5 = hidden, sRGB off)", 2D) = "black" {}
        [Toggle] _HideMaskOn ("Hide Mask On", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadeColor;
            half _ShadeThreshold;
            half _ShadeSoftness;
            half _AmbientStrength;
            half4 _OutlineColor;
            float _OutlineWidth;
            float _OutlineDepthOffset;
            half4 _RimColor;
            half _RimWidth;
            half _RimSoftness;
            float _RimMode;
            float _RimPixelWidth;
            float _RimDepthThreshold;
            half4 _SlotColor0;
            half4 _SlotColor1;
            half4 _SlotColor2;
            half4 _SlotColor3;
            half4 _SlotColor4;
            half4 _SlotColor5;
            half4 _SlotColor6;
            half4 _SlotColor7;
            half4 _SlotBase0;
            half4 _SlotBase1;
            half4 _SlotBase2;
            half4 _SlotBase3;
            half4 _SlotBase4;
            half4 _SlotBase5;
            half4 _SlotBase6;
            half4 _SlotBase7;
            half _SlotShadeRatioMax;
            half _SpecPowerSmooth;
            half _SpecPowerRough;
            half _SpecThreshold;
            half _SpecSoftness;
            half _SpecStrength;
            half _MetalDiffuseDarken;
            half _ReflStrength;
            half _HideMaskOn;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ColorMask0);
        TEXTURE2D(_ColorMask1);
        TEXTURE2D(_MetalRoughMap);
        TEXTURE2D(_HideMask);
        SAMPLER(sampler_HideMask);

        // 명세 05 §8b·8c. _HideMaskOn 1이고 마스크 R > 0.5면 버린다. 모든 패스가 같이 쓴다
        void ClipHideMask(float2 uv)
        {
            half hideMask = SAMPLE_TEXTURE2D(_HideMask, sampler_HideMask, uv).r;
            clip((_HideMaskOn > 0.5h && hideMask > 0.5h) ? -1.0h : 1.0h);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardToon"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            // 명세 05 §4d. 투시 카메라 기준(직교 카메라는 깊이 선형화가 다름)
            half SilhouetteRimMask(float2 pixelPosition, float3 positionWS, half3 normalWS)
            {
                float3 normalVS = TransformWorldToViewDir(normalWS);
                float2 directionCS = mul((float2x2)UNITY_MATRIX_P, normalVS.xy) * _ScreenParams.xy;
            #if UNITY_UV_STARTS_AT_TOP
                directionCS.y = -directionCS.y;
            #endif
                float2 direction = directionCS * rsqrt(max(dot(directionCS, directionCS), 1e-8));

                float2 samplePixel = pixelPosition + direction * _RimPixelWidth;
                float2 sampleUV = saturate(GetNormalizedScreenSpaceUV(samplePixel));
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(sampleUV), _ZBufferParams);
                float selfDepth = LinearEyeDepth(positionWS, GetWorldToViewMatrix());
                return sceneDepth - selfDepth > _RimDepthThreshold ? 1.0h : 0.0h;
            }

            // 명세 05 §6g. 슬롯 알파(_SlotBaseN.a)가 0이면 슬롯 색 그대로(6b), 1이면 원래 바탕색 밝기 비율을 곱한다
            half3 SlotTarget(half4 slotColor, half4 slotBase, half originalLuminance)
            {
                half ratio = clamp(originalLuminance / max(Luminance(slotBase.rgb), 0.0001h), 0.0h, _SlotShadeRatioMax);
                return slotColor.rgb * lerp(1.0h, ratio, slotBase.a);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                ClipHideMask(input.uv);

                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;

                // 명세 05 §6b·6g. 슬롯 0→7 순서로 섞는다(번호가 큰 슬롯이 위). 슬롯 색 알파 0이면 그 슬롯은 꺼짐
                half4 mask0 = SAMPLE_TEXTURE2D(_ColorMask0, sampler_BaseMap, input.uv);
                half4 mask1 = SAMPLE_TEXTURE2D(_ColorMask1, sampler_BaseMap, input.uv);
                half originalLuminance = Luminance(albedo);
                albedo = lerp(albedo, SlotTarget(_SlotColor0, _SlotBase0, originalLuminance), mask0.r * _SlotColor0.a);
                albedo = lerp(albedo, SlotTarget(_SlotColor1, _SlotBase1, originalLuminance), mask0.g * _SlotColor1.a);
                albedo = lerp(albedo, SlotTarget(_SlotColor2, _SlotBase2, originalLuminance), mask0.b * _SlotColor2.a);
                albedo = lerp(albedo, SlotTarget(_SlotColor3, _SlotBase3, originalLuminance), mask0.a * _SlotColor3.a);
                albedo = lerp(albedo, SlotTarget(_SlotColor4, _SlotBase4, originalLuminance), mask1.r * _SlotColor4.a);
                albedo = lerp(albedo, SlotTarget(_SlotColor5, _SlotBase5, originalLuminance), mask1.g * _SlotColor5.a);
                albedo = lerp(albedo, SlotTarget(_SlotColor6, _SlotBase6, originalLuminance), mask1.b * _SlotColor6.a);
                albedo = lerp(albedo, SlotTarget(_SlotColor7, _SlotBase7, originalLuminance), mask1.a * _SlotColor7.a);

                Light mainLight = GetMainLight();
                half halfLambert = dot(normalWS, mainLight.direction) * 0.5h + 0.5h;
                half lit = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, halfLambert);
                half3 shade = lerp(_ShadeColor.rgb, half3(1, 1, 1), lit);

                // 명세 05 §7. R = metallic, G = roughness
                half2 metalRough = SAMPLE_TEXTURE2D(_MetalRoughMap, sampler_BaseMap, input.uv).rg;
                half metallic = metalRough.r;
                half roughness = metalRough.g;

                half3 diffuseAlbedo = albedo * (1.0h - metallic * _MetalDiffuseDarken);
                half3 color = diffuseAlbedo * shade * mainLight.color;
                color += diffuseAlbedo * SampleSH(normalWS) * _AmbientStrength;

                half3 halfDir = SafeNormalize(mainLight.direction + viewDirWS);
                half specPower = lerp(_SpecPowerSmooth, _SpecPowerRough, roughness);
                half specBase = pow(saturate(dot(normalWS, halfDir)), specPower);
                half specStep = smoothstep(_SpecThreshold - _SpecSoftness, _SpecThreshold + _SpecSoftness, specBase) * lit;
                color += mainLight.color * albedo * (_SpecStrength * metallic * specStep);

                half3 reflectVector = reflect(-viewDirWS, normalWS);
                half3 reflection = GlossyEnvironmentReflection(reflectVector, input.positionWS, roughness, 1.0h, GetNormalizedScreenSpaceUV(input.positionCS));
                color += reflection * albedo * (metallic * _ReflStrength);

                half rimMask;
                if (_RimMode > 0.5)
                {
                    rimMask = SilhouetteRimMask(input.positionCS.xy, input.positionWS, normalWS);
                }
                else
                {
                    half rim = 1.0h - saturate(dot(normalWS, viewDirWS));
                    half rimEdge = 1.0h - _RimWidth;
                    rimMask = smoothstep(rimEdge - _RimSoftness, rimEdge + _RimSoftness, rim);
                }
                color += _RimColor.rgb * _RimColor.a * rimMask;

                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            // _OutlineWidth 1 ≈ 1080p·FOV 60에서 약 3px. 거리 상한을 넘으면 화면상 굵기가 줄어든다
            static const float OutlineScale = 0.003;
            static const float OutlineMaxDistance = 10.0;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                if (_OutlineWidth <= 0.0)
                {
                    output.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                    return output;
                }

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float cameraDistance = min(length(GetCameraPositionWS() - positionWS), OutlineMaxDistance);
                positionWS += normalWS * (_OutlineWidth * OutlineScale * cameraDistance);
                output.positionCS = TransformWorldToHClip(positionWS);

                // 명세 05 §3d. 화면 위치는 그대로 두고 깊이만 민다
                float3 positionVS = TransformWorldToView(positionWS);
                positionVS.z -= _OutlineDepthOffset;
                float4 pushedCS = TransformWViewToHClip(positionVS);
                output.positionCS.z = pushedCS.z / pushedCS.w * output.positionCS.w;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ClipHideMask(input.uv);
                return half4(_OutlineColor.rgb, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // URP ShadowCasterPass.hlsl와 같은 정점 처리·바이어스. 조각에서 숨김 마스크(§8e)만 더한다
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv : TEXCOORD0;
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ClipHideMask(input.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            // URP DepthOnlyPass.hlsl와 같은 값. 조각에서 숨김 마스크(§8e)만 더한다
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv : TEXCOORD0;
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthOnlyFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ClipHideMask(input.uv);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // URP SimpleLitDepthNormalsPass.hlsl와 같은 값(법선 맵·알파 테스트 없음). 조각에서 숨김 마스크(§8e)만 더한다
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = half3(NormalizeNormalPerVertex(TransformObjectToWorldNormal(input.normalOS)));
                return output;
            }

            void DepthNormalsFragment(
                Varyings input
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ClipHideMask(input.uv);

                outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
