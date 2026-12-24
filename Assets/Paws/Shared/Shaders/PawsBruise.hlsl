// 淤青：离打中的那一点越近越紫，边上发红。毛和皮共用这一份。
#ifndef PAWS_BRUISE
#define PAWS_BRUISE
half4 Blot(float3 ws, float4 b)
{
    half d = distance(ws, b.xyz) / .040, a = saturate((1 - d) * 2.4) * b.w; return half4(lerp(half3(.34, .045, .15), half3(.105, .040, .27), saturate((.82 - d) * 2.6)), a);
}
half4 Bruise(float3 ws, float4 a, float4 b) { half4 x = Blot(ws, a), y = Blot(ws, b); half4 c = x.a > y.a ? x : y; c.a *= .90; return c; }
#endif
