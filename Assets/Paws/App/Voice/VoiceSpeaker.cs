using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 一位玩家的声音，从他那只动物的嘴边放出来，所以听得出是哪边在说话。
    /// 做法：让 AudioSource 一直放一段全是 1 的声音，Unity 按左右和远近算好音量，再乘上真正的说话声。
    /// 这样比把声音塞进 AudioClip 少等一两百毫秒。
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class VoiceSpeaker : MonoBehaviour
    {
        // ---- 可调 ----
        /// <summary>方向感有多强（0 不分左右，1 完全按位置）；多近算满音量，多远就很轻了（米）。</summary>
        const float Space = .7f, Near = 1.4f, Far = 9f;

        public readonly VoiceBuffer Buffer = new VoiceBuffer(); ITalker mouth; AudioSource source; float step = 1 / 3f; double part; float a, b; float[] scratch = new float[2048]; static AudioClip ones;
        public ITalker Mouth => mouth;

        public static VoiceSpeaker Create(ICharacterRig rig)
        {
            var g = new GameObject("VoiceSpeaker"); g.transform.SetParent(rig.Anchor(RigAnchor.Mouth), false); var s = g.AddComponent<VoiceSpeaker>(); s.mouth = rig.Root.GetComponentInChildren<ITalker>(true); s.Set(); return s;
        }
        void Set()
        {
            source = GetComponent<AudioSource>(); source.playOnAwake = false; source.loop = true; source.spatialBlend = Space; source.minDistance = Near; source.maxDistance = Far; source.rolloffMode = AudioRolloffMode.Linear; source.dopplerLevel = 0; source.priority = 8;
            if (!Application.isPlaying) return; int rate = AudioSettings.outputSampleRate; step = VoiceFormat.Rate / (float)rate; if (ones == null) { var one = new float[rate]; for (int i = 0; i < one.Length; i++) one[i] = 1; ones = AudioClip.Create("Ones", rate, 1, rate, false); ones.hideFlags = HideFlags.DontSave; ones.SetData(one, 0); } source.clip = ones; source.volume = GameSettings.Current.VoiceVolume; source.Play();
        }
        void Update() { source.volume = GameSettings.Current.VoiceVolume; Move(); }
        /// <summary>嘴按正在放的声音张合。</summary>
        public void Move() { if (Buffer.Playing && Buffer.Loud > .08f) MusicPlayer.Duck(.4f, .6f); if (mouth != null && Buffer.Playing) mouth.Say(Buffer.Loud, Buffer.Bright); }

        void OnAudioFilterRead(float[] data, int channels) => Mix(data, channels);
        /// <summary>在声音线程里跑。data 里本来是 1 乘上音量，再乘说话声。</summary>
        public void Mix(float[] data, int channels)
        {
            int n = data.Length / channels, need = (int)(part + n * (double)step), k = 0; if (need > scratch.Length) scratch = new float[need * 2]; Buffer.Read(scratch, need);
            for (int i = 0; i < n; i++) { part += step; if (part >= 1) { part -= 1; a = b; if (k < need) b = scratch[k++]; } float v = a + (b - a) * (float)part; for (int c = 0; c < channels; c++) data[i * channels + c] *= v; }
        }
    }
}
