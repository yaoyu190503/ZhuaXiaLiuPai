using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>
    /// 一张牌的样子：圆角薄片，正面朝 -Z，背面朝 +Z，牌顶朝 +Y。
    /// 牌面图没到位时，用底色加中文票种和数字代替。
    /// </summary>
    public static class CardLook
    {
        const float W = SeatMetrics.CardWidth, H = SeatMetrics.CardHeight, T = SeatMetrics.CardThickness, Corner = 0.0050f;
        static Mesh mesh; static Texture2D backTex; static readonly Dictionary<CardKind, Texture2D> frontTex = new Dictionary<CardKind, Texture2D>();

        /// <summary>showFront=false 时两面都是牌背，别人的牌从哪个角度都看不到牌面。</summary>
        public static Transform Make(CardItem card, bool showFront, Transform parent)
        {
            var t = Prim.Node(showFront ? "Card_" + card.Face.ArtName : "Card", parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = Shape(); var r = t.gameObject.AddComponent<MeshRenderer>();
            var back = Back(); var art = showFront ? CardArt.Front(card.Face) : null;
            r.sharedMaterials = new[] { !showFront ? back : PawsMat.Textured(art != null ? art : Plain(card.Face.Kind)), back, PawsMat.Lit("#E6D8B6") };
            if (showFront && art == null) CardLabel.Add(card.Face, t);
            return t;
        }

        /// <summary>原来两面都是牌背的牌，打出来以后换上牌面。</summary>
        public static void Reveal(Transform t, CardItem card)
        {
            var r = t.GetComponent<MeshRenderer>(); var m = r.sharedMaterials; if (m[0] != m[1]) return; var art = CardArt.Front(card.Face); m[0] = PawsMat.Textured(art != null ? art : Plain(card.Face.Kind)); r.sharedMaterials = m; t.name = "Card_" + card.Face.ArtName; if (art == null) CardLabel.Add(card.Face, t);
        }
        /// <summary>身份牌：警长或平民。它浮在半空、背着吊灯，所以自己发一点光。没有图时先用牌背代替。</summary>
        public static Transform MakeRole(bool sheriff, Transform parent)
        {
            var t = Prim.Node("RoleCard", parent); t.gameObject.AddComponent<MeshFilter>().sharedMesh = Shape(); var art = CardArt.Role(sheriff); var cover = CardArt.Back(); var back = cover != null ? PawsMat.Shining(cover) : Back(); t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { art != null ? PawsMat.Shining(art) : back, back, PawsMat.Lit("#E6D8B6") }; return t;
        }
        /// <summary>这张身份牌是什么，现在才知道：换上正面。</summary>
        public static void TurnRole(Transform card, bool sheriff) { var art = CardArt.Role(sheriff); if (art == null) return; var r = card.GetComponent<MeshRenderer>(); var m = r.sharedMaterials; m[0] = PawsMat.Shining(art); r.sharedMaterials = m; }

        /// <summary>给盖过章的私账贴一个红章，返回这个章。</summary>
        public static GameObject Seal(Transform card)
        {
            var t = Prim.Node("Seal", card); t.localPosition = new Vector3(.006f, -.012f, -.0002f); t.localRotation = Quaternion.Euler(0, 0, 14); t.gameObject.AddComponent<MeshFilter>().sharedMesh = Square(.040f); if (sealTex == null) sealTex = PaintSeal(); if (sealMat == null) { sealMat = new Material(PawsMat.Clear(Color.white)) { name = "SealInk", hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; sealMat.SetTexture("_BaseMap", sealTex); }
            var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = sealMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; CardLabel.Ink(t); return t.gameObject;
        }
        static Mesh square; static Texture2D sealTex; static Material sealMat;
        static Mesh Square(float w) { if (square != null) return square; float h = w / 2, z = -T / 2 - .0003f; return square = new Mesh { name = "Seal", hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset, vertices = new[] { new Vector3(-h, -h, z), new Vector3(-h, h, z), new Vector3(h, h, z), new Vector3(h, -h, z) }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back }, triangles = new[] { 0, 1, 2, 0, 2, 3 } }; }
        /// <summary>红圈，边上蹭掉一点墨，像真的章。</summary>
        static Texture2D PaintSeal()
        {
            const int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Seal", hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp }; var px = new Color[n * n]; var red = SealRed;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float r = new Vector2(x - 63.5f, y - 63.5f).magnitude + 2.2f * (Mathf.PerlinNoise(x * .11f, y * .11f) - .5f), on = Mathf.Clamp01(r - 50) * Mathf.Clamp01(61 - r) + Mathf.Clamp01(r - 43) * Mathf.Clamp01(46.5f - r), fill = r < 52 ? .16f : 0, worn = Mathf.Clamp01((Mathf.PerlinNoise(x * .19f + 9, y * .19f + 4) - .18f) * 6); px[y * n + x] = new Color(red.r, red.g, red.b, Mathf.Max(fill, Mathf.Clamp01(on)) * Mathf.Lerp(.35f, 1, worn));
                }
            t.SetPixels(px); t.Apply(); return t;
        }
        internal static readonly Color SealRed = PawsMat.Hex("#B5261E");

        static Material Back() { var t = CardArt.Back(); return PawsMat.Textured(t != null ? t : backTex != null ? backTex : backTex = PaintBack()); }

        static Mesh Shape()
        {
            if (mesh != null) return mesh; var o = new List<Vector2>();
            for (int c = 0; c < 4; c++)
            {
                var m = new Vector2((c == 0 || c == 3 ? 1 : -1) * (W / 2 - Corner), (c < 2 ? 1 : -1) * (H / 2 - Corner));
                for (int i = 0; i <= 4; i++) { float a = (c + i / 4f) * Mathf.PI / 2; o.Add(m + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Corner); }
            }
            int n = o.Count; var v = new List<Vector3>(); var no = new List<Vector3>(); var uv = new List<Vector2>(); var f = new List<int>(); var b = new List<int>(); var e = new List<int>();
            void Vert(Vector2 p, float z, Vector3 nn, float flip) { v.Add(new Vector3(p.x, p.y, z)); no.Add(nn); uv.Add(new Vector2(.5f + flip * p.x / W, .5f + p.y / H)); }
            Vert(Vector2.zero, -T / 2, Vector3.back, 1); foreach (var p in o) Vert(p, -T / 2, Vector3.back, 1);
            int k = v.Count; Vert(Vector2.zero, T / 2, Vector3.forward, -1); foreach (var p in o) Vert(p, T / 2, Vector3.forward, -1);
            int s = v.Count; foreach (var p in o) { var nn = new Vector3(p.x / W, p.y / H).normalized; Vert(p, -T / 2, nn, 1); Vert(p, T / 2, nn, 1); }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n; f.AddRange(new[] { 0, 1 + j, 1 + i }); b.AddRange(new[] { k, k + 1 + i, k + 1 + j });
                int a0 = s + i * 2, a1 = a0 + 1, b0 = s + j * 2, b1 = b0 + 1; e.AddRange(new[] { a0, b0, a1, b0, b1, a1 });
            }
            mesh = new Mesh { name = "Card", hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; mesh.SetVertices(v); mesh.SetNormals(no); mesh.SetUVs(0, uv); mesh.subMeshCount = 3; mesh.SetTriangles(f, 0); mesh.SetTriangles(b, 1); mesh.SetTriangles(e, 2); mesh.RecalculateBounds(); return mesh;
        }

        // ---- 占位图 ----
        static readonly Color ink = PawsMat.Hex("#2A2036");
        static Texture2D Plain(CardKind k)
        {
            if (frontTex.TryGetValue(k, out var t) && t != null) return t;
            string[] paper = { "#F3E7CB", "#C6D3E8", "#F2CE78", "#CFDDB0", "#EDBFA6" }; var c = PawsMat.Hex(paper[(int)k]); var line = Color.Lerp(c, ink, .45f);
            return frontTex[k] = Paint((x, y, d) => d < 5 ? c : d < 7 ? line : c);
        }
        static Texture2D PaintBack()
        {
            Color rim = PawsMat.Hex("#E9D9B4"), body = PawsMat.Hex("#1F5C63"), gold = PawsMat.Hex("#D9A25C");
            return Paint((x, y, d) => { if (d < 9) return rim; if (d > 13 && d < 16) return gold; float r = Mathf.Abs(x) / 30f + Mathf.Abs(y) / 42f; return r < .45f ? body : r < 1f ? gold : r > 1.12f && r < 1.2f ? gold : body; });
        }
        static Texture2D Paint(System.Func<float, float, float, Color> at)
        {
            const int w = 180, h = 261; var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "CardPlaceholder", hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset, anisoLevel = 4 }; var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = at(x - w / 2f, y - h / 2f, Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y)));
            t.SetPixels(px); t.Apply(); return t;
        }
    }

    /// <summary>占位牌面上的字。直接用字体贴图拼网格，会被爪子正常挡住。</summary>
    static class CardLabel
    {
        const int Px = 96; const float Lift = 0.0004f;
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>(); static readonly Dictionary<string, CardFace?> faces = new Dictionary<string, CardFace?>();
        static Material mat, red; static bool hooked, busy;

        public static void Add(CardFace face, Transform card) => Print(Lang.Now + face.ArtName, face, card, ref mat, PawsMat.Hex("#2A2036"));
        /// <summary>章上的字。</summary>
        public static void Ink(Transform seal) => Print(Lang.Now + "Seal", null, seal, ref red, CardLook.SealRed);
        static void Print(string key, CardFace? face, Transform card, ref Material mat, Color color)
        {
            if (!hooked) { hooked = true; Font.textureRebuilt += f => { if (f != PawsFont.Bold || busy) return; busy = true; foreach (var k in new List<string>(meshes.Keys)) if (meshes[k] != null) Fill(meshes[k], faces[k]); busy = false; }; }
            if (!meshes.TryGetValue(key, out var m) || m == null) { m = new Mesh { name = "Label_" + key, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; meshes[key] = m; faces[key] = face; bool was = busy; busy = true; Fill(m, face); busy = was; }
            if (mat == null) mat = new Material(PawsMat.Clear(color)) { name = "CardInk", hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset };
            mat.SetTexture("_BaseMap", PawsFont.Bold.material.mainTexture);
            var t = Prim.Node("Label", card); t.gameObject.AddComponent<MeshFilter>().sharedMesh = m; var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Fill(Mesh m, CardFace? face)
        {
            var font = PawsFont.Bold; string ok = Lang.T("准"), kind = face.HasValue ? CardCatalog.KindName(face.Value.Kind) : ""; font.RequestCharactersInTexture(ok + kind + "12345", Px);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); const float W = SeatMetrics.CardWidth, H = SeatMetrics.CardHeight, z = -SeatMetrics.CardThickness / 2 - Lift;
            void Put(string s, float cx, float cy, float size)   // 以 (cx,cy) 为中心写一行，size 是字高
            {
                float k = size / Px, w = 0; foreach (char c in s) { font.GetCharacterInfo(c, out var i, Px); w += i.advance * k; } float x = cx - w / 2;
                foreach (char c in s)
                {
                    font.GetCharacterInfo(c, out var i, Px); int n = v.Count; float y = cy - size * .36f;
                    v.Add(new Vector3(x + i.minX * k, y + i.minY * k, z)); v.Add(new Vector3(x + i.minX * k, y + i.maxY * k, z)); v.Add(new Vector3(x + i.maxX * k, y + i.maxY * k, z)); v.Add(new Vector3(x + i.maxX * k, y + i.minY * k, z));
                    uv.Add(i.uvBottomLeft); uv.Add(i.uvTopLeft); uv.Add(i.uvTopRight); uv.Add(i.uvBottomRight); tri.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 }); x += i.advance * k;
                }
            }
            if (face is CardFace f) { Put(f.Number.ToString(), -W / 2 + .0145f, H / 2 - .0165f, .026f); Put(kind, .004f, .002f, Lang.Latin ? .013f : .027f); } else Put(ok, 0, .0004f, Lang.Latin ? .016f : .021f);
            var no = new Vector3[v.Count]; for (int i = 0; i < no.Length; i++) no[i] = Vector3.back;
            m.Clear(); m.SetVertices(v); m.SetNormals(no); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds();
            foreach (var ink in new[] { mat, red }) if (ink != null) ink.SetTexture("_BaseMap", font.material.mainTexture);
        }
    }
}
