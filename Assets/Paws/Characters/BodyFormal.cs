using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>正装怎么缝：西服、礼服、晚礼裙、唐装、风衣、飞行夹克。布的边界在 Tailor，这里只管上色、抬高和扣子。</summary>
    public static partial class BodyShapes
    {
        /// <summary>长袖外套的袖口在前臂的哪里，衬衫袖口再往外露出多少。</summary>
        const float SleeveTo = .208f, CuffEnd = .224f;
        static readonly Ink[] OnShirt = { Ink.HatPale };

        /// <summary>身体正面 (x, y) 那一处的表面，往外抬 lift。</summary>
        static Vector3 Front(float x, float y, float lift, out Vector3 n) { var h = Torso.Hit(new Vector3(x, y, .5f), Vector3.back); n = Torso.Normal(h); return h + n * lift; }
        static void Knob(Shape s, Ink ink, float x, float y, float r, float lift, int around = 10)
        {
            var at = Front(x, y, lift, out var n); s.Add(Shape.Ball(ink, Vector3.zero, new Vector3(r, r, r * .55f), around, around > 6 ? 6 : 3).Move(at, Quaternion.LookRotation(n).eulerAngles));
        }

        /// <summary>贴在衣服上的一小条布：袋口、袋盖。中间直，四边圆。</summary>
        static void Flap(Shape s, Ink ink, float x, float y, float halfW, float halfH, float lean, float lift)
        {
            var c = Front(x, y, lift, out _); float Q(float v) => Mathf.Sign(v) * Mathf.Sqrt(Mathf.Abs(v));
            s.Add(Shape.Sheet(ink, 10, 7, true, (u, v) => { int j = Mathf.RoundToInt(v * 7); float a = u * Mathf.PI * 2, k = j == 0 || j == 7 ? 0 : 1, dx = (j <= 1 ? -1 : j >= 6 ? 1 : (j - 1) / 5f * 2 - 1) * halfW; var at = Front(x + dx, y + Q(Mathf.Cos(a)) * halfH * k + dx * lean, lift, out var n); return at + n * (Q(Mathf.Sin(a)) * .0017f * k) - c; }).Move(c));
        }
        /// <summary>顺着身体正面画一条细线，points 里成对写 x 和 y。</summary>
        static void Line(Shape s, Ink ink, float r, float lift, params float[] points)
        {
            var l = new List<Vector3>(); for (int i = 0; i < points.Length; i += 2) l.Add(Front(points[i], points[i + 1], lift, out _)); s.Add(Shape.Tube(ink, l, t => r, 5, (l.Count - 1) * 3, .55f, Vector3.forward));
        }

        /// <summary>唐装的团花：一个圈，里面一颗菱形，贴在布面上。on 给出绕一圈 a 弧度、沿长度 h 的那一处表面，wide 是那里大概多粗，core 是里面的一点。</summary>
        static void Medallion(Shape s, System.Func<float, float, Vector3> on, float a, float h, float wide, Vector3 core)
        {
            var c = on(a, h); var n = Vector3.Cross(on(a + .004f / wide, h) - c, on(a, h + .004f) - c).normalized; if (Vector3.Dot(n, c - core) < 0) n = -n; Vector3 At(float t, float r) => on(a + Mathf.Cos(t) * r / wide, h + Mathf.Sin(t) * r) - c;
            s.Add(Shape.Sheet(Ink.Lapel, 18, 1, true, (u, v) => At(u * Mathf.PI * 2, Mathf.Lerp(.0228f, .0296f, v)), n).Move(c)); s.Add(Shape.Sheet(Ink.Lapel, 4, 1, true, (u, v) => At(u * Mathf.PI * 2, v * .0150f), n).Move(c));
        }
        /// <summary>一截袖子上的团花：一圈五朵，一排一排错开。</summary>
        static void Medallions(Shape s, System.Func<float, float> radius, float from, float to, float x, float y)
        {
            int row = 0; for (float z = from; z <= to; z += .074f, row++) for (int k = 0; k < 5; k++) Medallion(s, (a, h) => new Vector3(Mathf.Cos(a) * radius(h) * x, Mathf.Sin(a) * radius(h) * y, h), (k + (row & 1) * .5f) * Mathf.PI * 2 / 5, z, radius(z), new Vector3(0, 0, z));
        }

        static void Formal(Shape s, string outfit, bool standing)
        {
            if (outfit == "gown") { Gown(s, standing); return; }
            const float over = Tailor.ClothLift; s.Paint(Ink.HatPale, p => Tailor.Cloth(outfit, p), Skin);
            if (outfit == "tang") // 唐装：立领，对襟，一字盘扣，满身团花
            {
                s.Paint(Ink.Apron, p => 1, OnShirt).Paint(Ink.Trousers, p => .600f - p.y, Ink.Apron);
                s.Raise(Ink.Apron, over); Line(s, Ink.Trim, .0036f, over, 0, .952f, 0, .90f, 0, .84f, 0, .78f, 0, .72f, 0, .66f, 0, .632f);
                Vector3 On(float u, float y) { var d = new Vector3(Mathf.Sin(u), 0, Mathf.Cos(u)); var h = Torso.Hit(new Vector3(0, y, 0) + d * .5f, -d); return h + Torso.Normal(h) * (over + .0012f); }
                for (int row = 0; row < 4; row++) for (int k = 0; k < 13; k++) { float u = (k + (row % 2 == 0 ? .5f : 0)) * Mathf.PI * 2 / 13, y = .666f + row * .074f; if (k > 0 || row % 2 == 0) Medallion(s, On, u, y, .165f, new Vector3(0, y, 0)); }
                foreach (float y in new[] { .948f, .894f, .840f, .786f })
                {
                    for (int side = -1; side <= 1; side += 2) { int k = side; float drop = y; s.Add(Shape.Tube(Ink.Trim, Enumerable.Range(0, 5).Select(i => Front(k * (.004f + i * .0115f), drop, over + .0022f, out _)).ToArray(), t => .0042f + .0022f * Mathf.InverseLerp(.72f, .95f, t), 6, 8, .62f, Vector3.forward)); }
                    Knob(s, Ink.Gold, 0, y, .0066f, over + .004f);
                }
                return;
            }
            var cloth = outfit == "pilot" ? Ink.Hide : Ink.Apron; s.Paint(cloth, p => Tailor.Coat(outfit, p), OnShirt).Paint(Ink.Trousers, p => .600f - p.y, cloth);
            if (outfit == "pilot") // 飞行夹克：皮面，拉链，斜插袋，下摆和袖口是针织的，毛领在 Wardrobe
            {
                s.Paint(Ink.Lapel, p => .682f - p.y, cloth).Paint(Ink.Lapel, p => p.z < 0 || p.y > .905f ? -.05f : .0095f - Mathf.Abs(p.x), cloth).Raise(Ink.HatPale, Tailor.ShirtLift).Raise(cloth, over).Raise(Ink.Lapel, over + .0012f);
                Line(s, Ink.Gold, .0030f, over + .0016f, 0, .903f, 0, .85f, 0, .79f, 0, .73f, 0, .668f); Knob(s, Ink.Gold, 0, .897f, .0070f, over + .004f); for (int k = -1; k <= 1; k += 2) Line(s, Ink.Lapel, .0052f, over, k * .086f, .806f, k * .098f, .774f, k * .108f, .742f); return;
            }
            // 西服、礼服、风衣：前襟敞开一个 V，两边翻领，里面白衬衫
            s.Paint(Ink.Lapel, p => Tailor.Lapel(outfit, p), cloth);
            if (outfit == "trench") // 双排扣，一条腰带，右肩一块挡雨的披片
            {
                s.Paint(Ink.Pocket, p => p.z < 0 ? p.y - .872f + .012f * Mathf.Cos(p.x * 30) : Mathf.Min(p.x - .062f, p.y - .880f - (p.x - .10f) * .30f), cloth).Paint(Ink.Shirt, p => Tailor.Belt(p, .756f, .0150f), cloth, Ink.Lapel);
                s.Raise(Ink.HatPale, Tailor.ShirtLift).Raise(cloth, over).Raise(Ink.Pocket, over + .0022f).Raise(Ink.Lapel, over + .0030f).Paint(Ink.Trousers, p => 1, Ink.Shirt).Raise(Ink.Trousers, over + .0012f); Line(s, Ink.Lapel, .0014f, over, .004f, .872f, .046f, .858f, .074f, .838f, .074f, .800f, .074f, .770f); Line(s, Ink.Lapel, .0014f, over, .074f, .738f, .074f, .69f, .074f, .62f);
                foreach (float y in new[] { .848f, .800f }) foreach (float x in new[] { -.050f, .050f }) Knob(s, Ink.Frame, x, y, .0082f, over + .002f);
                var at = Front(0, .756f, over + .0065f, out var n); s.Add(Wardrobe.Hoop(Ink.Gold, .0175f, .0165f, .0026f, 16).Move(at, Quaternion.LookRotation(n).eulerAngles)); s.Add(Shape.Tube(Ink.Gold, new[] { at + new Vector3(0, .014f, .001f), at + new Vector3(0, 0, .002f), at + new Vector3(0, -.014f, .001f) }, t => .0020f, 5, 4)); return;
            }
            bool tux = outfit == "tux"; float px = -.088f, py = .892f; s.Raise(Ink.HatPale, Tailor.ShirtLift).Raise(cloth, over).Raise(Ink.Lapel, over + .0030f); Flap(s, Ink.Lapel, px, py, .0245f, .0052f, -.10f, over + .0010f);
            if (tux) // 前胸一道道压褶，两边塞在翻领下面
            {
                const int folds = 16; s.Add(Shape.Sheet(Ink.HatPale, folds * 3, 9, false, (u, v) => { float x = (u * 2 - 1) * .056f, y = Mathf.Lerp(.742f, .972f, v), k = u * folds, saw = k - Mathf.Floor(k + 1e-4f); var p = Front(x * Mathf.Lerp(.55f, 1, v), y, Tailor.ShirtLift + .0004f + .0024f * saw, out _); return p; }, Vector3.forward));
            }
            else foreach (int k in new[] { -1, 1 }) Flap(s, Ink.Lapel, k * .092f, .728f, .034f, .0090f, k * .06f, over + .0010f);
            Line(s, Ink.Lapel, .0014f, over, tux ? new[] { 0, .742f, .003f, .70f, .008f, .62f } : new[] { 0, .800f, .003f, .74f, .009f, .62f });
            // 口袋巾：三个小尖，从胸袋里冒出来
            for (int i = -1; i <= 1; i++) { var at = Front(px + i * .0100f, py + .0030f, over + .0030f, out var n); float lean = i * -14; s.Add(Shape.Sheet(Ink.HatPale, 8, 3, true, (u, v) => { float a = u * Mathf.PI * 2, k = v <= 0 ? 0 : 1 - v; return new Vector3(Mathf.Cos(a) * .0125f * k, (v - .30f) * (.0310f - Mathf.Abs(lean) * .0003f), Mathf.Sin(a) * .0026f * k); }).Move(at, (Quaternion.LookRotation(n) * Quaternion.Euler(0, 0, lean)).eulerAngles)); }
            if (tux) { foreach (float y in new[] { .930f, .884f, .838f }) Knob(s, Ink.Frame, 0, y, .0050f, Tailor.ShirtLift + .0036f, 8); Knob(s, Ink.Lapel, 0, .733f, .0080f, over + .002f); }
            else { Knob(s, Ink.Frame, 0, .781f, .0076f, over + .002f); Knob(s, Ink.Frame, .002f, .728f, .0076f, over + .002f); }
        }

        /// <summary>晚礼裙：抹胸细肩带，腰上一条缎带，亮片从胸口往下越来越稀，裙摆盖住腿。</summary>
        static void Gown(Shape s, bool standing)
        {
            const float over = Tailor.ClothLift; s.Paint(Ink.Apron, Tailor.Gown, Skin).Paint(Ink.Trim, p => p.y < .84f ? -.05f : .0060f - Mathf.Abs(Tailor.GownTop(p) - .0045f - p.y), Ink.Apron).Paint(Ink.Trim, p => .0125f - Mathf.Abs(p.y - .792f + .010f * Mathf.Max(0, p.z) * 6), Ink.Apron);
            s.Raise(Ink.Apron, over).Raise(Ink.Trim, over + .0020f); uint h = 7;
            for (int i = 0; i < 150; i++)
            {
                float a = i * 2.39996f, t = (i + .5f) / 150, y = Mathf.Lerp(.905f, .640f, Mathf.Pow(t, .80f)); h = h * 1664525 + 1013904223; y += ((h >> 16 & 255) / 255f - .5f) * .012f; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var at = Torso.Hit(new Vector3(0, y, 0) + d * .5f, -d);
                if (Tailor.GownTop(at) - at.y < .014f || Mathf.Abs(at.y - .782f) < .024f) continue; var n = Torso.Normal(at); float r = .0024f + .0014f * (h >> 24) / 255f; s.Add(Shape.Ball(i % 3 == 0 ? Ink.Gold : Ink.Pearl, Vector3.zero, new Vector3(r, r, r * .5f), 5, 3).Move(at + n * (over + .0008f), Quaternion.LookRotation(n).eulerAngles));
            }
            if (!standing) s.Add(Shape.Tube(Ink.Apron, new[] { new Vector3(0, .530f, -.06f), new Vector3(0, .535f, .16f), new Vector3(0, .520f, .36f), new Vector3(0, .33f, .405f), new Vector3(0, .10f, .400f) }, t => Mathf.Lerp(.175f, .205f, t) * Mathf.Sqrt(Mathf.Clamp01(t * 8 + .1f)) * (1 + .02f * Mathf.Sin(t * 30)), 16, 16, .50f, new Vector3(0, .7f, .7f)));
        }

        /// <summary>一直到手腕的袖子，袖口里露一小截衬衫。</summary>
        static Shape FullFore(BodyPlan body, string outfit)
        {
            var s = Dye(Shape.Sheet(Ink.Shirt, 15, 12, true, (u, v) =>
            {
                float a = u * Mathf.PI * 2, z, r;
                if (v < .26f) { float k = v / .26f; z = Mathf.Lerp(-.044f, .030f, k); r = Mathf.Sqrt(Mathf.Clamp01(1 - Mathf.Pow(1 - k, 3))) * .0505f; }
                else if (v < .92f) { float k = (v - .26f) / .66f; z = Mathf.Lerp(.030f, SleeveTo, k); r = Mathf.Lerp(.0508f, .0438f, k) * (1 + .030f * Mathf.Sin(z * 92 + Mathf.Sin(a) * 1.5f) * (1 - k)); }
                else { float k = (v - .92f) / .08f; z = SleeveTo - .012f * k; r = .0438f - .0050f * Mathf.Sqrt(k); }
                return new Vector3(Mathf.Cos(a) * r * 1.02f, Mathf.Sin(a) * r * .98f, z);
            }), outfit, UpperLong);
            Shape Ring(Ink ink, float from, float to, float r, float ribs = 0) => Shape.Sheet(ink, ribs > 0 ? 30 : 15, 4, true, (u, v) => { int j = Mathf.RoundToInt(v * 4); float a = u * Mathf.PI * 2, z = j == 0 ? from : j == 1 ? from + .001f : j == 2 ? to - .002f : j == 3 ? to : to - .010f, k = (j == 0 ? .92f : j == 3 ? .965f : j == 4 ? .90f : 1) * r * (1 + ribs * Mathf.Sin(a * 15)); return new Vector3(Mathf.Cos(a) * k * 1.02f, Mathf.Sin(a) * k * .98f, z - (from + to) / 2); }).Move(new Vector3(0, 0, (from + to) / 2));
            switch (outfit)
            {
                case "tang": Medallions(s, z => Mathf.Lerp(.0508f, .0438f, (z - .030f) / (SleeveTo - .030f)) + .0022f, .060f, SleeveTo - .055f, 1.02f, .98f); s.Add(Ring(Ink.HatPale, SleeveTo - .026f, SleeveTo + .004f, .0462f)); break; // 翻出来的白袖口
                case "pilot": s.Add(Ring(Ink.Lapel, SleeveTo - .004f, CuffEnd, .0418f, .022f)); break;
                case "trench": s.Add(Ring(Ink.Pocket, SleeveTo - .044f, SleeveTo - .028f, .0472f)); s.Add(Ring(Ink.HatPale, SleeveTo - .010f, CuffEnd, .0405f)); break; // 袖口的带子
                default: s.Add(Ring(Ink.HatPale, SleeveTo - .010f, CuffEnd, .0405f)); for (int i = 0; i < 2; i++) s.Add(Shape.Ball(Ink.Frame, new Vector3(-.018f, -.0405f, SleeveTo - .014f - i * .013f), Vector3.one * .0042f, 8, 5)); break;
            }
            return s.Add(BareFore(body, false, .200f));
        }
        const float UpperLong = Shared.SeatMetrics.UpperArm;
    }
}
