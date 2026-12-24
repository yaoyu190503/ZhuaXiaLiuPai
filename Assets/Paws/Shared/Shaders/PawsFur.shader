// 毛：同一个着色器画三种东西。一层层的薄壳（短毛和底绒）、一根根的毛片（长毛）、小卷（卷毛）。
// 只管颜色和明暗，形状由 Characters/Mesh/Coat.cs 算好。不投影子：影子由下面的头壳和手臂投，六个人同桌也不会多画一遍。
Shader "Paws/Fur"
{
    Properties
    {
        _BaseColor ("毛色", Color) = (1,1,1,1)
        _RootShade ("根部多暗", Range(0,1)) = .52
        _TipShade ("毛尖多亮", Range(.8,1.6)) = 1.16
        _Sheen ("顺光的光泽", Range(0,1)) = .16
        _Cell ("短毛一根多粗（米）", Float) = .0025
        [HideInInspector] _BruiseA ("淤青 A：世界坐标，w 是多浓", Vector) = (0,0,0,0)
        [HideInInspector] _BruiseB ("淤青 B", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" "IgnoreProjector"="True" }
        Pass
        {
            Name "Fur" Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On AlphaToMask On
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
                half4 _BaseColor; half _RootShade, _TipShade, _Sheen; float _Cell; float4 _BruiseA, _BruiseB;
            CBUFFER_END
            #include "PawsBruise.hlsl"

            // root：毛根的位置（物体坐标），w 是从根到尖的 0..1。
            // info：x 是哪一种（>=0 薄壳，数值是毛长；-1 毛片；-2 小卷），y 每根的随机数，z 毛片横向 -1..1 或小卷绕圈的角度，w 额外的暗。
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 t : TANGENT; float4 root : TEXCOORD0; float4 info : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half3 t : TEXCOORD2; float4 root : TEXCOORD3; nointerpolation half kind : TEXCOORD4; half4 info : TEXCOORD5; };

            V Vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.t = TransformObjectToWorldDir(i.t.xyz);
                o.root = i.root; o.kind = i.info.x < -1.5 ? 2 : i.info.x < -.5 ? 1 : 0; o.info = i.info; return o;
            }

            float3 Hash(float3 p) { p = frac(p * float3(.1031, .1030, .0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
            // 离最近一根毛的中轴多远，顺便给出这根毛的随机数
            float Nearest(float3 q, out float3 id)
            {
                float3 c = floor(q - .5); float best = 9; id = 0;
                for (int k = 0; k < 8; k++) { float3 g = c + float3(k & 1, (k >> 1) & 1, k >> 2), h = Hash(g), d = q - g - .15 - .7 * h; float s = dot(d, d); if (s < best) { best = s; id = h; } }
                return sqrt(best);
            }

            half3 Shade(Light l, half3 n, half3 t, half3 v, half3 albedo, half h)
            {
                half a = l.distanceAttenuation * l.shadowAttenuation, d = saturate((dot(n, l.direction) + .22) / 1.22);
                half th = dot(t, normalize(l.direction + v)), shine = pow(saturate(sqrt(saturate(1 - th * th))), 26) * _Sheen * h * d;
                return l.color * a * (albedo * d + shine * (albedo * .6 + .25));
            }

            half4 Frag(V i) : SV_Target
            {
                half h = i.root.w, alpha = 1, rnd = i.info.y, shade, pale = saturate(dot(_BaseColor.rgb, half3(.3, .6, .1)) * 1.4), low = lerp(_RootShade, .74, pale); // 浅色的毛根不能太暗，不然发灰
                if (i.kind < .5)
                {
                    float len = i.info.x; float3 q = i.root.xyz / _Cell, id; float d = Nearest(q, id), w = max(fwidth(d), .02);
                    // 离远了一个像素盖住好几根毛，再一根根画只会变成会闪的噪点，所以慢慢换成平均的样子
                    float far = saturate((min(length(ddx(q)), length(ddy(q))) - .40) / .75) * .85; d = lerp(d, .42, far); rnd = lerp(id.x, .5, far);
                    float tall = lerp(lerp(.55, 1, id.y), .78, far), r = .80 * (1 - pow(saturate(h / tall), 1.5)); // 越往上越细，高矮不齐
                    alpha = h < .001 ? 1 : saturate((r - d) / w + .5); alpha *= saturate((len - .0004) * 4000); clip(alpha - .06);
                    shade = lerp(1, lerp(low, _TipShade, pow(h, .7)), saturate(len / .003));
                }
                else if (i.kind < 1.5) shade = lerp(low, _TipShade, pow(h, .75)) * (1 - .10 * abs(i.info.z));
                else
                {
                    // 小卷：顺着卷有细细的丝，绕到底下的一侧暗
                    half fibre = sin(i.info.z * 9 + h * 5) * .5 + sin(i.info.z * 17 - h * 11 + rnd * 40) * .3; shade = lerp(low - .08, _TipShade, i.info.w) * (1 + .07 * fibre);
                }
                half3 n = normalize(i.n), t = normalize(i.t), v = GetWorldSpaceNormalizeViewDir(i.ws); half3 albedo = _BaseColor.rgb; if (_BruiseA.w + _BruiseB.w > 0) { half4 b = Bruise(i.ws, _BruiseA, _BruiseB); albedo = lerp(albedo, b.rgb, b.a); } albedo *= shade * lerp(.88, 1.12, rnd);

                InputData inputData = (InputData)0; inputData.positionWS = i.ws; inputData.normalWS = n; inputData.viewDirectionWS = v; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    inputData.shadowCoord = float4(inputData.normalizedScreenSpaceUV, 0, 1);
                #else
                    inputData.shadowCoord = TransformWorldToShadowCoord(i.ws);
                #endif
                half3 c = SampleSH(n) * albedo + Shade(GetMainLight(inputData.shadowCoord), n, t, v, albedo, h);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount(); half4 mask = half4(1, 1, 1, 1);
                    #if USE_CLUSTER_LIGHT_LOOP
                    for (uint k = 0; k < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); k++) c += Shade(GetAdditionalLight(k, i.ws, mask), n, t, v, albedo, h);
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        c += Shade(GetAdditionalLight(lightIndex, i.ws, mask), n, t, v, albedo, h);
                    LIGHT_LOOP_END
                #endif
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
