using UnityEngine;

namespace Paws.Characters
{
    /// <summary>领口是哪一种，脖子上的领子照它做。None 没有领子，Shirt 围裙里面的衬衫，Linen 正装里面的白衬衫，Tucked 也是衬衫但领带要塞进衣襟里，Stand 唐装的立领，Wool 飞行夹克的毛领。</summary>
    public enum Neckline { None, Shirt, Linen, Tucked, Stand, Wool }

    /// <summary>正装的裁剪图：西服、礼服、风衣的前襟和翻领，唐装的团花，晚礼裙的领口。单位米，座位坐标。</summary>
    public static partial class Tailor
    {
        public static Neckline LineOf(string outfit) => outfit switch { "apron" or "dealer" => Neckline.Shirt, "suit" or "tux" => Neckline.Linen, "trench" => Neckline.Tucked, "tang" => Neckline.Stand, "pilot" => Neckline.Wool, _ => Neckline.None };
        /// <summary>胸前那只大口袋。正装没有。</summary>
        public static bool HasPouch(string outfit) => !(outfit is "suit" or "tux" or "gown" or "tang" or "trench" or "pilot" or "dealer");

        /// <summary>扣到脖子根的衬衫。</summary>
        static float Buttoned(Vector3 p) => -Collar(p + Vector3.down * .034f);
        /// <summary>外套的领圈，比衬衫低一截，衬衫领子露在外面。</summary>
        static float CoatNeck(Vector3 p) => -Collar(p + Vector3.down * .018f);

        /// <summary>前襟敞开的那个 V 字，半边有多宽。负数是已经合上了。</summary>
        static float Gap(string outfit, float y)
        {
            float low = outfit == "tux" ? .742f : outfit == "trench" ? .872f : outfit == "pilot" ? .905f : .800f, k = Mathf.InverseLerp(low, .985f, y); if (y < low) return (y - low) * .5f;
            return outfit == "tux" ? .074f * Mathf.Pow(k, .62f) : .068f * Mathf.Pow(k, .92f);
        }
        /// <summary>大于 0 是敞开的地方，露出里面的衬衫。</summary>
        public static float Opening(string outfit, Vector3 p) => p.z < .004f ? -.05f : Gap(outfit, p.y) - Mathf.Abs(p.x);
        /// <summary>外套的布。</summary>
        public static float Coat(string outfit, Vector3 p) => Mathf.Min(CoatNeck(p), -Opening(outfit, p));

        /// <summary>翻领，连着后脖子那一圈领子。西服和风衣有缺口，礼服是一整条圆顺的青果领。</summary>
        public static float Lapel(string outfit, Vector3 p)
        {
            float edge = CoatNeck(p), d = p.z < .004f ? .05f : Mathf.Abs(p.x) - Gap(outfit, p.y), band = Mathf.Min(.030f - edge, p.y - .955f);
            if (outfit == "tux") { float w = .046f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * Mathf.Clamp01(Mathf.InverseLerp(.738f, 1.075f, p.y)))), .75f); return Mathf.Max(band, Mathf.Min(d + .002f, w - d)); }
            bool wide = outfit == "trench"; float low = wide ? .876f : .806f, top = (wide ? .940f : .944f) + (wide ? .34f : .16f) * d, width = Mathf.Lerp(.006f, wide ? .070f : .054f, Mathf.InverseLerp(low, .945f, p.y));
            float lapel = Mathf.Min(Mathf.Min(d + .002f, width - d), Mathf.Min(top - p.y, p.y - low)), under = top + .0022f + Mathf.Max(0, d - .020f) * .42f, collar = Mathf.Min(Mathf.Max(.030f - edge, (wide ? .054f : .044f) - d), p.y - under);
            return p.z < .004f ? band : Mathf.Max(lapel, collar);
        }
        /// <summary>一条横着的带子，绕身体一圈。</summary>
        public static float Belt(Vector3 p, float y, float half) => half - Mathf.Abs(p.y - y);
        /// <summary>晚礼裙的上沿：前面两道弧，后背低下去，两根细肩带。</summary>
        public static float GownTop(Vector3 p)
        {
            float x = Mathf.Abs(p.x), front = .902f + .030f * Mathf.Exp(-Mathf.Pow((x - .062f) / .036f, 2)) - .006f * Mathf.InverseLerp(.09f, .15f, x), back = .846f + .05f * Mathf.InverseLerp(.05f, .15f, x); return Mathf.Lerp(back, front, Mathf.InverseLerp(-.03f, .035f, p.z));
        }
        public static float Gown(Vector3 p) => Mathf.Max(GownTop(p) - p.y, p.y < .84f ? -.05f : .0075f - Mathf.Abs(Mathf.Abs(p.x) - .088f));
    }
}
