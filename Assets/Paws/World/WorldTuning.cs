using UnityEngine;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>环境组所有可调的数值都在这里。长度单位米，角度单位度。</summary>
    public static class WorldTuning
    {
        // ── 第一人称镜头 ──
        /// <summary>上下视野角。</summary>
        public const float Fov = 64f;
        /// <summary>默认低头多少度。要同时看到自己的牌扇和对面的脸。</summary>
        public const float RestPitch = 17f;
        /// <summary>抬头和低头的极限，负数是抬头。</summary>
        public const float PitchMin = -22f, PitchMax = 52f;
        /// <summary>左右转头的极限。邻座最偏在 65 度左右。</summary>
        public const float YawMax = 75f;
        /// <summary>按住右键拖过一整个屏幕高度时转多少度。</summary>
        public const float DegreesPerScreen = 95f;
        /// <summary>按 C 回正大约花多少秒。</summary>
        public const float RecenterSeconds = 0.30f;
        /// <summary>只照亮本人手牌的小灯。吊灯在牌的背面，没有它看不清牌面。</summary>
        public const float ReadingPower = 0.105f, ReadingRange = 0.95f;
        public static readonly Color ReadingColor = new Color(1f, .93f, .82f);

        // ── 吊灯 ──
        /// <summary>灯罩口离地高度、半径。低于 1.5 会挡住对面的脸。</summary>
        public const float LampRim = 1.60f, LampRadius = 0.27f, Ceiling = 2.90f;
        /// <summary>主灯亮度。白牌放在桌子正中间也不能过曝。</summary>
        public const float LampPower = 1.02f, LampRange = 7f;
        /// <summary>灯光的硬边和软边角度，决定脸上有多亮、墙上的光到多高。</summary>
        public const float LampInner = 128f, LampOuter = 164f;
        public static readonly Color LampColor = new Color(1f, .84f, .60f);
        /// <summary>桌面反上来的光，照亮爪子和脸朝桌心的一面。</summary>
        public const float BouncePower = 0.17f;
        public static readonly Color BounceColor = new Color(1f, .74f, .48f);
        /// <summary>窗外的冷光和整屋的夜色底光。</summary>
        public const float WindowPower = 0.75f, NightPower = 0.10f;
        public static readonly Color WindowColor = new Color(.42f, .58f, 1f), NightColor = new Color(.45f, .56f, .95f);

        // ── 桌面布置（离桌心的距离） ──
        public const float TrayX = 0.205f, BellZ = 0.185f, PlateRadius = 0.415f;
        public const float MatInner = 0.475f, MatOuter = 0.765f, MatHalfAngle = 19.5f, SlotRadius = 0.515f;

        // ── 配色 ──
        public static readonly Color Ink = PawsMat.Hex("#1D1628"), Cream = PawsMat.Hex("#E9D9B8"), Amber = PawsMat.Hex("#D8962F"), Brass = PawsMat.Hex("#B8863C");
        public static readonly Color Wood = PawsMat.Hex("#8E5A38"), WoodDark = PawsMat.Hex("#55301F"), WoodDeep = PawsMat.Hex("#3A2220");
        public static readonly Color Mat = PawsMat.Hex("#55796C"), MatTrim = PawsMat.Hex("#C9A866"), MatPrint = PawsMat.Hex("#7B9C8A");
        public static readonly Color Wall = PawsMat.Hex("#3C4A66"), Panel = PawsMat.Hex("#4B3238"), PanelLight = PawsMat.Hex("#5C3F42"), Trim = PawsMat.Hex("#6E4B3D");
        /// <summary>每把椅子的坐垫，取自牌面底色，压低了饱和度。</summary>
        public static readonly Color[] Cushions = { PawsMat.Hex("#3B5480"), PawsMat.Hex("#8C4335"), PawsMat.Hex("#3D6B52"), PawsMat.Hex("#65446E"), PawsMat.Hex("#A8783A"), PawsMat.Hex("#46707A") };
    }
}
