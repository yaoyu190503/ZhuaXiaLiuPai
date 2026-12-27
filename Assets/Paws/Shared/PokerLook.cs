using System.Collections.Generic;
using UnityEngine;
using Paws.Core;

namespace Paws.Shared
{
    /// <summary>牌的样子：圆角薄片，平放时牌面朝上（+Y），牌顶朝 +Z。一副牌共用一张大图，每张只取自己那一格。不说是哪副就是扑克牌。</summary>
    public static class PokerLook
    {
        const float W = Felt21.CardW, H = Felt21.CardH, T = .0009f, Corner = .0055f; const int Round = 4;
        static readonly Dictionary<(CardSheet, int), Mesh> shapes = new Dictionary<(CardSheet, int), Mesh>(); static readonly Dictionary<CardSheet, Material> faces = new Dictionary<CardSheet, Material>(); static Material back;
        /// <summary>厚度。</summary>
        public const float Thick = T;

        public static Transform Make(int card, Transform parent, CardSheet sheet = null)
        {
            var t = Prim.Node("Poker", parent); t.gameObject.AddComponent<MeshFilter>(); var r = t.gameObject.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Show(t, card, sheet); return t;
        }
        /// <summary>换成这一张。扣着的牌（Hidden）两面都是牌背，凑近了也看不出是几。</summary>
        public static void Show(Transform t, int card, CardSheet sheet = null)
        {
            sheet ??= CardSheet.Standard; var face = Face(sheet); var rear = sheet.Back >= 0 ? face : Rear();
            t.GetComponent<MeshFilter>().sharedMesh = Shape(sheet, card); t.GetComponent<MeshRenderer>().sharedMaterials = new[] { card == Poker.Hidden ? rear : face, rear }; t.name = "Poker_" + card;
        }
        static Material Rear() { if (back == null) back = PawsMat.Textured(CardArt.Back()); return back; }
        static Material Face(CardSheet s)
        {
            if (faces.TryGetValue(s, out var m) && m != null) return m; var pic = Resources.Load<Texture2D>(s.Picture); if (pic == null) { Debug.LogError("缺少牌图 Resources/" + s.Picture + ".png"); return faces[s] = Rear(); } return faces[s] = PawsMat.Textured(pic);
        }
        static Mesh Shape(CardSheet s, int card)
        {
            if (shapes.TryGetValue((s, card), out var had) && had != null) return had; int own = s.Cell(card); float fu = 1f / s.Columns, fv = 1f / s.Rows; (float u, float v, float w, float h) Part(int cell) { if (cell < 0) return (0, 0, 1, 1); var c0 = s.Corner(cell); return (c0.U, c0.V, fu, fv); } var f = Part(own); var b = Part(s.Back);
            var rim = new List<Vector2>(); foreach (var q in new[] { new Vector3(-1, -1, 270), new Vector3(-1, 1, 180), new Vector3(1, 1, 90), new Vector3(1, -1, 0) }) for (int i = 0; i <= Round; i++) { float a = (q.z - 90f * i / Round) * Mathf.Deg2Rad; rim.Add(new Vector2(q.x * (W / 2 - Corner) + Mathf.Cos(a) * Corner, q.y * (H / 2 - Corner) + Mathf.Sin(a) * Corner)); }   // 从上面看是顺时针
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var up = new List<int>(); var down = new List<int>(); int c = rim.Count; Vector2 On(Vector2 p, float k = 1) => new Vector2(f.u + (p.x * k / W + .5f) * f.w, f.v + (p.y * k / H + .5f) * f.h);
            foreach (var p in rim) { v.Add(new Vector3(p.x, T, p.y)); n.Add(Vector3.up); uv.Add(On(p, .995f)); } foreach (var p in rim) { v.Add(new Vector3(p.x, 0, p.y)); n.Add(Vector3.down); uv.Add(new Vector2(b.u + (.5f - p.x * .995f / W) * b.w, b.v + (p.y * .995f / H + .5f) * b.h)); }
            for (int i = 1; i < c - 1; i++) { up.AddRange(new[] { 0, i, i + 1 }); down.AddRange(new[] { c, c + i + 1, c + i }); }
            for (int i = 0; i < c; i++) { Vector2 p0 = rim[i], p1 = rim[(i + 1) % c]; var o = new Vector3(p0.x + p1.x, 0, p0.y + p1.y).normalized; int at = v.Count; foreach (var p in new[] { p0, p1 }) { v.Add(new Vector3(p.x, 0, p.y)); v.Add(new Vector3(p.x, T, p.y)); n.Add(o); n.Add(o); uv.Add(On(p, .97f)); uv.Add(On(p, .97f)); } up.AddRange(new[] { at, at + 2, at + 1, at + 1, at + 2, at + 3 }); }
            var m = new Mesh { name = "Poker" + card, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = 2; m.SetTriangles(up, 0); m.SetTriangles(down, 1); m.RecalculateBounds(); return shapes[(s, card)] = m;
        }
    }
}
