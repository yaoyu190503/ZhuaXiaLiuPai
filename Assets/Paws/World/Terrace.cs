using UnityEngine;
using Paws.Shared;
using static Paws.World.Props;
using T = Paws.World.WorldTuning;

namespace Paws.World
{
    /// <summary>海边露台，太阳刚落到海平线。头顶一座木花架，挂着一串串小灯泡；前面（+Z）是海，背后（-Z）是白墙的小屋。</summary>
    static class Terrace
    {
        const float A = 2.75f, Sea = -7f, Far = 21f, Eye = 1.2f; public const float Top = 2.78f;

        public static void Build(Transform parent)
        {
            var r = Prim.Node("Terrace", parent); Material white = Lit("#E2D5C2", .1f), pole = Lit("#A06E4A", .15f), beam = Lit("#B07C54", .15f);
            Shapes.Put("Floor", r, Shapes.Sheet(A * 2, A * 2, 1.5f), Paint.Planks("TerraceFloor", PawsMat.Hex("#8E6A52"), PawsMat.Hex("#4E362B"), PawsMat.Hex("#B48A68"), 8, .12f, true), shadow: false);
            SkyAndSea(Prim.Node("Sky", r));

            // 花架：四根柱子、两道横梁、一排细木条
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { var p = Prim.Node("Post", r, new Vector3(a * 2.45f, 0, b * 2.45f)); Box("Post", p, 0, 0, 0, .13f, Top, .13f, pole, .02f, true); Box("Foot", p, 0, 0, 0, .19f, .12f, .19f, pole, .02f); foreach (int q in new[] { 0, 1 }) Rod("Brace", p, new Vector3(q == 0 ? -a * .04f : 0, Top - .55f, q == 1 ? -b * .04f : 0), new Vector3(q == 0 ? -a * .50f : 0, Top - .04f, q == 1 ? -b * .50f : 0), .030f, pole, 8); }
            foreach (int a in new[] { -1, 1 }) Box("Beam", r, a * 2.45f, Top, 0, .10f, .16f, 5.5f, beam, .015f); for (int i = 0; i < 9; i++) Box("Slat", r, 0, Top + .16f, (i - 4) * .64f, 5.6f, .11f, .055f, beam, .01f); Box("LampBeam", r, 0, Top, 0, 4.9f, .12f, .09f, beam, .015f);
            // 爬在花架上的藤：一根根主藤沿着梁走，隔一段垂下来一条，叶子和小花都长在藤上
            Material[] green = { Lit("#5C9468", .1f), Lit("#4A7F58", .1f), Lit("#6FA672", .1f) }; Material rose = Lit("#E0688A", .1f), pale = Lit("#EE9CB0", .1f), vine = Lit("#5E4A34", .05f); var bloom = Shapes.Turned("Bloom", 8, true, true, new Vector3(.006f, 0), new Vector3(.040f, .012f, .01f), new Vector3(.012f, .045f)); int seed = 0;
            float R() => Mathf.Repeat(Mathf.Sin(++seed * 12.9898f) * 43758.5453f, 1);
            void Sprig(Vector3 at, int n, float wide) { for (int k = 0; k < n; k++) Leaf(r, at + new Vector3(R() - .5f, R() - .5f, R() - .5f) * wide, Quaternion.Euler(60 + R() * 90, R() * 360, R() * 40 - 20), .10f + .06f * R(), green[k % 3]); if (R() > .45f) Shapes.Put("Flower", r, bloom, R() > .5f ? rose : pale, at + new Vector3(R() - .5f, -.7f, R() - .5f) * wide, Quaternion.Euler(110 + R() * 70, R() * 360, 0), false).localScale = Vector3.one * (1.1f + .5f * R()); }
            for (int side = 0; side < 4; side++) for (int i = 0; i < 13; i++)
            {
                float s = (i + .5f) / 13 * 4.9f - 2.45f, corner = Mathf.Abs(s) / 2.45f; Vector3 along = side < 2 ? Vector3.forward : Vector3.right, edge = side == 0 ? Vector3.left : side == 1 ? Vector3.right : side == 2 ? Vector3.forward : Vector3.back, at = edge * 2.45f + along * s + Vector3.up * (Top + .13f); Sprig(at, 4, .26f);
                if (R() > .30f + .4f * (1 - corner)) continue; float drop = .18f + .42f * corner * R() + .10f * R(); Rod("Vine", r, at, at + Vector3.down * drop, .006f, vine, 5); for (float q = .07f; q < drop; q += .075f) Sprig(at + Vector3.down * q, 2, .09f);
            }
            foreach (int s in new[] { -1, 1 }) { Bulbs(r, new Vector3(-2.45f, Top - .06f, s * 2.42f), new Vector3(2.45f, Top - .06f, s * 2.42f)); Bulbs(r, new Vector3(s * 2.42f, Top - .06f, -2.42f), new Vector3(s * 2.42f, Top - .06f, 2.42f)); }

            // 三面栏杆
            for (int k = 0; k < 3; k++)
            {
                var t = Prim.Node("Railing", r, Vector3.zero, Quaternion.Euler(0, k * 90 - 90, 0)); const float Z = A - .08f; Box("Rail", t, 0, .92f, Z, A * 2, .055f, .13f, white, .02f, true); Box("Base", t, 0, .06f, Z, A * 2, .05f, .09f, white, .015f); int n = 15; for (int i = 0; i <= n; i++) { float x = (i / (float)n - .5f) * (A * 2 - .16f); if (i % 5 == 0) { Box("Newel", t, x, 0, Z, .13f, 1.02f, .13f, white, .02f); Box("Knob", t, x, 1.02f, Z, .16f, .035f, .16f, white, .02f); } else Shapes.Put("Baluster", t, Shapes.Turned("Baluster", 14, false, false, new Vector3(.018f, 0), new Vector3(.030f, .10f, .05f), new Vector3(.044f, .26f, .10f), new Vector3(.018f, .52f, .10f), new Vector3(.030f, .74f, .03f), new Vector3(.020f, .82f)), white, new Vector3(x, .11f, Z), shadow: false); }
            }
            House(Prim.Node("House", r, new Vector3(0, 0, -A)));
            Plant(r, new Vector3(2.28f, 0, 2.05f), 1.15f, 1, "#9A5A3E", 3); Plant(r, new Vector3(-2.30f, 0, 2.10f), 1.0f, 2, "#8C7A64", 5); Plant(r, new Vector3(-2.35f, 0, -.55f), .85f, 0, "#4E6E78", 7); Plant(r, new Vector3(2.38f, 0, -1.1f), .9f, 2, "#9A5A3E", 9);
            Lantern(r, new Vector3(-1.62f, 0, 2.42f), 1f); Lantern(r, new Vector3(1.55f, 0, 2.45f), .82f); Lantern(r, new Vector3(2.45f, 0, .55f), 1f); Lantern(r, new Vector3(-2.45f, 0, .75f), .8f);

            var dusk = Prim.Node("NightFill", r, new Vector3(0, 2.4f, 2f), Quaternion.Euler(24, 190, 0)).gameObject.AddComponent<Light>(); dusk.type = LightType.Directional; dusk.color = new Color(1f, .74f, .62f); dusk.intensity = .38f; dusk.shadows = LightShadows.None;
            PendantLamp.Point("WindowLight", r, new Vector3(0, 1.5f, 2.3f), 4.2f, .55f, new Color(1f, .66f, .48f)); PendantLamp.Point("BarGlow", r, new Vector3(-.2f, 2.0f, -A + .7f), 3.2f, .60f, new Color(1f, .78f, .52f));
            Shapes.Weld("Terrace", r);
        }

        /// <summary>两头挂着、中间垂下来的一串灯泡。</summary>
        static void Bulbs(Transform r, Vector3 a, Vector3 b)
        {
            const int N = 12; Vector3 P(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (.24f * 4 * t * (1 - t)); var ink = PawsMat.Lit(T.Ink, .2f); var bulb = Shapes.Turned("FairyBulb", 12, true, true, new Vector3(.004f, -.040f), new Vector3(.018f, -.036f, .012f), new Vector3(.018f, -.010f, .010f), new Vector3(.008f, 0)); string[] tint = { "#FFD98A", "#FFC46A", "#FFE3AE" };
            for (int i = 0; i < N; i++) { Rod("Wire", r, P(i / (float)N), P((i + 1f) / N), .004f, ink, 5); if (i > 0) Shapes.Put("Bulb", r, bulb, T.Glow(tint[i % 3], 1.25f), P(i / (float)N), shadow: false); }
        }
        static void Lantern(Transform r, Vector3 at, float k)
        {
            var t = Prim.Node("Lantern", r, at, Quaternion.Euler(0, at.x * 40, 0)); t.localScale = Vector3.one * k; Material ink = Lit("#2A2428", .4f); Box("Base", t, 0, 0, 0, .17f, .03f, .17f, ink, .01f); Box("Lid", t, 0, .27f, 0, .18f, .025f, .18f, ink, .01f); Shapes.Put("Roof", t, Shapes.Turned("LanternRoof", 4, false, true, new Vector3(.115f, 0), new Vector3(.030f, .07f)), ink, new Vector3(0, .295f, 0), Quaternion.Euler(0, 0, 0), false);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Box("Bar", t, a * .072f, .03f, b * .072f, .012f, .24f, .012f, ink, .003f); Box("Light", t, 0, .035f, 0, .125f, .228f, .125f, T.Glow("#F0A64A", .85f), .01f); Shapes.Put("Ring", t, Shapes.Turned("LanternRing", 16, true, true, new Vector3(.010f, 0), new Vector3(.018f, .012f, .008f), new Vector3(.008f, .03f)), ink, new Vector3(0, .36f, 0), shadow: false);
        }

        static void SkyAndSea(Transform t)
        {
            // 一只大圆筒，朝里：下面是海，海平线正好和眼睛一样高
            Mesh Drum(string key, float y0, float y1) => Shapes.Grid(key, 48, 6, (u, v) => { float a = Mathf.PI - u * Mathf.PI * 2; return new Vector3(Mathf.Sin(a) * Far, Mathf.Lerp(y0, y1, v), Mathf.Cos(a) * Far); });
            Shapes.Put("SkyDrum", t, Drum("DuskSky", Eye, 13), Paint.Gradient("Dusk", .95f, "#F2A65A", "#E27A5E", "#A85A7A", "#5E4A86", "#33366E", "#232A5C"), shadow: false); Shapes.Put("SkyLid", t, Shapes.Sheet(Far * 2, Far * 2, 0), T.Glow("#232A5C", .95f), new Vector3(0, 13, 0), Quaternion.Euler(180, 0, 0), false);
            Shapes.Put("SeaDrum", t, Drum("DuskSea", Sea, Eye), Paint.Gradient("Sea", .85f, "#16264A", "#1E3762", "#34507E", "#7A6688"), shadow: false);
            // 贴着圆筒放一小片，a 是方向（0 是正前方），y 是高度。片是平的、筒是弯的，越宽越要往里收，不然两边会埋进天幕
            Transform On(string n, Mesh m, string hex, float power, float a, float y, float near, float w, float h) { near += w * w / (2 * Far); float g = a * Mathf.Deg2Rad; var o = Shapes.Put(n, t, m, T.Glow(hex, power), new Vector3(Mathf.Sin(g) * (Far - near), y, Mathf.Cos(g) * (Far - near)), Quaternion.Euler(0, 180 + a, 0), false); o.localScale = new Vector3(w, h, 1); return o; }
            var half = Shapes.Grid("HalfSun", 40, 1, (u, v) => { float a = u * Mathf.PI; return new Vector3(-Mathf.Cos(a), Mathf.Sin(a), 0) * v; }); var hill = Shapes.Grid("Isle", 40, 1, (u, v) => { float x = u * 2 - 1; return new Vector3(x, v * (Mathf.Pow(1 - x * x, .8f) * (.72f + .22f * Mathf.Sin(x * 5 + 1) + .10f * Mathf.Sin(x * 13))), 0); }); var puff = Shapes.Grid("Cloud", 30, 6, (u, v) => { float x = u * 2 - 1, r = Mathf.Sqrt(Mathf.Max(0, 1 - x * x)); return new Vector3(x, (v * (1 + .32f * Mathf.Abs(Mathf.Sin(x * 7))) - .30f) * r, 0); }); var dash = Shapes.Grid("Glint", 10, 1, (u, v) => { float x = u * 2 - 1; return new Vector3(x, (v * 2 - 1) * (1 - x * x), 0); });
            const float Sun = -9; On("SunHalo2", half, "#F4B06A", .95f, Sun, Eye, .06f, 4.6f, 4.6f); On("SunHalo", half, "#F8C27A", .95f, Sun, Eye, .16f, 3.3f, 3.3f); On("Sun", half, "#FFE6A8", 1.1f, Sun, Eye, .50f, 2.2f, 2.2f);
            foreach (var c in new[] { (-34f, 4.6f, 3.4f, .42f, "#D98A78"), (-17f, 6.4f, 4.2f, .46f, "#B0688A"), (8f, 5.0f, 3.0f, .36f, "#D98A78"), (24f, 7.2f, 4.6f, .50f, "#8A5A8E"), (47f, 5.2f, 3.6f, .42f, "#C47684"), (-62f, 6.2f, 4.4f, .50f, "#94608E"), (75f, 6.6f, 4.0f, .44f, "#84588E"), (110f, 5.4f, 4.6f, .5f, "#6E5290"), (-105f, 5.6f, 4.6f, .5f, "#6E5290") }) On("Cloud", puff, c.Item5, .9f, c.Item1, c.Item2, .3f, c.Item3, c.Item4);
            On("IsleFar", hill, "#7A5A80", .9f, 26, Eye - .02f, .4f, 4.6f, 1.05f); On("IsleNear", hill, "#4E4672", .9f, 37, Eye - .05f, .6f, 5.2f, 1.7f); On("IsleLeft", hill, "#5E4E78", .9f, -46, Eye - .04f, .5f, 6.4f, 1.25f); On("IsleBack", hill, "#4A4470", .9f, 82, Eye - .05f, .5f, 7, 1.4f); On("IsleBack", hill, "#4A4470", .9f, -88, Eye - .05f, .5f, 7.5f, 1.6f);
            // 右边小岛上的灯塔
            On("Tower", Shapes.Grid("Lighthouse", 1, 1, (u, v) => new Vector3((u - .5f) * Mathf.Lerp(1, .62f, v), v, 0)), "#E8D9C4", .8f, 34.5f, Eye + 1.35f, .8f, .34f, 1.35f); On("TowerBand", Shapes.Grid("TowerBand", 1, 1, (u, v) => new Vector3(u - .5f, v, 0)), "#B5503F", .8f, 34.5f, Eye + 1.85f, .9f, .29f, .26f); On("TowerLight", Shapes.Grid("TowerLight", 1, 1, (u, v) => new Vector3(u - .5f, v, 0)), "#FFE9A8", 1.4f, 34.5f, Eye + 2.70f, .9f, .22f, .20f); On("TowerCap", Shapes.Grid("TowerCap", 1, 1, (u, v) => new Vector3((u - .5f) * (1 - v), v, 0)), "#3A3050", .9f, 34.5f, Eye + 2.90f, .9f, .32f, .20f);
            // 两条小帆船
            foreach (var b in new[] { (6.5f, .78f), (-24f, .52f) }) { On("Hull", Shapes.Grid("Hull", 8, 1, (u, v) => { float x = u * 2 - 1; return new Vector3(x * Mathf.Lerp(.72f, 1, v), v - 1, 0); }), "#3A3050", .9f, b.Item1, Eye - .30f, 1.2f, .62f * b.Item2, .22f * b.Item2); On("Sail", Shapes.Grid("Sail", 1, 6, (u, v) => new Vector3(u * (1 - v), v, 0)), "#F2D9BE", .85f, b.Item1, Eye - .28f, 1.2f, .55f * b.Item2, 1.35f * b.Item2); On("SailBack", Shapes.Grid("SailBack", 1, 6, (u, v) => new Vector3((u - 1) * (1 - v), v, 0)), "#D8A894", .85f, b.Item1 - .1f, Eye - .28f, 1.2f, .38f * b.Item2, 1.1f * b.Item2); }
            // 太阳在海面上拖出来的一道碎光
            for (int i = 0; i < 46; i++) { float R(int k) => Mathf.Repeat(Mathf.Sin((i + 1) * 12.9898f + k * 78.233f) * 43758.5453f, 1); float d = (i + .5f) / 46, y = Eye - .10f - 5.2f * d * d; On("Glint", dash, i % 3 == 0 ? "#FFE2A0" : "#F0A070", .95f, Sun + (R(1) - .5f) * (6 + 9 * d), y, .3f, .35f + .8f * R(2) * (.5f + d), .030f + .05f * d); }
            for (int i = 0; i < 60; i++) { float R(int k) => Mathf.Repeat(Mathf.Sin((i + 1) * 39.425f + k * 78.233f) * 43758.5453f, 1); float d = R(1); On("Wave", dash, "#6A7AA4", .7f, R(2) * 360, Eye - .25f - 5.6f * d * d, .25f, .4f + 1.0f * R(3), .020f + .035f * d); }
            for (int i = 0; i < 70; i++) { float R(int k) => Mathf.Repeat(Mathf.Sin((i + 1) * 7.131f + k * 78.233f) * 43758.5453f, 1); float s = .030f + .035f * R(3); On("Star", dash, "#E8E4FF", .9f, R(1) * 360, 8.2f + 4.4f * R(2), .2f, s, s); }
        }

        /// <summary>背后的小白屋：蓝色双开门，两扇亮着的小窗，门口一盏灯。</summary>
        static void House(Transform t)
        {
            Material wall = Lit("#C2B49E", .03f), blue = Lit("#3B6E82", .2f), blue2 = Lit("#4A8094", .2f), frame = Lit("#D8CAB4", .1f), brass = PawsMat.Lit(T.Brass, .5f); const float H = 3.6f, L = A * 2 + 1.6f; Plane("Wall", t, L, H, wall, new Vector3(0, H / 2, 0)); Box("Foot", t, 0, 0, .02f, L, .22f, .05f, Lit("#6E6860", .05f), .01f);
            Box("DoorFrame", t, 0, 0, .04f, 1.36f, 2.22f, .10f, frame, .03f); foreach (int s in new[] { -1, 1 }) { Box("Leaf", t, s * .30f, .01f, .085f, .58f, 2.12f, .06f, blue, .015f); for (int k = 0; k < 2; k++) Box("Panel", t, s * .30f, .18f + k * .98f, .110f, .40f, .82f, .016f, blue2, .02f); Box("Knob", t, s * .07f, 1.02f, .125f, .035f, .10f, .03f, brass, .012f); } Box("Mat", t, 0, .001f, .52f, 1.1f, .012f, .56f, Lit("#6E5A40", 0), .05f);
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * 1.72f; Box("Frame", t, x, 1.0f, .03f, .86f, .98f, .07f, frame, .02f); Plane("Glow", t, .74f, .86f, Paint.Gradient("HouseWindow", .75f, "#E89A4A", "#F2B868", "#D98A42"), new Vector3(x, 1.49f, .068f)); Box("MullV", t, x, 1.05f, .072f, .03f, .88f, .02f, frame, .005f); Box("MullH", t, x, 1.50f, .072f, .76f, .03f, .02f, frame, .005f); Box("Shutter", t, x + s * .62f, 1.0f, .03f, .34f, .98f, .04f, blue, .01f); for (int k = 0; k < 8; k++) Box("Louver", t, x + s * .62f, 1.07f + k * .108f, .052f, .27f, .05f, .012f, blue2, .005f); Box("Shutter2", t, x - s * .60f, 1.0f, .03f, .28f, .98f, .04f, blue, .01f);
                Box("FlowerBox", t, x, .86f, .12f, .84f, .15f, .19f, Lit("#9A5A3E", .1f), .02f); for (int k = 0; k < 9; k++) { Shapes.Put("Leaf", t, Shapes.Turned("RoundLeaf", 9, true, true, new Vector3(.02f, 0), new Vector3(.075f, .05f, .03f), new Vector3(.015f, .11f)), Lit("#4E7D5A", .1f), new Vector3(x + (k - 4) * .092f, 1.0f, .13f), Quaternion.Euler(k * 23 % 40 - 20, k * 70, k * 31 % 40 - 20), false); if (k % 2 == 0) Shapes.Put("Bloom", t, Shapes.Turned("Bloom", 8, true, true, new Vector3(.006f, 0), new Vector3(.040f, .012f, .01f), new Vector3(.012f, .045f)), Lit("#D85F7E", .1f), new Vector3(x + (k - 4) * .09f, 1.11f, .16f), Quaternion.Euler(50, 0, 0), false).localScale = Vector3.one * 1.2f; }
            }
            Sconce(t, -.86f, 1.86f, brass, 1.0f); Sconce(t, .86f, 1.86f, brass, 1.0f);
        }
    }
}
