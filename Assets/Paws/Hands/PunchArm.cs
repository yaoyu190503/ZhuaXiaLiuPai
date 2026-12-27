using System;
using Paws.Core;
using Paws.Shared;
using UnityEngine;

namespace Paws.Hands
{
    /// <summary>
    /// 盖在别的动作上面的一拳：不管这个人是站着、坐着、拿着牌还是在抽烟，先让他的身子照常摆好，再叫 Step，右手就伸出去打一拳，打完接回原来的姿势。
    /// 走的路线和《爪下留牌》牌桌上那一拳一样，手臂像橡皮一样拉长，多远都够得着。
    /// </summary>
    public sealed class PunchArm
    {
        /// <summary>出拳头几下、收回来最后几下，和原来的姿势掺着来，免得胳膊跳一下。秒。</summary>
        const float In = .07f, Out = .14f;
        readonly ICharacterRig rig; readonly ArmRig arm; Func<Vector3> to; float t = 9; bool hit, away;
        public PunchArm(ICharacterRig rig) { this.rig = rig; arm = rig.Arm(HandSide.Right); }
        /// <summary>这一拳还没收回来。</summary>
        public bool Busy => t < HandTiming.PunchSeconds;
        /// <summary>打出去。target 每帧问一次，他动了拳头也跟着。上一拳还没收回来就不行。</summary>
        public bool Throw(Func<Vector3> target) { if (Busy) return false; to = target; t = 0; hit = false; return true; }
        static float Ease(float x) => Mathf.SmoothStep(0, 1, x);

        /// <summary>身子摆好以后叫。这一帧正好打中就返回 true。</summary>
        public bool Step(float dt)
        {
            if (!Busy) return false; t += dt; ArmIk.Relax(arm); if (!Busy) { away = false; return false; } away = true;
            Quaternion a = arm.Shoulder.rotation, b = arm.Elbow.rotation, c = arm.Wrist.rotation; var root = rig.Root; var inv = Quaternion.Inverse(root.rotation); Vector3 from = arm.Shoulder.position, reach = arm.Palm.position - from, bend = Vector3.ProjectOnPlane(arm.Elbow.position - from, reach); if (bend.sqrMagnitude < 1e-5f) bend = root.rotation * new Vector3(.8f, -.6f, -.05f);
            var rot = inv * arm.Palm.rotation; var rest = new HandPose(root.InverseTransformPoint(arm.Palm.position), rot * Vector3.forward, rot * Vector3.up, inv * bend, 10);
            float wind = Ease(t / HandsTuning.PunchWind), go = Mathf.Clamp01((t - HandsTuning.PunchWind) / (HandTiming.PunchHit - HandsTuning.PunchWind)), back = Ease((t - HandsTuning.PunchHold) / (HandsTuning.PunchBack - HandsTuning.PunchHold)), home = Ease((t - HandsTuning.PunchBack + .06f) / (HandTiming.PunchSeconds - HandsTuning.PunchBack));
            float far = go * go * (1 - back), rubber = Mathf.Clamp01(go * 4) * (1 - Ease((back - .8f) / .2f)), fist = Ease(wind * (1 - home) * 2 - .8f), w = Ease(t / In) * Ease((HandTiming.PunchSeconds - t) / Out);
            var aim = root.InverseTransformPoint(to()); var p = HandPose.Lerp(HandPose.Lerp(rest, HandPoses.Punch(aim, far), wind), rest, home); p.Pos += HandsTuning.PunchArc * (4 * (wind * (1 - wind) + home * (1 - home)));
            ArmIk.Rubber(arm, root.TransformPoint(p.Pos), root.rotation * p.Rot, root.rotation * p.Pole, root.rotation * HandPoses.PunchAim(aim), rubber, Mathf.Lerp(1, HandsTuning.PunchBig, rubber));
            if (w < 1) { arm.Shoulder.rotation = Quaternion.Slerp(a, arm.Shoulder.rotation, w); arm.Elbow.rotation = Quaternion.Slerp(b, arm.Elbow.rotation, w); arm.Wrist.rotation = Quaternion.Slerp(c, arm.Wrist.rotation, w); }
            for (int i = 0; i < arm.Fingers.Length; i++) arm.Fingers[i].localRotation = Quaternion.Slerp(arm.Fingers[i].localRotation, Quaternion.Euler(i == 4 ? HandsTuning.FistThumb : HandsTuning.FistCurl, 0, 0), fist);
            if (hit || t < HandTiming.PunchHit) return false; hit = true; return true;
        }
        /// <summary>不打了，胳膊变回原来的长短。</summary>
        public void Drop() { t = 9; if (away) ArmIk.Relax(arm); away = false; }
    }
}
