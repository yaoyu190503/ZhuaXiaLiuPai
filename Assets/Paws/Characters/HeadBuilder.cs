using System.Collections.Generic;
using UnityEngine;
using Paws.Core;

namespace Paws.Characters
{
    /// <summary>照 HeadPlan 把头拼出来，并算出嘴、下巴、后颈在表面上的位置。</summary>
    public sealed class HeadModel
    {
        public const float Cell = .0150f, Behind = .015f; // 头壳网格粗细；后脑勺更粗
        public readonly HeadPlan Plan; public readonly Sdf Field;
        /// <summary>锚点，头部坐标，已经贴在表面外侧一点点。</summary>
        public readonly Vector3 Mouth, Chin, NapeRight, NapeLeft;

        static readonly Dictionary<string, HeadModel> cache = new Dictionary<string, HeadModel>();
        /// <summary>同一只动物、同样的五官大小只算一次。后台线程也会来拿，所以要锁。</summary>
        public static HeadModel For(AnimalRecord a, AnimalLook look = null)
        {
            string key = a.Id + "_" + (look ?? plain).ShapeKey; lock (cache)
            {
                if (cache.TryGetValue(key, out var h)) return h; cache[key] = h = new HeadModel(HeadParts.For(a, look ?? plain)); if (look == null || look.PlainShape) return h;
                custom.Enqueue(key); if (custom.Count > 12) cache.Remove(custom.Dequeue()); return h; // 调过五官的只留最近十二个
            }
        }
        static readonly AnimalLook plain = new AnimalLook(); static readonly Queue<string> custom = new Queue<string>();

        HeadModel(HeadPlan p)
        {
            Plan = p; var k = p.Skull; var m = p.Muzzle; var f = Field = new Sdf(); f.Ball(k.At, k.Size, 0);
            if (k.Cheek != Vector3.zero) f.Ball(k.CheekAt, k.Cheek, .045f, true);
            if (k.Jaw != Vector3.zero) f.Ball(k.JawAt, k.Jaw, .045f);
            if (m.RootR > 0) f.Cone(m.Root, m.Tip, m.RootR, m.TipR, .040f, false, m.Scale);
            if (m.Chin != Vector3.zero) f.Ball(m.ChinAt, m.Chin, .022f);
            if (m.Puff != Vector3.zero) f.Ball(m.PuffAt, m.Puff, .010f, true);
            for (int i = 0; i < Tufts && k.Tuft > 0; i++) { TuftLine(k, i, out var a, out var e, out _); f.Cone(a, e, .046f, .0200f, .022f, true); }
            p.Lumps?.Invoke(f);
            const float lift = .004f;
            Mouth = Out(f.Hit(new Vector3(0, m.MouthY, .6f), Vector3.back)); Chin = Out(f.Hit(new Vector3(0, -.45f, m.ChinZ), Vector3.up));
            float side = Mathf.Clamp(f.Hit(new Vector3(.6f, -.03f, 0), Vector3.left).x - .085f, .055f, .100f); // 头宽的摸得靠外一点，牌从脑后露出来的多少才差不多
            NapeRight = Out(f.Hit(new Vector3(side, -.06f, -.6f), Vector3.forward)); NapeLeft = new Vector3(-NapeRight.x, NapeRight.y, NapeRight.z);
            Vector3 Out(Vector3 v) => v + f.Normal(v) * lift;
        }
        const int Tufts = 3;
        /// <summary>第 i 簇颊毛：从 a 长到 e，方向 d。粗的一段是头壳的一部分，所以和脸连着；只有尖是另外接的。</summary>
        static void TuftLine(SkullPart k, int i, out Vector3 a, out Vector3 e, out Vector3 d)
        {
            d = (k.TuftDir.normalized + Vector3.up * (.20f - .27f * i)).normalized; a = k.TuftFrom + new Vector3(-.030f, .020f - .020f * i, 0); e = a + d * k.Tuft * (i == 1 ? .82f : .70f);
        }
        Vector3 Face(float x, float y) => Field.Hit(new Vector3(x, y, .6f), Vector3.back);

        public Shape Build() { lock (this) { var s = Sculpt(); snout = s.Cut(Nose); return s; } }
        /// <summary>鼻头和周围一圈，能自己晃，见 NoseLife。做头的时候顺便切下来的，切过一次就拿走。</summary>
        public Shape BuildSnout() { lock (this) { var s = snout ?? Sculpt().Cut(Nose); snout = null; return s; } }
        public Coat BuildSnoutCoat(int quality = 2) { lock (this) { var c = snoutFur != null && snoutQuality == quality ? snoutFur : Grow(quality).Cut(Nose); snoutFur = null; return c; } }
        Shape snout; Coat snoutFur; int snoutQuality; NoseBones nose;
        public NoseBones Nose { get { if (nose != null) return nose; var m = Plan.Muzzle; var at = Face(0, m.NoseY); float size = Mathf.Clamp(m.Nose.x > 0 ? m.Nose.x : .034f * Plan.NoseScale, .017f, .048f); return nose = new NoseBones { Tip = at, Pivot = at + Vector3.back * size * .8f, Size = size, Far = Mathf.Min(size + .050f, .082f) }; } }
        /// <summary>整个头的毛。眼睛、鼻子、嘴和眉毛周围的毛短，表情不会被盖住；从鼻尖往后倒，两颊的往下垂。</summary>
        public Coat BuildCoat(int quality = 2) { lock (this) { var c = Grow(quality); snoutFur = c.Cut(Nose); snoutQuality = quality; return c; } }

        Shape Sculpt()
        {
            var s = Shape.Blob(Ink.Fur, Field, Cell, Behind); var k = Plan.Skull; var m = Plan.Muzzle;
            for (int i = 0; i < Tufts; i++) // 毛簇的尖
            {
                TuftLine(k, i, out var a, out var e, out var d); if (k.Tuft <= 0) break;
                var t = Shape.Tube(Ink.Fur, new[] { e - d * .020f, e, e + d * .044f }, x => x < .5f ? .0215f : Mathf.Lerp(.0215f, .0006f, x * 2 - 1), 8, 6, 1, Vector3.forward); s.Add(t).Add(t.Mirrored());
            }
            foreach (var mark in Plan.Marks) s.Paint(mark.Key, mark.Value, Ink.Fur, Ink.Light, Ink.Accent);
            skin = new Shape().Add(s); Muzzle(s, m);
            for (int side = -1; side <= 1; side += 2) Brow(s, Plan.Brow, side);
            foreach (var e in Plan.Extras) e(s, Field); return s;
        }

        // ---------- 毛 ----------
        Shape skin; // 光头，长毛的底子；毛长好就放掉
        static readonly Ink[] Hairy = { Ink.Fur, Ink.Light, Ink.Accent }, HairyEar = { Ink.Fur, Ink.Light, Ink.Accent, Ink.EarTip };

        Coat Grow(int quality)
        {
            var plan = Plan.Coat.At(quality); var c = new Coat(7); if (plan.Kind == CoatKind.None) return c; if (skin == null) Sculpt();
            var calm = new List<(Vector3 at, float near, float far)>(); var m = Plan.Muzzle; var e = Plan.Eye; var nose = Face(0, m.NoseY);
            for (int side = -1; side <= 1; side += 2)
            {
                calm.Add((Face(e.At.x * side, e.At.y), e.R * 1.02f, e.R * 1.1f + .045f));
                if (m.Mouth != null) foreach (var p in m.Mouth) calm.Add((Field.Snap(new Vector3(p.x * side, p.y, p.z)), .003f, .034f));
                if (m.Mouth != null) for (int i = 0; i < 4; i++) for (int k = 0; k < 3; k++) { var p = MouthAt(MouthLine(side), m.GapeWide * .27f * i); calm.Add((Field.Snap(p + Vector3.down * m.Gape * (.12f + .38f * k) * (1 - i * i * .07f)), .009f, .026f)); } // 下巴上张嘴会盖到的地方，毛也短一点
                if (Plan.Brow != null) for (int i = 0; i <= 4; i++) { var q = Vector2.Lerp(Plan.Brow.In, Plan.Brow.Out, i / 4f); calm.Add((Face(q.x * side, q.y), .004f, .026f)); }
            }
            calm.Add((nose, Mathf.Max(m.Nose.x, .012f), .105f));
            var quiet = calm.ToArray(); float Free(Vector3 p) // 一只要问十几万次，写得啰嗦一点但快
            {
                float f = 1; for (int i = 0; i < quiet.Length; i++) { ref var q = ref quiet[i]; float x = p.x - q.at.x, y = p.y - q.at.y, z = p.z - q.at.z, d = x * x + y * y + z * z; if (d >= q.far * q.far) continue; d = (Mathf.Sqrt(d) - q.near) / (q.far - q.near); if (d < f) f = d < 0 ? 0 : d; }
                return f;
            }
            float S(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
            float Region(Vector3 p)
            {
                float cheek = S(.045f, .105f, Mathf.Abs(p.x)) * S(.055f, -.015f, p.y), w = Mathf.Lerp(plan.Face, 1, cheek); w = Mathf.Lerp(w, plan.Crown, S(.05f, .10f, p.y)); return Mathf.Lerp(w, plan.Nape, S(-.03f, -.08f, p.z) * (1 - cheek * .6f));
            }
            Vector3 Flow(Vector3 p, Vector3 n) { float low = S(.05f, -.04f, p.y); return (p - nose).normalized + new Vector3(0, -.55f * low, -.45f); }
            c.Shells(skin, Hairy, plan.Layers, (p, n) => plan.Under * Mathf.Lerp(.16f, 1, Free(p)), Flow, plan.Lie);
            if (plan.Long > 0) c.Strands(skin, Hairy, (p, n) => plan.Long * Region(p) * Mathf.Lerp(.12f, 1, Free(p)), Flow, plan.Cover, plan.Clump, plan.Rise, plan.Droop, 3, plan.Thick);
            plan.Extra?.Invoke(c, Field, plan); skin = null; return c;
        }

        void Muzzle(Shape s, MuzzlePart m)
        {
            var tip = Face(0, m.NoseY); var c = tip + Vector3.forward * m.Nose.z * (1 - 2 * m.NoseSink + .3f);
            if (m.Nose.x > 0) s.Add(Shape.Sheet(Ink.Nose, 12, 7, true, (u, v) => // 倒三角圆鼻头：上宽下窄
            {
                float a = u * Mathf.PI * 2, b = v * Mathf.PI, y = Mathf.Sin(a) * Mathf.Sin(b), w = 1 + .26f * y; return new Vector3(Mathf.Cos(a) * Mathf.Sin(b) * m.Nose.x * w, y * m.Nose.y, Mathf.Cos(b) * m.Nose.z);
            }).Move(c));
            if (m.Nose.x > 0) s.Add(Shape.Ball(Ink.Glint, c + new Vector3(-m.Nose.x * .30f, m.Nose.y * .62f, m.Nose.z * .62f), new Vector3(m.Nose.x * .22f, m.Nose.y * .15f, m.Nose.z * .16f), 6, 4));
            if (m.Mouth != null)
            {
                if (m.Philtrum) { var l = new Vector3[6]; float y0 = m.NoseY - m.Nose.y * .7f; for (int i = 0; i < 6; i++) l[i] = Face(0, Mathf.Lerp(y0, m.Mouth[0].y, i / 5f)) + Vector3.forward * .0012f; s.Add(Shape.Tube(Ink.Mouth, l, t => .0024f, 6, 8, 1, Vector3.forward)); }
                for (int side = -1; side <= 1; side += 2) s.Add(Shape.Tube(Ink.Mouth, MouthLine(side), t => .0024f * (1 - .45f * t * t), 5, 10));
            }
            for (int side = -1; side <= 1; side += 2) for (int i = 0; i < m.Whiskers; i++)
            {
                float r = m.Whiskers > 1 ? i / (m.Whiskers - 1f) * 2 - 1 : 0; var a = m.WhiskerAt; a.x *= side; a.y -= r * .012f; a.z -= Mathf.Abs(r) * .006f; a = Field.Snap(a);
                var d = new Vector3(side, -r * .34f, -.10f).normalized; float L = m.WhiskerLength * (1 - .14f * Mathf.Abs(r));
                s.Add(Shape.Tube(Ink.EyeWhite, new[] { a - d * .004f, a + d * L * .5f + Vector3.up * .003f, a + d * L + Vector3.down * m.WhiskerDroop }, t => m.WhiskerThick * (1.05f - .85f * t), 4, 5));
            }
        }

        // ---------- 会说话的嘴。闭着时不显示，脸上还是原来那条嘴线，见 MouthLife ----------
        /// <summary>嘴线从正中到一边嘴角，已经贴在脸上。</summary>
        Vector3[] MouthLine(int side)
        {
            var m = Plan.Muzzle; var p = new Vector3[m.Mouth.Length]; for (int i = 0; i < p.Length; i++) { float t = (float)i / (p.Length - 1); var q = m.Mouth[i]; q.x *= side; q.y += ((side > 0 ? 1 : -.3f) * m.Smirk + m.Smile) * t * t; p[i] = Field.Snap(q, .0010f); } return p;
        }
        static Vector3 MouthAt(Vector3[] line, float x)
        {
            x = Mathf.Abs(x); for (int i = 1; i < line.Length; i++) { float a = Mathf.Abs(line[i - 1].x), b = Mathf.Abs(line[i].x); if (x <= b || i == line.Length - 1) return Vector3.Lerp(line[i - 1], line[i], b > a ? (x - a) / (b - a) : 0); } return line[0];
        }
        /// <summary>张开的嘴：里面、舌头和下唇。底子是闭着的样子，另带两个姿势：张大、收圆着张大。没有嘴线的返回 null。</summary>
        public Shape BuildMouth()
        {
            if (Plan.Muzzle.Mouth == null) return null; lock (this)
            {
                var shut = Gape(.02f, 0); var wide = Gape(1, 0); wide.Bones = Nose; var round = Gape(1, 1); wide.Poses = new List<Vector3[]> { wide.V.ToArray(), round.V.ToArray() }; for (int i = 0; i < wide.V.Count; i++) wide.V[i] = shut.V[i]; return wide;
            }
        }
        /// <summary>open 0 到 1 是张多大，round 1 是嘴收圆。不管填什么，点的个数和顺序都一样，才能互相变过去。</summary>
        Shape Gape(float open, float round)
        {
            var m = Plan.Muzzle; Vector3[] left = MouthLine(-1), right = MouthLine(1); float half = Mathf.Min(m.GapeWide, Mathf.Abs(right[right.Length - 1].x)) * Mathf.Lerp(1, .60f, round), drop = m.Gape * open * Mathf.Lerp(1, 1.08f, round); const int across = 18, deep = 5; const float lift = .0042f;
            Vector3 Top(float u) => MouthAt(u < 0 ? left : right, u * half); float lowest = 9; for (int i = -4; i <= 4; i++) lowest = Mathf.Min(lowest, Top(i * .2f).y);
            Vector3 Out(Vector3 p, float by) { for (int i = 0; i < 4 && Field.At(p) < by; i++) p += Field.Normal(p) * (by - Field.At(p)); return p; } // 陷进脸里的推出来，悬在下巴外面的不动
            Vector3 Low(float u)
            {
                float full = Mathf.Pow(Mathf.Max(0, 1 - u * u), .62f); var p = Top(u); p.y = Mathf.Lerp(p.y, lowest, full * Mathf.Min(1, open * 3)) - drop * full; p.z -= drop * .22f * full; return Out(p, lift);
            }
            Vector3 Ahead(float u) { var n = Field.Normal(Top(u)); n.y = 0; return n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.forward; }
            Vector3 Back(float u, float v) { var p = Vector3.Lerp(Top(u), Low(u), v); p -= Ahead(u) * Mathf.Sin(v * Mathf.PI) * drop * .45f; return Out(p, lift * (v <= 0 ? .4f : .85f)); } // 中间往里凹；尖嘴的下巴是悬空的，凹得出来，扁脸的会被脸挡住
            // 嘴里：一张深色的帘子，从嘴线挂到下唇
            var s = Shape.Sheet(Ink.Mouth, across, deep, false, (a, v) => Back(a * 2 - 1, v), Ahead(0));
            // 舌头：搭在下唇后面
            var at = Back(0, .76f); s.Add(Shape.Sheet(Ink.Tongue, 12, 7, true, (u, v) => { float a = u * Mathf.PI * 2, b = v * Mathf.PI; return Vector3.Scale(new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Sin(a) * Mathf.Sin(b), Mathf.Cos(b)), new Vector3(half * .52f, drop * .27f + .0003f, .0016f + drop * .06f)); }).Move(at));
            // 下唇和下巴：贴着口腔下沿的一圈肉，底下接回头上
            float thick = m.GapeLip * Mathf.Min(1, open * 4); s.Add(Shape.Sheet(ChinInk(Low(0) + Vector3.down * .006f), across, 6, false, (a, w) =>
            {
                float u = a * 2 - 1, r = thick * Mathf.Pow(Mathf.Max(0, 1 - u * u), .38f) + .0004f; Vector3 c = Low(u), n = Ahead(u); if (w >= 1) return Field.Snap(Top(u) + Vector3.down * (.012f + drop * .3f) - n * .030f, -.003f);
                float k = Mathf.Lerp(110, -120, w / (5f / 6)) * Mathf.Deg2Rad; return c + (n * Mathf.Cos(k) + Vector3.up * Mathf.Sin(k)) * r + Vector3.down * r * .55f;
            }, Ahead(0))); return s;
        }
        /// <summary>下巴这一块是什么颜色，和脸上的花纹一致。</summary>
        Ink ChinInk(Vector3 p) { var c = Ink.Fur; p = Field.Snap(p); foreach (var mark in Plan.Marks) if (mark.Value(p) > 0) c = mark.Key; return c; }

        // ---------- 耳朵。单独的零件，能自己动，见 EarLife。都用耳朵自己的坐标：原点在耳根，y 往耳尖 ----------
        /// <summary>side 是 1 右 -1 左，没有外耳时是 null。</summary>
        public EarPart EarOf(int side) => side > 0 ? Plan.Ear : Plan.EarLeft ?? Plan.Ear;
        public Pose EarAt(int side) { var e = EarOf(side); var q = Quaternion.Euler(e.Euler); return side > 0 ? new Pose(e.At, q) : new Pose(new Vector3(-e.At.x, e.At.y, e.At.z), new Quaternion(q.x, -q.y, -q.z, q.w)); }
        /// <summary>三节骨头的位置。</summary>
        public EarBones EarJoints(int side)
        {
            var e = EarOf(side); Vector3 M(float t) { var p = BendEar(e, Vector3.up * e.Height * t); p.x *= side; return p; } return new EarBones { Mid = M(EarBones.MidAt), End = M(EarBones.EndAt), Tip = M(.97f) };
        }
        /// <summary>耳朵的皮。带着骨头，网格会按离耳根多远绑好。</summary>
        public Shape BuildEar(int side)
        {
            var e = EarOf(side); var s = Ear(e, out var along); if (side < 0) s = s.Mirrored(); var at = s.V.ToArray(); var b = EarJoints(side); b.Along = Nearest; s.Bones = b; return s;
            float Nearest(Vector3 p) { float best = 1e9f, got = 0; for (int i = 0; i < at.Length; i++) { float x = at[i].x - p.x, y = at[i].y - p.y, z = at[i].z - p.z, d = x * x + y * y + z * z; if (d < best) { best = d; got = along[i]; } } return got; }
        }
        /// <summary>耳朵的毛：背面一层短绒，有的耳朵里和耳尖有一绺长毛。</summary>
        public Coat BuildEarCoat(int side, int quality = 2)
        {
            var plan = Plan.Coat.At(quality); var c = new Coat(side > 0 ? 8 : 9); if (plan.Kind == CoatKind.None) return c; var e = EarOf(side); var s = BuildEar(side); float k = Mathf.Min(1, e.Height / .09f); Vector3 M(float x, float y, float z) => new Vector3(x * side, y, z);
            c.Shells(s, HairyEar, Mathf.Min(7, plan.Layers), (p, n) => Mathf.Min(plan.Under, .0050f) * .8f * k, (p, n) => Vector3.up, plan.Lie);
            if (e.InnerFluff) for (int i = 0; i < 5; i++) { float x = (i - 2) * .0085f; c.Lock(Ink.Light, M(x, -.004f, .000f), M(x * 1.2f, .030f, .012f), M(x * 2.1f, .068f - Mathf.Abs(i - 2) * .009f, .005f), .0085f, 22, .0019f, Vector3.forward); }
            if (e.Tassel > 0) c.Lock(e.Tip, M(0, e.Height * .80f, -.004f), M(.002f, e.Height + e.Tassel * .35f, -.006f), M(.016f, e.Height + e.Tassel * 1.05f, -.016f), .0095f, 44, .0022f, Vector3.forward);
            return c.Tie(s.Bones);
        }
        /// <summary>along 是每个点离耳根多远，0 到 1，折起来的耳朵按没折时算。</summary>
        static Shape Ear(EarPart e, out float[] along)
        {
            float W(float t) => Mathf.Lerp(Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(Mathf.Max(0, t * 1.0f), 3.2f))) * (.80f + .26f * Mathf.Sin(t * 2.4f)), Mathf.Pow(Mathf.Max(0, 1 - t), .86f) * (1 + .62f * t), e.Point) * e.Width;
            float D(float t) => e.Depth * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(t, 4))) * Mathf.Lerp(1, .75f, t);
            float Mid(float x, float w) => w < 1e-5f ? 0 : -e.Cup * w * (1 - x * x / (w * w));
            float drop = .20f; // 根部埋进头壳的长度
            var s = Shape.Sheet(e.Back, 12, e.Rows, true, (u, v) =>
            {
                float t = Mathf.Lerp(-drop, 1, 1 - Mathf.Pow(1 - v, 1.25f)), a = u * Mathf.PI * 2, w = W(Mathf.Max(0, t)), x = Mathf.Cos(a) * w, z = Mid(x, w) + Mathf.Sin(a) * D(Mathf.Max(0, t)) * (Mathf.Sin(a) > 0 ? .55f : 1);
                return new Vector3(x, t * e.Height, z + w * e.Cup * .5f);
            });
            if (e.Inner != e.Back) s.Paint(e.Inner, p => { float t = p.y / e.Height; if (t >= 1) return -.01f; float w = W(Mathf.Max(0, t)); return Mathf.Min(Mathf.Min(w * .70f - Mathf.Abs(p.x), (.84f - t) * e.Height), (p.z - w * e.Cup * .5f - Mid(p.x, w)) * 3); }, e.Back);
            if (e.DarkTip > 0) s.Paint(e.Tip, p => p.y - e.Height * (1 - e.DarkTip) - .012f * Mathf.Cos(p.x * 220), e.Back);
            if (e.Tassel > 0) s.Add(Shape.Tube(e.Tip, new[] { new Vector3(0, e.Height * .84f, -.004f), new Vector3(.002f, e.Height + e.Tassel * .3f, -.006f), new Vector3(.014f, e.Height + e.Tassel, -.014f) }, t => .0105f * Mathf.Pow(1 - t, .8f) + .0004f, 6, 5));
            along = new float[s.V.Count]; for (int i = 0; i < along.Length; i++) along[i] = s.V[i].y / e.Height; if (e.Fold != 0 || e.FoldSide != 0) s.Deform(p => BendEar(e, p)); return s;
        }
        /// <summary>折耳：耳朵上没折时的一点，折过以后在哪。</summary>
        static Vector3 BendEar(EarPart e, Vector3 p)
        {
            if (e.Fold != 0) { var q = Bend(p.y, p.z, e.Fold); p = new Vector3(p.x, q.x, q.y); } if (e.FoldSide != 0) { var q = Bend(p.y, p.x, e.FoldSide); p = new Vector3(q.y, q.x, p.z); } return p;
            Vector2 Bend(float along, float off, float angle) // 一节一节弯过去，返回（高度，偏移）
            {
                if (along <= 0) return new Vector2(along, off); const int n = 12; float a = 0, y = 0, z = 0, dy = along / n;
                for (int i = 0; i < n; i++) { a = angle * Mathf.Deg2Rad * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(e.FoldFrom, e.FoldTo, along / e.Height * (i + .5f) / n)); y += Mathf.Cos(a) * dy; z += Mathf.Sin(a) * dy; }
                return new Vector2(y - Mathf.Sin(a) * off, z + Mathf.Cos(a) * off);
            }
        }

        /// <summary>眼睛摆在头上哪里。眼珠和眼皮是单独的零件（见 EyeLife），这样才能转、能眨。side 是 1 右 -1 左。</summary>
        /// <summary>挨揍的那一点：眼睛外下方的颧骨上，头部坐标。</summary>
        public Vector3 CheekAt(int side) { var e = Plan.Eye; return Face((e.At.x + e.R * .45f) * side, e.At.y - e.R * 1.15f); }
        public Matrix4x4 EyeAt(int side)
        {
            var e = Plan.Eye; return Matrix4x4.TRS(Face(e.At.x * side, e.At.y) + Vector3.back * e.R * e.Sink, Quaternion.Euler(0, e.Yaw * side, 0), new Vector3(e.Wide, e.Tall, 1) * e.R);
        }

        void Brow(Shape s, BrowPart b, int side)
        {
            if (b == null || b.Thick <= 0) return; float lift = side > 0 ? b.LiftRight : b.LiftLeft; int n = b.Curl > 0 ? 13 : 5;
            Vector2 Line(float t)
            {
                float k = b.Curl > 0 ? Mathf.Min(1, t / .5f) : t; var q = Vector2.Lerp(b.In, b.Out, k); q.y += b.Arch * Mathf.Sin(k * Mathf.PI) + lift * (.55f + .45f * k); if (b.Curl <= 0 || t <= .5f) return q;
                float u = (t - .5f) / .5f, a = (-90 + 330 * u) * Mathf.Deg2Rad, r = b.Curl * (1 - .5f * u); return q + new Vector2(Mathf.Cos(a) * r, b.Curl + Mathf.Sin(a) * r); // 眉尾往上卷一圈
            }
            void Stroke(float from, float to)
            {
                var pts = new Vector3[n]; for (int i = 0; i < n; i++) { var q = Line(Mathf.Lerp(from, to, i / (n - 1f))); var h = Face(q.x * side, q.y); pts[i] = h + Field.Normal(h) * b.Thick * .25f; }
                s.Add(Shape.Tube(Ink.Brow, pts, t => b.Thick * Mathf.Pow(Mathf.Sin(Mathf.Lerp(.22f, 1, Mathf.Lerp(from, to, t)) * Mathf.PI * .92f + .10f), .6f) * Mathf.Min(1, Mathf.Min(t, 1 - t) * 14 + .4f), 7, b.Curl > 0 ? 16 : 7, .8f, Vector3.forward));
            }
            if (b.Broken && side > 0) { Stroke(0, .52f); Stroke(.70f, 1); } else Stroke(0, 1);
        }
    }
}
