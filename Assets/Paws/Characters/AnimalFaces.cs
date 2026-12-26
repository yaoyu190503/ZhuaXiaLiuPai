using System;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>每只动物自己的样子：在零件上微调比例，写面纹、眉眼、嘴角，再加角、门牙、刺冠这类独有的东西。改一只不会影响别的。</summary>
    static class AnimalFaces
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 V(float x, float y) => new Vector2(x, y);
        // ---------- 面纹用的小函数：大于 0 的地方上色 ----------
        static float Egg(Vector3 p, Vector3 c, Vector3 r) { var q = p - c; return (1 - V(q.x / r.x, q.y / r.y, q.z / r.z).magnitude) * Mathf.Min(r.x, r.y, r.z); }
        static float Eggs(Vector3 p, Vector3 c, Vector3 r, float tilt = 0) { p.x = Mathf.Abs(p.x); return tilt == 0 ? Egg(p, c, r) : Egg(Quaternion.Euler(0, 0, -tilt) * (p - c), Vector3.zero, r); }
        static float Any(params float[] f) => Mathf.Max(f);
        /// <summary>浅色的嘴和喉咙，大多数动物都有。</summary>
        static float Snout(Vector3 p, float wide = .070f, float top = -.004f) => Any(Egg(p, V(0, top - .058f, .150f), V(wide, .058f, .110f)), p.z < -.03f ? -.05f : Egg(p, V(0, -.125f, .040f), V(.100f, .055f, .130f)));
        /// <summary>圆角方块，做门牙。</summary>
        static Shape Block(Ink ink, Vector3 c, Vector3 r) => Shape.Sheet(ink, 12, 6, true, (u, v) =>
        {
            float a = u * Mathf.PI * 2, b = v * Mathf.PI; float P(float x) => Mathf.Sign(x) * Mathf.Sqrt(Mathf.Abs(x)); return c + V(P(Mathf.Cos(a)) * P(Mathf.Sin(b)) * r.x, P(Mathf.Sin(a)) * P(Mathf.Sin(b)) * r.y, P(Mathf.Cos(b)) * r.z);
        });
        /// <summary>五棱的尖刺，一根只要五个面。</summary>
        static Shape Spike(Ink ink, Vector3 at, Vector3 tip, float r) { var q = Quaternion.LookRotation(tip - at); return Shape.Sheet(ink, 5, 1, true, (u, v) => v > .5f ? tip - at : q * V(Mathf.Cos(u * Mathf.PI * 2) * r, Mathf.Sin(u * Mathf.PI * 2) * r, 0)).Move(at); }
        static void Both(Shape s, Shape right) => s.Add(right).Add(right.Mirrored());

        /// <summary>树懒的头发底子：从头顶往四周耷拉，两侧到脸颊为止。AnimalCoats 在它上面长一根根的毛。</summary>
        public static Shape Mop(Sdf f)
        {
            var s = new Shape();
            for (int i = 0; i < 15; i++)
            {
                float a = Mathf.Lerp(-125, 125, i / 14f) * Mathf.Deg2Rad, j = Mathf.Sin(i * 5.1f), far = Mathf.InverseLerp(.25f, 1.1f, Mathf.Abs(a)), low = Mathf.Lerp(.088f, -.018f, far) + j * .014f; var o = V(Mathf.Sin(a), 0, Mathf.Cos(a));
                var p0 = f.Snap(V(0, .15f, -.02f) + o * .012f, .002f); var p1 = f.Snap(V(0, .13f, -.012f) + o * .085f, .004f); var p2 = f.Snap(V(0, Mathf.Lerp(.100f, low, .45f), -.01f) + o * .15f, .005f); var p3 = f.Snap(V(0, low, -.01f) + o * .16f, .011f + .006f * Mathf.Abs(j));
                s.Add(Shape.Tube(Ink.Fur, new[] { p0, p1, p2, p3 }, t => .027f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(t, 2.6f))) + .0006f, 7, 8, .55f, (o + Vector3.up).normalized));
            }
            return s;
        }
        /// <summary>羊毛底下的一团团，AnimalCoats 在它上面铺小卷。</summary>
        public static Sdf WoolLumps()
        {
            var w = new Sdf(); w.Ball(V(0, .150f, .000f), V(.056f, .050f, .056f), 0);
            foreach (var c in new[] { V(.058f, .138f, .010f), V(.034f, .116f, .072f), V(.082f, .092f, .042f), V(.104f, .080f, -.024f), V(.050f, .136f, -.056f), V(.090f, .040f, -.070f), V(.052f, .080f, -.100f) }) w.Ball(c, Vector3.one * .046f, .006f, true);
            return w.Ball(V(0, .044f, -.110f), Vector3.one * .046f, .006f);
        }

        public static void Dress(string id, HeadPlan p)
        {
            var k = p.Skull; var m = p.Muzzle; var ear = p.Ear;
            switch (id)
            {
                case "otter": // 老好人：圆眼，眉毛内侧抬高，一脸“真不是我”
                    m.WhiskerLength = .030f; m.WhiskerThick = .0027f; m.WhiskerDroop = .004f; // 短胡须，不超出脸颊
                    p.Eye = new EyePart { At = V(.066f, .034f), R = .031f, Open = 47, Low = 56, Slant = -9, Iris = 46, Pupil = 29, IrisHex = "#8A5228", Yaw = 10 };
                    p.Brow = new BrowPart { In = V(.040f, .088f), Out = V(.090f, .074f), Arch = .008f, Thick = .0080f, LiftLeft = .004f };
                    p.Mark(Ink.Light, q => // 从鼻子两侧到耳根以下全是浅色，连着喉咙
                    {
                        float x = Mathf.Abs(q.x), line = -.026f - Mathf.Max(0, x - .050f) * .34f - Mathf.InverseLerp(.07f, .0f, q.z) * .022f; return Mathf.Max(q.z < -.05f ? -.05f : line - q.y, Eggs(q, V(.034f, -.040f, .150f), V(.046f, .036f, .060f)));
                    }); break;

                case "fox": // 老油条：半眯眼，外眼角上挑，右眉挑起来，嘴角一边高
                    m.Smirk = .010f;
                    p.Eye = new EyePart { At = V(.063f, .028f), R = .032f, Wide = 1.10f, Open = 21, Low = 40, Slant = 15, Iris = 37, Pupil = 18, IrisHex = "#F0A92E", Yaw = 11, Look = V(4, -3) };
                    p.Brow = new BrowPart { In = V(.032f, .062f), Out = V(.098f, .092f), Arch = .008f, Thick = .0066f, LiftRight = .016f };
                    p.Mark(Ink.Light, q => // 白脸颊：鼻梁留一条橙色，往两边升到眼睛下面
                    {
                        float x = Mathf.Abs(q.x), t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.190f, .085f, q.z)), line = Mathf.Lerp(-.040f, -.020f, t) + Mathf.Max(0, x - .045f) * .30f - Mathf.Max(0, x - .115f) * 1.1f;
                        return q.z < -.055f ? -.05f : line - q.y;
                    }); break;

                case "raccoon": // 惯犯：黑眼罩，眼珠往旁边瞟，偷笑
                    k.Tuft = .100f; k.TuftDir = V(1, -.22f, -.42f); ear.Point = .55f; ear.Height = .082f; ear.Width = .046f; ear.At = V(.100f, .104f, -.018f); ear.Tip = Ink.Light; ear.DarkTip = .30f; m.Smirk = .012f; m.Smile = .004f;
                    p.DarkLids = true; p.Eye = new EyePart { At = V(.060f, .020f), R = .030f, Open = 40, Low = 44, Slant = 6, Iris = 40, Pupil = 24, IrisHex = "#C98A3A", Look = V(16, 2) };
                    p.Brow = new BrowPart { In = V(.034f, .070f), Out = V(.094f, .078f), Arch = .010f, Thick = .0062f, LiftLeft = .010f };
                    p.Mark(Ink.Light, q => Any(Snout(q, .062f, .000f), Eggs(q, V(.070f, .040f, .080f), V(.074f, .042f, .110f), -8), Eggs(q, V(.120f, -.050f, .040f), V(.050f, .024f, .080f), -16)));
                    p.Mark(Ink.Accent, q => Any(Eggs(q, V(.074f, .008f, .080f), V(.076f, .037f, .110f), -20), Egg(q, V(0, .060f, .120f), V(.016f, .100f, .090f)))); break;

                case "cat": // 横的：断眉、竖瞳、上眼皮压平，一脸不耐烦
                    k.Cheek = V(.076f, .062f, .080f); ear.Height = .112f; ear.At = V(.086f, .106f, -.018f); ear.Euler = V(-4, 16, -14); m.WhiskerLength = .100f;
                    p.Eye = new EyePart { At = V(.062f, .026f), R = .033f, Wide = 1.06f, Open = 28, Low = 50, Slant = 10, Iris = 48, Pupil = 30, PupilWide = .42f, IrisHex = "#7DB04A", Look = V(0, -3) };
                    p.Brow = new BrowPart { In = V(.030f, .066f), Out = V(.098f, .084f), Arch = .004f, Thick = .0088f, Broken = true, LiftRight = .010f }; m.Smile = -.008f; m.Whiskers = 3; p.NoseHex = "#C8685F";
                    p.Mark(Ink.Light, q => Snout(q, .060f, -.010f));
                    p.Mark(Ink.Accent, q => Any(Egg(q, V(0, .130f, .060f), V(.012f, .046f, .110f)), Eggs(q, V(.036f, .126f, .050f), V(.011f, .034f, .110f), 8), Eggs(q, V(.140f, -.010f, .030f), V(.040f, .011f, .080f), -8), Eggs(q, V(.140f, -.044f, .030f), V(.038f, .011f, .080f), -2))); break;

                case "badger": // 倔老头：扁长的头，白额纹，眉头压着，嘴角往下
                    k.Tuft = 0; k.Size = V(.122f, .090f, .124f); k.Cheek = V(.094f, .056f, .084f); k.CheekAt = V(.088f, -.044f, .008f); ear.At = V(.100f, .078f, -.028f); ear.Euler = V(0, 14, -56); ear.Height = .044f; ear.Tip = Ink.Light; ear.DarkTip = .42f;
                    m.Root = V(0, -.034f, .080f); m.Tip = V(0, -.050f, .172f); m.Nose = V(.027f, .019f, .017f); m.Smile = -.010f; m.NoseY = -.034f; for (int i = 0; i < 3; i++) m.Mouth[i].z += .014f;
                    p.Eye = new EyePart { At = V(.058f, .016f), R = .024f, Open = 26, Low = 48, Slant = 14, Iris = 48, Pupil = 28, IrisHex = "#B7793A" }; p.DarkLids = true; p.BrowHex = "#D9CDB6";
                    p.Brow = new BrowPart { In = V(.030f, .042f), Out = V(.092f, .068f), Arch = .004f, Thick = .0092f };
                    p.Mark(Ink.Light, q => Any(.030f + Mathf.Max(0, q.y) * .10f - Mathf.Abs(q.x) - (q.z < -.04f ? .1f : 0) , -.052f + Mathf.Abs(q.x) * .42f - Mathf.Max(0, .02f - q.z) * .9f - q.y));
                    p.Mark(Ink.Accent, q => Eggs(q, V(.060f, .030f, .080f), V(.027f, .070f, .110f), -10)); break;

                case "shiba": // 自来熟：两道卷眉，眯眼笑
                    k.Size = V(.140f, .114f, .128f); k.Cheek = V(.104f, .070f, .086f); k.CheekAt = V(.088f, -.040f, .010f); ear.Height = .070f; ear.Width = .044f; ear.Depth = .017f; ear.At = V(.104f, .096f, -.012f); ear.Euler = V(8, 14, -28); ear.Point = .85f;
                    m.Tip = V(0, -.046f, .144f); m.RootR = .062f; m.TipR = .040f; m.Smile = .016f; m.Nose = V(.024f, .017f, .015f); for (int i = 0; i < m.Mouth.Length; i++) m.Mouth[i].x *= 1.15f;
                    p.Eye = new EyePart { At = V(.062f, .022f), R = .027f, Wide = 1.12f, Open = 24, Low = 26, Slant = 12, Iris = 52, Pupil = 30, IrisHex = "#5A3420" };
                    p.Brow = new BrowPart { In = V(.030f, .060f), Out = V(.082f, .076f), Arch = .007f, Thick = .0072f, Curl = .0135f };
                    p.Mark(Ink.Light, q => Any(Snout(q, .064f, -.006f), Eggs(q, V(.095f, -.046f, .060f), V(.074f, .046f, .100f), -14), -.066f - Mathf.Max(0, .05f - q.z) * .5f - q.y)); break;

                case "beaver": // 热心工头：两颗大门牙，眼睛瞪圆，眉毛抬得高
                    k.Size = V(.118f, .124f, .124f); k.Cheek = V(.112f, .076f, .092f); k.CheekAt = V(.082f, -.052f, .016f); ear.At = V(.096f, .106f, -.030f); ear.Euler = V(0, 14, -48); ear.Height = .040f; ear.Width = .032f;
                    m.Nose = V(.037f, .025f, .019f); m.Puff = V(.050f, .038f, .040f); m.PuffAt = V(.036f, -.044f, .134f); m.Smile = .010f; m.Whiskers = 0;
                    p.Eye = new EyePart { At = V(.070f, .040f), R = .026f, Open = 66, Low = 60, Iris = 52, Pupil = 32, IrisHex = "#4A2A1A", Yaw = 14, Look = V(-3, 0) };
                    p.Brow = new BrowPart { In = V(.044f, .090f), Out = V(.094f, .092f), Arch = .012f, Thick = .0085f, LiftRight = .006f };
                    p.Mark(Ink.Light, q => Any(Snout(q, .084f, .004f), Eggs(q, V(.090f, -.060f, .060f), V(.060f, .034f, .090f))));
                    p.Extra((s, f) => { float z = f.Hit(V(0, -.082f, .6f), Vector3.back).z; Both(s, Block(Ink.Tooth, V(.0125f, -.094f, z + .0055f), V(.0118f, .027f, .0070f))); }); break;

                case "rabbit": // 胆小鬼：一只耳朵折下来，一只半竖，眼睛又大又慌
                    k.Size = V(.124f, .120f, .122f); k.Cheek = V(.080f, .064f, .080f); k.CheekAt = V(.060f, -.044f, .016f); p.NoseHex = "#D98A93";
                    p.Ear = new EarPart { At = ear.At, Euler = V(-4, 58, -14), Height = .200f, Width = .042f, Depth = .012f, Cup = .26f, Point = .30f, Fold = 158, FoldFrom = .36f, FoldTo = .56f, Rows = 18, Spring = 2.8f, Damp = .15f, Most = 30 };
                    p.EarLeft = new EarPart { At = ear.At, Euler = V(-6, 22, -8), Height = .176f, Width = .040f, Depth = .012f, Cup = .28f, Point = .30f, Fold = 118, FoldFrom = .58f, FoldTo = .84f, Rows = 14, Spring = 3.0f, Damp = .15f, Most = 32 };
                    p.Eye = new EyePart { At = V(.060f, .026f), R = .034f, Open = 58, Low = 60, Slant = -10, Iris = 54, Pupil = 34, IrisHex = "#7A4A5A", Yaw = 13, Look = V(-7, 3) }; p.BrowHex = "#8E7F86";
                    p.Brow = new BrowPart { In = V(.030f, .090f), Out = V(.076f, .076f), Arch = .004f, Thick = .0058f, LiftLeft = .004f }; m.Smile = -.004f;
                    p.Mark(Ink.Light, q => Snout(q, .056f, -.012f)); p.Extra((s, f) => { float z = f.Hit(V(0, -.066f, .6f), Vector3.back).z; Both(s, Block(Ink.Tooth, V(.0058f, -.070f, z + .0045f), V(.0055f, .010f, .004f))); }); break;

                case "capybara": // 随便：方方正正的大鼻子，眼睛快睡着了，什么都不在乎
                    ear.At = V(.082f, .106f, -.070f); ear.Euler = V(0, 20, -30); ear.Height = .040f; ear.Width = .028f;
                    m.Tip = V(0, -.020f, .080f); m.RootR = 0; p.Lumps = f => f.Box(V(0, -.026f, .070f), V(.072f, .058f, .112f), .034f, .040f);
                    p.Eye = new EyePart { At = V(.080f, .046f), R = .024f, Open = 6, Low = 48, Slant = -4, Iris = 50, Pupil = 30, IrisHex = "#3E2A1C", Yaw = 34, Slow = 2.0f }; m.Smile = .004f;
                    p.Brow = new BrowPart { In = V(.050f, .084f), Out = V(.086f, .078f), Arch = .004f, Thick = .0062f };
                    p.Mark(Ink.Light, q => -.052f - q.y + Mathf.Max(0, q.z - .1f) * .10f - Mathf.Max(0, .05f - q.z) * .5f); p.Mark(Ink.Accent, q => Egg(q, V(0, .012f, .190f), V(.054f, .030f, .050f))); break;

                case "hedgehog": // 一惊一乍：满头刺，小尖鼻子往上翘，眉毛拧着
                    k.Size = V(.134f, .112f, .124f); ear.At = V(.118f, .042f, .014f); ear.Euler = V(0, 24, -64); ear.Height = .040f; ear.Width = .034f;
                    m.Root = V(0, -.034f, .078f); m.Tip = V(0, -.030f, .166f); m.RootR = .054f; m.TipR = .022f; m.Nose = V(.020f, .017f, .016f); m.NoseY = -.022f; m.MouthY = -.056f; m.Mouth[0] = V(0, -.050f, .180f); m.Mouth[1] = V(.010f, -.056f, .172f); m.Smile = -.006f;
                    p.Eye = new EyePart { At = V(.056f, .020f), R = .026f, Open = 60, Low = 58, Slant = -8, Iris = 60, Pupil = 40, IrisHex = "#3A2620", Look = V(4, 4) };
                    p.Brow = new BrowPart { In = V(.026f, .062f), Out = V(.074f, .054f), Arch = .006f, Thick = .0060f, LiftRight = .006f };
                    float Hair(Vector3 q) => q.y - Mathf.Lerp(-.005f, .074f, Mathf.InverseLerp(-.02f, .090f, q.z)) - Mathf.Max(0, .03f - Mathf.Abs(q.x)) * .5f * (q.z > .05f ? -1 : 0);
                    p.Mark(Ink.Light, q => Snout(q, .056f, -.004f)); p.Mark(Ink.Accent, Hair);
                    p.HatLift = .020f; p.Extra((s, f) => // 刺：越靠头顶越长，耳朵以下和后颈不长，不会多挡住藏牌
                    {
                        for (int i = 0; i < 420; i++)
                        {
                            float y = 1 - (i + .5f) / 210f, r = Mathf.Sqrt(1 - y * y), a = i * 2.39996f; var d = V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); var at = f.Hit(k.At + d * .5f, -d); if (Hair(at) < .004f) continue;
                            var n = (f.Normal(at) + V(0, .30f, -.30f)).normalized; float len = Mathf.Lerp(.030f, .062f, Mathf.InverseLerp(0, .11f, at.y)) * (1 + .18f * Mathf.Sin(i * 7.3f));
                            s.Add(Spike(i % 3 == 0 ? Ink.Light : Ink.Accent, at - n * .008f, at + n * len, .0135f));
                        }
                    }); break;

                case "bear": // 闷葫芦：头最大，耳朵最小，粗眉毛压着，不说话
                    k.Size = V(.174f, .138f, .138f); k.Cheek = V(.088f, .070f, .086f); ear.At = V(.106f, .136f, -.020f); ear.Euler = V(0, 12, -30); ear.Height = .044f; ear.Width = .038f; ear.Depth = .016f;
                    m.Root = V(0, -.034f, .085f); m.Tip = V(0, -.040f, .138f); m.RootR = .068f; m.TipR = .050f; m.Nose = V(.036f, .023f, .018f); m.Puff = V(.040f, .032f, .034f); m.PuffAt = V(.028f, -.056f, .150f); m.ChinAt.z = .124f; m.Whiskers = 0; m.Smile = -.010f; m.Smirk = -.004f; m.NoseY = -.016f;
                    p.Eye = new EyePart { At = V(.070f, .034f), R = .022f, Open = 34, Low = 50, Slant = 4, Iris = 54, Pupil = 34, IrisHex = "#3B2415" };
                    p.Brow = new BrowPart { In = V(.040f, .066f), Out = V(.104f, .072f), Arch = .003f, Thick = .0125f }; p.Mark(Ink.Light, q => Snout(q, .072f, .002f)); break;

                case "wolf": // 狠角色：斜眉、浅色眼睛盯着人，嘴角往下撇，左耳缺一块
                    k.Size = V(.140f, .114f, .126f); k.Tuft = .100f; k.TuftFrom = V(.106f, -.040f, .006f); k.TuftDir = V(1, -.90f, -.50f); ear.Height = .100f; ear.Width = .050f; ear.At = V(.098f, .106f, -.022f); ear.Euler = V(-2, 12, -26); ear.DarkTip = .22f;
                    p.EarLeft = new EarPart { At = ear.At, Euler = V(-10, 20, -44), Height = .088f, Width = .050f, Depth = ear.Depth, Cup = ear.Cup, Point = .8f, DarkTip = .22f, InnerFluff = true };
                    m.RootR = .070f; m.TipR = .041f; m.Nose = V(.029f, .021f, .018f); m.Smile = -.026f; m.NoseY = -.026f;
                    p.Eye = new EyePart { At = V(.062f, .024f), R = .028f, Wide = 1.12f, Open = 22, Low = 36, Slant = 22, Iris = 40, Pupil = 16, IrisHex = "#D8E08A" };
                    p.Brow = new BrowPart { In = V(.024f, .046f), Out = V(.106f, .098f), Arch = .003f, Thick = .0098f };
                    p.Mark(Ink.Light, q => { float x = Mathf.Abs(q.x); return Any(q.z < -.05f ? -.05f : Mathf.Lerp(-.046f, -.030f, Mathf.InverseLerp(.19f, .08f, q.z)) - Mathf.Max(0, x - .09f) * .3f - q.y, Eggs(q, V(.044f, .062f, .110f), V(.026f, .015f, .050f), 28)); });
                    p.Mark(Ink.Accent, q => Egg(q, V(0, .110f, .080f), V(.024f, .080f, .100f))); break;

                case "goat": // 讲究人：短角、山羊胡，横瞳，下巴抬着看人
                    k.Size = V(.104f, .114f, .112f); ear.At = V(.084f, .060f, -.020f); ear.Euler = V(0, 24, -104); ear.Height = .092f;
                    m.Tip = V(0, -.052f, .160f); m.RootR = .054f; m.TipR = .040f; m.Scale = V(.92f, 1, 1); m.Nose = V(.022f, .012f, .010f); m.Smirk = .006f; m.ChinZ = .170f; p.Lumps = f => f.Cone(V(0, -.084f, .160f), V(0, -.108f, .170f), .0170f, .0120f, .008f); // 胡子是头的一部分，手去摸下巴时就是捋胡子
                    for (int i = 0; i < m.Mouth.Length; i++) m.Mouth[i].x *= .82f; p.NoseHex = "#8C6A62";
                    p.Eye = new EyePart { At = V(.064f, .034f), R = .027f, Open = 24, Low = 52, Slant = -4, Iris = 54, Pupil = 14, PupilWide = 2.9f, IrisHex = "#E0B64A", Yaw = 26, Look = V(0, -6) };
                    p.Brow = new BrowPart { In = V(.034f, .078f), Out = V(.076f, .078f), Arch = .010f, Thick = .0066f, LiftLeft = .010f }; p.Mark(Ink.Light, q => Any(Snout(q, .062f, -.014f), Egg(q, V(0, .080f, .110f), V(.026f, .090f, .080f))));
                    p.Extra((s, f) =>
                    {
                        Both(s, Shape.Tube(Ink.Horn, new[] { V(.034f, .112f, .030f), V(.044f, .168f, .022f), V(.058f, .208f, -.006f), V(.070f, .226f, -.040f) }, t => Mathf.Lerp(.0205f, .0045f, t) * (1 + .08f * Mathf.Sin(t * 38)), 9, 16, 1, Vector3.forward));
                        for (int i = -1; i <= 1; i++) s.Add(Shape.Tube(Ink.Light, new[] { V(i * .009f, -.082f, .162f), V(i * .011f, -.104f, .172f), V(i * .004f, i == 0 ? -.128f : -.120f, .175f) }, t => Mathf.Lerp(.0130f, .0008f, t * t), 6, 5, 1, Vector3.forward)); // 胡子的几缕
                    }); break;

                case "pig": // 笑面虎：圆盘鼻子，眼睛笑成缝，耳朵耷拉着
                    k.Size = V(.150f, .124f, .130f); k.Jaw = V(.106f, .056f, .086f); k.JawAt = V(0, -.082f, .030f); ear.Height = .132f; ear.Width = .062f; ear.At = V(.100f, .104f, -.006f); ear.Euler = V(4, 62, -40); ear.FoldFrom = .34f; ear.FoldTo = .66f; m.Smile = .014f; p.NoseHex = "#D47C7A";
                    p.Eye = new EyePart { At = V(.074f, .032f), R = .023f, Wide = 1.1f, Open = 20, Low = 22, Slant = -6, Iris = 56, Pupil = 36, IrisHex = "#4A2A2E", Yaw = 14 };
                    p.Brow = new BrowPart { In = V(.048f, .072f), Out = V(.094f, .066f), Arch = .012f, Thick = .0066f }; p.Mark(Ink.Light, q => Any(Snout(q, .056f, -.030f), Eggs(q, V(.100f, -.050f, .070f), V(.034f, .024f, .070f))));
                    p.Extra((s, f) =>
                    {
                        float z = f.Hit(V(0, -.030f, .6f), Vector3.back).z; s.Add(Shape.Sheet(Ink.Nose, 20, 8, true, (u, v) => { float a = u * Mathf.PI * 2, b = v * Mathf.PI, r = Mathf.Pow(Mathf.Sin(b), .45f); return V(Mathf.Cos(a) * r * .050f * p.NoseScale, -.028f + Mathf.Sin(a) * r * .039f * p.NoseScale, z + .004f + Mathf.Cos(b) * .016f - (v < .02f ? .004f : 0)); }));
                        Both(s, Shape.Ball(Ink.Mouth, V(.0175f * p.NoseScale, -.028f, z + .0195f), V(.0072f * p.NoseScale, .0125f * p.NoseScale, .0030f), 10, 6));
                    }); break;

                case "ferret": // 捣蛋鬼：窄长脸，圆眼放光，一边眉毛挑得老高
                    k.Size = V(.098f, .094f, .116f); k.Cheek = V(.058f, .050f, .068f); k.CheekAt = V(.046f, -.034f, .020f); ear.At = V(.082f, .078f, -.034f); ear.Euler = V(0, 16, -46); ear.Height = .040f; ear.Width = .034f;
                    m.Root = V(0, -.028f, .080f); m.Tip = V(0, -.034f, .142f); m.RootR = .048f; m.TipR = .028f; m.Puff = V(.026f, .022f, .026f); m.PuffAt = V(.018f, -.044f, .146f); m.ChinAt = V(0, -.070f, .118f); m.Nose = V(.018f, .013f, .012f); m.Smirk = .014f; m.Smile = .004f; m.WhiskerAt = V(.030f, -.042f, .156f); m.ChinZ = .118f; for (int i = 0; i < 3; i++) m.Mouth[i].z += .022f; p.NoseHex = "#C9807C";
                    p.DarkLids = true; p.Eye = new EyePart { At = V(.050f, .022f), R = .025f, Open = 62, Low = 52, Slant = 6, Iris = 58, Pupil = 36, IrisHex = "#2E1D18", Look = V(-6, 4) };
                    p.Brow = new BrowPart { In = V(.024f, .058f), Out = V(.068f, .064f), Arch = .008f, Thick = .0056f, LiftRight = .018f };
                    p.Mark(Ink.Light, q => Any(Snout(q, .048f, -.002f), Eggs(q, V(.040f, .070f, .080f), V(.050f, .024f, .100f)))); p.Mark(Ink.Accent, q => Any(Eggs(q, V(.054f, .016f, .080f), V(.040f, .027f, .110f), -22), Egg(q, V(0, .022f, .110f), V(.040f, .012f, .060f)))); break;

                case "panda": // 没睡醒：黑耳朵、往下掉的黑眼圈，嘴微微张着似的
                    k.Size = V(.160f, .128f, .132f); k.Cheek = V(.100f, .074f, .088f); ear.At = V(.118f, .110f, -.022f); ear.Euler = V(0, 12, -38); ear.Height = .076f; ear.Width = .056f; ear.Depth = .018f; ear.Back = ear.Inner = Ink.Accent;
                    m.Nose = V(.028f, .018f, .015f); m.Whiskers = 0; m.Smile = -.002f; p.DarkLids = true; p.Brow = null;
                    p.Eye = new EyePart { At = V(.064f, .020f), R = .027f, Open = 24, Low = 52, Slant = -14, DropLeft = 10, Iris = 48, Pupil = 30, IrisHex = "#7A5230", Look = V(0, -4), Slow = 1.6f };
                    p.Mark(Ink.Accent, q => Eggs(q, V(.074f, .010f, .080f), V(.052f, .036f, .100f), -42)); break;

                case "lynx": // 冷面：耳尖两簇长毛、宽颊毛，眼皮半垂，谁也不看
                    k.Tuft = .104f; k.TuftFrom = V(.100f, -.036f, .010f); k.TuftDir = V(1, -.70f, -.45f); p.NoseHex = "#B5685E"; m.Whiskers = 2;
                    p.Eye = new EyePart { At = V(.060f, .026f), R = .031f, Wide = 1.08f, Open = 14, Low = 48, Slant = 8, Iris = 46, Pupil = 24, PupilWide = .6f, IrisHex = "#9CC7B0", Look = V(-10, 0) };
                    p.Brow = new BrowPart { In = V(.032f, .072f), Out = V(.090f, .076f), Arch = .002f, Thick = .0060f };
                    p.Mark(Ink.Light, q => Any(Snout(q, .064f, -.006f), Eggs(q, V(.066f, .026f, .090f), V(.050f, .030f, .080f)), Eggs(q, V(.150f, -.080f, .010f), V(.070f, .026f, .080f), -30)));
                    p.Mark(Ink.Accent, q => Any(Eggs(q, V(.130f, -.012f, .040f), V(.044f, .010f, .070f), -26), Eggs(q, V(.026f, .116f, .070f), V(.010f, .034f, .080f), 14))); break;

                case "sloth": // 慢半拍：没有外耳，一头乱毛，眼睛往下耷拉，一直在笑
                    k.Size = V(.138f, .118f, .126f); m.Nose = V(.026f, .018f, .014f); m.Whiskers = 0; m.Smile = .016f; m.Tip = V(0, -.034f, .114f); for (int i = 0; i < m.Mouth.Length; i++) m.Mouth[i].x *= 1.3f;
                    p.DarkLids = true; p.Brow = null; p.Eye = new EyePart { At = V(.058f, .018f), R = .025f, Open = 4, Low = 50, Slant = -20, DropLeft = 8, Iris = 52, Pupil = 32, IrisHex = "#3A2A20", Look = V(0, -6), Slow = 2.6f };
                    p.Mark(Ink.Light, q => Any(Egg(q, V(0, -.012f, .120f), V(.108f, .070f, .110f)), Egg(q, V(0, -.030f, .150f), V(.056f, .050f, .080f)))); p.Mark(Ink.Accent, q => Eggs(q, V(.082f, .000f, .080f), V(.058f, .021f, .100f), -34));
                    p.Extra((s, f) => s.Add(Mop(f))); p.HatLift = .016f; break;


                case "sheep": // 装傻：黑脸顶着一头卷毛，横瞳，眼睛一大一小
                    k.Size = V(.098f, .110f, .110f); m.Tip = V(0, -.050f, .152f); m.TipR = .038f; m.RootR = .052f; m.Nose = V(.022f, .012f, .010f); m.Smile = .002f; for (int i = 0; i < m.Mouth.Length; i++) m.Mouth[i].x *= .78f; ear.At = V(.092f, .030f, -.010f); ear.Euler = V(0, 24, -108); ear.Height = .088f;
                    p.BrowHex = "#EFE6D6"; p.Eye = new EyePart { At = V(.056f, .022f), R = .029f, Open = 44, Low = 54, Slant = -6, DropLeft = 26, Iris = 54, Pupil = 14, PupilWide = 2.9f, IrisHex = "#D9A94A", Yaw = 18 }; p.Brow = null;
                    p.Mark(Ink.Accent, q => Egg(q, V(0, -.050f, .190f), V(.040f, .030f, .040f)));
                    p.HatOver = WoolLumps; p.HatLift = .004f; p.Extra((s, f) => // 卷毛只盖头顶和后脑勺上半，后颈露出来
                    {
                        s.Add(Shape.Blob(Ink.Light, WoolLumps(), .0165f));
                    }); break;

                case "elephant": // 老派庄家：大脑门分两瓣，蒲扇一样的耳朵，细长的眼睛，一对小象牙。长鼻子另外做，见 Trunks
                    k.Size = V(.140f, .136f, .134f); k.At = V(0, .030f, -.016f); k.Cheek = V(.082f, .072f, .082f); k.CheekAt = V(.066f, -.046f, .016f); k.Jaw = V(.074f, .044f, .076f); k.JawAt = V(0, -.092f, .030f); p.Lumps = f => { f.Ball(V(.050f, .110f, .010f), V(.066f, .062f, .076f), .030f, true); f.Cone(V(0, .030f, .086f), Trunks.Root + V(0, -.012f, -.004f), .050f, .056f, .040f); };
                    ear.At = V(.112f, .060f, -.046f); ear.Euler = V(-6, 38, -98); ear.Height = .205f; ear.Width = .118f; ear.Depth = .011f; ear.Cup = .16f; ear.Point = .22f; ear.Rows = 14; ear.Spring = 2.3f; ear.Damp = .15f; ear.Most = 24;
                    m.Root = V(0, -.050f, .060f); m.Tip = V(0, -.066f, .092f); m.RootR = .058f; m.TipR = .044f; m.Puff = V(.034f, .030f, .034f); m.PuffAt = V(.046f, -.058f, .098f); m.Chin = V(.040f, .026f, .034f); m.ChinAt = V(0, -.112f, .092f); m.Nose = V(.003f, .003f, .003f); m.NoseY = -.030f; m.NoseSink = 2; m.Whiskers = 0; m.Philtrum = false; m.MouthY = -.094f; m.ChinZ = .105f; m.Smile = .012f;
                    m.Mouth = new[] { V(0, -.094f, .140f), V(.022f, -.096f, .136f), V(.044f, -.092f, .122f), V(.062f, -.080f, .108f), V(.076f, -.064f, .096f) };
                    p.Eye = new EyePart { At = V(.078f, .034f), R = .0225f, Wide = 1.18f, Open = 34, Low = 46, Slant = -9, Iris = 58, Pupil = 34, IrisHex = "#6A4524", Yaw = 20, Look = V(0, 2), Slow = 1.25f }; p.BrowHex = "#D9D8DC"; p.Brow = new BrowPart { In = V(.046f, .078f), Out = V(.106f, .072f), Arch = .013f, Thick = .0090f };
                    p.Mark(Ink.Light, q => Egg(q, V(0, -.120f, .060f), V(.074f, .040f, .100f))); p.Mark(Ink.Accent, q => q.z < .04f ? -.05f : Any(.0018f - Mathf.Abs(q.y - .092f - .010f * Mathf.Cos(q.x * 40)), .0018f - Mathf.Abs(q.y - .108f - .010f * Mathf.Cos(q.x * 40))) - Mathf.Max(0, Mathf.Abs(q.x) - .040f));
                    p.Extra((s, f) => Both(s, Shape.Tube(Ink.Tooth, new[] { V(.050f, -.058f, .105f), V(.060f, -.082f, .150f), V(.066f, -.094f, .186f), V(.066f, -.086f, .222f), V(.063f, -.066f, .246f) }, t => Mathf.Lerp(.0135f, .0030f, Mathf.Pow(t, 1.4f)), 10, 14, 1, Vector3.right))); break;

                case "frog": // 乐天派：凸眼长在头顶，嘴一直咧到耳根的位置
                    p.Lumps = f => f.Ball(V(.082f, .058f, .036f), V(.046f, .044f, .046f), .022f, true); m.Smile = .010f; p.Brow = null;
                    p.Eye = new EyePart { At = V(.084f, .064f), R = .037f, Sink = .55f, Open = 38, Low = 56, Slant = -4, DropLeft = -8, Iris = 58, Pupil = 17, PupilWide = 2.7f, IrisHex = "#F0C23A", Yaw = 12, Look = V(3, 0) };
                    p.Mark(Ink.Light, q => q.z < -.03f ? -.05f : -.046f + Mathf.Max(0, Mathf.Abs(q.x) - .05f) * .25f - q.y); p.Mark(Ink.Accent, q => Any(Egg(q, V(.030f, .050f, -.030f), V(.026f, .030f, .030f)), Egg(q, V(-.060f, .040f, -.060f), V(.030f, .030f, .030f)), Eggs(q, V(.140f, .000f, -.030f), V(.030f, .014f, .030f))));
                    p.Extra((s, f) => Both(s, Shape.Ball(Ink.Mouth, f.Hit(V(.016f, -.006f, .6f), Vector3.back), V(.0042f * p.NoseScale, .0030f * p.NoseScale, .0030f), 8, 5))); break;
            }
        }
    }
}
