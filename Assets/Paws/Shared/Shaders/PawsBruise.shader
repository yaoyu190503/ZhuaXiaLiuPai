// 贴着皮肤的一层淤青。有毛的地方由毛自己变色（PawsFur），这层管没毛的脸和毛底下露出来的皮。
Shader "Paws/Bruise"
{
    Properties { [HideInInspector] _BruiseA ("A", Vector) = (0,0,0,0) [HideInInspector] _BruiseB ("B", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-50" "IgnoreProjector"="True" }
        Pass
        {
            Name "Bruise" Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BruiseA, _BruiseB;
            CBUFFER_END
            #include "PawsBruise.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; };
            V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half3 Lit(Light l, half3 n) { return l.color * l.distanceAttenuation * l.shadowAttenuation * saturate((dot(n, l.direction) + .15) / 1.15); }
            half4 Frag(V i) : SV_Target
            {
                half4 b = Bruise(i.ws, _BruiseA, _BruiseB); clip(b.a - .004); half3 n = normalize(i.n);
                InputData inputData = (InputData)0; inputData.positionWS = i.ws; inputData.normalWS = n; inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws); inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                half3 c = SampleSH(n) + Lit(GetMainLight(), n);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount(); half4 mask = half4(1, 1, 1, 1);
                    #if USE_CLUSTER_LIGHT_LOOP
                    for (uint k = 0; k < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); k++) c += Lit(GetAdditionalLight(k, i.ws, mask), n);
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        c += Lit(GetAdditionalLight(lightIndex, i.ws, mask), n);
                    LIGHT_LOOP_END
                #endif
                return half4(c * b.rgb, b.a);
            }
            ENDHLSL
        }
    }
}
