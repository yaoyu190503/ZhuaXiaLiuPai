using System;
using System.Collections.Generic;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>一条尾巴怎么长：沿哪条线、多粗、什么颜色、多长的毛。坐标从尾巴根量起，+Z 是身子前面。</summary>
    public sealed class TailPlan
    {
        public Vector3[] Path; public Func<float, float> Thick; public float Flat = 1; public Ink Ink = Ink.Fur; public int Around = 12, Along = 16;
        /// <summary>花纹：沿尾巴走了多少（0 到 1），大于 0 就是这个颜色。</summary>
        public readonly List<KeyValuePair<Ink, Func<float, float>>> Marks = new List<KeyValuePair<Ink, Func<float, float>>>();
        /// <summary>长毛有多长；短绒占身上的几成。</summary>
        public float Fluff; public float Down = 1;
        /// <summary>甩得有多开，1 是平常。</summary>
        public float Sway = 1;
        public TailPlan Mark(Ink ink, Func<float, float> f) { Marks.Add(new KeyValuePair<Ink, Func<float, float>>(ink, f)); return this; }

        Vector3[] line; const int Steps = 60;
        Vector3[] Line { get { if (line != null) return line; var l = new Vector3[Steps + 1]; for (int i = 0; i <= Steps; i++) l[i] = At((float)i / Steps); return line = l; } }
        /// <summary>尾巴中线上的一点，和 Shape.Tube 走同一条弧线。</summary>
        public Vector3 At(float k)
        {
            float f = Mathf.Clamp01(k) * (Path.Length - 1); int i = Mathf.Min((int)f, Path.Length - 2); float t = f - i; Vector3 b = Path[i], c = Path[i + 1], a = Path[Mathf.Max(i - 1, 0)], d = Path[Mathf.Min(i + 2, Path.Length - 1)];
            return .5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
        }
        public Vector3 Way(float k) => (At(Mathf.Min(1, k + .02f)) - At(Mathf.Max(0, k - .02f))).normalized;
        /// <summary>离哪一处最近，0 是尾巴根，1 是尾巴尖。</summary>
        public float Near(Vector3 p) { float best = 1e9f; int got = 0; var l = Line; for (int i = 0; i <= Steps; i++) { float d = (l[i] - p).sqrMagnitude; if (d < best) { best = d; got = i; } } return (float)got / Steps; }
    }

    /// <summary>尾巴里的一串骨头，每节管一段。</summary>
    public sealed class TailBones : IBones
    {
        public const int Count = 6; readonly TailPlan plan; public TailBones(TailPlan p) { plan = p; }
        public Vector3 Joint(int i) => i == 0 ? Vector3.zero : plan.At((i - 1) / (float)(Count - 1));
        public Matrix4x4[] Binds { get { var m = new Matrix4x4[Count]; for (int i = 0; i < Count; i++) m[i] = Matrix4x4.Translate(-Joint(i)); return m; } }
        public BoneWeight Of(Vector3 p)
        {
            float f = plan.Near(p) * (Count - 1); int i = Mathf.Clamp((int)f, 0, Count - 2); float t = Mathf.SmoothStep(0, 1, f - i); return new BoneWeight { boneIndex0 = i, weight0 = 1 - t, boneIndex1 = i + 1, weight1 = t };
        }
    }

    /// <summary>二十只动物的尾巴。没有尾巴的返回 null：水豚、树懒和蛙。</summary>
    public static class Tails
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static float Taper(float t, float a, float mid, float b, float peak = .55f) => t < peak ? Mathf.Lerp(a, mid, Mathf.SmoothStep(0, 1, t / peak)) : Mathf.Lerp(mid, b, Mathf.Pow((t - peak) / (1 - peak), 1.6f));
        static float Rings(float t, int n, float w) { float x = t * n; x -= Mathf.Floor(x); return w - Mathf.Abs(x - .5f); }
        static readonly Dictionary<string, TailPlan> made = new Dictionary<string, TailPlan>();
        public static TailPlan For(string id) { lock (made) { if (!made.TryGetValue(id, out var t)) made[id] = t = Make(id); return t; } }
        static TailPlan Make(string id)
        {
            switch (id)
            {
                case "otter": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, -.05f, -.11f), V(0, -.15f, -.21f), V(0, -.27f, -.27f), V(0, -.36f, -.30f) }, Thick = t => Mathf.Lerp(.062f, .012f, Mathf.Pow(t, .85f)), Flat = .8f }.Mark(Ink.Accent, t => t - .82f);
                case "fox": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, .01f, -.10f), V(0, -.05f, -.22f), V(0, -.15f, -.32f), V(0, -.20f, -.43f), V(0, -.18f, -.52f) }, Thick = t => Taper(t, .026f, .070f, .006f, .62f), Fluff = .050f, Sway = 1.15f }.Mark(Ink.Light, t => t - .74f);
                case "wolf": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, -.03f, -.09f), V(0, -.14f, -.16f), V(0, -.27f, -.19f), V(0, -.38f, -.20f) }, Thick = t => Taper(t, .026f, .056f, .008f, .55f), Fluff = .046f }.Mark(Ink.Accent, t => t - .72f);
                case "raccoon": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, .00f, -.10f), V(0, -.08f, -.20f), V(0, -.18f, -.26f), V(0, -.27f, -.31f) }, Thick = t => Taper(t, .028f, .050f, .014f, .5f), Fluff = .036f }.Mark(Ink.Accent, t => Rings(t, 5, .24f)).Mark(Ink.Accent, t => t - .90f);
                case "cat": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, .01f, -.09f), V(0, .07f, -.18f), V(0, .19f, -.22f), V(0, .30f, -.20f), V(.01f, .38f, -.23f), V(.02f, .41f, -.29f) }, Thick = t => Mathf.Lerp(.026f, .019f, t), Along = 22, Sway = 1.3f }.Mark(Ink.Accent, t => Rings(t, 8, .16f)).Mark(Ink.Accent, t => t - .93f);
                case "badger": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, -.03f, -.06f), V(0, -.08f, -.11f), V(0, -.13f, -.14f) }, Thick = t => Taper(t, .026f, .034f, .008f), Fluff = .034f, Along = 9 }.Mark(Ink.Light, t => t - .7f);
                case "shiba": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, .06f, -.07f), V(.01f, .15f, -.10f), V(.03f, .22f, -.05f), V(.05f, .21f, .015f), V(.055f, .15f, .010f), V(.05f, .13f, -.035f) }, Thick = t => Taper(t, .032f, .046f, .016f, .5f), Fluff = .022f, Along = 22, Sway = 1.4f }.Mark(Ink.Light, t => t - .55f);
                case "beaver": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, -.05f, -.08f), V(0, -.16f, -.15f), V(0, -.28f, -.20f), V(0, -.37f, -.25f) }, Thick = t => t < .22f ? Mathf.Lerp(.040f, .052f, t / .22f) : .095f * Mathf.Sqrt(Mathf.Max(.004f, Mathf.Sin(Mathf.Lerp(.32f, 3.05f, (t - .22f) / .78f)))), Flat = .20f, Ink = Ink.Accent, Around = 16, Along = 20, Down = 0, Sway = .6f };
                case "rabbit": return new TailPlan { Path = new[] { V(0, 0, .02f), V(0, .015f, -.02f), V(0, .025f, -.055f) }, Thick = t => .052f * Mathf.Sqrt(Mathf.Clamp01(1.02f - Mathf.Pow(t * 2 - .9f, 2) * .82f)), Ink = Ink.Light, Fluff = .026f, Along = 8, Sway = .7f };
                case "hedgehog": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, -.015f, -.03f), V(0, -.03f, -.055f) }, Thick = t => Mathf.Lerp(.024f, .010f, t), Along = 6, Sway = .6f };
                case "bear": return new TailPlan { Path = new[] { V(0, 0, .01f), V(0, 0, -.025f), V(0, -.008f, -.06f) }, Thick = t => .042f * Mathf.Sqrt(Mathf.Clamp01(1.02f - Mathf.Pow(t * 2 - .9f, 2) * .8f)), Fluff = .018f, Along = 8, Sway = .6f };
                case "panda": return new TailPlan { Path = new[] { V(0, 0, .01f), V(0, -.005f, -.025f), V(0, -.02f, -.062f) }, Thick = t => .044f * Mathf.Sqrt(Mathf.Clamp01(1.02f - Mathf.Pow(t * 2 - .9f, 2) * .8f)), Ink = Ink.Light, Fluff = .018f, Along = 8, Sway = .6f };
                case "goat": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, .04f, -.04f), V(0, .09f, -.06f), V(0, .12f, -.10f) }, Thick = t => Taper(t, .020f, .026f, .008f), Fluff = .026f, Along = 9, Sway = 1.3f }.Mark(Ink.Accent, t => .35f - t);
                case "pig": { var l = new List<Vector3> { V(0, 0, .01f), V(0, 0, -.02f) }; for (int i = 0; i <= 16; i++) { float a = i * .72f, r = .024f; l.Add(V(Mathf.Sin(a) * r, .024f - Mathf.Cos(a) * r, -.03f - i * .0040f)); } return new TailPlan { Path = l.ToArray(), Thick = t => Mathf.Lerp(.0115f, .0060f, t), Around = 8, Along = 54, Down = 0, Sway = .8f }; }
                case "ferret": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, -.02f, -.09f), V(0, -.09f, -.18f), V(0, -.18f, -.24f), V(0, -.24f, -.31f) }, Thick = t => Taper(t, .024f, .028f, .008f), Fluff = .020f }.Mark(Ink.Accent, t => t - .55f);
                case "lynx": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, .02f, -.05f), V(0, .03f, -.10f), V(0, .02f, -.14f) }, Thick = t => Mathf.Lerp(.026f, .022f, t), Fluff = .018f, Along = 9 }.Mark(Ink.Accent, t => t - .62f);
                case "sheep": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, -.03f, -.05f), V(0, -.09f, -.08f), V(0, -.15f, -.09f) }, Thick = t => Taper(t, .024f, .032f, .012f), Ink = Ink.Light, Along = 9 };
                case "elephant": return new TailPlan { Path = new[] { V(0, 0, 0), V(0, -.06f, -.055f), V(0, -.17f, -.085f), V(0, -.29f, -.085f), V(0, -.36f, -.095f) }, Thick = t => t < .80f ? Mathf.Lerp(.019f, .0085f, t / .80f) : Mathf.Lerp(.0085f, .021f, Mathf.Sin(Mathf.InverseLerp(.80f, 1.04f, t) * Mathf.PI)), Sway = 1.2f }.Mark(Ink.Accent, t => t - .82f);
                default: return null;
            }
        }

        static readonly Ink[] Colours = { Ink.Fur, Ink.Light, Ink.Accent };
        public static Shape Build(TailPlan plan)
        {
            var s = Shape.Tube(plan.Ink, plan.Path, plan.Thick, plan.Around, plan.Along, plan.Flat, Vector3.up); float len = 0; for (int i = 1; i < plan.Path.Length; i++) len += (plan.Path[i] - plan.Path[i - 1]).magnitude;
            foreach (var m in plan.Marks) { var f = m.Value; s.Paint(m.Key, p => f(plan.Near(p)) * len * .5f, Colours); } s.Bones = new TailBones(plan); return s;
        }
        public static Coat BuildCoat(TailPlan plan, CoatPlan hair, bool wool)
        {
            var c = new Coat(41); if (hair.Kind == CoatKind.None || plan.Down <= 0) return c; var s = Build(plan); Vector3 Along(Vector3 p, Vector3 n) => plan.Way(plan.Near(p));
            c.Shells(s, Colours, Mathf.Min(10, hair.Layers), (p, n) => hair.Under * plan.Down, Along, hair.Lie);
            if (plan.Fluff > 0) c.Strands(s, Colours, (p, n) => plan.Fluff * Mathf.Lerp(.45f, 1, Mathf.InverseLerp(0, .25f, plan.Near(p))), Along, hair.Cover * .62f, hair.Clump * 1.1f, .95f, .06f, 3, hair.Thick * 1.35f);
            if (wool) for (int ring = 0; ring < 6; ring++) { float t = .12f + ring * .165f; var at = plan.At(t); var way = plan.Way(t); var side = Vector3.Cross(way, Vector3.right).normalized; float r = plan.Thick(t); for (int i = 0; i < 7; i++) { float a = (i + ring * .5f) / 7 * Mathf.PI * 2; var up = Vector3.right * Mathf.Cos(a) + side * Mathf.Sin(a); c.Curl(Ink.Light, at + up * r, up, .0185f, true); } }
            return c.Tie(s.Bones);
        }
    }

    /// <summary>大象的长鼻子。其实就是长在脸上的一条尾巴：同样的骨头、同样的甩法，头一转它就跟着荡。坐标从鼻子根量起。</summary>
    public static class Trunks
    {
        /// <summary>鼻子根在头上的哪里（头部坐标）。</summary>
        public static readonly Vector3 Root = new Vector3(0, -.012f, .112f);
        static TailPlan one;
        public static TailPlan For(string id)
        {
            if (id != "elephant") return null; return one ??= new TailPlan
            {
                Path = new[] { new Vector3(0, 0, 0), new Vector3(0, -.050f, .046f), new Vector3(0, -.120f, .062f), new Vector3(0, -.195f, .058f), new Vector3(0, -.262f, .068f), new Vector3(0, -.300f, .104f), new Vector3(0, -.292f, .146f), new Vector3(0, -.262f, .160f) },
                Thick = t => Mathf.Lerp(.054f, .0225f, Mathf.Pow(t, .72f)) * (1 + .026f * Mathf.Sin(t * 94.25f + 1.57f)) + .004f * Mathf.InverseLerp(.93f, 1, t), Around = 16, Along = 90, Down = 0, Sway = .85f
            }.Mark(Ink.Accent, t => t < .10f || t > .92f ? -.05f : Ring(t)).Mark(Ink.EarInner, t => t - .985f);
        }
        static float Ring(float t) { float x = t * 15; x -= Mathf.Floor(x); return (.075f - Mathf.Abs(x - .5f)) / 15; }
    }

    /// <summary>让尾巴甩起来：转身时落在后面，走路时跟着步子左右摆，站着时偶尔晃两下。一节跟着前一节，越往尖上越慢。</summary>
    public sealed class TailLife : MonoBehaviour
    {
        const float Lag = 15f, Most = 26f;     // 后一节追前一节有多快；每节最多歪多少度
        internal Transform[] Bones; internal TailPlan Plan; Vector3[] side; float[] yaw, nod; float way, speed, wag, next, clock; System.Random rnd;
        /// <summary>尾巴尖偏了多少度，检查用。</summary>
        public float Bent => yaw == null ? 0 : Mathf.Abs(yaw[yaw.Length - 1]);
        /// <summary>turn 是身子正转多快（度每秒，往右是正的），steps 是走了几个来回，going 是走得有多带劲（0 到 1）。</summary>
        public void Advance(float dt, float turn, float steps, float going)
        {
            int n = Bones.Length; if (yaw == null) { rnd = new System.Random(GetInstanceID() ^ 977); yaw = new float[n]; nod = new float[n]; side = new Vector3[n]; next = 2; for (int i = 0; i < n; i++) side[i] = Vector3.Cross(Plan.Way((float)Mathf.Max(0, i - 1) / (n - 1)), Vector3.right).normalized; }
            dt = Mathf.Min(dt, .05f); clock += dt; if ((next -= dt) <= 0) { wag = wag > 0 ? 0 : 1; next = wag > 0 ? .9f + (float)rnd.NextDouble() * 1.4f : 2.5f + (float)rnd.NextDouble() * 5; }
            float want = -turn * .055f + going * 7.5f * Mathf.Sin(steps * Mathf.PI * 2) + wag * (1 - going) * 8 * Mathf.Sin(clock * 9.5f) + 1.6f * Mathf.Sin(clock * 1.3f); want = Mathf.Clamp(want, -Most, Most); speed += ((want - way) * 160 - speed * 17) * dt; way += speed * dt; float bob = going * 3.2f * Mathf.Sin(steps * Mathf.PI * 4 + .8f);
            for (int i = 0; i < n; i++) { float goal = i == 0 ? way : yaw[i - 1], up = i == 0 ? bob : nod[i - 1], k = i == 0 ? 1 : 1 - Mathf.Exp(-dt * Lag); yaw[i] += (goal - yaw[i]) * k; nod[i] += (up - nod[i]) * k; if (i > 0) Bones[i].localRotation = Quaternion.AngleAxis(-yaw[i] * Plan.Sway, side[i]) * Quaternion.AngleAxis(nod[i] * Plan.Sway, Vector3.right); }
        }
    }
}
