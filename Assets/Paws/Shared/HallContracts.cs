using System.Collections.Generic;
using UnityEngine;

namespace Paws.Shared
{
    /// <summary>大堂里走到跟前能按 E 的东西。</summary>
    public enum HallDo { Game, Place, Shop, Chips, Desk, Mirror, Leave }

    /// <summary>大堂里一处能用的地方。A 到 B 是它朝外的那条边，走到边跟前、看着它就能用。</summary>
    public sealed class HallSpot
    {
        public HallDo Do;
        /// <summary>是哪个游戏、通往哪个地方。别的种类是空的。</summary>
        public string Id = "";
        public Vector3 A, B; public float Reach = 1.35f;
        /// <summary>离 p 最近的那一点。</summary>
        public Vector3 Near(Vector3 p) { var d = B - A; float l = d.sqrMagnitude; return l < 1e-6f ? A : A + d * Mathf.Clamp01(Vector3.Dot(p - A, d) / l); }
    }

    /// <summary>大堂里一个能坐的位子。</summary>
    public sealed class HallSeat
    {
        /// <summary>几号，从 1 开始，联机时传它，所以摆好的先后不能随便换。</summary>
        public int No;
        /// <summary>坐面正中下方的地面；站起来以后站在哪里。坐着脸朝 Yaw。</summary>
        public Vector3 At, Out; public float Yaw;
        /// <summary>坐面多高；上身往前倾多少度；脚往前放多远、踩多高。</summary>
        public float High = .45f, Lean = -5, Knee = .36f, Foot;
        /// <summary>前面有桌子时，手搭在桌沿哪里（往前多远、多高）。0 是手放腿上。</summary>
        public float RestZ, RestY;
        /// <summary>坐下就能玩的游戏和第几把椅子。平常的椅子是空的。</summary>
        public string Game = ""; public int Chair = -1;
        public Vector3 Forward => Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
    }

    /// <summary>搭好的大堂。</summary>
    public interface IHallView
    {
        Transform Root { get; }
        WalkMap Map { get; }
        IReadOnlyList<HallSpot> Spots { get; }
        /// <summary>能坐的位子，第 i 个是 i + 1 号。</summary>
        IReadOnlyList<HallSeat> Seats { get; }
        /// <summary>二十一点桌子，坐标见 Felt21。</summary>
        Transform Table21 { get; }
        /// <summary>第 i 个进来的站在哪里，看着哪边。</summary>
        Pose Spawn(int i);
        /// <summary>告诉更衣镜谁在照：眼睛在哪。走远了镜子就不画。</summary>
        void Reflect(Camera eyes);
        /// <summary>换了语言，招牌重写一遍。</summary>
        void Rewrite();
    }

    /// <summary>站在 p、朝 forward 看的时候，手边是哪一处。都不在跟前就是 null。</summary>
    public static class HallReach
    {
        const float SeatFar = 1.15f, SeatWide = 66f;
        /// <summary>按空格会坐到哪。taken 说这个位子有没有人。</summary>
        public static HallSeat Sit(IReadOnlyList<HallSeat> seats, Vector3 p, Vector3 forward, System.Func<HallSeat, bool> taken = null)
        {
            HallSeat best = null; float score = 1e9f; p.y = forward.y = 0; if (forward.sqrMagnitude < 1e-6f) return null;
            foreach (var s in seats) { var d = s.At - p; d.y = 0; float far = d.magnitude, turn = far < .05f ? 0 : Vector3.Angle(forward, d); if (far > SeatFar || turn > SeatWide) continue; float k = far + turn / 90f; if (k < score && (taken == null || !taken(s))) { score = k; best = s; } } return best;
        }
        const float Wide = 58f;
        public static HallSpot Pick(IReadOnlyList<HallSpot> spots, Vector3 p, Vector3 forward)
        {
            HallSpot best = null; float score = 1e9f; p.y = forward.y = 0; if (forward.sqrMagnitude < 1e-6f) return null;
            foreach (var s in spots)
            {
                var n = s.Near(p); n.y = 0; var d = n - p; float far = d.magnitude; if (far > s.Reach) continue; var mid = (s.A + s.B) * .5f - p; mid.y = 0;
                float turn = Mathf.Min(far < .05f ? 0 : Vector3.Angle(forward, d), Vector3.Angle(forward, mid)); if (turn > Wide) continue; float k = far + turn / 40f; if (k < score) { score = k; best = s; }
            }
            return best;
        }
    }
}
