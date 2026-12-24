using UnityEngine;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>环境组所有可调的数值都在这里。长度单位米，角度单位度。</summary>
    public static class WorldTuning
    {
        // ── 第一人称镜头 ──
        /// <summary>默认低头多少度。视野角（在设置里，50–80）越窄，头要低一点，才能同时看到自己的牌扇和对面的脸。</summary>
        public static float RestPitch(float fov) => Mathf.Lerp(20f, 14f, Mathf.InverseLerp(50f, 80f, fov));
        /// <summary>抬头和低头的极限，负数是抬头。</summary>
        public const float PitchMin = -22f, PitchMax = 52f;
        /// <summary>左右转头的极限。邻座最偏在 65 度左右。</summary>
        public const float YawMax = 75f;
        /// <summary>按住右键拖过一整个屏幕高度时转多少度，再乘以设置里的镜头速度。</summary>
        public const float DegreesPerScreen = 95f;
        /// <summary>按 C 回正大约花多少秒。</summary>
        public const float RecenterSeconds = 0.30f;
        /// <summary>只照亮本人手牌的小灯，只有本人看得到。吊灯在牌的背面，没有它看不清牌面。
        /// 位置在头顶后上方（座位坐标），光锥对准牌扇，避开自己的肩膀；照程刚好到不了桌面。</summary>
        public static readonly Vector3 ReadingFrom = new Vector3(0f, 1.65f, -0.15f);
        public const float ReadingPower = 2.3f, ReadingRange = 1.15f, ReadingInner = 34f, ReadingOuter = 52f;
        public static readonly Color ReadingColor = new Color(1f, .93f, .82f);

        // ── 吊灯 ──
        /// <summary>灯罩口离地高度、半径。低于 1.5 会挡住对面的脸。</summary>
        public const float LampRim = 1.60f, LampRadius = 0.27f, Ceiling = 2.90f;
        /// <summary>主灯亮度。白牌放在桌子正中间也不能过曝。</summary>
        public const float LampPower = 1.24f, LampRange = 5.5f;
        /// <summary>光源比灯罩口高多少。抬高一点，桌子中间和桌边才亮得均匀，影子也更细。</summary>
        public const float LampLift = 0.24f;
        /// <summary>阴影偏移。调大了影子会和物体脱开，调小了表面会起条纹。</summary>
        public const float ShadowBias = 0.12f, ShadowNormalBias = 0.15f;
        /// <summary>灯光的硬边和软边角度，决定脸上有多亮、墙上的光到多高。</summary>
        public const float LampInner = 118f, LampOuter = 156f;
        public static readonly Color LampColor = new Color(1f, .95f, .86f);
        /// <summary>桌面反上来的光，照亮爪子和脸朝桌心的一面。</summary>
        public const float BouncePower = 0.18f;
        public static readonly Color BounceColor = new Color(1f, .97f, .94f);
        /// <summary>灯罩顶上漏出去的光，只在天花板上晕开一圈暖色，不影响桌面。</summary>
        public const float UpPower = 0.8f;
        /// <summary>窗外的冷光和整屋的夜色底光。</summary>
        public const float WindowPower = 0.70f, NightPower = 0.24f;
        public static readonly Color WindowColor = new Color(.55f, .68f, 1f), NightColor = new Color(.66f, .72f, .92f);

        // ── 桌面布置（离桌心的距离）。铭牌要矮、要靠里，不然会挡住对面看桌垫上的缝 ──
        public const float TrayX = 0.178f, TraySize = 0.088f, BellZ = 0.185f, PlateRadius = 0.38f;
        public const float MatInner = 0.475f, MatOuter = 0.765f, MatHalfAngle = 20f, SlotRadius = 0.515f;

        // ── 配色 ──
        /// <summary>自发光的颜色。发光通道按线性值算，直接写颜色会发白，这里先换算。</summary>
        public static Material Glow(string hex, float power) => PawsMat.Glow(PawsMat.Hex(hex), power);
        public static readonly Color Ink = PawsMat.Hex("#1D1628"), Cream = PawsMat.Hex("#E9D9B8"), Amber = PawsMat.Hex("#D8962F"), Brass = PawsMat.Hex("#B8863C");
        public static readonly Color Wood = PawsMat.Hex("#86573C"), WoodDark = PawsMat.Hex("#55301F"), WoodDeep = PawsMat.Hex("#3A2220");
        public static readonly Color Mat = PawsMat.Hex("#55796C"), MatTrim = PawsMat.Hex("#C9A866"), MatPrint = PawsMat.Hex("#7B9C8A");
        public static readonly Color Wall = PawsMat.Hex("#667073"), Panel = PawsMat.Hex("#644749"), PanelLight = PawsMat.Hex("#775655"), Trim = PawsMat.Hex("#8A6450");
        /// <summary>每把椅子的坐垫，取自牌面底色，压低了饱和度。</summary>
        public static readonly Color[] Cushions = { PawsMat.Hex("#3B5480"), PawsMat.Hex("#8C4335"), PawsMat.Hex("#3D6B52"), PawsMat.Hex("#65446E"), PawsMat.Hex("#A8783A"), PawsMat.Hex("#46707A") };
    }
}
