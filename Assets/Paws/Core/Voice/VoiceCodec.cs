using System;

namespace Paws.Core
{
    /// <summary>语音的统一格式：单声道，每秒 16000 个点，20 毫秒一小包。</summary>
    public static class VoiceFormat
    {
        public const int Rate = 16000, Frame = 320;
        public const float FrameSeconds = Frame / (float)Rate;
    }

    /// <summary>
    /// 把 20 毫秒的声音压成一个小包，再解开。用的是公开的 IMA ADPCM 算法：每个点只记 4 位，一个人说话每秒约 8 千字节。
    /// 每个包都带着自己的起点，路上丢了哪一包都不影响后面的。
    /// 包的样子：[0] 标记 [1] 座位 [2-3] 序号 [4-5] 起点 [6] 步子 [7] 空着，后面 160 字节是声音。
    /// 以后上 Steam 时可以换成 Steam 自带的语音压缩，只要也实现 Encode 和 Decode 就行。
    /// </summary>
    public sealed class VoiceCodec
    {
        public const byte Mark = 0x5A; public const int Header = 8, Size = Header + VoiceFormat.Frame / 2;
        static readonly int[] hop = { -1, -1, -1, -1, 2, 4, 6, 8 };
        static readonly int[] steps = {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767 };
        int last, step;

        public void Encode(float[] pcm, int seat, ushort order, byte[] packet)
        {
            if (pcm.Length != VoiceFormat.Frame || packet.Length < Size) throw new ArgumentException("一包正好 " + VoiceFormat.Frame + " 个点");
            packet[0] = Mark; packet[1] = (byte)seat; packet[2] = (byte)order; packet[3] = (byte)(order >> 8); packet[4] = (byte)last; packet[5] = (byte)(last >> 8); packet[6] = (byte)step; packet[7] = 0;
            for (int i = 0; i < pcm.Length; i++)
            {
                float f = pcm[i]; int want = f >= 1 ? 32767 : f <= -1 ? -32768 : f != f ? 0 : (int)(f * 32767), d = want - last, s = steps[step], code = 0; if (d < 0) { code = 8; d = -d; }
                if (d >= s) { code |= 4; d -= s; } if (d >= s >> 1) { code |= 2; d -= s >> 1; } if (d >= s >> 2) code |= 1;
                Move(code, ref last, ref step); int at = Header + (i >> 1); if ((i & 1) == 0) packet[at] = (byte)code; else packet[at] |= (byte)(code << 4);
            }
        }

        /// <summary>解开一包。不是语音包、长度不对、内容离谱的都返回 false，不会出错。</summary>
        public static bool Decode(byte[] packet, int length, float[] pcm, out int seat, out ushort order)
        {
            seat = 0; order = 0; if (packet == null || length != Size || packet.Length < Size || packet[0] != Mark || packet[6] >= steps.Length || pcm.Length != VoiceFormat.Frame) return false;
            seat = packet[1]; order = (ushort)(packet[2] | packet[3] << 8); int v = (short)(packet[4] | packet[5] << 8), s = packet[6];
            for (int i = 0; i < pcm.Length; i++) { int b = packet[Header + (i >> 1)]; Move((i & 1) == 0 ? b & 15 : b >> 4, ref v, ref s); pcm[i] = v / 32768f; }
            return true;
        }

        static void Move(int code, ref int v, ref int s)
        {
            int q = steps[s], d = q >> 3; if ((code & 4) != 0) d += q; if ((code & 2) != 0) d += q >> 1; if ((code & 1) != 0) d += q >> 2;
            v += (code & 8) != 0 ? -d : d; v = v > 32767 ? 32767 : v < -32768 ? -32768 : v; s += hop[code & 7]; s = s < 0 ? 0 : s > 88 ? 88 : s;
        }
    }

    /// <summary>听一小段声音有多响、多亮，用来决定嘴张多大、是圆还是扁。</summary>
    public static class VoiceMeter
    {
        /// <summary>多小声算没说话，多大声算张到最大，单位分贝。</summary>
        public const float Quiet = -46, Full = -17;
        public static void Listen(float[] s, int count, out float loud, out float bright)
        {
            double sum = 0; int cross = 0; for (int i = 0; i < count; i++) { sum += s[i] * s[i]; if (i > 0 && s[i] >= 0 != s[i - 1] >= 0) cross++; }
            float db = (float)(10 * Math.Log10(sum / Math.Max(1, count) + 1e-9)); loud = Limit((db - Quiet) / (Full - Quiet));
            bright = Limit((cross / (float)Math.Max(1, count) - .03f) / .17f); // 声音来回翻得越勤越“亮”：啊、一偏亮，喔、呜偏暗
        }
        static float Limit(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
    }

    /// <summary>
    /// 麦克风声音的整理：去掉低频的嗡嗡声，没人说话时整个关掉（风扇、键盘声传不出去），小嗓门调大、大嗓门压住。
    /// 会记住最近 1.2 秒里最安静的一刻有多吵：说话总有停顿，风扇没有，所以吵一点的房间也能用。多留 40 毫秒，第一个字不会被切掉。
    /// </summary>
    public sealed class VoiceGate
    {
        // ---- 可调 ----
        /// <summary>比安静时响几倍才算说话、低到几倍算停；停了以后再等多久才关；整理后大约多响；小声最多放大几倍。</summary>
        const float OpenAt = 3.2f, CloseAt = 1.9f, Hang = .30f, Target = .13f, MostGain = 10f;
        const float LeastOpen = .006f, FloorMost = .020f; const int Ahead = 2;

        readonly float[][] held; int turn; readonly float[] past = new float[60]; int pastAt; float floor = .003f, speech = .05f, gain = 1, hang, hpIn, hpOut; bool wasOpen;
        public VoiceGate() { for (int i = 0; i < past.Length; i++) past[i] = .003f; held = new float[Ahead][]; for (int i = 0; i < Ahead; i++) held[i] = new float[VoiceFormat.Frame]; }
        /// <summary>正在说话。</summary>
        public bool Talking { get; private set; }
        public void Reset() { foreach (var h in held) Array.Clear(h, 0, h.Length); hang = 0; Talking = wasOpen = false; hpIn = hpOut = 0; }

        /// <summary>整理一小段，直接改 s。返回这一段要不要发出去。force 是按住说话：不管多小声都发。</summary>
        public bool Tidy(float[] s, bool force = false)
        {
            double sum = 0; for (int i = 0; i < s.Length; i++) { float x = s[i]; if (x != x || x > 4 || x < -4) x = 0; hpOut = .965f * (hpOut + x - hpIn); hpIn = x; s[i] = hpOut; sum += hpOut * hpOut; }
            float now = (float)Math.Sqrt(sum / s.Length); past[pastAt] = now; pastAt = (pastAt + 1) % past.Length; float least = 9; foreach (float x in past) if (x < least) least = x; floor += (least - floor) * .25f; if (floor > FloorMost) floor = FloorMost; if (floor < .0004f) floor = .0004f;
            if (now > Math.Max(LeastOpen, floor * OpenAt)) hang = Hang; else if (!(Talking && now > Math.Max(LeastOpen * .6f, floor * CloseAt))) hang -= VoiceFormat.FrameSeconds;
            Talking = force || hang > 0; if (now > Math.Max(LeastOpen, floor * OpenAt)) speech += (now > speech ? .10f : .02f) * (now - speech);
            float want = Target / Math.Max(speech, .004f); want = want > MostGain ? MostGain : want < .5f ? .5f : want;
            var old = held[turn]; float from = gain, to = gain += (want - gain) * .08f, a = wasOpen ? 1 : 0, b = Talking ? 1 : 0;
            for (int i = 0; i < s.Length; i++)
            {
                float x = s[i], t = i / (float)s.Length, y = old[i] * (from + (to - from) * t) * (a + (b - a) * Math.Min(1, t * 4)); old[i] = x; float m = Math.Abs(y); s[i] = m < .6f ? y : Math.Sign(y) * (.6f + .38f * (float)Math.Tanh((m - .6f) / .38f)); // 太响的地方圆滑地压住，不会爆
            }
            turn = (turn + 1) % Ahead; bool send = Talking || wasOpen; wasOpen = Talking; return send;
        }
    }
}
