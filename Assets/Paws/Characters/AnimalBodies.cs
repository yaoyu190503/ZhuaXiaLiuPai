using System;
using System.Collections.Generic;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>
    /// 一只动物脖子以下的样子：肚皮、后背、胳膊、手的花纹。体型和手长大家都一样，只有颜色和毛不同。
    /// 躯干的花纹用座位坐标；胳膊的花纹用（离肩膀多远，绕到哪一侧），上臂和前臂用同一套数，花纹过手肘也连得上。
    /// </summary>
    public sealed class BodyPlan
    {
        public readonly List<KeyValuePair<Ink, Func<Vector3, float>>> Torso = new List<KeyValuePair<Ink, Func<Vector3, float>>>();
        /// <summary>s 从肩膀 0 到手腕 .53（米）；a 是绕胳膊的角度，上面（手背那侧）是 90 度。</summary>
        public readonly List<KeyValuePair<Ink, Func<float, float, float>>> Arm = new List<KeyValuePair<Ink, Func<float, float, float>>>();
        /// <summary>手套从手腕往上长到哪（米），超过一条胳膊就是整条都是手的颜色；Zig 是毛边的锯齿有多深。</summary>
        public float Glove = .050f, Zig = .015f;
        /// <summary>手指的颜色，和手掌不一样就像穿了袜子；从手掌的哪里开始换。</summary>
        public Ink Toe = Ink.Paw; public float ToeFrom = .012f;
        public string ClawHex = "#EFE2C6";
        /// <summary>背上长刺；身上是一团团小卷。</summary>
        public bool Spines, Wool;

        public BodyPlan Mark(Ink ink, Func<Vector3, float> f) { Torso.Add(new KeyValuePair<Ink, Func<Vector3, float>>(ink, f)); return this; }
        public BodyPlan OnArm(Ink ink, Func<float, float, float> f) { Arm.Add(new KeyValuePair<Ink, Func<float, float, float>>(ink, f)); return this; }
    }

    /// <summary>二十只动物的身体花纹。和脸上的花纹（AnimalFaces）是一套：脸颊白的胸口也白，脸上有条纹的胳膊上也有。</summary>
    public static class AnimalBodies
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static float Egg(Vector3 p, Vector3 c, Vector3 r) { var q = p - c; return (1 - V(q.x / r.x, q.y / r.y, q.z / r.z).magnitude) * Mathf.Min(r.x, r.y, r.z); }
        static float Any(params float[] f) => Mathf.Max(f);
        /// <summary>浅色的胸口和肚皮：从脖子一路到腰，边上有点起伏。</summary>
        static float Front(Vector3 p, float w, float wob = .008f) => p.z < .005f ? -.05f : w * (.80f + .32f * Mathf.InverseLerp(1.0f, .72f, p.y)) + wob * Mathf.Sin(p.y * 90) - Mathf.Abs(p.x);
        /// <summary>胳膊朝里的一侧。</summary>
        static float Inner(float a, float wide = .35f) => (-Mathf.Sin(a) - 1 + wide) * .05f;
        /// <summary>绕胳膊的一道纹，朝外的一侧宽，绕到里侧变尖。</summary>
        static float Ring(float s, float a, float at, float w, float taper = 1) => w * Mathf.Lerp(1, .42f + .58f * Mathf.Sin(a), taper) - Mathf.Abs(s - at - .006f * Mathf.Sin(a * 2));
        /// <summary>后背和两侧的横纹，往前变尖。</summary>
        static float Bars(Vector3 p, float[] ys, float w) { float best = -.05f, k = Mathf.InverseLerp(.085f, -.06f, p.z); if (k <= 0) return best; foreach (float y in ys) best = Mathf.Max(best, w * k - Mathf.Abs(p.y - y + .016f * Mathf.Cos(p.x * 22))); return best; }
        /// <summary>撒点：把表面分成格子，每格一个大小不一的点。u、v 是米。</summary>
        internal static float Spots(float u, float v, float cell, float r, float chance = 1)
        {
            int X = Mathf.FloorToInt(u / cell), Y = Mathf.FloorToInt(v / cell); float best = -.05f;
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
            {
                uint h = (uint)((X + x) * 73856093 ^ (Y + y) * 19349663); h ^= h >> 13; h *= 1274126177; h ^= h >> 16; if ((h & 255) / 255f > chance) continue; float du = u - (X + x + .25f + .5f * (h >> 8 & 255) / 255f) * cell, dv = v - (Y + y + .25f + .5f * (h >> 16 & 255) / 255f) * cell;
                best = Mathf.Max(best, r * (.7f + .5f * (h >> 24) / 255f) - Mathf.Sqrt(du * du * .8f + dv * dv * 1.2f));
            }
            return best;
        }
        /// <summary>躯干绕一圈的距离，米，正前方是 0。</summary>
        internal static float Around(Vector3 p) => Mathf.Atan2(p.x, p.z) * .165f;

        static readonly Dictionary<string, BodyPlan> made = new Dictionary<string, BodyPlan>();
        public static BodyPlan For(string id) { lock (made) { if (!made.TryGetValue(id, out var b)) made[id] = b = Make(id); return b; } }

        static BodyPlan Make(string id)
        {
            var b = new BodyPlan();
            switch (id)
            {
                case "otter": // 喉咙到肚皮一整片奶油色，手深一号
                    b.Glove = .070f; return b.Mark(Ink.Light, p => Front(p, .098f)).OnArm(Ink.Light, (s, a) => Mathf.Min(Inner(a, .30f), .30f - s));
                case "fox": // 白围兜，黑长手套
                    b.Glove = .165f; b.Zig = .024f; return b.Mark(Ink.Light, p => Mathf.Min(Front(p, .112f, .012f), .06f + p.y - .70f));
                case "raccoon": // 灰身子，背上一道深色，胳膊上两圈环，黑手
                    b.Glove = .060f; b.ClawHex = "#CFC4B2"; return b.Mark(Ink.Light, p => Front(p, .088f)).Mark(Ink.Accent, p => p.z > 0 ? -.05f : .050f - Mathf.Abs(p.x) + .010f * Mathf.Sin(p.y * 70)).OnArm(Ink.Accent, (s, a) => Any(Ring(s, a, .175f, .017f, .5f), Ring(s, a, .345f, .019f, .5f)));
                case "cat": // 虎斑：背上和胳膊一道道，白肚皮，手指像穿了白袜子
                    b.Toe = Ink.Light; b.ToeFrom = -.006f; return b.Mark(Ink.Light, p => Front(p, .082f)).Mark(Ink.Accent, p => Any(Bars(p, new[] { .985f, .935f, .885f, .835f, .785f, .735f, .685f }, .0125f), p.z > 0 ? -.05f : .012f - Mathf.Abs(p.x)))
                        .OnArm(Ink.Accent, (s, a) => Any(Ring(s, a, .085f, .010f), Ring(s, a, .135f, .011f), Ring(s, a, .185f, .011f), Ring(s, a, .330f, .011f), Ring(s, a, .378f, .010f), Ring(s, a, .424f, .009f)));
                case "badger": // 背是灰的，肚子和四肢是黑的
                    b.Glove = .60f; b.ClawHex = "#E8DCC4"; return b.Mark(Ink.Accent, p => p.z < -.02f ? -.05f : Front(p, .150f)).Mark(Ink.Light, p => p.z > -.02f ? -.05f : .016f - Mathf.Abs(p.x) - Mathf.Max(0, .84f - p.y) * .2f);
                case "shiba": // 奶白的胸口、里侧和手
                    b.Glove = .120f; b.Zig = .010f; b.ClawHex = "#8B7B6C"; return b.Mark(Ink.Light, p => Front(p, .120f, .004f)).OnArm(Ink.Light, (s, a) => Inner(a, .62f));
                case "beaver":
                    b.Glove = .085f; b.ClawHex = "#6A5A4C"; return b.Mark(Ink.Light, p => Egg(p, V(0, .80f, .12f), V(.115f, .20f, .12f)));
                case "rabbit": // 白身子，背上搭一块灰，胳膊一块小花斑
                    b.Toe = Ink.Light; b.ClawHex = "#E7D6CC"; b.Glove = .02f; return b.Mark(Ink.Accent, p => p.z > .03f ? -.05f : Any(Egg(p, V(.05f, .84f, -.10f), V(.125f, .115f, .14f)), Egg(p, V(-.10f, .70f, -.08f), V(.075f, .06f, .10f)))).OnArm(Ink.Accent, (s, a) => .048f - new Vector2(s - .200f, (a - 1.9f) * .05f).magnitude);
                case "capybara": // 一身土黄，手深得像踩过泥
                    b.Glove = .080f; b.ClawHex = "#3E3128"; return b.Mark(Ink.Light, p => Egg(p, V(0, .82f, .12f), V(.100f, .24f, .12f)));
                case "hedgehog": // 背上全是刺，前面软乎乎
                    b.Spines = true; b.Glove = .030f; return b.Mark(Ink.Light, p => Front(p, .110f)).Mark(Ink.Accent, p => -.012f - p.z - Mathf.Max(0, p.y - .965f) * 1.5f);
                case "bear": // 胸口一弯月牙，深色的大手和深色的爪子
                    b.Glove = .095f; b.Zig = .020f; b.ClawHex = "#3A2E2A"; return b.Mark(Ink.Light, p => { if (p.z < .02f) return -.05f; float d = new Vector2(p.x * .92f, p.y - 1.012f).magnitude; return Mathf.Min(.017f - Mathf.Abs(d - .100f), .95f - p.y + .02f); });
                case "wolf": // 深色的披肩从背上搭到胳膊外侧，浅肚皮
                    b.Glove = .050f; b.ClawHex = "#2B2A30"; return b.Mark(Ink.Light, p => Front(p, .098f, .012f)).Mark(Ink.Accent, p => p.z > .03f ? -.05f : Egg(p, V(0, .93f, -.12f), V(.17f, .17f, .16f)) + .008f * Mathf.Sin(p.x * 90)).OnArm(Ink.Accent, (s, a) => (Mathf.Sin(a) - .55f) * .05f + (.23f - s) * .12f + .004f * Mathf.Sin(s * 160)).OnArm(Ink.Light, (s, a) => Inner(a, .42f));
                case "goat": // 背脊一条深线，前臂往下是深色的袜子
                    b.Glove = .140f; b.Zig = .006f; b.ClawHex = "#3B3029"; return b.Mark(Ink.Light, p => Front(p, .075f)).Mark(Ink.Accent, p => p.z > 0 ? -.05f : .014f - Mathf.Abs(p.x));
                case "pig": // 粉的，肩上一块深色胎记，深色的蹄尖
                    b.Toe = Ink.Accent; b.ToeFrom = .024f; b.Glove = .02f; b.ClawHex = "#6E3F3C"; return b.Mark(Ink.Light, p => Egg(p, V(0, .80f, .12f), V(.120f, .22f, .12f))).Mark(Ink.Accent, p => p.z > .05f ? -.05f : Egg(p, V(-.11f, .90f, -.06f), V(.075f, .085f, .12f))).OnArm(Ink.Accent, (s, a) => .034f - new Vector2(s - .33f, (a - 1.2f) * .045f).magnitude);
                case "ferret": // 奶油身子，整条胳膊和胸口是黑的
                    b.Glove = .47f; b.Zig = .020f; return b.Mark(Ink.Light, p => Front(p, .100f)).Mark(Ink.Accent, p => Egg(p, V(0, 1.0f, .06f), V(.105f, .090f, .14f)));
                case "panda": // 黑披肩连着黑胳膊，白肚皮
                    b.Glove = .60f; return b.Mark(Ink.Accent, p => Mathf.Min(p.y - .868f + .012f * Mathf.Cos(p.x * 20), 1.0f - p.y + .03f));
                case "lynx": // 满身小斑点
                    b.ClawHex = "#4A3B33"; b.Glove = .06f; return b.Mark(Ink.Light, p => Front(p, .090f)).Mark(Ink.Accent, p => p.z > .06f && Mathf.Abs(p.x) < .10f ? -.05f : Spots(Around(p), p.y, .056f, .0150f, .9f)).OnArm(Ink.Light, (s, a) => Inner(a, .30f)).OnArm(Ink.Accent, (s, a) => Mathf.Min(Spots(a * .048f, s, .050f, .0135f, .9f), (Mathf.Sin(a) + .35f) * .05f));
                case "sloth": // 背上一道深色，毛最长
                    b.Glove = .045f; b.ClawHex = "#D8C9A4"; return b.Mark(Ink.Light, p => Egg(p, V(0, .92f, .12f), V(.095f, .14f, .12f))).Mark(Ink.Accent, p => p.z > 0 ? -.05f : .030f - Mathf.Abs(p.x) + .012f * Mathf.Sin(p.y * 60));
                case "sheep": // 一身羊毛卷，前臂和手是黑的
                    b.Wool = true; b.Glove = .02f; b.ClawHex = "#2B232B"; return b.Mark(Ink.Light, p => 1).OnArm(Ink.Light, (s, a) => .335f - s);
                case "elephant": // 一身灰，胳膊上几道浅浅的皱纹，指甲又宽又白
                    b.Glove = .03f; b.ClawHex = "#EDE6D8"; return b.Mark(Ink.Light, p => Front(p, .10f, .004f)).OnArm(Ink.Accent, (s, a) => Any(Ring(s, a, .300f, .0022f, .2f), Ring(s, a, .322f, .0020f, .2f), Ring(s, a, .470f, .0022f, .2f), Ring(s, a, .490f, .0020f, .2f)));
                case "frog": // 白肚皮，背上和胳膊上一块块深绿
                    b.Toe = Ink.Light; b.ToeFrom = .022f; b.Glove = .02f; return b.Mark(Ink.Light, p => Front(p, .125f, .003f)).Mark(Ink.Accent, p => p.z > .05f ? -.05f : Spots(Around(p), p.y, .075f, .021f, .8f)).OnArm(Ink.Light, (s, a) => Inner(a, .45f)).OnArm(Ink.Accent, (s, a) => Any(Ring(s, a, .10f, .012f), Ring(s, a, .20f, .013f), Ring(s, a, .36f, .012f), Ring(s, a, .44f, .010f)));
            }
            return b.Mark(Ink.Light, p => Front(p, .095f));
        }
    }
}
