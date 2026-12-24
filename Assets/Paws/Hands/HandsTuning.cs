using UnityEngine;

namespace Paws.Hands
{
    /// <summary>
    /// 动作组所有可调的画面数值。长度米，时间秒。动作 2 秒、收手 0.12 秒这类规则时间在 HandTiming 和 HandsModel。
    /// 手的路线在 HandPoses。
    /// </summary>
    public static class HandsTuning
    {
        // ── 牌扇 ──
        /// <summary>相邻两张牌张开多少弧度、转轴在牌中心下面多远。和网页的比例一致。</summary>
        public const float FanStep = 0.190f, FanRadius = 0.187f;
        /// <summary>牌扇向后仰多少度。太大对面看不清牌背，太小自己看不清牌面。</summary>
        public const float FanTilt = 25f;
        /// <summary>相邻两张牌前后错开多少，防止闪面。</summary>
        public const float FanGap = 0.0021f;
        /// <summary>选中的牌抬高多少，鼠标指着时抬高多少，抬起要多久。</summary>
        public const float SelectLift = 0.034f, HoverLift = 0.007f, LiftSeconds = 0.12f;
        /// <summary>轮到自己时，能打的牌抬高多少；不能打的牌压到多暗。</summary>
        public const float FitLift = 0.013f; public static readonly Color DimColor = new Color(.40f, .39f, .46f);
        /// <summary>牌扇往左手靠多少米。左手一个人拿着，右手空出来干活。</summary>
        public const float FanLeft = 0.050f;

        /// <summary>牌扇最多张开多少，正好是 7 张的宽度。牌再多就排密一点，不会伸到手和手臂里去。</summary>
        public const float FanSpan = FanStep * (Paws.Core.HandTiming.StartingCards - 1);
        /// <summary>摸牌：先停多久（等指人的手放下），再用多久飞到手里；先飞到自己那一格上方多高、往自己这边让多少，再竖直滑下来。太低会穿过爪尖。</summary>
        public const float DrawWait = 0.80f, TakeWait = 0.25f, DrawWaitTurn = 0.05f, DrawSeconds = 0.85f, DrawAbove = 0.165f, DrawNear = 0.012f;
        /// <summary>走到几成时开始立起来（太早邻座会看到牌面）、几成时到牌扇上方并立好、几成时开始往下滑。</summary>
        public const float DrawTurnFrom = 0.30f, DrawOver = 0.70f, DrawDrop = 0.62f;

        // ── 夹在手里的牌 ──
        /// <summary>牌中心在手掌前方多远、歪多少度。越大露得越多。</summary>
        public const float GripForward = 0.074f, GripTwist = 13f, GripUnder = 0.033f;
        /// <summary>手走到几成时开始夹牌、哪里夹稳。</summary>
        public const float GrabFrom = 0.11f, GrabTo = 0.19f;
        /// <summary>藏牌时，牌从手边往外露出多少，越大露得越多。别人靠这一角抓牌，不能调到看不见。</summary>
        public const float SmokePeek = 0.078f, ChinPeek = 0.054f;
        /// <summary>牌脱手以后往下掉：掉到哪里（座位坐标，胸口和桌沿之间、桌板下面、腿上面）、越掉越快的程度、掉到几成时已经竖直。桌板和大腿之间放不下一张竖着的牌，所以落到腿上时顺势躺倒 DropLie 度。</summary>
        public static readonly Vector3 DropTo = new Vector3(0f, .602f, .238f); public const float DropPower = 1.7f, DropTurn = .42f, DropLie = 66f;

        // ── 揍人 ──
        /// <summary>先往后收拳到什么时候、拳头停在脸上到什么时候、收回来到什么时候，秒。打到的时刻是 HandTiming.PunchHit。</summary>
        public const float PunchWind = 0.13f, PunchHold = 0.36f, PunchBack = 0.70f;
        /// <summary>出拳前拳头离肩膀多远；拳头打到时放大几倍、离脸多远停下；打左边的人时从自己牌上面抬多高越过去；握拳弯多少度。</summary>
        public const float PunchCock = 0.24f, PunchBig = 1.35f, PunchStop = 0.040f, PunchOver = 0.07f, FistCurl = 128f, FistThumb = -8f;
        /// <summary>收拳和收手时，手从牌扇外侧绕多远（右、上、前，米）；肩膀前面那一下再往外多少。</summary>
        public static Vector3 PunchArc = new Vector3(.07f, -.08f, .16f), PunchOut = new Vector3(.07f, .01f, 0);
        /// <summary>挨揍时头歪多少度（左右、后仰、侧倾），本人的镜头歪多少度。</summary>
        public static readonly Vector3 KnockHead = new Vector3(24f, 11f, 9f); public static readonly Vector2 KnockEye = new Vector2(5.5f, 2.5f);

        // ── 手臂 ──
        /// <summary>左手往牌扇中间托多少。托得太靠里，小臂会穿过最外侧那张牌。</summary>
        public const float LoneSupport = 0.024f;
        /// <summary>6 人桌左右两边挨得近，别人的牌扇往他自己怀里收多少，免得贴着镜头挡画面。只影响别人的样子。</summary>
        public const float FanTuckIn = 0.055f;
        public const float RestCurl = 8f;
        /// <summary>拇指：托牌时藏在牌后（不挡数字），做动作时绕到前面捏住。空手也一样。</summary>
        public const float ThumbRest = -4f, ThumbPinch = 27f, ThumbSmoke = 14f;

        // ── 警长指人 ──
        /// <summary>手掌伸到离肩膀多远、伸出去要多久。</summary>
        public const float PointReach = 0.455f, PointSeconds = 0.24f;
        /// <summary>目标在左边时右手要横过来：偏过多少度开始手臂不再跟着转（只有手指还对准他）、超出的部分还跟几成、手抬高多少好越过牌扇。</summary>
        public const float PointCross = 12f, PointCrossTurn = .30f, PointCrossUp = .125f;
        /// <summary>指紧挨着的人时，手会伸到自己的画面外。只在自己的镜头里，把手臂偏出去的角度收到这么多成。</summary>
        public const float PointOwnTurn = 0.30f;
        /// <summary>指人时食指、其余三指、拇指各弯多少度；食指伸长几倍，爪子短，伸长一点才看得出在指谁。</summary>
        public const float PointIndex = -9f, PointCurl = 138f, PointThumb = 62f, PointLong = 1.32f;

        // ── 交接警徽 ──
        /// <summary>从这一步开始算，秒：手摸到自己胸口的警徽、拿起来、伸到对方胸前、按着别好、手收回来。</summary>
        public const float BadgeTake = .42f, BadgeLift = .56f, BadgeReach = 1.14f, BadgePin = 1.46f, BadgeHome = 2.08f;
        /// <summary>手掌停在离对方胸口多远（指尖正好碰到）；别的时候往前按多少；伸长以后手放大几倍；手指弯多少。</summary>
        public const float BadgeStop = .088f, BadgePress = .016f, BadgeBig = 1.18f, BadgeCurl = 26f;
        /// <summary>警徽捏在掌心前面哪里（手掌坐标）。</summary>
        public static readonly Vector3 BadgeGrip = new Vector3(0f, -.012f, .080f);
        /// <summary>对方是自己时，警徽先递到眼前哪里（镜头坐标），再落到胸口。</summary>
        public static readonly Vector3 BadgeShown = new Vector3(.015f, -.045f, .47f);
        /// <summary>这时警徽比手指再靠近眼睛多少、高多少，不让手挡住。</summary>
        public const float BadgeNear = .055f, BadgeUp = .030f;

        // ── 抢铃拍桌 ──
        /// <summary>按下空格多久手拍到桌面、停到什么时候、什么时候收回来。抬起多高再拍下去。</summary>
        public const float SlapDown = .085f, SlapHold = .50f, SlapBack = .90f, SlapHigh = .10f;
        /// <summary>拍在自己面前哪里（右手，掌心）。</summary>
        public static readonly Vector3 SlapAt = new Vector3(.205f, .748f, .520f);

        // ── 被抓的牌收回来 ──
        /// <summary>判对以后等多久抽出来、抽出多高、整个过程多久。</summary>
        public const float FlashWait = .30f, FlashLift = .088f, FlashSeconds = 1.75f;

        // ── 出牌 ──
        /// <summary>屏幕高度的几成以上算桌面，松手就打出。</summary>
        public const float DropLine = 0.38f;
        /// <summary>拖动多少像素（按 900 高）才算拖牌。</summary>
        public const float DragPixels = 9f;
        /// <summary>落桌的速度：1 是匀速，越大越像甩下去。弃牌每张多厚、整叠最多多高。</summary>
        public const float SlamPower = 1.7f, PileStep = 0.0016f, PileMax = 0.030f;
        public const float FlySeconds = 0.36f, CarryDistance = 0.47f, CarryDeepest = 0.50f, MaxReach = 0.520f;

        /// <summary>陪练出牌时，先把牌举到自己面前哪里、向前倾多少度，再甩到桌上。量过：6 人桌倾到 30 度以上，邻座就看得到牌面。</summary>
        public static readonly Vector3 PullAt = new Vector3(.055f, 1.02f, .48f); public const float PullTilt = 18f;

        // ── 抽烟 ──
        public const float CigFilter = 0.026f, CigPaper = 0.058f, CigRadius = 0.0048f;
        /// <summary>手指夹在离烟嘴末端多远的地方。</summary>
        public const float CigHold = 0.041f;
        /// <summary>手走到几成时拿起烟、拿稳。</summary>
        public const float CigFrom = 0.38f, CigTo = 0.42f;
        /// <summary>
        /// 本人视角里，抽烟和摸下巴时手离镜头太近，会挡住手牌。所以只在自己的镜头里把手往外下方挪这么多，
        /// 别人看到的仍然是正好在嘴边、下巴上。设成零就没有这个差别。
        /// </summary>
        public static readonly Vector3 OwnSmokeShift = new Vector3(.105f, -.085f, .055f), OwnChinShift = new Vector3(.085f, -.050f, .050f);
        /// <summary>举到嘴边以后循环：吸多久、拿开多久、整轮多久。</summary>
        public const float Inhale = 1.0f, SmokeLoop = 4.6f;
        /// <summary>本人吐的烟再淡一些，免得挡住对面。</summary>
        public const float OwnSmoke = 0.32f;
        /// <summary>烟雾提亮几倍。暗屋里不提亮会像一团灰。</summary>
        public const float PuffBright = 1.9f;
        /// <summary>吐烟：每团几片、活多久、最浓时的不透明度。</summary>
        public const int PuffCount = 7; public const float PuffLife = 1.9f, PuffAlpha = 0.46f;

        // ── 界面 ──
        /// <summary>按键面板离屏幕底边多远（按 900 高）。</summary>
        public const float HudBottom = 12f;

        // ── 其他座位 ──
        /// <summary>头轻轻转动的幅度（度）。</summary>
        public const float HeadSway = 9f;
        /// <summary>慢放倍率，和网页一致。</summary>
        public const float SlowMotion = 0.35f;
    }

    /// <summary>动作组自己的时钟倍率，只影响双手，不影响环境。</summary>
    public static class HandsClock { public static float Scale = 1f; }
}
