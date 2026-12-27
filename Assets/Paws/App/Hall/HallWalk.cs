using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>这一帧按了什么。Move：左右、前后，-1 到 1；Look：鼠标挪了多少像素。</summary>
    public struct HallInput
    {
        public Vector2 Move, Look; public bool Run;
        /// <summary>按了空格：跟前有位子就坐下，坐着就站起来，都不是就跳一下。</summary>
        public bool Space;
        /// <summary>按着 Q：一口一口抽，松开就收起来。</summary>
        public bool Smoke;
        /// <summary>按了一下右键：揍正看着的那位。</summary>
        public bool Punch;
        /// <summary>坐在牌桌边时鼠标放出来了，它在画面的哪里：左右、上下，-1 到 1，中间是 0。</summary>
        public Vector2 Aim;
    }

    /// <summary>本人在大堂里怎么走、往哪看。和键盘鼠标分开，测试可以直接喂。</summary>
    public sealed class HallWalk
    {
        // ---- 可调 ----
        /// <summary>鼠标挪一个像素转多少度；抬头、低头最多多少度；倒着走是往前走的几成。</summary>
        const float PerPixel = .085f, LookUp = 72, LookDown = 70, Backwards = .78f;
        /// <summary>坐着时头最多往两边转多少度；站起来要多久；坐下后用多久把脸转到朝外。坐在二十一点桌边时：平时低头多少度，鼠标移到边上时多转多少。按钮在画面底下，鼠标常在那里，所以往下只多低一点，庄家的脸才一直看得到。</summary>
        const float SeatTurn = 112, Rising = .34f, Settling = .9f, TableDown = 28, AimTurn = 26, AimNod = 14, AimDip = 6;
        /// <summary>落地前多久按的空格也算数，一落地就再跳；在空中时转向慢几倍。</summary>
        const float Early = .12f, Drift = 3;

        public Vector3 At; public float Yaw, Pitch; Vector3 speed, ease, from; float rising, settle, turnV, nodV, up, want;
        /// <summary>两只脚踩着地。</summary>
        public bool Grounded => At.y <= 0 && up <= 0;
        /// <summary>正按着 Q 抽烟。</summary>
        public bool Smoking;
        /// <summary>坐在哪里，null 是站着。</summary>
        public HallSeat Seat { get; private set; }
        /// <summary>在二十一点桌边坐着：鼠标归桌上的按钮用，视线跟着它走一点。</summary>
        public bool AtTable => Seat != null && Seat.Game != "";
        public void Sit(HallSeat s) { Seat = s; speed = ease = Vector3.zero; turnV = nodV = rising = up = want = 0; settle = Settling; }
        public void Stand() { if (Seat == null) return; from = At; Out = Seat.Out; Seat = null; rising = Rising; speed = ease = Vector3.zero; if (Pitch > 12) Pitch = 12; } Vector3 Out;
        public Vector3 Forward => Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
        public WalkSpot Spot => new WalkSpot(At.x, At.z, Yaw, Pitch, Seat != null ? Seat.No : 0, Seat != null ? 0 : At.y, Smoking);
        public void Put(Pose p) { At = p.position; Yaw = p.rotation.eulerAngles.y; Pitch = 0; speed = ease = Vector3.zero; Seat = null; rising = up = want = 0; }

        public void Step(HallInput i, WalkMap map, IReadOnlyList<Vector3> others, float dt)
        {
            if (AtTable)
            {
                At = Vector3.SmoothDamp(At, Seat.At, ref ease, .10f, Mathf.Infinity, Mathf.Max(dt, 1e-5f)); Yaw = Mathf.SmoothDampAngle(Yaw, Seat.Yaw + Mathf.Clamp(i.Aim.x, -1, 1) * AimTurn, ref turnV, .16f, Mathf.Infinity, Mathf.Max(dt, 1e-5f)); float aim = Mathf.Clamp(i.Aim.y, -1, 1); Pitch = Mathf.SmoothDamp(Pitch, TableDown - aim * (aim < 0 ? AimDip : AimNod), ref nodV, .16f, Mathf.Infinity, Mathf.Max(dt, 1e-5f)); return;
            }
            float k = PerPixel * GameSettings.Current.LookSpeed; Yaw = WalkSpot.Turn(Yaw + i.Look.x * k); Pitch = Mathf.Clamp(Pitch - i.Look.y * k, -LookUp, LookDown); if (dt <= 0) return;
            if (Seat != null) { At = Vector3.SmoothDamp(At, Seat.At, ref ease, .10f, Mathf.Infinity, dt); if (settle > 0) { settle -= dt; Yaw = Mathf.SmoothDampAngle(Yaw, Seat.Yaw, ref turnV, .17f, Mathf.Infinity, dt); Pitch = Mathf.SmoothDamp(Pitch, 0, ref nodV, .17f, Mathf.Infinity, dt); return; } float off = Mathf.DeltaAngle(Seat.Yaw, Yaw); if (Mathf.Abs(off) > SeatTurn) Yaw = WalkSpot.Turn(Mathf.MoveTowardsAngle(Yaw, Seat.Yaw + Mathf.Sign(off) * SeatTurn, dt * 420)); return; }
            if (rising > 0) { rising -= dt; At = Vector3.Lerp(Out, from, Mathf.SmoothStep(0, 1, rising / Rising)); return; }   // 从位子上起来，直接挪到旁边的空地，不管挡不挡路
            var go = Vector2.ClampMagnitude(i.Move, 1); if (go.y < 0) go *= Backwards; var goal = Quaternion.Euler(0, Yaw, 0) * new Vector3(go.x, 0, go.y) * (i.Run && go.y > .1f ? WalkMetrics.Run : WalkMetrics.Walk);
            speed = Vector3.SmoothDamp(speed, goal, ref ease, WalkMetrics.Ease * (Grounded ? 1 : Drift), Mathf.Infinity, dt); var to = map.Move(At, speed * dt, WalkMetrics.Radius, others);
            var real = (to - At) / dt; if (real.sqrMagnitude < speed.sqrMagnitude) speed = Vector3.Lerp(speed, real, .5f);   // 顶着墙时速度别一直攒着，一离开墙就窜出去
            if (i.Space) want = Early; if (want > 0) { if (Grounded) { up = WalkMetrics.JumpSpeed; want = 0; } else want -= dt; }
            if (!Grounded) { to.y += up * dt - .5f * WalkMetrics.Gravity * dt * dt; up -= WalkMetrics.Gravity * dt; if (to.y <= 0) to.y = up = 0; } At = to;
        }
    }
}
