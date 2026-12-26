using System;
using System.Collections.Generic;
using UnityEngine;

namespace Paws.Characters
{
    public enum CoatKind { None, Short, Long, Curly }

    /// <summary>一只动物的毛怎么长。长度都是米。脸型、花纹和颜色不归这里管。</summary>
    public sealed class CoatPlan
    {
        public CoatKind Kind;
        /// <summary>短毛（长毛动物的底绒）有多长；毛尖倒下去多少；一共叠几层。</summary>
        public float Under = .0065f, Lie = .75f; public int Layers = 13;
        /// <summary>长毛最长的地方（两颊）有多长，0 是没有长毛。下面几个是别处占它的几成。</summary>
        public float Long, Face = .34f, Crown = .46f, Nape = .50f, Arm = .034f;
        /// <summary>长毛盖几层、一撮多宽、往下坠多少。</summary>
        public float Cover = 2.3f, Clump = .014f, Droop = .30f, Rise = .75f;
        /// <summary>毛片粗细的倍数。画质低时毛少一些、粗一些，看上去还是满的。</summary>
        public float Thick = 1;
        /// <summary>只有一两只动物有的毛：胡子、羊毛卷、树懒的头发。头壳坐标。</summary>
        public Action<Coat, Sdf, CoatPlan> Extra;

        /// <summary>按画质减量：2 高，1 中，0 低。低画质的短毛动物只留绒，不插长毛。</summary>
        public CoatPlan At(int quality)
        {
            var c = (CoatPlan)MemberwiseClone(); if (quality >= 2) return c; bool low = quality <= 0; c.Layers = Mathf.Max(4, Mathf.RoundToInt(Layers * (low ? .4f : .7f))); c.Cover *= low ? .42f : .68f; c.Thick = low ? 1.7f : 1.25f; if (low && Kind == CoatKind.Short) c.Long = 0; return c;
        }
    }

    /// <summary>
    /// 二十只动物的毛。长毛：赤狐、浣熊、獾、狼、山羊、猞猁、树懒，一根一根看得清；
    /// 卷毛：绵羊，一个个小卷；蛙没有毛；其余都是密密的短绒毛，猪只有薄薄一层。
    /// </summary>
    public static class AnimalCoats
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// <summary>短毛：密密的绒，再稀稀插一层长一点的毛，边上才是毛茸茸的。</summary>
        static CoatPlan Short(float len, float lie = .75f) => new CoatPlan { Kind = CoatKind.Short, Under = len, Lie = lie, Long = len < .004f ? 0 : len * 1.9f, Arm = len * 1.9f, Face = .85f, Crown = 1, Nape = .85f, Cover = .75f, Clump = .009f, Droop = 0, Rise = Mathf.Lerp(1.5f, .55f, lie) };
        static CoatPlan Long(float len, float arm = .034f) => new CoatPlan { Kind = CoatKind.Long, Under = .0050f, Layers = 9, Long = len, Arm = arm };
        static readonly Dictionary<string, Func<CoatPlan>> all = new Dictionary<string, Func<CoatPlan>>
        {
            ["fox"] = () => Long(.046f), ["wolf"] = () => Long(.050f), ["raccoon"] = () => Long(.044f), ["badger"] = () => { var c = Long(.036f, .030f); c.Cover = 2.0f; return c; },
            ["lynx"] = () => Long(.044f),
            ["goat"] = () => { var c = Long(.040f); c.Face = .42f; c.Crown = .6f; c.Droop = .8f; c.Extra = Beard; return c; },
            ["sloth"] = () => { var c = Long(.040f, .044f); c.Droop = .9f; c.Extra = Mop; return c; },
            ["otter"] = () => Short(.0060f, 1.0f), ["cat"] = () => Short(.0075f), ["shiba"] = () => Short(.0095f, .55f), ["beaver"] = () => Short(.0085f, .9f), ["rabbit"] = () => Short(.0105f, .50f),
            ["capybara"] = () => Short(.0080f, 1.2f), ["bear"] = () => Short(.0110f, .55f), ["ferret"] = () => Short(.0070f, .9f), ["panda"] = () => Short(.0105f, .45f), ["hedgehog"] = () => Short(.0060f), ["pig"] = () => Short(.0026f, .5f),
            ["sheep"] = () => new CoatPlan { Kind = CoatKind.Curly, Under = .0042f, Extra = Wool }, ["frog"] = () => new CoatPlan(), ["elephant"] = () => new CoatPlan(),
        };
        public static CoatPlan For(string id) => all.TryGetValue(id, out var f) ? f() : Short(.007f);

        /// <summary>山羊胡：五绺，手去摸下巴时就是捋它。</summary>
        static void Beard(Coat c, Sdf f, CoatPlan plan)
        {
            for (int i = -2; i <= 2; i++) c.Lock(Ink.Light, V(i * .0055f, -.080f, .160f - Mathf.Abs(i) * .004f), V(i * .0075f, -.108f, .172f), V(i * .0030f, -.140f + Mathf.Abs(i) * .008f, .172f), .0095f, 34, .0022f, Vector3.forward);
        }

        /// <summary>树懒头顶耷拉下来的长毛。</summary>
        static void Mop(Coat c, Sdf f, CoatPlan plan) => c.Strands(AnimalFaces.Mop(f), new[] { Ink.Fur }, (p, n) => Vector3.Dot(n, new Vector3(p.x, p.y * .5f, p.z + .012f)) > .02f ? .046f : 0, (p, n) => new Vector3(p.x, 0, p.z + .02f) * 4 + Vector3.down * 1.1f, plan.Cover, .016f, .30f, .6f, 4, plan.Thick);

        /// <summary>羊毛：先有一团团的底（AnimalFaces 里的泥团），再在上面铺小卷。圈与圈之间留半个身位，看得出一个一个。</summary>
        static void Wool(Coat c, Sdf f, CoatPlan plan)
        {
            var w = AnimalFaces.WoolLumps(); var b = w.Bounds; var o = b.center; var done = new List<Vector3>(); const float size = .0158f;
            for (int i = 0; i < 3600; i++)
            {
                float y = 1 - (i + .5f) / 1800f, r = Mathf.Sqrt(1 - y * y), a = i * 2.39996f; var d = V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); var p = w.Hit(o + d * .4f, -d); if (f.At(p) < .004f) continue; // 埋在头里的不长
                bool close = false; foreach (var q in done) if ((q - p).sqrMagnitude < size * size * 1.15f) { close = true; break; } if (close) continue;
                done.Add(p); var up = w.Normal(p); c.Curl(Ink.Light, p - up * .002f, up, size * (.88f + .30f * Mathf.Abs(Mathf.Sin(i * 3.7f))));
            }
        }
    }
}
