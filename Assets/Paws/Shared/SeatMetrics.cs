using UnityEngine;

namespace Paws.Shared
{
    /// <summary>
    /// 牌桌和身体的统一尺寸，单位米。环境、动物、动作三组都照它做，改这里要先跟主会话说。
    /// 座位坐标系：原点在座位正下方的地面，+Z 朝桌子中心，+X 是动物自己的右手边。
    /// </summary>
    public static class SeatMetrics
    {
        public const float TableTop = 0.72f, TableRadius = 0.80f, TableThickness = 0.05f, SeatDistance = 1.08f;
        /// <summary>桌沿在座位坐标系里的 Z。</summary>
        public const float EdgeZ = SeatDistance - TableRadius;

        public static readonly Vector3 Eye = new Vector3(0f, 1.20f, 0.10f);
        public static readonly Vector3 HeadCenter = new Vector3(0f, 1.18f, 0.02f);
        public static readonly Vector3 Shoulder = new Vector3(0.21f, 0.98f, 0.02f);   // 右肩；左肩 X 取反
        public const float UpperArm = 0.27f, ForeArm = 0.26f, HandLength = 0.12f;

        public static readonly Vector3 Fan = new Vector3(0f, 0.93f, 0.42f);           // 牌扇中心
        public static readonly Vector3 FanHand = new Vector3(0.085f, 0.885f, 0.395f); // 右手托牌扇时手掌的位置
        public static readonly Vector3 Mouth = new Vector3(0f, 1.10f, 0.24f);         // 每只动物口鼻长度不同，以骨架给的为准
        public static readonly Vector3 Chin = new Vector3(0f, 1.02f, 0.18f);
        public static readonly Vector3 Nape = new Vector3(0.07f, 1.12f, -0.12f);
        public static readonly Vector3 ChestPocket = new Vector3(0f, 0.80f, 0.17f);
        public static readonly Vector3 TableEdge = new Vector3(0.30f, 0.79f, 0.27f);  // 垂手时先越过这里
        public static readonly Vector3 LowHand = new Vector3(0.31f, 0.56f, 0.20f);    // 再放到桌沿下面
        public static readonly Vector3 Ashtray = new Vector3(0.30f, 0.735f, 0.40f);
        public static readonly Vector3 PalmRest = new Vector3(0.20f, 0.735f, 0.42f);

        /// <summary>牌堆放在桌上哪里，从桌心算：正中间的圆垫上，谁都够得着。打出的牌在各人自己的牌架上，见 PileStand。</summary>
        public static readonly Vector3 DrawPile = new Vector3(0f, TableTop + .0032f, 0f);

        /// <summary>牌的实际大小（为了看得清，比真牌大）。宽高比和牌面图 510×740 一致。</summary>
        public const float CardWidth = 0.090f, CardHeight = CardWidth * 740f / 510f, CardThickness = 0.0012f;

        public static Vector3 For(Vector3 right, Paws.Core.HandSide side) => side == Paws.Core.HandSide.Right ? right : new Vector3(-right.x, right.y, right.z);

        /// <summary>第 index 个座位。0 号在桌子的 -Z 方向，面朝 +Z；其余从上往下看顺时针排。</summary>
        public static Pose Seat(int index, int count)
        {
            float a = 360f / count * index; var rot = Quaternion.Euler(0f, a, 0f);
            return new Pose(rot * new Vector3(0f, 0f, -SeatDistance), rot);
        }
    }
}
