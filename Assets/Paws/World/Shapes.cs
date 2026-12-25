using System;
using System.Collections.Generic;
using UnityEngine;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>
    /// 生成圆润的白模网格：沿一圈轮廓，把一条侧面曲线转出来。轮廓是圆就得到圆盘、灯罩、瓶子，是圆角矩形就得到方盘、椅垫、柜子。
    /// 同名网格只生成一次，反复换人数不会越积越多。
    /// </summary>
    public static class Shapes
    {
        /// <summary>轮廓上的一点：中心加上朝外的方向，再乘以侧面曲线给的距离。</summary>
        public struct Rim { public Vector2 C, N; }

        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();
        public static Mesh Cached(string key, Func<Mesh> make)
        {
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = make(); m.name = key; m.hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset; return cache[key] = m;
        }

        public static Rim[] Circle(int n)
        {
            var r = new Rim[n]; for (int i = 0; i < n; i++) { float a = (i + .5f) / n * Mathf.PI * 2; r[i].N = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); } return r;
        }

        /// <summary>圆角矩形。w 沿 X，d 沿 Z；along 是长边再细分几段，要弯曲时用。</summary>
        public static Rim[] RoundRect(float w, float d, float radius, int corner = 6, int along = 1)
        {
            var l = new List<Rim>(); float x = w / 2 - radius, z = d / 2 - radius;
            Vector2[] c = { new Vector2(x, z), new Vector2(-x, z), new Vector2(-x, -z), new Vector2(x, -z) };
            for (int q = 0; q < 4; q++)
            {
                for (int i = 0; i <= corner; i++) { float a = (q + (float)i / corner) * Mathf.PI / 2; l.Add(new Rim { C = c[q], N = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) }); }
                if (q % 2 == 0) for (int i = 1; i < along; i++) l.Add(new Rim { C = Vector2.Lerp(c[q], c[q + 1], (float)i / along), N = new Vector2(0, q == 0 ? 1 : -1) });
            }
            return l.ToArray();
        }

        /// <summary>侧面曲线。每个点是（离中心，高度，圆角大小），从底下往上画，外面在右边。</summary>
        public static Vector2[] Side(params Vector3[] p)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < p.Length; i++)
            {
                Vector2 v = p[i]; if (i == 0 || i == p.Length - 1 || p[i].z <= 0) { o.Add(v); continue; }
                int steps = p[i].z < .005f ? 2 : p[i].z < .015f ? 3 : 5; Vector2 a = p[i - 1], b = p[i + 1]; a = v + Vector2.ClampMagnitude(a - v, Mathf.Min(p[i].z, (a - v).magnitude * .49f)); b = v + Vector2.ClampMagnitude(b - v, Mathf.Min(p[i].z, (b - v).magnitude * .49f));
                for (int s = 0; s <= steps; s++) { float t = (float)s / steps; o.Add(Vector2.Lerp(Vector2.Lerp(a, v, t), Vector2.Lerp(v, b, t), t)); }
            }
            return o.ToArray();
        }

        public static Mesh Loft(Rim[] rim, Vector2[] side, bool capBottom = true, bool capTop = true, Func<Vector3, Vector3> warp = null, float uv = 1f)
        {
            var v = new List<Vector3>(); var tri = new List<int>(); int n = rim.Length, m = side.Length;
            int Ring(Vector2 s) { int at = v.Count; foreach (var r in rim) { var q = r.C + r.N * s.x; v.Add(new Vector3(q.x, s.y, q.y)); } return at; }
            Vector2 Dir(int i) => i < 0 ? Vector2.right : i >= m - 1 ? Vector2.left : (side[i + 1] - side[i]).normalized;
            // 转角大的地方拆开顶点，保持利落的棱；转角小的地方共用，看起来圆滑
            bool Hard(int i) => Vector2.Angle(Dir(i - 1), Dir(i)) > 42f;
            int prev = Ring(side[0]);
            if (capBottom) { Cap(tri, prev, n, false); if (Hard(0)) prev = Ring(side[0]); }
            for (int k = 1; k < m; k++)
            {
                int cur = Ring(side[k]);
                for (int i = 0; i < n; i++) { int j = (i + 1) % n; tri.Add(prev + i); tri.Add(cur + i); tri.Add(prev + j); tri.Add(cur + i); tri.Add(cur + j); tri.Add(prev + j); }
                prev = cur; if (k < m - 1 ? Hard(k) : capTop && Hard(k)) prev = Ring(side[k]);
            }
            if (capTop) Cap(tri, prev, n, true);
            var mesh = new Mesh(); var uvs = new List<Vector2>(v.Count); foreach (var q in v) uvs.Add(new Vector2(q.x * uv + .5f, q.z * uv + .5f));
            if (warp != null) for (int i = 0; i < v.Count; i++) v[i] = warp(v[i]);
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetUVs(0, uvs); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }

        // 第 i 点和对称的第 n-1-i 点连成一排，弯成弧形也不会破面
        static void Cap(List<int> t, int at, int n, bool up)
        {
            for (int i = 0; i < n / 2; i++)
            {
                int a = at + i, b = at + i + 1, c = at + n - 2 - i, d = at + n - 1 - i;
                if (up) { if (b < c) { t.Add(a); t.Add(c); t.Add(b); } if (a < c) { t.Add(a); t.Add(d); t.Add(c); } }
                else { if (b < c) { t.Add(a); t.Add(b); t.Add(c); } if (a < c) { t.Add(a); t.Add(c); t.Add(d); } }
            }
        }

        /// <summary>绕 Y 轴弯成弧，圆心在 -Z 方向、距离 radius。</summary>
        public static Func<Vector3, Vector3> Arc(float radius) => p => { float a = p.x / radius; return new Vector3(Mathf.Sin(a) * (radius + p.z), p.y, Mathf.Cos(a) * (radius + p.z)); };

        /// <summary>圆角方块，底面在 y=0。</summary>
        public static Mesh Block(float w, float h, float d, float corner, float bevel) => Cached($"Block{w:F3},{h:F3},{d:F3},{corner:F3},{bevel:F3}", () =>
            Loft(RoundRect(w, d, corner, corner < .025f ? 2 : corner < .06f ? 4 : 6), Side(new Vector3(corner - bevel, 0), new Vector3(corner, 0, bevel), new Vector3(corner, h, bevel), new Vector3(corner - bevel, h))));

        /// <summary>回转体，按圆形转出来。</summary>
        public static Mesh Turned(string key, int seg, bool capBottom, bool capTop, params Vector3[] side) => Cached("Turned" + key, () => Loft(Circle(seg), Side(side), capBottom, capTop));

        /// <summary>顺着几个点弯过去的管子，两头封口。thick 给出每一处有多粗（0 是开头，1 是末尾）。</summary>
        public static Mesh Tube(string key, Vector3[] at, Func<float, float> thick, int seg, int rings) => Cached("Tube" + key, () =>
        {
            Vector3 On(float k)
            {
                float f = Mathf.Clamp01(k) * (at.Length - 1); int i = Mathf.Min((int)f, at.Length - 2); float t = f - i; Vector3 b = at[i], c = at[i + 1], a = i > 0 ? at[i - 1] : b * 2 - c, d = i + 2 < at.Length ? at[i + 2] : c * 2 - b;
                return .5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
            }
            var v = new List<Vector3>(); var tri = new List<int>(); Vector3 side = Vector3.zero;
            for (int i = 0; i <= rings; i++)
            {   // 每一圈的朝向接着上一圈转，管子就不会拧
                float k = (float)i / rings; var p = On(k); var dir = (On(k + .004f) - On(k - .004f)).normalized; side = Vector3.ProjectOnPlane(i == 0 ? Mathf.Abs(dir.x) < .9f ? Vector3.right : Vector3.up : side, dir).normalized; var other = Vector3.Cross(dir, side); float r = thick(k);
                for (int j = 0; j < seg; j++) { float a = (float)j / seg * Mathf.PI * 2; v.Add(p + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * r); }
                if (i > 0) for (int j = 0; j < seg; j++) { int a = (i - 1) * seg + j, b = (i - 1) * seg + (j + 1) % seg; tri.Add(a); tri.Add(b); tri.Add(a + seg); tri.Add(b); tri.Add(b + seg); tri.Add(a + seg); }
            }
            int end = rings * seg; for (int j = 1; j < seg - 1; j++) { tri.Add(0); tri.Add(j + 1); tri.Add(j); tri.Add(end); tri.Add(end + j); tri.Add(end + j + 1); }
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, new Vector2[v.Count]); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        });

        /// <summary>朝上的一块平面，贴图每 tile 米重复一次。</summary>
        public static Mesh Sheet(float w, float d, float tile) => Cached($"Sheet{w:F3},{d:F3},{tile:F3}", () =>
        {
            var m = new Mesh(); float x = w / 2, z = d / 2; m.vertices = new[] { new Vector3(-x, 0, -z), new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(x, 0, -z) };
            m.uv = tile > 0 ? new[] { new Vector2(-x, -z) / tile, new Vector2(-x, z) / tile, new Vector2(x, z) / tile, new Vector2(x, -z) / tile } : new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        });

        /// <summary>一张曲面：f 给出每一处的位置，u 往右、v 往上时正面朝 +Z。</summary>
        public static Mesh Grid(string key, int nu, int nv, Func<float, float, Vector3> f) => Cached("Grid" + key, () =>
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); int w = nu + 1;
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) { var q = new Vector2((float)i / nu, (float)j / nv); uv.Add(q); v.Add(f(q.x, q.y)); }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int a = j * w + i; t.Add(a); t.Add(a + 1); t.Add(a + w); t.Add(a + 1); t.Add(a + w + 1); t.Add(a + w); }
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        });

        /// <summary>
        /// 把 root 下面不会动的零件按材质焊成几块，少很多次绘制。key 相同就共用同一份网格，所以同一个 key 的零件和顺序必须一样。
        /// 会动的东西（雨、火）挂了 Alive，会自动跳过；要转向的铭牌焊完再加。
        /// </summary>
        public static void Weld(string key, Transform root)
        {
            var groups = new List<(Material mat, UnityEngine.Rendering.ShadowCastingMode shadow, int layer, List<MeshFilter> parts)>();
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                if (f.GetComponentInParent<Alive>() != null) continue; var r = f.GetComponent<MeshRenderer>(); int i = groups.FindIndex(x => x.mat == r.sharedMaterial && x.shadow == r.shadowCastingMode && x.layer == f.gameObject.layer);
                if (i < 0) { i = groups.Count; groups.Add((r.sharedMaterial, r.shadowCastingMode, f.gameObject.layer, new List<MeshFilter>())); } groups[i].parts.Add(f);
            }
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i]; var mesh = Cached("Weld" + key + i, () =>
                {
                    var c = new CombineInstance[g.parts.Count]; for (int k = 0; k < c.Length; k++) c[k] = new CombineInstance { mesh = g.parts[k].sharedMesh, transform = root.worldToLocalMatrix * g.parts[k].transform.localToWorldMatrix };
                    var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.CombineMeshes(c, true, true); m.RecalculateBounds(); return m;
                });
                foreach (var f in g.parts) if (f.transform.childCount == 0) UnityEngine.Object.DestroyImmediate(f.gameObject); else { UnityEngine.Object.DestroyImmediate(f.GetComponent<MeshRenderer>()); UnityEngine.Object.DestroyImmediate(f); }
                Put("Weld" + i, root, mesh, g.mat, shadow: g.shadow == UnityEngine.Rendering.ShadowCastingMode.On).gameObject.layer = g.layer;
            }
        }

        public static Transform Put(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos = default, Quaternion? rot = null, bool shadow = true)
        {
            var t = Prim.Node(name, parent, pos, rot); t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; return t;
        }
    }
}
