using System;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>
    /// 鼻头那一块的骨头。鼻头整块跟着动，往外越远跟得越少，到 Far 就完全不动，所以皮肤、胡须、嘴线和毛一起软软地晃，不会裂开。
    /// </summary>
    public sealed class NoseBones : IBones
    {
        /// <summary>鼻头正中、转轴，头部坐标。Size 是鼻头半宽，Far 是离多远就不动了。</summary>
        public Vector3 Tip, Pivot; public float Size, Far;
        public Matrix4x4[] Binds => new[] { Matrix4x4.identity, Matrix4x4.Translate(-Pivot) };
        public BoneWeight Of(Vector3 p) { float w = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(Size * .9f, Far, (p - Tip).magnitude)); return new BoneWeight { boneIndex0 = 0, weight0 = 1 - w, boneIndex1 = 1, weight1 = w }; }
    }

    /// <summary>
    /// 让鼻子活起来，和耳朵一个道理：头一转，鼻头先落在后面，再弹回来晃几下；平时隔几秒自己嗅一嗅。
    /// 弹簧拉着鼻头上的一个小重物，量头在世界里怎么动，所以谁转的头都会晃。只是好看，不用联机同步。
    /// </summary>
    [DefaultExecutionOrder(401)]
    public sealed class NoseLife : MonoBehaviour
    {
        // ---- 可调的数值 ----
        const float Spring = 3.9f, Damp = .115f;                              // 一秒晃几下；停得多快
        const float Sway = 1.15f, Most = .62f;                                // 晃动夸张多少；最多偏出鼻子半宽的几成
        const float Tilt = 26f, Squash = .20f;                                // 偏的时候跟着歪多少度；往前冲时拉长多少
        const float RestMin = 2.5f, RestMax = 9f, SniffSeconds = .075f;       // 隔多久嗅一次；嗅一下多快
        const float Tiny = 1 / 240f, Jump = .35f;                             // 每小步多久；一下挪这么远算换位置，不晃

        internal Transform Bone; internal NoseBones Plan; internal float Slow = 1;
        Vector3 a, va, was, wasAt, goal, now; Quaternion wasTurn; float next, hold; int sniffs; bool started; System.Random rnd;
        /// <summary>鼻头现在离平常的位置多少米。</summary>
        public float Off { get; private set; }
        public float Size => Plan.Size;
        float R(float x, float y) => x + (y - x) * (float)rnd.NextDouble();

        void OnEnable() => started = false;
        void LateUpdate() => Advance(Time.deltaTime);

        /// <summary>往前走 dt 秒。own=false 时不自己嗅，只跟着头晃，测试用。</summary>
        public void Advance(float dt, bool own = true)
        {
            if (rnd == null) { rnd = new System.Random(GetInstanceID() ^ 7717); next = R(.6f, RestMax); } dt = Mathf.Min(dt, .1f); if (own) Fidget(dt); Swing(dt); started = true;
        }
        /// <summary>马上嗅几下。</summary>
        public void Sniff(int times = 3) { sniffs = times; next = 0; }

        void Fidget(float dt)
        {
            if (hold > 0) { if ((hold -= dt) > 0) return; goal = Vector3.zero; next = --sniffs > 0 ? SniffSeconds * Slow : R(RestMin, RestMax) * Mathf.Sqrt(Slow); return; }
            if ((next -= dt) > 0) return; if (sniffs <= 0) sniffs = rnd.Next(2, 5); goal = new Vector3(R(-.10f, .10f), R(.24f, .34f), .08f) * Plan.Size; hold = SniffSeconds * Slow;
        }
        void Swing(float dt)
        {
            var at = transform.position; var turn = transform.rotation; if (!started || (at - wasAt).sqrMagnitude > Jump * Jump) { wasAt = at; wasTurn = turn; va = Vector3.zero; a = was = at + turn * (Plan.Tip + now); }
            if (dt <= 0) return; int n = Mathf.Clamp(Mathf.CeilToInt(dt / Tiny), 1, 24); float h = dt / n, w = Spring * Mathf.PI * 2 / Mathf.Sqrt(Slow), k = w * w, c = 2 * Damp * w; var d = Vector3.zero;
            for (int i = 1; i <= n; i++)
            {
                float t = (float)i / n; var q = Quaternion.Slerp(wasTurn, turn, t); now = Vector3.Lerp(now, goal, 1 - Mathf.Exp(-h * 30 / Slow));
                var to = Vector3.Lerp(wasAt, at, t) + q * (Plan.Tip + now); EarLife.Pull(ref a, ref va, to, ref was, k, c, h); d = Quaternion.Inverse(q) * (a - to);
            }
            wasAt = at; wasTurn = turn; Pose(now + d * Sway);
        }
        /// <summary>鼻头偏出 d（米，头的坐标）。越推越硬，不会飞出去。</summary>
        public void Pose(Vector3 d)
        {
            float most = Most * Plan.Size, far = d.magnitude; if (far > 1e-6f) d *= most * (float)Math.Tanh(far / most) / far; Off = d.magnitude; if (Bone == null) return; float s = d.z / Plan.Size * Squash;
            Bone.localPosition = Plan.Pivot + d; Bone.localRotation = Quaternion.Euler(-d.y / Plan.Size * Tilt, d.x / Plan.Size * Tilt, 0); Bone.localScale = new Vector3(1 - s, 1 - s, 1 + s * 1.6f);
        }
    }
}
