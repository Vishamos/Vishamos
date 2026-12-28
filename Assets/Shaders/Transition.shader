// 옛 그림과 새 그림을 섞어 화면에 그린다. 명세 15 x3·x6·x14∼x20. 값은 TransitionLayer가 넣는다.
// 두 그림과 빛은 모두 알파를 미리 곱한 색이다
Shader "Vishamos/Transition"
{
    Properties
    {
        [NoScaleOffset] _OldTex ("Old", 2D) = "black" {}
        [NoScaleOffset] _NewTex ("New", 2D) = "black" {}
        _Effect ("Effect (ETransitionEffect)", Float) = 1
        _Progress ("Progress", Range(0, 1)) = 0
        [HDR] _GlowColor ("Glow Color", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_RECTS 8

            TEXTURE2D(_OldTex);
            TEXTURE2D(_NewTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _GlowColor;
                float _Effect;
                float _Progress;
                float _ZTest;
            CBUFFER_END

            float _HasOld;
            float _HasNew;
            float2 _OldOffset;
            float _ViewDepth;
            float2 _Center;
            float4 _Rect; // 화면 좌표 0∼1 (xMin, yMin, xMax, yMax). 옛것과 새것을 합친 범위
            float4 _OldRects[MAX_RECTS];
            float4 _NewRects[MAX_RECTS];
            float _OldCount;
            float _NewCount;
            float _Split; // 1이면 scan을 옛 범위와 새 범위에 따로 그린다(x18a)

            struct Attributes
            {
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            // 화면을 정확히 덮고 깊이만 _ViewDepth에 둔다
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float4 depthCS = mul(UNITY_MATRIX_P, float4(0, 0, -_ViewDepth, 1));
                float2 xy = input.uv * 2 - 1;
                xy.y *= sign(UNITY_MATRIX_P._m11);
                output.positionCS = float4(xy, depthCS.z / depthCS.w, 1);
                output.uv = input.uv;
                return output;
            }

            float2 Aspect()
            {
                return float2(_ScreenParams.x / _ScreenParams.y, 1);
            }

            float4 SampleOld(float2 uv)
            {
                uv -= _OldOffset;
                return any(uv != saturate(uv)) ? 0 : _HasOld * SAMPLE_TEXTURE2D_LOD(_OldTex, sampler_LinearClamp, uv, 0);
            }

            float4 SampleNew(float2 uv)
            {
                return any(uv != saturate(uv)) ? 0 : _HasNew * SAMPLE_TEXTURE2D_LOD(_NewTex, sampler_LinearClamp, uv, 0);
            }

            float4 Over(float4 top, float4 bottom)
            {
                return top + bottom * (1 - top.a);
            }

            // 빛이 있는 자리에는 알파도 있게 한다. 옅은 빛에서 8비트 알파만 0이 되지 않게 1/255은 남긴다
            float4 AddGlow(float4 color, float amount)
            {
                float3 light = _GlowColor.rgb * max(amount, 0);
                float lit = step(0.25 / 255 / 12.92, max(light.r, max(light.g, light.b)));
                color.rgb += light * lit;
                color.a = 1 - (1 - color.a) * (1 - max(saturate(amount), lit / 255));
                return color;
            }

            float4 Hash(float2 p)
            {
                float4 q = frac(p.xyxy * float4(0.1031, 0.1030, 0.0973, 0.1099));
                q += dot(q, q.wzxy + 33.33);
                return frac((q.xxyz + q.yzzw) * q.zywx);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i).x, Hash(i + float2(1, 0)).x, f.x),
                    lerp(Hash(i + float2(0, 1)).x, Hash(i + float2(1, 1)).x, f.x), f.y);
            }

            float Ease(float t)
            {
                return t * t * (3 - 2 * t);
            }

            // 멀어질수록 0이 되고 끝이 잘려 보이지 않는 빛
            float Falloff(float distance, float width)
            {
                float x = saturate(1 - abs(distance) / width);
                return x * x;
            }

            float4 Fade(float2 uv, float t)
            {
                return lerp(SampleOld(uv), SampleNew(uv), Ease(t));
            }

            float4 Dissolve(float2 uv, float t)
            {
                const float edge = 0.07;
                float2 p = (uv - _Rect.xy) * Aspect() / max(_Rect.w - _Rect.y, 0.05);
                float n = Noise(p * 7) * 0.55 + Noise(p * 17 + 31) * 0.3 + Noise(p * 41 + 7) * 0.15;
                n = saturate((n - 0.15) / 0.7);
                float d = n - lerp(-edge, 1 + edge, t); // 0보다 작으면 다 탄 자리
                float4 old = SampleOld(uv);
                float4 fresh = SampleNew(uv);
                old.rgb *= lerp(0.25, 1, smoothstep(0, edge * 2, d));
                float4 color = lerp(fresh, old, smoothstep(0, 0.012, d));
                return AddGlow(color, Falloff(d - 0.005, edge * 0.6) * max(old.a, fresh.a));
            }

            float4 Iris(float2 uv, float t)
            {
                float2 v = (uv - _Center) * Aspect();
                float2 corner = max(_Center, 1 - _Center) * Aspect();
                float angle = atan2(v.y, v.x);
                float wave = 0.010 * sin(angle * 7 + t * 9) + 0.006 * sin(angle * 12 - t * 13);
                float radius = lerp(-0.08, length(corner) + 0.12, Ease(t));
                float d = length(v) + wave * saturate(radius * 5) - radius;
                float4 color = lerp(SampleNew(uv), SampleOld(uv), smoothstep(-0.0015, 0.0015, d));
                return AddGlow(color, Falloff(d, 0.014) + 0.35 * Falloff(d, 0.07));
            }

            float4 ScanLine(float2 uv, float t, float4 rect, float showOld, float showNew, out float light)
            {
                float height = max(rect.w - rect.y, 0.02);
                float band = height * 0.16;
                float y = lerp(rect.y - band, rect.w + band, t);

                float2 cellSize = height / 44 / Aspect();
                float2 cell = floor(uv / cellSize);
                float4 random = Hash(cell);
                float cellY = (cell.y + 0.5) * cellSize.y;
                float near = saturate(1 - abs(cellY - y) / band);
                near *= near;

                float2 shift = (random.xy - 0.5) * float2(0.10, 0.05) * height * near / Aspect();
                float2 p = uv + shift;
                float4 color = cellY + (random.w - 0.5) * band * 0.7 < y ? showNew * SampleNew(p) : showOld * SampleOld(p);
                color *= 1 - step(random.z, near * 0.45) * saturate(near * 3);

                float glow = near * color.a * (0.25 + 0.75 * random.x);
                float inside = smoothstep(rect.x - 0.03, rect.x + 0.03, uv.x) * (1 - smoothstep(rect.z - 0.03, rect.z + 0.03, uv.x));
                float ends = smoothstep(0, 0.08, t) * (1 - smoothstep(0.92, 1, t));
                float beam = Falloff(uv.y - y, height * 0.012) + 0.18 * Falloff(uv.y - y, height * 0.07);
                light = glow + beam * inside * ends;
                return color;
            }

            float4 Scan(float2 uv, float t)
            {
                float light;
                float4 color;
                if (_Split < 0.5)
                {
                    color = ScanLine(uv, t, _Rect, 1, 1, light);
                }
                else
                {
                    float oldLight;
                    float4 old = ScanLine(uv, t, _OldRects[0], 1, 0, oldLight);
                    color = Over(ScanLine(uv, t, _NewRects[0], 0, 1, light), old);
                    light = max(light, oldLight);
                }
                return AddGlow(color, light);
            }

            // 물체마다 자기 가운데를 기준으로 크기를 바꾼다. 겹친 자리는 알파가 큰 쪽(크기 1이면 원래 그림과 같다)
            float4 Scaled(float2 uv, float4 rects[MAX_RECTS], float count, float scale, bool old)
            {
                float4 best = 0;
                for (int i = 0; i < (int)count; i++)
                {
                    float4 rect = rects[i];
                    float2 center = (rect.xy + rect.zw) * 0.5;
                    float2 p = center + (uv - center) / max(scale, 1e-3);
                    if (any(p < rect.xy - 0.004) || any(p > rect.zw + 0.004))
                        continue;
                    float4 color = old ? SampleOld(p) : SampleNew(p);
                    if (color.a > best.a)
                        best = color;
                }
                return best;
            }

            float Sparks(float2 uv, float4 rect, float t)
            {
                const float spokes = 12;
                float2 v = (uv - (rect.xy + rect.zw) * 0.5) * Aspect();
                float2 size = (rect.zw - rect.xy) * Aspect();
                float reach = clamp(max(size.x, size.y) * 0.5, 0.02, 0.5);
                float distance = length(v) / reach;
                float turn = atan2(v.y, v.x) / TWO_PI * spokes;
                float random = Hash(float2(floor(turn + spokes), 3)).x;
                float side = distance * sin((frac(turn) - 0.5) * TWO_PI / spokes);
                float grow = 1 - (1 - t) * (1 - t);
                float head = lerp(0.55, 1.25 + 0.25 * random, grow);
                float tail = lerp(0.5, head, grow * grow);
                float along = smoothstep(tail - 0.02, tail + 0.02, distance) * (1 - smoothstep(head - 0.06, head, distance));
                return along * Falloff(side, 0.035) * (1 - t) * 2;
            }

            float4 Pop(float2 uv, float t)
            {
                float leave = saturate(t / 0.45);
                float shrink = 1 - leave * leave;
                float enter = saturate((t - 0.3) / 0.7);
                float back = enter - 1;
                float grow = lerp(0.25, 1, 1 + 2.7 * back * back * back + 1.7 * back * back);
                float4 old = Scaled(uv, _OldRects, _OldCount, shrink, true) * (1 - smoothstep(0.7, 1, leave));
                float4 fresh = Scaled(uv, _NewRects, _NewCount, grow, false) * smoothstep(0, 0.2, enter);

                float sparks = 0;
                float burst = saturate((t - 0.2) / 0.8);
                bool hasNew = _NewCount > 0;
                for (int i = 0; i < (int)(hasNew ? _NewCount : _OldCount); i++)
                    sparks = max(sparks, Sparks(uv, hasNew ? _NewRects[i] : _OldRects[i], burst));
                return AddGlow(Over(fresh, old), sparks * step(0.2, t));
            }

            float4 Flash(float2 uv, float t)
            {
                float morph = smoothstep(0.35, 0.6, t);
                float heat = smoothstep(0, 0.3, t) * (1 - smoothstep(0.6, 1, t));
                float4 color = lerp(SampleOld(uv), SampleNew(uv), morph);

                float2 radius = clamp((_Rect.w - _Rect.y) * 0.08, 0.008, 0.03) / Aspect();
                float halo = 0;
                for (int i = 0; i < 16; i++)
                {
                    float2 direction;
                    sincos(i * 2.39996, direction.y, direction.x);
                    float2 p = uv + direction * radius * sqrt((i + 0.5) / 16);
                    halo += lerp(SampleOld(p).a, SampleNew(p).a, morph);
                }
                halo /= 16;

                float3 light = lerp(_GlowColor.rgb, Max3(_GlowColor.r, _GlowColor.g, _GlowColor.b), 0.35);
                color.rgb = lerp(color.rgb, light * color.a, heat);
                return AddGlow(color, halo * halo * heat * (1 - color.a));
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float t = _Progress;
                if (t <= 0)
                    return SampleOld(uv);
                if (_Effect < 1.5)
                    return Fade(uv, t);
                if (_Effect < 2.5)
                    return Dissolve(uv, t);
                if (_Effect < 3.5)
                    return Iris(uv, t);
                if (_Effect < 4.5)
                    return Scan(uv, t);
                if (_Effect < 5.5)
                    return Pop(uv, t);
                return Flash(uv, t);
            }
            ENDHLSL
        }
    }
}
