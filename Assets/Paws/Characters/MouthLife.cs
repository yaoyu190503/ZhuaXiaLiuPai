using UnityEngine;
using Paws.Shared;

namespace Paws.Characters
{
    /// <summary>
    /// 说话时的嘴。闭着的时候整块关掉，脸和以前一模一样；一有声音就张开，声音越响张得越大，“喔、呜”这种偏暗的声音嘴会收圆。
    /// 张得快、合得慢一点，才像在说话，不像在抖。
    /// </summary>
    [DefaultExecutionOrder(410)]
    public sealed class MouthLife : MonoBehaviour, ITalker
    {
        // ---- 可调 ----
        /// <summary>张开、合上各要多久（秒）；多久没人报声音就当作不说了；多小就算闭着。</summary>
        const float OpenSeconds = .030f, CloseSeconds = .050f, RoundSeconds = .10f, Forget = .12f, Closed = .02f;
        /// <summary>比刚才最响的地方低到几成就算两个字中间，嘴要合上；刚才有多响，一秒忘掉多少。</summary>
        const float Dip = .45f, Fade = .8f;
        internal SkinnedMeshRenderer Skin;
        float want, top, dark, open, round, silent = 9;

        public float Open => open;
        public void Say(float loud, float bright) { want = Mathf.Clamp01(loud); dark = 1 - Mathf.Clamp01(bright); silent = 0; }

        void LateUpdate() => Advance(Time.deltaTime);
        /// <summary>往前走 dt 秒。测试和截图自己调它。</summary>
        public void Advance(float dt)
        {
            if ((silent += dt) > Forget) want = 0; top = want <= 0 ? Mathf.Max(0, top - Fade * dt) : Mathf.Max(want, top - Fade * dt); // 真人说话时字和字中间并不是没声音，只是轻一点，所以要跟刚才比
            float goal = want <= 0 ? 0 : Mathf.Clamp((want - top * Dip) / (top * (1 - Dip)), .05f, 1) * Mathf.Lerp(.32f, 1, Mathf.Pow(top, .8f)); // 小声说话也看得出在动
            open += (goal - open) * (1 - Mathf.Exp(-dt / (goal > open ? OpenSeconds : CloseSeconds))); round += ((want > 0 ? dark : 0) - round) * (1 - Mathf.Exp(-dt / RoundSeconds)); if (goal == 0 && open < Closed) open = 0; Pose();
        }
        /// <summary>摆成某个样子，给截图用。</summary>
        public void Hold(float mouth, float roundness) { open = mouth; round = roundness; Pose(); }
        void Pose()
        {
            if (Skin == null) return; bool on = open > 0; if (Skin.enabled != on) Skin.enabled = on; if (!on) return;
            Skin.SetBlendShapeWeight(0, open * (1 - round) * 100); Skin.SetBlendShapeWeight(1, open * round * 100);
        }
        void OnDisable() { open = 0; silent = 9; Pose(); }
    }
}
