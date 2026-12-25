using UnityEngine;
using Paws.Shared;
using static Paws.World.Props;
using T = Paws.World.WorldTuning;

namespace Paws.World
{
    /// <summary>夜行列车的餐车。车厢沿 X 方向很长，前后（±Z）两排车窗，窗外的山和树一直往后退。0 号座位正对着一扇窗。</summary>
    static class TrainCar
    {
        const float X = 5.4f, Z = 1.98f, Side = 2.26f, Low = .96f, Tall = 1.02f, Step = 2.16f, Wide = 1.74f; public const float Top = 2.66f;

        public static void Build(Transform parent)
        {
            var r = Prim.Node("Train", parent); Material wood = Lit("#5B2F22", .35f), cream = Lit("#8E8069", .05f), brass = PawsMat.Lit(T.Brass, .55f);
            Shapes.Put("Floor", r, Shapes.Sheet(X * 2, Z * 2, 0), Lit("#2E1F20", .1f), shadow: false); Shapes.Put("Carpet", r, Shapes.Sheet(X * 2, Z * 2 - .34f, .86f), Paint.Carpet("Train", "#4A1F2B", "#8F6A3A", "#2E5A54"), new Vector3(0, .004f, 0), shadow: false);
            // 拱起来的车顶，一道一道的木肋
            Shapes.Put("Vault", r, Shapes.Grid("TrainVault", 1, 18, (u, v) => { float z = (v * 2 - 1) * Z; return new Vector3((u - .5f) * X * 2, Roof(z), z); }), cream, shadow: false);
            for (int i = -2; i <= 2; i++) { float x = (i + .5f) * Step; if (i == 2) break; Shapes.Put("Rib", r, Shapes.Grid("TrainRib", 1, 18, (u, v) => { float z = (v * 2 - 1) * Z; return new Vector3((u - .5f) * .13f, Roof(z) - .022f, z); }), wood, new Vector3(x, 0, 0), shadow: false); }
            foreach (int s in new[] { -1, 1 }) Rod("RoofLine", r, new Vector3(-X, Roof(.62f) - .01f, s * .62f), new Vector3(X, Roof(.62f) - .01f, s * .62f), .012f, brass, 8);
            foreach (float x in new[] { -3.24f, -1.62f, 1.62f, 3.24f }) { Shapes.Put("Dome", r, Shapes.Turned("RoofLamp", 32, true, false, new Vector3(.02f, 0), new Vector3(.13f, .018f, .05f), new Vector3(.16f, .075f)), T.Glow("#F0B968", .95f), new Vector3(x, Top - .085f, 0), shadow: false); Shapes.Put("DomeRim", r, Shapes.Turned("RoofLampRim", 32, false, false, new Vector3(.158f, 0), new Vector3(.180f, .004f, .006f), new Vector3(.180f, .040f)), brass, new Vector3(x, Top - .035f, 0), shadow: false); }

            Wall(Prim.Node("WallAhead", r, new Vector3(0, 0, Z), Quaternion.Euler(0, 180, 0)), 1); Wall(Prim.Node("WallBehind", r, new Vector3(0, 0, -Z)), -1);
            End(Prim.Node("EndRight", r, new Vector3(X, 0, 0), Quaternion.Euler(0, -90, 0))); End(Prim.Node("EndLeft", r, new Vector3(-X, 0, 0), Quaternion.Euler(0, 90, 0)));
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Table(Prim.Node("Dining", r, new Vector3(a * 3.62f, 0, b * (Z - .42f)), Quaternion.Euler(0, b > 0 ? 180 : 0, 0)), a * b);

            var night = Prim.Node("NightFill", r, new Vector3(0, 2.4f, 1.5f), Quaternion.Euler(28, 198, 0)).gameObject.AddComponent<Light>(); night.type = LightType.Directional; night.color = new Color(.72f, .74f, .90f); night.intensity = .24f; night.shadows = LightShadows.None;
            PendantLamp.Point("WindowLight", r, new Vector3(0, 1.5f, Z - .55f), 4.2f, .55f, new Color(.60f, .70f, 1f)); PendantLamp.Point("BarGlow", r, new Vector3(3.3f, 1.7f, 0), 3.4f, .55f, new Color(1f, .78f, .52f)); PendantLamp.Point("BarGlow", r, new Vector3(-3.3f, 1.7f, 0), 3.4f, .55f, new Color(1f, .78f, .52f));
            Shapes.Weld("Train", r);
        }
        static float Roof(float z) => Side + (Top - Side) * Mathf.Sqrt(Mathf.Max(0, 1 - z * z / (Z * Z) * .92f));

        /// <summary>一整面车窗。way 是窗外往哪边退：两边相反，看着才像同一列车在往前开。</summary>
        static void Wall(Transform t, int way)
        {
            Material wood = Lit("#5B2F22", .35f), inset = Lit("#72402B", .08f), dark = Lit("#43231A", .35f), brass = PawsMat.Lit(T.Brass, .55f), velvet = Lit("#2C554C", .05f); const float L = X * 2;
            Plane("Sky", t, L, Tall + .1f, Paint.Gradient("TrainSky", .95f, "#4E5F96", "#2C3C70", "#18224A"), new Vector3(0, Low + Tall / 2, .002f));
            for (int i = 0; i < 46; i++) { float R(int k) => Mathf.Repeat(Mathf.Sin((i + 1) * 12.9898f + k * 78.233f) * 43758.5453f, 1); Disc("Star", t, .0035f + .004f * R(1), T.Glow("#DCE6FF", .9f), new Vector3((R(2) - .5f) * L, Low + Tall * (.45f + .52f * R(3)), .006f), 6); }
            if (way > 0) {   // 月亮只有一个，在 0 号座位正对的那边
            Disc("MoonGlow", t, .150f, T.Glow("#5A6CA4", .75f), new Vector3(-.42f, Low + Tall * .76f, .005f)); Disc("Moon", t, .098f, T.Glow("#F4EBCB", .95f), new Vector3(-.42f, Low + Tall * .76f, .008f)); foreach (var c in new[] { new Vector3(-.03f, .02f, .020f), new Vector3(.035f, -.025f, .014f), new Vector3(.01f, .045f, .011f) }) Disc("Crater", t, c.z, T.Glow("#DCCFA6", .90f), new Vector3(-.42f + c.x, Low + Tall * .76f + c.y, .011f), 16); }
            foreach (bool near in new[] { false, true })
            {
                float h = near ? .70f : .82f; var m = Paint.Hills(near); m.SetTextureScale("_BaseMap", new Vector2(L / (near ? 4.2f : 6.0f), 1)); var s = Plane(near ? "Trees" : "Hills", t, L, h, m, new Vector3(0, Low + h / 2 - .02f, near ? .020f : .014f));
                // 两面墙共用一份贴图，只由前面那片推着走；后面那片左右翻过来，方向就跟着反了
                if (way > 0) s.gameObject.AddComponent<Drift>().Speed = new Vector2(near ? -.16f : -.012f, 0); else { s.localScale = new Vector3(-1, 1, 1); s.gameObject.AddComponent<Still>(); }
            }
            // 窗下的护墙板、窗台、窗上的横板
            Box("Wainscot", t, 0, 0, .03f, L, Low, .06f, wood, .004f); Box("Skirting", t, 0, 0, .045f, L, .13f, .09f, dark, .015f); Box("Sill", t, 0, Low - .03f, .07f, L, .045f, .14f, dark, .02f); Rod("SillBrass", t, new Vector3(-X, Low + .024f, .135f), new Vector3(X, Low + .024f, .135f), .007f, brass, 8);
            Box("Head", t, 0, Low + Tall, .03f, L, Side - Low - Tall + .02f, .06f, wood, .004f); Box("Cornice", t, 0, Side - .05f, .05f, L, .06f, .10f, dark, .02f);
            for (int i = -2; i <= 2; i++)
            {
                float x = i * Step; for (int k = -1; k <= 1; k++) Box("Inset", t, x + k * .60f, .22f, .064f, .48f, Low - .40f, .014f, inset, .006f);
                foreach (int s in new[] { -1, 1 }) Box("Jamb", t, x + s * (Wide / 2 + .02f), Low, .045f, .05f, Tall, .09f, dark, .012f); Box("Lintel", t, x, Low + Tall - .04f, .045f, Wide, .045f, .09f, dark, .012f); Box("Bar", t, x, Low + Tall * .74f, .035f, Wide, .022f, .04f, dark, .008f);
                foreach (int s in new[] { -1, 1 }) Curtain(t, x + s * (Wide / 2 - .16f), Low - .02f, .105f, .36f, Tall - .02f, s, velvet, PawsMat.Lit(T.Brass, .4f), 5); Rod("CurtainRod", t, new Vector3(x - Wide / 2, Low + Tall - .02f, .115f), new Vector3(x + Wide / 2, Low + Tall - .02f, .115f), .010f, brass, 8);
            }
            for (int i = -3; i <= 2; i++) { float x = (i + .5f) * Step; Box("Pillar", t, x, Low, .035f, Step - Wide - .02f, Tall, .07f, wood, .01f); Box("PillarInset", t, x, Low + .10f, .072f, .24f, Tall - .24f, .012f, inset, .006f); Sconce(t, x, Low + Tall * .52f, brass, .95f); }
            // 窗上面的行李架，搁着几只箱子
            const float Y = 2.10f; foreach (float z in new[] { .10f, .20f, .30f }) Rod("Rack", t, new Vector3(-X, Y, z), new Vector3(X, Y, z), .009f, brass, 8); Rod("RackEdge", t, new Vector3(-X, Y + .055f, .33f), new Vector3(X, Y + .055f, .33f), .011f, brass, 8);
            for (int i = -3; i <= 2; i++) { float x = (i + .5f) * Step; Rod("RackArm", t, new Vector3(x, Y - .13f, .05f), new Vector3(x, Y + .045f, .33f), .011f, brass, 8); }
            Case(t, -3.15f, Y, .50f, .20f, "#9A6238"); Case(t, -2.55f, Y, .36f, .16f, "#4E7A72"); Case(t, 1.62f, Y, .46f, .18f, "#A04E48"); Case(t, 3.35f, Y, .54f, .21f, "#8A6E48"); if (way > 0) Case(t, -.72f, Y, .42f, .17f, "#B08A46");
        }
        static void Case(Transform t, float x, float y, float w, float h, string hex)
        {
            var c = Prim.Node("Suitcase", t, new Vector3(x, y + .010f, .20f)); Box("Body", c, 0, 0, 0, w, h, .23f, Lit(hex, .25f), .03f); foreach (int s in new[] { -1, 1 }) Box("Strap", c, s * w * .27f, -.002f, 0, .030f, h + .004f, .236f, Lit("#33221C", .3f), .012f);
            foreach (int s in new[] { -1, 1 }) Box("Lock", c, s * w * .27f, h * .52f, .119f, .022f, .024f, .010f, PawsMat.Lit(T.Brass, .6f), .004f); Box("Handle", c, 0, h * .58f, .125f, w * .24f, .020f, .022f, Lit("#33221C", .3f), .008f);
        }
        /// <summary>车厢两头：木门，椭圆的玻璃，一块黄铜门牌。</summary>
        static void End(Transform t)
        {
            Material wood = Lit("#5B2F22", .35f), inset = Lit("#72402B", .08f), dark = Lit("#43231A", .35f), brass = PawsMat.Lit(T.Brass, .55f);
            Shapes.Put("Wall", t, Shapes.Grid("TrainEnd", 24, 1, (u, v) => { float x = (u * 2 - 1) * Z; return new Vector3(x, v * Roof(x), 0); }), wood, shadow: false);
            Box("Frame", t, 0, 0, .04f, .96f, 2.10f, .08f, dark, .03f); Box("Leaf", t, 0, .01f, .075f, .82f, 2.02f, .05f, inset, .02f); Box("Low", t, 0, .20f, .102f, .56f, .62f, .014f, wood, .02f);
            var ring = Shapes.Put("Oval", t, Shapes.Turned("TrainOval", 48, false, false, new Vector3(.24f, 0), new Vector3(.24f, .024f, .008f), new Vector3(.205f, .024f, .008f), new Vector3(.205f, 0)), brass, new Vector3(0, 1.46f, .10f), Quaternion.Euler(90, 0, 0), false); ring.localScale = new Vector3(1, 1, 1.42f); var glass = Disc("Glass", t, .21f, T.Glow("#C98A3E", .7f), new Vector3(0, 1.46f, .108f), 48); glass.localScale = new Vector3(.21f, 1, .30f);
            Rod("Handle", t, new Vector3(.32f, .92f, .14f), new Vector3(.32f, 1.14f, .14f), .012f, brass); foreach (int s in new[] { -1, 1 }) { Box("Panel", t, s * 1.16f, .22f, .010f, .74f, .62f, .02f, inset, .008f); Box("PanelTall", t, s * 1.16f, 1.02f, .010f, .74f, .98f, .02f, inset, .008f); Sconce(t, s * .66f, 1.62f, brass, .95f); }
        }
        /// <summary>靠窗的小桌，两边高背椅，桌上一盏台灯、一只茶杯。</summary>
        static void Table(Transform t, int flip)
        {
            Material dark = Lit("#43231A", .35f), cloth = Lit("#B9AB90", .05f), seat = Lit("#7A3440", .1f), pipe = Lit("#8C4450", .1f), brass = PawsMat.Lit(T.Brass, .5f); Box("Top", t, 0, .70f, 0, .66f, .035f, .74f, dark, .04f); Box("Cloth", t, 0, .720f, 0, .60f, .018f, .70f, cloth, .03f); Rod("Leg", t, new Vector3(0, 0, .16f), new Vector3(0, .70f, .16f), .035f, dark); TableLamp(t, new Vector3(0, .738f, -.18f), brass);
            Shapes.Put("Saucer", t, Shapes.Turned("Saucer", 32, true, true, new Vector3(.030f, 0), new Vector3(.060f, .010f, .004f), new Vector3(.058f, .013f), new Vector3(.030f, .005f)), Lit("#D8CDB6", .4f), new Vector3(flip * .14f, .738f, .12f), shadow: false); Shapes.Put("Cup", t, Shapes.Turned("Cup", 28, true, true, new Vector3(.022f, 0), new Vector3(.027f, 0, .006f), new Vector3(.040f, .068f, .02f), new Vector3(.036f, .068f), new Vector3(.024f, .010f, .01f), new Vector3(.010f, .010f)), Lit("#D8CDB6", .4f), new Vector3(flip * .14f, .746f, .12f), shadow: false);
            foreach (int s in new[] { -1, 1 }) { Box("Bench", t, s * .62f, .12f, 0, .42f, .34f, .78f, seat, .06f); Box("Plinth", t, s * .62f, 0, 0, .40f, .13f, .74f, dark, .02f); for (int i = 0; i < 3; i++) Box("Back", t, s * .86f, .40f, (i - 1) * .255f, .13f, .74f, .245f, i % 2 == 0 ? seat : pipe, .05f); Box("BackCap", t, s * .87f, 1.13f, 0, .15f, .04f, .80f, dark, .02f); }
        }
    }
    /// <summary>自己不推贴图、但也不能焊死的那一片。</summary>
    sealed class Still : Alive { }
}
