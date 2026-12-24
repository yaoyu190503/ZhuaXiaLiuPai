using System;
using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>响铃抢拍的时间，秒。想调快慢只改这里。</summary>
    public static class BellTiming
    {
        /// <summary>响铃牌打出以后，隔多久铃才响。每次随机，出牌的人也猜不准，大家一样公平。</summary>
        public const float WaitMin = 1.1f, WaitMax = 2.3f;
        /// <summary>铃响以后，最多等多久。计划书定的 1.8 秒，到时间还没按的算最慢。</summary>
        public const float SlapSeconds = 1.8f;
        /// <summary>名次亮多久，然后轮到下一位。</summary>
        public const float ResultSeconds = 2.8f;
        /// <summary>铃没响就按了，要隔多久再按才算。不然一直乱按最占便宜。</summary>
        public const float EarlyLock = .45f;
        /// <summary>联机时，房主多等客人的消息多久。</summary>
        public const float Grace = .7f;
    }

    public enum BellPhase
    {
        None,
        Ready,    // 响铃牌落桌，铃还没响
        Slap,     // 铃响了，抢着拍
        Result    // 亮名次，最慢的摸牌
    }

    /// <summary>
    /// 有人打出响铃牌，所有人抢按空格，最后按的人多摸 1 张。制作人 2026-12-24 定的：出牌的人也要按。
    /// 每台电脑从自己听到铃响开始计时，只把“用了多少毫秒”报给房主，所以网络快慢不影响输赢。
    /// 不含画面。什么时候开始、罚谁摸牌、之后轮到谁，都由 RoundGame 管。
    /// </summary>
    public sealed class BellRace
    {
        readonly List<int> seats; readonly int[] times; readonly Random random; float early = float.MinValue;

        public BellPhase Phase { get; private set; }
        /// <summary>第几次响铃，从 1 起。</summary>
        public int Count { get; private set; }
        /// <summary>响铃牌是谁打的。</summary>
        public int From { get; private set; } = -1;
        /// <summary>从牌打出到铃响隔多久。</summary>
        public float Wait { get; private set; }
        /// <summary>进入这一步多久了。</summary>
        public float Clock { get; private set; }
        /// <summary>最慢的座位，-1 是没人按、这次不罚。</summary>
        public int Loser { get; private set; } = -1;
        /// <summary>最慢的真的摸到牌了。牌都没有了是 false。</summary>
        public bool Fined { get; internal set; }
        public bool On => Phase != BellPhase.None;
        /// <summary>抢拍还剩多少，1 到 0。</summary>
        public float Left => Phase == BellPhase.Slap ? Math.Max(0, 1 - Clock / BellTiming.SlapSeconds) : 1;
        /// <summary>联机时房主多等一会儿客人的消息。</summary>
        public float Grace;
        public IReadOnlyList<int> Seats => seats;

        public event Action<BellPhase> Changed;
        /// <summary>有人拍了。</summary>
        public event Action<int> Slapped;

        public BellRace(IEnumerable<int> all, int seed) { seats = all.OrderBy(x => x).ToList(); times = Enumerable.Repeat(-1, seats[seats.Count - 1] + 1).ToArray(); random = new Random(seed); }

        /// <summary>这个座位用了多少毫秒，-1 是还没按。</summary>
        public int TimeOf(int seat) => seat >= 0 && seat < times.Length ? times[seat] : -1;
        /// <summary>从快到慢排，没按的排最后。</summary>
        public List<int> Ranking() => seats.OrderBy(s => times[s] < 0 ? int.MaxValue : times[s]).ThenBy(s => s == Loser ? 1 : 0).ToList();
        /// <summary>按早了，还要等一下才能再按。</summary>
        public bool TooEarly => Total - early < BellTiming.EarlyLock;
        float Total => Phase == BellPhase.Slap ? Wait + Clock : Clock;

        internal void Begin(int from) => Start(Count + 1, from, BellTiming.WaitMin + (BellTiming.WaitMax - BellTiming.WaitMin) * (float)random.NextDouble());
        void Start(int count, int from, float wait) { Count = count; From = from; Wait = wait; Loser = -1; Fined = false; early = float.MinValue; for (int i = 0; i < times.Length; i++) times[i] = -1; Go(BellPhase.Ready); }
        void Go(BellPhase p) { Phase = p; Clock = 0; Changed?.Invoke(p); }

        /// <summary>坐在这台电脑前的人按了空格。返回这一下用了多少毫秒，-1 是不算：还没响、按早了要等、或者已经按过。</summary>
        public int Press(int seat)
        {
            if (Phase == BellPhase.Ready) { early = Total; return -1; }
            if (Phase != BellPhase.Slap || TooEarly || TimeOf(seat) >= 0) return -1; int ms = Math.Max(1, (int)(Clock * 1000)); return Report(seat, ms) ? ms : -1;
        }
        /// <summary>这个座位报来他用了多少毫秒。客人的铃比房主晚响一点点，所以房主这边铃没响也收。</summary>
        public bool Report(int seat, int ms)
        {
            if ((Phase != BellPhase.Ready && Phase != BellPhase.Slap) || !seats.Contains(seat) || times[seat] >= 0 || ms < 1 || ms > (int)(BellTiming.SlapSeconds * 1000) + 50) return false;
            times[seat] = ms; Slapped?.Invoke(seat); return true;
        }

        /// <summary>往下走。judge：由这里判输赢，客人那边不判，等房主说。返回 true 表示亮完名次，该轮到下一位了。</summary>
        internal bool Step(float dt, bool judge)
        {
            if (Phase == BellPhase.None) return false; Clock += dt;
            if (Phase == BellPhase.Ready) { if (Clock >= Wait) { float over = Clock - Wait; Go(BellPhase.Slap); Clock = over; } return false; }
            if (!judge) return false;
            if (Phase == BellPhase.Slap) { if (seats.All(s => times[s] >= 0) || Clock >= BellTiming.SlapSeconds + Grace) Judge(); return false; }
            if (Clock < BellTiming.ResultSeconds) return false; Go(BellPhase.None); return true;
        }
        /// <summary>最慢的一位。没按的比谁都慢；好几位都没按，或者正好一样慢，就在他们里面抽一位。谁都没按就不罚。计划书的规则。</summary>
        void Judge()
        {
            var late = seats.Where(s => times[s] < 0).ToList(); if (late.Count == 0) { int most = seats.Max(s => times[s]); late = seats.Where(s => times[s] == most).ToList(); }
            Loser = late.Count == seats.Count && times[seats[0]] < 0 ? -1 : late[random.Next(late.Count)]; Judged?.Invoke(Loser); Go(BellPhase.Result);
        }
        /// <summary>刚判出谁最慢，RoundGame 在这里让他摸牌。</summary>
        internal Action<int> Judged;

        // ================= 联机 =================
        public (int, int, int, int) Mark => (Count, (int)Phase, Loser, seats.Aggregate(0, (a, s) => a * 2 + (times[s] >= 0 ? 1 : 0)));
        internal void Write(WireWriter w)
        {
            w.Byte((int)Phase).Byte(Count & 255); if (Phase == BellPhase.None) return;
            w.Seat(From).Float(Wait).Seat(Loser).Bool(Fined).Byte(times.Length); foreach (int t in times) w.Short(t + 1);
        }
        /// <summary>新的一次响铃，从收到这一刻起自己计时；之后只补上别人按了没有，自己按的以自己为准。</summary>
        internal void Read(WireReader r)
        {
            var phase = (BellPhase)r.Pick((int)BellPhase.Result); int count = r.Byte(); if (phase == BellPhase.None) { if (On) Go(BellPhase.None); Count = count; return; }
            int from = r.Seat(); float wait = r.Float(); int loser = r.Seat(); bool fined = r.Bool(); if (r.Byte() != times.Length || float.IsNaN(wait) || wait < 0 || wait > 10) throw new WireException("响铃的消息不对");
            if (!On || (Count & 255) != count) Start(count, from, wait);
            for (int i = 0; i < times.Length; i++) { int t = r.Short() - 1; if (t < 0 || (times[i] >= 0 && phase != BellPhase.Result)) continue; bool first = times[i] < 0; times[i] = t; if (first) Slapped?.Invoke(i); }
            if (phase == BellPhase.Result && Phase != BellPhase.Result) { Loser = loser; Fined = fined; Go(BellPhase.Result); }
        }
    }
}
