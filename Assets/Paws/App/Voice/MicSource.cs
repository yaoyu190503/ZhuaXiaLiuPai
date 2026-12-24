using System;
using UnityEngine;
using Paws.Core;

namespace Paws.App
{
    /// <summary>声音从哪来：真的麦克风，或者自动检查时合成的假声音。</summary>
    public interface IMicSource
    {
        string[] Names { get; }
        /// <summary>打开。成功返回 null，不行就返回给玩家看的一句话。</summary>
        string Open(string name);
        void Close();
        /// <summary>攒够 20 毫秒就填满 frame 并返回 true。一直调到返回 false。</summary>
        bool Read(float[] frame);
        /// <summary>开着开着断了，例如耳机被拔掉。</summary>
        bool Lost { get; }
    }

    /// <summary>Unity 自带的麦克风接口。声音只在内存里转一秒，不写文件。</summary>
    public sealed class UnityMic : IMicSource
    {
        string device; AudioClip clip; int at, rate; float[] block; float began;
        public string[] Names => Microphone.devices;
        public bool Lost => clip != null && Time.realtimeSinceStartup - began > 1 && !Microphone.IsRecording(device);
        public string Open(string name)
        {
            Close(); var all = Microphone.devices; if (all.Length == 0) return Lang.T("没找到麦克风，插上再试"); device = Array.IndexOf(all, name) >= 0 ? name : null; // null 就是 Windows 里默认的那个
            Microphone.GetDeviceCaps(device, out int lo, out int hi); rate = lo == 0 && hi == 0 ? 48000 : Mathf.Clamp(48000, lo, hi); clip = Microphone.Start(device, true, 1, rate); at = 0; began = Time.realtimeSinceStartup; block = new float[Mathf.RoundToInt(rate * VoiceFormat.FrameSeconds)];
            return clip != null ? null : Lang.T("麦克风打不开，可能正被别的程序占着");
        }
        public void Close() { if (clip == null) return; Microphone.End(device); UnityEngine.Object.Destroy(clip); clip = null; }
        public bool Read(float[] frame)
        {
            if (clip == null) return false; int len = clip.samples, have = (Microphone.GetPosition(device) - at + len) % len; if (have < block.Length) return false; clip.GetData(block, at); at = (at + block.Length) % len;
            float r = block.Length / (float)frame.Length; for (int i = 0; i < frame.Length; i++) { int a = (int)(i * r), b = Mathf.Max(a + 1, Mathf.Min(block.Length, (int)((i + 1) * r))); float s = 0; for (int k = a; k < b; k++) s += block[k]; frame[i] = s / (b - a); } // 降到每秒 16000 点
            return true;
        }
    }

    /// <summary>合成的说话声：啊、咿、呜轮着来，说两秒多停一会儿。自动检查用它，不会去碰真的麦克风。</summary>
    public sealed class FakeMic : IMicSource
    {
        public static bool Speak = true; double clock, phase; float due; readonly System.Random rng = new System.Random(5);
        public string[] Names => new[] { Lang.T("测试用的假麦克风") };
        public bool Lost => false;
        public string Open(string name) { clock = 0; due = Time.realtimeSinceStartup; return null; }
        public void Close() { }
        public bool Read(float[] frame) { if (Time.realtimeSinceStartup < due) return false; due += VoiceFormat.FrameSeconds; Fill(frame, Speak); return true; }
        public void Fill(float[] frame, bool speak)
        {
            for (int i = 0; i < frame.Length; i++) { clock += 1.0 / VoiceFormat.Rate; frame[i] = (speak ? Voice(clock, ref phase) * .25f : 0) + ((float)rng.NextDouble() - .5f) * .004f; }
        }
        /// <summary>每秒四个字，每个字换一个元音。</summary>
        public static float Voice(double t, ref double phase)
        {
            double word = t * 4, k = word - Math.Floor(word); int which = (int)Math.Floor(word) % 3; double env = k < .72 ? Math.Sin(k / .72 * Math.PI) : 0; phase += (128 + 14 * Math.Sin(t * 2.3)) / VoiceFormat.Rate; if (phase >= 1) phase -= 1;
            double f1 = which == 0 ? 780 : which == 1 ? 300 : 340, f2 = which == 0 ? 1250 : which == 1 ? 2350 : 760, pitch = 135, s = 0; for (int h = 1; h <= 24; h++) { double f = h * pitch, g = 1 / (1 + Math.Pow((f - f1) / 130, 2)) + (which == 1 ? .9 : .5) / (1 + Math.Pow((f - f2) / 180, 2)); s += g * Math.Sin(2 * Math.PI * h * phase); }
            return (float)(s * env * .55);
        }
    }
}
