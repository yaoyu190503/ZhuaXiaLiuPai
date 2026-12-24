using System;
using System.Linq;
using UnityEngine;
using Paws.Core;

namespace Paws.App
{
    /// <summary>
    /// 背景音乐《打烊以后》：古典加爵士，自己写谱、自己合成的（谱子和音色都在 tools/music.py），首尾相接一直循环。
    /// 整个程序只有一个，换场景不断。音量在设置的“音乐”里调，和音效分开。
    /// 吹哨、抢铃、有人说话时自己压低，过后再慢慢回来。切到别的窗口时停住，不会在后台一直响。
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        // ---- 可调 ----
        /// <summary>压低要多久，回来要多久；刚打开时淡入多久。秒。</summary>
        const float DownSeconds = .18f, UpSeconds = 1.8f, FadeIn = 3f;
        /// <summary>设置里拉满时实际多响。留一点余地，不盖过哨声和说话。</summary>
        const float Full = .85f;
        /// <summary>麦克风一直开着时压到几成，免得外放的音乐又被麦克风收进去。</summary>
        public const float OpenMic = .45f;

        public static MusicPlayer Current { get; private set; }
        public AudioSource Source { get; private set; }
        /// <summary>自动检查时不放，免得盖住要听的声音。</summary>
        public bool Quiet;
        /// <summary>现在压到几成，检查用。</summary>
        public float Level => duck;
        float duck = 1, low = 1, until, fade; bool away;

        public static MusicPlayer Ensure()
        {
            if (Current != null) return Current; var g = new GameObject("Music"); DontDestroyOnLoad(g); Current = g.AddComponent<MusicPlayer>();
            Current.Quiet = Environment.GetCommandLineArgs().Any(a => a.EndsWith("SelfTest") || a == "-worldCheck"); var s = Current.Source = g.AddComponent<AudioSource>(); s.clip = Resources.Load<AudioClip>("Paws/Music/AfterHours"); s.loop = true; s.playOnAwake = false; s.spatialBlend = 0; s.priority = 0; s.volume = 0; s.ignoreListenerPause = true;
            if (s.clip == null) Debug.LogError("缺少背景音乐 Resources/Paws/Music/AfterHours.wav"); return Current;
        }

        /// <summary>压低到几成，保持多少秒。几处同时要压时，听最低的。</summary>
        public static void Duck(float to, float seconds) { var m = Current; if (m == null) return; float now = Time.unscaledTime; m.low = now < m.until ? Mathf.Min(m.low, to) : to; m.until = Mathf.Max(m.until, now + seconds); }

        void OnApplicationFocus(bool on) => away = !on && !Application.runInBackground;
        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f), want = Time.unscaledTime < until ? low : 1; duck = Mathf.MoveTowards(duck, want, dt / (want < duck ? DownSeconds : UpSeconds));
            bool on = !Quiet && !away && GameSettings.Current.Music > 0; fade = Mathf.MoveTowards(fade, on ? 1 : 0, dt / (on ? FadeIn : .4f));
            var voice = VoiceHub.Current; bool open = voice != null && voice.Live && !voice.Muted && GameSettings.Current.Voice == 1; if (voice != null && voice.Talking) Duck(.35f, .6f);
            if (on && !Source.isPlaying && Source.clip != null) { if (Source.time > 0) Source.UnPause(); if (!Source.isPlaying) Source.Play(); } else if (!on && fade <= 0 && Source.isPlaying) Source.Pause();
            float v = GameSettings.Current.Music; Source.volume = v * (.4f + .6f * v) * Full * duck * fade * (open ? OpenMic : 1);
        }
        void OnDestroy() { if (Current == this) Current = null; }
    }
}
