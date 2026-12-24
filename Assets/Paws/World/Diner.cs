using UnityEngine;
using Paws.Core;
using Paws.Shared;
using T = Paws.World.WorldTuning;

namespace Paws.World
{
    /// <summary>
    /// 雨夜餐馆的外壳。墙和天花板只有朝屋里的一面，从外面拍全景时不会挡镜头。
    /// 0 号座位正对着窗（+Z），右手边是吧台（+X），背后是门（-Z），左手边是卡座（-X）。
    /// </summary>
    static class Diner
    {
        const float X = 3.5f, Z = 3.1f, H = T.Ceiling, Rail = .98f;

        public static void Build(Transform parent)
        {
            var r = Prim.Node("Diner", parent);
            Shapes.Put("Floor", r, Shapes.Sheet(X * 2, Z * 2, 1.1f), Paint.Tiles(), shadow: false);
            Shapes.Put("Ceiling", r, Shapes.Sheet(X * 2, Z * 2, 0), PawsMat.Lit("#3A3338", 0f), new Vector3(0, H, 0), Quaternion.Euler(180, 0, 0), false);
            Wall("WallWindow", r, new Vector3(0, 0, Z), 180, X * 2); Wall("WallDoor", r, new Vector3(0, 0, -Z), 0, X * 2); Wall("WallBar", r, new Vector3(X, 0, 0), -90, Z * 2); Wall("WallBooth", r, new Vector3(-X, 0, 0), 90, Z * 2);
            Window(Prim.Node("Window", r, new Vector3(-.55f, 1.16f, Z), Quaternion.Euler(0, 180, 0)));
            Bar(Prim.Node("Bar", r, new Vector3(X, 0, .15f), Quaternion.Euler(0, -90, 0)));
            Door(Prim.Node("Door", r, new Vector3(1.35f, 0, -Z)));
            Booth(Prim.Node("Booth", r, new Vector3(-X, 0, -.1f), Quaternion.Euler(0, 90, 0)));
            var night = Prim.Node("NightFill", r, new Vector3(0, 2.4f, 2f), Quaternion.Euler(28, 198, 0)).gameObject.AddComponent<Light>(); night.type = LightType.Directional; night.color = T.NightColor; night.intensity = T.NightPower; night.shadows = LightShadows.None;
            Shapes.Weld("Diner", r);
        }

        // 以下每一段的局部坐标都一样：原点在墙脚，+Z 朝屋里，+X 沿着墙
        static Transform Box(string n, Transform p, float x, float y, float z, float w, float h, float d, Material m, float corner = .02f, bool shadow = false)
        { corner = Mathf.Min(corner, Mathf.Min(w, d) * .49f); return Shapes.Put(n, p, Shapes.Block(w, h, d, corner, Mathf.Min(corner * .8f, h * .4f)), m, new Vector3(x, y, z), shadow: shadow); }

        static void Wall(string n, Transform p, Vector3 at, float yaw, float w)
        {
            var t = Prim.Node(n, p, at, Quaternion.Euler(0, yaw, 0)); Material panel = PawsMat.Lit(T.Panel, .15f), inset = PawsMat.Lit(T.PanelLight, .15f), trim = PawsMat.Lit(T.Trim, .25f);
            Shapes.Put("Plaster", t, Shapes.Sheet(w, H, 0), PawsMat.Lit(T.Wall, .05f), new Vector3(0, H / 2, 0), Quaternion.Euler(90, 0, 0), false);
            Box("Wainscot", t, 0, 0, .02f, w, Rail, .04f, panel, .004f); Box("Rail", t, 0, Rail - .02f, .035f, w, .05f, .07f, trim, .02f); Box("Skirting", t, 0, 0, .035f, w, .11f, .07f, trim, .015f); Box("Cornice", t, 0, H - .09f, .035f, w, .09f, .07f, trim, .02f);
            int c = Mathf.RoundToInt(w / .62f); for (int i = 0; i < c; i++) Box("Inset", t, (i + .5f - c / 2f) * w / c, .20f, .043f, w / c - .14f, Rail - .34f, .016f, inset, .006f);
        }

        static void Window(Transform t)
        {
            const float W = 2.5f, Tall = 1.30f; Material frame = PawsMat.Lit("#5A4038", .3f);
            Shapes.Put("Street", t, Shapes.Sheet(W, Tall, 0), Paint.NightStreet(), new Vector3(0, Tall / 2, .012f), Quaternion.Euler(-90, 180, 0), false);
            var rain = Shapes.Put("Rain", t, Shapes.Sheet(W, Tall, 0), Paint.Rain(), new Vector3(0, Tall / 2, .020f), Quaternion.Euler(-90, 180, 0), false); rain.gameObject.AddComponent<RainDrift>();
            Box("Top", t, 0, Tall - .02f, .04f, W + .18f, .09f, .10f, frame); Box("Sill", t, 0, -.07f, .08f, W + .28f, .07f, .20f, frame, .03f);
            foreach (int s in new[] { -1, 1 }) Box("Side", t, s * (W / 2 + .03f), -.02f, .04f, .09f, Tall + .02f, .10f, frame);
            Box("MullionA", t, -W / 6, 0, .03f, .035f, Tall, .05f, frame, .01f); Box("MullionB", t, W / 6, 0, .03f, .035f, Tall, .05f, frame, .01f); Box("Cross", t, 0, Tall * .70f, .03f, W, .035f, .05f, frame, .01f);
            // 窗台上的小盆栽
            var pot = Prim.Node("Plant", t, new Vector3(-.98f, 0, .10f)); Shapes.Put("Pot", pot, Shapes.Turned("Pot", 28, true, true, new Vector3(.045f, 0), new Vector3(.05f, 0, .005f), new Vector3(.068f, .10f, .006f), new Vector3(.060f, .10f), new Vector3(.056f, .085f)), PawsMat.Lit("#8C4A36", .1f), shadow: false);
            for (int i = 0; i < 7; i++) { float a = i * 51.4f, tilt = i == 0 ? 4 : 26 + i % 3 * 12; Shapes.Put("Leaf", pot, Shapes.Turned("Leaf", 12, true, true, new Vector3(.006f, 0), new Vector3(.030f, .09f, .06f), new Vector3(.004f, .19f)), PawsMat.Lit(i % 2 == 0 ? "#3F6B4F" : "#4E7D5A", .15f), new Vector3(0, .08f, 0), Quaternion.Euler(0, a, 0) * Quaternion.Euler(tilt, 0, 0), false).localScale = new Vector3(1, 1 - i % 3 * .12f, .35f); }
            // 打烊牌
            var sign = Prim.Node("ClosedSign", t, new Vector3(.84f, .60f, .075f), Quaternion.Euler(0, 0, -3)); Box("Board", sign, 0, 0, 0, .34f, .19f, .018f, PawsMat.Lit(T.Ink, .2f), .008f); Box("Edge", sign, 0, .010f, .0055f, .315f, .17f, .014f, PawsMat.Lit("#7A3A30", .2f), .006f);
            foreach (int s in new[] { -1, 1 }) Shapes.Put("String", sign, Shapes.Turned("String", 6, false, false, new Vector3(.003f, 0), new Vector3(.003f, .15f)), PawsMat.Lit(T.Ink), new Vector3(s * .11f, .18f, 0), Quaternion.Euler(0, 0, s * 20), false);
            Label.Put("Text", sign, new Vector3(0, .096f, .0145f), Vector3.forward, Vector3.up, .28f, .12f, PawsMat.Hex("#C9A77C"), Lang.T("打烊|窗上的牌子"));
            PendantLamp.Point("WindowLight", t, new Vector3(0, Tall * .5f, .55f), 4.2f, T.WindowPower, T.WindowColor);
        }

        static void Bar(Transform t)
        {
            const float L = 3.3f, Front = 1.12f; Material body = PawsMat.Lit("#33475A", .2f), slat = PawsMat.Lit("#3E566B", .2f), top = PawsMat.Lit(T.Wood, .35f), brass = PawsMat.Lit(T.Brass, .55f), shelf = PawsMat.Lit(T.WoodDark, .2f);
            Box("Body", t, 0, 0, Front - .25f, L, 1.02f, .50f, body, .05f, true); Box("Top", t, 0, 1.02f, Front - .24f, L + .12f, .055f, .64f, top, .06f, true); Box("Kick", t, 0, 0, Front - .235f, L + .02f, .12f, .50f, PawsMat.Lit(T.Ink), .04f);
            for (int i = 0; i < 11; i++) Box("Slat", t, (i - 5) * .295f, .18f, Front, .235f, .74f, .022f, slat, .008f);
            Shapes.Put("FootRail", t, Shapes.Turned("FootRail", 14, true, true, new Vector3(.018f, 0), new Vector3(.018f, L - .3f)), brass, new Vector3((L - .3f) / 2, .24f, Front + .13f), Quaternion.Euler(0, 0, 90));
            for (int i = 0; i < 3; i++)
            {
                var s = Prim.Node("Stool", t, new Vector3((i - 1) * 1.02f, 0, Front + .33f));
                Shapes.Put("Post", s, Shapes.Turned("StoolPost", 24, true, false, new Vector3(.15f, 0), new Vector3(.165f, 0, .008f), new Vector3(.165f, .018f, .01f), new Vector3(.030f, .045f, .03f), new Vector3(.024f, .64f)), brass);
                Shapes.Put("Seat", s, Shapes.Turned("StoolSeat", 36, true, true, new Vector3(.13f, 0), new Vector3(.17f, 0, .02f), new Vector3(.175f, .085f, .035f), new Vector3(.10f, .09f)), PawsMat.Lit(i == 1 ? "#7A3E36" : "#6B3834", .3f), new Vector3(0, .62f, 0));
            }
            // 靠墙的两层架子，上面几只瓶子和杯子
            string[] glass = { "#3D6B52", "#7A4A2C", "#46607E", "#8A6A34", "#5B3F62" }; var bottle = Shapes.Turned("Bottle", 24, true, true, new Vector3(.030f, 0), new Vector3(.036f, 0, .006f), new Vector3(.036f, .15f, .03f), new Vector3(.013f, .20f, .02f), new Vector3(.013f, .25f), new Vector3(.016f, .252f), new Vector3(.016f, .265f, .002f), new Vector3(.006f, .265f));
            var cup = Shapes.Turned("Cup", 28, true, true, new Vector3(.022f, 0), new Vector3(.027f, 0, .006f), new Vector3(.040f, .068f, .02f), new Vector3(.036f, .068f), new Vector3(.024f, .010f, .01f), new Vector3(.010f, .010f));
            for (int k = 0; k < 2; k++)
            {
                float y = 1.42f + k * .46f; Box("Shelf" + k, t, 0, y, .13f, 2.7f, .035f, .24f, shelf, .012f); foreach (int s in new[] { -1, 1 }) Box("Bracket", t, s * 1.2f, y - .12f, .07f, .03f, .12f, .12f, shelf, .008f);
                for (int i = 0; i < 9; i++)
                {
                    float x = (i - 4) * .27f + (i * 7 % 5 - 2) * .018f; if ((i + k * 4) % 9 is 4 or 8) continue;
                    if ((i + k) % 3 == 1) for (int q = 0; q < 2; q++) Shapes.Put("Cup", t, cup, PawsMat.Lit("#A89C8C", .3f), new Vector3(x + q * .09f - .04f, y + .035f, .13f), shadow: false);
                    else Shapes.Put("Bottle", t, bottle, PawsMat.Lit(glass[(i + k * 2) % 5], .55f), new Vector3(x, y + .035f, .13f), shadow: false).localScale = new Vector3(1, .82f + (i * 5 % 4) * .09f, 1);
                }
            }
            Shapes.Put("ShelfStrip", t, Shapes.Block(2.4f, .012f, .02f, .005f, .003f), T.Glow("#E0963C", .8f), new Vector3(0, 1.405f, .20f), shadow: false);
            PendantLamp.Point("BarGlow", t, new Vector3(0, 1.62f, .75f), 2.6f, .38f, new Color(1f, .78f, .54f));
            foreach (int s in new[] { -1, 1 }) PendantLamp.Shade("BarLamp", t, new Vector3(s * .82f, 1.98f, Front - .22f), .58f, .55f);

            // 吧台上的黑猫和一杯热咖啡，跟牌面里的摆设呼应
            var cat = Prim.Node("Cat", t, new Vector3(-.98f, 1.075f, Front - .22f), Quaternion.Euler(0, 24, 0)); Material fur = PawsMat.Lit("#1B1620", .25f), eye = T.Glow("#E5A93B", .8f);
            Shapes.Put("Body", cat, Shapes.Turned("CatBody", 28, true, true, new Vector3(.055f, 0), new Vector3(.085f, 0, .03f), new Vector3(.082f, .10f, .06f), new Vector3(.045f, .20f, .03f), new Vector3(.02f, .20f)), fur, shadow: false).localScale = new Vector3(1, 1, 1.15f);
            Shapes.Put("Head", cat, Shapes.Turned("CatHead", 28, true, true, new Vector3(.010f, 0), new Vector3(.062f, 0, .045f), new Vector3(.062f, .10f, .045f), new Vector3(.010f, .10f)), fur, new Vector3(0, .175f, .025f), shadow: false);
            foreach (int s in new[] { -1, 1 }) { Shapes.Put("Ear", cat, Shapes.Turned("CatEar", 12, true, true, new Vector3(.022f, 0), new Vector3(.024f, .004f), new Vector3(.003f, .055f)), fur, new Vector3(s * .036f, .250f, .022f), Quaternion.Euler(0, 0, -s * 14), false).localScale = new Vector3(1, 1, .6f); Prim.Make(PrimitiveType.Sphere, "Eye", cat, new Vector3(s * .023f, .232f, .078f), new Vector3(.020f, .015f, .012f), eye); }
            Prim.Limb("Tail", cat, new Vector3(.07f, .016f, .02f), new Vector3(.03f, .016f, .11f), .015f, fur);
            var hot = Prim.Node("Coffee", t, new Vector3(-.58f, 1.075f, Front - .12f)); Shapes.Put("Saucer", hot, Shapes.Turned("Saucer", 32, true, true, new Vector3(.030f, 0), new Vector3(.060f, .010f, .004f), new Vector3(.058f, .013f), new Vector3(.030f, .005f)), PawsMat.Lit("#A89C8C", .3f), shadow: false); Shapes.Put("Cup", hot, cup, PawsMat.Lit("#B5A68F", .3f), new Vector3(0, .008f, 0), shadow: false); Shapes.Put("Drink", hot, Shapes.Turned("Drink", 24, false, true, new Vector3(.034f, 0), new Vector3(.033f, .001f)), PawsMat.Lit("#3A2118", .5f), new Vector3(0, .066f, 0), shadow: false);
            // 旧咖啡机
            var brew = Prim.Node("Brewer", t, new Vector3(1.05f, 1.075f, Front - .28f)); Box("Base", brew, 0, 0, 0, .34f, .06f, .30f, PawsMat.Lit(T.Ink, .4f), .03f); Box("Back", brew, 0, .05f, -.09f, .32f, .30f, .12f, PawsMat.Lit("#8C4335", .45f), .04f); Box("Head", brew, 0, .30f, -.01f, .36f, .12f, .28f, PawsMat.Lit("#8C4335", .45f), .05f); Shapes.Put("Cup", brew, cup, PawsMat.Lit("#B5A68F", .3f), new Vector3(0, .06f, .05f), shadow: false);
        }

        static void Door(Transform t)
        {
            Material leaf = PawsMat.Lit("#3E5B57", .25f), frame = PawsMat.Lit("#5A4038", .3f);
            Box("Frame", t, 0, 0, .05f, 1.08f, 2.18f, .10f, frame, .02f); Box("Leaf", t, 0, .01f, .085f, .92f, 2.08f, .06f, leaf, .02f); Box("Low", t, 0, .22f, .112f, .66f, .62f, .02f, PawsMat.Lit("#486A65", .25f), .008f);
            Shapes.Put("Porthole", t, Shapes.Turned("Porthole", 48, false, false, new Vector3(.24f, 0), new Vector3(.24f, .03f, .01f), new Vector3(.20f, .03f, .01f), new Vector3(.20f, 0)), PawsMat.Lit(T.Brass, .5f), new Vector3(0, 1.52f, .113f), Quaternion.Euler(90, 0, 0), false);
            Shapes.Put("Glass", t, Shapes.Turned("PortholeGlass", 48, false, true, new Vector3(.205f, 0), new Vector3(.204f, .001f)), T.Glow("#4A6796", .7f), new Vector3(0, 1.52f, .117f), Quaternion.Euler(90, 0, 0), false);
            Prim.Limb("Handle", t, new Vector3(.36f, .98f, .16f), new Vector3(.36f, 1.20f, .16f), .013f, PawsMat.Lit(T.Brass, .5f)); Box("Mat", t, 0, .001f, .55f, 1.0f, .012f, .6f, PawsMat.Lit("#4A3A3C", 0f), .05f);
            // 挂钟
            var clock = Prim.Node("Clock", t, new Vector3(-1.75f, 1.85f, .02f), Quaternion.Euler(90, 0, 0)); Shapes.Put("Case", clock, Shapes.Turned("Clock", 48, true, true, new Vector3(.18f, 0), new Vector3(.19f, 0, .01f), new Vector3(.19f, .05f, .015f), new Vector3(.165f, .05f, .004f), new Vector3(.160f, .038f)), PawsMat.Lit(T.WoodDark, .3f), shadow: false);
            Shapes.Put("Face", clock, Shapes.Turned("ClockFace", 40, false, true, new Vector3(.158f, 0), new Vector3(.157f, .002f)), PawsMat.Lit("#B3A384", .1f), new Vector3(0, .038f, 0), shadow: false); Box("Hour", clock, .022f, .041f, -.030f, .014f, .003f, .085f, PawsMat.Lit(T.Ink), .004f).localRotation = Quaternion.Euler(0, 144, 0); Box("Minute", clock, 0, .044f, .05f, .009f, .003f, .125f, PawsMat.Lit(T.Ink), .003f);
        }

        static void Booth(Transform t)
        {
            Material soft = PawsMat.Lit("#5B3B4B", .25f), pipe = PawsMat.Lit("#6B4757", .25f), wood = PawsMat.Lit(T.WoodDark, .25f);
            Box("Plinth", t, 0, 0, .32f, 3.0f, .24f, .50f, wood, .03f); Box("Seat", t, 0, .23f, .36f, 3.04f, .20f, .62f, soft, .08f, true);
            for (int i = 0; i < 8; i++) Box("Roll", t, (i - 3.5f) * .378f, .42f, .13f, .365f, .60f, .16f, i % 2 == 0 ? soft : pipe, .07f);
            Box("Cap", t, 0, 1.0f, .12f, 3.08f, .05f, .20f, wood, .02f);
            string[] art = { "#2F4A73", "#8C4335", "#3D6B52" };
            for (int i = 0; i < 3; i++)
            {   // 三张挂画，图案就是圆、方和爪印
                float x = (i - 1) * .86f, w = i == 1 ? .52f : .42f, h = i == 1 ? .62f : .50f, y = 1.72f - h / 2; Box("Frame", t, x, y, .02f, w, h, .04f, wood, .01f); Box("Print", t, x, y + .035f, .028f, w - .07f, h - .07f, .032f, PawsMat.Lit(art[i], .1f), .004f);
                var c = Prim.Node("Motif", t, new Vector3(x, y + h / 2, .045f), Quaternion.Euler(90, 0, 0)); Material gold = PawsMat.Lit("#A87F3C", .1f); var disc = Shapes.Turned("Motif", 36, false, true, new Vector3(.5f, 0), new Vector3(.495f, .002f));
                void Dot(float u, float v, float a, float b) => Shapes.Put("Dot", c, disc, gold, new Vector3(u, 0, -v), shadow: false).localScale = new Vector3(a, 1, b);
                if (i == 0) Dot(0, 0, .17f, .17f); else if (i == 2) Shapes.Put("Square", c, Shapes.Block(.155f, .002f, .155f, .012f, .0005f), gold, shadow: false);
                else { Dot(0, -.045f, .15f, .12f); Dot(-.10f, .040f, .055f, .075f); Dot(-.037f, .085f, .058f, .082f); Dot(.037f, .085f, .058f, .082f); Dot(.10f, .040f, .055f, .075f); }
            }
        }
    }

    /// <summary>让雨痕慢慢往下流。打开“减少晃动”时停住。</summary>
    sealed class RainDrift : MonoBehaviour
    {
        Material m; void Start() => m = GetComponent<Renderer>().sharedMaterial;
        float at;
        void Update() { if (Core.GameSettings.Current.ReduceShake) return; at = Mathf.Repeat(at + Time.deltaTime * .06f, 1f); m.SetTextureOffset("_BaseMap", new Vector2(0, at)); }
    }
}
