using UnityEngine;
using Paws.Core;
using Paws.Shared;
using static Paws.World.Props;
using T = Paws.World.WorldTuning;

namespace Paws.World
{
    /// <summary>大堂这间屋子：墙、地、天花板、柱子、中间的圆沙发、门口、前台和更衣镜。北边（+Z）是四扇门，西边（-X）是牌厅，东边（+X）是商店和筹码柜台，南边是进来的大门。</summary>
    static class HotelHall
    {
        public const float X = 8f, Z = 6f, Top = 4.5f; internal static readonly Color Gilt = PawsMat.Hex("#E9C878"), Pale = PawsMat.Hex("#EFE3C8");
        internal static Material Gold => Lit("#B58B3E", .5f); internal static Material Dark => Lit("#4A3029", .25f);

        public static void Build(HallView v)
        {
            var r = v.Root; Shell(v, r); Middle(v, Prim.Node("Middle", r)); Entrance(v, Prim.Node("Entrance", r, new Vector3(0, 0, -Z)));
            var desk = Prim.Node("Reception", r, new Vector3(3.95f, 0, -Z)); GrandHotel.Desk(desk); SignBoard(v, desk, 0, 2.55f, .10f, 1.5f, .34f, () => Lang.T(/*zh*/"前台")); v.Solid(desk, 0, .60f, 2.9f, 1.15f); v.Spot(HallDo.Desk, "", desk, new Vector3(-1.1f, 0, 1.18f), new Vector3(1.1f, 0, 1.18f)); Glow(desk, new Vector3(0, 2.05f, 1.35f), 4.2f, 2.2f, "#FFD9A0"); Shapes.Weld("HallDesk", desk);
            Dressing(v, Prim.Node("Dressing", r, new Vector3(-3.95f, 0, -Z)));
            // 整间屋子的主光：从高处斜着照下来，影子短而软。墙和天花板不挡它
            var sun = Prim.Node("Sun", r, new Vector3(0, 4, 0), Quaternion.Euler(64, 24, 0)).gameObject.AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, .90f, .76f); sun.intensity = .78f; sun.shadows = LightShadows.Soft; sun.shadowStrength = .62f; sun.shadowBias = .4f; sun.shadowNormalBias = .4f;
        }

        internal static Light Glow(Transform on, Vector3 at, float range, float power, string hex, bool small = false) => PendantLamp.Point(small ? "Small" : "Lamp", on, at, range, power, PawsMat.Hex(hex));
        /// <summary>挂在墙上的招牌：深底、金边、金字。y 是下沿。</summary>
        internal static void SignBoard(HallView v, Transform t, float x, float y, float z, float w, float h, System.Func<string> say)
        {
            Box("SignEdge", t, x, y, z, w, h, .05f, Gold, .02f); Box("SignFace", t, x, y + .022f, z + .012f, w - .05f, h - .044f, .05f, Lit("#241A20", .3f), .015f); v.Sign(t, new Vector3(x, y + h / 2, z + .040f), w - .16f, h * .62f, Gilt, say);
        }

        static void Shell(HallView v, Transform r)
        {
            // 地砖分成一块块，每块各自算灯光，灯多了也不会丢
            var floor = Prim.Node("Floor", r); var marble = Paint.Tiles("Hall", "#3A4C4E", "#8C8272", "#9A7A40", .45f, 34); for (int i = 0; i < 4; i++) for (int k = 0; k < 3; k++) Shapes.Put("Tiles", floor, Shapes.Sheet(4, 4, 2f), marble, new Vector3(-6 + i * 4, 0, -4 + k * 4), shadow: false);
            var rugs = Prim.Node("Rugs", r); Runner(rugs, 0, -3.55f, 1.7f, 2.9f, 0); Runner(rugs, 0, 3.55f, 1.7f, 1.5f, 0); Runner(rugs, 3.75f, .6f, 1.5f, 2.7f, 90); Runner(rugs, -2.75f, .6f, 1.5f, .8f, 90); Runner(rugs, 0, 4.95f, 1.5f, 14.4f, 90, .0015f);
            Shapes.Put("Round", rugs, Shapes.Turned("HallRound", 72, false, true, new Vector3(2.35f, 0), new Vector3(2.35f, .007f)), Lit("#4A1E28", 0), new Vector3(0, .003f, .6f), shadow: false); foreach (float q in new[] { 2.24f, 2.12f }) Shapes.Put("Line", rugs, Shapes.Turned("HallRoundLine" + q, 72, false, false, new Vector3(q, 0), new Vector3(q, .0085f), new Vector3(q - (q > 2.2f ? .05f : .015f), .0085f), new Vector3(q - (q > 2.2f ? .05f : .015f), 0)), Lit("#A07A3A", 0), new Vector3(0, .003f, .6f), shadow: false);
            Shapes.Weld("HallRugs", rugs);

            var up = Prim.Node("Ceiling", r); Material plaster = Lit("#847A68", .05f), beam = Lit("#6E6353", .05f), gold = Gold; for (int i = 0; i < 4; i++) for (int k = 0; k < 3; k++) Shapes.Put("Plaster", up, Shapes.Sheet(4, 4, 0), plaster, new Vector3(-6 + i * 4, Top, -4 + k * 4), Quaternion.Euler(180, 0, 0), false);
            var beams = Prim.Node("Beams", r); foreach (float x in new[] { -4f, 0, 4 }) { Box("Beam", beams, x, Top - .20f, 0, .34f, .24f, Z * 2, beam, .03f); Box("Gilt", beams, x, Top - .215f, 0, .10f, .02f, Z * 2, gold, .008f); } foreach (float z in new[] { -2f, 2 }) { Box("Beam", beams, 0, Top - .20f, z, X * 2, .24f, .34f, beam, .03f); Box("Gilt", beams, 0, Top - .215f, z, X * 2, .02f, .10f, gold, .008f); }
            for (int i = 0; i < 4; i++) for (int k = 0; k < 3; k++) foreach (float q in new[] { .62f, .36f }) Shapes.Put("Rose", beams, Shapes.Turned("HallRose" + q, 40, false, false, new Vector3(q, 0), new Vector3(q - .02f, -.04f, .02f), new Vector3(q - .07f, -.04f, .02f), new Vector3(q - .09f, 0)), q > .5f ? beam : gold, new Vector3(-6 + i * 4, Top, -4 + k * 4), shadow: false); Shapes.Weld("HallBeams", beams);

            var north = Wall(r, "North", new Vector3(0, 0, Z), 180, X * 2); var south = Wall(r, "South", new Vector3(0, 0, -Z), 0, X * 2); var east = Wall(r, "East", new Vector3(X, 0, 0), -90, Z * 2); var west = Wall(r, "West", new Vector3(-X, 0, 0), 90, Z * 2);
            foreach (var q in new[] { new Vector3(6.9f, 2.5f, -5.1f), new Vector3(-6.7f, 2.5f, -5.0f), new Vector3(6.7f, 2.6f, .2f), new Vector3(-6.6f, 2.6f, 4.6f), new Vector3(-6.6f, 2.7f, -.4f) }) Glow(r, q, 4.6f, 1.7f, "#FFD6A0", true);
            GrandHotel.Fireplace(west, Top); Box("Frieze", west, 0, 3.42f, .15f, 1.98f, Top - 3.58f, .31f, Lit("#7E7462", .05f), .01f); Box("BreastRail", west, 0, 3.39f, .16f, 2.03f, .07f, .36f, Dark, .02f); Box("BreastGold", west, 0, 3.462f, .16f, 2.01f, .014f, .345f, Gold, .005f); foreach (int s in new[] { -1, 1 }) { GrandHotel.TallWindow(west, s * 3.9f); GrandHotel.TallWindow(south, s * 1.95f); } GrandHotel.Picture(west, 2.05f, 1.55f, 1.15f, .92f); GrandHotel.Picture(west, -2.05f, 1.55f, 1.15f, .92f); GrandHotel.Picture(east, .35f, 1.70f, .95f, .80f);
            foreach (int s in new[] { -1, 1 }) Sconce(south, s * 6.9f, 1.95f, gold, 1.05f, "#F5C274"); Sconce(east, -4.6f, 1.95f, gold, 1.05f, "#F5C274"); Sconce(east, 5.35f, 1.95f, gold, 1.05f, "#F5C274");
            Shapes.Weld("HallNorth", north); Shapes.Weld("HallSouth", south); Shapes.Weld("HallEast", east); Shapes.Weld("HallWest", west);
            v.Map.Wall(new Vector2(-X, -Z), new Vector2(X, -Z), .3f).Wall(new Vector2(-X, Z), new Vector2(X, Z), .3f).Wall(new Vector2(-X, -Z), new Vector2(-X, Z), .3f).Wall(new Vector2(X, -Z), new Vector2(X, Z), .3f); v.Solid(west, 0, .42f, 1.95f, .84f);

            var posts = Prim.Node("Columns", r); foreach (float x in new[] { -2.35f, 2.35f }) foreach (float z in new[] { -3.3f, 3.75f }) { Column(posts, new Vector3(x, 0, z)); v.Map.Round(x, z, .27f); } Shapes.Weld("HallColumns", posts);
            var green = Prim.Node("Plants", r); foreach (var p in new[] { new Vector4(-7.45f, -5.45f, 1.25f, 2), new Vector4(7.45f, -5.45f, 1.25f, 4), new Vector4(7.45f, .55f, 1.05f, 6), new Vector4(-1.02f, -5.5f, 1.05f, 8), new Vector4(1.02f, -5.5f, 1.05f, 9) }) { Plant(green, new Vector3(p.x, 0, p.y), p.z, 1, p.w > 7 ? "#34507A" : "#8A6A34", (int)p.w); v.Map.Round(p.x, p.y, .24f * p.z); } Shapes.Weld("HallPlants", green);
        }

        /// <summary>长条地毯，两边各一道金线。</summary>
        static void Runner(Transform p, float x, float z, float w, float l, float yaw, float up = 0)
        {
            var t = Prim.Node("Runner", p, new Vector3(x, up, z), Quaternion.Euler(0, yaw, 0)); Box("Cloth", t, 0, 0, 0, w, .005f, l, Lit("#4A1E28", 0), .01f); foreach (int s in new[] { -1, 1 }) { Box("Line", t, s * (w / 2 - .09f), .001f, 0, .045f, .0055f, l, Lit("#A07A3A", 0), .004f); Box("Thin", t, s * (w / 2 - .16f), .001f, 0, .014f, .0055f, l, Lit("#A07A3A", 0), .004f); }
        }

        static Transform Wall(Transform p, string n, Vector3 at, float yaw, float w)
        {
            var t = Prim.Node(n, p, at, Quaternion.Euler(0, yaw, 0)); Material dark = Dark, panel = Lit("#624036", .25f), gold = Gold, frieze = Lit("#7E7462", .05f); var paper = Paint.Fans("Hall" + w, "#3C665A", "#6E8A66"); const float Rail = 3.42f; paper.SetTextureScale("_BaseMap", new Vector2(w / 1.5f, Rail / 1.5f));
            int part = Mathf.RoundToInt(w / 4); for (int i = 0; i < part; i++) { float a = (float)i / part, b = (i + 1f) / part; var m = Shapes.Cached($"HallPaper{w}{i}", () => { var g = Object.Instantiate(Shapes.Grid($"HallPaperBase{w}{i}", 1, 1, (u, k) => new Vector3((Mathf.Lerp(a, b, u) - .5f) * w, k * Rail, 0))); g.uv = new[] { new Vector2(a, 0), new Vector2(b, 0), new Vector2(a, 1), new Vector2(b, 1) }; return g; }); Shapes.Put("Paper", t, m, paper, shadow: false); }
            Box("Frieze", t, 0, Rail, .015f, w, Top - Rail, .03f, frieze, .004f); Box("PictureRail", t, 0, Rail - .03f, .04f, w, .07f, .08f, dark, .02f); Box("RailGold", t, 0, Rail + .042f, .035f, w, .014f, .06f, gold, .005f);
            Box("Wainscot", t, 0, 0, .025f, w, .96f, .05f, dark, .004f); Box("Dado", t, 0, .95f, .04f, w, .055f, .08f, dark, .02f); Box("DadoGold", t, 0, 1.005f, .035f, w, .014f, .06f, gold, .005f); Box("Skirting", t, 0, 0, .045f, w, .16f, .09f, dark, .02f); Box("Cornice", t, 0, Top - .16f, .08f, w, .16f, .16f, Lit("#93886F", .05f), .06f); Box("CorniceGold", t, 0, Top - .20f, .05f, w, .025f, .10f, gold, .01f);
            int c = Mathf.RoundToInt(w / .78f); for (int i = 0; i < c; i++) Box("Inset", t, (i + .5f - c / 2f) * w / c, .24f, .055f, w / c - .16f, .60f, .014f, panel, .01f); int d = Mathf.RoundToInt(w / 1.35f); for (int i = 0; i < d; i++) Shapes.Put("Fan", t, Shapes.Turned("FriezeGem", 4, false, true, new Vector3(.15f, 0), new Vector3(.15f, .010f), new Vector3(.11f, .022f), new Vector3(.02f, .022f)), i % 2 == 0 ? gold : dark, new Vector3((i + .5f - d / 2f) * w / d, Rail + .50f, .026f), Quaternion.Euler(90, 0, 0), false).localScale = new Vector3(i % 2 == 0 ? 1.7f : 1.1f, 1, i % 2 == 0 ? .95f : .62f);
            foreach (float y in new[] { .17f, .83f }) Box("FriezeLine", t, 0, Rail + y, .032f, w, .012f, .012f, gold, .004f); return t;
        }
        static void Column(Transform p, Vector3 at)
        {
            var t = Prim.Node("Column", p, at); Material stone = Lit("#A2957C", .42f), gold = Gold; Box("Plinth", t, 0, 0, 0, .54f, .22f, .54f, Lit("#3A2A28", .3f), .02f); Shapes.Put("Base", t, Shapes.Turned("HallColumnBase", 40, false, false, new Vector3(.26f, .22f), new Vector3(.27f, .27f, .03f), new Vector3(.225f, .31f, .02f), new Vector3(.235f, .35f, .02f), new Vector3(.20f, .38f)), gold, shadow: false);
            Shapes.Put("Shaft", t, Shapes.Cached("HallShaft", () => Shapes.Loft(Shapes.Circle(80), Shapes.Side(new Vector3(.205f, .36f), new Vector3(.205f, 1.4f, .2f), new Vector3(.180f, Top - .62f)), false, false, q => { float a = Mathf.Atan2(q.z, q.x), k = 1 - .055f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 8)), 4); return new Vector3(q.x * k, q.y, q.z * k); })), stone);
            Shapes.Put("Cap", t, Shapes.Turned("HallColumnCap", 40, false, false, new Vector3(.19f, Top - .66f), new Vector3(.205f, Top - .63f, .01f), new Vector3(.195f, Top - .59f, .01f), new Vector3(.21f, Top - .50f, .04f), new Vector3(.30f, Top - .36f)), gold, shadow: false); Box("Abacus", t, 0, Top - .37f, 0, .62f, .11f, .62f, stone, .03f);
        }

        /// <summary>中间：一圈红丝绒的圆沙发，当中立着一大盆棕榈；头顶大吊灯；沙发前面一块“今晚玩什么”。</summary>
        static void Middle(HallView v, Transform t)
        {
            var c = Prim.Node("Sofa", t, new Vector3(0, 0, .6f)); Material red = Lit("#7A2430", .10f), wood = Lit("#3E2520", .35f), gold = Gold;
            Shapes.Put("Foot", c, Shapes.Turned("SofaFoot", 56, false, false, new Vector3(.94f, 0), new Vector3(.96f, 0, .01f), new Vector3(.96f, .12f, .02f), new Vector3(.90f, .16f)), wood); Shapes.Put("FootLine", c, Shapes.Turned("SofaLine", 56, false, false, new Vector3(.962f, .085f), new Vector3(.972f, .09f, .003f), new Vector3(.972f, .105f, .003f), new Vector3(.962f, .11f)), gold, shadow: false);
            var seat = Shapes.Cached("SofaSeat", () => Shapes.Loft(Shapes.Circle(96), Shapes.Side(new Vector3(.93f, .15f), new Vector3(1.03f, .18f, .05f), new Vector3(1.03f, .43f, .09f), new Vector3(.55f, .46f, .05f), new Vector3(.50f, .44f)), false, false, q => { float a = Mathf.Atan2(q.z, q.x), k = 1 - .022f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 6)), 14); return new Vector3(q.x * k, q.y - (1 - k) * .5f, q.z * k); })); Shapes.Put("Seat", c, seat, red);
            var back = Shapes.Cached("SofaBack", () => Shapes.Loft(Shapes.Circle(96), Shapes.Side(new Vector3(.60f, .42f), new Vector3(.58f, .50f, .04f), new Vector3(.42f, .96f, .10f), new Vector3(.34f, .98f, .03f), new Vector3(.32f, .92f)), false, false, q => { float a = Mathf.Atan2(q.z, q.x), k = 1 - .030f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 6)), 10); return new Vector3(q.x * k, q.y, q.z * k); })); Shapes.Put("Back", c, back, red); Shapes.Put("Crown", c, Shapes.Turned("SofaCrown", 48, false, true, new Vector3(.36f, .955f), new Vector3(.37f, .99f, .01f), new Vector3(.30f, 1.01f, .01f), new Vector3(.20f, 1.0f)), wood, shadow: false);
            Plant(c, new Vector3(0, .98f, 0), 1.35f, 1, "#9A7434", 3); v.Map.Round(0, .6f, 1.03f); for (int i = 0; i < 8; i++) { float a = i * 45 + 22.5f; v.Seat(c, Quaternion.Euler(0, a, 0) * Vector3.forward * .80f, a, .445f).Knee = .33f; } Grand(t, new Vector3(0, 3.30f, .6f)); Glow(t, new Vector3(0, 2.75f, .6f), 7.5f, 5.2f, "#FFE0AE");

            var b = Prim.Node("Easel", t, new Vector3(1.72f, 0, -2.25f), Quaternion.Euler(0, 217, 0)); foreach (int s in new[] { -1, 1 }) Rod("Leg", b, new Vector3(s * .46f, 0, .06f), new Vector3(s * .22f, 1.86f, -.16f), .018f, wood); Rod("Prop", b, new Vector3(0, 0, -.50f), new Vector3(0, 1.72f, -.15f), .016f, wood); Box("Ledge", b, 0, .66f, .07f, .98f, .035f, .09f, wood, .01f);
            var face = Prim.Node("Face", b, new Vector3(0, .69f, .035f), Quaternion.Euler(-5.5f, 0, 0)); Box("Frame", face, 0, 0, 0, .96f, 1.06f, .035f, gold, .015f); Box("Slate", face, 0, .035f, .010f, .89f, .99f, .035f, Lit("#1E2A2A", .12f), .008f);
            v.Sign(face, new Vector3(0, .90f, .030f), .78f, .125f, Gilt, () => Lang.T(/*zh*/"今晚玩什么？")); Box("Rule", face, 0, .805f, .029f, .62f, .006f, .003f, gold, .001f); int n = 0;
            float step = Mathf.Min(.195f, .60f / GameCatalog.All.Count), tall = step / .195f; foreach (var g in GameCatalog.All) { float y = .69f - n++ * step; v.Sign(face, new Vector3(0, y, .030f), .80f, .100f * tall, g.Ready ? Pale : PawsMat.Hex("#9FB0A6"), () => Lang.T(g.Name)); v.Sign(face, new Vector3(0, y - .080f * tall, .030f), .80f, .056f * tall, g.Ready ? PawsMat.Hex("#D9A860") : PawsMat.Hex("#7F9088"), () => g.Ready ? Lang.T(g.Hint) : Lang.T(/*zh*/"还在筹备"), false); }
            v.Solid(b, 0, -.10f, .98f, .62f); v.Spot(HallDo.Game, GameCatalog.Paws, b, new Vector3(-.3f, 0, .2f), new Vector3(.3f, 0, .2f), 1.5f); PendantLamp.Spot("Lamp", t, new Vector3(.75f, 3.7f, -3.5f), new Vector3(.95f, -2.5f, 1.25f), 24, 46, 5.5f, 9f, PawsMat.Hex("#FFE6BE")); Shapes.Weld("HallMiddle", t);
        }
        /// <summary>两层的大吊灯，挂着一串串水晶。</summary>
        static void Grand(Transform p, Vector3 at)
        {
            var t = Prim.Node("Chandelier", p, at); Material gold = Lit("#B58B3E", .3f), glass = T.Glow("#F6E6C4", .55f); Rod("Chain", t, new Vector3(0, .45f, 0), new Vector3(0, Top - at.y, 0), .013f, gold, 8);
            Shapes.Put("Hub", t, Shapes.Turned("GrandHub", 28, true, true, new Vector3(.012f, -.36f), new Vector3(.075f, -.30f, .05f), new Vector3(.040f, -.16f, .05f), new Vector3(.095f, -.04f, .05f), new Vector3(.045f, .18f, .06f), new Vector3(.070f, .34f, .04f), new Vector3(.012f, .48f)), gold, shadow: false);
            void Ring(float r, float y, int n, float size)
            {
                Shapes.Put("Ring", t, Shapes.Turned($"GrandRing{r}", 64, false, false, new Vector3(r, y - .016f), new Vector3(r + .018f, y, .012f), new Vector3(r, y + .016f, .01f), new Vector3(r - .018f, y, .012f), new Vector3(r, y - .016f)), gold, shadow: false);
                for (int i = 0; i < n; i++)
                {
                    float a = (i + .5f) / n * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var o = d * r + Vector3.up * y; Rod("Arm", t, d * .05f + Vector3.up * (y - .02f), o, .009f, gold, 6); Rod("Candle", t, o, o + Vector3.up * .10f * size, .014f * size, Lit("#E2D6BC", .2f), 8);
                    Shapes.Put("Flame", t, Shapes.Turned("CandleBulb", 10, true, true, new Vector3(.004f, 0), new Vector3(.018f, .012f, .012f), new Vector3(.012f, .040f, .014f), new Vector3(.002f, .062f)), T.Glow("#FFD98A", 1.6f), o + Vector3.up * .10f * size, shadow: false).localScale = Vector3.one * 1.35f * size;
                    for (int k = 0; k < 3; k++) { float b = a + (k - 1) / 3f / n * Mathf.PI * 2; var e = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * r + Vector3.up * (y - .03f); Shapes.Put("Drop", t, Shapes.Turned("Drop", 6, true, true, new Vector3(.002f, -.07f), new Vector3(.013f, -.035f, .012f), new Vector3(.003f, 0)), glass, e - Vector3.up * (k == 1 ? .035f : 0), shadow: false); }
                }
            }
            Ring(.98f, -.06f, 14, 1); Ring(.58f, .20f, 8, .9f); for (int i = 0; i < 14; i++) { float a = i / 14f * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); for (int k = 1; k < 6; k++) { float u = k / 6f; Shapes.Put("Bead", t, Shapes.Turned("Drop", 6, true, true, new Vector3(.002f, -.07f), new Vector3(.013f, -.035f, .012f), new Vector3(.003f, 0)), glass, d * Mathf.Lerp(.98f, .10f, u) + Vector3.up * (Mathf.Lerp(-.06f, -.30f, u) - .10f * Mathf.Sin(u * Mathf.PI)), shadow: false).localScale = Vector3.one * .7f; } }
        }

        static void Entrance(HallView v, Transform t)
        {
            GrandHotel.Doors(t); SignBoard(v, t, 0, 2.80f, .12f, 1.9f, .36f, () => Lang.T(/*zh*/"爪下大酒店")); v.Spot(HallDo.Leave, "", t, new Vector3(-.5f, 0, .18f), new Vector3(.5f, 0, .18f), 1.05f); Glow(t, new Vector3(0, 2.35f, 1.1f), 4.4f, 2.0f, "#FFC98C"); Shapes.Weld("HallEntrance", t);
        }

        /// <summary>更衣镜：一面照得出全身的大镜子，一圈灯泡，旁边挂着衣服和帽子。</summary>
        static void Dressing(HallView v, Transform t)
        {
            const float W = 1.42f, H = 2.02f, Y = .16f; Material gold = Gold, wood = Lit("#3E2520", .35f); Box("Frame", t, 0, Y - .12f, .10f, W + .26f, H + .24f, .12f, wood, .05f); Box("Gilt", t, 0, Y - .04f, .125f, W + .08f, H + .08f, .10f, gold, .02f); v.Mirror = MirrorView.Create(t, new Vector3(0, Y + H / 2, .182f), W, H);
            for (int i = 0; i < 9; i++) foreach (int s in new[] { -1, 1 }) Bulb(t, new Vector3(s * (W / 2 + .085f), Y + .06f + i * (H - .10f) / 8, .165f)); for (int i = 0; i < 6; i++) Bulb(t, new Vector3((i - 2.5f) * W / 6, Y + H + .055f, .165f));
            SignBoard(v, t, 0, Y + H + .22f, .10f, 1.35f, .32f, () => Lang.T(/*zh*/"更衣镜")); Shapes.Put("Mat", t, Shapes.Turned("DressRug", 48, false, true, new Vector3(.72f, 0), new Vector3(.72f, .007f)), Lit("#2F5A52", 0), new Vector3(0, .001f, 1.05f), shadow: false); Shapes.Put("MatLine", t, Shapes.Turned("DressRugLine", 48, false, false, new Vector3(.66f, 0), new Vector3(.66f, .0085f), new Vector3(.63f, .0085f), new Vector3(.63f, 0)), Lit("#A07A3A", 0), new Vector3(0, .001f, 1.05f), shadow: false);
            // 一架衣服：横杆、七件挂着的衣服、上头几顶帽子
            var rack = Prim.Node("Rack", t, new Vector3(-1.75f, 0, .46f)); foreach (int s in new[] { -1, 1 }) { Rod("Post", rack, new Vector3(s * .56f, .04f, 0), new Vector3(s * .56f, 1.62f, 0), .016f, gold); Rod("Foot", rack, new Vector3(s * .56f, .03f, -.22f), new Vector3(s * .56f, .03f, .22f), .018f, gold); } Rod("Bar", rack, new Vector3(-.60f, 1.60f, 0), new Vector3(.60f, 1.60f, 0), .014f, gold);
            string[] cloth = { "#7A2430", "#2F5A52", "#C99A46", "#3B5480", "#2A2430", "#8A5E7A", "#B8683C" }; for (int i = 0; i < 7; i++)
            {
                float x = (i - 3) * .150f, l = .70f + .16f * (i * 5 % 4) / 3f; Rod("Hook", rack, new Vector3(x, 1.52f, 0), new Vector3(x, 1.612f, 0), .005f, gold, 6); int k = i; Shapes.Put("Coat", rack, Shapes.Cached("RackCoat" + i, () => Shapes.Loft(Shapes.RoundRect(.055f, .36f, .026f, 4, 1), Shapes.Side(new Vector3(-.004f, 0), new Vector3(.004f, 0, .008f), new Vector3(0, l - .10f, .05f), new Vector3(-.02f, l)), true, true, q => { float u = q.y / l; return new Vector3(q.x + .010f * Mathf.Sin(q.z * 26 + k) * (1 - u), q.y, q.z * Mathf.Lerp(1.05f, u > .86f ? .55f : .92f, u)); })), Lit(cloth[i], .08f), new Vector3(x, 1.53f - l, 0));
            }
            foreach (var h in new[] { new Vector4(-.34f, .10f, .085f, 0), new Vector4(.02f, .16f, .09f, 1), new Vector4(.38f, .07f, .10f, 2) }) Shapes.Put("Hat", rack, Shapes.Turned($"RackHat{h.x}", 28, true, true, new Vector3(h.z * 1.6f, 0), new Vector3(h.z * 1.65f, .006f, .004f), new Vector3(h.z, .014f, .01f), new Vector3(h.z * .94f, h.y, .02f), new Vector3(.01f, h.y + .004f)), Lit(cloth[(int)h.w * 2], .1f), new Vector3(h.x, 1.625f, 0));
            v.Solid(rack, 0, 0, 1.25f, .50f); v.Solid(t, 0, .10f, W + .3f, .30f); v.Spot(HallDo.Mirror, "", t, new Vector3(-.5f, 0, .2f), new Vector3(.5f, 0, .2f), 1.9f); Glow(t, new Vector3(0, 2.0f, 1.55f), 3.8f, 2.6f, "#FFE2B8"); Shapes.Weld("HallDressing", t);
        }
        static void Bulb(Transform t, Vector3 at) => Shapes.Put("Bulb", t, Shapes.Turned("VanityBulb", 12, true, true, new Vector3(.006f, -.024f), new Vector3(.026f, -.012f, .014f), new Vector3(.026f, .012f, .014f), new Vector3(.006f, .024f)), T.Glow("#FFE3B0", 1.35f), at, shadow: false);
    }
}
