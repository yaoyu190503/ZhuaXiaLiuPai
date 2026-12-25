using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Core;

namespace Paws.Characters
{
    /// <summary>
    /// 帽子、耳环、眼镜和脖子上戴的。编号和名字在 Core 的 LookCatalog，这里只管长什么样、戴在哪。
    /// 位置全从头的形状量出来，二十只动物共用一套，不为哪一只写特例。
    /// </summary>
    static class Wardrobe
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// <summary>帽圈半径。帽子都按它做，戴的时候再按头的大小缩放。</summary>
        const float Ring = .080f;

        // ---------- 做形状的小工具 ----------
        /// <summary>绕竖轴转一圈。profile 里成对写半径和高度，从上到下。</summary>
        static Shape Lathe(Ink ink, int around, params float[] profile)
        {
            int n = profile.Length / 2; float mid = (profile[1] + profile[n * 2 - 1]) / 2;
            return Shape.Sheet(ink, around, n - 1, true, (u, v) => { int j = Mathf.RoundToInt(v * (n - 1)); float a = u * Mathf.PI * 2, r = profile[j * 2]; return V(Mathf.Sin(a) * r, profile[j * 2 + 1] - mid, Mathf.Cos(a) * r); }).Move(V(0, mid, 0));
        }
        /// <summary>一个圈，圈面朝 +Z。</summary>
        internal static Shape Hoop(Ink ink, float rx, float ry, float thick, int around = 22) => Shape.Sheet(ink, around, 6, true, (u, v) =>
        {
            float a = u * Mathf.PI * 2, b = v * Mathf.PI * 2; var d = V(Mathf.Cos(a), Mathf.Sin(a), 0); return V(d.x * rx, d.y * ry, 0) + d * (Mathf.Cos(b) * thick) + V(0, 0, Mathf.Sin(b) * thick);
        });
        static float Angle(Vector3 p) => Mathf.Atan2(p.x, p.z);
        static float S(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        // ---------- 帽子 ----------
        public static Shape Hat(string id)
        {
            var s = new Shape();
            switch (id)
            {
                case "beret": // 软塌塌地往一边歪
                    s.Add(Lathe(Ink.Hat, 24, 0, .050f, .040f, .049f, .080f, .041f, .104f, .024f, .100f, .008f, .084f, -.002f, .076f, -.006f).Deform(p => { float k = S(-.006f, .05f, p.y); return p + V(.020f * k, -.10f * Mathf.Max(0, p.x) * k, -.006f * k); }));
                    s.Add(Lathe(Ink.HatBand, 24, .0775f, .006f, .0815f, .002f, .0815f, -.008f, .0765f, -.012f)); s.Add(Shape.Tube(Ink.Hat, new[] { V(.018f, .044f, -.006f), V(.020f, .058f, -.006f), V(.026f, .066f, -.006f) }, t => .0040f, 6, 4)); break;
                case "fedora": // 侦探那种：帽顶捏一道，帽檐前低后高
                    s.Add(Lathe(Ink.Hat, 28, 0, .086f, .026f, .088f, .052f, .084f, .066f, .066f, .074f, .034f, .0785f, -.004f).Deform(p =>
                    {
                        float up = S(.020f, .080f, p.y), front = S(-.02f, .06f, p.z); p.y -= up * .024f * Mathf.Exp(-p.x * p.x / .00042f) * (.6f + .4f * front); p.x *= 1 - .22f * up * front; p.y -= up * .010f * S(.0f, -.07f, p.z); return p;
                    }));
                    s.Add(Brim(Ink.Hat, .074f, .134f, .0040f, (x, z) => .95f * x * x - .75f * z * Mathf.Abs(z))); s.Add(Lathe(Ink.HatBand, 28, .0772f, .026f, .0800f, .023f, .0815f, .004f, .0790f, -.002f)); break;
                case "chef": // 厨师帽：直筒上面顶一大朵
                    s.Add(Lathe(Ink.HatPale, 40, 0, .122f, .050f, .120f, .088f, .104f, .102f, .082f, .092f, .060f, .076f, .046f, .074f, .040f).Deform(p => { float a = Angle(p), k = S(.04f, .075f, p.y) * S(.125f, .100f, p.y); float r = 1 + .055f * Mathf.Sin(a * 10) * k; return V(p.x * r, p.y + .006f * Mathf.Sin(a * 3 + 1) * k, p.z * r); }));
                    s.Add(Lathe(Ink.HatPale, 28, .074f, .052f, .0785f, .050f, .0800f, -.006f, .0760f, -.010f)); s.Add(Lathe(Ink.Hat, 28, .0785f, .012f, .0818f, .010f, .0818f, -.004f, .0785f, -.007f)); break;
                case "beanie": // 毛线帽：一棱一棱，顶上一个绒球
                    s.Add(Lathe(Ink.Hat, 56, 0, .092f, .024f, .089f, .050f, .076f, .069f, .054f, .079f, .026f, .081f, .000f).Deform(p => { float r = 1 + .028f * Mathf.Sin(Angle(p) * 14) * S(.092f, .07f, p.y); return V(p.x * r, p.y, p.z * r); }));
                    s.Add(Lathe(Ink.HatBand, 56, .080f, .026f, .0875f, .023f, .0905f, .008f, .0885f, -.008f, .080f, -.012f).Deform(p => { float r = 1 + .020f * Mathf.Sin(Angle(p) * 14); return V(p.x * r, p.y, p.z * r); }));
                    s.Add(Shape.Ball(Ink.HatPale, V(0, .106f, 0), Vector3.one * .0225f, 16, 12).Deform(p => { var d = p - V(0, .106f, 0); return V(0, .106f, 0) + d * (1 + .10f * Mathf.Sin(d.x * 420) * Mathf.Sin(d.y * 420) * Mathf.Sin(d.z * 420 + 1)); })); break;
                case "straw": // 草帽
                    s.Add(Lathe(Ink.Straw, 28, 0, .064f, .036f, .062f, .062f, .050f, .073f, .026f, .078f, -.002f)); s.Add(Brim(Ink.Straw, .074f, .158f, .0045f, (x, z) => .25f * (x * x + z * z) - .30f * z * Mathf.Abs(z) + .0035f * Mathf.Sin(Mathf.Atan2(x, z) * 5))); s.Add(Lathe(Ink.Hat, 28, .0755f, .025f, .0795f, .022f, .0808f, .005f, .0785f, .001f)); break;
                case "crown": // 小皇冠：六个尖，尖上一颗珠子
                {
                    const float r = .062f; float Top(float a) { float x = a / (Mathf.PI * 2) * 6; x -= Mathf.Floor(x); return .024f + .030f * Mathf.Pow(Mathf.Abs(x * 2 - 1), 1.3f); }
                    s.Add(Shape.Sheet(Ink.Gold, 48, 5, true, (u, v) => { float a = u * Mathf.PI * 2; int j = Mathf.RoundToInt(v * 5); float y = j == 0 || j == 5 ? 0 : j == 1 || j == 4 ? .012f : Top(a), k = (j < 3 ? r : r - .0045f) * (1 + y * 2.2f); return V(Mathf.Sin(a) * k, y - .012f, Mathf.Cos(a) * k); }).Move(V(0, .012f, 0)));
                    s.Add(Lathe(Ink.Gold, 32, r - .001f, .009f, r + .0035f, .007f, r + .0035f, .000f, r - .001f, -.003f));
                    for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3, k = r * (1 + .054f * 2.2f); s.Add(Shape.Ball(Ink.Gold, V(Mathf.Sin(a) * k, .058f, Mathf.Cos(a) * k), Vector3.one * .0062f, 9, 6)); a += Mathf.PI / 6; s.Add(Shape.Ball(Ink.Hat, V(Mathf.Sin(a) * (r + .004f), .014f, Mathf.Cos(a) * (r + .004f)), Vector3.one * .0058f, 9, 6)); }
                    break;
                }
                case "tophat": // 高礼帽：直筒，腰收一点点，两侧帽檐往上卷
                    s.Add(Lathe(Ink.Hat, 32, 0, .102f, .070f, .1015f, .0795f, .099f, .0808f, .092f, .0765f, .062f, .0750f, .034f, .0785f, -.004f)); s.Add(Brim(Ink.Hat, .074f, .122f, .0048f, (x, z) => 1.25f * x * x - .35f * z * z)); s.Add(Lathe(Ink.HatBand, 32, .0750f, .034f, .0785f, .031f, .0812f, .004f, .0790f, -.002f)); break;
                case "bow": s.Add(Bow(Ink.Hat, Ink.HatBand, 1.15f)).Move(V(0, .020f, 0)); break;
                case "flower": // 一朵小花，别在耳朵边
                    for (int i = 0; i < 6; i++) s.Add(Shape.Ball(Ink.Hat, V(0, .026f, 0), V(.0165f, .0185f, .0062f), 10, 7).Move(Vector3.zero, new Vector3(12, 0, i * 60))); // 花瓣
                    s.Add(Shape.Ball(Ink.Gold, V(0, 0, .006f), V(.0135f, .0135f, .0095f), 10, 7)); s.Move(V(0, .012f, 0), new Vector3(-90, 0, 0)); break;
            }
            return s;
        }
        /// <summary>帽檐：从 r0 到 r1 的一圈薄片，bend 给出每一处抬高多少（传进来的是占外圈的几成）。</summary>
        static Shape Brim(Ink ink, float r0, float r1, float thick, Func<float, float, float> bend) => Shape.Sheet(ink, 36, 7, true, (u, v) =>
        {
            float a = u * Mathf.PI * 2, b = v * Mathf.PI * 2, c = Mathf.Cos(b), k = (Mathf.Sign(c) * Mathf.Sqrt(Mathf.Abs(c)) + 1) / 2, r = Mathf.Lerp(r1, r0, k); return V(Mathf.Sin(a) * r, Mathf.Sin(b) * thick * .5f, Mathf.Cos(a) * r);
        }).Deform(p => { float w = Mathf.InverseLerp(r0, r1, new Vector2(p.x, p.z).magnitude); return p + Vector3.up * (.020f * w * bend(p.x / r1, p.z / r1)); });
        /// <summary>蝴蝶结，平放在 XY 面上，朝 +Z。</summary>
        static Shape Bow(Ink main, Ink knot, float k)
        {
            var wing = Shape.Tube(main, new[] { V(0, 0, 0), V(.016f, .002f, .002f), V(.034f, .004f, .001f), V(.047f, .003f, -.002f) }, t => .024f * Mathf.Sqrt(Mathf.Clamp01(t * 1.5f + .10f)) * Mathf.Min(1, Mathf.Sqrt(Mathf.Max(0, 1 - t)) * 2.2f), 12, 9, .46f, Vector3.forward).Deform(p => p + V(0, 0, .0022f * Mathf.Sin(p.y * 260) * S(0, .02f, Mathf.Abs(p.x))));
            var s = new Shape().Add(wing).Add(wing.Mirrored()); s.Add(Shape.Ball(knot, V(0, 0, .002f), V(.0105f, .0125f, .0100f), 10, 7)); return s.Move(Matrix4x4.Scale(Vector3.one * k));
        }

        /// <summary>帽子戴在哪：贴着头顶那一圈，前后跟着头的坡度。蝴蝶结和小花别在耳朵前面。</summary>
        public static Matrix4x4 HatPlace(string id, HeadModel h)
        {
            var f = h.Field; float hair = h.Plan.Coat.Under * .6f + (h.Plan.Coat.Kind == CoatKind.Long ? .003f : 0) + h.Plan.HatLift; var top = h.Plan.HatOver?.Invoke();
            Vector3 Down(float x, float z) { var o = V(x, .5f, z); var p = f.Hit(o, Vector3.down); if (top != null) { var q = top.Hit(o, Vector3.down); if (Mathf.Abs(q.x - x) < .002f && Mathf.Abs(q.z - z) < .002f && q.y > p.y) p = q; } return p; }
            if (id == "bow" || id == "flower")
            {
                float x = id == "bow" ? h.Plan.Skull.Size.x * .30f : -h.Plan.Skull.Size.x * .46f, z = id == "bow" ? .030f : .046f; var p = Down(x, z); var n = (Down(x, z + .012f) - Down(x, z - .012f)).normalized; var m = (Down(x + .012f, z) - Down(x - .012f, z)).normalized; var up = Vector3.Cross(n, m).normalized; if (up.y < 0) up = -up;
                if (id == "bow") return Matrix4x4.TRS(p + up * (hair * .7f + h.Plan.HatLift), Quaternion.LookRotation(Vector3.Cross(Vector3.Cross(up, Vector3.forward), up), up) * Quaternion.Euler(-14, 0, -6), Vector3.one); return Matrix4x4.TRS(p + up * hair, Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, up), up) * Quaternion.Euler(16, 0, 0), Vector3.one);
            }
            float r = Mathf.Clamp(h.Plan.Skull.Size.x * .60f, .068f, .094f) * (top != null ? 1.16f : 1), z0 = h.Plan.Skull.At.z + .004f, y = 0; const int n0 = 10; for (int i = 0; i < n0; i++) { float a = i * Mathf.PI * 2 / n0; y += Down(Mathf.Sin(a) * r * .92f, z0 + Mathf.Cos(a) * r * .92f).y / n0; }
            if (id == "straw" || id == "fedora" || id == "tophat") for (int i = 0; i < 48; i++) { float a = i % 16 * Mathf.PI / 8, k = r * (1.1f + i / 16 * (id == "tophat" ? .18f : .3f)); y = Mathf.Max(y, Down(Mathf.Sin(a) * k, z0 + Mathf.Cos(a) * k).y + (id == "straw" ? .004f : 0)); } // 宽帽檐要架在鼓起来的眼睛上面，不能切过去
            float slope = Mathf.Atan2(Down(0, z0 - r * .9f).y - Down(0, z0 + r * .9f).y, r * 1.8f) * Mathf.Rad2Deg; var lean = id == "beret" ? new Vector3(0, 0, -9) : id == "fedora" ? new Vector3(3, 0, -5) : id == "crown" ? new Vector3(-3, 0, 6) : id == "straw" ? new Vector3(3, 0, 3) : id == "tophat" ? new Vector3(-2, 0, -4) : Vector3.zero;
            return Matrix4x4.TRS(V(0, y + hair, z0), Quaternion.Euler(Mathf.Clamp(slope, -14, 14) + lean.x, 0, lean.z), Vector3.one * (r / Ring));
        }

        // ---------- 耳环 ----------
        /// <summary>挂点在原点，往下垂。</summary>
        public static Shape Earring(string id)
        {
            var s = new Shape();
            switch (id)
            {
                case "hoop": s.Add(Hoop(Ink.Gold, .0150f, .0150f, .0021f)).Move(V(0, -.0140f, 0)); break;
                case "pearl": s.Add(Shape.Ball(Ink.Gold, V(0, -.002f, 0), Vector3.one * .0040f, 8, 5)).Add(Shape.Ball(Ink.Pearl, V(0, -.0130f, 0), Vector3.one * .0092f, 14, 9)); break;
                case "star":
                {
                    s.Add(Shape.Tube(Ink.Gold, new[] { V(0, .001f, 0), V(0, -.006f, 0), V(0, -.014f, 0) }, t => .0011f, 5, 3, 1, Vector3.forward)); var star = Shape.Sheet(Ink.Gold, 10, 2, true, (u, v) => { float a = u * Mathf.PI * 2 + Mathf.PI / 2, r = Mathf.RoundToInt(u * 10) % 2 == 0 ? .0130f : .0058f; return v == .5f ? V(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0) : V(0, 0, v < .5f ? .0042f : -.0042f); });
                    s.Add(star.Move(V(0, -.0250f, 0))); break;
                }
                case "bell": s.Add(Hoop(Ink.Gold, .0040f, .0040f, .0011f, 12).Move(V(0, -.003f, 0))).Add(Bell(.0105f).Move(V(0, -.0165f, 0))); break;
            }
            return s;
        }
        static Shape Bell(float r)
        {
            var s = Shape.Ball(Ink.Gold, Vector3.zero, Vector3.one * r, 14, 10); s.Add(Hoop(Ink.Gold, r * 1.02f, r * 1.02f, r * .09f, 18).Move(Vector3.zero, new Vector3(90, 0, 0)));
            return s.Add(Shape.Tube(Ink.Mouth, new[] { V(-r * .62f, -r * .42f, r * .70f), V(0, -r * .52f, r * .90f), V(r * .62f, -r * .42f, r * .70f) }, t => r * .09f, 5, 6)).Add(Shape.Ball(Ink.Mouth, V(0, -r * .52f, r * .86f), Vector3.one * r * .20f, 8, 5));
        }
        /// <summary>耳环挂在哪：耳朵外侧靠下的边上；没有外耳的挂在头两侧。side 是 1 右 -1 左。</summary>
        public static Vector3 EarringPlace(HeadModel h, int side)
        {
            var e = side > 0 ? h.Plan.Ear : h.Plan.EarLeft ?? h.Plan.Ear; float hair = h.Plan.Coat.Under * .7f;
            if (e == null) { var q = h.Field.Hit(V(.6f, -.046f, .012f), Vector3.left); q += h.Field.Normal(q) * (hair + .004f + h.Plan.HatLift * .5f); q.x *= side; return q; }
            bool hangs = Vector3.Dot(Quaternion.Euler(e.Euler) * Vector3.up, Vector3.up) < .3f; // 横着长的耳朵（羊）挂在耳朵下沿，竖着的挂在外沿
            var p = e.At + Quaternion.Euler(e.Euler) * V(e.Width * (hangs ? .80f : .86f) + hair * .3f, e.Height * (hangs ? .42f : .24f), .002f); p.x *= side; return p;
        }

        // ---------- 眼镜。跟着眼睛的位置和大小做，所以每只动物各做各的 ----------
        public static Shape Glasses(string id, HeadModel h)
        {
            var s = new Shape(); var e = h.Plan.Eye; float R = e.R, hair = h.Plan.Coat.Under * .6f; bool shades = id == "shades"; float rx = R * (shades ? 1.42f : 1.30f) * Mathf.Max(1, e.Wide), ry = R * (shades ? 1.16f : 1.30f) * e.Tall; rx = Mathf.Min(rx, e.At.x - .008f); float turn = Mathf.Min(e.Yaw, 20) + 4;
            (Vector3 c, Quaternion q) Lens(int side) { var q = Quaternion.Euler(4, turn * side, 0); var hit = h.Field.Hit(V(e.At.x * side, e.At.y, .6f), Vector3.back); return (hit + Vector3.back * R * e.Sink + Quaternion.Euler(0, e.Yaw * side, 0) * Vector3.forward * (R * 1.17f + .004f), q); }
            Ink wire = id == "round" ? Ink.Frame : id == "monocle" ? Ink.Gold : Ink.Frame; float thick = shades ? .0040f : .0030f;
            for (int side = -1; side <= 1; side += 2)
            {
                if (id == "monocle" && side < 0) continue; var (c, q) = Lens(side); var ring = Hoop(wire, rx, ry, thick, 26); if (shades) ring.Deform(Square); s.Add(ring.Move(c, q.eulerAngles));
                if (shades) s.Add(Shape.Ball(Ink.Lens, Vector3.zero, V(rx, ry, .0042f), 26, 8).Deform(Square).Move(c, q.eulerAngles));
                if (id == "monocle") // 细链子绕过脸颊
                {
                    var a = c + q * V(rx * .86f, -ry * .52f, 0); var b = h.Field.Hit(V(.6f, a.y - .050f, -.010f), Vector3.left) + V(hair + .003f, 0, 0); var pts = new Vector3[7]; for (int i = 0; i < 7; i++) { float t = i / 6f; var g = Vector3.Lerp(a, b, t) + Vector3.down * (.020f * 4 * t * (1 - t)); if (i > 0 && h.Field.At(g) < hair + .004f) g = h.Field.Snap(g, hair + .004f); pts[i] = g; } s.Add(Shape.Tube(Ink.Gold, pts, t => .0014f, 5, 18)); continue;
                }
                var hinge = c + q * V(rx * side * 1.02f, ry * .30f, -.001f); var ear = h.Field.Hit(V(.6f * side, hinge.y + .010f, -.030f), Vector3.left * side) + V((hair + .004f) * side, 0, 0); var mid = h.Field.Snap(Vector3.Lerp(hinge, ear, .5f), hair + .003f); if (Mathf.Abs(mid.x) < Mathf.Abs(hinge.x)) mid.x = hinge.x;
                s.Add(Shape.Tube(wire, new[] { hinge, mid, ear }, t => thick * .80f, 6, 8));
            }
            if (id != "monocle") { var (c, q) = Lens(1); var a = c + q * V(-rx * 1.02f, ry * .22f, 0); var top = h.Field.Hit(V(0, a.y, .6f), Vector3.back); float z = Mathf.Max(top.z + hair + .004f, a.z); s.Add(Shape.Tube(wire, new[] { a, V(a.x * .45f, a.y + .005f, Mathf.Lerp(a.z, z, .8f)), V(-a.x * .45f, a.y + .005f, Mathf.Lerp(a.z, z, .8f)), V(-a.x, a.y, a.z) }, t => thick * .95f, 6, 9, 1, Vector3.forward)); }
            return s;
            Vector3 Square(Vector3 p) { float x = p.x / rx, y = p.y / ry; return V(p.x * (1 + .10f * y * y * (y < 0 ? .3f : 1)), p.y * (1 + .16f * x * x * (y > 0 ? 1 : .2f)), p.z); } // 上宽下窄的方框
        }

        // ---------- 脖子。座位坐标，和围巾一样 ----------
        public static Shape Neck(string id, Neckline line = Neckline.None)
        {
            if (id == "scarf") return BodyShapes.BuildScarf(); var s = new Shape(); var T = BodyShapes.Torso; float Front(float y) => T.Hit(V(0, y, .5f), Vector3.back).z; bool shirt = line is Neckline.Shirt or Neckline.Linen or Neckline.Tucked;
            Shape Band(Ink ink, float y, float rx, float rz, float thick, float tall, float dip) => Shape.Sheet(ink, 26, 6, true, (u, v) => { float a = u * Mathf.PI * 2, b = v * Mathf.PI * 2; var d = V(Mathf.Sin(a), 0, Mathf.Cos(a)); return V(d.x * rx, -dip * d.z, d.z * rz) + d * (Mathf.Cos(b) * thick) + Vector3.up * (Mathf.Sin(b) * tall); }).Move(V(0, y, 0));
            if (shirt || line == Neckline.None && id is "bowtie" or "tie") // 衬衫领子：一圈立领，前面两片尖角
            {
                var white = line is Neckline.Linen or Neckline.Tucked ? Ink.HatPale : Ink.Shirt;
                s.Add(Band(white, 1.020f, .090f, .084f, .010f, .020f, .016f)); var tip = Shape.Sheet(white, 8, 4, true, (u, v) => { float a = u * Mathf.PI * 2, k = 1 - v; return V(Mathf.Cos(a) * .024f * k + .010f * v, -.050f * v, Mathf.Sin(a) * .006f * (.4f + .6f * k)); }).Move(V(.036f, 1.016f, .098f), new Vector3(16, 10, 14)); s.Add(tip).Add(tip.Mirrored());
            }
            else if (line == Neckline.Stand) { s.Add(Band(Ink.Apron, 1.026f, .094f, .088f, .0080f, .026f, .014f)); s.Add(Band(Ink.Trim, 1.051f, .094f, .088f, .0094f, .0044f, .014f)); s.Add(Shape.Ball(Ink.Gold, V(0, 1.010f, .100f), V(.0066f, .0066f, .0050f), 10, 6)); }
            else if (line == Neckline.Wool) // 一圈羊毛领，前面两片大尖角
            {
                float Fluff(float a, float b) => 1 + .075f * Mathf.Sin(a * 19 + Mathf.Sin(b * 2) * 1.4f) * Mathf.Cos(b * 5 + a * 3) + .045f * Mathf.Sin(a * 31 + b * 3);
                s.Add(Shape.Sheet(Ink.HatPale, 84, 14, true, (u, v) => { float a = u * Mathf.PI * 2, b = v * Mathf.PI * 2, k = Fluff(a, b); var d = V(Mathf.Sin(a), 0, Mathf.Cos(a)); return V(d.x * .108f, -.030f * d.z, d.z * .094f) + d * (Mathf.Cos(b) * .0250f * k) + Vector3.up * (Mathf.Sin(b) * .0330f * k); }).Move(V(0, 1.016f, 0)));
                var flap = Shape.Sheet(Ink.HatPale, 26, 16, true, (u, v) => { float a = u * Mathf.PI * 2, w = Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Clamp01(v))) * Mathf.Lerp(1, .55f, v) * Fluff(a, v * 5); return V(Mathf.Cos(a) * .040f * w - .016f * v, -.112f * (v - .5f), Mathf.Sin(a) * .0150f * w); }).Move(V(.062f, .962f, Front(.950f) + .006f), new Vector3(24, 16, 12)); s.Add(flap).Add(flap.Mirrored());
            }
            switch (id)
            {
                case "bowtie": s.Add(Bow(Ink.Scarf, Ink.ScarfDark, 1.05f).Move(V(0, .990f, Front(.985f) + .028f), new Vector3(8, 0, 0))); break;
                case "tie":
                {
                    s.Add(Shape.Ball(Ink.Scarf, V(0, .988f, Front(.985f) + .020f), V(.0165f, .0150f, .0110f), 10, 7)); const float y0 = .982f; float y1 = line is Neckline.Tucked or Neckline.Wool ? .884f : .822f; Vector3 P(float t) { float y = Mathf.Lerp(y0, y1, t); return V(0, y, Front(y) + Mathf.Lerp(.016f, .012f, t)); } var c = P(.5f);
                    float W(float t) => t < .86f ? Mathf.Lerp(.0105f, .0270f, t / .86f) : Mathf.Lerp(.0270f, .0015f, (t - .86f) / .14f); float[] at = { 0, .001f, .2f, .4f, .6f, .8f, .86f, .90f, .95f, .999f, 1 };
                    var blade = Shape.Sheet(Ink.Scarf, 8, 10, true, (u, v) => { int j = Mathf.RoundToInt(v * 10); float t = at[j], a = u * Mathf.PI * 2, k = j == 0 || j == 10 ? 0 : 1; return P(t) - c + V(Mathf.Cos(a) * W(t) * k, 0, Mathf.Sin(a) * .0045f * k); }).Move(c);
                    s.Add(blade.Paint(Ink.ScarfDark, p => { float x = (p.y + p.x * .8f) / .040f; x -= Mathf.Floor(x); return .13f - Mathf.Abs(x - .5f); })); break;
                }
                case "pearls": // 一串珍珠，中间垂一颗大的
                    for (int i = 0; i < 26; i++) { float a = i * Mathf.PI * 2 / 26; var d = V(Mathf.Sin(a), 0, Mathf.Cos(a)); var p = T.Hit(V(0, 1.048f - .058f * Mathf.Pow(Mathf.Max(0, d.z), 1.4f), 0) + d * .4f, -d); s.Add(Shape.Ball(Ink.Pearl, p + T.Normal(p) * (shirt || line != Neckline.None ? .016f : .006f), Vector3.one * (i == 0 ? .0100f : .0076f), 9, 6)); }
                    { var p = T.Hit(V(0, .968f, .4f), Vector3.back); s.Add(Shape.Ball(Ink.Gold, p + V(0, 0, line != Neckline.None ? .017f : .007f), V(.0085f, .0115f, .0060f), 10, 6)); } break;
                case "collar": s.Add(Band(Ink.Scarf, shirt || line == Neckline.Stand ? 1.052f : 1.034f, .083f, .078f, .0065f, .0110f, .012f)); s.Add(Bell(.0165f).Move(V(0, 1.004f, .099f))); break;
            }
            return s;
        }
    }
}
