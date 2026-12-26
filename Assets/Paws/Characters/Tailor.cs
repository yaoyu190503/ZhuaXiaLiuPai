using UnityEngine;

namespace Paws.Characters
{
    /// <summary>Long 卷到手肘，Full 一直到手腕。</summary>
    public enum Sleeve { None, Short, Long, Full }

    /// <summary>
    /// 衣服的裁剪图。每件衣服是一个函数：大于 0 的地方是布，小于 0 时绝对值大约是离布边多远（米）。
    /// 躯干照它染色、抬高，毛照它在布边收短，两边永远对得上。编号见 LookCatalog.Outfits。
    /// </summary>
    public static partial class Tailor
    {
        public const float ShirtLift = .0035f, ClothLift = .0065f, SleeveEnd = .138f;
        /// <summary>胸前口袋占的地方：半宽、下边、上边。</summary>
        public const float PocketHalf = .108f, PocketTop = .802f, PocketBottom = .668f;

        public static Sleeve SleeveOf(string outfit) => outfit is "suit" or "tux" or "tang" or "trench" or "pilot" ? Sleeve.Full : outfit is "apron" or "sweater" or "dealer" ? Sleeve.Long : outfit == "tee" || outfit == "stripe" || outfit == "aloha" || outfit == "overtee" ? Sleeve.Short : Sleeve.None;
        public static bool HasShirt(string outfit) => SleeveOf(outfit) != Sleeve.None;

        static float Flat(Vector3 p) => new Vector2(p.x, p.z).magnitude;
        /// <summary>领口：大于 0 是露出来的脖子。前面低一点。</summary>
        public static float Collar(Vector3 p) { float a = p.y - .984f + .030f * Mathf.InverseLerp(0, .10f, p.z), b = .116f - Flat(p), h = Mathf.Max(.045f - Mathf.Abs(a - b), 0) / .045f; return Mathf.Min(a, b) - h * h * .045f * .25f; } // 两边的交角抹圆
        /// <summary>花衬衫敞开的领口，V 字形。</summary>
        public static float OpenCollar(Vector3 p) => Mathf.Max(Collar(p), p.z < .02f ? -.05f : Mathf.Min(p.y - .885f, Mathf.Lerp(.002f, .078f, Mathf.InverseLerp(.885f, 1.0f, p.y)) - Mathf.Abs(p.x)));
        public static float Shirt(string outfit, Vector3 p) => -(outfit == "aloha" ? OpenCollar(p) : Collar(outfit is "apron" or "dealer" ? p + Vector3.down * .034f : p)); // 围裙里面是带领子的衬衫，扣到脖子根

        const float StrapX = .080f, StrapHalf = .0145f, BibTop = .905f, Waist = .728f;
        /// <summary>背带裤：高腰、前面一块兜、背后一块小三角，两根背带在背后交叉。</summary>
        public static float Overalls(Vector3 p)
        {
            float x = Mathf.Abs(p.x), f = Waist - p.y; bool front = p.z > 0;
            if (front) f = Mathf.Max(f, Mathf.Min(BibTop - p.y, Mathf.Lerp(.150f, .102f, Mathf.InverseLerp(Waist, .80f, p.y)) - x)); else f = Mathf.Max(f, Mathf.Min(.815f - p.y, Mathf.Lerp(.110f, .030f, Mathf.InverseLerp(Waist, .815f, p.y)) - x));
            return Mathf.Max(f, Straps(p));
        }
        static float Straps(Vector3 p)
        {
            float x = Mathf.Abs(p.x); if (p.y > .985f || p.z > 0) return p.y < BibTop - .03f ? -.05f : StrapHalf - Mathf.Abs(x - StrapX);
            float t = Mathf.InverseLerp(.985f, .800f, p.y), at = Mathf.Lerp(StrapX, 0, t); return p.y < .79f ? -.05f : (StrapHalf - Mathf.Min(Mathf.Abs(p.x - at), Mathf.Abs(p.x + at))) * .92f;
        }
        public static float Vest(Vector3 p) => Mathf.Min(.148f + Mathf.Max(0, .90f - p.y) - Mathf.Abs(p.x), p.z < 0 ? 1.004f - p.y : Mathf.Min(1.03f - p.y, Mathf.Abs(p.x) - Mathf.Lerp(-.02f, .086f, Mathf.InverseLerp(.846f, 1.0f, p.y))));
        /// <summary>不穿衣服时挎牌兜的带子：左肩斜到右腰，前后各一道。</summary>
        public static float Sling(Vector3 p) { var a = new Vector2(-.088f, 1.045f); var d = new Vector2(.150f, .700f) - a; float len = d.magnitude; d /= len; var q = new Vector2(p.x, p.y) - a; return .0115f - Mathf.Abs(q.x * d.y - q.y * d.x); }

        /// <summary>这一处有没有布，不分是哪一层。</summary>
        public static float Cloth(string outfit, Vector3 p)
        {
            switch (outfit)
            {
                case "bare": return Sling(p);
                case "vest": return Mathf.Max(Vest(p), .600f - p.y);
                case "overalls": return Overalls(p);
                case "gown": return Gown(p);
                case "suit": case "tux": case "trench": case "pilot": return Buttoned(p);
                case "tang": return -Collar(p + Vector3.down * .062f); // 布一直接到立领里面
                case "overtee": return Mathf.Max(Shirt(outfit, p), Overalls(p)); // 两层都算，背带压过领口的那一截也不能冒毛
                default: return Shirt(outfit, p);
            }
        }
        /// <summary>毛离口袋有多近：0 贴着口袋，1 够远。口袋上方要多让一点，垂下来的毛不能盖住牌。</summary>
        public static float PocketClear(Vector3 p)
        {
            if (p.z < 0) return 1; float x = Mathf.Max(0, Mathf.Abs(p.x) - PocketHalf - .004f), up = p.y - PocketTop, down = PocketBottom - p.y; return Mathf.Clamp01(new Vector2(x / .018f, up > 0 ? up / .050f : Mathf.Max(0, down) / .015f).magnitude);
        }

        /// <summary>印花：五瓣的小花，撒在布上。返回花瓣，out 花心。</summary>
        public static float Flower(float u, float v, out float heart)
        {
            const float cell = .058f; float best = -.05f; heart = -.05f; int X = Mathf.FloorToInt(u / cell), Y = Mathf.FloorToInt(v / cell);
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
            {
                uint h = (uint)((X + x) * 73856093 ^ (Y + y) * 19349663); h ^= h >> 13; h *= 1274126177; h ^= h >> 16; var q = new Vector2(u - (X + x + .30f + .4f * (h & 255) / 255f) * cell, v - (Y + y + .30f + .4f * (h >> 8 & 255) / 255f) * cell); float r = q.magnitude, a = Mathf.Atan2(q.y, q.x) + (h >> 16 & 255) / 40f;
                best = Mathf.Max(best, .0185f * (.70f + .30f * Mathf.Cos(a * 5)) - r); heart = Mathf.Max(heart, .0050f - r);
            }
            return best;
        }
        /// <summary>条纹：大于 0 的地方是深色条。</summary>
        public static float Stripe(float x) { x = x / .040f + .25f; x -= Mathf.Floor(x); return (.23f - Mathf.Abs(x - .5f)) * .040f; }
    }
}
