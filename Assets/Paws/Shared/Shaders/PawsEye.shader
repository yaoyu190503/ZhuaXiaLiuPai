// 眼珠：眼白、虹膜、瞳孔和高光都在这里画，边缘永远是圆的。网格是半径 1 的球，+Z 是看的方向。
// 高光跟着“谁在看它”走，不跟眼珠转，所以眼珠一动，高光在上面滑，看着是湿的、活的。
Shader "Paws/Eye"
{
    Properties
    {
        _BaseColor ("眼白", Color) = (.98,.96,.90,1)
        _Iris ("虹膜", Color) = (.5,.3,.15,1)
        _IrisSize ("虹膜多大（弧度）", Float) = .7
        _Pupil ("瞳孔多大（弧度）", Float) = .4
        _PupilWide ("瞳孔横向比例", Float) = 1
        _Lid ("上眼皮边缘的高度 -1..1", Float) = .7
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Eye" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Iris; float _IrisSize, _Pupil, _PupilWide, _Lid;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float3 os : TEXCOORD1; float3 n : TEXCOORD2; };
            V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.ws); o.os = i.pos.xyz; o.n = TransformObjectToWorldNormal(i.n); return o; }

            // 眼窝里不会全黑：影子只吃掉一半
            half3 Shade(Light l, half3 n) { return l.color * l.distanceAttenuation * lerp(.5, 1, l.shadowAttenuation) * saturate((dot(n, l.direction) + .30) / 1.30); }
            float Dot(float2 g, float2 at, float r) { float d = length(g - at), w = max(fwidth(d), .004); return 1 - smoothstep(r - w, r + w, d); }

            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.os), n = normalize(i.n), v = GetWorldSpaceNormalizeViewDir(i.ws); float ang = acos(clamp(d.z, -1, 1)), t = ang / _IrisSize, aa = max(fwidth(t), .01);
                // 从看它的人那边算左右上下
                float3 right = normalize(cross(float3(0, 1, 0), -v) + float3(1e-4, 0, 0)), up = cross(-v, right); float2 g = float2(dot(n, right), dot(n, up));

                half3 white = _BaseColor.rgb * lerp(1, .74, smoothstep(.75, 1.5, ang));
                float a = atan2(d.y, d.x), fibre = sin(a * 23) * .5 + sin(a * 41 + 1.7) * .3 + sin(a * 67 + .4) * .2, low = saturate(.5 - d.y / max(.1, sin(min(_IrisSize, 1.5))) * .62);
                half3 iris = _Iris.rgb * lerp(.62, 1.55, low * low) * (1 + .12 * fibre * smoothstep(.35, .8, t)); // 下半圈亮，像光从上面透进来
                float pr = length(float2(d.x / _PupilWide, d.y)) / sin(_Pupil), pa = max(fwidth(pr), .01); iris *= 1 + .35 * smoothstep(1.5, 1.05, pr); iris *= lerp(1, .26, smoothstep(.74, 1, t)); // 外圈一道深边
                half3 c = lerp(white, iris, 1 - smoothstep(1 - aa, 1 + aa, t)); c = lerp(c, half3(.045, .030, .050), (1 - smoothstep(1 - pa, 1 + pa, pr)) * step(0, d.z));
                c *= lerp(1, .52, smoothstep(_Lid - .42, _Lid + .04, g.y)); // 上眼皮压下来的影子

                InputData inputData = (InputData)0; inputData.positionWS = i.ws; inputData.normalWS = n; inputData.viewDirectionWS = v; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    inputData.shadowCoord = float4(inputData.normalizedScreenSpaceUV, 0, 1);
                #else
                    inputData.shadowCoord = TransformWorldToShadowCoord(i.ws);
                #endif
                half3 lit = SampleSH(n) + .07 + Shade(GetMainLight(inputData.shadowCoord), n);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount(); half4 mask = half4(1, 1, 1, 1);
                    #if USE_CLUSTER_LIGHT_LOOP
                    for (uint k = 0; k < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); k++) lit += Shade(GetAdditionalLight(k, i.ws, mask), n);
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        lit += Shade(GetAdditionalLight(lightIndex, i.ws, mask), n);
                    LIGHT_LOOP_END
                #endif
                c *= lit;
                // 一大一小两点高光。眼皮压得低的，高光也跟着往下挪，不会被盖住
                float top = min(.36, _Lid - .20); c = lerp(c, half3(1, .98, .93), Dot(g, float2(-.25, top), .155)); c += half3(.75, .82, 1) * .30 * Dot(g, float2(.24, top - .56), .085);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
