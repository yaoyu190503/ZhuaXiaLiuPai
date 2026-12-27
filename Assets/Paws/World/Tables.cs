using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Shared;
using static Paws.World.Props;
using T = Paws.World.WorldTuning;
using M = Paws.Shared.SeatMetrics;

namespace Paws.World
{
    /// <summary>
    /// 每个地方自己的桌子。能变的只有桌面花样、桌边和桌腿；桌高、桌宽、桌面是平的这三样都一样，牌、手和铭牌不用管坐在哪张桌子上。
    /// 桌腿要给动物的膝盖和脚留地方：贴地处离桌心不超过 .54 米，膝盖那么高的地方不超过 .62 米。桌面以下反正都在影子里，所以桌腿不投影。
    /// </summary>
    static class Tables
    {
        const float R = M.TableRadius, H = M.TableThickness, Top = M.TableTop;

        // ── 共用的零件 ──
        static Transform Turn(string n, Transform t, int seg, Material m, float y, params Vector3[] side) => Shapes.Put(n, t, Shapes.Turned(n, seg, false, false, side), m, new Vector3(0, y, 0), shadow: false);
        /// <summary>平平的桌面。tile 是贴图多少米重复一次。</summary>
        static void Flat(string n, Transform t, float r, Material m, float tile, float drop = 0, bool shadow = true) =>
            Shapes.Put("Top", t, Shapes.Cached(n, () => Shapes.Loft(Shapes.Circle(96), Shapes.Side(new Vector3(r, -.004f), new Vector3(r, 0)), false, true, null, 1 / tile)), m, new Vector3(0, Top - drop, 0), shadow: shadow);
        static void Under(Transform t, Material m) => Shapes.Put("Under", t, Shapes.Turned("TableUnder", 64, true, false, new Vector3(R - .06f, 0), new Vector3(R - .02f, .004f)), m, new Vector3(0, Top - H, 0), shadow: false);
        /// <summary>嵌在桌面上的一圈细线，只高出不到一毫米。</summary>
        static void Line(Transform t, float r, float wide, Material m) => Shapes.Put("Line", t, Shapes.Turned($"TableLine{r:F3},{wide:F4}", 96, false, false, new Vector3(r + wide / 2, -.002f), new Vector3(r + wide / 2, .0006f), new Vector3(r - wide / 2, .0006f), new Vector3(r - wide / 2, -.002f)), m, new Vector3(0, Top, 0), shadow: false);
        /// <summary>一根弯成圆圈的细杆。</summary>
        static Transform Hoop(string n, Transform t, float r, float thick, Material m, Vector3 at, int seg = 96, int round = 8) =>
            Shapes.Put(n, t, Shapes.Cached($"Hoop{r:F3},{thick:F4},{seg},{round}", () => Shapes.Loft(Shapes.Circle(seg), Enumerable.Range(0, round + 1).Select(i => { float a = (i / (float)round - .25f) * Mathf.PI * 2; return new Vector2(r + Mathf.Cos(a) * thick, Mathf.Sin(a) * thick); }).ToArray(), false, false)), m, at, shadow: false);
        static Transform Ball(Transform t, Vector3 at, Vector3 half, Material m, Quaternion? turn = null, int seg = 14)
        { var b = Shapes.Put("Ball", t, Shapes.Turned("UnitBall" + seg, seg, false, false, Enumerable.Range(0, seg / 2 + 1).Select(i => { float a = (i / (float)(seg / 2) - .5f) * Mathf.PI; return new Vector3(Mathf.Cos(a), Mathf.Sin(a)); }).ToArray()), m, at, turn, false); b.localScale = half; return b; }
        /// <summary>绕着桌心摆几份一样的东西，每份自己的 +Z 朝外。</summary>
        static void Around(Transform t, int n, float from, Action<Transform> put) { for (int i = 0; i < n; i++) put(Prim.Node("Part", t, Vector3.zero, Quaternion.Euler(0, from + 360f / n * i, 0))); }
        /// <summary>弯弯的桌腿：每个点是（离桌心，高度）。</summary>
        static void Leg(string n, Transform p, Material m, Func<float, float> thick, int seg, int rings, params Vector2[] path) => Shapes.Put(n, p, Shapes.Tube(n, path.Select(q => new Vector3(0, q.y, q.x)).ToArray(), thick, seg, rings), m, shadow: false);

        // ── 雨夜餐馆：红色塑料贴面，三道棱的钢边，一根钢柱子 ──
        public static void Diner(Transform t)
        {
            Material steel = Lit("#A9B0B6", .72f), dull = Lit("#6D747C", .5f), rubber = Lit("#1E1A22", .2f); Flat("DinerTop", t, R - .010f, Paint.Laminate("Diner", "#792E2B", "#C9AE84", "#B97C34", "#521F22", "#47757A"), .84f);
            // 钢边从上到下起伏四次，灯一照就是几道亮线
            var rib = new List<Vector3> { new Vector3(R - .030f, 0) }; for (int i = 0; i <= 24; i++) rib.Add(new Vector3(R - .0042f * (.5f + .5f * Mathf.Cos(i / 24f * 4 * Mathf.PI * 2)), .002f + i / 24f * .044f)); rib.Add(new Vector3(R - .003f, H + .0006f, .003f)); rib.Add(new Vector3(R - .0105f, H + .0006f, .001f)); rib.Add(new Vector3(R - .0110f, H - .002f));
            Shapes.Put("Edge", t, Shapes.Turned("DinerEdge", 96, false, false, rib.ToArray()), steel, new Vector3(0, Top - H, 0)); Under(t, dull);
            Turn("DinerPlate", t, 48, dull, Top - H - .035f, new Vector3(.050f, 0), new Vector3(.20f, .020f, .02f), new Vector3(.24f, .036f)); Turn("DinerPost", t, 40, steel, 0, new Vector3(.335f, .012f), new Vector3(.335f, .026f, .006f), new Vector3(.20f, .058f, .08f), new Vector3(.055f, .10f, .05f), new Vector3(.046f, .20f, .03f), new Vector3(.046f, Top - H - .02f));
            Turn("DinerFoot", t, 48, rubber, 0, new Vector3(.338f, 0), new Vector3(.342f, .006f, .003f), new Vector3(.336f, .014f)); foreach (float y in new[] { .26f, .56f }) Turn("DinerCollar", t, 32, steel, y, new Vector3(.045f, 0), new Vector3(.056f, .003f, .003f), new Vector3(.056f, .017f, .003f), new Vector3(.045f, .020f));
        }

        // ── 夜行列车：十六瓣胡桃木拼的桌面，一圈防滑铜栏，桌脚用螺栓钉在地板上 ──
        public static void Train(Transform t)
        {
            const float Inner = .690f, Outer = R - .022f; Material brass = Lit("#C2923F", .6f), dark = Lit("#54301F", .45f), iron = Lit("#34323A", .4f); var wood = Paint.Planks("TrainTable", PawsMat.Hex("#7C4A2F"), PawsMat.Hex("#46261A"), PawsMat.Hex("#B07445"), 4, .42f, true, .24f);
            Shapes.Put("Top", t, Shapes.Cached("TrainTop", () => Petals(16, Inner, Outer)), wood, new Vector3(0, Top, 0)); foreach (float r in new[] { .150f, Inner, Outer }) Line(t, r, r == Inner ? .0044f : .0030f, brass);
            Around(t, 16, 0, p => Shapes.Put("Seam", p, Shapes.Sheet(.0022f, Inner - .152f, 0), dark, new Vector3(0, Top + .0004f, (Inner + .152f) / 2), shadow: false));
            Shapes.Put("Edge", t, Shapes.Turned("TrainEdge", 96, false, false, new Vector3(R - .035f, 0), new Vector3(R - .006f, .002f, .008f), new Vector3(R, .020f, .010f), new Vector3(R, H - .010f, .008f), new Vector3(R - .010f, H, .006f), new Vector3(Outer - .001f, H)), dark, new Vector3(0, Top - H, 0)); Turn("TrainBand", t, 96, brass, Top - H, new Vector3(R - .001f, .019f), new Vector3(R + .0012f, .020f), new Vector3(R + .0012f, .028f), new Vector3(R - .001f, .029f)); Under(t, dark);
            // 车一晃杯子就滑，所以餐车的桌子都有一圈矮栏。压得很低，手臂搁在上面不碍事
            Hoop("Rail", t, R - .011f, .0026f, brass, new Vector3(0, Top + .0095f, 0)); Around(t, 32, 5.6f, p => Shapes.Put("RailPost", p, Shapes.Turned("RailPost", 8, false, false, new Vector3(.0034f, -.002f), new Vector3(.0034f, .0014f), new Vector3(.0017f, .0022f), new Vector3(.0017f, .0095f)), brass, new Vector3(0, Top, R - .011f), shadow: false));
            Turn("TrainApron", t, 72, dark, Top - H - .055f, new Vector3(R - .135f, 0), new Vector3(R - .115f, .006f, .006f), new Vector3(R - .115f, .056f)); Turn("TrainPost", t, 32, dark, 0, new Vector3(.085f, .05f), new Vector3(.060f, .10f, .03f), new Vector3(.046f, .20f, .05f), new Vector3(.066f, .34f, .08f), new Vector3(.046f, .48f, .05f), new Vector3(.070f, .60f, .03f), new Vector3(.16f, Top - H));
            Turn("TrainFoot", t, 48, iron, 0, new Vector3(.270f, 0), new Vector3(.270f, .014f, .005f), new Vector3(.225f, .020f, .008f), new Vector3(.100f, .040f, .03f), new Vector3(.080f, .075f)); foreach (float y in new[] { .070f, .205f, .465f }) Turn("TrainCollar", t, 32, brass, y, new Vector3(.046f, 0), new Vector3(y < .1f ? .086f : .058f, .004f, .004f), new Vector3(y < .1f ? .086f : .058f, .016f, .004f), new Vector3(.046f, .020f));
            Around(t, 8, 22.5f, p => Shapes.Put("Bolt", p, Shapes.Turned("Bolt", 6, false, true, new Vector3(.013f, 0), new Vector3(.013f, .008f), new Vector3(.009f, .011f)), brass, new Vector3(0, .015f, .240f), shadow: false)); Around(t, 4, 45, p => Leg("TrainBrace", p, iron, _ => .013f, 8, 14, new Vector2(.055f, .40f), new Vector2(.12f, .43f), new Vector2(.25f, .54f), new Vector2(.40f, .635f), new Vector2(.52f, Top - H - .006f)));
        }
        /// <summary>一瓣一瓣的木皮：木纹从桌心往外走，左右两瓣互为镜像；最外面一圈木纹也朝外，一小段一小段接起来。</summary>
        static Mesh Petals(int n, float inner, float outer)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); const int Bend = 6;
            for (int k = 0; k < n; k++)
            {   // 贴图上四块木板深浅不同，一瓣取一块；左右成对
                int at = v.Count, board = k / 2 % 4; for (int i = 0; i <= Bend; i++) for (int j = 0; j < 2; j++) { float s = i / (float)Bend, a = (k + s) / n * Mathf.PI * 2, r = j == 0 ? .02f : inner, across = Mathf.Sin((s - .5f) / n * Mathf.PI * 2) * r / .30f * (k % 2 == 0 ? 1 : -1); v.Add(new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r)); uv.Add(new Vector2(r + k / 2 * .37f, (board + .5f + Mathf.Clamp(across, -.47f, .47f)) / 4)); }
                for (int i = 0; i < Bend; i++) { int q = at + i * 2; tri.AddRange(new[] { q, q + 1, q + 3, q, q + 3, q + 2 }); }
            }
            const int Bits = 96; for (int k = 0; k < Bits; k++)
            { int at = v.Count, board = k / 4 % 4; for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) { float a = (k + i) / (float)Bits * Mathf.PI * 2, r = j == 0 ? inner : outer; v.Add(new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r)); uv.Add(new Vector2(j * .10f + k / 4 * .23f, (board + .04f + (k % 4 + i) / 4f * .92f) / 4)); } tri.AddRange(new[] { at, at + 1, at + 3, at, at + 3, at + 2 }); }
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        // ── 海边露台：马赛克拼的太阳和海浪，铁艺卷草桌腿 ──
        static readonly string[] Glaze = { "#A08A67", "#B98336", "#A45034", "#5E9591", "#387580", "#2B5A7C", "#243F62", "#7E382E" };   // 沙、赭、陶红、浅海、海、深海、夜海、暗红
        public static void Terrace(Transform t)
        {
            Material iron = Lit("#2E343B", .42f);
            // 缝的颜色跟着旁边的瓷片走：差得太多的话，低画质下头一转细缝就一闪一闪
            Flat("Grout", t, R - .008f, Lit("#3C4658", .5f), 1, .0018f); Flat("GroutSea", t, .735f, Lit("#37616E", .5f), 1, .0014f, false); Flat("GroutSand", t, .470f, Lit("#806A4E", .5f), 1, .0010f, false); Shapes.Put("Mosaic", t, Shapes.Cached("Mosaic", () => Mosaic(R - .012f)), Paint.Swatches("Glaze", .55f, Glaze), new Vector3(0, Top, 0), shadow: false);
            Shapes.Put("Edge", t, Shapes.Turned("TerraceEdge", 96, false, false, new Vector3(R - .030f, 0), new Vector3(R - .002f, 0, .004f), new Vector3(R, .010f, .003f), new Vector3(R - .004f, .016f, .003f), new Vector3(R - .004f, .034f, .003f), new Vector3(R, .040f, .003f), new Vector3(R - .001f, H + .0010f, .004f), new Vector3(R - .0095f, H + .0010f, .002f), new Vector3(R - .0105f, H - .003f)), iron, new Vector3(0, Top - H, 0)); Under(t, iron);
            // 桌面下面一圈小圆环，夹在两根圈里
            const float Ring = R - .15f; Hoop("BandLow", t, Ring, .0055f, iron, new Vector3(0, Top - H - .072f, 0), 72, 6); Around(t, 24, 0, p => Hoop("Loop", p, .030f, .0042f, iron, new Vector3(0, Top - H - .036f, Ring), 16, 6).localRotation = Quaternion.Euler(90, 0, 0));
            float Thin(float k) => .0125f * Mathf.Lerp(1, .45f, Mathf.InverseLerp(.80f, 1, k)); Around(t, 4, 45, p =>
            {
                Leg("ScrollLeg", p, iron, Thin, 8, 54, new Vector2(.600f, Top - H), new Vector2(.565f, .585f), new Vector2(.42f, .520f), new Vector2(.22f, .430f), new Vector2(.115f, .320f), new Vector2(.150f, .190f), new Vector2(.290f, .085f), new Vector2(.430f, .020f), new Vector2(.512f, .034f), new Vector2(.522f, .092f), new Vector2(.472f, .116f), new Vector2(.440f, .082f), new Vector2(.466f, .066f));
                Leg("ScrollLeaf", p, iron, k => .0085f * Mathf.Lerp(1, .4f, Mathf.InverseLerp(.7f, 1, k)), 7, 40, new Vector2(.165f, .395f), new Vector2(.250f, .345f), new Vector2(.345f, .345f), new Vector2(.385f, .405f), new Vector2(.340f, .450f), new Vector2(.290f, .415f), new Vector2(.315f, .385f)); Ball(p, new Vector3(0, .013f, .430f), new Vector3(.024f, .013f, .024f), iron, null, 10);
            });
            Hoop("Waist", t, .118f, .010f, iron, new Vector3(0, .318f, 0), 40); Ball(t, new Vector3(0, .318f, 0), new Vector3(.030f, .045f, .030f), Lit("#A9793A", .5f)); Around(t, 4, 45, p => Rod("Spoke", p, new Vector3(0, .318f, .02f), new Vector3(0, .318f, .118f), .006f, iron, 6)); Hoop("Foot", t, .290f, .007f, iron, new Vector3(0, .083f, 0), 56, 6);
        }
        /// <summary>一圈一圈的小瓷片。每片只有朝上的一面，四个角的法线往外撇一点，灯下看着就是鼓起来的；颜色从 Swatches 那张小图上取。</summary>
        static Mesh Mosaic(float edge)
        {
            const float Size = .0262f, Gap = .0030f, From = .112f; int rings = Mathf.RoundToInt((edge - From) / Size), id = 0; float step = (edge - From) / rings; var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); float Rand(int i) => Mathf.Repeat(Mathf.Sin((i + 1) * 12.9898f) * 43758.5453f, 1);
            for (int k = 0; k < rings; k++)
            {
                float r = From + (k + .5f) * step; int count = Mathf.Max(24, Mathf.RoundToInt(Mathf.PI * 2 * r / Size / 12) * 12); float half = Mathf.PI / count - Gap / 2 / r, deep = (step - Gap) / 2, shift = k % 2 * .5f;
                for (int i = 0; i < count; i++, id++)
                {
                    float a = (i + shift) / count * Mathf.PI * 2; int at = v.Count; var lean = new Vector3(Rand(id * 3) - .5f, 0, Rand(id * 3 + 1) - .5f) * .06f; var tint = new Vector2((Pick(r, a, k == rings - 1, i, Rand(id * 7 + 2)) + .5f) / Glaze.Length, (Mathf.Min(3, (int)(Rand(id * 5 + 3) * 4)) + .5f) / 4);
                    for (int c = 0; c < 4; c++)
                    {
                        int sr = c is 1 or 2 ? 1 : -1, sa = c < 2 ? -1 : 1; float q = a + sa * half * (1 - .07f * Rand(id * 11 + c)), w = r + sr * deep * (1 - .08f * Rand(id * 13 + c)); var o = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var side = new Vector3(o.z, 0, -o.x);
                        v.Add(new Vector3(Mathf.Sin(q) * w, 0, Mathf.Cos(q) * w)); n.Add((Vector3.up + (o * sr + side * sa) * .10f + lean).normalized); uv.Add(tint);
                    }
                    tri.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
                }
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds(); return m;
        }
        /// <summary>离桌心 r、角度 a 的那一片是什么颜色：中间是十二道光芒的太阳，外面是一层比一层深的海浪，最外面一圈花边。</summary>
        static int Pick(float r, float a, bool last, int i, float luck)
        {
            float turn = a / (Mathf.PI * 2) * 12, mid = Mathf.Abs(Mathf.Repeat(turn + .5f, 1) - .5f) * 2; bool longRay = Mathf.RoundToInt(turn) % 2 == 0;
            if (last) return 6; if (r > .735f) return i % 2 == 0 ? 0 : 2;
            if (r < .165f) return 1; if (r < Mathf.Lerp(longRay ? .455f : .335f, .190f, Mathf.Pow(mid, .75f))) return longRay ? luck < .12f ? 7 : 2 : 1;
            if (r < .470f) return 0; if (r < .495f) return 6;
            float wave = r + .020f * Mathf.Sin(a * 12); return wave < .545f ? luck < .18f ? 0 : 3 : wave < .605f ? 4 : wave < .672f ? 5 : 6;
        }

        // ── 桌游桌：大堂那张大桌和每个小游戏的桌子都是它，只差大小。夜蓝绒面，胡桃木宽边，两道金线，绕着桌子一圈爪印 ──
        /// <summary>r 是桌子半径，rim 是木边多宽。</summary>
        public static void Club(Transform t, float r, float rim)
        {
            Material felt = Lit(PlaceStyle.ClubFelt, .03f), wood = Lit(PlaceStyle.ClubWood, .42f), gold = Lit("#C0953F", .58f), print = Lit("#3D5890", .03f); string n = $"Club{r:F2}"; float k = r / R, inner = r - rim;
            Flat(n + "Felt", t, inner + .002f, felt, 1); Shapes.Put("Edge", t, Shapes.Turned(n + "Edge", 96, false, false, new Vector3(r - .035f, 0), new Vector3(r - .006f, .002f, .008f), new Vector3(r, .018f, .010f), new Vector3(r, H - .010f, .008f), new Vector3(r - .010f, H + .0005f, .006f), new Vector3(inner, H + .0005f), new Vector3(inner, H - .004f)), wood, new Vector3(0, Top - H, 0));
            Turn(n + "Under", t, 64, wood, Top - H, new Vector3(.05f, 0), new Vector3(r - .02f, 0), new Vector3(r - .02f, .004f)); Line(t, inner - .002f, .0044f, gold); Line(t, inner - .013f, .0020f, gold); Turn(n + "Band", t, 96, gold, Top - H, new Vector3(r - .001f, .021f), new Vector3(r + .0012f, .022f), new Vector3(r + .0012f, .029f), new Vector3(r - .001f, .030f));
            float walk = r > 1 ? inner - .085f : .428f; int steps = Mathf.RoundToInt(walk * Mathf.PI * 2 / .19f); for (int i = 0; i < steps; i++) { float a = i * Mathf.PI * 2 / steps, w = walk + (i % 2 == 0 ? .020f : -.020f); HallCorners.Paw(t, new Vector3(Mathf.Sin(a) * w, Top + .0002f, Mathf.Cos(a) * w), Quaternion.Euler(0, a * Mathf.Rad2Deg - 90, 0), .024f, print); }   // 两行脚印，顺时针绕着桌子走
            // 一根车出来的柱子，四只脚
            Turn(n + "Post", t, 40, wood, 0, new Vector3(.070f * k, .10f), new Vector3(.092f * k, .13f, .02f), new Vector3(.092f * k, .27f, .03f), new Vector3(.055f * k, .36f, .05f), new Vector3(.072f * k, .52f, .05f), new Vector3(.058f * k, .60f, .02f), new Vector3(.20f * k, Top - H)); foreach (var q in new[] { new Vector2(.115f, .092f), new Vector2(.270f, .094f), new Vector2(.590f, .066f) }) Turn(n + "Collar" + q.x, t, 40, gold, q.x, new Vector3(q.y * k - .012f, 0), new Vector3(q.y * k, .003f, .004f), new Vector3(q.y * k, .013f, .004f), new Vector3(q.y * k - .012f, .016f));
            Around(t, 4, 45, p => { Leg(n + "Foot", p, wood, q => Mathf.Lerp(.040f, .024f, q) * Mathf.Lerp(1, k, .5f), 12, 20, new Vector2(.06f * k, .215f), new Vector2(.17f * k, .225f), new Vector2(.29f * k, .150f), new Vector2(.40f * k, .055f), new Vector2(.47f * k, .040f)); Ball(p, new Vector3(0, .028f, .475f * k), new Vector3(.034f, .028f, .040f), gold); });
        }

        // ── 老酒店：墨绿大理石镶金线，边上一圈金珠子，四条腿踩着狮爪 ──
        public static void Hotel(Transform t)
        {
            Material gold = Lit("#C0953F", .58f), wood = Lit("#4A2A20", .42f), stone = Paint.Marble("Hotel", "#2C4F45", "#19302D", "#A9BDA6", "#B8964E");
            Shapes.Put("Top", t, Shapes.Cached("HotelTop", () => Shapes.Loft(Shapes.Circle(96), Shapes.Side(new Vector3(R - .014f, .020f), new Vector3(R, .024f, .006f), new Vector3(R, H, .012f), new Vector3(R - .02f, H)), false, true, null, .5f / R)), stone, new Vector3(0, Top - H, 0)); Under(t, wood);
            foreach (float r in new[] { .148f, .290f, .312f, .776f }) Line(t, r, r is .290f or .776f ? .0042f : .0022f, gold); Around(t, 24, 7.5f, p => Shapes.Put("Lozenge", p, Shapes.Turned("Lozenge", 4, false, true, new Vector3(.0066f, -.002f), new Vector3(.0066f, .0002f), new Vector3(.0050f, .0008f)), gold, new Vector3(0, Top, .301f), Quaternion.Euler(0, 45, 0), false));
            // 牌堆外面一圈八片尖尖的花瓣，每片由左右两条弯弯的金线合起来
            Around(t, 8, 22.5f, p => { foreach (int s in new[] { -1, 1 }) Shapes.Put("Petal", p, Shapes.Grid("HotelPetal" + s, 1, 20, (u, v) => { float q = v * 2 - 1; return new Vector3(s * .036f * (1 - q * q) - .0011f * (u * 2 - 1), 0, .220f + q * .064f); }), gold, new Vector3(0, Top + .0005f, 0), shadow: false); });
            Turn("HotelBand", t, 96, gold, Top - H, new Vector3(R - .040f, -.004f), new Vector3(R - .018f, -.002f, .005f), new Vector3(R - .012f, .008f, .006f), new Vector3(R - .018f, .021f)); Around(t, 88, 0, p => Ball(p, new Vector3(0, Top - H + .0095f, R - .013f), new Vector3(.0115f, .0085f, .0095f), gold, null, 6));
            Turn("HotelApron", t, 72, wood, Top - H - .070f, new Vector3(R - .150f, .004f), new Vector3(R - .128f, 0, .006f), new Vector3(R - .110f, .030f, .03f), new Vector3(R - .085f, .068f)); Turn("HotelApronLine", t, 72, gold, Top - H - .070f, new Vector3(R - .134f, -.002f), new Vector3(R - .126f, .002f, .003f), new Vector3(R - .122f, .010f));
            // 柱身有一道道竖槽
            Shapes.Put("Column", t, Shapes.Cached("HotelColumn", () => Shapes.Loft(Shapes.Circle(72), Shapes.Side(new Vector3(.060f, .250f), new Vector3(.090f, .275f, .015f), new Vector3(.098f, .330f, .03f), new Vector3(.060f, .400f, .04f), new Vector3(.052f, .520f, .04f), new Vector3(.075f, .585f, .02f), new Vector3(.19f, Top - H)), false, false, p => { float a = Mathf.Atan2(p.z, p.x), k = 1 - .10f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 6)), 3) * Mathf.SmoothStep(0, 1, (p.y - .39f) / .03f) * Mathf.SmoothStep(0, 1, (.56f - p.y) / .03f); return new Vector3(p.x * k, p.y, p.z * k); })), wood, shadow: false);
            foreach (var q in new[] { new Vector2(.266f, .091f), new Vector2(.388f, .066f), new Vector2(.566f, .070f) }) Turn("HotelCollar" + q.x, t, 40, gold, q.x, new Vector3(q.y - .012f, 0), new Vector3(q.y, .003f, .004f), new Vector3(q.y, .013f, .004f), new Vector3(q.y - .012f, .016f)); Ball(t, new Vector3(0, .235f, 0), new Vector3(.040f, .040f, .040f), gold);
            Around(t, 4, 45, p =>
            {
                Leg("LionLeg", p, wood, k => Mathf.Lerp(.040f, .021f, Mathf.Pow(k, .7f)), 12, 26, new Vector2(.050f, .300f), new Vector2(.130f, .335f), new Vector2(.235f, .305f), new Vector2(.300f, .200f), new Vector2(.345f, .110f), new Vector2(.415f, .062f)); Ball(p, new Vector3(0, .318f, .185f), new Vector3(.030f, .022f, .040f), gold, Quaternion.Euler(8, 0, 0), 12);
                // 狮爪：脚背、四根脚趾，每根脚趾前面一片指甲
                Ball(p, new Vector3(0, .044f, .425f), new Vector3(.040f, .036f, .050f), gold); for (int i = 0; i < 4; i++) { float x = (i - 1.5f) * .0215f, z = .462f - Mathf.Abs(i - 1.5f) * .0085f; var turn = Quaternion.Euler(0, (i - 1.5f) * 9, 0); Ball(p, new Vector3(x, .022f, z), new Vector3(.0125f, .021f, .026f), gold, turn, 10); Ball(p, new Vector3(x * 1.05f, .012f, z + .024f), new Vector3(.0045f, .008f, .012f), wood, turn, 8); }
            });
        }
    }
}
