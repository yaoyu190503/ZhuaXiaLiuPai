using UnityEngine;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>界面的颜色和尺寸都在这里，取自牌面“灯下黑”第 6 版。</summary>
    public static class FlowStyle
    {
        public const float W = 1600, H = 900;                     // 设计尺寸
        public static readonly Color
            Ink = Hex("#17121A"), Night = Hex("#263B66"), NightDeep = Hex("#1A2747"), Dusk = Hex("#2C1F3E"),
            Plum = Hex("#64356A"), Green = Hex("#2B5F45"), Brick = Hex("#C5321F"), BrickDeep = Hex("#8E2417"),
            Cream = Hex("#F6EAD0"), CreamDim = Hex("#DCCBA6"), Lamp = Hex("#F2AE38"), LampLight = Hex("#FFD875"), LampDeep = Hex("#D88E22"),
            Wood = Hex("#5A2B1B"), WoodLight = Hex("#7C3F25"), Sky = Hex("#E4EDF6"), SkyBlue = Hex("#8EA3D2"), BackBlue = Hex("#2B4178"),
            Grey = Hex("#8B8792"), None = new Color(0, 0, 0, 0);

        public const float Line = 5f;                             // 粗描边
        public const float Rough = 1.5f;                          // 手刻边缘的抖动
        public const float HoverLift = 3f, PressDrop = 4f;        // 按钮悬停抬起、按下沉下
        public const float RainSpeed = 90f;                       // 雨滴下落，设计像素每秒
        static readonly float[] textScale = { 0.9f, 1f, 1.14f };  // 文字大小：小、标准、大

        /// <summary>正文跟着“文字大小”走；40 以上的大标题不变，免得撑破版面。</summary>
        public static int Size(int s) => s >= 40 ? s : Mathf.RoundToInt(s * textScale[GameSettings.Current.TextSize]);
        /// <summary>自己解析颜色：这些值会在组件构造时用到，那时不能调用引擎函数。</summary>
        static Color Hex(string h) { int v = System.Convert.ToInt32(h.Substring(1), 16); return new Color((v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f, 1f); }
        public static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);
    }
}
