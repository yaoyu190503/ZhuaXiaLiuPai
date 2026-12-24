using UnityEngine;

namespace Paws.App
{
    /// <summary>
    /// 警长的哨声：一口气吹到底的“嘟——”，不颤、不断，像裁判用的无球哨。用公式算出来，不用外来素材。
    /// 三个挨得很近的音叠在一起才够亮、够穿，只放一个音会像电子闹钟。
    /// </summary>
    public static class Whistle
    {
        // ---- 可调 ----
        /// <summary>多长（秒）、主音高（赫兹）。</summary>
        const float Seconds = 1.35f, Pitch = 2650f;
        /// <summary>另外两个哨腔的音高是主音的几倍，各有多响。</summary>
        const float Second = 1.115f, SecondLoud = .46f, Third = .905f, ThirdLoud = .22f;
        /// <summary>起音、收尾（秒）：都很短，才干脆。吹气声有多大；压得多紧（越大越响越硬）；最响的地方有多响（0–1）。</summary>
        const float Attack = .010f, Release = .055f, Breath = .055f, Drive = 1.5f, Peak = .88f;
        /// <summary>小店墙壁的回声：隔多久（秒）、多响。只留一点点，太大会和直吹的声音互相抵消，听着一抖一抖。</summary>
        static readonly Vector2[] room = { new Vector2(.037f, .045f), new Vector2(.071f, .030f), new Vector2(.108f, .018f) };
        const float Tail = .12f;

        static AudioClip clip;
        public static AudioClip Clip { get { if (clip == null) { const int rate = 44100; var s = Samples(rate); clip = AudioClip.Create("Whistle", s.Length, 1, rate, false); clip.hideFlags = HideFlags.DontSave; clip.SetData(s, 0); } return clip; } }

        public static float[] Samples(int rate)
        {
            int blow = Mathf.RoundToInt(Seconds * rate), n = blow + Mathf.RoundToInt(Tail * rate); var dry = new float[n]; var o = new float[n]; var rng = new System.Random(7); double a = 0, b = 1.3, c = 2.1, turn = 2 * System.Math.PI; float air = 0, prev = 0, top = 0;
            for (int i = 0; i < blow; i++)
            {
                float t = i / (float)rate, left = Seconds - t, body = Mathf.SmoothStep(0, 1, t / Attack) * Mathf.SmoothStep(0, 1, left / Release);
                float f = Pitch * (1 - .10f * Mathf.Exp(-t / .010f) + .004f * Mathf.Sin(t * 5.1f) - .05f * Mathf.Clamp01(1 - left / Release)); // 一下冲到位，中间稳住，收得利落
                a += turn * f / rate; b += turn * f * Second / rate; c += turn * f * Third / rate; float x = (float)(a % turn), y = (float)(b % turn), z = (float)(c % turn);
                float tone = Mathf.Sin(x) + .12f * Mathf.Sin(2 * x) + SecondLoud * Mathf.Sin(y) + ThirdLoud * Mathf.Sin(z), noise = (float)rng.NextDouble() * 2 - 1; air += (noise - air) * .5f; float hiss = air - prev; prev = air;
                dry[i] = body * (float)System.Math.Tanh(Drive * (tone * .62f + hiss * Breath * (1 + 5 * Mathf.Exp(-t / .020f)))); // 刚吹响那一下气声大一点
            }
            for (int i = 0; i < n; i++) { float s = dry[i]; foreach (var e in room) { int k = i - (int)(e.x * rate); if (k >= 0) s += dry[k] * e.y; } s *= Mathf.SmoothStep(0, 1, (n - 1 - i) / (rate * .02f)); o[i] = s; top = Mathf.Max(top, Mathf.Abs(s)); }
            for (int i = 0; i < n; i++) o[i] *= Peak / top; return o;
        }
    }
}
