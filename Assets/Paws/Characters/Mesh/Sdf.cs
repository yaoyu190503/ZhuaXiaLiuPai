using System.Collections.Generic;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>
    /// 捏泥巴用的距离场：把椭球和锥柱一块块加上去，接缝自动抹圆。
    /// pair=true 表示左右各一块（按 X 镜像）。k 是抹圆的半径。
    /// </summary>
    public sealed class Sdf
    {
        struct Lump { public bool Cone, Box, Pair, Cut; public Vector3 A, B, S; public float Ra, Rb, K; public Quaternion Inv; }
        readonly List<Lump> lumps = new List<Lump>();
        Bounds box; bool any;
        public Bounds Bounds => box;

        void Grow(Vector3 p, Vector3 r, bool pair)
        {
            var b = new Bounds(p, r * 2); if (!any) { box = b; any = true; } else box.Encapsulate(b);
            if (pair) box.Encapsulate(new Bounds(new Vector3(-p.x, p.y, p.z), r * 2));
        }
        /// <summary>椭球，r 是三个方向的半径。</summary>
        public Sdf Ball(Vector3 c, Vector3 r, float k = .03f, bool pair = false, Vector3 euler = default)
        {
            lumps.Add(new Lump { A = c, S = r, K = k, Pair = pair, Inv = Quaternion.Inverse(Quaternion.Euler(euler)) });
            Grow(c, euler == default ? r : Vector3.one * Mathf.Max(r.x, r.y, r.z), pair); return this;
        }
        /// <summary>从 a 到 b 的锥柱，两头是圆的。scale 可以压扁截面。</summary>
        public Sdf Cone(Vector3 a, Vector3 b, float ra, float rb, float k = .03f, bool pair = false, Vector3? scale = null)
        {
            var s = scale ?? Vector3.one; lumps.Add(new Lump { Cone = true, A = a, B = b, Ra = ra, Rb = rb, S = s, K = k, Pair = pair });
            Grow(a, s * ra, pair); Grow(b, s * rb, pair); return this;
        }
        /// <summary>圆角方块，half 是半边长，round 是圆角半径。</summary>
        public Sdf Box(Vector3 c, Vector3 half, float round, float k = .03f) { lumps.Add(new Lump { Box = true, A = c, S = half, Ra = round, K = k, Inv = Quaternion.identity }); Grow(c, half, false); return this; }
        /// <summary>挖掉一个椭球。</summary>
        public Sdf Dig(Vector3 c, Vector3 r, float k = .02f, bool pair = false) { lumps.Add(new Lump { A = c, S = r, K = k, Pair = pair, Cut = true, Inv = Quaternion.identity }); return this; }

        static float SMin(float a, float b, float k) { if (k <= 0) return Mathf.Min(a, b); float h = Mathf.Max(k - Mathf.Abs(a - b), 0) / k; return Mathf.Min(a, b) - h * h * k * .25f; }

        public float At(Vector3 p)
        {
            float d = 1e3f;
            for (int i = 0; i < lumps.Count; i++)
            {
                var l = lumps[i]; var q = p; if (l.Pair) q.x = Mathf.Abs(q.x); float e;
                if (l.Cone)
                {
                    var o = l.A; q -= o; var ab = l.B - o; q = new Vector3(q.x / l.S.x, q.y / l.S.y, q.z / l.S.z); ab = new Vector3(ab.x / l.S.x, ab.y / l.S.y, ab.z / l.S.z);
                    float t = Mathf.Clamp01(Vector3.Dot(q, ab) / Mathf.Max(1e-9f, ab.sqrMagnitude)); e = ((q - ab * t).magnitude - Mathf.Lerp(l.Ra, l.Rb, t)) * Mathf.Min(l.S.x, l.S.y, l.S.z);
                }
                else if (l.Box)
                {
                    q -= l.A; q = new Vector3(Mathf.Abs(q.x) - l.S.x + l.Ra, Mathf.Abs(q.y) - l.S.y + l.Ra, Mathf.Abs(q.z) - l.S.z + l.Ra); e = Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(0, Mathf.Max(q.x, q.y, q.z)) - l.Ra;
                }
                else
                {
                    q = l.Inv * (q - l.A); var a = new Vector3(q.x / l.S.x, q.y / l.S.y, q.z / l.S.z); var b = new Vector3(a.x / l.S.x, a.y / l.S.y, a.z / l.S.z);
                    float k0 = a.magnitude, k1 = b.magnitude; e = k1 < 1e-6f ? -Mathf.Min(l.S.x, l.S.y, l.S.z) : k0 * (k0 - 1) / k1;
                }
                d = l.Cut ? -SMin(-d, e, l.K) : SMin(d, e, l.K);
            }
            return d;
        }
        public Vector3 Normal(Vector3 p)
        {
            const float e = .0015f; var n = new Vector3(At(p + Vector3.right * e) - At(p - Vector3.right * e), At(p + Vector3.up * e) - At(p - Vector3.up * e), At(p + Vector3.forward * e) - At(p - Vector3.forward * e));
            return n.sqrMagnitude < 1e-14f ? Vector3.up : n.normalized;
        }
        /// <summary>把点贴到表面，再沿法线抬起 lift。</summary>
        public Vector3 Snap(Vector3 p, float lift = 0) { for (int i = 0; i < 6; i++) p -= Normal(p) * At(p) * .9f; return p + Normal(p) * lift; }
        /// <summary>从外面沿 dir 射过去，返回碰到的表面点；擦边没碰到，就返回这条线上离表面最近的地方。</summary>
        public Vector3 Hit(Vector3 from, Vector3 dir)
        {
            dir.Normalize(); var p = from; var near = from; float least = float.MaxValue; for (int i = 0; i < 160; i++) { float d = At(p); if (d < .0003f) return p; if (d < least) { least = d; near = p; } p += dir * Mathf.Max(d * .6f, .0004f); if ((p - from).sqrMagnitude > 1.5f) break; }
            return Snap(near);
        }
    }
}
