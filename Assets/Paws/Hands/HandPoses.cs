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
    public struct BodyPoints { public Vector3 Fan, Mouth, Chin, Nape, Ashtray; }

    /// <summary>
    /// 每个动作的路线：若干个经过点，中间用平滑曲线连起来。横轴是动作进度（0 在牌扇，1 到位，正常按住时 1 等于 2 秒）。
    /// 路线只看动作和进度，不看有没有带牌，所以空手和带牌一模一样。
    /// </summary>
    public static class HandPoses
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        const int Max = 8;
        static readonly HandPose[] k = new HandPose[Max]; static readonly float[] at = new float[Max]; static int n;
        static void Key(float q, HandPose p) { at[n] = q; k[n++] = p; }

        /// <summary>托着牌扇。手在牌背那一侧，掌心朝自己。lone 是另一只手离开的程度，width 是牌扇有多宽（0–1）。</summary>
        public static HandPose Rest(in BodyPoints b, float lone, float width) =>
            new HandPose(b.Fan + V(Mathf.Lerp(.070f, .122f, width) + (HandsTuning.FanLean - HandsTuning.LoneSupport) * lone, -.054f - .012f * lone, .043f), V(-.42f + .12f * lone, .84f, .30f), V(.10f, -.42f, .90f), V(.80f, -.60f, -.12f), HandsTuning.RestCurl);

        /// <summary>从牌扇背后往上捏住一张牌。空手也会经过这里。</summary>
        static HandPose Pick(in BodyPoints b) => new HandPose(b.Fan + V(.128f, .046f, .086f), V(-.24f, .90f, .36f), V(.10f, -.40f, .90f), V(.80f, -.60f, -.12f), 4);

        /// <summary>夹烟：手指间那个点（掌心坐标）和烟的朝向（掌心坐标里指向烟头）。</summary>
        public struct CigGrip { public Vector3 Point, Dir; }

        /// <summary>crowd：另一只手也在脸前的程度（0–1），这时摸下巴的手往外让，两只手不会叠在一起。</summary>
        public static HandPose Evaluate(HandAction action, float q, in BodyPoints b, in HandPose rest, in CigGrip cig, float crowd = 0)
        {
            n = 0; Key(0, rest);
            switch (action)
            {
                case HandAction.LowerHand:   // 先越过桌沿，再放低
                    Key(.15f, Pick(b));
                    Key(.36f, new HandPose(V(.240f, .915f, .430f), V(-.72f, .55f, .30f), V(.12f, -.20f, .95f), V(.80f, -.55f, -.20f), 4));
                    Key(.58f, new HandPose(SeatMetrics.TableEdge + V(.005f, .022f, .012f), V(-.82f, -.32f, .20f), V(.16f, .10f, .98f), V(.78f, -.25f, -.55f), 4));
                    Key(.80f, new HandPose(V(.335f, .665f, .190f), V(-.42f, -.90f, .04f), V(.38f, -.02f, .92f), V(.72f, -.05f, -.70f), 4));
                    Key(1f, new HandPose(SeatMetrics.LowHand, V(-.30f, -.93f, .16f), V(.55f, .02f, .83f), V(.70f, 0f, -.72f), 4));
                    break;
                case HandAction.TouchNape:   // 从脸侧绕到后颈
                    Key(.15f, Pick(b));
                    Key(.30f, new HandPose(V(.208f, 1.030f, .455f), V(-.27f, .92f, .20f), V(.24f, -.16f, .95f), V(.83f, -.55f, -.02f), 4));   // 先往外上方越过牌扇
                    Key(.45f, new HandPose(V(.250f, 1.075f, .300f), V(-.26f, .94f, -.04f), V(.40f, .10f, .90f), V(.87f, -.46f, .08f), 4));
                    Key(.62f, new HandPose(V(.268f, 1.130f, .125f), V(-.20f, .95f, -.22f), V(.52f, .24f, .82f), V(.92f, -.38f, .15f), 4));
                    Key(.82f, new HandPose(V(.232f, 1.165f, -.080f), V(-.68f, .55f, -.48f), V(.72f, .28f, -.63f), V(.90f, -.15f, .40f), 4));
                    Key(1f, new HandPose(b.Nape + V(.050f, .005f, -.045f), V(-.95f, .18f, -.10f), V(-.05f, .15f, -.98f), V(.88f, -.08f, .46f), 4));
                    break;
                case HandAction.TouchChin:
                    Key(.15f, Pick(b));
                    Key(.36f, new HandPose(V(.208f, .985f, .445f), V(-.30f, .92f, .22f), V(.12f, -.18f, .97f), V(.80f, -.60f, -.04f), 4));   // 从牌扇外侧绕过去
                    Key(.66f, new HandPose(V(.150f, .965f, .310f) + V(.040f, -.020f, 0) * crowd, V(-.42f, .90f, .06f), V(.12f, .02f, .99f), V(.78f, -.62f, .05f), 4));
                    Key(1f, new HandPose(b.Chin + V(.050f, -.074f, .060f) + V(.062f, -.040f, 0) * crowd, V(-.52f + .22f * crowd, .84f, -.12f), V(.12f, .18f, .97f), V(.76f, -.64f, .08f), 4));
                    break;
                case HandAction.Smoke:       // 去烟灰缸取烟，再从侧面举到嘴边
                    var take = b.Ashtray - V(-.035f, -.092f, .048f);
                    Key(.17f, new HandPose(V(.250f, .905f, .400f), V(-.86f, .16f, .42f), V(.20f, .02f, .96f), V(.80f, -.48f, -.30f), 14));
                    Key(.32f, new HandPose(take, V(-.40f, -.74f, .50f), V(.14f, .48f, .86f), V(.80f, -.25f, -.52f), 16));
                    Key(.50f, new HandPose(V(.275f, .935f, .375f), V(-.76f, .26f, .46f), V(.18f, .06f, .97f), V(.80f, -.45f, -.30f), 16));
                    Key(.72f, new HandPose(V(.215f, .985f, .370f), V(-.55f, .72f, .30f), V(.22f, -.10f, .97f), V(.80f, -.58f, -.10f), 16));
                    Key(1f, AtMouth(b, cig));
                    break;
            }
            return Curve(q);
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

        /// <summary>伸直手臂指人。target 是对方脸的位置（座位坐标系，已换到右手一侧）。</summary>
        public static HandPose Point(Vector3 target)
        {
            var from = SeatMetrics.Shoulder; var pos = from + (target - from).normalized * HandsTuning.PointReach; return new HandPose(pos, target - pos, V(.30f, 1, 0), V(.80f, -.60f, -.05f), 6);
        }

        /// <summary>自己镜头里，指人的手往画面中间挪多少。</summary>
        public static Vector3 PointOwnShift(Vector3 target)
        {
            var d = (target - SeatMetrics.Shoulder).normalized; float yaw = Mathf.Atan2(d.x, d.z), flat = new Vector2(d.x, d.z).magnitude, y = yaw * HandsTuning.PointOwnTurn; return (V(Mathf.Sin(y) * flat, d.y, Mathf.Cos(y) * flat) - d) * HandsTuning.PointReach;
        }

        /// <summary>夹着牌跟着鼠标走。给定牌的位置和朝向，反推手掌。card 的 +Y 是牌顶，+Z 是牌背。</summary>
        public static HandPose Holding(Vector3 card, Quaternion rot, HandSide side)
        {
            float s = side == HandSide.Right ? 1 : -1; var hand = rot * Quaternion.Inverse(GripRotation(side)); var pos = card - hand * GripOffset;
            var p = new HandPose { Pos = pos, Fwd = hand * Vector3.forward, Back = hand * Vector3.up, Pole = V(.80f * s, -.60f, -.05f).normalized, Curl = 3 }; return p;
        }

        /// <summary>牌夹在掌心坐标里的位置和朝向：牌背贴着掌心，所以别人先看到爪背和牌背，看不到牌面。</summary>
        public static Vector3 GripOffset => V(0, -HandsTuning.GripUnder, HandsTuning.GripForward);
        public static Quaternion GripRotation(HandSide side) => Quaternion.LookRotation(Vector3.up, Vector3.forward) * Quaternion.Euler(0, 0, side == HandSide.Right ? HandsTuning.GripTwist : -HandsTuning.GripTwist);

        /// <summary>
        /// 做动作时夹着的牌该怎么摆（座位坐标系）。牌的长边大致跟着手指，牌背始终朝桌子那一侧：
        /// 手绕到脑后要翻面时，是手绕着牌转，牌面不会转向别人。摸后颈时牌竖起来、从手边露出一角；摸下巴时牌横向外侧。两种都不往头里插。
        /// </summary>
        public static Pose HeldCard(Vector3 palm, Quaternion hand, HandSide side, HandAction action, float q)
        {
            float s = side == HandSide.Right ? 1 : -1, nape = action == HandAction.TouchNape ? Mathf.SmoothStep(0, 1, (q - .45f) / .30f) : 0, chin = action == HandAction.TouchChin ? Mathf.SmoothStep(0, 1, (q - .25f) / .35f) : 0;
            var axis = hand * GripRotation(side) * Vector3.up; axis = Vector3.Slerp(axis, V(.05f * s, 1, 0).normalized, nape); axis = Vector3.Slerp(axis, V(.90f * s, .44f, 0).normalized, chin); axis.z *= .35f; axis.Normalize();
            var back = Vector3.ProjectOnPlane(V(0, .10f, 1), axis).normalized; float pinch = Mathf.Lerp(.050f, .030f, nape);
            return new Pose(palm + hand * V(0, -HandsTuning.GripUnder, pinch) + axis * Mathf.Lerp(HandsTuning.GripForward - .050f, HandsTuning.NapePeek, nape) + axis * (.030f * chin) + V(.020f * s, 0, 0) * nape, Quaternion.LookRotation(back, axis));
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
