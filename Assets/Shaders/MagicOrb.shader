// 마법구: 어둡고 반투명한 속 + 시선과 면의 각도로 빛나는 림 + 표면 일렁임. 명세 10 w68
Shader "Vishamos/MagicOrb"
{
    Properties
    {
        [Header(Core)]
        _CoreColor ("속 색(알파 = 불투명도)", Color) = (0.07, 0.01, 0.16, 0.6)
        [Header(Rim)]
        [HDR] _RimColor ("림 색", Color) = (1.5, 0.35, 2.6, 1)
        _RimPower ("림 좁기", Range(0.5, 8)) = 2.4
        _RimIntensity ("림 세기", Range(0, 5)) = 1
        [Header(Flow)]
        [HDR] _FlowColor ("일렁임 색", Color) = (0.55, 0.12, 1.1, 1)
        _FlowScale ("일렁임 무늬 크기", Range(1, 20)) = 5
        _FlowSpeed ("일렁임 속도", Range(0, 5)) = 0.7
        _FlowAmount ("일렁임 세기", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            // 색은 알파를 미리 곱해 내보낸다. 림은 뒤 배경에 더해지고 속은 배경을 가린다
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _RimColor;
                half4 _FlowColor;
                half _RimPower;
                half _RimIntensity;
                float _FlowScale;
                float _FlowSpeed;
                half _FlowAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 directionOS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.directionOS = input.normalOS;
                return output;
            }

            half Flow(float3 p, float t)
            {
                p += 0.6 * sin(p.yzx * 1.7 + float3(t, t * 1.3, -t * 0.8));
                p += 0.4 * sin(p.zxy * 2.9 - float3(t * 0.7, -t, t * 1.1));
                half wave = sin(p.x) * sin(p.y) + sin(p.y) * sin(p.z) + sin(p.z) * sin(p.x);
                return smoothstep(0.55, 0.0, abs(wave));
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = saturate(dot(normal, view));
                half rim = pow(1.0 - facing, _RimPower);
                half flow = Flow(normalize(input.directionOS) * _FlowScale, _Time.y * _FlowSpeed) * _FlowAmount;

                half3 glow = _RimColor.rgb * rim * _RimIntensity * (1.0 + flow) + _FlowColor.rgb * flow;
                half alpha = saturate(_CoreColor.a + rim * 0.4);
                return half4(_CoreColor.rgb * _CoreColor.a + glow, alpha);
            }
            ENDHLSL
        }
    }
}
