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

    /// <summary>搭好的大堂。</summary>
    public interface IHallView
    {
        Transform Root { get; }
        WalkMap Map { get; }
        IReadOnlyList<HallSpot> Spots { get; }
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
