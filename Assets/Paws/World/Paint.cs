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
            public void Fill(Func<int, int, Color> f) { for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) P[y * W + x] = f(x, y); }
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

        /// <summary>桌面：几块并排的暖木板，板缝和刀痕顺着木纹。</summary>
        public static Material Planks() => Once("Planks", () =>
        {
            const int S = 1024, N = 7; var g = new Page(S, S, 7); var tone = new float[N]; for (int i = 0; i < N; i++) tone[i] = g.R(-.09f, .09f);
            g.Fill((x, y) =>
            {
                float p = y / (float)S * N; int k = (int)p; float e = Mathf.Min(p - k, k + 1 - p) * S / N;
                float q = Mathf.PerlinNoise(x * .004f + k * 9.1f, y * .055f) - .5f, w = Mathf.PerlinNoise(x * .0016f + 40, y * .012f) - .5f;
                var c = WorldTuning.Wood * (1 + tone[k] + q * .20f + w * .12f); return Color.Lerp(WorldTuning.WoodDark * .7f, c, Mathf.Clamp01(e / 2.2f)) + new Color(0, 0, 0, 1);
            });
            for (int i = 0; i < 520; i++) { bool dark = i % 5 < 3; g.Nick(new Vector2(g.R(0, S), g.R(0, S)), new Vector2(1, g.R(-.02f, .02f)), g.R(26, 120), g.R(.7f, 1.7f), dark ? WorldTuning.WoodDark : PawsMat.Hex("#B57A4C"), dark ? .55f : .34f); }
            return new Material(PawsMat.Textured(g.Bake(TextureWrapMode.Clamp), .22f));
        });

        /// <summary>地砖：低对比的棋盘格，一张图是 2×2 块。</summary>
        public static Material Tiles() => Once("Tiles", () =>
        {
            const int S = 512; var g = new Page(S, S, 11); Color a = PawsMat.Hex("#3D3547"), b = PawsMat.Hex("#574A55"), line = PawsMat.Hex("#2A2433");
            g.Fill((x, y) => { int h = S / 2; float e = Mathf.Min(Mathf.Min(x % h, h - x % h), Mathf.Min(y % h, h - y % h)); var c = (x / h + y / h) % 2 == 0 ? a : b; c *= 1 + (Mathf.PerlinNoise(x * .012f, y * .012f) - .5f) * .16f; c.a = 1; return Color.Lerp(line, c, Mathf.Clamp01((e - 2f) / 2f)); });
            for (int i = 0; i < 26; i++) g.Nick(new Vector2(g.R(0, S), g.R(0, S)), new Vector2(1, g.R(-1, 1)), g.R(10, 30), 1.1f, line, .4f);
            return new Material(PawsMat.Textured(g.Bake(TextureWrapMode.Repeat), .3f));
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
    }
}
