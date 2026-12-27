using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Paws.Core;

namespace Paws.Shared
{
    /// <summary>站着走路时的尺寸和快慢。单位米、秒。</summary>
    public static class WalkMetrics
    {
        /// <summary>站起来比坐着高多少；眼睛离地多高；身子占多大一圈（半径）。</summary>
        public const float Rise = .16f, Radius = .27f;
        public static float EyeHeight => SeatMetrics.Eye.y + Rise;
        /// <summary>平常走多快，按住 Shift 跑多快，从站着到走起来要多久。</summary>
        public const float Walk = 1.85f, Run = 3.7f, Ease = .11f;
        /// <summary>原地跳多高；往下掉得多快（比真的重一点，落得干脆）；离地那一下往上多快。</summary>
        public const float JumpHigh = .42f, Gravity = 11f; public static readonly float JumpSpeed = Mathf.Sqrt(2 * Gravity * JumpHigh);
    }

    /// <summary>
    /// 一只站着、会自己走路的动物。外面只告诉它现在在哪里、看着哪边，走多快、迈哪条腿、身子往哪转都是它自己算的，
    /// 所以联机时只要传位置和视线。
    /// </summary>
    public interface IWalker
    {
        ICharacterRig Rig { get; }
        /// <summary>两脚中间的地面，+Z 是身子朝的方向。</summary>
        Transform Root { get; }
        /// <summary>走到 ground，看着 yaw、pitch（世界方向，度，pitch 往下是正的）。ground 的高度大于 0 就是跳起来了。每帧叫一次。</summary>
        void Step(Vector3 ground, float yaw, float pitch, float dt);
        /// <summary>马上站到那里，不走过去。</summary>
        void Put(Vector3 ground, float yaw);
        /// <summary>正走多快；走了几个来回，每半个来回有一只脚落地。</summary>
        float Speed { get; } float Steps { get; }
        /// <summary>坐在哪里，null 是站着。填上就坐下去；这时 Step 给的位置应该是座位那里。</summary>
        HallSeat Seat { get; set; }
        /// <summary>坐稳了几成；眼睛比站着时低多少。</summary>
        float Sat { get; } float Lower { get; }
        /// <summary>伸手去够世界里的一点，过 seconds 秒收回来。</summary>
        void Reach(HandSide side, Vector3 to, float seconds);
        /// <summary>抽不抽烟。按着 Q 就一直填 true：从怀里摸出一支，一口一口抽，走着坐着都行；松开填 false，吐掉这口就收起来。</summary>
        bool Smoking { get; set; }
        /// <summary>手里那支烟现在的样子，画烟的照着摆。</summary>
        SmokeLook Smoke { get; }
        /// <summary>落地时膝盖一弯，身子低了多少（米）；一共落地几次。</summary>
        float Dip { get; } int Landings { get; }
        /// <summary>把会挡住自己视线的头、帽子、领子放到这一层，自己的镜头不拍这一层，镜子还拍得到。</summary>
        void HeadLayer(int layer);
    }

    /// <summary>手里的烟：有没有、在哪里（+Z 指向烟头）、烟头多亮、一共吐了几口、从哪里往哪边吐。</summary>
    public struct SmokeLook { public bool Out; public Pose At; public float Heat; public int Puffs; public Vector3 Mouth, Way; }

    public interface IWalkerFactory
    {
        IWalker Create(string animalId, Transform parent, AnimalLook look = null);
        /// <summary>先在后台算好，之后 Create 就不卡。</summary>
        Task Warm(string animalId, AnimalLook look = null);
    }

    /// <summary>
    /// 地上哪里能走。摆家具时顺手登记一块，走路时只算平面：撞到墙和家具就贴着边滑过去，不会穿也不会卡住。
    /// </summary>
    public sealed class WalkMap
    {
        struct Block { public Vector2 At, Half, X, Z; public float R; }   // R 大于 0 是圆的，否则是转了方向的方块
        readonly List<Block> blocks = new List<Block>();
        public int Count => blocks.Count;
        public WalkMap Round(float x, float z, float r) { blocks.Add(new Block { At = new Vector2(x, z), R = r }); return this; }
        /// <summary>中心、宽（沿自己的 X）、深（沿自己的 Z）、转了多少度。</summary>
        public WalkMap Box(float x, float z, float w, float d, float yaw = 0)
        {
            float a = yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); blocks.Add(new Block { At = new Vector2(x, z), Half = new Vector2(w, d) * .5f, X = new Vector2(c, -s), Z = new Vector2(s, c) }); return this;
        }
        /// <summary>从 a 到 b 的一道墙，thick 是厚度。</summary>
        public WalkMap Wall(Vector2 a, Vector2 b, float thick = .3f) { var d = b - a; return Box((a.x + b.x) * .5f, (a.y + b.y) * .5f, thick, d.magnitude + thick, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg); }

        /// <summary>离最近的墙或家具还有多远，负数是陷在里面。</summary>
        public float Room(Vector3 p) { float best = 99; foreach (var b in blocks) best = Mathf.Min(best, Gap(b, new Vector2(p.x, p.z), out _)); return best; }
        static float Gap(Block b, Vector2 p, out Vector2 away)
        {
            var d = p - b.At; if (b.R > 0) { float m = d.magnitude; away = m > 1e-5f ? d / m : Vector2.up; return m - b.R; }
            var q = new Vector2(Vector2.Dot(d, b.X), Vector2.Dot(d, b.Z)); var o = new Vector2(Mathf.Abs(q.x) - b.Half.x, Mathf.Abs(q.y) - b.Half.y); float sx = q.x < 0 ? -1 : 1, sz = q.y < 0 ? -1 : 1;
            if (o.x <= 0 && o.y <= 0) { if (o.x > o.y) { away = b.X * sx; return o.x; } away = b.Z * sz; return o.y; }
            var e = new Vector2(Mathf.Max(o.x, 0), Mathf.Max(o.y, 0)); float l = e.magnitude; away = (b.X * (sx * e.x) + b.Z * (sz * e.y)) / l; return l;
        }

        /// <summary>从 from 想走 by 这么远，实际能走到哪。身子按半径 radius 的圆算。others 是别的动物站的地方，挨着会轻轻让开。</summary>
        public Vector3 Move(Vector3 from, Vector3 by, float radius = WalkMetrics.Radius, IEnumerable<Vector3> others = null)
        {
            var p = new Vector2(from.x, from.z); var go = new Vector2(by.x, by.z); int n = Mathf.Clamp(Mathf.CeilToInt(go.magnitude / (radius * .4f)), 1, 400);   // 一小步一小步走，跑得再快也不会穿墙；夹在两样家具的尖角里要多推几次才推得干净
            for (int i = 0; i < n; i++)
            {
                p += go / n; if (others != null) foreach (var o in others) { var d = p - new Vector2(o.x, o.z); float m = d.magnitude, want = radius * 1.7f; if (m < want) p += (m > 1e-4f ? d / m : Vector2.right) * ((want - m) * .35f); }
                for (int k = 0; k < 24; k++) { bool free = true; foreach (var b in blocks) { float g = Gap(b, p, out var away) - radius; if (g < -1e-4f) { p -= away * g; free = false; } } if (free) break; }
            }
            return new Vector3(p.x, from.y, p.y);
        }
    }
}
