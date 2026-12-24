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
        const float PocketHalf = .098f, PocketTop = .802f, PocketBottom = .672f, PocketGap = .042f; // 胸前口袋
        const float ApronLift = .005f;
        public const float ClawLength = .0115f;
        /// <summary>四指的根骨在手掌里的位置，和占位身体一样间隔 26 毫米。</summary>
        public const float FingerGap = .027f, FingerRootZ = .035f, FingerLength = .047f, FingerRadius = .0152f;

        /// <summary>躯干的距离场，座位坐标系。头和锚点也会用到。</summary>
        public static readonly Sdf Torso = new Sdf()
            .Ball(new Vector3(0, .560f, -.015f), new Vector3(.185f, .145f, .160f), 0)
            .Ball(new Vector3(0, .715f, .004f), new Vector3(.188f, .180f, .160f), .05f)
            .Ball(new Vector3(0, .895f, -.008f), new Vector3(.165f, .145f, .122f), .07f)
            .Cone(new Vector3(0, 1.012f, .002f), new Vector3(.172f, .968f, .008f), .066f, .050f, .05f, true)
            .Cone(new Vector3(0, .98f, -.005f), new Vector3(0, 1.10f, .005f), .070f, .066f, .05f);

        static float Tri(float x) { x -= Mathf.Floor(x); return Mathf.Abs(x * 2 - 1) * 2 - 1; }
        /// <summary>毛边：绕手臂一圈的锯齿，长短不一。</summary>
        public static float Zigzag(Vector3 p, float amp, int teeth) { float a = Mathf.Atan2(p.y / .96f, p.x / 1.04f) / (Mathf.PI * 2); return Tri(a * teeth) * amp * (.8f + .2f * Mathf.Sin(a * 19 + 1)); }

        const float BibTop = .925f, BibHalf = .090f;
        public static Shape BuildTorso()
        {
            var s = Shape.Wrap(Ink.Shirt, Torso, 28, new[] { .425f, .46f, .53f, .60f, .66f, .72f, .78f, .84f, .89f, .93f, .96f, .985f, 1.01f, 1.04f, 1.12f });
            s.Paint(Ink.Trousers, p => .60f - p.y).Paint(Ink.Fur, p => Mathf.Min(p.y - 1.02f, .092f - new Vector2(p.x, p.z).magnitude));
            // 围裙：先涂一整片，再把两侧多出来的改回衬衫，这样转角是利落的
            float Half(float y) => y > .72f ? Mathf.Lerp(.152f, BibHalf, Mathf.InverseLerp(.72f, BibTop, y)) : .152f + (.72f - y) * .9f;
            s.Paint(Ink.Apron, p => p.z < -.02f ? -.05f : BibTop - p.y, Ink.Shirt, Ink.Trousers).Paint(Ink.Shirt, p => Mathf.Abs(p.x) - Half(p.y), Ink.Apron).Paint(Ink.Trousers, p => .60f - p.y, Ink.Shirt).Raise(Ink.Apron, ApronLift);
            // 肩带：贴着胸口绕过肩膀到背后
            var strap = Shape.Tube(Ink.Apron, new[] { new Vector3(BibHalf - .014f, BibTop - .012f, .2f), new Vector3(BibHalf - .010f, .965f, .2f), new Vector3(BibHalf - .006f, 1.03f, .09f), new Vector3(BibHalf - .008f, 1.05f, 0), new Vector3(BibHalf - .014f, .98f, -.2f), new Vector3(.060f, .86f, -.2f) }.Select(q => Torso.Snap(q, .003f)).ToArray(), t => .0135f, 6, 9, .34f, new Vector3(0, .5f, .3f));
            s.Add(strap).Add(strap.Mirrored());
            // 腿和脚平时在桌子下面，只求不缺
            var leg = Shape.Tube(Ink.Apron, new[] { new Vector3(.090f, .535f, -.02f), new Vector3(.108f, .53f, .18f), new Vector3(.120f, .51f, .345f) }, t => .088f * Mathf.Min(1, Mathf.Sqrt(Mathf.Max(0, 1 - t)) * 2) * Mathf.Lerp(1, .82f, t), 8, 4).Paint(Ink.Trousers, p => .53f - p.y);
            leg.Add(Shape.Tube(Ink.Trousers, new[] { new Vector3(.120f, .56f, .30f), new Vector3(.122f, .30f, .33f), new Vector3(.124f, .08f, .32f) }, t => Mathf.Lerp(.062f, .050f, t), 7, 3));
            leg.Add(Shape.Ball(Ink.Paw, new Vector3(.126f, .045f, .365f), new Vector3(.055f, .045f, .085f), 8, 4)); s.Add(leg).Add(leg.Mirrored());
            // 胸前大口袋：前片离开身体，上口敞开，牌从 ChestPocket 锚点插进去
            float Front(float x, float y) => Torso.Hit(new Vector3(x, y, .5f), Vector3.back).z;
            var pocket = Shape.Sheet(Ink.Pocket, 12, 8, false, (u, v) =>
            {
                bool inner = v > .5f; float h = inner ? 2 - v * 2 : v * 2, x = (u * 2 - 1), side = 1 - Mathf.Pow(Mathf.Abs(x), 5);
                float w = PocketHalf * Mathf.Lerp(.86f, 1, Mathf.Pow(h, .6f)), y = Mathf.Lerp(PocketBottom + .016f * Mathf.Abs(x * x * x), PocketTop - .006f * (1 - x * x), h);
                float gap = PocketGap * Mathf.Pow(h, .55f) * side; return new Vector3(x * w, y, Front(x * w, y) + ApronLift + .001f + gap - (inner ? .005f * side : 0));
            });
            pocket.Paint(Ink.Trim, p => p.y - (PocketTop - .020f - .006f * (1 - p.x * p.x / (PocketHalf * PocketHalf)))); s.Add(pocket);
            return s;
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
            s.Add(Loop(Ink.Scarf, (u, v) => Ring(u, v, 1.012f, .100f, .094f, .020f, .031f, 0)));
            s.Add(Loop(Ink.Scarf, (u, v) => Ring(u, v, 1.050f, .092f, .086f, .012f, .025f, 2)));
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
            return Shape.Sheet(ink, 20, 7, true, (u, v) => f(u, v));
        }

        // ---------- 手臂。+Z 指向下一节，+Y 是手背一侧；s 是右 1 左 -1 ----------

        public static Shape BuildUpper()
        {
            // 肩头是圆的，袖子往手肘略收，肘弯处有两道褶
            const float r0 = .060f, r1 = .056f; float L = SeatMetrics.UpperArm;
            return Shape.Sheet(Ink.Shirt, 13, 11, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, z, r;
                if (v < .36f) { float b = v / .36f * Mathf.PI * .5f; z = -Mathf.Cos(b) * r0; r = Mathf.Sin(b) * r0; }
                else if (v > .72f) { float b = (v - .72f) / .28f * Mathf.PI * .5f; z = L + Mathf.Sin(b) * r1; r = Mathf.Cos(b) * r1; }
                else { float k = (v - .36f) / .36f; z = k * L; r = Mathf.Lerp(r0, r1, k) + .003f * Mathf.Sin(k * Mathf.PI); }
                r *= 1 + .035f * Mathf.Sin(z * 95 + Mathf.Sin(a) * 1.6f) * Mathf.InverseLerp(.10f, .22f, z); return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            });
        }
        public static Shape BuildFore()
        {
            float L = SeatMetrics.ForeArm; var s = new Shape();
            // 卷到手肘的袖口
            s.Add(Shape.Sheet(Ink.Shirt, 14, 7, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, wob = 1 + .025f * Mathf.Sin(a * 3 + v * 7); float z, r;
                if (v < .35f) { float k = v / .35f; z = Mathf.Lerp(-.056f, .030f, k); r = Mathf.Sqrt(Mathf.Clamp01(1 - Mathf.Pow(1 - k, 3))) * .058f; }
                else { float b = (v - .35f) / .65f * Mathf.PI * 1.35f; z = .052f - Mathf.Cos(b) * .020f; r = .054f + Mathf.Sin(b) * .013f; } // 翻边
                return new Vector3(Mathf.Cos(a) * r * wob, Mathf.Sin(a) * r * wob, z);
            }));
            float R(float z) => Mathf.Lerp(.049f, .0312f, Mathf.SmoothStep(0, 1, z / L)) + .004f * Mathf.Sin(z / L * Mathf.PI);
            var arm = Shape.Sheet(Ink.Fur, 16, 6, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, z = Mathf.Lerp(.045f, L + .010f, v), r = R(z); return new Vector3(Mathf.Cos(a) * r * 1.04f, Mathf.Sin(a) * r * .96f, z);
            });
            // 毛和手掌的交界：锯齿边，毛比手掌厚一点，像版画里的爪子
            arm.Paint(Ink.Paw, p => p.z - (L - .050f) - Zigzag(p, .015f, 8)).Raise(Ink.Fur, .0030f); s.Add(arm);
            for (int i = 0; i < 3; i++) // 前臂上翘起来的几撮毛，尖朝手
            {
                float a = new[] { 14, 166, 95 }[i] * Mathf.Deg2Rad, z = new[] { .098f, .112f, .084f }[i]; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); float r = R(z) + .003f;
                s.Add(Shape.Tube(Ink.Fur, new[] { o * (r - .014f) + Vector3.forward * (z - .012f), o * (r - .006f) + Vector3.forward * (z + .024f), o * (r + .009f) + Vector3.forward * (z + .056f) }, t => .017f * (1 - t) + .0005f, 6, 3, .7f, o));
            }
            return s;
        }

        /// <summary>手掌：手背饱满有指节，掌心有一块三瓣大肉垫。</summary>
        public static Shape BuildPalm(float s)
        {
            float th = -s; var d = new Sdf()
                .Ball(new Vector3(0, .001f, .000f), new Vector3(.050f, .0205f, .044f), 0)
                .Cone(new Vector3(0, .000f, -.047f), new Vector3(0, .000f, -.012f), .0365f, .036f, .034f, false, new Vector3(1, .86f, 1))
                .Ball(new Vector3(th * .034f, -.008f, -.010f), new Vector3(.022f, .015f, .026f), .016f)
                .Ball(new Vector3(th * -.034f, -.007f, -.016f), new Vector3(.017f, .013f, .026f), .016f);
            for (int i = 0; i < 4; i++) d.Ball(new Vector3((i - 1.5f) * FingerGap, .0035f, FingerRootZ - .006f), new Vector3(.0150f, .0145f, .019f), .010f);
            var m = Shape.Wrap(Ink.Paw, d, 26, new[] { -.079f, -.070f, -.056f, -.043f, -.031f, -.020f, -.010f, -.001f, .008f, .017f, .026f, .034f, .040f, .044f }, true, .55f);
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
            const float bend = .0105f; Vector3 C(float z) => new Vector3(0, -bend * Mathf.Pow(Mathf.Max(0, z) / length, 2), z);
            float R(float z)
            {
                float k = z / length, r = radius * (1 + .15f * Mathf.Exp(-Mathf.Pow((k - .80f) / .26f, 2)) - .05f * Mathf.Exp(-Mathf.Pow((k - .32f) / .18f, 2)));
                float tip = length + radius * .55f, cap = radius * 1.05f; if (z > tip - cap) r *= Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((z - tip + cap) / cap, 2))); if (z < 0) r *= Mathf.Sqrt(Mathf.Max(0, 1 - z * z / (radius * radius))); return r;
            }
            float z0 = -radius, z1 = length + radius * .55f;
            var f = Shape.Sheet(Ink.Paw, 12, 9, true, (u, v) => { float a = u * Mathf.PI * 2, e = v < .5f ? v : 1 - Mathf.Pow(1 - v, 1.35f) * 1.2746f, z = Mathf.Lerp(z0, z1, e), r = R(z); return C(z) + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * .93f, 0); });
            float Pad(Vector3 p) => p.y > C(p.z).y - radius * .15f ? -.01f : radius * .74f - new Vector2(p.x, (p.z - length * .86f) * .80f).magnitude;
            f.Paint(Ink.Pad, Pad).Puff(Ink.Pad, p => .0030f * Mathf.Sqrt(Mathf.Clamp01(Pad(p) / .006f)));
            var b = C(length) + new Vector3(0, radius * .22f, radius * .10f);
            f.Add(Shape.Tube(Ink.Claw, new[] { b, b + new Vector3(0, .0012f, ClawLength * .62f), b + new Vector3(0, -.0040f, ClawLength * 1.18f) }, t => Mathf.Lerp(.0062f, .0010f, t * t), 6, 3, .85f)); return f;
        }

        // ---------- 缓存 ----------
        struct Cached { public Mesh Mesh; public Ink[] Inks; }
        static readonly Dictionary<string, Cached> cache = new Dictionary<string, Cached>();
        /// <summary>同名网格只生成一次。换场景后被清掉的会重新生成。</summary>
        public static Mesh Shared(string key, System.Func<Shape> make, out Ink[] inks)
        {
            if (!cache.TryGetValue(key, out var c) || c.Mesh == null) { c.Mesh = make().ToMesh(key, out c.Inks); cache[key] = c; }
            inks = c.Inks; return c.Mesh;
        }
    }
}
