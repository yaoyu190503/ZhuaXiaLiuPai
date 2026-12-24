using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Paws.Characters
{
    /// <summary>
    /// 一身毛的网格，配 Paws/Fur 着色器。先有光身子（Shape），再往上长：
    /// Shells 是一层层薄壳，做密密的短毛和底绒；Strands 是一根根毛片，做长毛；Curl 是一个个小卷。
    /// 随机数都从固定的种子来，同一只动物每次长出来的毛一样。
    /// </summary>
    public sealed class Coat
    {
        static readonly int Inks = Enum.GetValues(typeof(Ink)).Length;
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector4> tan = new List<Vector4>(), root = new List<Vector4>(), info = new List<Vector4>();
        readonly List<int>[] tris = new List<int>[Inks]; readonly System.Random rnd;
        public Coat(int seed) { rnd = new System.Random(seed); for (int i = 0; i < Inks; i++) tris[i] = new List<int>(); }
        public bool Empty => v.Count == 0;
        public int TriangleCount { get { int c = 0; foreach (var t in tris) c += t.Count; return c / 3; } }
        float R() => (float)rnd.NextDouble();
        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();

        int Put(Vector3 p, Vector3 normal, Vector3 along, Vector3 from, float h, float kind, float random, float side, float dark)
        {
            v.Add(p); n.Add(normal); tan.Add(new Vector4(along.x, along.y, along.z, 1)); root.Add(new Vector4(from.x, from.y, from.z, h)); info.Add(new Vector4(kind, random, side, dark)); return v.Count - 1;
        }
        static Vector3 Flat(Vector3 d, Vector3 n) { d -= n * Vector3.Dot(d, n); float m = d.magnitude; return m < 1e-5f ? Vector3.Cross(n, Mathf.Abs(n.x) < .9f ? Vector3.right : Vector3.up).normalized : d / m; }

        // ---------- 短毛 ----------

        /// <summary>
        /// layers 层薄壳。len 给出每处的毛长（米），0 就是不长；flow 是毛倒向哪边；lie 是毛尖倒下去的程度，0 直立，1 倒出一个毛长。
        /// </summary>
        public Coat Shells(Shape s, Ink[] inks, int layers, Func<Vector3, Vector3, float> len, Func<Vector3, Vector3, Vector3> flow, float lie)
        {
            var L = new float[s.V.Count]; var F = new Vector3[s.V.Count]; var known = new bool[s.V.Count];
            void Know(int i) { if (known[i]) return; known[i] = true; L[i] = Mathf.Max(0, len(s.V[i], s.N[i])); F[i] = Flat(flow(s.V[i], s.N[i]), s.N[i]); }
            foreach (var ink in inks) foreach (int i in s.Triangles(ink)) Know(i);
            var map = new int[s.V.Count];
            for (int k = 0; k <= layers; k++)
            {
                float h = (float)k / layers; for (int i = 0; i < map.Length; i++) map[i] = -1;
                int At(int i)
                {
                    if (map[i] >= 0) return map[i]; var up = s.N[i]; float l = L[i]; // 倒下去的毛，离皮肤的高度也跟着矮一点
                    return map[i] = Put(s.V[i] + up * (.0003f + .0001f * k + l * h * (1 - .30f * lie * h)) + F[i] * (l * lie * h * h), up, (up * (1 - h * .6f) + F[i] * lie).normalized, s.V[i], h, l, 0, 0, 0);
                }
                foreach (var ink in inks)
                {
                    var from = s.Triangles(ink); var to = tris[(int)ink];
                    for (int i = 0; i < from.Count; i += 3) { int a = from[i], b = from[i + 1], c = from[i + 2]; if (Mathf.Max(L[a], L[b], L[c]) < .0006f) continue; to.Add(At(a)); to.Add(At(b)); to.Add(At(c)); }
                }
            }
            return this;
        }

        // ---------- 长毛 ----------

        /// <summary>一根毛：从 p 长出来，先立起来再倒向 f，尖往 pull 靠。</summary>
        void Strand(Ink ink, Vector3 p, Vector3 up, Vector3 f, float len, float width, float rise, float droop, Vector3 pull, float random, int parts)
        {
            var side = Vector3.Cross(up, f).normalized; float roll = R(-.55f, .55f); var wide = (side + up * roll).normalized; var at = p - up * .0012f; int a = -1, b = -1; var t = tris[(int)ink]; float step = len / parts, bend = R(-.22f, .22f);
            for (int i = 0; i <= parts; i++)
            {
                float h = (float)i / parts; var d = (up * Mathf.Lerp(rise, .06f, Mathf.Sqrt(h)) + f + side * (bend * h) + Vector3.down * (droop * h)).normalized; var q = at + pull * (h * h);
                var nn = (up + f * .15f).normalized; float w = width * (h < .35f ? Mathf.Lerp(.70f, 1, h / .35f) : Mathf.Pow(1 - (h - .35f) / .65f, .8f)) * .5f;
                if (i == parts) { int c = Put(q, nn, d, p, 1, -1, random, 0, 0); t.Add(a); t.Add(b); t.Add(c); break; }
                int x = Put(q - wide * w, (nn - side * .35f).normalized, d, p, h, -1, random, -1, 0), y = Put(q + wide * w, (nn + side * .35f).normalized, d, p, h, -1, random, 1, 0);
                if (i > 0) { t.Add(a); t.Add(b); t.Add(y); t.Add(a); t.Add(y); t.Add(x); } a = x; b = y; at += d * step;
            }
        }

        /// <summary>
        /// 在表面撒满一根根的长毛。len 每处多长，flow 往哪边长；cover 大约盖几层；clump 是一撮毛有多宽，同一撮的毛尖会聚到一起。
        /// </summary>
        public Coat Strands(Shape s, Ink[] inks, Func<Vector3, Vector3, float> len, Func<Vector3, Vector3, Vector3> flow, float cover = 2.2f, float clump = .013f, float rise = .75f, float droop = .25f, int parts = 3, float thick = 1)
        {
            foreach (var ink in inks)
            {
                var from = s.Triangles(ink); float owed = 0;
                for (int i = 0; i < from.Count; i += 3)
                {
                    int a = from[i], b = from[i + 1], c = from[i + 2]; Vector3 A = s.V[a], B = s.V[b], C = s.V[c]; var mid = (A + B + C) / 3; float l0 = len(mid, (s.N[a] + s.N[b] + s.N[c]).normalized); if (l0 < .003f) continue;
                    float w0 = Width(l0) * thick; owed += Vector3.Cross(B - A, C - A).magnitude * .5f * cover / (l0 * w0 * .75f);
                    for (; owed > 0; owed--)
                    {
                        float x = R(), y = R(); if (x + y > 1) { x = 1 - x; y = 1 - y; } var p = A + (B - A) * x + (C - A) * y; var up = (s.N[a] * (1 - x - y) + s.N[b] * x + s.N[c] * y).normalized; float l = len(p, up); if (l < .003f) continue;
                        var f = Flat(flow(p, up), up); var home = Clump(p, clump, out float hr); l *= R(.70f, 1.12f) * (.82f + .36f * hr); var pull = home - p; pull -= up * Vector3.Dot(pull, up); if (pull.magnitude > clump) pull = pull.normalized * clump;
                        Strand(ink, p, up, f, l, Width(l) * thick * R(.8f, 1.2f), rise * R(.7f, 1.3f), droop, pull * .62f, Mathf.Clamp01(hr * .65f + R() * .45f - .05f), parts);
                    }
                }
            }
            return this;
        }
        static float Width(float l) => Mathf.Clamp(l * .075f, .0011f, .0027f);
        /// <summary>离 p 最近的那一撮的中心。</summary>
        static Vector3 Clump(Vector3 p, float size, out float random)
        {
            var q = p / size; int X = Mathf.FloorToInt(q.x), Y = Mathf.FloorToInt(q.y), Z = Mathf.FloorToInt(q.z); float best = 1e9f; var home = p; random = 0;
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
            {
                uint h = (uint)((X + x) * 73856093 ^ (Y + y) * 19349663 ^ (Z + z) * 83492791); h ^= h >> 13; h *= 1274126177; h ^= h >> 16; var c = new Vector3(X + x + (h & 255) / 255f, Y + y + (h >> 8 & 255) / 255f, Z + z + (h >> 16 & 255) / 255f);
                float d = (c - q).sqrMagnitude; if (d < best) { best = d; home = c * size; random = (h >> 24) / 255f; }
            }
            return home;
        }

        /// <summary>一绺毛：沿一条线长出来，根部粗 r，尖上收拢。做胡子、耳尖和耳朵里的毛。</summary>
        public Coat Lock(Ink ink, Vector3 a, Vector3 b, Vector3 c, float r, int count, float width, Vector3 face)
        {
            Vector3 P(float t) => Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t); var t0 = tris[(int)ink]; const int parts = 4;
            for (int i = 0; i < count; i++)
            {
                float ang = R(0, Mathf.PI * 2), rr = Mathf.Sqrt(R()) * r, start = R(0, .22f), end = R(.72f, 1); var ax = (b - a).normalized; var e1 = Vector3.Cross(ax, face).normalized; var e2 = Vector3.Cross(e1, ax); var off = (e1 * Mathf.Cos(ang) + e2 * Mathf.Sin(ang)) * rr; float tone = R(); int x0 = -1, y0 = -1;
                for (int k = 0; k <= parts; k++)
                {
                    float h = (float)k / parts, t = Mathf.Lerp(start, end, h); var d = (P(t + .02f) - P(t - .02f)).normalized; var q = P(t) + off * (1 - .85f * h * h); var nn = (off.normalized + face * .8f).normalized; var side = Vector3.Cross(nn, d).normalized; float w = width * .5f * Mathf.Pow(1 - h, .7f);
                    if (k == parts) { int z = Put(q, nn, d, a + off, 1, -1, tone, 0, 0); t0.Add(x0); t0.Add(y0); t0.Add(z); break; }
                    int x = Put(q - side * w, nn, d, a + off, h, -1, tone, -1, 0), y = Put(q + side * w, nn, d, a + off, h, -1, tone, 1, 0); if (k > 0) { t0.Add(x0); t0.Add(y0); t0.Add(y); t0.Add(x0); t0.Add(y); t0.Add(x); } x0 = x; y0 = y;
                }
            }
            return this;
        }

        // ---------- 卷毛 ----------

        /// <summary>simple 是身上用的，面少一半。一个小卷：从外圈往里绕着爬高，像蜗牛壳。c 是贴着皮肤的中心，up 朝外，size 是外圈半径。</summary>
        public Coat Curl(Ink ink, Vector3 c, Vector3 up, float size, bool simple = false)
        {
            float turns = R(1.5f, 2.1f), phase = R(0, Mathf.PI * 2), hand = R() < .5f ? -1 : 1, thick = size * R(.27f, .33f), tone = R(); var e1 = Flat(new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)), up); var e2 = Vector3.Cross(up, e1); var lean = (e1 * R(-1, 1) + e2 * R(-1, 1)) * .22f;
            int along = Mathf.RoundToInt((simple ? 8 : 11) * turns), around = simple ? 4 : 6; var t = tris[(int)ink]; int first = v.Count;
            Vector3 P(float h) { float a = phase + hand * turns * Mathf.PI * 2 * h, r = (size - thick) * Mathf.Pow(1 - h, .75f), y = size * (.10f + .62f * Mathf.Pow(h, .8f)); return c + e1 * (Mathf.Cos(a) * r) + e2 * (Mathf.Sin(a) * r) + (up + lean) * y; }
            for (int i = 0; i <= along; i++)
            {
                float h = (float)i / along; var p = P(h); var d = (P(h + .01f) - P(h - .01f)).normalized; var side = Vector3.Cross(up, d).normalized; var top = Vector3.Cross(d, side); float r = thick * Mathf.Min(1, Mathf.Min(h * 7 + .25f, (1 - h) * 5 + .35f)) * Mathf.Lerp(1, .78f, h);
                for (int k = 0; k <= around; k++) { float a = Mathf.PI * 2 * k / around; var o = side * Mathf.Cos(a) + top * Mathf.Sin(a); Put(p + o * r, o, d, p, h, -2, tone, a, Mathf.Clamp01(.30f + .45f * Vector3.Dot(o, up) + .40f * h)); }
            }
            for (int i = 0; i < along; i++) for (int k = 0; k < around; k++) { int a = first + i * (around + 1) + k, b = a + around + 1; t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1); }
            return this;
        }

        /// <summary>一个点 36 字节：位置用整精度，其余压成半精度或一个字节，六个人同桌也不占太多显存。</summary>
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Pack = 4)] struct Packed { public Vector3 P; public uint N, T; public ulong Root, Info; }
        static readonly VertexAttributeDescriptor[] layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 4),
        };
        static uint Small(Vector3 d, float w) { uint B(float x) => (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(x, -1, 1) * 127); return B(d.x) | B(d.y) << 8 | B(d.z) << 16 | B(w) << 24; }
        static ulong Half(Vector4 a) => Mathf.FloatToHalf(a.x) | (ulong)Mathf.FloatToHalf(a.y) << 16 | (ulong)Mathf.FloatToHalf(a.z) << 32 | (ulong)Mathf.FloatToHalf(a.w) << 48;

        // 会动的零件上的毛：每根毛整根跟着毛根走。后台就算好，做网格时不用再等
        IBones bones; BoneWeight[] tied;
        public Coat Tie(IBones b)
        {
            bones = b; tied = new BoneWeight[v.Count]; var known = new Dictionary<Vector3, BoneWeight>(); for (int i = 0; i < tied.Length; i++) { Vector3 p = root[i]; if (!known.TryGetValue(p, out var w)) known[p] = w = b.Of(p); tied[i] = w; } return this;
        }

        /// <summary>把毛根长在会动的那一块上的毛切出来，剩下的重新排紧。几乎不动的那一圈不算，省一点电脑。</summary>
        public Coat Cut(IBones b)
        {
            var part = new Coat(0); var on = new bool[v.Count]; var known = new Dictionary<Vector3, bool>(); for (int i = 0; i < on.Length; i++) { Vector3 p = root[i]; if (!known.TryGetValue(p, out var yes)) known[p] = yes = b.Of(p).weight1 > .05f; on[i] = yes; }
            var rest = new Coat(0); int[] a = new int[on.Length], z = new int[on.Length]; for (int i = 0; i < a.Length; i++) a[i] = z[i] = -1;
            int Move(Coat to, int[] map, int i) { if (map[i] < 0) { map[i] = to.v.Count; to.v.Add(v[i]); to.n.Add(n[i]); to.tan.Add(tan[i]); to.root.Add(root[i]); to.info.Add(info[i]); } return map[i]; }
            for (int c = 0; c < Inks; c++) { var t = tris[c]; for (int i = 0; i < t.Count; i += 3) { bool mine = on[t[i]] || on[t[i + 1]] || on[t[i + 2]]; for (int k = 0; k < 3; k++) (mine ? part : rest).tris[c].Add(Move(mine ? part : rest, mine ? a : z, t[i + k])); } }
            void Take<T>(List<T> to, List<T> from) { to.Clear(); to.AddRange(from); to.TrimExcess(); } Take(v, rest.v); Take(n, rest.n); Take(tan, rest.tan); Take(root, rest.root); Take(info, rest.info); for (int c = 0; c < Inks; c++) tris[c] = rest.tris[c]; return part.Tie(b);
        }

        public Mesh ToMesh(string name, out Ink[] inks)
        {
            var used = new List<Ink>(); for (int i = 0; i < Inks; i++) if (tris[i].Count > 0) used.Add((Ink)i);
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            if (tied != null) // 要跟着骨头动的网格，显卡只认整精度
            {
                m.SetVertices(v); m.SetNormals(n); m.SetTangents(tan); m.SetUVs(0, root); m.SetUVs(1, info); m.boneWeights = tied; m.bindposes = bones.Binds; m.subMeshCount = used.Count; for (int i = 0; i < used.Count; i++) m.SetTriangles(tris[(int)used[i]], i, false); m.RecalculateBounds(); inks = used.ToArray(); return m;
            }
            var data = new Packed[v.Count]; for (int i = 0; i < data.Length; i++) data[i] = new Packed { P = v[i], N = Small(n[i], 0), T = Small(tan[i], 1), Root = Half(root[i]), Info = Half(info[i]) };
            m.SetVertexBufferParams(data.Length, layout); m.SetVertexBufferData(data, 0, 0, data.Length); m.subMeshCount = used.Count; for (int i = 0; i < used.Count; i++) m.SetTriangles(tris[(int)used[i]], i, false);
            m.RecalculateBounds(); m.UploadMeshData(Application.isPlaying); inks = used.ToArray(); return m;
        }
    }
}
