using System;
using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>一局各步的时间，秒。想调快慢只改这里。</summary>
    public static class RoundTiming
    {
        /// <summary>抽身份牌最多等多久，到时间替没抽的人抽。</summary>
        public const float RoleSeconds = 15f;
        /// <summary>身份翻开后亮多久；发牌要多久。</summary>
        public const float RevealSeconds = 2.8f, DealSeconds = 2.0f;
        /// <summary>一个回合最多想多久，到时间替他出一张能出的，没有就摸一张。计划书暂定 18 秒。</summary>
        public const float TurnSeconds = 18f;
    }

    public enum RoundPhase
    {
        Roles,    // 桌上摊着身份牌，每人抽一张
        Reveal,   // 一起翻开，看谁是警长
        Deal,     // 发牌
        Play,     // 轮流出牌
        Over      // 有人出完了
    }

    /// <summary>
    /// 一局牌的规则，不含画面。
    /// 几个人就有几张身份牌，其中一张警长，每人抽一张；抽到警长的先出，然后顺时针轮。
    /// 下一张的数字要和桌上那张挨着：2 后面接 1 或 3。1 和 5 也算挨着（计划书的规则）。
    /// 没有能接的就从牌堆摸一张，轮到下一位。先出完手牌的人赢，这一局结束。
    /// 警徽会因为抓人换主人，出牌的顺序不变。
    /// 打出响铃牌，所有人抢按空格，最后按的多摸 1 张，然后才轮到下一位，见 BellRace。
    /// </summary>
    public sealed class RoundGame
    {
        public const int Lowest = 1, Highest = 5;
        /// <summary>连续几圈没人出得了牌，就让下一位随便出。</summary>
        public const int StuckLaps = 2;

        readonly SortedDictionary<int, HandsModel> hands; readonly List<int> order; readonly DrawPile pile; readonly Random random; readonly int[] takenBy; int sheriffSlot; readonly List<CardItem> table = new List<CardItem>();
        float clock; int idle; bool held;

        public RoundPhase Phase { get; private set; }
        /// <summary>抽到警长的座位，翻开以前是 -1。以后警徽归谁看 SheriffGame。</summary>
        public int Sheriff { get; private set; } = -1;
        /// <summary>轮到谁，没在出牌时是 -1。</summary>
        public int Turn { get; private set; } = -1;
        /// <summary>桌上最上面那张的数字，0 是随便出。</summary>
        public int Number { get; private set; }
        /// <summary>谁先出完，-1 是还没有。</summary>
        public int Winner { get; private set; } = -1;
        /// <summary>开打以来轮过多少个回合。</summary>
        public int Turns { get; private set; }
        /// <summary>这一步还剩多少，1 到 0。</summary>
        public float Left => Math.Max(0, 1 - clock / Length);
        public float Clock => clock;
        float Length => Phase == RoundPhase.Roles ? RoundTiming.RoleSeconds : Phase == RoundPhase.Reveal ? RoundTiming.RevealSeconds : Phase == RoundPhase.Deal ? RoundTiming.DealSeconds : Phase == RoundPhase.Play ? RoundTiming.TurnSeconds : float.MaxValue;
        /// <summary>座位号，从小到大就是顺时针。</summary>
        public IReadOnlyList<int> Seats => order;
        /// <summary>桌上的弃牌，最后一张在最上面。</summary>
        public IReadOnlyList<CardItem> Table => table;
        public int RoleCount => takenBy.Length;

        public event Action<RoundPhase> Changed;
        /// <summary>有人抽了身份牌：座位、第几张。</summary>
        public event Action<int, int> RoleTaken;
        /// <summary>轮到谁了。</summary>
        public event Action<int> TurnBegan;
        public event Action<int, CardItem> Played;
        /// <summary>摸了一张。牌堆和弃牌都空时是 null，只是跳过。</summary>
        public event Action<int, CardItem> Drew;
        /// <summary>弃牌重洗，放回牌堆了。</summary>
        public event Action Reshuffled;

        // ---- 联机时用 ----
        public enum Wish { Take = 0, Draw = 1, Slap = 2 }
        /// <summary>这份是客人那边的：规则不自己往下走，照房主说的来；自己想做什么就问房主。</summary>
        public readonly bool Follows; public Action<Wish, int> Ask;
        /// <summary>客人那边：房主还在等人，先别开始。</summary>
        public bool Held => held;
        /// <summary>重洗时把编号也打乱，免得别人记得“几号是哪张”。</summary>
        public bool Relabel;

        /// <summary>响铃抢拍。没在抢的时候 On 是 false。</summary>
        public readonly BellRace Bell;

        public RoundGame(IDictionary<int, HandsModel> seats, DrawPile stock, int seed, bool follows = false)
        {
            Follows = follows;
            hands = new SortedDictionary<int, HandsModel>(seats); order = hands.Keys.ToList(); pile = stock; random = new Random(seed); if (order.Count < 2) throw new ArgumentException("至少两个人");
            Bell = new BellRace(order, seed + 91) { Judged = seat => { if (seat >= 0) Bell.Fined = Take(seat); } };
            takenBy = Enumerable.Repeat(-1, order.Count).ToArray(); sheriffSlot = follows ? -1 : random.Next(order.Count);
            foreach (var h in hands) { int seat = h.Key; h.Value.Rule = c => WhyNot(seat, c); if (!follows) h.Value.PlayedOut += c => OnPlayed(seat, c); h.Value.Freeze(h.Value.Now); }   // 开打以前谁都不能动
        }

        public HandsModel Hands(int seat) => hands[seat];
        /// <summary>顺时针的下一位，就是他左手边那位。</summary>
        public int After(int seat) => order[(order.IndexOf(seat) + 1) % order.Count];

        // ================= 抽身份 =================
        /// <summary>第 slot 张身份牌被谁拿了，-1 是还在桌上。</summary>
        public int TakenBy(int slot) => takenBy[slot];
        public int SlotOf(int seat) => Array.IndexOf(takenBy, seat);
        /// <summary>第 slot 张是不是警长。翻开以前不能给任何人看。</summary>
        public bool IsSheriffCard(int slot) => slot == sheriffSlot;

        public bool TakeRole(int seat, int slot)
        {
            if (Phase != RoundPhase.Roles || !hands.ContainsKey(seat) || slot < 0 || slot >= takenBy.Length || takenBy[slot] >= 0 || SlotOf(seat) >= 0) return false; if (Follows) { Ask?.Invoke(Wish.Take, slot); return true; }
            takenBy[slot] = seat; RoleTaken?.Invoke(seat, slot);
            if (takenBy.All(x => x >= 0)) { Sheriff = takenBy[sheriffSlot]; Go(RoundPhase.Reveal); }
            return true;
        }
        /// <summary>随便替他抽一张还在桌上的。</summary>
        public bool TakeAnyRole(int seat) { var free = Enumerable.Range(0, takenBy.Length).Where(i => takenBy[i] < 0).ToList(); return free.Count > 0 && TakeRole(seat, free[random.Next(free.Count)]); }

        // ================= 出牌 =================
        /// <summary>两个数字挨不挨着。1 和 5 也挨着。</summary>
        public static bool Beside(int a, int b) { int d = Math.Abs(a - b); return d == 1 || d == Highest - Lowest; }
        public bool Fits(int number) => Number == 0 || Beside(Number, number);
        /// <summary>现在能接哪几个数字，说给人听。</summary>
        public string Wanted => Number == 0 ? "随便出一张" : "接 " + string.Join(" 或 ", Enumerable.Range(Lowest, Highest).Where(n => Beside(Number, n)));

        /// <summary>这个座位现在为什么不能打这张牌，能打就是 null。</summary>
        public string WhyNot(int seat, CardItem card)
        {
            if (Phase == RoundPhase.Over) return "这一局已经打完了"; if (Phase != RoundPhase.Play) return "还没开始出牌";
            if (Bell.On) return "先抢铃"; if (seat != Turn) return "还没轮到你出牌";
            return Fits(card.Face.Number) ? null : "桌上是 " + Number + "，只能" + Wanted;
        }
        public bool CanPlay(int seat) => Phase == RoundPhase.Play && !Bell.On && seat == Turn && hands[seat].Hand.Any(c => Fits(c.Face.Number));

        /// <summary>现在为什么不能摸牌，能摸就是 null。</summary>
        public string WhyNotDraw(int seat)
        {
            if (Phase != RoundPhase.Play) return "还没开始出牌"; if (Bell.On) return "先抢铃"; if (seat != Turn) return "还没轮到你"; if (hands[seat].Frozen) return "先等警长指完";
            return CanPlay(seat) ? "手里有能出的牌，先出一张" : null;
        }
        /// <summary>没有能接的，摸一张，轮到下一位。刚摸的这张要等下次轮到自己才能打。</summary>
        public bool Draw(int seat)
        {
            if (WhyNotDraw(seat) != null) return false; if (Follows) { Ask?.Invoke(Wish.Draw, 0); return true; }
            Take(seat); Next(false); return true;
        }
        /// <summary>从牌堆拿一张到他手里，牌堆空了先重洗。真的没牌了返回 false。</summary>
        bool Take(int seat) { if (pile.Count == 0) Reshuffle(); var c = hands[seat].Draw(pile); Drew?.Invoke(seat, c); return c != null; }

        /// <summary>坐在这台电脑前的人抢铃。返回用了多少毫秒，-1 是这一下不算。</summary>
        public int Slap(int seat) { int ms = Bell.Press(seat); if (ms > 0 && Follows) Ask?.Invoke(Wish.Slap, ms); return ms; }
        /// <summary>替这个座位拍，用了 ms 毫秒。客人那边同时报给房主。</summary>
        public bool SlapFor(int seat, int ms) { if (!Bell.Report(seat, ms)) return false; if (Follows) Ask?.Invoke(Wish.Slap, ms); return true; }

        /// <summary>桌上除了最上面那张，都洗好放回牌堆。藏好的牌不回来。</summary>
        void Reshuffle()
        {
            if (table.Count < 2) return; var back = table.GetRange(0, table.Count - 1); table.RemoveRange(0, table.Count - 1);
            for (int i = back.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (back[i], back[j]) = (back[j], back[i]); }
            var ids = back.Select(c => c.Id).ToList(); if (Relabel) for (int i = ids.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (ids[i], ids[j]) = (ids[j], ids[i]); }
            for (int i = 0; i < back.Count; i++) { var c = back[i]; foreach (var h in hands.Values) if (h.GiveBack(c)) break; pile.Return(Relabel ? new CardItem(ids[i], c.Face) : c); }
            LastReshuffled = ids; Reshuffled?.Invoke();
        }

        /// <summary>刚才重洗的是哪些编号。</summary>
        public IReadOnlyList<int> LastReshuffled { get; private set; } = new int[0];

        void OnPlayed(int seat, CardItem c)
        {
            table.Add(c); Number = c.Face.Number; Played?.Invoke(seat, c);
            if (hands[seat].Hand.Count > 0) { if (c.Face.Kind != CardKind.Bell) { Next(true); return; } foreach (var h in hands.Values) h.Freeze(h.Now); Bell.Begin(seat); return; }   // 铃响以前大家先收手，抢完再放开
            Winner = seat; Turn = -1; foreach (var h in hands.Values) h.Freeze(h.Now); Go(RoundPhase.Over);
        }

        void Next(bool played)
        {
            idle = played ? 0 : idle + 1; if (idle >= order.Count * StuckLaps) { idle = 0; Number = 0; }
            Begin(After(Turn));
        }
        void Begin(int seat) { Turn = seat; clock = 0; Turns++; TurnBegan?.Invoke(seat); }

        // ================= 时间 =================
        /// <summary>警长吹哨到判完、菜单打开时不要调用，回合的时间就停住了。</summary>
        public void Step(float dt)
        {
            if (Phase == RoundPhase.Over || held) return; if (Bell.On) { if (Bell.Step(dt, !Follows)) { foreach (var h in hands.Values) h.Thaw(); Next(true); } return; } clock += dt; if (clock < Length || Follows) return;
            switch (Phase)
            {
                case RoundPhase.Roles: foreach (int s in order) if (SlotOf(s) < 0) TakeAnyRole(s); break;
                case RoundPhase.Reveal: Go(RoundPhase.Deal); break;
                case RoundPhase.Deal: foreach (var h in hands.Values) h.Thaw(); Go(RoundPhase.Play); Begin(Sheriff); break;
                case RoundPhase.Play: Overtime(); break;
            }
        }
        /// <summary>时间到了：手上的动作先停，替他打一张能打的，没有就摸一张。手收回来要一小会儿，下一帧会再试。</summary>
        void Overtime()
        {
            var h = hands[Turn]; if (h.Frozen) return; h.CancelAll(h.Now); if (h.Carrying.HasValue) return;
            var c = h.Hand.FirstOrDefault(x => Fits(x.Face.Number)); if (c != null) h.PlayNow(c, h.Now); else Draw(Turn);
        }
        void Go(RoundPhase p) { Phase = p; clock = 0; Changed?.Invoke(p); }

        // ================= 联机 =================
        /// <summary>变没变，变了才要发。钟不算。</summary>
        public (int, int, int, int, int, int, int, int, (int, int, int, int)) Mark => ((int)Phase, Sheriff, Turn, Number, Winner, Turns, pile.Count * 100 + table.Count, takenBy.Aggregate(0, (a, b) => a * 8 + b + 1), Bell.Mark);
        /// <summary>waiting：还在等人摆好牌桌，钟先停着。drew：上次发过以后谁摸了牌，好让大家听到声音。</summary>
        public void Write(WireWriter w, bool waiting, List<(int Seat, bool Got)> drew, bool shuffled)
        {
            w.Byte((int)Phase).Seat(Sheriff).Seat(Turn).Byte(Number).Seat(Winner).Int(Turns).Float(clock).Bool(waiting).Byte(pile.Count).Byte(takenBy.Length); foreach (int t in takenBy) w.Seat(t);
            w.Seat(Phase == RoundPhase.Roles ? -1 : sheriffSlot).Ids(table, true).Bool(shuffled).Byte(drew.Count); foreach (var d in drew) w.Seat(d.Seat).Bool(d.Got); Bell.Write(w);   // 没翻开以前不说哪张是警长
        }
        public void Read(WireReader r, CardBook book)
        {
            var phase = (RoundPhase)r.Pick((int)RoundPhase.Over); int turns = Turns; var before = (int[])takenBy.Clone(); int had = table.Count; Sheriff = r.Seat(); Turn = r.Seat(); Number = r.Byte(); Winner = r.Seat(); Turns = r.Int(); clock = r.Float(); held = r.Bool(); pile.Resize(r.Byte());
            if (r.Byte() != takenBy.Length) throw new WireException("人数不对"); for (int i = 0; i < takenBy.Length; i++) takenBy[i] = r.Seat(); sheriffSlot = r.Seat(); book.Read(r, true, table); bool shuffled = r.Bool(); int n = r.Byte();
            for (int i = 0; i < takenBy.Length; i++) if (before[i] < 0 && takenBy[i] >= 0) RoleTaken?.Invoke(takenBy[i], i);
            if (table.Count > had || (shuffled && table.Count > 0 && n == 0)) Played?.Invoke(-1, table[table.Count - 1]); if (shuffled) Reshuffled?.Invoke();
            for (int i = 0; i < n; i++) { int seat = r.Seat(); bool got = r.Bool(); Drew?.Invoke(seat, got ? DrawPile.Blank : null); }   // 先读完再通知：没人听的时候，括号里的也不会读
            while (Phase < phase) { Phase++; Changed?.Invoke(Phase); }   // 来晚了也一步一步过，发牌之类的画面不会漏
            Bell.Read(r); if (Turns != turns && Turn >= 0) TurnBegan?.Invoke(Turn);
        }
    }

    /// <summary>陪练怎么打：抽身份牌、轮到自己时想一会儿再出。一位陪练一个。</summary>
    public sealed class RoundBot
    {
        // ---- 可调：节奏，秒 ----
        const double RoleMin = 1.2, RoleMax = 4.2, ThinkMin = 1.6, ThinkMax = 4.0;
        /// <summary>正式开局时，做动作带着牌的机会。当警长时忙着盯人，不藏。</summary>
        const double CarryOdds = 0.15;
        /// <summary>听到铃响多久才拍下去；走神没拍的机会。</summary>
        const double SlapMin = .30, SlapMax = .82, Doze = .03;

        readonly RoundGame game; readonly int seat; readonly HandsPerformer hands; readonly Random random; double now, roleAt, actAt = -1, slapAt; int turn = -1, bell;

        public RoundBot(RoundGame g, int s, HandsPerformer performer, int seed) { game = g; seat = s; hands = performer; random = new Random(seed); roleAt = Range(RoleMin, RoleMax); performer.Refills = false; performer.CarryOdds = CarryOdds; }
        double Range(double a, double b) => a + (b - a) * random.NextDouble();

        public void Tick(float dt, bool sheriff)
        {
            now += dt; hands.CarryOdds = sheriff ? 0 : CarryOdds;
            if (game.Phase == RoundPhase.Roles) { if (now >= roleAt && game.SlotOf(seat) < 0) game.TakeAnyRole(seat); return; }
            if (game.Bell.On) { Slap(); return; }
            if (game.Phase != RoundPhase.Play || game.Turn != seat) { hands.ToPlay = null; return; }
            if (turn != game.Turns) { turn = game.Turns; actAt = now + Range(ThinkMin, ThinkMax); }
            var m = game.Hands(seat); if (now < actAt || hands.ToPlay != null || m.Frozen || m.Carrying.HasValue) return;   // 正夹着牌就等手回来
            var can = m.Hand.Where(c => game.Fits(c.Face.Number)).ToList(); if (can.Count > 0) hands.ToPlay = can[random.Next(can.Count)]; else game.Draw(seat);
        }
        void Slap()
        {
            hands.ToPlay = null; var b = game.Bell; if (bell != b.Count) { bell = b.Count; slapAt = random.NextDouble() < Doze ? 99 : Range(SlapMin, SlapMax); }
            if (b.Phase == BellPhase.Slap && b.Clock >= slapAt) game.SlapFor(seat, (int)(slapAt * 1000));
        }
    }
}
