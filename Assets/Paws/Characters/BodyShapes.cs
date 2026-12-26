using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Characters
{
    /// <summary>身体、手臂和手的形状。先做一整只有花纹的光身子，衣服再当成一层布盖上去，盖住的地方不长毛。体型大家一样，可调的尺寸都在最上面。</summary>
    public static partial class BodyShapes
    {
        // ---------- 可调的尺寸（米） ----------
        const float PocketHalf = Tailor.PocketHalf, PocketTop = Tailor.PocketTop, PocketBottom = Tailor.PocketBottom, PocketGap = .047f; // 胸前口袋
        const float ApronLift = Tailor.ClothLift, ArmTop = .0560f, ElbowR = .0480f; // 光胳膊在肩头和手肘有多粗
        /// <summary>长毛的地方会用到的颜色。</summary>
        static readonly Ink[] Skin = { Ink.Fur, Ink.Light, Ink.Accent, Ink.Paw };
        public const float ClawLength = .0115f;
        /// <summary>四指的根骨在手掌里的位置，和占位身体一样间隔 26 毫米。</summary>
        public const float FingerGap = .027f, FingerRootZ = .035f, KnuckleLift = .003f, FingerLength = .047f, ThumbLength = .073f, FingerRadius = .0152f;

        /// <summary>躯干的距离场，座位坐标系。头和锚点也会用到。</summary>
        public static readonly Sdf Torso = new Sdf()
            .Ball(new Vector3(0, .560f, -.015f), new Vector3(.185f, .145f, .160f), 0)
            .Ball(new Vector3(0, .715f, .004f), new Vector3(.188f, .180f, .160f), .05f)
            .Ball(new Vector3(0, .895f, -.008f), new Vector3(.165f, .145f, .122f), .07f)
            .Cone(new Vector3(0, .992f, .002f), new Vector3(.172f, .966f, .008f), .060f, .050f, .05f, true)
            .Cone(new Vector3(0, .98f, -.005f), new Vector3(0, 1.10f, .005f), .070f, .066f, .05f);

        static float Tri(float x) { x -= Mathf.Floor(x); return Mathf.Abs(x * 2 - 1) * 2 - 1; }
        /// <summary>毛边：绕手臂一圈的锯齿，长短不一。</summary>
        public static float Zigzag(Vector3 p, float amp, int teeth) { float a = Mathf.Atan2(p.y / .96f, p.x / 1.04f) / (Mathf.PI * 2); return Tri(a * teeth) * amp * (.8f + .2f * Mathf.Sin(a * 19 + 1)); }

        const float BibTop = .925f, BibHalf = .090f;
        /// <summary>只有花纹、没穿衣服的躯干。</summary>
        static Shape Bare(BodyPlan body, int around)
        {
            var rows = new[] { .425f, .46f, .50f, .54f, .575f, .61f, .645f, .68f, .715f, .75f, .785f, .82f, .855f, .885f, .915f, .94f, .963f, .985f, 1.01f, 1.04f, 1.08f, 1.12f }; if (around > 40) rows = rows.SelectMany((y, i) => i > 4 && i < rows.Length - 3 ? new[] { y, (y + rows[i + 1]) / 2 } : new[] { y }).ToArray(); // 有印花的切细一点
            var s = Shape.Wrap(Ink.Fur, Torso, around, rows); foreach (var m in body.Torso) s.Paint(m.Key, m.Value, Skin); return s;
        }
        /// <summary>躯干。outfit 是衣服的编号（LookCatalog.Outfits）；平常衣服胸前都有一只大口袋，不穿衣服时是斜挎的牌兜；正装没有，见 BodyFormal。</summary>
        /// <summary>standing 是站着用的：不带腿，腿另外做，见 BodyLegs。</summary>
        public static Shape BuildTorso(BodyPlan body, string outfit, bool standing = false)
        {
            bool print = outfit == "stripe" || outfit == "aloha"; bool pouch = Tailor.HasPouch(outfit); var s = Bare(body, outfit == "aloha" ? 42 : print ? 38 : pouch ? 32 : 36); float lift = ApronLift; Ink legs = Ink.Trousers; Ink[] All(params Ink[] more) { var l = new List<Ink>(Skin); l.AddRange(more); return l.ToArray(); }
            float Seen(Vector3 p, float f) => p.y < .630f ? -.01f : f; // 裤腰以下的花纹会被盖掉，不用画，省一大半的面
            switch (outfit)
            {
                case "overalls": s.Paint(Ink.Apron, Tailor.Overalls, Skin); Stitch(); s.Raise(Ink.Apron, ApronLift).Raise(Ink.Pocket, ApronLift); Studs(); legs = Ink.Apron; break;
                case "overtee": s.Paint(Ink.Shirt, p => Tailor.Shirt(outfit, p), Skin).Paint(Ink.Trim, p => Tailor.Collar(p) + .011f, Ink.Shirt).Paint(Ink.Apron, Tailor.Overalls, All(Ink.Shirt, Ink.Trim)); Stitch(); s.Raise(Ink.Shirt, Tailor.ShirtLift).Raise(Ink.Trim, Tailor.ShirtLift).Raise(Ink.Apron, ApronLift).Raise(Ink.Pocket, ApronLift); Studs(); legs = Ink.Apron; break;
                case "vest": s.Paint(Ink.Apron, Tailor.Vest, Skin); s.Paint(Ink.Trousers, p => .60f - p.y).Raise(Ink.Apron, ApronLift); Buttons(.840f, .816f); break;
                case "apron": s.Paint(Ink.Shirt, p => Tailor.Shirt(outfit, p), Skin).Paint(Ink.Trousers, p => .60f - p.y); Apron(); s.Raise(Ink.Shirt, Tailor.ShirtLift); break;
                case "dealer": // 庄家：白衬衫外面一件缎面马甲，滚金边，前面一排金扣，左边一只表袋挂着表链
                    s.Paint(Ink.Shirt, p => Tailor.Shirt(outfit, p), Skin).Paint(Ink.Apron, Tailor.Vest, Ink.Shirt).Paint(Ink.Trim, p => .0052f - Mathf.Abs(Tailor.Vest(p) - .0075f), Ink.Apron).Paint(Ink.Trousers, p => .60f - p.y, Ink.Shirt, Ink.Apron, Ink.Trim); s.Raise(Ink.Shirt, Tailor.ShirtLift).Raise(Ink.Apron, ApronLift).Raise(Ink.Trim, ApronLift);
                    foreach (float y in new[] { .838f, .790f, .742f, .694f }) Knob(s, Ink.Gold, 0, y, .0074f, ApronLift + .002f); Flap(s, Ink.Lapel, .084f, .748f, .026f, .0052f, .10f, ApronLift + .0015f); Line(s, Ink.Gold, .0022f, ApronLift + .004f, .004f, .742f, .026f, .722f, .056f, .726f, .080f, .748f); break;
                case "bare": s.Paint(Ink.Apron, Tailor.Sling, Skin).Raise(Ink.Apron, ApronLift); legs = Ink.Fur; lift = .003f; break;
                case "suit": case "tux": case "gown": case "tang": case "trench": case "pilot": Formal(s, outfit, standing); if (outfit == "gown") legs = Ink.Apron; break;
                default: // 套头的上衣
                    s.Paint(outfit == "stripe" ? Ink.Shirt : Ink.Apron, p => Tailor.Shirt(outfit, p), Skin); var cloth = new[] { Ink.Shirt, Ink.Apron, Ink.Trim, Ink.HatPale, Ink.Gold };
                    if (outfit == "tee") s.Paint(Ink.Trim, p => Tailor.Collar(p) + .013f, Ink.Apron).Paint(Ink.Trim, Paw, Ink.Apron);
                    else if (outfit == "stripe") s.Paint(Ink.Apron, p => Seen(p, Tailor.Stripe(p.y)), Ink.Shirt).Paint(Ink.Apron, p => Tailor.Collar(p) + .012f, Ink.Shirt);
                    else if (outfit == "sweater") s.Paint(Ink.Trim, p => Mathf.Max(Mathf.Max(Tailor.Collar(p) + .015f, .650f - p.y), Mathf.Max(.0120f - Mathf.Abs(p.y - .930f), .0045f - Mathf.Abs(p.y - .904f))), Ink.Apron);
                    else if (outfit == "aloha") s.Paint(Ink.HatPale, p => Seen(p, Tailor.Flower(AnimalBodies.Around(p), p.y, out _)), Ink.Apron).Paint(Ink.Gold, p => { Tailor.Flower(AnimalBodies.Around(p), p.y, out float h); return Seen(p, h); }, Ink.HatPale).Paint(Ink.Trim, p => Tailor.OpenCollar(p) + .020f, cloth);
                    s.Paint(Ink.Trousers, p => .640f - p.y, cloth); foreach (var c in cloth) s.Raise(c, c == Ink.Trim && outfit == "aloha" ? ApronLift + .003f : ApronLift); if (outfit == "aloha") Buttons(.862f, .826f); break;
            }
            s.Raise(Ink.Trousers, .003f); if (!standing) Legs(); if (pouch) Pocket(); if (body.Spines) Spines(); return s;

            // 离布边 8 毫米的一圈缝线
            void Stitch() => s.Paint(Ink.Pocket, p => p.y < .66f || p.y > .97f ? -.05f : .0016f - Mathf.Abs(Tailor.Overalls(p) - .0065f), Ink.Apron);
            void Studs() { foreach (float x in new[] { -.080f, .080f }) { var h = Torso.Hit(new Vector3(x, .890f, .5f), Vector3.back); s.Add(Shape.Ball(Ink.Gold, h + Torso.Normal(h) * (ApronLift + .001f), new Vector3(.0095f, .0095f, .0048f), 12, 6)); } }
            void Buttons(params float[] ys) { foreach (float y in ys) { var h = Torso.Hit(new Vector3(0, y, .5f), Vector3.back); s.Add(Shape.Ball(Ink.Trim, h + Torso.Normal(h) * (ApronLift + .001f), new Vector3(.0068f, .0068f, .0040f), 10, 6)); } }
            // T 恤背后印一个爪印
            float Paw(Vector3 p) { if (p.z > 0) return -.05f; float D(float x, float y, float rx, float ry) => (1 - new Vector2((p.x - x) / rx, (p.y - y) / ry).magnitude) * Mathf.Min(rx, ry); return Mathf.Max(D(0, .845f, .034f, .028f), Mathf.Max(Mathf.Max(D(-.041f, .878f, .012f, .016f), D(.041f, .878f, .012f, .016f)), Mathf.Max(D(-.015f, .895f, .012f, .017f), D(.015f, .895f, .012f, .017f)))); }
            void Spines() // 刺猬背上的刺，贴着背往下倒。被衣服盖住的地方不长
            {
                for (int i = 0; i < 300; i++)
                {
                    float t = (i + .5f) / 300, a = i * 2.39996f, y = Mathf.Lerp(.66f, .985f, t); var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); if (d.z > -.12f) continue; var at = Torso.Hit(new Vector3(0, y, 0) + d * .5f, -d); if (at.z > -.035f || Mathf.Max(Tailor.Cloth(outfit, at), .640f - at.y) > -.012f && outfit != "bare" || Tailor.Cloth(outfit, at) > -.012f) continue;
                    var n = (Torso.Normal(at) + new Vector3(0, -.55f, -.12f)).normalized; float len = .036f * (1 + .22f * Mathf.Sin(i * 7.3f)); var tip = at + n * len; at -= n * .006f; var q = Quaternion.LookRotation(tip - at); var from = at; s.Add(Shape.Sheet(i % 3 == 0 ? Ink.Light : Ink.Accent, 5, 1, true, (u, v) => v > .5f ? tip - from : q * new Vector3(Mathf.Cos(u * Mathf.PI * 2) * .0095f, Mathf.Sin(u * Mathf.PI * 2) * .0095f, 0)).Move(from));
                }
            }
            void Apron()
            {
            // 围裙：先涂一整片，再把两侧多出来的改回衬衫，这样转角是利落的
            float Half(float y) => y > .72f ? Mathf.Lerp(.152f, BibHalf, Mathf.InverseLerp(.72f, BibTop, y)) : .152f + (.72f - y) * .9f;
            s.Paint(Ink.Apron, p => p.z < -.02f ? -.05f : BibTop - p.y, Ink.Shirt, Ink.Trousers).Paint(Ink.Shirt, p => Mathf.Abs(p.x) - Half(p.y), Ink.Apron).Paint(Ink.Trousers, p => .60f - p.y, Ink.Shirt)
             .Paint(Ink.Apron, p => p.z > .02f ? -.05f : .014f - Mathf.Abs(p.y - .66f), Ink.Shirt).Raise(Ink.Apron, ApronLift); // 最后这一条是背后的系带
            // 肩带：胸前竖直，背后交叉，上头塞进围巾里，下头压在围裙底下
            Shape Strap(int along, float z, Vector2 from, Vector2 to) => Shape.Tube(Ink.Apron, Enumerable.Range(0, along + 1).Select(i =>
            {
                var q = Vector2.Lerp(from, to, (float)i / along); var h = Torso.Hit(new Vector3(q.x, q.y, z), Vector3.back * z); return h + Torso.Normal(h) * (i == 0 ? -.004f : .004f);
            }).ToArray(), t => .0140f, 6, along, .36f, Vector3.forward);
            var front = Strap(4, .3f, new Vector2(BibHalf - .0145f, BibTop - .022f), new Vector2(BibHalf - .010f, 1.008f)); s.Add(front).Add(front.Mirrored());
            var cross = Strap(7, -.3f, new Vector2(-.085f, .650f), new Vector2(.080f, 1.005f)); s.Add(cross).Add(cross.Mirrored());
            }
            void Legs()
            {
            // 腿和脚平时在桌子下面，只求不缺
            var thigh = outfit == "apron" ? Ink.Apron : legs; Vector3 knee = new Vector3(.122f, .515f, .335f), foot = new Vector3(.126f, .055f, .330f);
            var leg = Shape.Tube(thigh, new[] { new Vector3(.088f, .535f, -.04f), new Vector3(.106f, .53f, .16f), knee + Vector3.forward * .03f }, t => .086f * Mathf.Sqrt(Mathf.Clamp01((1 - t) * 6)) * Mathf.Lerp(1, .80f, t), 10, 10); if (outfit == "apron") leg.Paint(Ink.Trousers, p => .53f - p.y);
            leg.Add(Shape.Tube(legs, new[] { knee + new Vector3(0, .035f, 0), Vector3.Lerp(knee, foot, .5f), foot + Vector3.down * .01f }, t => Mathf.Lerp(.064f, .046f, t) * Mathf.Sqrt(Mathf.Clamp01(t * 8)), 10, 9, 1, Vector3.forward));
            leg.Add(Shape.Ball(Ink.Paw, new Vector3(.126f, .045f, .375f), new Vector3(.055f, .045f, .090f), 12, 8)); s.Add(leg).Add(leg.Mirrored());
            }
            void Pocket()
            {
            // 胸前大口袋：前片离开身体，上口敞开，牌从 ChestPocket 锚点插进去
            float Front(float x, float y) => Torso.Hit(new Vector3(x, y, .5f), Vector3.back).z;
            var pocket = Shape.Sheet(Ink.Pocket, 12, 8, false, (u, v) =>
            {
                bool inner = v > .5f; float h = inner ? 2 - v * 2 : v * 2, x = (u * 2 - 1), side = 1 - Mathf.Pow(Mathf.Abs(x), 12);
                float w = PocketHalf * Mathf.Lerp(.86f, 1, Mathf.Pow(h, .6f)), y = Mathf.Lerp(PocketBottom + .016f * Mathf.Abs(x * x * x), PocketTop - .006f * (1 - x * x), h);
                float gap = PocketGap * Mathf.Pow(h, .38f) * side; return new Vector3(x * w, y, Front(x * w, y) + lift + .001f + gap - (inner ? .005f * side : 0));
            });
            pocket.Paint(Ink.Trim, p => p.y - (PocketTop - .020f - .006f * (1 - p.x * p.x / (PocketHalf * PocketHalf)))); s.Add(pocket);
            }
        }
        public static Shape BuildScarf()
        {
            var s = new Shape();
            Vector3 Ring(float u, float v, float y, float rx, float rz, float tilt, float thick, float phase)
            {
                float a = u * Mathf.PI * 2, b = v * Mathf.PI * 2; var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                float r = thick * (1 + .13f * Mathf.Sin(3 * b + 4 * a + phase) + .06f * Mathf.Sin(5 * a + phase));
                return new Vector3(dir.x * rx, y - tilt * dir.z, dir.z * rz) + dir * (Mathf.Cos(b) * r * .85f) + Vector3.up * (Mathf.Sin(b) * r);
            }
            s.Add(Loop(Ink.Scarf, (u, v) => Ring(u, v, 1.012f, .102f, .096f, .020f, .032f, 0)));
            s.Add(Loop(Ink.Scarf, (u, v) => Ring(u, v, 1.054f, .090f, .084f, .012f, .027f, 2)));
            // 结和两条垂下来的尾巴，放在旁边，不挡口袋
            s.Add(Shape.Ball(Ink.ScarfDark, new Vector3(-.062f, .985f, .118f), new Vector3(.028f, .025f, .024f), 9, 6));
            Shape Tail(float x0, float x1, float y1, float w)
            {
                Vector3 P(float t) { float y = Mathf.Lerp(.980f, y1, t), x = Mathf.Lerp(x0, x1, t); return new Vector3(x, y, Mathf.Max(Torso.Hit(new Vector3(x, y, .5f), Vector3.back).z + .018f, .108f)); }
                var c = P(.5f); return Shape.Sheet(Ink.Scarf, 7, 5, true, (u, v) =>
                {
                    float a = u * Mathf.PI * 2, k = v <= 0 || v >= 1 ? 0 : 1; var side = Vector3.right * Mathf.Cos(a) * w * Mathf.Lerp(.7f, 1.1f, v) * k; return P(v) - c + side + Vector3.forward * (Mathf.Sin(a) * .008f * k);
                }).Move(c).Paint(Ink.ScarfDark, p => .009f - Mathf.Abs(p.y - (y1 + .026f)));
            }
            s.Add(Tail(-.066f, -.112f, .845f, .024f)).Add(Tail(-.056f, -.074f, .872f, .021f)); return s;
        }
        static Shape Loop(Ink ink, System.Func<float, float, Vector3> f)
        {
            // 环形不能用“原点在内侧”来判断朝向，所以体积按闭合曲面算，结果一样可靠
            return Shape.Sheet(ink, 22, 6, true, (u, v) => f(u, v));
        }

        // ---------- 手臂。+Z 指向下一节，+Y 是手背一侧；s 是右 1 左 -1 ----------

        /// <summary>胳膊的花纹和“手套”。offset 是这一节从肩膀算起的起点。</summary>
        static Shape PaintArm(Shape s, BodyPlan body, float offset)
        {
            foreach (var m in body.Arm) { var f = m.Value; s.Paint(m.Key, p => f(p.z + offset, Mathf.Atan2(p.y, p.x)), Skin); }
            return s.Paint(Ink.Paw, p => p.z + offset - (SeatMetrics.UpperArm + SeatMetrics.ForeArm - body.Glove) - Zigzag(p, body.Zig, 8), Skin);
        }
        static Shape BareUpper(BodyPlan body)
        {
            float L = SeatMetrics.UpperArm; return PaintArm(Shape.Sheet(Ink.Fur, 18, 16, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, z, r;
                if (v < .26f) { float b = v / .26f * Mathf.PI * .5f; z = -Mathf.Cos(b) * ArmTop; r = Mathf.Sin(b) * ArmTop; } else if (v > .80f) { float b = (v - .80f) / .20f * Mathf.PI * .5f; z = L + Mathf.Sin(b) * ElbowR; r = Mathf.Cos(b) * ElbowR; }
                else { float k = (v - .26f) / .54f; z = k * L; r = Mathf.Lerp(ArmTop, ElbowR, k) + .0025f * Mathf.Sin(k * Mathf.PI); }
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            }), body, 0);
        }
        static Shape BareFore(BodyPlan body, bool elbow, float from = .045f)
        {
            float L = SeatMetrics.ForeArm, r0 = ElbowR - .001f; float R(float z) => z < 0 ? Mathf.Sqrt(Mathf.Max(0, r0 * r0 - z * z)) : Mathf.Lerp(r0, .0312f, Mathf.SmoothStep(0, 1, z / L)) + .004f * Mathf.Sin(z / L * Mathf.PI);
            return PaintArm(Shape.Sheet(Ink.Fur, 18, 14, true, (u, v) => { float a = u * Mathf.PI * 2, z = elbow ? v < .2f ? -Mathf.Cos(v / .2f * Mathf.PI * .5f) * r0 : Mathf.Lerp(0, L + .010f, (v - .2f) / .8f) : Mathf.Lerp(from, L + .010f, v), r = R(z); return new Vector3(Mathf.Cos(a) * r * 1.04f, Mathf.Sin(a) * r * .96f, z); }), body, SeatMetrics.UpperArm);
        }

        /// <summary>袖子的颜色跟着衣服走。</summary>
        static Shape Dye(Shape s, string outfit, float offset)
        {
            switch (outfit)
            {
                case "stripe": return s.Paint(Ink.Apron, p => Tailor.Stripe(p.z + offset), Ink.Shirt);
                case "sweater": return s.Paint(offset == 0 ? Ink.Apron : Ink.Trim, p => 1, Ink.Shirt);
                case "tee": return s.Paint(Ink.Apron, p => 1, Ink.Shirt).Paint(Ink.Trim, p => p.z - Tailor.SleeveEnd + .012f, Ink.Apron);
                case "overtee": return s.Paint(Ink.Trim, p => p.z - Tailor.SleeveEnd + .010f, Ink.Shirt);
                case "aloha": return s.Paint(Ink.Apron, p => 1, Ink.Shirt).Paint(Ink.HatPale, p => Tailor.Flower(Mathf.Atan2(p.x, p.y) * .062f, p.z, out _), Ink.Apron).Paint(Ink.Gold, p => { Tailor.Flower(Mathf.Atan2(p.x, p.y) * .062f, p.z, out float h); return h; }, Ink.HatPale);
                case "suit": case "tux": case "trench": case "tang": return s.Paint(Ink.Apron, p => 1, Ink.Shirt);
                case "pilot": return s.Paint(Ink.Hide, p => 1, Ink.Shirt);
                default: return s;
            }
        }
        public static Shape BuildUpper(BodyPlan body, string outfit)
        {
            var sleeve = Tailor.SleeveOf(outfit); if (sleeve == Sleeve.None) return BareUpper(body);
            if (sleeve == Sleeve.Short) // 宽松的短袖，袖口往里翻一道边，毛胳膊从里面伸出来
            {
                const float end = Tailor.SleeveEnd; bool fine = outfit == "aloha" || outfit == "stripe"; return Dye(Shape.Sheet(Ink.Shirt, fine ? 22 : 16, fine ? 17 : 12, true, (u, v) =>
                {
                    float a = u * Mathf.PI * 2, z, r; if (v < .34f) { float b = v / .34f * Mathf.PI * .5f; z = -Mathf.Cos(b) * .0615f; r = Mathf.Sin(b) * .0615f; } else if (v < .90f) { float k = (v - .34f) / .56f; z = k * end; r = Mathf.Lerp(.0615f, .0665f, k * k) + .0012f * Mathf.Sin(a * 3 + 1) * k; } else { float k = (v - .90f) / .10f; z = end - .016f * k; r = .0665f - .0065f * Mathf.Sqrt(k); }
                    return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
                }), outfit, 0).Add(BareUpper(body));
            }
            // 长袖：肩头是圆的，袖子往手肘略收，肘弯处有两道褶
            const float r0 = .060f, r1 = .056f; float L = SeatMetrics.UpperArm;
            var s = Dye(Shape.Sheet(Ink.Shirt, 13, 11, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, z, r;
                if (v < .36f) { float b = v / .36f * Mathf.PI * .5f; z = -Mathf.Cos(b) * r0; r = Mathf.Sin(b) * r0; }
                else if (v > .72f) { float b = (v - .72f) / .28f * Mathf.PI * .5f; z = L + Mathf.Sin(b) * r1; r = Mathf.Cos(b) * r1; }
                else { float k = (v - .36f) / .36f; z = k * L; r = Mathf.Lerp(r0, r1, k) + .003f * Mathf.Sin(k * Mathf.PI); }
                r *= 1 + .035f * Mathf.Sin(z * 95 + Mathf.Sin(a) * 1.6f) * Mathf.InverseLerp(.10f, .22f, z); return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            }), outfit, 0);
            if (outfit == "tang") Medallions(s, z => Mathf.Lerp(r0, r1, z / L) + .003f * Mathf.Sin(z / L * Mathf.PI) + .0016f, .040f, L - .030f, 1, 1); return s;
        }
        public static Shape BuildFore(BodyPlan body, string outfit)
        {
            var sleeve = Tailor.SleeveOf(outfit); if (sleeve == Sleeve.Full) return FullFore(body, outfit); if (sleeve != Sleeve.Long) return BareFore(body, true); var s = new Shape();
            // 卷到手肘的袖口。靠手肘那头比上臂的肘球细一圈，弯起来藏在里面，不会互相穿花
            s.Add(Shape.Sheet(Ink.Shirt, 14, 7, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, wob = 1 + .025f * Mathf.Sin(a * 3 + v * 7); float z, r;
                if (v < .35f) { float k = v / .35f; z = Mathf.Lerp(-.044f, .034f, k); r = Mathf.Sqrt(Mathf.Clamp01(1 - Mathf.Pow(1 - k, 3))) * .0495f; }
                else { float b = (v - .35f) / .65f * Mathf.PI * 1.35f; z = .056f - Mathf.Cos(b) * .021f; r = .0500f + Mathf.Sin(b) * .0145f; } // 翻边
                return new Vector3(Mathf.Cos(a) * r * wob, Mathf.Sin(a) * r * wob, z);
            })); return Dye(s, outfit, .011f).Add(BareFore(body, false));
        }

        /// <summary>手掌：手背饱满，掌心有一块三瓣大肉垫。</summary>
        public static Shape BuildPalm(float s, float toeFrom = 1)
        {
            float th = -s; var d = new Sdf()
                .Ball(new Vector3(0, .000f, -.006f), new Vector3(.051f, .0205f, .046f), 0)
                .Cone(new Vector3(-.036f, -.002f, .024f), new Vector3(.036f, -.002f, .024f), .0115f, .0115f, .018f)
                .Cone(new Vector3(0, .000f, -.047f), new Vector3(0, .000f, -.012f), .0365f, .036f, .034f, false, new Vector3(1, .86f, 1))
                .Ball(new Vector3(th * .034f, -.008f, -.010f), new Vector3(.022f, .015f, .026f), .016f)
                .Ball(new Vector3(th * -.034f, -.007f, -.016f), new Vector3(.017f, .013f, .026f), .016f);
            var m = Shape.Wrap(Ink.Paw, d, 26, new[] { -.079f, -.070f, -.056f, -.043f, -.031f, -.020f, -.010f, -.001f, .008f, .016f, .023f, .029f, .033f, .0355f }, true, .55f);
            float Pad(Vector3 p)
            {
                if (p.y > -.002f) return -.01f; float D(float x, float z, float r) => r - new Vector2(p.x - x, p.z - z).magnitude;
                float f = Mathf.Max(D(0, .012f, .0225f), Mathf.Max(D(.019f, -.004f, .0165f), D(-.019f, -.004f, .0165f))); return Mathf.Max(f, D(0, .000f, .019f));
            }
            m.Paint(Ink.Toe, p => p.z - toeFrom - .006f * Mathf.Cos(p.x * 230), Ink.Paw); m.Paint(Ink.Pad, Pad).Puff(Ink.Pad, p => .0042f * Mathf.Sqrt(Mathf.Clamp01(Pad(p) / .010f))); return m;
        }

        /// <summary>一根手指：根部在原点，沿 +Z 伸出，自然下弯，指尖圆鼓，下面有肉垫，前端一枚短爪。</summary>
        public static Shape BuildFinger(float length, float radius)
        {
            const float bend = .0105f; float Root = radius * 1.35f; // 根部的圆球就是指节，弯曲时不会露缝
            Vector3 C(float z) => new Vector3(0, -bend * Mathf.Pow(Mathf.Max(0, z) / length, 2), z);
            float R(float z)
            {
                float k = z / length, r = radius * (1 + .17f * Mathf.Exp(-Mathf.Pow((k - .78f) / .28f, 2)) + .12f * Mathf.Exp(-Mathf.Pow(k / .22f, 2)));
                float tip = length + radius * .55f, cap = radius * 1.05f; if (z > tip - cap) r *= Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((z - tip + cap) / cap, 2))); if (z < 0) r *= Mathf.Sqrt(Mathf.Max(0, 1 - z * z / (Root * Root))); return r;
            }
            float z0 = -Root, z1 = length + radius * .55f;
            var f = Shape.Sheet(Ink.Toe, 12, 9, true, (u, v) => { float a = u * Mathf.PI * 2, e = v < .5f ? v : 1 - Mathf.Pow(1 - v, 1.35f) * 1.2746f, z = Mathf.Lerp(z0, z1, e), r = R(z); return C(z) + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * .93f, 0); });
            float Pad(Vector3 p) => p.y > C(p.z).y - radius * .15f ? -.01f : radius * .74f - new Vector2(p.x, (p.z - length + .0066f) * .80f).magnitude;
            f.Paint(Ink.Pad, Pad).Puff(Ink.Pad, p => .0030f * Mathf.Sqrt(Mathf.Clamp01(Pad(p) / .006f)));
            var b = C(length) + new Vector3(0, radius * .22f, radius * .10f);
            f.Add(Shape.Tube(Ink.Claw, new[] { b, b + new Vector3(0, .0012f, ClawLength * .62f), b + new Vector3(0, -.0040f, ClawLength * 1.18f) }, t => Mathf.Lerp(.0062f, .0010f, t * t), 6, 3, .85f)); return f;
        }

        // ---------- 身上的毛 ----------

        static readonly Ink[] PawInk = { Ink.Paw, Ink.Toe }, ToeInk = { Ink.Toe };
        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        static Vector3 Down(Vector3 p, Vector3 n) => new Vector3(p.x * 1.6f, -1, p.z * .8f);

        /// <summary>胸口、肚皮和后背的毛。布盖住的地方不长，布边和口袋旁边收短，脖子归 BuildNeckCoat。</summary>
        public static Coat BuildTorsoCoat(CoatPlan plan, BodyPlan body, string outfit)
        {
            var c = new Coat(21); if (plan.Kind == CoatKind.None) return c; var s = Bare(body, 32); if (outfit != "bare") s.Paint(Ink.Trousers, p => (Tailor.HasShirt(outfit) ? .640f : .600f) - p.y);
            s.Paint(Ink.Apron, p => Tailor.Cloth(outfit, p), Skin); float Clear(Vector3 p) => Mathf.Lerp(.40f, 1, Mathf.InverseLerp(0, .028f, -Tailor.Cloth(outfit, p))) * Tailor.PocketClear(p) * (1 - Smooth(1.005f, 1.035f, p.y) * Smooth(.125f, .100f, new Vector2(p.x, p.z).magnitude));
            c.Shells(s, Skin, plan.Layers, (p, n) => p.y < .56f ? 0 : plan.Under * Clear(p), Down, plan.Lie);
            if (plan.Long > 0) c.Strands(s, Skin, (p, n) => plan.Long * (plan.Kind == CoatKind.Long ? .92f : 1) * Smooth(.62f, .69f, p.y) * Clear(p), Down, plan.Cover * (plan.Kind == CoatKind.Long ? .54f : .50f), plan.Clump, plan.Rise, plan.Droop, 3, plan.Thick * 1.32f);
            if (body.Wool) for (int row = 0; row < 15; row++)
            {
                float y = .625f + row * .0285f; int n = 34; for (int i = 0; i < n; i++)
                {
                    float a = (i + (row & 1) * .5f) / n * Mathf.PI * 2; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var p = Torso.Hit(new Vector3(0, y, 0) + d * .5f, -d); if (Mathf.Max(Tailor.Cloth(outfit, p), outfit == "bare" ? -1 : (Tailor.HasShirt(outfit) ? .640f : .600f) - p.y) > -.016f || Tailor.PocketClear(p) < .8f) continue; var up = Torso.Normal(p); c.Curl(Ink.Light, p + up * .001f, up, .0205f, true);
                }
            }
            return c;
        }
        /// <summary>脖子的毛。围巾遮着时看不见，不戴围巾才长；长毛的动物会有一圈毛领。</summary>
        public static Coat BuildNeckCoat(CoatPlan plan, BodyPlan body, string outfit)
        {
            var c = new Coat(14); if (plan.Kind == CoatKind.None) return c; var s = Bare(body, 32); if (outfit != "bare") s.Paint(Ink.Apron, p => Tailor.Cloth(outfit, p), Skin); float Here(Vector3 p) => Smooth(.985f, 1.015f, p.y) * Smooth(.150f, .115f, new Vector2(p.x, p.z).magnitude) * (Tailor.LineOf(outfit) > Neckline.Shirt ? .5f * Mathf.InverseLerp(.012f, .040f, -Tailor.Cloth(outfit, p)) : Mathf.Lerp(.12f, 1, Mathf.InverseLerp(.002f, .034f, -Tailor.Cloth(outfit, p)))); // 正装的领子高，脖子的毛要短；垂下来的毛不能盖住背带和领口
            c.Shells(s, Skin, plan.Layers, (p, n) => plan.Under * Here(p), Down, plan.Lie); if (plan.Long > 0) c.Strands(s, Skin, (p, n) => (plan.Kind == CoatKind.Long ? .038f : plan.Long) * Here(p), Down, plan.Cover, plan.Clump, plan.Rise, plan.Droop, 3, plan.Thick); return c;
        }

        static float Around(Vector3 p) => Mathf.Atan2(p.y, p.x);
        /// <summary>上臂的毛，往手肘倒。短袖里面不长，长袖整条不长。</summary>
        public static Coat BuildUpperCoat(CoatPlan plan, BodyPlan body, Sleeve sleeve)
        {
            var c = new Coat(22); if (plan.Kind == CoatKind.None || sleeve >= Sleeve.Long) return c; float L = SeatMetrics.UpperArm; var arm = BareUpper(body); Vector3 Along(Vector3 p, Vector3 n) => Vector3.forward;
            float Clear(Vector3 p) => (sleeve == Sleeve.Short ? Mathf.InverseLerp(Tailor.SleeveEnd - .004f, Tailor.SleeveEnd + .020f, p.z) : Mathf.Lerp(.55f, 1, Mathf.InverseLerp(-.05f, .01f, p.z))) * Mathf.Lerp(1, .45f, Mathf.InverseLerp(L - .01f, L + .035f, p.z));
            c.Shells(arm, Skin, plan.Layers, (p, n) => plan.Under * Clear(p), Along, plan.Lie); if (plan.Long > 0) c.Strands(arm, Skin, (p, n) => plan.Arm * 1.05f * Clear(p), Along, plan.Cover * .52f, plan.Clump, plan.Rise * .75f, 0, 3, plan.Thick * 1.35f); // 上臂离得远，毛少一点、粗一点，看着一样密
            if (body.Wool) for (float z = sleeve == Sleeve.Short ? Tailor.SleeveEnd + .012f : -.030f; z < L; z += .0245f) Roll(c, z, z < 0 ? Mathf.Sqrt(ArmTop * ArmTop - z * z) : Mathf.Lerp(ArmTop, ElbowR, z / L), .0180f); return c;
        }
        /// <summary>绕胳膊一圈小卷。</summary>
        static void Roll(Coat c, float z, float r, float size)
        {
            int n = Mathf.Max(6, Mathf.RoundToInt(r * Mathf.PI * 2 / (size * 1.62f))); for (int i = 0; i < n; i++) { float a = (i + Mathf.Repeat(z * 40, 1)) / n * Mathf.PI * 2; var up = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); c.Curl(Ink.Light, up * (r + .002f) + Vector3.forward * z, up, size, true); }
        }
        /// <summary>前臂的毛，往手腕倒。越靠近手越短，盖过毛和手掌的交界。</summary>
        public static Coat BuildForeCoat(CoatPlan plan, BodyPlan body, Sleeve sleeve)
        {
            var c = new Coat(11); if (plan.Kind == CoatKind.None) return c; bool cuff = sleeve >= Sleeve.Long, full = sleeve == Sleeve.Full; var arm = BareFore(body, !cuff, full ? .200f : .045f); Vector3 Along(Vector3 p, Vector3 n) => Vector3.forward;
            float Clear(Vector3 p) => full ? Mathf.InverseLerp(CuffEnd - .004f, CuffEnd + .012f, p.z) : cuff ? Mathf.InverseLerp(.066f, .092f, p.z) : Mathf.Lerp(.45f, 1, Mathf.InverseLerp(-.03f, .02f, p.z)); // 袖口里面不长，免得从布里戳出来
            c.Shells(arm, Skin, plan.Layers, (p, n) => Mathf.Lerp(plan.Under, Mathf.Min(plan.Under, .0060f) * .6f, Smooth(.200f, .255f, p.z)) * Clear(p), Along, plan.Lie);
            if (plan.Long > 0) c.Strands(arm, Skin, (p, n) => plan.Arm * Clear(p) * Mathf.Lerp(1, .45f, Smooth(.140f, .240f, p.z)), Along, plan.Cover * .78f, plan.Clump, plan.Rise * .75f, 0, 3, plan.Thick * 1.2f);
            if (body.Wool && !full) for (int ring = 0; ring < 4; ring++) { float z = (cuff ? .086f : -.012f) + ring * .0205f; Roll(c, z, cuff ? .043f : ElbowR - .001f, .0160f); }
            return c;
        }
        /// <summary>手背的毛。长毛的动物手背上也有一撮长的，往指节倒。掌心、肉垫和指根不长，不会顶到牌。</summary>
        public static Coat BuildPalmCoat(float s, float toeFrom, CoatPlan plan)
        {
            var c = new Coat(12); if (plan.Kind == CoatKind.None) return c; float len = Mathf.Min(plan.Under, .0060f) * .60f, tuft = plan.Long > 0 ? Mathf.Min(plan.Arm * .48f, .0165f) : 0; var palm = BuildPalm(s, toeFrom); Vector3 Along(Vector3 p, Vector3 n) => Vector3.forward;
            c.Shells(palm, PawInk, Mathf.Min(7, plan.Layers), (p, n) => len * Smooth(.000f, .010f, p.y) * Mathf.InverseLerp(.036f, .020f, p.z), Along, plan.Lie);
            if (tuft > .008f) c.Strands(palm, PawInk, (p, n) => tuft * Mathf.InverseLerp(.004f, .014f, p.y) * Mathf.Lerp(1, .25f, Smooth(-.03f, .024f, p.z)), Along, plan.Cover * .8f, .007f, plan.Rise * .55f, 0, 3, plan.Thick); return c;
        }
        public static Coat BuildFingerCoat(float length, float radius, CoatPlan plan)
        {
            var c = new Coat(13); if (plan.Kind == CoatKind.None) return c; float len = Mathf.Min(plan.Under, .0060f) * .42f;
            return c.Shells(BuildFinger(length, radius), ToeInk, Mathf.Min(6, plan.Layers), (p, n) => len * Mathf.InverseLerp(.05f, .55f, n.y) * Mathf.InverseLerp(length + radius * .3f, length * .75f, p.z) * Mathf.InverseLerp(-radius, 0, p.z), (p, n) => Vector3.forward, plan.Lie);
        }
    }
}
