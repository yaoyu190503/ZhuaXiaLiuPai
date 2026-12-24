using System.Collections.Generic;
using UnityEngine;
using Paws.Shared;

namespace Paws.Characters
{
    /// <summary>
    /// 让眼睛活起来：时不时眨一下（偶尔连眨两下），看看桌上的人、桌子中间和自己的牌，视线停住时也有细小的抖动，往下看时眼皮跟着垂。
    /// 头真的会朝看的人转过去，别人一眼看得出他在看谁。
    /// 没人管的时候看哪里全是随机的，不看任何人手上在做什么，所以盯着别人的眼睛猜不出谁在藏牌。真人看哪边由他自己的鼠标决定，见 Told；陪练警长在盯谁见 Focus。
    /// </summary>
    public sealed class EyeLife : MonoBehaviour, IGaze
    {
        // ---- 可调的数值 ----
        const float BlinkSeconds = .20f, BlinkMin = 1.8f, BlinkMax = 5.5f, Twice = .16f; // 眨一下多久；隔多久眨一次；连眨两下的机会
        const float HoldMin = .8f, HoldMax = 3.0f;                                       // 看一个地方停多久
        const float SideMost = 22, UpMost = 13, DownMost = 18, Snap = 30;                // 眼珠最多转多少度；转过去有多快
        const float TurnSeconds = .17f, TurnShare = .74f, NodShare = .50f;                // 头跟过去有多快；头分担多少，剩下的眼珠转
        const float TurnMost = 60, NodUp = 12, NodDown = 20, FocusOdds = .88f;           // 头最多转多少度；盯人时有多少时间真看着他
        const float Company = 2.7f;                                                      // 多近的算同桌

        internal sealed class One { public Transform Ball, Up, Low; public float Side, Open, Lower, Slant, Yaw; public Vector2 Look; }
        internal readonly List<One> Eyes = new List<One>(); internal ICharacterRig Rig; internal float Slow = 1;
        static readonly List<ICharacterRig> faces = new List<ICharacterRig>();
        internal static void Meet(ICharacterRig r) { faces.RemoveAll(f => f.Root == null); faces.Add(r); }

        /// <summary>有几只眼睛。</summary>
        public int Count => Eyes.Count;
        public Transform Watch { get; set; }
        public Transform Focus { get => focus; set { if (focus == value) return; focus = value; hold = 0; } } Transform focus;
        public Vector2? Told { get; set; }
        public Vector2 Toward { get { if (Told.HasValue) return Told.Value; var s = Bearing(); return new Vector2(s.x, -s.y); } }
        /// <summary>眼睛闭了多少，0 睁开，1 闭上。</summary>
        public float Shut { get; private set; }
        /// <summary>眼珠转了多少度，x 往自己右边，y 往上。</summary>
        public Vector2 Gaze { get; private set; }

        /// <summary>看人时头想跟着转多少度。眼睛先到，头慢半拍。</summary>
        public Vector2 Turn { get; private set; }
        Vector2 turning;

        System.Random rnd; float next, blink = -1, again, hold, jitter; Vector2 tremble; Vector3 aim; Transform aimAt; bool started;
        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();

        void Update() => Advance(Time.deltaTime);
        /// <summary>往前走 dt 秒。测试和截图自己调它。</summary>
        public void Advance(float dt)
        {
            if (rnd == null) rnd = new System.Random(GetInstanceID()); if (!started) { started = true; next = R(.4f, BlinkMax); Choose(); }
            if (Told.HasValue) { hold = 0; aimAt = null; aim = Rig.Seat().TransformPoint(SeatMetrics.HeadCenter + Quaternion.Euler(Told.Value.y, Told.Value.x, 0) * new Vector3(0, 0, 2)); }
            else if ((hold -= dt) <= 0) { var was = Goal(); Choose(); if ((Goal() - was).magnitude > 14 && blink < 0 && R(0, 1) < .45f) blink = 0; } // 眼神大幅挪开时常常顺带眨一下
            if ((jitter -= dt) <= 0) { jitter = R(.25f, 1.1f); tremble = new Vector2(R(-1.7f, 1.7f), R(-1.1f, 1.1f)); }
            var want = Watch != null ? Vector2.zero : Neck(); float vx = turning.x, vy = turning.y; Turn = new Vector2(Mathf.SmoothDamp(Turn.x, want.x, ref vx, TurnSeconds * Slow, 999, Mathf.Max(dt, 1e-4f)), Mathf.SmoothDamp(Turn.y, want.y, ref vy, TurnSeconds * Slow, 999, Mathf.Max(dt, 1e-4f))); turning = new Vector2(vx, vy);
            Gaze = Vector2.Lerp(Gaze, Goal() + tremble, 1 - Mathf.Exp(-dt * Snap / Slow));
            if (blink < 0 && (next -= dt) <= 0) blink = 0;
            if (blink >= 0)
            {
                blink += dt; float t = blink / (BlinkSeconds * Slow); Shut = t < .36f ? Mathf.SmoothStep(0, 1, t / .36f) : t < .48f ? 1 : Mathf.SmoothStep(1, 0, (t - .48f) / .52f); // 闭得快，睁得慢
                if (t >= 1) { Shut = 0; blink = -1; if (again <= 0 && R(0, 1) < Twice) { again = 1; next = .07f; } else { again = 0; next = R(BlinkMin, BlinkMax) * Mathf.Sqrt(Slow); } }
            }
            Pose(1);
        }
        /// <summary>马上眨一下。</summary>
        public void Blink() { if (blink < 0) blink = 0; }
        /// <summary>摆成某个样子，给截图用。</summary>
        public void Hold(Vector2 gaze, float shut) { Gaze = gaze; Shut = shut; Pose(1); }

        /// <summary>awake=0 是刚做好、还没动起来时的样子：看向各自习惯的方向。</summary>
        internal void Pose(float awake)
        {
            foreach (var e in Eyes)
            {
                var look = e.Look * Mathf.Lerp(1, .35f, awake); e.Ball.localRotation = Quaternion.Euler(-look.y - Gaze.y, look.x - e.Yaw * e.Side * .75f + Gaze.x, 0);
                float lift = Mathf.Max(Gaze.y * .55f, 3 - e.Open); // 往下看，上眼皮跟着落；本来就半闭的不再往下掉
                e.Up.localRotation = Quaternion.Euler(0, 0, e.Slant * e.Side * Mathf.Lerp(1, .4f, Shut)) * Quaternion.Euler(Mathf.Lerp(-lift, e.Open + e.Lower * .70f, Shut), 0, 0);
                e.Low.localRotation = Quaternion.Euler(0, 0, e.Slant * .4f * e.Side) * Quaternion.Euler(-Mathf.Lerp(Gaze.y * .25f, e.Lower * .30f + 3, Shut), 0, 0);
            }
        }

        void Choose()
        {
            hold = R(HoldMin, HoldMax) * Slow; aimAt = null; var seat = Rig.Seat(); float r = R(0, 1); if (Watch != null) { if (r < .72f) { aimAt = Watch; return; } aim = Ahead(); return; } if (focus != null && r < FocusOdds) { aimAt = focus; return; }
            var near = new List<Transform>(); foreach (var f in faces) if (f != Rig && f.Root != null && (f.Head.position - Rig.Head.position).sqrMagnitude < Company * Company) near.Add(f.Head);
            if (near.Count == 0) aim = Ahead(); else if (r < .55f) aimAt = near[rnd.Next(near.Count)]; else if (r < .72f) aim = seat.TransformPoint(new Vector3(R(-.25f, .25f), SeatMetrics.TableTop, SeatMetrics.SeatDistance + R(-.3f, .1f))); else if (r < .86f) aimAt = Rig.Anchor(RigAnchor.Fan); else aim = Ahead();
            Vector3 Ahead() => seat.TransformPoint(SeatMetrics.HeadCenter + new Vector3(R(-.75f, .75f), R(-.35f, .25f), 2));
        }
        /// <summary>要看的地方在座位的哪个方向，度，x 往右手边，y 往上。</summary>
        Vector2 Bearing() { var d = Rig.Seat().InverseTransformPoint(aimAt != null ? aimAt.position : aim) - SeatMetrics.HeadCenter; return new Vector2(Mathf.Atan2(d.x, Mathf.Max(.05f, d.z)), Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude)) * Mathf.Rad2Deg; }
        Vector2 Neck() { var b = Bearing(); return new Vector2(Mathf.Clamp(b.x * TurnShare, -TurnMost, TurnMost), Mathf.Clamp(b.y * NodShare, -NodDown, NodUp)); }
        /// <summary>要看的地方在头的哪个方向，度。</summary>
        Vector2 Goal()
        {
            var d = Rig.Head.InverseTransformPoint(aimAt != null ? aimAt.position : aim) - new Vector3(0, .02f, .06f); float side = Mathf.Atan2(d.x, Mathf.Max(.05f, d.z)) * Mathf.Rad2Deg, up = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            return new Vector2(Mathf.Clamp(side, -SideMost, SideMost), Mathf.Clamp(up, -DownMost, UpMost));
        }
    }

    /// <summary>眼珠和眼皮的形状，半径都是 1，摆到头上时再放大。</summary>
    static class EyeShapes
    {
        public static Shape Ball() => Shape.Ball(Ink.EyeWhite, Vector3.zero, Vector3.one, 22, 14);
        /// <summary>绕左右眼角的轴转开的半个壳。上眼皮往脑袋里多留一截，闭眼转下来时后面不会露出缝。</summary>
        static Shape Lid(Ink ink, float from, float to, float r, int rows) => Shape.Sheet(ink, 14, rows + 1, false, (u, v) =>
        {
            float th = u * Mathf.PI, edge = 1f / (rows + 1), rr = v <= 0 ? .97f : r, f = Mathf.Lerp(from, to, Mathf.Max(0, (v - edge) / (1 - edge))) * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(f), Mathf.Sin(th) * Mathf.Cos(f)) * rr;
        });
        /// <summary>上眼皮，深色的边就是眼线。</summary>
        public static Shape Up(float open, float low) => Lid(Ink.Lid, open + 9, 132 + open + low, 1.10f, 12).Add(Lid(Ink.Mouth, open, open + 14, 1.135f, 3));
        public static Shape Low(float low) => Lid(Ink.Lid, -low, -165, 1.07f, 7);
    }
}
