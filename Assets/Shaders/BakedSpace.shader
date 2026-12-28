// 미리 구운 조명을 쓰는 공간 셰이더. 방 조명과 불빛을 따로 구워 불빛만 일렁인다. 명세 09 §1d
Shader "Vishamos/BakedSpace"
{
    Properties
    {
        [MainTexture] _BaseMap ("그림", 2D) = "white" {}
        [MainColor] _BaseColor ("색", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("노멀", 2D) = "bump" {}
        _BumpScale ("노멀 세기", Range(0, 2)) = 0.7
        [Header(Baked Light)]
        [NoScaleOffset] _RoomMap ("방 조명(UV2)", 2D) = "white" {}
        [NoScaleOffset] _FireMap ("불빛(UV2)", 2D) = "black" {}
        _RoomGain ("방 조명 밝기", Range(0, 5)) = 1
        _FireGain ("불빛 밝기", Range(0, 5)) = 1
        _FirePosition ("불 위치(공간 루트 기준)", Vector) = (3, 0.6, -1.95, 0)
        _ShadowStrength ("캐릭터 그림자 세기", Range(0, 1)) = 0.45
        [Header(Emission)]
        [HDR] _EmissionColor ("발광(그림에 곱함)", Color) = (0, 0, 0, 1)
        _EmissionFlicker ("발광의 일렁임", Range(0, 3)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            float4 _FirePosition;
            half _BumpScale;
            half _RoomGain;
            half _FireGain;
            half _ShadowStrength;
            half _EmissionFlicker;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_RoomMap); SAMPLER(sampler_RoomMap);
            TEXTURE2D(_FireMap); SAMPLER(sampler_FireMap);
            float _SpaceFlicker; // SpaceFire가 넣는 전역 값. 0이면 구운 밝기 그대로

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 bakedUV : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 bakedUV : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half3 normalWS : TEXCOORD3;
                half4 tangentWS : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.bakedUV = input.bakedUV;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                return output;
            }

            // 구운 빛에는 노멀맵이 없으므로, 빛이 오는 쪽과의 각도 차이만 곱한다
            half Relief(half3 bumped, half3 flatNormal, half3 toLight)
            {
                return (saturate(dot(bumped, toLight)) + 0.5) / (saturate(dot(flatNormal, toLight)) + 0.5);
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half3 normal = normalize(input.normalWS);
                half3 tangent = normalize(input.tangentWS.xyz);
                half3 bitangent = cross(normal, tangent) * input.tangentWS.w;
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half3 bumped = normalize(bump.x * tangent + bump.y * bitangent + bump.z * normal);

                half3 room = SAMPLE_TEXTURE2D(_RoomMap, sampler_RoomMap, input.bakedUV).rgb * _RoomGain;
                half3 fire = SAMPLE_TEXTURE2D(_FireMap, sampler_FireMap, input.bakedUV).rgb * _FireGain;
                room *= Relief(bumped, normal, normalize(half3(0.2, 0.8, 0.5)));
                fire *= Relief(bumped, normal, normalize(_FirePosition.xyz - input.positionWS)) * max(0, 1 + _SpaceFlicker);

                half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(input.positionWS));
                half3 color = albedo * (room + fire) * lerp(1, shadow, _ShadowStrength);
                color += albedo * _EmissionColor.rgb * max(0, 1 + _SpaceFlicker * _EmissionFlicker);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            float4 vert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, TransformObjectToWorldNormal(normalOS), _LightDirection));
                return ApplyShadowClamping(positionCS);
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }

            half4 frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
