using System;
using System.Collections.Generic;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>会动的零件绑在哪几根骨头上。每个点怎么绑只看它在哪里，所以皮和毛会一起动。</summary>
    public interface IBones { Matrix4x4[] Binds { get; } BoneWeight Of(Vector3 p); }

    /// <summary>
    /// 一只耳朵里的三节骨头。耳朵的网格按离耳根多远（0 到 1）绑到骨头上，毛按毛根的位置绑，所以毛跟着皮肤走。
    /// 骨头：0 是焊在头上的耳根，1 从耳根转，2 和 3 在中间和靠尖的地方转。
    /// </summary>
    public sealed class EarBones : IBones
    {
        public BoneWeight Of(Vector3 p) => Weigh(Along(p));
        public const float MidAt = .38f, EndAt = .70f; // 后两节从耳长的哪里开始
        /// <summary>两个转轴和耳尖，耳朵自己的坐标。</summary>
        public Vector3 Mid, End, Tip; public Func<Vector3, float> Along;
        public Matrix4x4[] Binds => new[] { Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.Translate(-Mid), Matrix4x4.Translate(-End) };
        public static BoneWeight Weigh(float t)
        {
            float S(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t)); BoneWeight W(int i, float w) => new BoneWeight { boneIndex0 = i, weight0 = 1 - w, boneIndex1 = i + 1, weight1 = w };
            return t < .16f ? W(0, S(0, .16f)) : t < .54f ? W(1, S(MidAt - .14f, MidAt + .14f)) : W(2, S(EndAt - .14f, EndAt + .14f));
        }
    }

    /// <summary>
    /// 让耳朵活起来。平时隔几秒抖一下，或者朝一边转过去听一会儿，两只各动各的；头一转，耳朵先落在后面，再弹回来晃几下。
    /// 晃动是用弹簧拉着两个小重物算的（一个在耳朵中间，一个在耳尖），直接量头在世界里怎么动，所以谁转的头都一样会晃：预览里拖着转、牌桌上扭头、以后联机时别人甩视角。
    /// 只是好看，不看任何人手上在做什么，也不用联机同步。
    /// </summary>
    [DefaultExecutionOrder(400)] // 等头转完再算
    public sealed class EarLife : MonoBehaviour
    {
        // ---- 可调的数值 ----
        const float RestMin = 2.0f, RestMax = 8.5f, FlickSeconds = .075f;      // 隔多久动一下；抖的那一下多快
        const float ListenMin = .5f, ListenMax = 1.7f;                        // 转过去听多久
        const float Sway = 1.35f;                                             // 晃动夸张多少，1 是照实算
        const float Tiny = 1 / 240f, Jump = .35f;                             // 每小步多久；一下挪这么远算换位置，不晃

        internal sealed class One
        {
            public EarPart Plan; public EarBones Bones; public Transform Holder, Base, Mid, End; public float Side;
            public Vector3 A, VA, B, VB, WasA, WasB, WasAt; public Quaternion WasTurn, Turn = Quaternion.identity;
            public Vector3 Goal, Now; public float Next, Hold, Flicks, Quick; // Goal、Now：往后倒、朝外转、往外歪，度
            /// <summary>耳尖现在离它平常的位置多少度。</summary>
            public float Bent;
        }
        internal readonly List<One> Ears = new List<One>(); internal float Slow = 1;
        /// <summary>有几只会动的耳朵。</summary>
        public int Count => Ears.Count;
        /// <summary>第 i 只的耳尖偏了多少度。</summary>
        public float Bent(int i) => Ears[i].Bent;

        System.Random rnd; bool started;
        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();

        void OnEnable() => started = false; // 藏起来一阵再出现，从静止开始
        void LateUpdate() => Advance(Time.deltaTime);

        /// <summary>往前走 dt 秒。own=false 时不自己抖，只跟着头晃，测试用。</summary>
        public void Advance(float dt, bool own = true)
        {
            if (rnd == null) { rnd = new System.Random(GetInstanceID() ^ 5381); foreach (var e in Ears) e.Next = R(.5f, RestMax); }
            dt = Mathf.Min(dt, .1f); foreach (var e in Ears) { if (own) Fidget(e, dt); Swing(e, dt); } started = true;
        }
        /// <summary>第 i 只马上抖一下。</summary>
        public void Flick(int i) { var e = Ears[i]; e.Flicks = 1; Out(e); }
        /// <summary>摆成某个样子，给截图用：耳朵中间和耳尖各偏多少（米，头的坐标）。</summary>
        public void Hold(Vector3 mid, Vector3 tip) { foreach (var e in Ears) { var q = Quaternion.Inverse(e.Holder.localRotation); Bend(e, q * mid, q * tip); } }

        void Out(One e) { e.Goal = new Vector3(e.Plan.Most * .95f, e.Plan.Most * .5f, -e.Plan.Most * .35f); e.Hold = FlickSeconds * Slow; e.Quick = 34; if (rnd != null) e.Goal *= R(.75f, 1.1f); }
        void Fidget(One e, float dt)
        {
            if (e.Hold > 0)
            {
                if ((e.Hold -= dt) > 0) return; e.Goal = Vector3.zero; if (e.Quick < 20) e.Quick = 10; if (e.Flicks > 0) { e.Flicks--; e.Next = .10f * Slow; } else e.Next = R(RestMin, RestMax) * Mathf.Sqrt(Slow); return;
            }
            if ((e.Next -= dt) > 0) return; if (e.Flicks > 0) { Out(e); return; }
            float r = R(0, 1); if (r < .72f) { e.Flicks = r < .44f ? 0 : r < .64f ? 1 : 2; Out(e); return; } // 抖一下、两下或三下
            var turn = new Vector3(R(-.15f, .35f), R(-1, 1), R(-.35f, .2f)) * e.Plan.Most; Listen(e, turn); if (Ears.Count > 1 && R(0, 1) < .45f) foreach (var o in Ears) if (o != e && o.Hold <= 0) Listen(o, new Vector3(turn.x, turn.y * R(.6f, 1), turn.z));
        }
        void Listen(One e, Vector3 turn) { e.Goal = turn; e.Hold = R(ListenMin, ListenMax) * Slow; e.Quick = 11; e.Flicks = 0; }

        void Swing(One e, float dt)
        {
            var at = e.Holder.position; var turn = e.Holder.rotation; Vector3 mid = e.Bones.Mid, tip = e.Bones.Tip; bool fresh = !started || (at - e.WasAt).sqrMagnitude > Jump * Jump;
            if (fresh) { e.WasAt = at; e.WasTurn = turn; e.VA = e.VB = Vector3.zero; e.A = e.WasA = at + turn * (e.Turn * mid); e.B = e.WasB = at + turn * (e.Turn * tip); }
            if (dt <= 0) return; int n = Mathf.Clamp(Mathf.CeilToInt(dt / Tiny), 1, 24); float h = dt / n, w = e.Plan.Spring * Mathf.PI * 2 / Mathf.Sqrt(Slow), k = w * w, c = 2 * e.Plan.Damp * w; Vector3 da = Vector3.zero, db = Vector3.zero;
            for (int i = 1; i <= n; i++)
            {
                float t = (float)i / n; var p = Vector3.Lerp(e.WasAt, at, t); var q = Quaternion.Slerp(e.WasTurn, turn, t); var back = Quaternion.Inverse(q);
                e.Now = Vector3.Lerp(e.Now, e.Goal, 1 - Mathf.Exp(-h * e.Quick / Slow)); e.Turn = Quaternion.Euler(-e.Now.x, e.Now.y * e.Side, e.Now.z * e.Side);
                var goal = p + q * (e.Turn * mid); Pull(ref e.A, ref e.VA, goal, ref e.WasA, k, c, h); da = back * (e.A - goal);
                var half = Lean(e.Turn * mid, da * Sway, e.Plan.Most); goal = p + q * (half * (e.Turn * tip)); Pull(ref e.B, ref e.VB, goal, ref e.WasB, k * 1.25f, c * 1.1f, h); db = back * (e.B - goal);
            }
            e.WasAt = at; e.WasTurn = turn; Bend(e, da * Sway, db * Sway);
        }
        /// <summary>弹簧把 x 拉向 goal。阻力只看相对快慢，所以匀速走时不会一直歪着。</summary>
        internal static void Pull(ref Vector3 x, ref Vector3 v, Vector3 goal, ref Vector3 was, float k, float c, float h) { var g = (goal - was) / h; was = goal; v += ((goal - x) * k - (v - g) * c) * h; x += v * h; }
        /// <summary>把 from 这根杆子的尖推开 d，要转多少。越推越硬，不超过 most 度。</summary>
        static Quaternion Lean(Vector3 from, Vector3 d, float most)
        {
            float l = from.magnitude; d -= from * (Vector3.Dot(d, from) / (l * l)); float far = d.magnitude; if (far < 1e-6f) return Quaternion.identity; float a = Mathf.Atan2(far, l) * Mathf.Rad2Deg; return Quaternion.AngleAxis(most * (float)Math.Tanh(a / most), Vector3.Cross(from, d));
        }
        static void Bend(One e, Vector3 mid, Vector3 tip)
        {
            var half = Lean(e.Turn * e.Bones.Mid, mid, e.Plan.Most) * e.Turn; var end = Lean(half * (e.Bones.Tip - e.Bones.Mid), tip, e.Plan.Most * 1.15f); end = Quaternion.Inverse(half) * end * half; // 换成中间那节自己的坐标
            e.Base.localRotation = half; e.Mid.localRotation = Quaternion.Slerp(Quaternion.identity, end, .60f); e.End.localRotation = Quaternion.Slerp(Quaternion.identity, end, .55f);
            e.Bent = Vector3.Angle(e.Holder.InverseTransformPoint(e.End.TransformPoint(e.Bones.Tip - e.Bones.End)), e.Bones.Tip);
        }
    }
}
