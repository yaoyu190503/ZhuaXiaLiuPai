using System;
using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>
    /// 一位说话的人的收听缓冲。网络上的小包有快有慢、会丢会乱序，先攒几包再放，听起来才连贯；丢了一包就用上一包淡着补过去。
    /// 放声音的是另一条线程，所以都上了锁。
    /// </summary>
    public sealed class VoiceBuffer
    {
        // ---- 可调 ----
        /// <summary>攒几包再开始放（一包 20 毫秒）；攒得太多时，超过几包就跳着追上。</summary>
        public const int Lead = 3, Most = 12;
        const int Slots = 64, Bored = Lead * 3 * VoiceFormat.Frame;

        readonly object gate = new object(); readonly float[][] data = new float[Slots][]; readonly bool[] has = new bool[Slots]; readonly float[] now = new float[VoiceFormat.Frame];
        ushort next, newest; bool known, playing; int at = VoiceFormat.Frame, waited, missed; float loud, bright;
        public VoiceBuffer() { for (int i = 0; i < Slots; i++) data[i] = new float[VoiceFormat.Frame]; }

        /// <summary>正在放的这一小段有多响、多亮（0–1）。没声音就是 0。</summary>
        public float Loud { get { lock (gate) return loud; } }
        public float Bright { get { lock (gate) return bright; } }
        public bool Playing { get { lock (gate) return playing; } }
        /// <summary>一共补了几包、因为到得太晚扔了几包。</summary>
        public int Patched { get; private set; }
        public int Late { get; private set; }

        public void Push(ushort order, float[] pcm)
        {
            lock (gate)
            {
                int ahead = known ? (short)(order - next) : 0; if (!known || ahead < -Slots / 2 || ahead >= Slots) { Array.Clear(has, 0, Slots); next = newest = order; known = true; playing = false; waited = 0; ahead = 0; } // 第一次，或者对方重新开始了
                if (ahead < 0) { if (playing || (short)(order - next) < -Lead) { Late++; return; } next = order; } // 还没开始放时来了更早的一包，就从它开始
                int i = order % Slots; if (has[i]) return; Array.Copy(pcm, data[i], VoiceFormat.Frame); has[i] = true; if ((short)(order - newest) > 0) newest = order;
            }
        }

        /// <summary>按 16000 点每秒往外拿。没有声音的地方填 0。返回有没有声音。</summary>
        public bool Read(float[] into, int count)
        {
            lock (gate)
            {
                bool any = false;
                for (int i = 0; i < count; i++) { if (at >= VoiceFormat.Frame && !Turn()) { into[i] = 0; continue; } into[i] = now[at++]; any = true; }
                return any;
            }
        }
        // 换下一包。返回 false 表示现在没东西可放
        bool Turn()
        {
            int stock = known ? (short)(newest - next) + 1 : 0; if (stock < 0) stock = 0;
            if (!playing) { if (stock == 0 || (stock < Lead && ++waited < Bored)) { if (loud > 0) loud = bright = 0; return false; } playing = true; waited = missed = 0; }
            while (stock > Most) { has[next % Slots] = false; next++; stock--; }
            int s = next % Slots; at = 0;
            if (has[s]) { Array.Copy(data[s], now, VoiceFormat.Frame); has[s] = false; next++; missed = 0; }
            else if (missed < 3 && (stock > 0 || missed == 0)) { Fade(); missed++; if (stock > 0) { next++; Patched++; } }
            else if (stock > 0) { next++; Array.Clear(now, 0, now.Length); missed++; Patched++; }
            else { playing = false; waited = 0; loud = bright = 0; at = VoiceFormat.Frame; return false; }
            VoiceMeter.Listen(now, now.Length, out loud, out bright); return true;
        }
        void Fade() { for (int i = 0, j = now.Length - 1; i < j; i++, j--) (now[i], now[j]) = (now[j], now[i]); for (int i = 0; i < now.Length; i++) now[i] *= .8f * (1 - i / (float)now.Length); } // 倒着放一遍，接缝处正好连上
    }

    /// <summary>语音走哪条路出去、从哪条路进来。联机做好以后换成联机的那一条，其他都不用改。</summary>
    public interface IVoiceLink
    {
        void Send(byte[] packet, int length);
        /// <summary>收到一包。座位写在包里。</summary>
        event Action<byte[], int> Got;
        void Tick(float dt);
    }

    /// <summary>
    /// 还没联机时用的：把你的话存下来，等你说完，让一位陪练原样学一遍。
    /// 它学的时候不收新的话，不然喇叭里的声音又进麦克风，会没完没了。
    /// </summary>
    public sealed class ParrotLink : IVoiceLink
    {
        // ---- 可调 ----
        /// <summary>停多久算说完；一口气最多学多久。</summary>
        public const float Pause = .55f, Longest = 8f;
        readonly Queue<byte[]> kept = new Queue<byte[]>(); readonly Stack<byte[]> spare = new Stack<byte[]>(); float quiet, clock; ushort order;
        public event Action<byte[], int> Got;
        /// <summary>由哪个座位来学。</summary>
        public int Seat;
        public bool Speaking { get; private set; }
        /// <summary>关掉时把存的话都扔掉。</summary>
        public bool On { get => on; set { on = value; if (!on) Clear(); } }
        bool on = true;
        public void Clear() { while (kept.Count > 0) spare.Push(kept.Dequeue()); Speaking = false; quiet = 0; }

        public void Send(byte[] packet, int length)
        {
            if (!on || Speaking || length != VoiceCodec.Size) return; var b = spare.Count > 0 ? spare.Pop() : new byte[VoiceCodec.Size]; Array.Copy(packet, b, length); kept.Enqueue(b); quiet = 0; if (kept.Count * VoiceFormat.FrameSeconds >= Longest) Begin();
        }
        void Begin() { Speaking = true; clock = 0; }
        public void Tick(float dt)
        {
            if (kept.Count == 0) { Speaking = false; return; } if (!Speaking) { if ((quiet += dt) >= Pause) Begin(); return; }
            clock += dt; while (clock >= VoiceFormat.FrameSeconds && kept.Count > 0) { clock -= VoiceFormat.FrameSeconds; var b = kept.Dequeue(); b[1] = (byte)Seat; b[2] = (byte)order; b[3] = (byte)(order >> 8); order++; Got?.Invoke(b, VoiceCodec.Size); spare.Push(b); }
            if (kept.Count == 0) { Speaking = false; quiet = 0; }
        }
    }
}
