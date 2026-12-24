using UnityEngine;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>双骨骼 IK：给定手掌的位置和朝向，算出肩和肘怎么转。平时不改骨骼长度，只有揍人时小臂会像橡皮一样拉长。</summary>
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

        /// <summary>
        /// 揍人用的橡皮长手：大臂转向 aim，小臂从手肘一直拉到手掌要去的地方，多远都够得着；手不跟着变长，还能放大一点（fist 倍）。
        /// w 是 0 时和 Solve 一样，1 时手完全顺着小臂。用完要叫 Relax。
        /// </summary>
        public static void Rubber(ArmRig arm, Vector3 palm, Quaternion rot, Vector3 pole, Vector3 aim, float w, float fist)
        {
            Relax(arm); Solve(arm, palm, rot, pole); if (w <= 0) return; Vector3 root = arm.Shoulder.position, was = (arm.Elbow.position - root).normalized, up = rot * Vector3.up;
            var dir = Vector3.Slerp(was, aim.normalized, w); var elbow = root + dir * arm.UpperLength; var hand = Quaternion.Slerp(rot, Quaternion.LookRotation(palm - elbow, up), w); var fore = palm - hand * (arm.Palm.localPosition * fist) - elbow; float k = fore.magnitude / arm.ForeLength;
            arm.Shoulder.rotation = Quaternion.LookRotation(dir, up); arm.Elbow.rotation = Quaternion.LookRotation(fore, hand * Vector3.up); arm.Elbow.localScale = new Vector3(1, 1, k); arm.Wrist.rotation = hand; arm.Wrist.localScale = new Vector3(fist, fist, fist / k);
        }
        public static void Relax(ArmRig arm) { arm.Elbow.localScale = arm.Wrist.localScale = Vector3.one; }
    }
}
