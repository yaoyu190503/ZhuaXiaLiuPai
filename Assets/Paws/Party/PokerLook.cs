using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Party
{
    /// <summary>扑克牌的样子：圆角薄片，平放时牌面朝上（+Y），牌顶朝 +Z。52 张共用一张大图，每张只取自己那一格。</summary>
    public static class PokerLook
    {
        const float W = Felt21.CardW, H = Felt21.CardH, T = .0009f, Corner = .0055f; const int Round = 4;
        static readonly Dictionary<int, Mesh> shapes = new Dictionary<int, Mesh>(); static Material face, back;
        /// <summary>厚度。</summary>
        public const float Thick = T;

        public static Transform Make(int card, Transform parent)
        {
            var t = Prim.Node("Poker", parent); t.gameObject.AddComponent<MeshFilter>(); var r = t.gameObject.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Show(t, card); return t;
        }
        /// <summary>换成这一张。扣着的牌（Hidden）两面都是牌背，凑近了也看不出是几。</summary>
        public static void Show(Transform t, int card)
        {
            if (face == null) { var pic = Resources.Load<Texture2D>("Paws/Cards/Poker"); if (pic == null) Debug.LogError("缺少扑克牌图 Resources/Paws/Cards/Poker.png"); else face = PawsMat.Textured(pic); back = PawsMat.Textured(CardArt.Back()); }
            t.GetComponent<MeshFilter>().sharedMesh = Shape(card); t.GetComponent<MeshRenderer>().sharedMaterials = new[] { card == Poker.Hidden ? back : face, back }; t.name = "Poker_" + card;
        }
        static Mesh Shape(int card)
        {
            if (shapes.TryGetValue(card, out var had) && had != null) return had; bool blank = card == Poker.Hidden; float cu = blank ? 1 : 1 / 13f, cv = blank ? 1 : .25f, u0 = blank ? 0 : Poker.Rank(card) / 13f, v0 = blank ? 0 : (3 - Poker.Suit(card)) * .25f;
            var rim = new List<Vector2>(); foreach (var q in new[] { new Vector3(-1, -1, 270), new Vector3(-1, 1, 180), new Vector3(1, 1, 90), new Vector3(1, -1, 0) }) for (int i = 0; i <= Round; i++) { float a = (q.z - 90f * i / Round) * Mathf.Deg2Rad; rim.Add(new Vector2(q.x * (W / 2 - Corner) + Mathf.Cos(a) * Corner, q.y * (H / 2 - Corner) + Mathf.Sin(a) * Corner)); }   // 从上面看是顺时针
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var up = new List<int>(); var down = new List<int>(); int c = rim.Count; Vector2 On(Vector2 p, float k = 1) => new Vector2(u0 + (p.x * k / W + .5f) * cu, v0 + (p.y * k / H + .5f) * cv);
            foreach (var p in rim) { v.Add(new Vector3(p.x, T, p.y)); n.Add(Vector3.up); uv.Add(On(p, .995f)); } foreach (var p in rim) { v.Add(new Vector3(p.x, 0, p.y)); n.Add(Vector3.down); uv.Add(new Vector2(.5f - p.x / W, p.y / H + .5f)); }
            for (int i = 1; i < c - 1; i++) { up.AddRange(new[] { 0, i, i + 1 }); down.AddRange(new[] { c, c + i + 1, c + i }); }
            for (int i = 0; i < c; i++) { Vector2 a = rim[i], b = rim[(i + 1) % c]; var o = new Vector3(a.x + b.x, 0, a.y + b.y).normalized; int s = v.Count; foreach (var p in new[] { a, b }) { v.Add(new Vector3(p.x, 0, p.y)); v.Add(new Vector3(p.x, T, p.y)); n.Add(o); n.Add(o); uv.Add(On(p, .97f)); uv.Add(On(p, .97f)); } up.AddRange(new[] { s, s + 2, s + 1, s + 1, s + 2, s + 3 }); }
            var m = new Mesh { name = "Poker" + card, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = 2; m.SetTriangles(up, 0); m.SetTriangles(down, 1); m.RecalculateBounds(); return shapes[card] = m;
        }
    }
}
