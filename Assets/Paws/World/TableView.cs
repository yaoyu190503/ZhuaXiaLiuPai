using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;
using T = Paws.World.WorldTuning;
using M = Paws.Shared.SeatMetrics;

namespace Paws.World
{
    /// <summary>牌桌：圆桌、中央账盘和桌铃、每席的桌垫、烟灰缸、铭牌和椅子，外加吊灯和外面的房间。摆在哪里、是哪种桌子由 PlaceStyle 决定，大小和灯光都一样。</summary>
    public sealed class TableView : ITableView
    {
        readonly List<Transform> seats = new List<Transform>(); readonly List<Text[]> plates = new List<Text[]>();
        public Transform Root { get; private set; }
        public Transform PlayPile { get; private set; }
        public int SeatCount => seats.Count;
        public Transform SeatRoot(int index) => seats[index];
        public void SetNamePlate(int seat, string text) { foreach (var t in plates[seat]) Label.Write(t, text ?? ""); }

        PlaceStyle look; bool plain;
        /// <summary>小游戏用的：没有桌铃、浅缝、掌印和烟灰缸，中间一大块空毡布。</summary>
        public static ITableView CreatePlain(Transform parent, int count, string place = "") => Create(parent, count, place, true);
        public static ITableView Create(Transform parent, int count, string place = "") => Create(parent, count, place, false);
        static ITableView Create(Transform parent, int count, string place, bool plain)
        {
            var v = new TableView { Root = Prim.Node("Table", parent), look = PlaceStyle.Of(place), plain = plain }; v.BuildTable(); v.BuildCentre(); PendantLamp.Build(v.Root, v.look.Ceiling); v.look.Shell(v.Root); v.Root.gameObject.AddComponent<PendantLamp.ByQuality>(); v.SetSeatCount(count); return v;
        }

        /// <summary>只有桌椅，没有灯和外面的房间。摆在大堂里当样子用。</summary>
        internal static Transform Bare(Transform parent, Vector3 at, float yaw, int count, string place)
        {
            var v = new TableView { Root = Prim.Node("Table", parent, at, Quaternion.Euler(0, yaw, 0)), look = PlaceStyle.Of(place) }; v.BuildTable(); v.BuildCentre(); v.SetSeatCount(count); foreach (var s in v.seats) { var plate = s.Find("NamePlate"); if (plate != null) Object.DestroyImmediate(plate.gameObject); } return v.Root;
        }
        /// <summary>单独一把椅子，坐的人朝 +Z。</summary>
        internal static void Chair(Transform seat, string place, Color cushion) => new TableView { look = PlaceStyle.Of(place) }.BuildChair(seat, cushion);

        /// <summary>每次都重新摆，座位下面原来的动物和东西会一起清掉。</summary>
        public void SetSeatCount(int count)
        {
            glow = null;
            foreach (var s in seats) Remove(s.gameObject); seats.Clear(); plates.Clear();
            for (int i = 0; i < count; i++)
            {
                var p = M.Seat(i, count); var s = Prim.Node("Seat" + i, Root, p.position, p.rotation); seats.Add(s);
                var fixedPart = Prim.Node("Furniture", s); BuildChair(fixedPart, look.Cushions[i % look.Cushions.Length]); BuildPlace(fixedPart); Shapes.Weld((plain ? "PlainSeat" : "Seat") + look.Id, fixedPart); plates.Add(BuildPlate(s));
            }
        }
        static void Remove(GameObject g)
        {
            if (!Application.isPlaying) { Object.DestroyImmediate(g); return; }
            g.SetActive(false); g.transform.SetParent(null); Object.Destroy(g);   // Destroy 要等到这一帧结束，先摘下来，当帧就不会多数出座位
        }

        // ── 轮到谁 ──
        Transform glow;
        /// <summary>轮到谁，谁的桌垫就亮一圈灯色。</summary>
        public void SetTurn(int seat)
        {
            if (glow == null) { if (seat < 0) return; glow = Prim.Node("TurnGlow", seats[seat]); var rim = Prim.Node("Rim", glow, new Vector3(0, M.TableTop, M.SeatDistance), Quaternion.Euler(0, 180, 0)); Shapes.Put("Glow", rim, Felt("Glow", -.009f, .0018f), T.Glow("#F2AE38", 1.5f), shadow: false); }
            glow.gameObject.SetActive(seat >= 0); if (seat >= 0) glow.SetParent(seats[seat], false);
        }

        // ── 圆桌 ──
        void BuildTable() { var t = Prim.Node("RoundTable", Root); look.Table(t); Shapes.Weld("Table" + look.Id, t); }

        // ── 桌子中央：一堆出牌、桌铃。圆、方两只账盘跟着花色一起去掉了 ──
        void BuildCentre()
        {
            var c = Prim.Node("Centre", Root, new Vector3(0, M.TableTop, 0)); Material ink = PawsMat.Lit(T.Ink, .35f), cream = PawsMat.Lit(T.Cream, .25f);
            if (plain)
            {
                const float R = T.PlainCloth; Shapes.Put("ClothTrim", c, Shapes.Turned("PlainTrim", 72, false, true, new Vector3(R, 0), new Vector3(R, .0012f), new Vector3(R - .001f, .0014f)), PawsMat.Lit(look.MatTrim, .05f), shadow: false); Shapes.Put("Cloth", c, Shapes.Turned("PlainCloth", 72, false, true, new Vector3(R - .007f, 0), new Vector3(R - .007f, .0018f), new Vector3(R - .008f, .0020f)), PawsMat.Lit(look.Mat, .05f), shadow: false);
                PlayPile = Prim.Node("PlayPile", Root, new Vector3(0, M.TableTop + .0036f, 0)); Shapes.Weld("PlainCentre" + look.Id, c); return;
            }
            Shapes.Put("ClothTrim", c, Shapes.Turned("ClothTrim", 64, false, true, new Vector3(T.ClothRadius, 0), new Vector3(T.ClothRadius, .0012f), new Vector3(T.ClothRadius - .001f, .0014f)), PawsMat.Lit(look.MatTrim, .05f), shadow: false);
            Shapes.Put("Cloth", c, Shapes.Turned("Cloth", 64, false, true, new Vector3(T.ClothRadius - .006f, 0), new Vector3(T.ClothRadius - .006f, .0018f), new Vector3(T.ClothRadius - .007f, .0020f)), PawsMat.Lit(look.Mat, .05f), shadow: false);
            Shapes.Put("PileMat", c, Shapes.Block(M.CardWidth + .040f, .0022f, M.CardHeight + .040f, .016f, .001f), PawsMat.Lit(look.MatTrim, .1f), shadow: false);
            Shapes.Put("PileMatInner", c, Shapes.Block(M.CardWidth + .032f, .0028f, M.CardHeight + .032f, .013f, .001f), PawsMat.Lit("#3E3350", .1f), shadow: false);
            PlayPile = Prim.Node("PlayPile", Root, new Vector3(0, M.TableTop + .0036f, 0));

            var bell = Prim.Node("Bell", c, new Vector3(0, 0, T.BellZ));
            Shapes.Put("Base", bell, Shapes.Turned("BellBase", 40, true, true, new Vector3(.040f, 0), new Vector3(.046f, 0, .003f), new Vector3(.046f, .007f, .003f), new Vector3(.036f, .011f, .003f), new Vector3(.030f, .011f)), ink);
            Shapes.Put("Dome", bell, Shapes.Turned("BellDome", 40, true, true, new Vector3(.034f, 0), new Vector3(.039f, 0, .002f), new Vector3(.039f, .004f, .002f), new Vector3(.033f, .026f, .018f), new Vector3(.010f, .032f, .006f), new Vector3(.004f, .032f)), PawsMat.Lit(T.Brass, .5f), new Vector3(0, .013f, 0));
            Shapes.Put("Button", bell, Shapes.Turned("BellButton", 20, false, true, new Vector3(.0035f, 0), new Vector3(.0035f, .006f), new Vector3(.0085f, .007f, .002f), new Vector3(.0085f, .011f, .003f), new Vector3(.002f, .012f)), cream, new Vector3(0, .044f, 0));
            Shapes.Weld("Centre" + look.Id, c); foreach (var t in c.GetComponentsInChildren<Transform>()) t.gameObject.layer = PendantLamp.CentreLayer;
        }
        /// <summary>桌垫的弧形毡片。inset 是比桌垫小多少，负数是大一圈。</summary>
        static Mesh Felt(string key, float inset, float h)
        {
            const float Mid = (T.MatInner + T.MatOuter) / 2, Deep = T.MatOuter - T.MatInner, Wide = Mid * 2 * T.MatHalfAngle * Mathf.Deg2Rad;
            return Shapes.Cached("Felt" + key, () => Shapes.Loft(Shapes.RoundRect(Wide - inset * 2, Deep - inset * 2, .034f - inset, 6, 14), Shapes.Side(new Vector3(.034f - inset, 0), new Vector3(.034f - inset, h, .001f), new Vector3(.032f - inset, h)), false, true, Shapes.Arc(Mid)));
        }

        // ── 每席：桌垫、浅缝、手掌停点、烟灰缸、铭牌 ──
        void BuildPlace(Transform seat)
        {
            var place = Prim.Node("Place", seat, new Vector3(0, M.TableTop, M.SeatDistance), Quaternion.Euler(0, 180, 0));   // 原点在桌心，+Z 朝着自己
            Shapes.Put("MatTrim", place, Felt("Trim", 0, .0022f), PawsMat.Lit(look.MatTrim, .05f), shadow: false);
            Shapes.Put("Mat", place, Felt("Main", .006f, .0030f), PawsMat.Lit(look.Mat, .05f), shadow: false); if (plain) return;
            var lip = Shapes.Cached("SlotLip", () => Shapes.Loft(Shapes.RoundRect(.142f, .020f, .008f, 5, 8), Shapes.Side(new Vector3(.008f, 0), new Vector3(.008f, .0045f, .002f), new Vector3(.005f, .0045f)), false, true, Shapes.Arc(T.SlotRadius)));
            var slit = Shapes.Cached("Slot", () => Shapes.Loft(Shapes.RoundRect(.124f, .0056f, .0026f, 4, 8), Shapes.Side(new Vector3(.0028f, 0), new Vector3(.0028f, .0050f)), false, true, Shapes.Arc(T.SlotRadius)));
            Shapes.Put("SlotLip", place, lip, PawsMat.Lit(look.MatTrim, .1f)); Shapes.Put("Slot", place, slit, PawsMat.Lit("#120E16", 0f), shadow: false);

            foreach (HandSide h in new[] { HandSide.Left, HandSide.Right })
            {
                var p = M.For(M.PalmRest, h); var paw = Prim.Node("PalmRest" + h, seat, new Vector3(p.x, M.TableTop + .0026f, p.z), Quaternion.Euler(0, h == HandSide.Right ? 6 : -6, 0)); var ink = PawsMat.Lit(look.MatPrint, .05f);
                void Bean(float x, float z, float w, float d) => Shapes.Put("Bean", paw, Shapes.Turned("Bean", 24, false, true, new Vector3(.5f, 0), new Vector3(.5f, .001f)), ink, new Vector3(x, 0, z) * .8f, shadow: false).localScale = new Vector3(w, 1, d) * .8f;
                Bean(0, -.012f, .040f, .032f); Bean(-.026f, .013f, .014f, .019f); Bean(-.0095f, .024f, .015f, .021f); Bean(.0095f, .024f, .015f, .021f); Bean(.026f, .013f, .014f, .019f);
            }

            var ash = Prim.Node("Ashtray", seat, new Vector3(M.Ashtray.x, M.TableTop, M.Ashtray.z), Quaternion.Euler(0, -M.Ashtray.x * 80, 0)); const float Lip = .019f;
            var dish = Shapes.Cached("Ashtray", () => Shapes.Loft(Shapes.Circle(42), Shapes.Side(new Vector3(.031f, 0), new Vector3(.037f, 0, .004f), new Vector3(.0425f, Lip, .006f), new Vector3(.035f, Lip, .003f), new Vector3(.029f, .006f, .005f), new Vector3(.020f, .006f)), true, true, p =>
            {   // 三道搁烟的凹口，凹口的底就是 SeatMetrics.Ashtray 的高度附近
                if (p.y < .011f) return p; float a = Mathf.Repeat(Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg + 30, 120) - 60; p.y -= (p.y - .011f) * .9f * Mathf.SmoothStep(1, 0, Mathf.Clamp01((Mathf.Abs(a) - 5f) / 5f)); return p;
            }));
            Shapes.Put("Dish", ash, dish, PawsMat.Lit("#5D8090", .5f)); Shapes.Put("Ash", ash, Shapes.Turned("Ash", 32, false, true, new Vector3(.027f, 0), new Vector3(.025f, .0015f)), PawsMat.Lit("#2A2630", 0f), new Vector3(0, .006f, 0), shadow: false);
        }

        /// <summary>桌牌：上窄下宽的小木条，正反都写名字。本人坐下后，整桌的牌子都转过来正对他。</summary>
        static Text[] BuildPlate(Transform seat)
        {
            const float Tall = .034f, In = .024f, Deep = .060f, Edge = .028f, Wide = .186f; var t = Prim.Node("NamePlate", seat, new Vector3(0, M.TableTop, M.SeatDistance - T.PlateRadius)); t.gameObject.AddComponent<TurnToViewer>().Upright = true;
            Shapes.Put("Foot", t, Shapes.Block(Wide + .008f, .0036f, Deep + .008f, .032f, .0014f), PawsMat.Lit(T.Brass, .4f));
            Shapes.Put("Body", t, Shapes.Cached("NamePlate", () => Shapes.Loft(Shapes.RoundRect(Wide, Deep, Edge), Shapes.Side(new Vector3(Edge - .002f, 0), new Vector3(Edge, 0, .002f), new Vector3(Edge - In, Tall, .003f), new Vector3(.001f, Tall)))), PawsMat.Lit(T.Ink, .25f), new Vector3(0, .0026f, 0));
            float lean = Mathf.Atan2(In, Tall); var o = new Text[2];
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? -1 : 1; var face = new Vector3(0, Mathf.Sin(lean), Mathf.Cos(lean) * z); var up = new Vector3(0, Mathf.Cos(lean), -Mathf.Sin(lean) * z);
                o[i] = Label.Put(i == 0 ? "NameFront" : "NameBack", t, new Vector3(0, .0026f + Tall / 2, (Deep / 2 - In / 2) * z) + face * .0008f, face, up, .150f, .038f, T.Cream, "");
            }
            return o;
        }

        // ── 椅子：圆润的软垫、外撇的四条腿、低靠背（不挡后颈的动作） ──
        void BuildChair(Transform seat, Color cushion)
        {
            var c = Prim.Node("Chair", seat, new Vector3(0, 0, -.03f)); Material wood = PawsMat.Lit(look.Frame, look.FrameShine), soft = PawsMat.Lit(cushion, .12f); const float Y = .40f;
            Shapes.Put("Frame", c, Shapes.Block(.40f, .035f, .38f, .10f, .010f), wood, new Vector3(0, Y - .075f, 0)); Shapes.Put("Cushion", c, Shapes.Block(.42f, .065f, .40f, .12f, .030f), soft, new Vector3(0, Y - .045f, 0));
            var leg = Shapes.Turned("ChairLeg", 16, true, false, new Vector3(.010f, 0), new Vector3(.014f, 0, .003f), new Vector3(.021f, .34f));
            for (int i = 0; i < 4; i++) { float x = i % 2 == 0 ? 1 : -1, z = i < 2 ? 1 : -1; var foot = new Vector3(.195f * x, 0, .185f * z); Shapes.Put("Leg", c, leg, wood, foot, Quaternion.FromToRotation(Vector3.up, new Vector3(.150f * x, Y - .06f, .140f * z) - foot)); }
            var back = Prim.Node("Back", c, new Vector3(0, Y - .03f, -.155f), Quaternion.Euler(-9, 0, 0));
            foreach (int s in new[] { -1, 1 }) Shapes.Put("Post", back, Shapes.Turned("ChairPost", 14, true, true, new Vector3(.010f, 0), new Vector3(.013f, 0, .002f), new Vector3(.012f, .36f, .004f), new Vector3(.008f, .36f)), wood, new Vector3(.145f * s, 0, 0));
            var pad = Shapes.Cached("ChairPad", () => Shapes.Loft(Shapes.RoundRect(.40f, .046f, .022f, 6, 12), Shapes.Side(new Vector3(.004f, 0), new Vector3(.022f, 0, .02f), new Vector3(.022f, .20f, .02f), new Vector3(.004f, .20f)), true, true, p => { var q = Shapes.Arc(.42f)(new Vector3(p.x, p.y, -p.z)); return new Vector3(q.x, p.y, .42f - q.z); }));
            Shapes.Put("Pad", back, pad, soft, new Vector3(0, .225f, -.012f));
        }
    }

    /// <summary>每位玩家只看得到自己的画面，所以坐下时把桌上的字和铭牌转到正对本人。</summary>
    sealed class TurnToViewer : MonoBehaviour
    {
        /// <summary>true：立着的牌子，-Z 面朝本人。false：平放在桌面的字。</summary>
        public bool Upright;
        public void Face(Vector3 eye)
        {
            var d = transform.position - eye; d.y = 0; if (d.sqrMagnitude > 1e-6f) transform.rotation = Upright ? Quaternion.LookRotation(d) : Quaternion.LookRotation(Vector3.down, d);
        }
    }
}
