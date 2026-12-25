using System;
using System.Collections.Generic;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>一块形状上能用的颜色。每只动物把它们换成自己的材质，所以网格可以共用。</summary>
    public enum Ink
    {
        Fur, Light, Accent, Paw, Pad, Claw, Shirt, Apron, Pocket, Trim, Scarf, ScarfDark, Trousers,
        EyeWhite, Iris, Pupil, Glint, Lid, Brow, Nose, Mouth, EarInner, EarTip, Horn, Tooth,
        // 戴的东西
        Hat, HatBand, HatPale, Straw, Gold, Pearl, Frame, Lens,
        // 手指，可以和手掌不同色
        Toe,
        Tongue,
        // 正装：翻领的缎面、皮夹克的皮
        Lapel, Hide
    }

    /// <summary>代码生成的网格。先做出形状，再按函数上色、鼓起或抬高，最后变成 Mesh。</summary>
    public sealed class Shape
    {
        static readonly int Inks = Enum.GetValues(typeof(Ink)).Length;
        public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
        /// <summary>会动的零件才有，见 EarBones 和 NoseBones。</summary>
        public IBones Bones;
        /// <summary>另外几个姿势：每个点挪到哪。点的顺序和 V 一样，见 MouthLife。</summary>
        public List<Vector3[]> Poses;
        readonly List<int>[] tris = new List<int>[Inks];
        public Shape() { for (int i = 0; i < Inks; i++) tris[i] = new List<int>(); }
        /// <summary>某种颜色的三角面，三个一组，是 V 里的编号。</summary>
        public IReadOnlyList<int> Triangles(Ink ink) => tris[(int)ink];
        public int TriangleCount { get { int n = 0; foreach (var t in tris) n += t.Count; return n / 3; } }

        // ---------- 做形状 ----------

        /// <summary>参数曲面。u 绕一圈（ring=true 时首尾相接），v 沿长度。原点要在曲面内侧，朝向会自动判断。</summary>
        /// <param name="face">不写就当成包着原点的壳；一片单独的面写它朝哪边。</param>
        public static Shape Sheet(Ink ink, int nu, int nv, bool ring, Func<float, float, Vector3> f, Vector3? face = null)
        {
            var s = new Shape(); int w = ring ? nu : nu + 1;
            for (int j = 0; j <= nv; j++) for (int i = 0; i < w; i++) s.V.Add(f((float)i / nu, (float)j / nv));
            var t = s.tris[(int)ink];
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
            {
                int a = j * w + i, b = j * w + (i + 1) % w, c = a + w, d = b + w; s.Tri(t, a, c, b); s.Tri(t, b, c, d);
            }
            float vol = 0; for (int i = 0; i < t.Count; i += 3) vol += face.HasValue ? Vector3.Dot(face.Value, Vector3.Cross(s.V[t[i + 1]] - s.V[t[i]], s.V[t[i + 2]] - s.V[t[i]])) : Vector3.Dot(s.V[t[i]], Vector3.Cross(s.V[t[i + 1]], s.V[t[i + 2]]));
            if (vol < 0) Flip(t); s.Smooth(); return s;
        }
        void Tri(List<int> t, int a, int b, int c) { if (Vector3.Cross(V[b] - V[a], V[c] - V[a]).sqrMagnitude > 1e-16f) { t.Add(a); t.Add(b); t.Add(c); } }
        static void Flip(List<int> t) { for (int i = 0; i < t.Count; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); }

        /// <summary>沿一串点拉出的管子，两头收圆。radius(t) 给半径，flat 把截面沿 up 方向压扁。</summary>
        public static Shape Tube(Ink ink, IList<Vector3> path, Func<float, float> radius, int around = 8, int along = 8, float flat = 1, Vector3? up = null)
        {
            Vector3 P(float t) { float x = Mathf.Clamp01(t) * (path.Count - 1); int i = Mathf.Min((int)x, path.Count - 2); float k = x - i;
                Vector3 p0 = path[Mathf.Max(i - 1, 0)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(i + 2, path.Count - 1)];
                return .5f * (2 * p1 + (p2 - p0) * k + (2 * p0 - 5 * p1 + 4 * p2 - p3) * k * k + (3 * p1 - p0 - 3 * p2 + p3) * k * k * k); }
            var mid = P(.5f); var refUp = up ?? Vector3.up;
            var s = Sheet(ink, around, along, true, (u, v) =>
            {
                float t = v; var d = (P(t + .02f) - P(t - .02f)).normalized; var side = Vector3.Cross(refUp, d); if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(Vector3.right, d); side.Normalize(); var y = Vector3.Cross(d, side);
                float a = u * Mathf.PI * 2, r = v <= 0 || v >= 1 ? 0 : radius(t); return P(t) - mid + side * (Mathf.Cos(a) * r) + y * (Mathf.Sin(a) * r * flat);
            });
            return s.Move(Matrix4x4.Translate(mid));
        }
        /// <summary>椭球。</summary>
        public static Shape Ball(Ink ink, Vector3 c, Vector3 r, int around = 12, int along = 8) => Sheet(ink, around, along, true, (u, v) =>
        { float a = u * Mathf.PI * 2, b = v * Mathf.PI; return new Vector3(Mathf.Cos(a) * Mathf.Sin(b) * r.x, Mathf.Sin(a) * Mathf.Sin(b) * r.y, Mathf.Cos(b) * r.z); }).Move(Matrix4x4.Translate(c));

        /// <summary>
        /// 围着一根轴把距离场包成网格，适合躯干、手掌这种从轴上看得到每一处的形状，比 Blob 省一半面。
        /// rows 是每一圈在轴上的位置；alongZ=false 时轴是 Y，true 时轴是 Z；squash 是截面高宽比，扁的东西填小一点，点才分得匀。
        /// </summary>
        public static Shape Wrap(Ink ink, Sdf d, int around, float[] rows, bool alongZ = false, float squash = 1)
        {
            int n = rows.Length; Vector3 Axis(float h) => alongZ ? new Vector3(0, 0, h) : new Vector3(0, h, 0); var mid = Axis((rows[0] + rows[n - 1]) * .5f);
            return Sheet(ink, around, n + 1, true, (u, v) =>
            {
                int j = Mathf.RoundToInt(v * (n + 1)); float a = u * Mathf.PI * 2; var c = Axis(rows[Mathf.Clamp(j - 1, 0, n - 1)]); if (j == 0 || j == n + 1) return c - mid;
                var dir = (alongZ ? new Vector3(Mathf.Cos(a), Mathf.Sin(a) * squash, 0) : new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a) * squash)).normalized; return d.Hit(c + dir * .5f, -dir) - mid;
            }).Move(Matrix4x4.Translate(mid));
        }

        /// <summary>把距离场变成光滑网格。cell 是格子大小，越小面越多。z 小于 behind 的部分（后脑勺）格子拉长，省面。</summary>
        public static Shape Blob(Ink ink, Sdf d, float cell, float behind = -10)
        {
            var b = d.Bounds; b.Expand(cell * 5); var o = b.min; int nx = Mathf.CeilToInt(b.size.x / cell) + 1, ny = Mathf.CeilToInt(b.size.y / cell) + 1;
            var zs = new List<float>(); for (float z = b.max.z; z > b.min.z - cell * 2; z -= z < behind ? cell * 2.1f : cell) zs.Add(z); zs.Reverse(); int nz = zs.Count;
            var g = new float[nx * ny * nz]; int I(int x, int y, int z) => (z * ny + y) * nx + x;
            for (int z = 0; z < nz; z++) for (int y = 0; y < ny; y++) for (int x = 0; x < nx;)
            {
                float v = d.At(new Vector3(o.x + x * cell, o.y + y * cell, zs[z])); int skip = Mathf.Max(1, (int)(Mathf.Abs(v) * .5f / cell)); // 离表面远时跳着算
                for (int k = 0; k < skip && x < nx; k++, x++) g[I(x, y, z)] = v;
            }
            var s = new Shape(); var id = new int[g.Length];
            for (int z = 0; z < nz - 1; z++) for (int y = 0; y < ny - 1; y++) for (int x = 0; x < nx - 1; x++)
            {
                Vector3 sum = Vector3.zero; int n = 0;
                void Edge(int ax, int ay, int az, int bx, int by, int bz)
                {
                    float p = g[I(x + ax, y + ay, z + az)], q = g[I(x + bx, y + by, z + bz)]; if (p < 0 == q < 0) return;
                    sum += Vector3.Lerp(new Vector3(ax, ay, az), new Vector3(bx, by, bz), p / (p - q)); n++;
                }
                for (int a = 0; a < 2; a++) for (int c = 0; c < 2; c++) { Edge(0, a, c, 1, a, c); Edge(a, 0, c, a, 1, c); Edge(a, c, 0, a, c, 1); }
                if (n == 0) { id[I(x, y, z)] = -1; continue; }
                sum /= n; var pt = new Vector3(o.x + (x + sum.x) * cell, o.y + (y + sum.y) * cell, Mathf.Lerp(zs[z], zs[z + 1], sum.z)); for (int k = 0; k < 2; k++) pt -= d.Normal(pt) * Mathf.Clamp(d.At(pt), -cell * .5f, cell * .5f);
                id[I(x, y, z)] = s.V.Count; s.V.Add(pt); s.N.Add(d.Normal(pt));
            }
            var t = s.tris[(int)ink];
            for (int z = 1; z < nz - 1; z++) for (int y = 1; y < ny - 1; y++) for (int x = 1; x < nx - 1; x++)
            {
                bool c = g[I(x, y, z)] < 0;
                void Quad(bool other, int a, int b2, int e, int f) { if (c == other) return; if (!c) (b2, f) = (f, b2); t.Add(a); t.Add(b2); t.Add(e); t.Add(a); t.Add(e); t.Add(f); }
                Quad(g[I(x + 1, y, z)] < 0, id[I(x, y - 1, z - 1)], id[I(x, y, z - 1)], id[I(x, y, z)], id[I(x, y - 1, z)]);
                Quad(g[I(x, y + 1, z)] < 0, id[I(x - 1, y, z - 1)], id[I(x - 1, y, z)], id[I(x, y, z)], id[I(x, y, z - 1)]);
                Quad(g[I(x, y, z + 1)] < 0, id[I(x - 1, y - 1, z)], id[I(x, y - 1, z)], id[I(x, y, z)], id[I(x - 1, y, z)]);
            }
            return s;
        }

        // ---------- 改形状 ----------

        public Shape Move(Matrix4x4 m)
        {
            var inv = m.inverse.transpose; for (int i = 0; i < V.Count; i++) { V[i] = m.MultiplyPoint3x4(V[i]); N[i] = inv.MultiplyVector(N[i]).normalized; }
            if (m.determinant < 0) foreach (var t in tris) Flip(t); return this;
        }
        public Shape Move(Vector3 at, Vector3 euler = default) => Move(Matrix4x4.TRS(at, Quaternion.Euler(euler), Vector3.one));
        public Shape Mirrored() { var s = new Shape(); s.Add(this); return s.Move(Matrix4x4.Scale(new Vector3(-1, 1, 1))); }
        public Shape Add(Shape o) { int b = V.Count; V.AddRange(o.V); N.AddRange(o.N); for (int i = 0; i < Inks; i++) foreach (int k in o.tris[i]) tris[i].Add(k + b); return this; }

        public Shape Deform(Func<Vector3, Vector3> f) { for (int i = 0; i < V.Count; i++) V[i] = f(V[i]); Smooth(); return this; }

        /// <summary>f 大于 0 的地方换成 to 色。边界会沿 f=0 切开三角面，所以花纹边缘是干净的。from 不写就是所有颜色。</summary>
        public Shape Paint(Ink to, Func<Vector3, float> f, params Ink[] from)
        {
            var val = new Dictionary<int, float>(); var cut = new Dictionary<long, int>();
            for (int pass = 0; pass < 2; pass++) Refine(f, from);
            float F(int i) { if (!val.TryGetValue(i, out var x)) val[i] = x = f(V[i]); return x; }
            int Mid(int a, int b)
            {
                long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; if (cut.TryGetValue(k, out int m)) return m;
                bool up = F(a) > 0; float lo = 0, hi = 1; for (int i = 0; i < 9; i++) { float t = (lo + hi) * .5f; if (f(Vector3.Lerp(V[a], V[b], t)) > 0 == up) lo = t; else hi = t; }
                float h = Mathf.Clamp((lo + hi) * .5f, .02f, .98f); m = V.Count; V.Add(Vector3.Lerp(V[a], V[b], h)); N.Add(Vector3.Lerp(N[a], N[b], h).normalized); val[m] = 0; return cut[k] = m;
            }
            for (int c = 0; c < Inks; c++)
            {
                if (c == (int)to || (from.Length > 0 && Array.IndexOf(from, (Ink)c) < 0)) continue;
                var old = tris[c]; var keep = new List<int>(); var got = tris[(int)to];
                for (int i = 0; i < old.Count; i += 3)
                {
                    int a = old[i], b = old[i + 1], d = old[i + 2]; bool pa = F(a) > 0, pb = F(b) > 0, pd = F(d) > 0; int n = (pa ? 1 : 0) + (pb ? 1 : 0) + (pd ? 1 : 0);
                    if (n == 0 || n == 3) { var l = n == 3 ? got : keep; l.Add(a); l.Add(b); l.Add(d); continue; }
                    bool lone = n == 1; while ((F(a) > 0) != lone) { int x = a; a = b; b = d; d = x; } // 转到让 a 是落单的那个角
                    int ab = Mid(a, b), ad = Mid(a, d); var one = lone ? got : keep; var two = lone ? keep : got;
                    Tri(one, a, ab, ad); Tri(two, ab, b, d); Tri(two, ab, d, ad);
                }
                tris[c] = keep;
            }
            return this;
        }
        /// <summary>花纹比三角面还窄的地方先把面切小，不然细条纹会断。按边切，两侧用同一个中点，不会裂开。</summary>
        void Refine(Func<Vector3, float> f, Ink[] from)
        {
            var mid = new Dictionary<long, int>(); var sign = new Dictionary<int, bool>(); bool S(int i) { if (!sign.TryGetValue(i, out bool b)) sign[i] = b = f(V[i]) > 0; return b; }
            int Cut(int a, int b)
            {
                long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; if (mid.TryGetValue(k, out int m)) return m; bool sa = S(a), thin = false;
                if (sa == S(b)) for (int i = 1; i < 4 && !thin; i++) thin = f(Vector3.Lerp(V[a], V[b], i * .25f)) > 0 != sa; // 两头一样、中间不一样，说明花纹从中间穿过去了
                if (!thin) return mid[k] = -1; m = V.Count; V.Add((V[a] + V[b]) * .5f); N.Add((N[a] + N[b]).normalized); return mid[k] = m;
            }
            for (int c = 0; c < Inks; c++)
            {
                if (from.Length > 0 && Array.IndexOf(from, (Ink)c) < 0) continue; var old = tris[c]; var t = new List<int>(old.Count);
                for (int i = 0; i < old.Count; i += 3)
                {
                    int a = old[i], b = old[i + 1], d = old[i + 2], ab = Cut(a, b), bd = Cut(b, d), da = Cut(d, a), n = (ab >= 0 ? 1 : 0) + (bd >= 0 ? 1 : 0) + (da >= 0 ? 1 : 0);
                    if (n == 0) { t.Add(a); t.Add(b); t.Add(d); continue; }
                    if (n == 3) { Tri(t, a, ab, da); Tri(t, ab, b, bd); Tri(t, da, bd, d); Tri(t, ab, bd, da); continue; }
                    while (ab < 0 || (n == 2 && bd < 0)) { (a, b, d) = (b, d, a); (ab, bd, da) = (bd, da, ab); } // 转到让切开的边排在前面
                    if (n == 1) { Tri(t, a, ab, d); Tri(t, ab, b, d); } else { Tri(t, ab, b, bd); Tri(t, a, ab, bd); Tri(t, a, bd, d); }
                }
                tris[c] = t;
            }
        }
        /// <summary>把某种颜色的地方沿法线鼓起来，做肉垫。</summary>
        public Shape Puff(Ink ink, Func<Vector3, float> h)
        {
            var used = new HashSet<int>(tris[(int)ink]); var move = new Dictionary<int, Vector3>(); foreach (int i in used) move[i] = V[i] + N[i] * Mathf.Max(0, h(V[i])); foreach (var m in move) V[m.Key] = m.Value; Smooth(); return this;
        }
        /// <summary>把某种颜色整片抬高 h，边上补一圈厚度，做贴在身上的布。</summary>
        public Shape Raise(Ink ink, float h)
        {
            var t = tris[(int)ink]; var map = new Dictionary<int, int>(); var edges = new HashSet<long>(); long K(int a, int b) => ((long)a << 32) | (uint)b;
            for (int i = 0; i < t.Count; i += 3) for (int k = 0; k < 3; k++) edges.Add(K(t[i + k], t[i + (k + 1) % 3]));
            int Up(int i) { if (!map.TryGetValue(i, out int j)) { map[i] = j = V.Count; V.Add(V[i] + N[i] * h); N.Add(N[i]); } return j; }
            var wall = new List<int>();
            foreach (long e in edges)
            {
                int a = (int)(e >> 32), b = (int)(e & 0xffffffff); if (edges.Contains(K(b, a))) continue;
                Vector3 pa = V[a], pb = V[b], up = N[a] * h, n = Vector3.Cross(pb - pa, -up).normalized; if (n == Vector3.zero) continue; n = -n; int s = V.Count;
                V.Add(pa); V.Add(pb); V.Add(pa + N[a] * h); V.Add(pb + N[b] * h); for (int k = 0; k < 4; k++) N.Add(n);
                wall.AddRange(Vector3.Dot(Vector3.Cross(pb - pa, up), n) > 0 ? new[] { s, s + 1, s + 2, s + 1, s + 3, s + 2 } : new[] { s, s + 2, s + 1, s + 1, s + 2, s + 3 });
            }
            for (int i = 0; i < t.Count; i++) t[i] = Up(t[i]); t.AddRange(wall); return this;
        }

        /// <summary>按位置合并后重新算平滑法线。</summary>
        public void Smooth()
        {
            var sum = new Dictionary<Vector3Int, Vector3>(); Vector3Int Q(Vector3 p) => Vector3Int.RoundToInt(p * 20000f);
            foreach (var t in tris) for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = V[t[i]], b = V[t[i + 1]], c = V[t[i + 2]], n = Vector3.Cross(b - a, c - a) * 1e4f;
                for (int k = 0; k < 3; k++) { var q = Q(V[t[i + k]]); sum.TryGetValue(q, out var x); sum[q] = x + n; }
            }
            N.Clear(); foreach (var v in V) N.Add(sum.TryGetValue(Q(v), out var n) && n != Vector3.zero ? n.normalized : Vector3.up);
        }

        /// <summary>把会跟着 b 动的那一块切出来，剩下的还是死的。切口上的点一点都不动，所以看不出缝。</summary>
        public Shape Cut(IBones b)
        {
            var part = new Shape { Bones = b }; var map = new int[V.Count]; var on = new bool[V.Count]; for (int i = 0; i < map.Length; i++) { map[i] = -1; on[i] = b.Of(V[i]).weight1 > 0; }
            int At(int i) { if (map[i] < 0) { map[i] = part.V.Count; part.V.Add(V[i]); part.N.Add(N[i]); } return map[i]; }
            for (int c = 0; c < Inks; c++) { var t = tris[c]; var keep = new List<int>(t.Count); for (int i = 0; i < t.Count; i += 3) if (on[t[i]] || on[t[i + 1]] || on[t[i + 2]]) for (int k = 0; k < 3; k++) part.tris[c].Add(At(t[i + k])); else for (int k = 0; k < 3; k++) keep.Add(t[i + k]); tris[c] = keep; }
            return part;
        }

        /// <summary>变成 Mesh。inks 按子网格顺序列出用到的颜色。</summary>
        MeshPack pack; Vector3[] at, up; BoneWeight[] tied; List<Vector3[]> moves;
        /// <summary>做网格里费时间的那一半：去掉没用到的点、排好顺序、算好跟哪根骨头。后台线程就能做，ToMesh 只剩装进去。</summary>
        public Shape Pack()
        {
            var map = new int[V.Count]; for (int i = 0; i < map.Length; i++) map[i] = -1; var v = new List<Vector3>(); var n = new List<Vector3>(); pack = new MeshPack();
            for (int c = 0; c < Inks; c++)
            {
                if (tris[c].Count == 0) continue; var t = tris[c].ToArray(); for (int i = 0; i < t.Length; i++) { int k = t[i]; if (map[k] < 0) { map[k] = v.Count; v.Add(V[k]); n.Add(N[k]); } t[i] = map[k]; } pack.Add((Ink)c, t);
            }
            at = v.ToArray(); up = n.ToArray(); pack.Close(at); if (Bones != null) { tied = new BoneWeight[at.Length]; for (int i = 0; i < at.Length; i++) tied[i] = Bones.Of(at[i]); }
            if (Poses != null) { moves = new List<Vector3[]>(); foreach (var pose in Poses) { var d = new Vector3[at.Length]; for (int i = 0; i < map.Length; i++) if (map[i] >= 0) d[map[i]] = pose[i] - V[i]; moves.Add(d); } } return this;
        }
        public Mesh ToMesh(string name, out Ink[] inks)
        {
            if (pack == null) Pack(); var m = new Mesh { name = name, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; m.SetVertices(at); m.SetNormals(up); pack.Into(m); if (tied != null) { m.boneWeights = tied; m.bindposes = Bones.Binds; }
            if (moves != null) for (int p = 0; p < moves.Count; p++) m.AddBlendShapeFrame("pose" + p, 100, moves[p], null, null); inks = pack.Used.ToArray(); pack = null; at = up = null; tied = null; moves = null; return m;
        }
    }
}
