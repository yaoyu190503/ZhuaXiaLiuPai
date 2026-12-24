using UnityEngine;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>界面的声音。现在只有一个：鼠标滑过按钮“啵”一声，连着滑过几个就是“啵啵啵”。大小跟设置里的“音效”走。</summary>
    public static class UiSounds
    {
        // ---- 可调 ----
        /// <summary>相对“音效”多响；两声至少隔多久（秒）；音高上下差多少，每次不完全一样才像泡泡。</summary>
        const float Loud = .55f, Gap = .03f, Wobble = .09f;

        static AudioSource speaker; static AudioClip pop; static float last = -1;
        /// <summary>响过几次，检查用。</summary>
        public static int Pops { get; private set; }

        public static void Pop()
        {
            float now = Time.realtimeSinceStartup; if (Application.isPlaying && now - last < Gap) return; last = now; Pops++; if (!Application.isPlaying) return;
            if (speaker == null) { var g = new GameObject("UiSounds"); Object.DontDestroyOnLoad(g); speaker = g.AddComponent<AudioSource>(); speaker.playOnAwake = false; speaker.spatialBlend = 0; pop = Resources.Load<AudioClip>("Paws/ButtonPop"); }
            speaker.pitch = 1 + Random.Range(-Wobble, Wobble); speaker.PlayOneShot(pop, GameSettings.Current.Volume * Loud);
        }
    }
}
