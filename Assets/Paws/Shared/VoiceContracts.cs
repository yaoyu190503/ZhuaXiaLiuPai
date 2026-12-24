using System;

namespace Paws.Shared
{
    /// <summary>会说话的嘴。每一帧告诉它现在有多响、多亮（0–1），它自己决定怎么张合；不说了就自己闭上。</summary>
    public interface ITalker
    {
        void Say(float loud, float bright);
        /// <summary>现在张了多大，0 闭着，1 最大。</summary>
        float Open { get; }
    }

    /// <summary>自己的麦克风。只有打开了语音、而且正在牌桌上或者在试麦时才会真的去录；录到的声音不存硬盘。</summary>
    public interface IVoice
    {
        /// <summary>麦克风正开着。</summary>
        bool Live { get; }
        /// <summary>开着，但是先别把声音传出去。</summary>
        bool Muted { get; set; }
        /// <summary>自己正在说话。</summary>
        bool Talking { get; }
        /// <summary>自己现在说得有多响、多亮（0–1）。</summary>
        float Loud { get; }
        float Bright { get; }
        /// <summary>用不了时给玩家看的一句话，正常是 null。</summary>
        string Problem { get; }
        string[] Mics { get; }
        /// <summary>who 需要用麦克风（true）或者用完了（false）。没人用就关掉。</summary>
        void Want(object who, bool on);
        /// <summary>整理、压缩好的一小包，座位还没填。</summary>
        event Action<byte[], int> Packed;
    }
}
