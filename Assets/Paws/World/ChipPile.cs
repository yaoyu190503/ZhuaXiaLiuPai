using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>牌桌上的一摞筹码，按数目换成四种颜色叠起来，大的在下面。边上嵌着米色的块，和真筹码一样。</summary>
    public static class ChipPile
    {
        // ---- 可调 ----
        /// <summary>筹码半径、厚度（米）；一摞最多叠几个，再多就在旁边另起一摞；最多画几个。</summary>
        public const float R = .0215f, H = .0060f; const int Seg = 20, Tall = 12, Most = 60;
        /// <summary>100、500、1000、5000 各是什么颜色。界面上的按钮也用它。</summary>
        public static readonly string[] Hex = { "#2B4F8A", "#A83A32", "#2E6B4A", "#C99A46" };

        /// <summary>这么多钱是哪几个筹码，大的在前。</summary>
        public static List<int> Split(int amount)
        {
            var l = new List<int>(); for (int k = Chips.Kinds.Length - 1; k >= 0; k--) for (; amount >= Chips.Kinds[k] && l.Count < Most; amount -= Chips.Kinds[k]) l.Add(k); return l;
        }
        public static Transform Make(Transform parent, int amount)
        {
            var t = Prim.Node("Chips", parent); t.gameObject.AddComponent<MeshFilter>(); t.gameObject.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Fill(t, amount); return t;
        }
        /// <summary>换个数目，还在原来的地方。</summary>
        public static void Fill(Transform t, int amount)
        {
            var kinds = Split(amount); var mats = new List<Material>(); for (int k = 0; k < Hex.Length; k++) if (kinds.Contains(k)) mats.Add(PawsMat.Lit(Hex[k], .25f)); mats.Add(PawsMat.Lit("#E9DFC8", .2f));
            t.GetComponent<MeshFilter>().sharedMesh = Shapes.Cached("Pile" + string.Join("", kinds), () => Build(kinds)); t.GetComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
        }

        static readonly Vector2[] beside = { Vector2.zero, new Vector2(2.1f, 0), new Vector2(1.05f, 1.82f), new Vector2(-1.05f, 1.82f), new Vector2(-2.1f, 0) };
        static Mesh Build(List<int> kinds)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>[Hex.Length + 1]; for (int i = 0; i < tri.Length; i++) tri[i] = new List<int>(); int cream = Hex.Length;
            void Quad(int to, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb) { int s = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); n.Add(na); n.Add(nb); n.Add(nb); n.Add(na); tri[to].AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 }); }
            for (int i = 0; i < kinds.Count; i++)
            {
                int k = kinds[i], up = i % Tall; var mid = new Vector3(beside[i / Tall].x * R + .0011f * Mathf.Cos(i * 2.4f), up * H, beside[i / Tall].y * R + .0011f * Mathf.Sin(i * 2.4f)); float turn = i * .65f; bool top = up == Tall - 1 || i == kinds.Count - 1;
                for (int s = 0; s < Seg; s++)
                {
                    float a = turn + s * Mathf.PI * 2 / Seg, b = turn + (s + 1) * Mathf.PI * 2 / Seg; Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), q = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)), h = Vector3.up * (H * .94f); int to = s % 5 == 0 ? cream : k;
                    Quad(to, mid + p * R, mid + q * R, mid + q * R + h, mid + p * R + h, p, q); Quad(to, mid + p * R + h, mid + q * R + h, mid + q * (R * .66f) + h, mid + p * (R * .66f) + h, Vector3.up, Vector3.up);
                    if (!top) continue; int c = v.Count; v.Add(mid + h); v.Add(mid + p * (R * .66f) + h); v.Add(mid + q * (R * .66f) + h); n.Add(Vector3.up); n.Add(Vector3.up); n.Add(Vector3.up); tri[cream].AddRange(new[] { c, c + 2, c + 1 });
                }
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, new Vector2[v.Count]); var used = new List<List<int>>(); foreach (var l in tri) if (l.Count > 0) used.Add(l); m.subMeshCount = used.Count; for (int i = 0; i < used.Count; i++) m.SetTriangles(used[i], i); m.RecalculateBounds(); return m;
        }
    }
}
