using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Paws.Flow
{
    /// <summary>手刻感的色块：边缘微微抖动，粗黑描边，自带一圈羽化，不靠抗锯齿也平滑。填充色就是 Graphic.color。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Shape : MaskableGraphic
    {
        public enum Form { Rect, Ellipse, Poly }
        public Form Kind; public Color Line = FlowStyle.Ink, Shadow = FlowStyle.None; public Vector2 ShadowOffset = new Vector2(4, -6);
        public float LineWidth = FlowStyle.Line, Rough = FlowStyle.Rough, Cut = 9; public int Seed = 1;
        /// <summary>Poly 用，0–1，左下角是原点。要能从中心看到每条边。</summary>
        public Vector2[] Points;

        public void Paint(Color fill, Color line) { if (color == fill && Line == line) return; Line = line; color = fill; SetVerticesDirty(); }

        static float Noise(int seed, int i) { unchecked { uint h = (uint)(seed * 374761393 + i * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 32767.5f - 1f; } }

        List<Vector2> Contour()
        {
            var r = GetPixelAdjustedRect(); var c = new List<Vector2>();
            if (Kind == Form.Ellipse)
            {
                int n = Mathf.Clamp(Mathf.RoundToInt((r.width + r.height) / 9f), 14, 72);
                for (int i = 0; i < n; i++) { float a = -i * Mathf.PI * 2 / n; c.Add(r.center + new Vector2(Mathf.Cos(a) * r.width, Mathf.Sin(a) * r.height) * .5f); }
                return c;
            }
            var k = new List<Vector2>();
            if (Kind == Form.Poly && Points != null) foreach (var p in Points) k.Add(new Vector2(r.xMin + p.x * r.width, r.yMin + p.y * r.height));
            else
            {
                float q = Mathf.Min(Cut, r.width * .3f, r.height * .3f);
                k.AddRange(new[] { new Vector2(r.xMin, r.yMax - q), new Vector2(r.xMin + q, r.yMax), new Vector2(r.xMax - q, r.yMax), new Vector2(r.xMax, r.yMax - q), new Vector2(r.xMax, r.yMin + q), new Vector2(r.xMax - q, r.yMin), new Vector2(r.xMin + q, r.yMin), new Vector2(r.xMin, r.yMin + q) });
            }
            for (int i = 0; i < k.Count; i++)
            {
                Vector2 a = k[i], b = k[(i + 1) % k.Count]; int n = Mathf.Clamp(Mathf.RoundToInt((b - a).magnitude / 42f), 1, 60);
                for (int j = 0; j < n; j++) c.Add(Vector2.Lerp(a, b, j / (float)n));
            }
            return c;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var c = Contour(); int n = c.Count; if (n < 3) return;
            Vector2 mid = Vector2.zero; float area = 0; for (int i = 0; i < n; i++) { mid += c[i]; var b = c[(i + 1) % n]; area += c[i].x * b.y - b.x * c[i].y; }
            mid /= n; float dir = area > 0 ? 1 : -1; var nor = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 e0 = (c[i] - c[(i + n - 1) % n]).normalized, e1 = (c[(i + 1) % n] - c[i]).normalized;
                Vector2 n0 = new Vector2(e0.y, -e0.x) * dir, n1 = new Vector2(e1.y, -e1.x) * dir, m = (n0 + n1).normalized;
                nor[i] = m / Mathf.Max(.55f, Vector2.Dot(m, n1));
            }
            Vector2 P(int i, float off, int salt) => c[i] + nor[i] * (off + Noise(Seed + salt, i) * Rough);
            float half = LineWidth * .5f; bool lined = LineWidth > 0 && Line.a > 0;
            if (Shadow.a > 0) { Fan(vh, i => P(i, half, 2) + ShadowOffset, mid + ShadowOffset, n, Shadow); Ring(vh, i => P(i, half, 2) + ShadowOffset, i => P(i, half + 1.3f, 2) + ShadowOffset, n, Shadow, Clear(Shadow)); }
            // 不透明时换个中心多铺一层，盖住三角形接缝处偶尔漏出的细点
            if (color.a >= 1) Fan(vh, i => lined ? c[i] : P(i, 0, 1), mid + new Vector2(rectTransform.rect.width * .06f, rectTransform.rect.height * .09f), n, color);
            if (color.a > 0) { Fan(vh, i => lined ? c[i] : P(i, 0, 1), mid, n, color); if (!lined) Ring(vh, i => P(i, 0, 1), i => P(i, 1.3f, 1), n, color, Clear(color)); }
            if (lined)
            {
                Ring(vh, i => P(i, -half - 1.1f, 1), i => P(i, -half, 1), n, Clear(Line), Line);
                Ring(vh, i => P(i, -half, 1), i => P(i, half, 2), n, Line, Line);
                Ring(vh, i => P(i, half, 2), i => P(i, half + 1.1f, 2), n, Line, Clear(Line));
            }
        }

        static Color Clear(Color c) { c.a = 0; return c; }
        static void Fan(VertexHelper vh, System.Func<int, Vector2> p, Vector2 mid, int n, Color32 c)
        {
            int s = vh.currentVertCount; vh.AddVert(mid, c, Vector2.zero); for (int i = 0; i < n; i++) vh.AddVert(p(i), c, Vector2.zero);
            for (int i = 0; i < n; i++) vh.AddTriangle(s, s + 1 + i, s + 1 + (i + 1) % n);
        }
        static void Ring(VertexHelper vh, System.Func<int, Vector2> a, System.Func<int, Vector2> b, int n, Color32 ca, Color32 cb)
        {
            int s = vh.currentVertCount; for (int i = 0; i < n; i++) { vh.AddVert(a(i), ca, Vector2.zero); vh.AddVert(b(i), cb, Vector2.zero); }
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; vh.AddTriangle(s + i * 2, s + i * 2 + 1, s + j * 2 + 1); vh.AddTriangle(s + i * 2, s + j * 2 + 1, s + j * 2); }
        }
    }

    /// <summary>一把刻刀痕：两头尖、中间粗。画雨、灯光和木纹。坐标以物体中心为原点。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Strokes : MaskableGraphic
    {
        public struct Cut { public Vector2 A, B; public float W; public Color32 C; }
        public readonly List<Cut> List = new List<Cut>();
        /// <summary>整体下移的距离，在 WrapHeight 里循环。下雨用。</summary>
        public float Fall, WrapHeight;
        public void Add(Vector2 a, Vector2 b, float w, Color c) => List.Add(new Cut { A = a, B = b, W = w, C = c });
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if (List.Count > 15000) return;
            foreach (var k in List)
            {
                Vector2 o = Vector2.zero; if (WrapHeight > 0) { float y = Mathf.Repeat(k.A.y - Fall + WrapHeight * .5f, WrapHeight) - WrapHeight * .5f; o.y = y - k.A.y; }
                Vector2 a = k.A + o, b = k.B + o, d = (b - a).normalized, n = new Vector2(-d.y, d.x) * k.W * .5f, m = Vector2.Lerp(a, b, .42f); int s = vh.currentVertCount;
                vh.AddVert(a, k.C, Vector2.zero); vh.AddVert(m + n, k.C, Vector2.zero); vh.AddVert(b, k.C, Vector2.zero); vh.AddVert(m - n, k.C, Vector2.zero);
                vh.AddTriangle(s, s + 1, s + 2); vh.AddTriangle(s, s + 2, s + 3);
            }
        }
    }

    /// <summary>看不见的点击区。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HitArea : MaskableGraphic { protected override void Awake() { base.Awake(); color = FlowStyle.None; } }

    /// <summary>文字的粗描边：往一圈方向各印一次。</summary>
    public sealed class InkOutline : BaseMeshEffect
    {
        public Color Ink = FlowStyle.Ink; public float Width = 4; public Vector2 Drop;
        static readonly List<UIVertex> src = new List<UIVertex>(); static readonly List<UIVertex> dst = new List<UIVertex>();
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return; src.Clear(); dst.Clear(); vh.GetUIVertexStream(src); int dirs = Width > 5 ? 16 : Width > 1 ? 10 : 4; Color32 c = Ink;
            void Copy(Vector2 o) { foreach (var v0 in src) { var v = v0; v.position += (Vector3)o; v.color = c; dst.Add(v); } }
            if (Drop != Vector2.zero) for (int i = 0; i < dirs; i += 2) Copy(Drop + Dir(i, dirs) * Width);
            for (int i = 0; i < dirs; i++) Copy(Dir(i, dirs) * Width);
            dst.AddRange(src); vh.Clear(); vh.AddUIVertexTriangleStream(dst);
        }
        static Vector2 Dir(int i, int n) { float a = i * Mathf.PI * 2 / n; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
    }
}
