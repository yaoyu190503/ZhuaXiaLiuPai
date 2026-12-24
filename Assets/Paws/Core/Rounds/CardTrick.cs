using System;

namespace Paws.Core
{
    /// <summary>加单、抽牌、贴牌的时间，秒。想调快慢只改这里。</summary>
    public static class TrickTiming
    {
        /// <summary>加单：牌落桌以后隔多久开始发，一个接一个隔多久，最后一张发完再等多久。</summary>
        public const float ExtraFirst = .8f, ExtraEach = .4f, ExtraAfter = 1.2f;
        /// <summary>抽牌：选人最多想多久，挑哪张最多想多久。到时间随便替他定。</summary>
        public const float ChooseSeconds = 8f, PickSeconds = 8f;
        /// <summary>抽牌刚打出，大家的手还在往回收，这一会儿先不让选。</summary>
        public const float Settle = .45f;
        /// <summary>抽走以后停多久，再轮到下一位。</summary>
        public const float ShowSeconds = 2.4f;
        /// <summary>贴牌：打出以后等多久。没人有同数字的也等满，免得让人猜到谁手里有什么。</summary>
        public const float StickSeconds = 4.5f;
    }

    public enum TrickPhase
    {
        None,
        Extra,    // 加单：其他人一个接一个各摸 1 张
        Choose,   // 抽牌：出牌的人选一个人
        Pick,     // 被选的人从他手里挑 1 张，只看得到牌背
        Show,     // 抽走了，给大家看一眼
        Stick     // 贴牌：等着谁贴一张同数字的，打的人自己也行，先到先得
    }

    /// <summary>
    /// 加单、抽牌和贴牌打出以后走到哪一步。制作人定的：加单是其他人一人摸一张；抽牌是选定一个人，让他从自己的手牌里抽一张；贴牌是谁都可以再贴一张同数字的，从贴的人下家接着出。
    /// 只记着“谁、哪张、多久了”，真正发牌、换手和轮到谁都由 RoundGame 做。不含画面。
    /// </summary>
    public sealed class CardTrick
    {
        public TrickPhase Phase { get; private set; }
        public bool On => Phase != TrickPhase.None;
        /// <summary>第几次，从 1 起。</summary>
        public int Count { get; private set; }
        /// <summary>牌是谁打的。</summary>
        public int From { get; private set; } = -1;
        /// <summary>抽牌选中了谁，还没选是 -1。</summary>
        public int Target { get; private set; } = -1;
        /// <summary>抽走的是几号牌，还没抽是 0。</summary>
        public int Card { get; private set; }
        /// <summary>加单已经发给几个人了。</summary>
        public int Given { get; internal set; }
        /// <summary>进入这一步多久了。</summary>
        public float Clock { get; private set; }
        /// <summary>选人、挑牌、贴牌还剩多少时间，1 到 0。</summary>
        public float Left => Phase == TrickPhase.Choose ? Math.Max(0, 1 - Clock / TrickTiming.ChooseSeconds) : Phase == TrickPhase.Pick ? Math.Max(0, 1 - Clock / TrickTiming.PickSeconds) : Phase == TrickPhase.Stick ? Math.Max(0, 1 - Clock / TrickTiming.StickSeconds) : 1;

        public event Action<TrickPhase> Changed;
        void Go(TrickPhase p) { Phase = p; Clock = 0; Changed?.Invoke(p); }

        internal void Begin(TrickPhase first, int from) { Count++; From = from; Target = -1; Card = Given = 0; Go(first); }
        internal void Aim(int seat) { Target = seat; Go(TrickPhase.Pick); }
        internal void Took(int card) { Card = card; Go(TrickPhase.Show); }
        internal void End() => Go(TrickPhase.None);
        internal void Tick(float dt) => Clock += dt;

        // ================= 联机 =================
        public (int, int, int, int) Mark => (Count, (int)Phase, Target, Given);
        internal void Write(WireWriter w) { w.Byte((int)Phase).Byte(Count & 255); if (On) w.Seat(From).Seat(Target).Byte(Card).Byte(Given); }
        /// <summary>照房主说的走到同一步。钟从收到那一刻起自己走。抽走的是哪张只说编号，牌面只有那两个人知道。</summary>
        internal void Read(WireReader r)
        {
            var phase = (TrickPhase)r.Pick((int)TrickPhase.Stick); int count = r.Byte(); if (phase == TrickPhase.None) { Count = count; if (On) Go(TrickPhase.None); return; }
            int from = r.Seat(), target = r.Seat(), card = r.Byte(), given = r.Byte(); bool fresh = (Count & 255) != count || phase != Phase; Count = count; From = from; Target = target; Card = card; Given = given; if (fresh) Go(phase);
        }
    }
}
