using System;
using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>玩家设置。各组想接上某一项，就读 GameSettings.Current，并监听 Changed。</summary>
    [Serializable]
    public sealed class GameSettings
    {
        public string Language = "";                  // zh、en、de，见 Lang。空的表示存档里没有这一项，当中文
        public int Quality = 2;                       // 0 低，1 中，2 高
        public bool Fullscreen; public int Width = 1600, Height = 900;
        public float LookSpeed = 1f;                  // 倍数
        public float FieldOfView = 64f;               // 竖直视野角，度；默认值和环境组的 WorldTuning.Fov 一致
        public bool ReduceShake;
        public int TextSize = 1;                      // 0 小，1 标准，2 大
        public float Smoke = 1f;                      // 0–1
        public float Volume = 0.8f;                   // 0–1，哨声、铃声、牌声
        public float Music = 0.5f;                    // 0–1，背景音乐
        public int Voice = 0;                         // 语音聊天：0 关，1 一直开着，2 按住 T 才说。默认关，玩家自己打开才会用麦克风
        public string Mic = "";                       // 用哪个麦克风，空的就用 Windows 默认的
        public float VoiceVolume = 1f;                // 0–1，别人说话的音量
        public bool VoiceParrot = true;               // 还没联机时，让对面的陪练把我的话学一遍

        // 上次开桌选的
        public int Seats = RoomState.MaxPlayers;      // 几个座位
        public string Place = PlaceCatalog.Diner;     // 在哪里打
        public bool Bots = true;                      // 空座位由电脑补

        public const float LookMin = 0.3f, LookMax = 2f, FovMin = 50f, FovMax = 80f;

        public static GameSettings Current = new GameSettings();
        public static event Action Changed;
        public static void Apply(GameSettings s) { s.Clamp(); Current = s; Lang.Use(s.Language); Changed?.Invoke(); }

        /// <summary>
        /// 接上某一项的组，在自己的 Register() 里登记一次，例如 GameSettings.MarkConnected("LookSpeed")。
        /// 名字就是上面的字段名：LookSpeed、FieldOfView、ReduceShake、Smoke。没登记的，设置页会标“稍后接入”。
        /// </summary>
        public static void MarkConnected(string name) => connected.Add(name);
        public static bool IsConnected(string name) => connected.Contains(name);
        static readonly HashSet<string> connected = new HashSet<string>();

        /// <summary>存档被改坏时，把离谱的数值拉回范围内。</summary>
        public void Clamp()
        {
            var d = new GameSettings();
            Quality = Math.Max(0, Math.Min(2, Quality)); TextSize = Math.Max(0, Math.Min(2, TextSize));
            if (Width < 800 || Height < 450 || Width > 16000 || Height > 9000) { Width = d.Width; Height = d.Height; }
            LookSpeed = In(LookSpeed, LookMin, LookMax, d.LookSpeed); FieldOfView = In(FieldOfView, FovMin, FovMax, d.FieldOfView); Smoke = In(Smoke, 0, 1, d.Smoke); Music = In(Music, 0, 1, d.Music); Volume = In(Volume, 0, 1, d.Volume); Voice = Math.Max(0, Math.Min(2, Voice)); VoiceVolume = In(VoiceVolume, 0, 1, d.VoiceVolume); Mic = Mic ?? ""; Seats = Math.Max(RoomState.MinPlayers, Math.Min(RoomState.MaxPlayers, Seats)); Place = PlaceCatalog.Clean(Place); Language = Lang.Has(Language) ? Language : "";
        }
        static float In(float v, float lo, float hi, float fallback) => float.IsNaN(v) || float.IsInfinity(v) ? fallback : Math.Max(lo, Math.Min(hi, v));
    }
}
