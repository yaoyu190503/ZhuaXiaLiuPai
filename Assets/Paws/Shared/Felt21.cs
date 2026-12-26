using UnityEngine;

namespace Paws.Shared
{
    /// <summary>
    /// 二十一点桌子上什么东西放在哪里，桌子的坐标：原点在地上，+Z 朝客人，庄家在 -Z 那边。画桌子和摆牌都照这一份。
    /// 0 号椅子在庄家的左手边，发牌、叫牌都从它开始。
    /// </summary>
    public static class Felt21
    {
        public const int Chairs = 6;
        /// <summary>桌子一半多宽，弯的一边、直的一边各离原点多远；桌沿、桌面多高。</summary>
        public const float W = 1.12f, D = .92f, Back = .24f, Rail = .815f, Top = .797f;
        /// <summary>扑克牌比爪下留牌的牌大一圈，坐着斜看也认得清。</summary>
        public const float CardW = SeatMetrics.CardWidth * 1.24f, CardH = SeatMetrics.CardHeight * 1.24f;
        static float Turn(int chair) => Mathf.Lerp(166, 14, chair / (Chairs - 1f)) * Mathf.Deg2Rad;
        static Vector3 On(int chair, float x, float y, float z) { float a = Turn(chair); return new Vector3(Mathf.Cos(a) * x, y, Mathf.Sin(a) * z); }
        /// <summary>吧凳在哪里，坐着朝哪边。</summary>
        public static Pose Stool(int chair) { var p = On(chair, W + .30f, 0, D + .28f); return new Pose(p, Quaternion.LookRotation(new Vector3(0, 0, .14f) - p)); }
        /// <summary>从庄家看过去的方向：这位客人的牌朝着他自己。</summary>
        static Quaternion Facing(int chair) { var p = On(chair, 1, 0, 1); p.z += .10f; return Quaternion.LookRotation(-p); }
        /// <summary>押注的圈，和分牌、加倍时放到旁边的那一摞。</summary>
        public static Pose Bet(int chair, int hand = 0, int hands = 1) { var q = Facing(chair); return new Pose(On(chair, .845f, Top, .675f) + q * new Vector3(hands > 1 ? (hand - .5f) * .13f : 0, 0, 0), q); }
        /// <summary>保险放在圈的前面一点。</summary>
        public static Vector3 Insurance(int chair) => On(chair, .70f, Top, .545f) + Facing(chair) * new Vector3(.115f, 0, 0);
        /// <summary>第 n 张牌的正中，牌顶朝庄家。后一张往右上错开，角上的数字都露着。</summary>
        public static Pose Card(int chair, int hand, int hands, int n)
        {
            var q = Facing(chair); float side = hands > 1 ? (hand - .5f) * .185f : 0; return new Pose(On(chair, .60f, Top, .435f) + q * new Vector3(side + (n - .5f) * .031f, .0018f * (n + 1), (n - .5f) * .040f), q);
        }
        /// <summary>庄家的牌一字排开，朝着客人。</summary>
        public static Pose House(int n, int of) => new Pose(new Vector3((n - (Mathf.Max(of, 2) - 1) * .5f) * -.120f, Top + .0018f, .090f), Quaternion.Euler(0, 180, 0));
        public static readonly Vector3 Shoe = new Vector3(-.46f, Top + .05f, .02f), Discard = new Vector3(.46f, Top + .01f, .02f), Tray = new Vector3(0, Top + .02f, -.085f), Dealer = new Vector3(0, 0, -.60f);
        /// <summary>坐着的人手边：赢来的筹码收到这里。</summary>
        public static Vector3 Mine(int chair) => On(chair, .99f, Top + .02f, .795f);
    }
}
