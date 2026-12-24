using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Characters
{
    /// <summary>所有动物共用的身体、手臂和手。只生成一次，换颜色不换网格。可调的尺寸都在最上面。</summary>
    public static class BodyShapes
    {
        // ---------- 可调的尺寸（米） ----------
        const float PocketHalf = .108f, PocketTop = .802f, PocketBottom = .668f, PocketGap = .047f; // 胸前口袋
        const float ApronLift = .005f;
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
        /// <summary>上身。outfit 是衣服的编号（LookCatalog.Outfits），胸前的大口袋每一件都有，牌要插在里面。</summary>
        public static Shape BuildTorso(string outfit = "")
        {
            var s = Shape.Wrap(Ink.Shirt, Torso, 26, new[] { .425f, .46f, .53f, .60f, .66f, .72f, .78f, .84f, .89f, .93f, .96f, .985f, 1.01f, 1.04f, 1.12f });
            s.Paint(Ink.Trousers, p => .60f - p.y).Paint(Ink.Fur, p => Mathf.Min(p.y - 1.02f, .092f - new Vector2(p.x, p.z).magnitude));
            float lift = 0; if (outfit == "") { Apron(); lift = ApronLift; } else if (outfit == "vest") { Vest(); lift = ApronLift; } else if (outfit == "stripe") s.Paint(Ink.Apron, p => Stripe(p.y), Ink.Shirt);
            else if (outfit == "sweater") s.Paint(Ink.Apron, p => 1, Ink.Shirt).Paint(Ink.Trim, p => Mathf.Max(Mathf.Max(p.y - .996f, .622f - p.y), Mathf.Max(.0120f - Mathf.Abs(p.y - .944f), .0045f - Mathf.Abs(p.y - .918f))), Ink.Apron);
            Legs(); Pocket(); return s;

            void Vest() // 马甲：前面开一个大 V，两粒扣子，肩膀外侧露出衬衫
            {
                s.Paint(Ink.Apron, p => Mathf.Min(.150f + Mathf.Max(0, .90f - p.y) - Mathf.Abs(p.x), p.z < 0 ? 1.004f - p.y : Mathf.Abs(p.x) - Mathf.Lerp(-.02f, .092f, Mathf.InverseLerp(.846f, 1.0f, p.y))), Ink.Shirt).Raise(Ink.Apron, ApronLift);
                foreach (float y in new[] { .840f, .816f }) { var h = Torso.Hit(new Vector3(0, y, .5f), Vector3.back); s.Add(Shape.Ball(Ink.Trim, h + Torso.Normal(h) * (ApronLift + .001f), new Vector3(.0068f, .0068f, .0040f), 10, 6)); }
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
            var leg = Shape.Tube(Ink.Apron, new[] { new Vector3(.090f, .535f, -.02f), new Vector3(.108f, .53f, .18f), new Vector3(.120f, .51f, .345f) }, t => .088f * Mathf.Min(1, Mathf.Sqrt(Mathf.Max(0, 1 - t)) * 2) * Mathf.Lerp(1, .82f, t), 8, 4).Paint(Ink.Trousers, p => .53f - p.y);
            leg.Add(Shape.Tube(Ink.Trousers, new[] { new Vector3(.120f, .56f, .30f), new Vector3(.122f, .30f, .33f), new Vector3(.124f, .08f, .32f) }, t => Mathf.Lerp(.062f, .050f, t), 7, 3, 1, Vector3.forward));
            leg.Add(Shape.Ball(Ink.Paw, new Vector3(.126f, .045f, .365f), new Vector3(.055f, .045f, .085f), 8, 4)); s.Add(leg).Add(leg.Mirrored());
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
        /// <summary>条纹：大于 0 的地方是深色条。x 是沿条纹排列方向的距离。</summary>
        static float Stripe(float x) { x = x / .040f + .25f; x -= Mathf.Floor(x); return (.23f - Mathf.Abs(x - .5f)) * .040f; }
        /// <summary>袖子跟着衣服换：条纹衫有条纹，毛衣整只换成衣服的颜色。</summary>
        static Shape Sleeve(Shape s, string outfit, float offset) => outfit == "stripe" ? s.Paint(Ink.Apron, p => Stripe(p.z + offset), Ink.Shirt) : outfit == "sweater" ? s.Paint(offset == 0 ? Ink.Apron : Ink.Trim, p => 1, Ink.Shirt) : s;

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

        public static Shape BuildUpper(string outfit = "")
        {
            // 肩头是圆的，袖子往手肘略收，肘弯处有两道褶
            const float r0 = .060f, r1 = .056f; float L = SeatMetrics.UpperArm;
            return Sleeve(Shape.Sheet(Ink.Shirt, 13, 11, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, z, r;
                if (v < .36f) { float b = v / .36f * Mathf.PI * .5f; z = -Mathf.Cos(b) * r0; r = Mathf.Sin(b) * r0; }
                else if (v > .72f) { float b = (v - .72f) / .28f * Mathf.PI * .5f; z = L + Mathf.Sin(b) * r1; r = Mathf.Cos(b) * r1; }
                else { float k = (v - .36f) / .36f; z = k * L; r = Mathf.Lerp(r0, r1, k) + .003f * Mathf.Sin(k * Mathf.PI); }
                r *= 1 + .035f * Mathf.Sin(z * 95 + Mathf.Sin(a) * 1.6f) * Mathf.InverseLerp(.10f, .22f, z); return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            }), outfit, 0);
        }
        public static Shape BuildFore(string outfit = "")
        {
            float L = SeatMetrics.ForeArm; var s = new Shape();
            // 卷到手肘的袖口。靠手肘那头比上臂的肘球细一圈，弯起来藏在里面，不会互相穿花
            s.Add(Shape.Sheet(Ink.Shirt, 14, 7, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, wob = 1 + .025f * Mathf.Sin(a * 3 + v * 7); float z, r;
                if (v < .35f) { float k = v / .35f; z = Mathf.Lerp(-.044f, .034f, k); r = Mathf.Sqrt(Mathf.Clamp01(1 - Mathf.Pow(1 - k, 3))) * .0495f; }
                else { float b = (v - .35f) / .65f * Mathf.PI * 1.35f; z = .056f - Mathf.Cos(b) * .021f; r = .0500f + Mathf.Sin(b) * .0145f; } // 翻边
                return new Vector3(Mathf.Cos(a) * r * wob, Mathf.Sin(a) * r * wob, z);
            })); Sleeve(s, outfit, .011f);
            float R(float z) => Mathf.Lerp(.049f, .0312f, Mathf.SmoothStep(0, 1, z / L)) + .004f * Mathf.Sin(z / L * Mathf.PI);
            var arm = Shape.Sheet(Ink.Fur, 16, 6, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, z = Mathf.Lerp(.045f, L + .010f, v), r = R(z); return new Vector3(Mathf.Cos(a) * r * 1.04f, Mathf.Sin(a) * r * .96f, z);
            });
            // 毛和手掌的交界：锯齿边，毛比手掌厚一点，像版画里的爪子
            arm.Paint(Ink.Paw, p => p.z - (L - .050f) - Zigzag(p, .015f, 8)).Raise(Ink.Fur, .0030f); s.Add(arm);
            return s;
        }

        /// <summary>手掌：手背饱满，掌心有一块三瓣大肉垫。</summary>
        public static Shape BuildPalm(float s)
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
            m.Paint(Ink.Pad, Pad).Puff(Ink.Pad, p => .0042f * Mathf.Sqrt(Mathf.Clamp01(Pad(p) / .010f))); return m;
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
            var f = Shape.Sheet(Ink.Paw, 12, 9, true, (u, v) => { float a = u * Mathf.PI * 2, e = v < .5f ? v : 1 - Mathf.Pow(1 - v, 1.35f) * 1.2746f, z = Mathf.Lerp(z0, z1, e), r = R(z); return C(z) + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * .93f, 0); });
            float Pad(Vector3 p) => p.y > C(p.z).y - radius * .15f ? -.01f : radius * .74f - new Vector2(p.x, (p.z - length + .0066f) * .80f).magnitude;
            f.Paint(Ink.Pad, Pad).Puff(Ink.Pad, p => .0030f * Mathf.Sqrt(Mathf.Clamp01(Pad(p) / .006f)));
            var b = C(length) + new Vector3(0, radius * .22f, radius * .10f);
            f.Add(Shape.Tube(Ink.Claw, new[] { b, b + new Vector3(0, .0012f, ClawLength * .62f), b + new Vector3(0, -.0040f, ClawLength * 1.18f) }, t => Mathf.Lerp(.0062f, .0010f, t * t), 6, 3, .85f)); return f;
        }

        // ---------- 手臂和手上的毛 ----------

        static readonly Ink[] ForeInk = { Ink.Fur }, PawInk = { Ink.Paw };
        /// <summary>前臂的毛，往手腕倒。长毛的盖过毛和手掌的交界；绵羊在袖口边有一圈小卷。</summary>
        public static Coat BuildForeCoat(CoatPlan plan)
        {
            var c = new Coat(11); if (plan.Kind == CoatKind.None) return c; var arm = BuildFore(); Vector3 Along(Vector3 p, Vector3 n) => Vector3.forward; float Clear(Vector3 p) => Mathf.InverseLerp(.066f, .092f, p.z); // 袖口里面不长，免得从布里戳出来
            c.Shells(arm, ForeInk, plan.Layers, (p, n) => plan.Under * Clear(p), Along, plan.Lie); c.Shells(arm, PawInk, Mathf.Min(7, plan.Layers), (p, n) => Mathf.Min(plan.Under, .0060f) * .60f, Along, plan.Lie); // 手腕接着手背的短毛
            if (plan.Long > 0) c.Strands(arm, ForeInk, (p, n) => plan.Arm * Clear(p), Along, plan.Cover, plan.Clump, plan.Rise * .75f, 0, 3, plan.Thick);
            if (plan.Kind == CoatKind.Curly) for (int ring = 0; ring < 4; ring++) for (int i = 0; i < 12; i++)
            {
                float a = (i + ring * .5f) / 12 * Mathf.PI * 2, z = .086f + ring * .0165f; var up = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); float r = Mathf.Lerp(.049f, .0312f, Mathf.SmoothStep(0, 1, z / SeatMetrics.ForeArm)) + .006f; c.Curl(Ink.Light, up * r + Vector3.forward * z, up, .0135f);
            }
            return c;
        }
        /// <summary>脖子的毛。围巾遮着时看不见，不戴围巾才长；长毛的动物会有一圈毛领。</summary>
        public static Coat BuildNeckCoat(CoatPlan plan)
        {
            var c = new Coat(14); if (plan.Kind == CoatKind.None) return c; var body = BuildTorso("stripe"); Vector3 Down(Vector3 p, Vector3 n) => new Vector3(p.x * 2, -1, p.z * 2);
            c.Shells(body, ForeInk, plan.Layers, (p, n) => plan.Under, Down, plan.Lie); if (plan.Long > 0) c.Strands(body, ForeInk, (p, n) => plan.Kind == CoatKind.Long ? .034f : plan.Long, Down, plan.Cover, plan.Clump, plan.Rise, plan.Droop, 3, plan.Thick); return c;
        }
        /// <summary>手背的短毛。掌心、肉垫和指根不长，不会顶到牌。</summary>
        public static Coat BuildPalmCoat(float s, CoatPlan plan)
        {
            var c = new Coat(12); if (plan.Kind == CoatKind.None) return c; float len = Mathf.Min(plan.Under, .0060f) * .60f;
            return c.Shells(BuildPalm(s), PawInk, Mathf.Min(7, plan.Layers), (p, n) => len * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.000f, .010f, p.y)) * Mathf.InverseLerp(.036f, .020f, p.z), (p, n) => Vector3.forward, plan.Lie);
        }
        public static Coat BuildFingerCoat(float length, float radius, CoatPlan plan)
        {
            var c = new Coat(13); if (plan.Kind == CoatKind.None) return c; float len = Mathf.Min(plan.Under, .0060f) * .42f;
            return c.Shells(BuildFinger(length, radius), PawInk, Mathf.Min(6, plan.Layers), (p, n) => len * Mathf.InverseLerp(.05f, .55f, n.y) * Mathf.InverseLerp(length + radius * .3f, length * .75f, p.z) * Mathf.InverseLerp(-radius, 0, p.z), (p, n) => Vector3.forward, plan.Lie);
        }
    }
}
