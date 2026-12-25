using System;
using System.Collections.Generic;
using UnityEngine;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>用代码画的几张贴图：木纹、地砖、雨窗。刀痕一样的短线跟牌面的画法一致。只画一次，之后重复用。</summary>
    static class Paint
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        const HideFlags Keep = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset;

        sealed class Page
        {
            public readonly int W, H; public readonly Color[] P; readonly System.Random r;
            public Page(int w, int h, int seed) { W = w; H = h; P = new Color[w * h]; r = new System.Random(seed); }
            public float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
            /// <summary>几个核一起画，进牌桌时少等一会儿。f 里只能按坐标算，不能用 R。</summary>
            public void Fill(Func<int, int, Color> f) => System.Threading.Tasks.Parallel.For(0, H, y => { for (int x = 0; x < W; x++) P[y * W + x] = f(x, y); });
            public void Mix(int x, int y, Color c, float a) { if (y < 0 || y >= H || a <= 0) return; x = (x % W + W) % W; int i = y * W + x; float k = P[i].a; P[i] = Color.Lerp(P[i], c, a); P[i].a = Mathf.Max(k, a * c.a); }
            /// <summary>两头尖的一道刀痕。</summary>
            public void Nick(Vector2 a, Vector2 d, float len, float width, Color c, float alpha)
            {
                d.Normalize(); var n = new Vector2(-d.y, d.x); int R0 = Mathf.CeilToInt(len / 2 + width + 1); var m = a + d * len / 2;
                int ex = Mathf.CeilToInt(Mathf.Abs(d.x) * len / 2 + width + 1), ey = Mathf.CeilToInt(Mathf.Abs(d.y) * len / 2 + width + 1);
                for (int y = -ey; y <= ey; y++) for (int x = -ex; x <= ex; x++)
                { float u = Vector2.Dot(new Vector2(x, y), d) / (len / 2), v = Mathf.Abs(Vector2.Dot(new Vector2(x, y), n)); if (Mathf.Abs(u) >= 1) continue; Mix((int)m.x + x, (int)m.y + y, c, alpha * Mathf.Clamp01(width * (1 - u * u) - v + .5f)); }
            }
            public void Dot(float cx, float cy, float rad, Color c, float alpha, float soft)
            {
                int k = Mathf.CeilToInt(rad + soft); for (int y = -k; y <= k; y++) for (int x = -k; x <= k; x++) if (cx + x >= 0 && cx + x < W) Mix((int)cx + x, (int)cy + y, c, alpha * Mathf.Clamp01((rad - Mathf.Sqrt(x * x + y * y)) / soft + .5f));
            }
            public Texture2D Bake(TextureWrapMode wrap)
            {
                var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = Keep }; t.SetPixels(P); t.Apply(true, true); return t;
            }
        }

        static Material Once(string key, Func<Material> make) { if (mats.TryGetValue(key, out var m) && m != null) return m; m = make(); m.name = key; m.hideFlags = Keep; return mats[key] = m; }

        /// <summary>桌面和木地板：几块并排的木板，板缝和刀痕顺着木纹。spread 大于 .09 时一块深一块浅，差得明显，拼花用。</summary>
        public static Material Planks(string key, Color wood, Color dark, Color light, int boards = 7, float shine = .22f, bool repeat = false, float spread = .09f) => Once("Planks" + key, () =>
        {
            const int S = 1024; int N = boards; var g = new Page(S, S, 7); var tone = new float[N]; for (int i = 0; i < N; i++) tone[i] = spread > .09f ? spread * (i % 2 * 2 - 1) * (i < 2 ? 1 : .45f) : g.R(-.09f, .09f);
            g.Fill((x, y) =>
            {
                float p = y / (float)S * N; int k = Mathf.Min((int)p, N - 1); float e = Mathf.Min(p - k, k + 1 - p) * S / N;
                float q = Mathf.PerlinNoise(x * .004f + k * 9.1f, y * .055f) - .5f, w = Mathf.PerlinNoise(x * .0016f + 40, y * .012f) - .5f;
                var c = wood * (1 + tone[k] + q * .20f + w * .12f); return Color.Lerp(dark * .7f, c, Mathf.Clamp01(e / 2.2f)) + new Color(0, 0, 0, 1);
            });
            for (int i = 0; i < 520; i++) { bool deep = i % 5 < 3; g.Nick(new Vector2(g.R(0, S), g.R(0, S)), new Vector2(1, g.R(-.02f, .02f)), g.R(26, 120), g.R(.7f, 1.7f), deep ? dark : light, deep ? .55f : .34f); }
            return new Material(PawsMat.Textured(g.Bake(repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp), shine));
        });

        /// <summary>塑料贴面：底色上散着一只只回旋镖，五十年代小餐馆的那种桌面。四边连得上。</summary>
        public static Material Laminate(string key, string ground, params string[] inks) => Once("Laminate" + key, () =>
        {
            const int S = 1024; var g = new Page(S, S, 12); Color a = PawsMat.Hex(ground); g.Fill((x, y) => { var c = a * (1 + (Mathf.PerlinNoise(x * .30f, y * .30f) - .5f) * .10f); c.a = 1; return c; });
            var put = new List<Vector2>(); for (int tries = 0; tries < 4000 && put.Count < 34; tries++)
            {
                var at = new Vector2(g.R(0, S), g.R(0, S)); bool free = true; foreach (var q in put) { float dx = Mathf.Abs(at.x - q.x), dy = Mathf.Abs(at.y - q.y); if (new Vector2(Mathf.Min(dx, S - dx), Mathf.Min(dy, S - dy)).magnitude < 146) { free = false; break; } } if (!free) continue;
                int i = put.Count; put.Add(at); var ink = PawsMat.Hex(inks[i % inks.Length]); float turn = g.R(0, Mathf.PI * 2), size = g.R(.86f, 1.12f), co = Mathf.Cos(turn), si = Mathf.Sin(turn); bool solid = i % 3 == 0;
                for (int y = -80; y <= 80; y++) for (int x = -80; x <= 80; x++)
                {   // 回旋镖：两条直直的翅膀在中间折一下，折角圆圆的、最宽，越往外越窄，翅尖也是圆的
                    float px = Mathf.Abs(x * co + y * si) / size, py = (y * co - x * si) / size + 20; const float Slope = .92f, Round = 9, Half = 47; float q = Mathf.Min(px, Half), bend = Mathf.Sqrt(q * q * Slope * Slope + Round * Round), rise = q * Slope * Slope / bend, off = Mathf.Abs(py - bend) / Mathf.Sqrt(1 + rise * rise), past = px > Half ? (px - Half) * 1.2f : 0, d = Mathf.Sqrt(off * off + past * past) - Mathf.Lerp(12.5f, 5.5f, q / Half);
                    g.Mix((int)at.x + x, (((int)at.y + y) % S + S) % S, ink, (solid ? .62f : .74f) * Mathf.Clamp01(solid ? .5f - d : 2.0f - Mathf.Abs(d + 1.2f)));
                }
            }
            for (int i = 0; i < 260; i++) { var ink = PawsMat.Hex(inks[i % inks.Length]); float cx = g.R(4, S - 4), cy = g.R(4, S - 4); g.Dot(cx, cy, g.R(1.0f, 2.2f), ink, .5f, 1); }
            return new Material(PawsMat.Textured(g.Bake(TextureWrapMode.Repeat), .42f));
        });

        /// <summary>大理石：底色深深浅浅，几道弯弯曲曲的主纹，再加一层细纹，偶尔带一点金。</summary>
        public static Material Marble(string key, string ground, string deep, string vein, string gilt) => Once("Marble" + key, () =>
        {
            const int S = 1024; var g = new Page(S, S, 3); Color a = PawsMat.Hex(ground), b = PawsMat.Hex(deep), c = PawsMat.Hex(vein), d = PawsMat.Hex(gilt);
            g.Fill((x, y) =>
            {
                float big = Mathf.PerlinNoise(x * .0042f + 11, y * .0042f + 5) - .5f, mid = Mathf.PerlinNoise(x * .013f + 3, y * .013f + 37) - .5f, fine = Mathf.PerlinNoise(x * .046f, y * .046f) - .5f, spot = Mathf.PerlinNoise(x * .0065f + 71, y * .0065f + 23);
                float one = 1 - Mathf.Abs(Mathf.Sin((x * .62f + y * .78f + big * 560 + mid * 150 + fine * 16) * .0112f)), two = 1 - Mathf.Abs(Mathf.Sin((x * .85f - y * .52f - big * 420 + mid * 210 + fine * 26) * .0230f));
                var o = Color.Lerp(b, a, Mathf.Clamp01(.55f + big * 1.5f + mid * .9f + fine * .5f)); float thick = Mathf.SmoothStep(.30f, .75f, spot); o = Color.Lerp(o, c, Mathf.Pow(two, 26) * .30f * (1.1f - thick)); o = Color.Lerp(o, Color.Lerp(c, d, Mathf.Clamp01(mid * 4)), Mathf.Pow(one, Mathf.Lerp(60, 22, thick)) * (.35f + .5f * thick)); o.a = 1; return o;
            });
            return new Material(PawsMat.Textured(g.Bake(TextureWrapMode.Clamp), .55f));
        });

        /// <summary>一格一个颜色的小图，横着是第几种颜色，竖着是同一种颜色的四档深浅。马赛克每片取一格。</summary>
        public static Material Swatches(string key, float shine, params string[] hex) => Once("Swatches" + key, () =>
        {
            const int C = 8; var c = System.Array.ConvertAll(hex, PawsMat.Hex); float[] tone = { .85f, .95f, 1.04f, 1.13f }; var g = new Page(C * c.Length, C * 4, 1); g.Fill((x, y) => { var o = c[x / C] * tone[y / C]; o.a = 1; return o; }); return new Material(PawsMat.Textured(g.Bake(TextureWrapMode.Clamp), shine));
        });

        /// <summary>地砖：低对比的棋盘格，一张图是 2×2 块。</summary>
        public static Material Tiles(string key = "", string one = "#3D3547", string two = "#574A55", string gap = "#2A2433", float shine = .3f, int veins = 0) => Once("Tiles" + key, () =>
        {
            const int S = 512; var g = new Page(S, S, 11); Color a = PawsMat.Hex(one), b = PawsMat.Hex(two), line = PawsMat.Hex(gap);
            g.Fill((x, y) => { int h = S / 2; float e = Mathf.Min(Mathf.Min(x % h, h - x % h), Mathf.Min(y % h, h - y % h)); var c = (x / h + y / h) % 2 == 0 ? a : b; c *= 1 + (Mathf.PerlinNoise(x * .012f, y * .012f) - .5f) * .16f; c.a = 1; return Color.Lerp(line, c, Mathf.Clamp01((e - 2f) / 2f)); });
            for (int i = 0; i < 26; i++) g.Nick(new Vector2(g.R(0, S), g.R(0, S)), new Vector2(1, g.R(-1, 1)), g.R(10, 30), 1.1f, line, .4f);
            for (int i = 0; i < veins; i++) { var p = new Vector2(g.R(0, S), g.R(0, S)); var d = new Vector2(1, g.R(.4f, 1.1f)); for (int k = 0; k < 4; k++) { float len = g.R(26, 60); g.Nick(p, d, len, g.R(.8f, 1.8f), Color.white, .16f); p += d.normalized * len * .8f; d += new Vector2(g.R(-.5f, .5f), g.R(-.5f, .5f)); } }   // 大理石纹
            return new Material(PawsMat.Textured(g.Bake(TextureWrapMode.Repeat), shine));
        });

        /// <summary>窗外的雨夜街景：远处的楼和虚掉的灯。自己发一点光，不受室内灯影响。</summary>
        public static Material NightStreet() => Once("NightStreet", () =>
        {
            const int W = 768, H = 448; var g = new Page(W, H, 24); Color top = PawsMat.Hex("#131D3A"), low = PawsMat.Hex("#2F4C80");
            g.Fill((x, y) => Color.Lerp(low, top, Mathf.Pow(y / (float)H, .7f)));
            for (int layer = 0; layer < 2; layer++) for (float x = -10; x < W;)
            {
                float w = g.R(50, 120), h = H * (layer == 0 ? g.R(.42f, .74f) : g.R(.22f, .46f)); var c = layer == 0 ? PawsMat.Hex("#1C2B52") : PawsMat.Hex("#121A36");
                for (int yy = 0; yy < h; yy++) for (int xx = 0; xx < w - 3; xx++) if (x + xx >= 0 && x + xx < W) g.Mix((int)x + xx, yy, c, 1);
                for (float wy = h - 26; wy > 14; wy -= 26) for (float wx = 12; wx < w - 18; wx += 20) if (g.R(0, 1) < .13f) for (int yy = 0; yy < 11; yy++) for (int xx = 0; xx < 8; xx++) if (x + wx + xx >= 0 && x + wx + xx < W) g.Mix((int)(x + wx) + xx, (int)wy + yy, PawsMat.Hex("#D39A45"), .62f);
                x += w;
            }
            Color[] lamp = { PawsMat.Hex("#E5A33C"), PawsMat.Hex("#C9583B"), PawsMat.Hex("#4FA08F"), PawsMat.Hex("#E9C98A") };
            for (int i = 0; i < 20; i++) g.Dot(g.R(20, W - 20), g.R(20, H * .36f), g.R(7, 21), lamp[i % 4], g.R(.16f, .42f), 3);
            var m = new Material(PawsMat.Glow(Color.black, 1f)); m.SetColor("_EmissionColor", Color.white * .85f); m.SetTexture("_EmissionMap", g.Bake(TextureWrapMode.Clamp)); m.SetFloat("_Smoothness", .1f); return m;
        });

        /// <summary>玻璃上的雨痕，透明底，会慢慢往下流。每个窗用自己的一份，方便各自滚动。</summary>
        public static Material Rain() => Once("Rain", () =>
        {
            const int W = 512, H = 512; var g = new Page(W, H, 31); var drop = PawsMat.Hex("#BFD4F2"); g.Fill((x, y) => new Color(drop.r, drop.g, drop.b, 0));
            for (int i = 0; i < 110; i++)
            {
                float x = g.R(0, W), y = g.R(0, H), len = g.R(24, 130), w = g.R(1.2f, 2.8f), a = g.R(.35f, .8f);
                for (int s = 0; s < len; s++) { float u = s / len; int yy = ((int)(y + s) % H + H) % H; for (int q = -4; q <= 4; q++) g.Mix((int)(x + s * .10f) + q, yy, drop, a * Mathf.Clamp01(w * (1 - u) * 1.2f - Mathf.Abs(q) + .5f)); }
            }
            var m = new Material(PawsMat.Clear(new Color(1, 1, 1, .6f))); m.SetTexture("_BaseMap", g.Bake(TextureWrapMode.Repeat)); m.SetTextureScale("_BaseMap", new Vector2(2.0f, 1.0f)); return m;
        });

        /// <summary>从下到上的一条渐变，自己发光。天空用它：图很小，太阳、云和月亮另外用小片拼，再近也是利落的边。</summary>
        public static Material Gradient(string key, float power, params string[] stops) => Once("Gradient" + key, () =>
        {
            const int H = 256; var g = new Page(4, H, 1); var c = System.Array.ConvertAll(stops, PawsMat.Hex); g.Fill((x, y) => { float t = y / (H - 1f) * (c.Length - 1); int k = Mathf.Min((int)t, c.Length - 2); return Color.Lerp(c[k], c[k + 1], Mathf.SmoothStep(0, 1, t - k)); });
            var m = new Material(PawsMat.Glow(Color.black, 1f)); m.SetColor("_EmissionColor", Color.white * power); m.SetTexture("_EmissionMap", g.Bake(TextureWrapMode.Clamp)); m.SetFloat("_Smoothness", 0); return m;
        });

        /// <summary>地毯：深底，一格一格的菱形，四边连得上。</summary>
        public static Material Carpet(string key, string ground, string line, string dot) => Once("Carpet" + key, () =>
        {
            const int S = 512, C = 128; var g = new Page(S, S, 5); Color a = PawsMat.Hex(ground), b = PawsMat.Hex(line), d = PawsMat.Hex(dot);
            g.Fill((x, y) =>
            {
                float u = Mathf.Abs(x % C - C / 2f) / (C / 2f), v = Mathf.Abs(y % C - C / 2f) / (C / 2f), k = u + v; var c = a * (1 + (Mathf.PerlinNoise(x * .35f, y * .35f) - .5f) * .16f);
                c = Color.Lerp(c, b, Mathf.Clamp01(3.2f - Mathf.Abs(k - 1) * 34)); c = Color.Lerp(c, b, .7f * Mathf.Clamp01(2.0f - Mathf.Abs(k - .62f) * 34)); c = Color.Lerp(c, d, Mathf.Clamp01((.22f - k) * 14)); c.a = 1; return c;
            });
            return new Material(PawsMat.Textured(g.Bake(TextureWrapMode.Repeat), .02f));
        });

        /// <summary>墙纸：一层一层的扇子，老酒店那种。颜色只差一点点，远看是暗纹。</summary>
        public static Material Fans(string key, string ground, string line) => Once("Fans" + key, () =>
        {
            const int S = 512, C = 128; var g = new Page(S, S, 5); Color a = PawsMat.Hex(ground), b = PawsMat.Hex(line);
            g.Fill((x, y) =>
            {   // 下面一排盖住上面一排：从最靠下的扇子开始找，先碰到谁就是谁
                float best = 0; for (int row = -1; row <= 2; row++)
                {
                    float cy = Mathf.Floor(y / (C / 2f)) * (C / 2f) - C / 2f + row * C / 2f; int odd = Mathf.RoundToInt(cy / (C / 2f)) & 1; float cx = (Mathf.Round((x - odd * C / 2f) / C) * C) + odd * C / 2f, r = new Vector2(x - cx, y - cy).magnitude / (C / 2f); if (r > 1 || y < cy) continue;
                    float q = r * 4; best = Mathf.Clamp01(1.6f - Mathf.Abs(q - Mathf.Round(q)) * 9) * (r > .16f ? 1 : 0); break;
                }
                var c = Color.Lerp(a, b, best); c.a = 1; return c;
            });
            return new Material(PawsMat.Textured(g.Bake(TextureWrapMode.Repeat), .12f));
        });

        /// <summary>车窗外的山或者近处的树，透明底，左右连得上，自己往后退。near 是近处那层：树更高、更密，隔一段一根电线杆。</summary>
        public static Material Hills(bool near) => Once(near ? "Trees" : "Hills", () =>
        {
            const int W = 1024, H = 256; var g = new Page(W, H, near ? 9 : 4); Color c = PawsMat.Hex(near ? "#141B30" : "#33456F"), lamp = PawsMat.Hex("#FFC766"); g.Fill((x, y) => new Color(c.r, c.g, c.b, 0));
            float Wave(int x, float k, float at) => Mathf.Sin((x / (float)W * k + at) * Mathf.PI * 2);
            for (int x = 0; x < W; x++) { float top = near ? 26 + 9 * Wave(x, 3, .1f) + 5 * Wave(x, 7, .4f) : 92 + 34 * Wave(x, 2, .2f) + 16 * Wave(x, 5, .7f) + 5 * Wave(x, 11, .1f); for (int y = 0; y < H; y++) if (y < top + 1) g.Mix(x, y, c, Mathf.Clamp01(top - y + .5f)); }
            if (near) for (int i = 0; i < 30; i++)
            {   // 一棵棵松树：三层尖尖的
                float x = i * W / 30f + g.R(-12, 12), h = g.R(54, 118), w = h * g.R(.17f, .23f); for (int y = 0; y < h; y++) { float t = y / h, k = t * 3 - Mathf.Floor(t * 3), half = w * (1 - t) * (1.05f - k * .42f); for (int q = -Mathf.CeilToInt(half) - 1; q <= half + 1; q++) g.Mix((int)x + q, 20 + y, c, Mathf.Clamp01(half - Mathf.Abs(q) + .5f)); }
            }
            if (near) { for (int y = 0; y < 206; y++) for (int q = -2; q <= 2; q++) g.Mix(300 + q, y, c, 1); foreach (int y0 in new[] { 176, 194 }) for (int q = -20; q <= 20; q++) for (int k = 0; k < 4; k++) g.Mix(300 + q, y0 + k, c, 1); for (int x = 0; x < W; x++) foreach (int y0 in new[] { 180, 198 }) { float s = Mathf.Repeat(x - 300, W) / W * 2 - 1; g.Mix(x, y0 - Mathf.RoundToInt(26 * (1 - s * s)), c, .9f); } }
            else for (int i = 0; i < 7; i++)
            {   // 山脚下几座亮着灯的小屋
                int x = (int)g.R(0, W), y = 34 + i * 17 % 30; for (int a = -9; a <= 9; a++) for (int b = 0; b < 11 + Mathf.Max(0, 8 - Mathf.Abs(a)); b++) g.Mix(x + a, y + b, PawsMat.Hex("#1D2848"), 1); for (int a = -4; a <= 0; a++) for (int b = 3; b < 8; b++) g.Mix(x + a, y + b, lamp, 1);
            }
            var m = new Material(PawsMat.Clear(Color.white)); m.SetTexture("_BaseMap", g.Bake(TextureWrapMode.Repeat)); m.SetFloat("_Smoothness", 0); return m;
        });
    }
}
