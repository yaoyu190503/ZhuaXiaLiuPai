using System.Collections.Generic;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>站起来以后的下半身：大腿、小腿、脚，还有裙摆和大衣下摆。坐着时用的腿和身体是一整块，见 BuildTorso。每一节的 +Z 指向下一节，和胳膊一样。</summary>
    public static partial class BodyShapes
    {
        /// <summary>胯在身体坐标里的位置（右边那条）；大腿、小腿多长；脚踝离脚底多高。</summary>
        public static readonly Vector3 Hip = new Vector3(.090f, .520f, -.004f);
        public const float Thigh = .325f, Shin = .310f, Ankle = .056f;
        const float LegTop = .082f, KneeR = .0600f, AnkleR = .0385f;

        /// <summary>裤腿是什么颜色。不穿和穿裙子的是光腿。</summary>
        static Ink LegInk(string outfit) => outfit == "overalls" || outfit == "overtee" ? Ink.Apron : outfit == "bare" || outfit == "gown" ? Ink.Fur : Ink.Trousers;
        public static bool BareLegs(string outfit) => LegInk(outfit) == Ink.Fur;
        /// <summary>迈步要小一点的衣服：1 是照常。</summary>
        public static float StepOf(string outfit) => outfit == "gown" ? .52f : outfit == "trench" ? .80f : 1;

        /// <summary>腿上的花纹跟胳膊用同一套，脚腕那头像手腕：穿“黑袜子”的动物四只脚都有袜子。</summary>
        static Shape PaintLeg(Shape s, BodyPlan body, float offset)
        {
            const float all = Thigh + Shin, k = (Shared.SeatMetrics.UpperArm + Shared.SeatMetrics.ForeArm) / all; foreach (var m in body.Arm) { var f = m.Value; s.Paint(m.Key, p => f((p.z + offset) * k, Mathf.Atan2(p.x, p.y) + Mathf.PI * .5f), Skin); }
            return s.Paint(Ink.Paw, p => p.z + offset - (all - body.Glove * .95f) - Zigzag(p, body.Zig, 8), Skin);
        }
        /// <summary>整条腿一张皮，膝盖那里让两根骨头一起管，弯起来没有接缝。原点在胯，+Z 往下。</summary>
        sealed class LegBones : IBones
        {
            public Matrix4x4[] Binds => new[] { Matrix4x4.identity, Matrix4x4.Translate(new Vector3(0, 0, -Thigh)) };
            public BoneWeight Of(Vector3 p) { float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Thigh - .050f, Thigh + .050f, p.z)); return t < .5f ? new BoneWeight { boneIndex0 = 0, weight0 = 1 - t, boneIndex1 = 1, weight1 = t } : new BoneWeight { boneIndex0 = 1, weight0 = t, boneIndex1 = 0, weight1 = 1 - t }; }
        }
        static Shape Limb(Ink ink, float length, float r0, System.Func<float, float> r, int around, int along) => Shape.Sheet(ink, around, along + 5, true, (u, v) =>
        {
            float a = u * Mathf.PI * 2, j = v * (along + 5), z, w; if (j < 5) { float b = j / 5 * Mathf.PI * .5f; z = -Mathf.Cos(b) * r0; w = Mathf.Sin(b) * r0; } else { z = (j - 5) / along * length; w = r(z); }
            return new Vector3(Mathf.Cos(a) * w, Mathf.Sin(a) * w, z);
        });
        static float Blend(float z, float up, float down) => Mathf.Lerp(up, down, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Thigh - .05f, Thigh + .05f, z)));
        static Shape BareLeg(BodyPlan body) => PaintLeg(Limb(Ink.Fur, Thigh + Shin + .012f, LegTop - .004f, z => Blend(z, Mathf.Lerp(LegTop - .004f, KneeR - .004f, z / Thigh) + .006f * Mathf.Sin(Mathf.Clamp01(z / Thigh) * Mathf.PI), Mathf.Lerp(KneeR - .003f, AnkleR - .001f, Mathf.Clamp01((z - Thigh) / Shin)) + .008f * Mathf.Sin(Mathf.Clamp01((z - Thigh) / Shin) * Mathf.PI)), 18, 24), body, 0);
        static Shape AnkleFur(BodyPlan body, float from) => PaintLeg(Shape.Sheet(Ink.Fur, 14, 4, true, (u, v) => { float a = u * Mathf.PI * 2; return new Vector3(Mathf.Cos(a) * (AnkleR - .001f), Mathf.Sin(a) * (AnkleR - .001f), Mathf.Lerp(from, Thigh + Shin + .012f, v)); }), body, 0);
        const float Cuff = Thigh + Shin - .040f;
        public static Shape BuildLeg(BodyPlan body, string outfit)
        {
            Shape s; if (BareLegs(outfit)) s = BareLeg(body);
            else
            {
                var ink = LegInk(outfit); s = Limb(ink, Cuff, LegTop, z => Mathf.Lerp(LegTop, .0585f, Mathf.Pow(Mathf.Clamp01(z / Cuff), .75f)) + .005f * Mathf.Sin(z / Cuff * Mathf.PI), 20, 24);
                s.Deform(p => { float k = Mathf.Exp(-Mathf.Pow((p.z - Thigh) / .05f, 2)) + .7f * Mathf.Exp(-Mathf.Pow((p.z - Cuff + .035f) / .03f, 2)), m = 1 + .022f * k * Mathf.Sin(p.z * 150 + p.x * 16); return new Vector3(p.x * m, p.y * m, p.z); });
                // 裤脚翻一道边，里面露出毛脚腕
                s.Add(Shape.Sheet(ink == Ink.Apron ? Ink.Pocket : ink, 20, 6, true, (u, v) => { float a = u * Mathf.PI * 2, b = v * Mathf.PI * 1.5f - .3f; float r = .0585f + Mathf.Sin(b) * .0062f, z = Cuff - .012f - Mathf.Cos(b) * .0135f; return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z); })); s.Add(AnkleFur(body, Cuff - .03f));
            }
            s.Bones = new LegBones(); return s;
        }

        /// <summary>脚：脚踝在原点，脚尖朝 +Z，脚底在 y = -Ankle。三个圆脚趾，每个一枚短爪。</summary>
        public static Shape BuildFoot(BodyPlan body)
        {
            const float mid = .024f; var d = new Sdf().Ball(new Vector3(0, mid - .020f, .034f), new Vector3(.052f, .036f, .078f), 0).Ball(new Vector3(0, mid - .024f, -.018f), new Vector3(.041f, .032f, .040f), .03f).Cone(new Vector3(0, mid + .012f, -.004f), new Vector3(0, mid - .018f, .010f), .037f, .040f, .03f);
            var s = Shape.Wrap(Ink.Paw, d, 20, new[] { -.056f, -.050f, -.040f, -.028f, -.014f, .000f, .014f, .030f, .046f, .062f, .078f, .092f, .103f, .110f }, true).Move(new Vector3(0, -mid, 0));
            for (int i = -1; i <= 1; i++)
            {
                float x = i * .0325f, z = i == 0 ? .103f : .092f; var toe = Shape.Ball(body.Toe, new Vector3(x, -.030f, z), new Vector3(.0215f, .0225f, .0285f), 12, 8); s.Add(toe);
                var c = new Vector3(x * 1.06f, -.034f, z + .022f); s.Add(Shape.Tube(Ink.Claw, new[] { c, c + new Vector3(0, .001f, .010f), c + new Vector3(0, -.005f, .018f) }, t => Mathf.Lerp(.0066f, .0012f, t * t), 6, 3, .85f));
            }
            return s.Deform(p => p.y < -Ankle ? new Vector3(p.x, -Ankle, p.z) : p.y < -.044f ? new Vector3(p.x, Mathf.Lerp(-Ankle, p.y, .35f), p.z) : p);   // 脚底踩平
        }

        static Vector3 Onward(Vector3 p, Vector3 n) => Vector3.forward;
        static Coat LegHair(CoatPlan plan, Shape s, int seed, System.Func<Vector3, float> clear)
        {
            var c = new Coat(seed); if (plan.Kind == CoatKind.None) return c; c.Shells(s, Skin, plan.Layers, (p, n) => plan.Under * clear(p), Onward, plan.Lie);
            if (plan.Long > 0) c.Strands(s, Skin, (p, n) => plan.Arm * clear(p), Onward, plan.Cover * .46f, plan.Clump, plan.Rise * .7f, 0, 3, plan.Thick * 1.4f); return c;
        }
        public static Coat BuildLegCoat(CoatPlan plan, BodyPlan body, string outfit)
        {
            if (plan.Kind == CoatKind.None) return new Coat(0); const float all = Thigh + Shin; if (!BareLegs(outfit)) return LegHair(plan, AnkleFur(body, Cuff + .004f), 32, p => .55f).Tie(new LegBones());
            var c = LegHair(plan, BareLeg(body), 31, p => Mathf.Lerp(.5f, 1, Mathf.InverseLerp(-.06f, .02f, p.z)) * Mathf.Lerp(1, .45f, Mathf.InverseLerp(all - .10f, all, p.z))); if (body.Wool) for (float z = .01f; z < Thigh; z += .027f) Roll(c, z, Mathf.Lerp(LegTop, KneeR, z / Thigh) - .002f, .0195f); return c.Tie(new LegBones());
        }
        public static Coat BuildFootCoat(CoatPlan plan, BodyPlan body)
        {
            var c = new Coat(33); if (plan.Kind == CoatKind.None) return c; float len = Mathf.Min(plan.Under, .0060f) * .75f; return c.Shells(BuildFoot(body), PawInk, Mathf.Min(7, plan.Layers), (p, n) => len * Mathf.InverseLerp(-.050f, -.036f, p.y), (p, n) => new Vector3(0, -.2f, 1), plan.Lie);
        }

        /// <summary>腰以下另外挂着的布，跟着走路轻轻晃。原点在腰上（身体坐标 y = SkirtTop）。没有就返回 null。</summary>
        public const float SkirtTop = .600f;
        public static bool HasSkirt(string outfit) => outfit is "gown" or "trench" or "apron";
        /// <summary>坐下来以后的晚礼裙：搭过大腿，从膝盖垂到小腿，两边搭着坐面。原点在身体坐标。</summary>
        public static Shape BuildLap()
        {
            Vector3[] path = { new Vector3(0, .585f, -.030f), new Vector3(0, .560f, .060f), new Vector3(0, .548f, .180f), new Vector3(0, .530f, .290f), new Vector3(0, .455f, .365f), new Vector3(0, .330f, .385f), new Vector3(0, .205f, .375f) }; var line = new TailPlan { Path = path };
            var s = Shape.Sheet(Ink.Apron, 54, 26, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, wide = Mathf.Lerp(.178f, .226f, Mathf.SmoothStep(0, 1, v * 1.3f)) + .030f * Mathf.InverseLerp(.7f, 1, v), tall = Mathf.Lerp(.140f, .104f, Mathf.InverseLerp(0, .35f, v)) + .012f * Mathf.InverseLerp(.7f, 1, v), fold = 1 + (.015f + .055f * Mathf.InverseLerp(.35f, 1, v)) * Mathf.Cos(a * 11 + 1.2f * Mathf.Sin(a * 3));
                var up = Vector3.Cross(line.Way(v), Vector3.right); float dip = Mathf.Sin(a) > 0 ? .016f * (.5f + .5f * Mathf.Cos(a * 2 + Mathf.PI)) * -Mathf.Sin(Mathf.Clamp01(v * 1.5f) * Mathf.PI) * (1 - Mathf.Abs(Mathf.Cos(a))) : 0; return line.At(v) + Vector3.right * (Mathf.Cos(a) * wide * fold) + up * (Mathf.Sin(a) * tall * fold + dip);
            }).Paint(Ink.Trim, p => .222f - p.y, Ink.Apron);
            for (int i = 0; i < 46; i++) { float v = (i + .5f) / 46 * .94f, a = Mathf.Lerp(.25f, Mathf.PI - .25f, (i * .618034f) % 1); var up = Vector3.Cross(line.Way(v), Vector3.right); s.Add(Shape.Ball(i % 3 == 0 ? Ink.Gold : Ink.Pearl, line.At(v) + Vector3.right * (Mathf.Cos(a) * (Mathf.Lerp(.178f, .226f, Mathf.SmoothStep(0, 1, v * 1.3f)) + .008f)) + up * (Mathf.Sin(a) * Mathf.Lerp(.150f, .112f, Mathf.InverseLerp(0, .35f, v))), Vector3.one * .0032f, 5, 3)); }
            return s;
        }
        public static Shape BuildSkirt(string outfit)
        {
            float floor = -SkirtTop - Shared.WalkMetrics.Rise; float E(float x) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), .92f);
            if (outfit == "gown") // 一直垂到脚面的大摆裙，下摆一道缎边，撒几颗亮片
            {
                var s = Shape.Sheet(Ink.Apron, 54, 14, true, (u, v) =>
                {
                    float a = u * Mathf.PI * 2, y = Mathf.Lerp(.055f, floor + .040f, v), k = Mathf.SmoothStep(0, 1, v), r = Mathf.Lerp(.186f, .300f, Mathf.Pow(v, .80f)), fold = (.004f + .020f * k) * Mathf.Cos(a * 11 + .6f * Mathf.Sin(a * 3)); return new Vector3(E(Mathf.Sin(a)) * (r + fold), y, E(Mathf.Cos(a)) * (r * Mathf.Lerp(.86f, .98f, v) + fold) - .005f);
                }).Paint(Ink.Trim, p => floor + .066f - p.y, Ink.Apron);
                for (int i = 0; i < 70; i++) { float a = i * 2.39996f, t = Mathf.Pow((i + .5f) / 70, 1.5f), y = Mathf.Lerp(.02f, floor + .16f, t), v = Mathf.InverseLerp(.055f, floor + .040f, y), r = Mathf.Lerp(.186f, .300f, Mathf.Pow(v, .80f)) + .010f; s.Add(Shape.Ball(i % 3 == 0 ? Ink.Gold : Ink.Pearl, new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r * Mathf.Lerp(.86f, .98f, v) - .005f), Vector3.one * .0032f, 5, 3)); }
                return s;
            }
            if (outfit == "trench") // 风衣的下摆，后面开一道衩
                return Shape.Sheet(Ink.Apron, 40, 8, false, (u, v) => { float a = (Mathf.Lerp(.018f, .982f, u) + .5f) * Mathf.PI * 2, r = Mathf.Lerp(.196f, .232f, v), fold = .008f * v * Mathf.Cos(a * 8); return new Vector3(Mathf.Sin(a) * (r + fold), Mathf.Lerp(.04f, -.245f, v), Mathf.Cos(a) * (r * .90f + fold) - .006f); }, null).Paint(Ink.Lapel, p => p.z < 0 ? -.05f : .0016f - Mathf.Abs(p.x - .02f), Ink.Apron);
            // 围裙的前片
            return Shape.Sheet(Ink.Apron, 18, 8, false, (u, v) => { float a = Mathf.Lerp(-1.02f, 1.02f, u), r = Mathf.Lerp(.186f, .208f, v), fold = .006f * v * Mathf.Cos(a * 9); return new Vector3(Mathf.Sin(a) * (r + fold), Mathf.Lerp(.03f, -.235f, v), Mathf.Cos(a) * (r * .90f + fold) - .004f); }, Vector3.forward).Paint(Ink.Trim, p => -.219f - p.y, Ink.Apron);
        }
    }
}
