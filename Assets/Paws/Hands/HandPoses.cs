using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>一个手势：手掌中心、指尖方向、手背方向、肘部方向、手指弯曲。座位坐标系，一律按右手写，左手左右镜像。</summary>
    public struct HandPose
    {
        public Vector3 Pos, Fwd, Back, Pole; public float Curl;
        public HandPose(Vector3 pos, Vector3 fwd, Vector3 back, Vector3 pole, float curl) { Pos = pos; Fwd = fwd.normalized; Back = back; Pole = pole.normalized; Curl = curl; Vector3.OrthoNormalize(ref Fwd, ref Back); }
        public Quaternion Rot => Quaternion.LookRotation(Fwd, Back);
        static Vector3 Flip(Vector3 v) => new Vector3(-v.x, v.y, v.z);
        public HandPose Mirror() => new HandPose { Pos = Flip(Pos), Fwd = Flip(Fwd), Back = Flip(Back), Pole = Flip(Pole), Curl = Curl };
        public HandPose For(HandSide side) => side == HandSide.Right ? this : Mirror();
        public static HandPose Lerp(in HandPose a, in HandPose b, float t)
        {
            var q = Quaternion.Slerp(a.Rot, b.Rot, t);
            return new HandPose { Pos = Vector3.Lerp(a.Pos, b.Pos, t), Fwd = q * Vector3.forward, Back = q * Vector3.up, Pole = Vector3.Slerp(a.Pole, b.Pole, t), Curl = Mathf.Lerp(a.Curl, b.Curl, t) };
        }
    }

    /// <summary>身上的锚点，已经换算到座位坐标系、右手一侧。</summary>
    public struct BodyPoints { public Vector3 Fan, Mouth, Chin, Ashtray; }

    /// <summary>
    /// 每个动作的路线：若干个经过点，中间用平滑曲线连起来。横轴是手走了几成（0 在牌扇，1 到位，正常按住时 1 等于 1.5 秒）。
    /// 路线只看动作和进度，不看有没有夹牌，所以空手和藏牌一模一样，别人只能看牌。
    /// </summary>
    public static class HandPoses
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        const int Max = 8;
        static readonly HandPose[] k = new HandPose[Max]; static readonly float[] at = new float[Max]; static int n;
        static void Key(float q, HandPose p) { at[n] = q; k[n++] = p; }

        /// <summary>动作进度换成手走了几成。最后半秒手停在嘴边或下巴，只有牌往下掉。</summary>
        public static float Way(float progress) => Mathf.Min(1, progress * (HandTiming.ActionSeconds / HandTiming.DropAt));

        /// <summary>扶着牌扇。手在牌背那一侧，掌心朝自己。lone 是独自托牌的程度（左手是 1，右手只是搭着，是 0），width 是牌扇有多宽（0–1）。</summary>
        public static HandPose Rest(in BodyPoints b, float lone, float width) =>
            new HandPose(b.Fan + V(Mathf.Lerp(.070f + .030f * (1 - lone), .122f, width) - HandsTuning.LoneSupport * lone * width, -.054f - .012f * lone, .043f), V(-.42f + .12f * lone, .84f, .30f), V(.10f, -.42f, .90f), V(.80f, -.60f, -.12f), HandsTuning.RestCurl);

        /// <summary>从牌扇背后往上捏住一张牌。空手也会经过这里。</summary>
        static HandPose Pick(in BodyPoints b) => new HandPose(b.Fan + V(.128f, .046f, .086f), V(-.24f, .90f, .36f), V(.10f, -.40f, .90f), V(.80f, -.60f, -.12f), 4);

        /// <summary>夹烟：手指间那个点（掌心坐标）和烟的朝向（掌心坐标里指向烟头）。</summary>
        public struct CigGrip { public Vector3 Point, Dir; }

        public static HandPose Evaluate(HandAction action, float way, in BodyPoints b, in HandPose rest, in CigGrip cig)
        {
            n = 0; Key(0, rest); Key(.15f, Pick(b));
            if (action == HandAction.TouchChin)
            {
                Key(.36f, new HandPose(V(.208f, .985f, .445f), V(-.30f, .92f, .22f), V(.12f, -.18f, .97f), V(.80f, -.60f, -.04f), 4));   // 从牌扇外侧绕过去
                Key(.66f, new HandPose(V(.150f, .965f, .310f), V(-.42f, .90f, .06f), V(.12f, .02f, .99f), V(.78f, -.62f, .05f), 4));
                Key(1f, new HandPose(b.Chin + V(.050f, -.074f, .060f), V(-.52f, .84f, -.12f), V(.12f, .18f, .97f), V(.76f, -.64f, .08f), 4));
            }
            else   // 去烟灰缸取烟，再从侧面举到嘴边
            {
                Key(.28f, new HandPose(V(.250f, .915f, .410f), V(-.80f, .30f, .42f), V(.20f, .02f, .96f), V(.80f, -.48f, -.30f), 14));
                Key(.42f, new HandPose(b.Ashtray - V(-.035f, -.092f, .048f), V(-.40f, -.74f, .50f), V(.14f, .48f, .86f), V(.80f, -.25f, -.52f), 16));
                Key(.58f, new HandPose(V(.275f, .935f, .375f), V(-.76f, .26f, .46f), V(.18f, .06f, .97f), V(.80f, -.45f, -.30f), 16));
                Key(.77f, new HandPose(V(.215f, .985f, .370f), V(-.55f, .72f, .30f), V(.22f, -.10f, .97f), V(.80f, -.58f, -.10f), 16));
                Key(1f, AtMouth(b, cig));
            }
            return Curve(way);
        }

        /// <summary>烟嘴碰到嘴边。位置由烟怎么夹、嘴在哪里反推，口鼻长短不同也对得上。</summary>
        static HandPose AtMouth(in BodyPoints b, in CigGrip cig)
        {
            var p = new HandPose(Vector3.zero, V(-.82f, .50f, .22f), V(.27f, .02f, .96f), V(.78f, -.62f, .06f), 14);
            p.Pos = b.Mouth - p.Rot * (cig.Point - cig.Dir * (HandsTuning.CigHold - .008f)); return p;
        }

        /// <summary>吸完把烟从嘴边拿开一点。amount 0–1。</summary>
        public static HandPose Away(HandPose p, float amount) { p.Pos += V(.075f, -.050f, .055f) * amount; p.Fwd = Vector3.Slerp(p.Fwd, V(-.42f, .86f, .28f).normalized, amount); Vector3.OrthoNormalize(ref p.Fwd, ref p.Back); return p; }

        /// <summary>出牌时手往桌子中间送。</summary>
        public static HandPose Push(in BodyPoints b) => new HandPose(V(.105f, .905f, .500f), V(-.18f, .30f, .93f), V(.05f, .92f, -.30f), V(.80f, -.58f, -.10f), 6);

        /// <summary>抢铃：巴掌拍在自己面前的桌上。lift 是还离桌面多高。</summary>
        public static HandPose Slap(float lift) => new HandPose(HandsTuning.SlapAt + V(0, lift, -lift * .3f), V(-.16f, .35f * lift / HandsTuning.SlapHigh, 1), V(0, 1, 0), V(.86f, -.30f, -.30f), 0);

        /// <summary>伸直手臂指人，总是右手。target 是对方脸的位置（座位坐标系）。人在左边时手臂横过来，抬高一点越过牌扇，手指照样对准他。</summary>
        public static HandPose Point(Vector3 target)
        {
            var d = Toward(target, out float cross); var pos = SeatMetrics.Shoulder + d * HandsTuning.PointReach + V(0, HandsTuning.PointCrossUp * cross, 0); return new HandPose(pos, target - pos, V(.30f, 1, 0), V(.80f, -.60f, -.05f), 6);
        }
        /// <summary>手臂朝哪边伸。cross 是横过身体的程度，0–1。</summary>
        static Vector3 Toward(Vector3 target, out float cross)
        {
            var d = (target - SeatMetrics.Shoulder).normalized; float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, over = Mathf.Max(0, -HandsTuning.PointCross - yaw); cross = Mathf.SmoothStep(0, 1, over / 25); return over > 0 ? Turned(d, yaw + over - over * HandsTuning.PointCrossTurn) : d;
        }
        static Vector3 Turned(Vector3 d, float yaw) { float r = yaw * Mathf.Deg2Rad, flat = new Vector2(d.x, d.z).magnitude; return V(Mathf.Sin(r) * flat, d.y, Mathf.Cos(r) * flat); }
        /// <summary>伸手去指，绕开牌扇。指前面和右边：绕外侧。指左边：手本来就在牌的外面那侧，先翻掌、往前、往上，最后才往左摆，不然小臂会扫到最外侧那张牌。这几个数是试了两百组挑出来的。</summary>
        public static HandPose Reaching(in HandPose rest, in HandPose there, Vector3 target, float up)
        {
            Toward(target, out float cross); var p = HandPose.Lerp(rest, there, Mathf.Lerp(up, Mathf.Pow(up, .4f), cross)); float arc = 4 * up * (1 - up), away = 1 - Mathf.Pow(1 - up, 4);
            p.Pos = V(Mathf.Lerp(rest.Pos.x, there.Pos.x, Mathf.Lerp(up, Mathf.Pow(up, 2.6f), cross)) + .055f * arc * (1 - cross), Mathf.Lerp(rest.Pos.y, there.Pos.y, Mathf.Lerp(up, Mathf.Pow(up, .55f), cross)) + .060f * arc * cross, Mathf.Lerp(rest.Pos.z, there.Pos.z, Mathf.Lerp(up, away, cross)) + Mathf.Lerp(.030f, .170f, cross) * arc); return p;
        }

        /// <summary>揍人时大臂往哪边抬。打左边的人时先往前上方抬，小臂才能从牌扇上面、自己下巴前面过去。</summary>
        public static Vector3 PunchAim(Vector3 target) { Toward(target, out float cross); return Vector3.Slerp((target - SeatMetrics.Shoulder).normalized + V(0, .10f, 0), V(-.22f, .34f, .92f), cross).normalized; }
        /// <summary>揍人时拳头在哪里。out01 是打出去的程度：0 收在肩膀前面，1 打在 target 上。</summary>
        public static HandPose Punch(Vector3 target, float out01)
        {
            var from = SeatMetrics.Shoulder; var d = (target - from).normalized; var cock = from + PunchAim(target) * HandsTuning.PunchCock + HandsTuning.PunchOut; var pos = Vector3.Lerp(cock, target - d * HandsTuning.PunchStop, out01); Toward(target, out float cross); pos.y += HandsTuning.PunchOver * cross * 4 * out01 * (1 - out01); return new HandPose(pos, d, V(.20f, 1, 0), V(.80f, -.60f, -.05f), HandsTuning.FistCurl);
        }

        /// <summary>手按在自己胸口的警徽上：手心朝里，指尖斜着往上。chest 是警徽的位置。</summary>
        public static HandPose OnChest(Vector3 chest) => new HandPose(chest + V(.020f, -.052f, .044f), V(-.30f, .92f, -.10f), V(.10f, .12f, .98f), V(.92f, -.36f, .10f), HandsTuning.BadgeCurl);
        /// <summary>递东西时大臂朝哪边。比揍人低，从胸前过去，不挡住自己的脸。</summary>
        public static Vector3 GiveAim(Vector3 target) { Toward(target, out float cross); return Vector3.Slerp((target - SeatMetrics.Shoulder).normalized + V(0, .06f, 0), V(-.20f, .10f, .97f), cross).normalized; }
        /// <summary>把警徽递出去：out01 是伸出去的程度，1 是指尖碰到 target。路线和揍人一样，从自己的牌上面过去。</summary>
        public static HandPose Give(Vector3 target, float out01)
        {
            var from = SeatMetrics.Shoulder; var d = (target - from).normalized; var cock = from + GiveAim(target) * HandsTuning.PunchCock + HandsTuning.PunchOut; var pos = Vector3.Lerp(cock, target - d * HandsTuning.BadgeStop, out01); pos.y += HandsTuning.PunchOver * .5f * 4 * out01 * (1 - out01); return new HandPose(pos, d, V(.20f, 1, 0), V(.80f, -.60f, -.05f), HandsTuning.BadgeCurl);
        }

        /// <summary>自己镜头里，指人的手往画面中间挪多少。</summary>
        public static Vector3 PointOwnShift(Vector3 target) { var d = Toward(target, out _); return (Turned(d, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg * HandsTuning.PointOwnTurn) - d) * HandsTuning.PointReach; }

        /// <summary>夹着牌跟着鼠标走。给定牌的位置和朝向，反推手掌。card 的 +Y 是牌顶，+Z 是牌背。</summary>
        public static HandPose Holding(Vector3 card, Quaternion rot)
        {
            var hand = rot * Quaternion.Inverse(GripRotation); return new HandPose { Pos = card - hand * GripOffset, Fwd = hand * Vector3.forward, Back = hand * Vector3.up, Pole = V(.80f, -.60f, -.05f).normalized, Curl = 3 };
        }

        /// <summary>牌夹在掌心坐标里的位置和朝向：牌背贴着掌心，所以别人先看到爪背和牌背，看不到牌面。</summary>
        public static Vector3 GripOffset => V(0, -HandsTuning.GripUnder, HandsTuning.GripForward);
        public static Quaternion GripRotation => Quaternion.LookRotation(Vector3.up, Vector3.forward) * Quaternion.Euler(0, 0, HandsTuning.GripTwist);

        /// <summary>
        /// 做动作时夹着的牌该怎么摆（座位坐标系）。从牌扇里抽出来以后，牌横向外侧、从手边露出一截，别人看得见牌背；
        /// 手怎么翻，牌背始终朝桌子那一侧，牌面不会转向别人，也不往头里插。
        /// </summary>
        public static Pose HeldCard(Vector3 palm, Quaternion hand, HandAction action, float way)
        {
            bool smoke = action == HandAction.Smoke; float out1 = Mathf.SmoothStep(0, 1, smoke ? (way - .14f) / .16f : (way - .25f) / .35f);
            var axis = Vector3.Slerp(hand * GripRotation * Vector3.up, (smoke ? V(.985f, .17f, 0) : V(.96f, .22f, 0)).normalized, out1); axis.z *= .35f; axis.Normalize(); var back = Vector3.ProjectOnPlane(V(0, .10f, 1), axis).normalized;
            return new Pose(palm + hand * V(0, -HandsTuning.GripUnder, Mathf.Lerp(.050f, smoke ? 0 : .050f, out1)) + axis * Mathf.Lerp(HandsTuning.GripForward - .050f, smoke ? HandsTuning.SmokePeek : HandsTuning.ChinPeek, out1), Quaternion.LookRotation(back, axis));
        }

        /// <summary>脱手的牌：外面那头先垂下来，贴着胸口从牌扇后面直直掉到桌子底下，越掉越快。t 是 0–1。</summary>
        public static Pose Dropped(in Pose from, float t)
        {
            var to = HandsTuning.DropTo; float turn = Mathf.SmoothStep(0, 1, t / HandsTuning.DropTurn); float y = Mathf.Lerp(from.position.y, to.y, Mathf.Pow(t, HandsTuning.DropPower)), lie = Mathf.SmoothStep(0, 1, (SeatMetrics.TableTop - y) / (SeatMetrics.TableTop - to.y));
            return new Pose(V(Mathf.Lerp(from.position.x, to.x, turn), y, Mathf.Lerp(from.position.z, to.z, turn) + .030f * lie), Quaternion.Slerp(from.rotation, Quaternion.Euler(-HandsTuning.DropLie * lie, 0, 0), turn));
        }

        // ---- 平滑曲线：每个量都走三次曲线，经过点处速度连续 ----
        static HandPose Curve(float q)
        {
            int i = 0; while (i < n - 2 && q > at[i + 1]) i++;
            float h = at[i + 1] - at[i], t = Mathf.Clamp01((q - at[i]) / h), t2 = t * t, t3 = t2 * t;
            float a = 2 * t3 - 3 * t2 + 1, b = (t3 - 2 * t2 + t) * h, c = 3 * t2 - 2 * t3, d = (t3 - t2) * h; var p = new HandPose();
            Vector3 M(System.Func<HandPose, Vector3> f) => f(k[i]) * a + Slope(f, i) * b + f(k[i + 1]) * c + Slope(f, i + 1) * d;
            p.Pos = M(x => x.Pos); p.Fwd = M(x => x.Fwd).normalized; p.Back = M(x => x.Back); p.Pole = M(x => x.Pole).normalized; p.Curl = Mathf.Lerp(k[i].Curl, k[i + 1].Curl, c);
            Vector3.OrthoNormalize(ref p.Fwd, ref p.Back); return p;
        }
        static Vector3 Slope(System.Func<HandPose, Vector3> f, int i)
        {
            if (i == 0) return Vector3.zero;              // 起手、到位时速度为零
            if (i == n - 1) return Vector3.zero;
            return (f(k[i + 1]) - f(k[i - 1])) / (at[i + 1] - at[i - 1]);
        }
    }
}
