using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Core;
using Paws.Shared;
using T = Paws.World.WorldTuning;

namespace Paws.World
{
    /// <summary>
    /// 一个地方长什么样：用哪张桌子、桌垫和椅子的颜色、天花板多高、外壳怎么搭。桌子的大小、座位和桌面上那盏灯每个地方都一样，
    /// 牌和脸一样亮，换地方只换心情，不影响输赢。
    /// </summary>
    sealed class PlaceStyle
    {
        public string Id; public float Ceiling = T.Ceiling; public Color Frame, Mat, MatTrim, MatPrint; public float FrameShine = .3f; public Color[] Cushions; public Action<Transform> Shell, Table;

        static Color H(string hex) => PawsMat.Hex(hex); static Color[] Many(params string[] hex) => hex.Select(PawsMat.Hex).ToArray();
        static readonly Dictionary<string, PlaceStyle> all = new[]
        {
            new PlaceStyle { Id = PlaceCatalog.Diner, Frame = H("#8D959C"), FrameShine = .65f, Mat = T.Mat, MatTrim = T.MatTrim, MatPrint = T.MatPrint, Cushions = T.Cushions, Shell = Diner.Build, Table = Tables.Diner },
            new PlaceStyle { Id = PlaceCatalog.Train, Ceiling = TrainCar.Top, Frame = H("#43231A"), Mat = H("#34594C"), MatTrim = H("#D0AE6C"), MatPrint = H("#5F8573"), Cushions = Many("#2F5A52", "#7A3440", "#3B5480", "#8A6A34", "#4E4A6E", "#5F7A4A"), Shell = TrainCar.Build, Table = Tables.Train },
            new PlaceStyle { Id = PlaceCatalog.Terrace, Ceiling = Terrace.Top, Frame = H("#363C43"), FrameShine = .42f, Mat = H("#2D5470"), MatTrim = H("#E2CB98"), MatPrint = H("#5B87A0"), Cushions = Many("#C4694A", "#3B7C86", "#C99A46", "#5A7F9E", "#B55A6A", "#6C8F5E"), Shell = Terrace.Build, Table = Tables.Terrace },
            new PlaceStyle { Id = PlaceCatalog.Hotel, Ceiling = GrandHotel.Top, Frame = H("#3A1E18"), Mat = H("#6B2A35"), MatTrim = H("#D6B25E"), MatPrint = H("#985460"), Cushions = Many("#7A2F3B", "#2F5A4C", "#7A2F3B", "#2F5A4C", "#7A2F3B", "#2F5A4C"), Shell = GrandHotel.Build, Table = Tables.Hotel },
        }.ToDictionary(s => s.Id);
        /// <summary>接进来的小游戏：屋子还是那间屋子，桌椅换成统一的桌游桌，和大堂里那张大桌一个样子。</summary>
        public static PlaceStyle Club(string place)
        {
            var p = Of(place); return new PlaceStyle { Id = "Club", Ceiling = p.Ceiling, Shell = p.Shell, Table = t => Tables.Club(t, SeatMetrics.TableRadius, .030f), Frame = H(ClubWood), Mat = H("#324C7E"), MatTrim = H("#D6B25E"), MatPrint = H("#4A659A"), Cushions = Many(ClubSeat) };
        }
        internal const string ClubWood = "#4A2A20", ClubSeat = "#7A2F3B", ClubFelt = "#1D2C4C";
        public static PlaceStyle Of(string id) => all.TryGetValue(id ?? "", out var s) ? s : all[PlaceCatalog.Diner];
    }

    /// <summary>自己会动的零件（雨、火、窗外的山）。焊死不动的东西时会跳过它们。</summary>
    abstract class Alive : MonoBehaviour { protected static bool Calm => GameSettings.Current.ReduceShake; }

    /// <summary>贴图慢慢地往一边滑。打开“减少晃动”时停住。</summary>
    class Drift : Alive
    {
        public Vector2 Speed; Material m; Vector2 at; void Start() { m = GetComponent<Renderer>().sharedMaterial; at = m.GetTextureOffset("_BaseMap"); }
        void Update() { if (Calm) return; at += Speed * Time.deltaTime; at = new Vector2(Mathf.Repeat(at.x, 1), Mathf.Repeat(at.y, 1)); m.SetTextureOffset("_BaseMap", at); }
    }
    /// <summary>窗上的雨痕慢慢往下流。</summary>
    sealed class RainDrift : Drift { void Awake() => Speed = new Vector2(0, .06f); }

    /// <summary>火苗：几片火左右晃、忽高忽低，照出来的光也跟着跳。</summary>
    sealed class FireFlicker : Alive
    {
        public Light Glow; float power; void Start() { if (Glow != null) power = Glow.intensity; }
        void Update()
        {
            float t = Calm ? 0 : Time.time; for (int i = 0; i < transform.childCount; i++) { var c = transform.GetChild(i); float n = Mathf.PerlinNoise(t * 2.1f, i * 7.3f), s = Mathf.PerlinNoise(i * 3.1f, t * 1.7f) - .5f; c.localScale = new Vector3(1, .82f + .36f * n, 1); c.localRotation = Quaternion.Euler(0, 0, s * 13); }
            if (Glow != null) Glow.intensity = power * (.86f + .28f * Mathf.PerlinNoise(t * 3.3f, 40));
        }
    }

    /// <summary>几个地方都用得上的摆设。局部坐标都一样：原点在墙脚，+Z 朝屋里，+X 沿着墙。</summary>
    static class Props
    {
        public static Material Lit(string hex, float shine = .2f) => PawsMat.Lit(hex, shine);
        public static Transform Box(string n, Transform p, float x, float y, float z, float w, float h, float d, Material m, float corner = .02f, bool shadow = false)
        { corner = Mathf.Min(corner, Mathf.Min(w, d) * .49f); return Shapes.Put(n, p, Shapes.Block(w, h, d, corner, Mathf.Min(corner * .8f, h * .4f)), m, new Vector3(x, y, z), shadow: shadow); }
        /// <summary>两点之间一根圆杆。</summary>
        public static Transform Rod(string n, Transform p, Vector3 a, Vector3 b, float r, Material m, int seg = 10)
        { var d = b - a; float l = d.magnitude; return Shapes.Put(n, p, Shapes.Turned($"Rod{l:F3},{r:F4},{seg}", seg, true, true, new Vector3(r, 0), new Vector3(r, l)), m, a, Quaternion.FromToRotation(Vector3.up, d / l), false); }
        public static Transform Plane(string n, Transform p, float w, float h, Material m, Vector3 centre, float tile = 0) => Shapes.Put(n, p, Shapes.Grid($"Wall{w:F3},{h:F3},{tile:F2}", 1, 1, (u, v) => new Vector3((u - .5f) * w, (v - .5f) * h, 0)), m, centre, shadow: false);
        public static Transform Disc(string n, Transform p, float r, Material m, Vector3 at, int seg = 40, float wide = 1) { var t = Shapes.Put(n, p, Shapes.Turned("Disc" + seg, seg, false, true, new Vector3(1, 0), new Vector3(.999f, .002f)), m, at, Quaternion.Euler(90, 0, 0), false); t.localScale = new Vector3(r * wide, 1, r); return t; }

        /// <summary>一幅垂下来的绒布帘，中间用带子拢住。side 是往哪边拢：-1、1，0 是直直垂着。</summary>
        public static void Curtain(Transform p, float x, float y, float z, float w, float h, int side, Material m, Material tie, int folds = 6)
        {
            Shapes.Put("Curtain", p, Shapes.Grid($"Curtain{w:F2},{h:F2},{side},{folds}", folds * 6, 14, (u, v) =>
            {
                float pinch = side == 0 ? 0 : Mathf.Exp(-Mathf.Pow((v - .36f) / .16f, 2)) * .62f + (v < .36f ? .30f * (1 - v / .36f) * 0 + .18f : 0) * Mathf.InverseLerp(.0f, .36f, .36f - Mathf.Abs(v - .36f) + .36f), k = 1 - pinch, at = (u - .5f) * w * k + side * w * .5f * pinch;
                return new Vector3(at, (v - .5f) * h, .028f * Mathf.Cos(u * folds * Mathf.PI * 2) * (1 - pinch * .35f) + .004f * Mathf.Sin(v * 9 + u * 20));
            }), m, new Vector3(x, y + h / 2, z), shadow: false);
            if (side != 0) Box("Tie", p, x + side * w * .5f * .66f, y + h * .345f, z, w * .40f, .045f, .085f, tie, .03f);
        }
        /// <summary>壁灯：小托架上一只朝上的灯罩。</summary>
        public static void Sconce(Transform p, float x, float y, Material brass, float glow = 1.1f, string shade = "#F3B45C")
        {
            Box("SconcePlate", p, x, y - .09f, .02f, .07f, .16f, .03f, brass, .015f); Rod("SconceArm", p, new Vector3(x, y - .02f, .03f), new Vector3(x, y, .11f), .009f, brass); Shapes.Put("SconceCup", p, Shapes.Turned("SconceCup", 24, true, false, new Vector3(.012f, 0), new Vector3(.030f, .006f, .006f), new Vector3(.034f, .022f)), brass, new Vector3(x, y - .01f, .11f), shadow: false);
            Shapes.Put("SconceShade", p, Shapes.Turned("SconceShade", 28, true, true, new Vector3(.026f, 0), new Vector3(.046f, .03f, .03f), new Vector3(.062f, .13f, .01f), new Vector3(.054f, .132f)), T.Glow(shade, glow), new Vector3(x, y + .010f, .11f), shadow: false);
        }
        /// <summary>桌上的小台灯。</summary>
        public static void TableLamp(Transform p, Vector3 at, Material brass, float glow = 1.0f, string shade = "#F0A94E")
        {
            Shapes.Put("LampFoot", p, Shapes.Turned("LampFoot", 28, true, false, new Vector3(.050f, 0), new Vector3(.055f, 0, .006f), new Vector3(.050f, .014f, .01f), new Vector3(.010f, .030f, .02f), new Vector3(.008f, .17f)), brass, at, shadow: false);
            Shapes.Put("LampShade", p, Shapes.Turned("LampShade", 32, false, true, new Vector3(.088f, 0), new Vector3(.090f, .003f, .003f), new Vector3(.055f, .10f, .006f), new Vector3(.010f, .104f)), T.Glow(shade, glow), at + Vector3.up * .145f, shadow: false);
        }
        /// <summary>一片尖尖的小叶子，中间有一道折，两面都看得到。</summary>
        public static void Leaf(Transform p, Vector3 at, Quaternion turn, float size, Material m)
        { foreach (int s in new[] { 1, -1 }) Shapes.Put("Leaf", p, Shapes.Grid("IvyLeaf" + s, 2, 6, (u, v) => { u = s > 0 ? u : 1 - u; float w = .5f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * Mathf.Pow(v, .7f))), .8f); return new Vector3((u - .5f) * 2 * w, v, .22f * Mathf.Abs(u - .5f) * 2 * w - .25f * v * v); }), m, at, turn, false).localScale = Vector3.one * size; }

        /// <summary>一盆植物。kind：0 圆叶，1 细长的棕榈叶，2 一蓬小花。</summary>
        public static void Plant(Transform p, Vector3 at, float size, int kind, string potHex, int seed = 0)
        {
            var t = Prim.Node("Plant", p, at); t.localScale = Vector3.one * size; float R(int i) => Mathf.Repeat(Mathf.Sin((i + 1) * 12.9898f + seed * 78.233f) * 43758.5453f, 1);
            Shapes.Put("Pot", t, Shapes.Turned("BigPot", 30, true, true, new Vector3(.13f, 0), new Vector3(.15f, 0, .02f), new Vector3(.20f, .30f, .02f), new Vector3(.215f, .305f, .01f), new Vector3(.215f, .35f, .012f), new Vector3(.175f, .35f), new Vector3(.17f, .31f)), Lit(potHex, .15f)); Shapes.Put("Soil", t, Shapes.Turned("Soil", 24, false, true, new Vector3(.175f, 0), new Vector3(.17f, .004f)), Lit("#2E211E", 0), new Vector3(0, .312f, 0), shadow: false);
            string[] green = { "#3F6B4F", "#4E7D5A", "#335B45" };
            if (kind == 1) for (int i = 0; i < 11; i++)
            {
                float a = i * 137.5f, len = .75f + .35f * R(i), droop = .55f + .5f * R(i + 40); Mesh Leaf(int s) => Shapes.Grid("Frond" + s, 6, 16, (u, v) => { u = s > 0 ? u : 1 - u; float w = .085f * Mathf.Sqrt(Mathf.Max(0, Mathf.Sin(Mathf.PI * Mathf.Clamp01(v * .93f + .07f)))) * (Mathf.Abs(u - .5f) > .34f && Mathf.RoundToInt(v * 16) % 2 == 1 ? .55f : 1); return new Vector3((u - .5f) * 2 * w, v - .52f * v * v, .74f * v * v - .05f * Mathf.Abs(u - .5f)); });
                foreach (int s in new[] { 1, -1 }) Shapes.Put("Frond", t, Leaf(s), Lit(green[i % 3], .2f), new Vector3(0, .34f, 0), Quaternion.Euler(0, a, 0) * Quaternion.Euler(-14 + 24 * droop, 0, 0), s > 0).localScale = Vector3.one * len;   // 叶子两面都要看得到
            }
            else for (int i = 0; i < (kind == 2 ? 34 : 22); i++)
            {
                float a = i * 137.5f * Mathf.Deg2Rad, k = (i + .5f) / (kind == 2 ? 34 : 22), r = .24f * Mathf.Sqrt(k), y = .46f + (.30f - r * .9f) * (.6f + .6f * R(i)); var at2 = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                Shapes.Put("Leaf", t, Shapes.Turned("RoundLeaf", 9, true, true, new Vector3(.02f, 0), new Vector3(.075f, .05f, .03f), new Vector3(.015f, .11f)), Lit(green[i % 3], .15f), at2 - Vector3.up * .06f, Quaternion.Euler(R(i + 9) * 60 - 30, a * 57, R(i + 5) * 60 - 30), i % 4 == 0); if (kind == 2 && i % 2 == 0) Shapes.Put("Bloom", t, Shapes.Turned("Bloom", 8, true, true, new Vector3(.006f, 0), new Vector3(.040f, .012f, .01f), new Vector3(.012f, .045f)), Lit(i % 4 == 0 ? "#D85F7E" : "#E88AA0", .1f), at2 + new Vector3(Mathf.Cos(a) * .05f, .035f, Mathf.Sin(a) * .05f), Quaternion.Euler(R(i) * 50 - 25, 0, R(i + 3) * 50 - 25), false);
            }
        }
    }
}
