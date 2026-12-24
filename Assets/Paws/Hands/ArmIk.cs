using UnityEngine;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>双骨骼 IK：给定手掌的位置和朝向，算出肩和肘怎么转。不改骨骼长度。</summary>
    public static class ArmIk
    {
        /// <summary>
        /// palm：手掌中心；rot：手的朝向（+Z 指尖，+Y 手背）；pole：肘部朝哪边弯。都是世界坐标。
        /// 小臂的转动跟着手走，所以手腕只弯不拧。
        /// </summary>
        public static void Solve(ArmRig arm, Vector3 palm, Quaternion rot, Vector3 pole)
        {
            Vector3 wrist = palm - rot * arm.Palm.localPosition, root = arm.Shoulder.position, to = wrist - root;
            float a = arm.UpperLength, b = arm.ForeLength, d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + .02f, a + b - .003f);
            Vector3 dir = to.sqrMagnitude > 1e-8f ? to.normalized : Vector3.forward, side = Vector3.ProjectOnPlane(pole, dir).normalized;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1);
            Vector3 elbow = root + (dir * cos + side * Mathf.Sqrt(1 - cos * cos)) * a, hand = root + dir * d;
            Vector3 fore = (hand - elbow).normalized, up = arm.Shoulder.parent != null ? arm.Shoulder.parent.rotation * new Vector3(0, .5f, .866f) : Vector3.up;
            arm.Shoulder.rotation = Quaternion.LookRotation(elbow - root, up);
            arm.Elbow.rotation = Quaternion.FromToRotation(rot * Vector3.forward, fore) * rot;
            arm.Wrist.rotation = rot;
        }
    }
}
