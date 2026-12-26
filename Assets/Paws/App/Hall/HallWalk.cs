using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>这一帧按了什么。Move：左右、前后，-1 到 1；Look：鼠标挪了多少像素。</summary>
    public struct HallInput { public Vector2 Move, Look; public bool Run; }

    /// <summary>本人在大堂里怎么走、往哪看。和键盘鼠标分开，测试可以直接喂。</summary>
    public sealed class HallWalk
    {
        // ---- 可调 ----
        /// <summary>鼠标挪一个像素转多少度；抬头、低头最多多少度；倒着走是往前走的几成。</summary>
        const float PerPixel = .085f, LookUp = 72, LookDown = 70, Backwards = .78f;

        public Vector3 At; public float Yaw, Pitch; Vector3 speed, ease;
        public Vector3 Forward => Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
        public WalkSpot Spot => new WalkSpot(At.x, At.z, Yaw, Pitch);
        public void Put(Pose p) { At = p.position; Yaw = p.rotation.eulerAngles.y; Pitch = 0; speed = ease = Vector3.zero; }

        public void Step(HallInput i, WalkMap map, IReadOnlyList<Vector3> others, float dt)
        {
            float k = PerPixel * GameSettings.Current.LookSpeed; Yaw = WalkSpot.Turn(Yaw + i.Look.x * k); Pitch = Mathf.Clamp(Pitch - i.Look.y * k, -LookUp, LookDown); if (dt <= 0) return;
            var go = Vector2.ClampMagnitude(i.Move, 1); if (go.y < 0) go *= Backwards; var want = Quaternion.Euler(0, Yaw, 0) * new Vector3(go.x, 0, go.y) * (i.Run && go.y > .1f ? WalkMetrics.Run : WalkMetrics.Walk);
            speed = Vector3.SmoothDamp(speed, want, ref ease, WalkMetrics.Ease, Mathf.Infinity, dt); var to = map.Move(At, speed * dt, WalkMetrics.Radius, others);
            var real = (to - At) / dt; if (real.sqrMagnitude < speed.sqrMagnitude) speed = Vector3.Lerp(speed, real, .5f); At = to;   // 顶着墙时速度别一直攒着，一离开墙就窜出去
        }
    }
}
