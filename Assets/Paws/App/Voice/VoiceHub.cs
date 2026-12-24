using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Paws.Core;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 自己这一头的语音：开麦克风、整理声音、压成小包。整个程序只有一个，换场景也在。
    /// 三个条件都满足才会真的录音：设置里打开了语音，有页面或牌桌正要用，麦克风没出毛病。
    /// </summary>
    public sealed class VoiceHub : MonoBehaviour, IVoice
    {
        /// <summary>按住说话用的键；麦克风出毛病后隔多久再试（秒）；一直一点声音都没有，多久后提醒。</summary>
        public const Key HoldKey = Key.T; const float Retry = 2.5f, Dead = 4f;
        public static VoiceHub Current { get; private set; }

        readonly HashSet<object> wants = new HashSet<object>(); readonly float[] frame = new float[VoiceFormat.Frame]; readonly byte[] packet = new byte[VoiceCodec.Size]; VoiceCodec codec = new VoiceCodec(); readonly VoiceGate gate = new VoiceGate(); IMicSource mic; string opened; float again, dead; ushort order;

        public bool Live { get; private set; }
        public bool Muted { get; set; }
        public bool Talking { get; private set; }
        public float Loud { get; private set; }
        public float Bright { get; private set; }
        public string Problem { get; private set; }
        public string[] Mics => mic.Names;
        public event Action<byte[], int> Packed;
        /// <summary>一共送出去几包，检查用。</summary>
        public int Sent { get; private set; }

        public static VoiceHub Ensure()
        {
            if (Current == null) { var g = new GameObject("Voice"); DontDestroyOnLoad(g); Current = g.AddComponent<VoiceHub>(); bool test = Environment.GetCommandLineArgs().Any(a => a.EndsWith("SelfTest") || a.EndsWith("Smoke") || a == "-worldCheck"); Current.mic = test ? new FakeMic() : (IMicSource)new UnityMic(); PawsFactories.Voice = Current; }
            return Current;
        }

        public void Want(object who, bool on) { if (on) wants.Add(who); else wants.Remove(who); }

        void Update()
        {
            wants.RemoveWhere(w => w is UnityEngine.Object o && o == null); var set = GameSettings.Current; bool should = set.Voice != 0 && wants.Count > 0;
            if (Live && (!should || opened != set.Mic || mic.Lost)) { bool lost = should && mic.Lost; Shut(); if (lost) { Problem = Lang.T("麦克风断开了"); again = Retry; } }
            if (!should) { Problem = null; again = 0; return; }
            if (!Live) { if ((again -= Time.unscaledDeltaTime) > 0) return; Problem = mic.Open(set.Mic); if (Problem != null) { again = Retry; return; } Live = true; opened = set.Mic; dead = 0; gate.Reset(); codec = new VoiceCodec(); }
            bool hold = set.Voice == 2, held = hold && Keyboard.current != null && Keyboard.current[HoldKey].isPressed; for (int i = 0; i < 8 && mic.Read(frame); i++) Take(hold, held); // 卡了一下也最多追八包，旧的话不要紧
        }
        void Take(bool hold, bool held)
        {
            float top = 0; foreach (float x in frame) top = Mathf.Max(top, Mathf.Abs(x)); dead = top > 0 ? 0 : dead + VoiceFormat.FrameSeconds; Problem = dead > Dead ? Lang.T("麦克风没有声音，看看 Windows 的隐私设置里有没有允许使用") : null; // 被系统拦住时，拿到的全是 0
            bool closed = Muted || (hold && !held); if (closed) Array.Clear(frame, 0, frame.Length); bool send = gate.Tidy(frame, held && !Muted); Talking = gate.Talking && !closed;
            if (!send || (closed && !gate.Talking && top == 0)) { Loud = Bright = 0; return; } VoiceMeter.Listen(frame, frame.Length, out float l, out float b); Loud = l; Bright = b; codec.Encode(frame, 0, order++, packet); Sent++; Packed?.Invoke(packet, VoiceCodec.Size);
        }
        void Shut() { mic.Close(); Live = Talking = false; Loud = Bright = 0; }
        void OnDestroy() { if (Live) Shut(); if (Current == this) { Current = null; PawsFactories.Voice = null; } }
    }
}
