using UnityEngine;

namespace Paws.App
{
    /// <summary>警哨的声音，用公式算出来，不用外来素材。哨子里的小球会让音高和音量快速抖动。</summary>
    public static class Whistle
    {
        // ---- 可调 ----
        /// <summary>多长（秒）、音高（赫兹）、小球每秒转几圈、音高和音量抖多少。</summary>
        const float Seconds = 0.92f, Pitch = 2780f, Trill = 36f, PitchShake = 150f, LoudShake = 0.42f;
        /// <summary>起音、收尾（秒），吹气的沙沙声有多大，最响的地方有多响（0–1）。</summary>
        const float Attack = 0.018f, Release = 0.13f, Breath = 0.10f, Peak = 0.82f;

        static AudioClip clip;
        public static AudioClip Clip { get { if (clip == null) { const int rate = 44100; var s = Samples(rate); clip = AudioClip.Create("Whistle", s.Length, 1, rate, false); clip.hideFlags = HideFlags.DontSave; clip.SetData(s, 0); } return clip; } }

        public static float[] Samples(int rate)
        {
            int n = Mathf.RoundToInt(Seconds * rate); var o = new float[n]; var rng = new System.Random(7); double phase = 0; float air = 0, prev = 0, top = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, left = Seconds - t, body = Mathf.Clamp01(t / Attack) * Mathf.SmoothStep(0, 1, left / Release), spin = Mathf.Sin(2 * Mathf.PI * Trill * t);
                float f = Pitch + PitchShake * spin * Mathf.Clamp01(t / .08f) - 420 * Mathf.Exp(-t / .016f) - 260 * Mathf.Clamp01(1 - left / Release);   // 起音往上冲，收尾往下掉
                phase += 2 * System.Math.PI * f / rate; float p = (float)(phase % (2 * System.Math.PI)), tone = Mathf.Sin(p) + .16f * Mathf.Sin(2 * p) + .06f * Mathf.Sin(3 * p);
                float noise = (float)rng.NextDouble() * 2 - 1; air += (noise - air) * .45f; float hiss = air - prev; prev = air;
                o[i] = body * (tone * (1 - LoudShake * (.5f + .5f * Mathf.Sin(2 * Mathf.PI * Trill * t + 1.1f))) + hiss * Breath * (1 + 2 * Mathf.Exp(-t / .03f))); top = Mathf.Max(top, Mathf.Abs(o[i]));
            }
            for (int i = 0; i < n; i++) o[i] *= Peak / top; return o;
        }
    }
}
