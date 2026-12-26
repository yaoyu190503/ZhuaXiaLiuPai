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
        /// <summary>有人赢了以后，自由活动多久再去结算。制作人 2026-12-25 定的 5 秒。</summary>
        public const float PartySeconds = 5f;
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
    /// 有人赢了以后还有 5 秒自由活动：牌不能动了，揍人、抽烟、摸下巴随便，然后去结算。
    /// 警徽会因为抓人换主人，出牌的顺序不变。
    /// 打出响铃牌，所有人抢按空格，最后按的多摸 1 张，然后才轮到下一位，见 BellRace。
    /// 打出加单，其他人按座次每人摸 1 张。打出抽牌，选一个人，让他从自己手里抽走 1 张；抽走的正好是最后一张，也算出完了。见 CardTrick。
    /// 打出贴牌，等几秒：谁手里有同数字的都可以再贴 1 张（自己也行，先到先得），贴上的牌照样有它自己的效果，然后从贴的人下家接着出。没人贴就照常往下轮。
    /// 私账只有现在的警长能打，别人只能藏掉；手里只剩 1 张私账时，摸 1 张并给它盖章，之后就能正常打（计划书的“补签”）。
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
        /// <summary>打完谁付了多少筹码。不算筹码的练习是 null。</summary>
        public RoundBill Bill { get; private set; }
        /// <summary>房主那边填：谁赢了、别人各剩几张，算出一张账单。</summary>
        public Func<int, List<(int Seat, int Cards)>, RoundBill> Settle;
        /// <summary>开打以来轮过多少个回合。</summary>
        public int Turns { get; private set; }
        /// <summary>这一步还剩多少，1 到 0。</summary>
        public float Left => Math.Max(0, 1 - clock / Length);
        public float Clock => clock;
        float Length => Phase == RoundPhase.Roles ? RoundTiming.RoleSeconds : Phase == RoundPhase.Reveal ? RoundTiming.RevealSeconds : Phase == RoundPhase.Deal ? RoundTiming.DealSeconds : Phase == RoundPhase.Play ? RoundTiming.TurnSeconds : RoundTiming.PartySeconds;
        /// <summary>打完了，自由活动的时间也到了，该去结算。</summary>
        public bool Closed => Phase == RoundPhase.Over && clock >= RoundTiming.PartySeconds;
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
        public enum Wish { Take = 0, Draw = 1, Slap = 2, Choose = 3, Pick = 4 }
        /// <summary>这份是客人那边的：规则不自己往下走，照房主说的来；自己想做什么就问房主。</summary>
        public readonly bool Follows; public Action<Wish, int> Ask;
        /// <summary>客人那边：房主还在等人，先别开始。</summary>
        public bool Held => held;
        /// <summary>重洗时把编号也打乱，免得别人记得“几号是哪张”。</summary>
        public bool Relabel;

        /// <summary>响铃抢拍。没在抢的时候 On 是 false。</summary>
        public readonly BellRace Bell;
        /// <summary>加单、抽牌走到哪一步。没有的时候 On 是 false。</summary>
        public readonly CardTrick Trick = new CardTrick();
        /// <summary>现在的警长是谁，由 SheriffGame 说。没接就是抽到警长的那位。</summary>
        public Func<int> SheriffNow;
        int Boss => SheriffNow != null ? SheriffNow() : Sheriff;
        /// <summary>特殊牌的效果还没走完，这时候谁都不能出牌、摸牌。没有就是 null。</summary>
        public string Busy => Bell.On ? Lang.T("先抢铃") : Sticking ? Lang.T("先等贴牌") : Trick.Phase == TrickPhase.Extra ? Lang.T("先等大家摸完") : Trick.On ? Lang.T("先等抽牌抽完") : null;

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
        public bool Fits(int number) => Sticking ? number == Number : Number == 0 || Beside(Number, number);
        /// <summary>正等着谁贴一张同数字的。这时候不管轮到谁，有就能打。</summary>
        public bool Sticking => Trick.Phase == TrickPhase.Stick;
        /// <summary>桌上最上面那张是谁贴上去的，不是贴的就是 -1。</summary>
        public int Sticker { get; private set; } = -1;
        /// <summary>这个人能不能打这种牌。私账只有警长能打，盖过章的除外。</summary>
        public bool MayPlay(int seat, CardItem c) => c.Face.Kind != CardKind.Ledger || c.Stamped || seat == Boss;
        /// <summary>这张牌他现在接不接得上：种类能打，数字也挨着。</summary>
        public bool Fits(int seat, CardItem c) => MayPlay(seat, c) && Fits(c.Face.Number);
        /// <summary>只剩 1 张打不出去的私账：摸 1 张，顺便给它盖章。</summary>
        public bool NeedsStamp(int seat) { var h = hands[seat].Hand; return h.Count == 1 && !MayPlay(seat, h[0]); }
        /// <summary>现在能接哪几个数字，说给人听。</summary>
        public string Wanted => Sticking ? Lang.F("贴 {0}", Number) : Number == 0 ? Lang.T("随便出一张") : Lang.F("接 {0}", string.Join(Lang.T(" 或 "), Enumerable.Range(Lowest, Highest).Where(n => Beside(Number, n))));

        /// <summary>这个座位现在为什么不能打这张牌，能打就是 null。</summary>
        public string WhyNot(int seat, CardItem card)
        {
            if (Phase == RoundPhase.Over) return Lang.T("这一局已经打完了"); if (Phase != RoundPhase.Play) return Lang.T("还没开始出牌");
            string ledger = Lang.T("私账只有警长能打，找机会藏掉它"); if (Sticking) return !Fits(card.Face.Number) ? Lang.F("现在只能贴 {0}", Number) : MayPlay(seat, card) ? null : ledger;
            if (Busy != null) return Busy; if (seat != Turn) return Lang.T("还没轮到你出牌"); if (!MayPlay(seat, card)) return ledger;
            return Fits(card.Face.Number) ? null : Lang.F("桌上是 {0}，只能{1}", Number, Wanted);
        }
        public bool CanPlay(int seat) => Phase == RoundPhase.Play && (Sticking || Busy == null && seat == Turn) && hands[seat].Hand.Any(c => Fits(seat, c));

        /// <summary>现在为什么不能摸牌，能摸就是 null。</summary>
        public string WhyNotDraw(int seat)
        {
            if (Phase == RoundPhase.Over) return Lang.T("这一局已经打完了"); if (Phase != RoundPhase.Play) return Lang.T("还没开始出牌"); if (Busy != null) return Busy; if (seat != Turn) return Lang.T("还没轮到你"); if (hands[seat].Frozen) return Lang.T("先等警长指完");
            return CanPlay(seat) ? Lang.T("手里有能出的牌，先出一张") : null;
        }
        /// <summary>没有能接的，摸一张，轮到下一位。刚摸的这张要等下次轮到自己才能打。</summary>
        public bool Draw(int seat)
        {
            if (WhyNotDraw(seat) != null) return false; if (Follows) { Ask?.Invoke(Wish.Draw, 0); return true; }
            var stamp = NeedsStamp(seat) ? hands[seat].Hand[0] : null; Take(seat); if (stamp != null) hands[seat].Stamp(stamp); Next(false); return true;
        }
        /// <summary>从牌堆拿一张到他手里，牌堆空了先重洗。真的没牌了返回 false。</summary>
        bool Take(int seat) { if (pile.Count == 0) Reshuffle(); var c = hands[seat].Draw(pile); Drew?.Invoke(seat, c); return c != null; }

        /// <summary>坐在这台电脑前的人抢铃。返回用了多少毫秒，-1 是这一下不算。</summary>
        public int Slap(int seat) { int ms = Bell.Press(seat); if (ms > 0 && Follows) Ask?.Invoke(Wish.Slap, ms); return ms; }
        /// <summary>替这个座位拍，用了 ms 毫秒。客人那边同时报给房主。</summary>
        public bool SlapFor(int seat, int ms) { if (!Bell.Report(seat, ms)) return false; if (Follows) Ask?.Invoke(Wish.Slap, ms); return true; }

        // ---- 加单、抽牌 ----
        /// <summary>打抽牌的人选定一个人，让他来抽。</summary>
        public bool Choose(int seat, int target)
        {
            if (Trick.Phase != TrickPhase.Choose || seat != Trick.From || target == seat || !hands.ContainsKey(target) || Trick.Clock < TrickTiming.Settle) return false;
            if (Follows) { Ask?.Invoke(Wish.Choose, target); return true; } Trick.Aim(target); return true;
        }
        /// <summary>被选中的人从他手里抽走几号牌。</summary>
        public bool Pick(int seat, int card)
        {
            if (Trick.Phase != TrickPhase.Pick || seat != Trick.Target) return false; var from = hands[Trick.From]; var c = from.Hand.FirstOrDefault(x => x.Id == card); if (c == null) return false;
            if (Follows) { Ask?.Invoke(Wish.Pick, card); return true; } from.Give(c); hands[seat].Receive(c); Trick.Took(card); return true;
        }
        void StepTrick(float dt)
        {
            Trick.Tick(dt); if (Follows) return;
            switch (Trick.Phase)
            {
                case TrickPhase.Extra:
                    int others = order.Count - 1; while (Trick.Given < others && Trick.Clock >= TrickTiming.ExtraFirst + TrickTiming.ExtraEach * Trick.Given) Take(order[(order.IndexOf(Trick.From) + ++Trick.Given) % order.Count]);
                    if (Trick.Clock >= TrickTiming.ExtraFirst + TrickTiming.ExtraEach * (others - 1) + TrickTiming.ExtraAfter) { Trick.End(); Next(true); } break;
                case TrickPhase.Stick: if (Trick.Clock >= TrickTiming.StickSeconds) { Trick.End(); Next(true); } break;   // 没人贴
                case TrickPhase.Choose: if (Trick.Clock >= TrickTiming.ChooseSeconds) Choose(Trick.From, order[(order.IndexOf(Trick.From) + 1 + random.Next(order.Count - 1)) % order.Count]); break;
                case TrickPhase.Pick: if (Trick.Clock >= TrickTiming.PickSeconds) { var h = hands[Trick.From].Hand; Pick(Trick.Target, h[random.Next(h.Count)].Id); } break;
                case TrickPhase.Show:
                    if (Trick.Clock < TrickTiming.ShowSeconds) break; Trick.End(); foreach (var h in hands.Values) h.Thaw(); if (hands[Trick.From].Hand.Count == 0) Win(Trick.From); else Next(true); break;
            }
        }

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
            bool stuck = Sticking; Sticker = stuck ? seat : -1; if (stuck) { Turn = seat; Trick.End(); }   // 贴上来的人就当是刚出完牌，往下从他的下家轮
            table.Add(c); Number = c.Face.Number; Played?.Invoke(seat, c);
            if (hands[seat].Hand.Count == 0) { Win(seat); return; }   // 最后一张不管是什么牌，打出去就赢，效果不用走
            switch (c.Face.Kind)
            {
                case CardKind.Bell: Still(); Bell.Begin(seat); break;   // 铃响以前大家先收手，抢完再放开
                case CardKind.Draw: Still(); Trick.Begin(TrickPhase.Choose, seat); break;   // 抽牌时手里的牌不能动，不然挑好的那张可能已经不在了
                case CardKind.Extra: Trick.Begin(TrickPhase.Extra, seat); break;   // 发牌时大家的手照样能动，正是藏牌的好时候
                case CardKind.Stick: Trick.Begin(TrickPhase.Stick, seat); break;
                default: Next(true); break;
            }
        }
        void Still() { foreach (var h in hands.Values) h.Freeze(h.Now); }
        void Win(int seat)
        {
            Winner = seat; Turn = -1; foreach (var h in hands.Values) { h.Freeze(h.Now); h.Thaw(); } End(); Bill = Settle?.Invoke(seat, order.Where(s => s != seat).Select(s => (s, hands[s].Hand.Count)).ToList()); Go(RoundPhase.Over);   // 夹着的、拖着的牌先回手里，然后放开手，让大家闹一会儿
        }
        void End() { foreach (var h in hands.Values) h.Ended = true; }

        void Next(bool played)
        {
            if (!played) Sticker = -1; idle = played ? 0 : idle + 1; if (idle >= order.Count * StuckLaps) { idle = 0; Number = 0; }
            Begin(After(Turn));
        }
        void Begin(int seat) { Turn = seat; clock = 0; Turns++; TurnBegan?.Invoke(seat); }

        // ================= 时间 =================
        /// <summary>警长吹哨到判完、菜单打开时不要调用，回合的时间就停住了。</summary>
        public void Step(float dt)
        {
            if (held) return; if (Phase == RoundPhase.Over) { clock += dt; return; } if (Bell.On) { if (Bell.Step(dt, !Follows)) { foreach (var h in hands.Values) h.Thaw(); Next(true); } return; } if (Trick.On) { StepTrick(dt); return; } clock += dt; if (clock < Length || Follows) return;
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
            var h = hands[Turn]; if (h.Frozen) return; h.CancelAll(h.Now); if (h.Hiding != null) return;
            var c = h.Hand.FirstOrDefault(x => Fits(Turn, x)); if (c != null) h.PlayNow(c, h.Now); else Draw(Turn);
        }
        void Go(RoundPhase p) { Phase = p; clock = 0; Changed?.Invoke(p); }

        // ================= 联机 =================
        /// <summary>变没变，变了才要发。钟不算。</summary>
        public (int, int, int, int, int, int, int, int, (int, int, int, int), (int, int, int, int)) Mark => ((int)Phase, Sheriff, Turn, Number, Winner, Turns, pile.Count * 100 + table.Count, takenBy.Aggregate(0, (a, b) => a * 8 + b + 1), Bell.Mark, Trick.Mark);
        /// <summary>waiting：还在等人摆好牌桌，钟先停着。drew：上次发过以后谁摸了牌，好让大家听到声音。</summary>
        public void Write(WireWriter w, bool waiting, List<(int Seat, bool Got)> drew, bool shuffled)
        {
            w.Byte((int)Phase).Seat(Sheriff).Seat(Turn).Byte(Number).Seat(Winner).Int(Turns).Float(clock).Bool(waiting).Byte(pile.Count).Byte(takenBy.Length); foreach (int t in takenBy) w.Seat(t);
            w.Seat(Phase == RoundPhase.Roles ? -1 : sheriffSlot).Seat(Sticker).Ids(table, true).Bool(shuffled).Byte(drew.Count); foreach (var d in drew) w.Seat(d.Seat).Bool(d.Got); w.Bool(Bill != null); Bill?.Write(w); Bell.Write(w); Trick.Write(w);   // 没翻开以前不说哪张是警长
        }
        public void Read(WireReader r, CardBook book)
        {
            var phase = (RoundPhase)r.Pick((int)RoundPhase.Over); int turns = Turns; var before = (int[])takenBy.Clone(); int had = table.Count; Sheriff = r.Seat(); Turn = r.Seat(); Number = r.Byte(); Winner = r.Seat(); Turns = r.Int(); clock = r.Float(); held = r.Bool(); pile.Resize(r.Byte());
            if (r.Byte() != takenBy.Length) throw new WireException("人数不对"); for (int i = 0; i < takenBy.Length; i++) takenBy[i] = r.Seat(); sheriffSlot = r.Seat(); Sticker = r.Seat(); book.Read(r, true, table); bool shuffled = r.Bool(); int n = r.Byte();
            for (int i = 0; i < takenBy.Length; i++) if (before[i] < 0 && takenBy[i] >= 0) RoleTaken?.Invoke(takenBy[i], i);
            if (table.Count > had || (shuffled && table.Count > 0 && n == 0)) Played?.Invoke(-1, table[table.Count - 1]); if (shuffled) Reshuffled?.Invoke();
            for (int i = 0; i < n; i++) { int seat = r.Seat(); bool got = r.Bool(); Drew?.Invoke(seat, got ? DrawPile.Blank : null); }   // 先读完再通知：没人听的时候，括号里的也不会读
            Bill = r.Bool() ? RoundBill.Read(r) : null;
            while (Phase < phase) { Phase++; if (Phase == RoundPhase.Over) End(); Changed?.Invoke(Phase); }   // 来晚了也一步一步过，发牌之类的画面不会漏
            Bell.Read(r); Trick.Read(r); if (Turns != turns && Turn >= 0) TurnBegan?.Invoke(Turn);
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
        /// <summary>手里有打不出去的私账时，藏牌的机会大一些。</summary>
        const double StuckOdds = 0.30;
        /// <summary>抽牌：选人想多久，挑牌想多久；选牌最少的那位的机会，其余时候随便选。</summary>
        const double ChooseMin = 1.1, ChooseMax = 2.4, PickMin = 1.2, PickMax = 2.6, Leader = .7;
        /// <summary>贴牌：手里有同数字的，有时会贴；看清楚到动手要多久。故意慢一点，真人才抢得到。</summary>
        const double StickOdds = .60, StickMin = 1.7, StickMax = 3.9;

        readonly RoundGame game; readonly int seat; readonly HandsPerformer hands; readonly Random random; double now, roleAt, actAt = -1, slapAt, trickAt; int turn = -1, bell; (int, TrickPhase) trick;

        public RoundBot(RoundGame g, int s, HandsPerformer performer, int seed) { game = g; seat = s; hands = performer; random = new Random(seed); roleAt = Range(RoleMin, RoleMax); performer.Refills = false; performer.CarryOdds = CarryOdds; performer.Unwanted = c => !game.MayPlay(seat, c); }
        double Range(double a, double b) => a + (b - a) * random.NextDouble();

        public void Tick(float dt, bool sheriff)
        {
            now += dt; hands.CarryOdds = sheriff ? 0 : game.Phase == RoundPhase.Play && game.Hands(seat).Hand.Any(c => !game.MayPlay(seat, c)) ? StuckOdds : CarryOdds;
            if (game.Phase == RoundPhase.Roles) { if (now >= roleAt && game.SlotOf(seat) < 0) game.TakeAnyRole(seat); return; }
            if (game.Bell.On) { Slap(); return; }
            if (game.Trick.On) { Trick(); return; }
            if (game.Phase != RoundPhase.Play || game.Turn != seat) { hands.ToPlay = null; hands.Winner = game.Winner; return; }
            if (turn != game.Turns) { turn = game.Turns; actAt = now + Range(ThinkMin, ThinkMax); }
            var m = game.Hands(seat); if (now < actAt || hands.ToPlay != null || m.Frozen || m.Hiding != null) return;   // 正藏着一张就等它藏好
            var can = m.Hand.Where(c => game.Fits(seat, c)).ToList(); if (can.Count > 0) hands.ToPlay = can[random.Next(can.Count)]; else game.Draw(seat);
        }
        /// <summary>打出抽牌时选谁、被选中时抽哪张。</summary>
        void Trick()
        {
            var t = game.Trick; if (t.Phase == TrickPhase.Stick) { Stick(t); return; }
            hands.ToPlay = null; bool choose = t.Phase == TrickPhase.Choose && t.From == seat, pick = t.Phase == TrickPhase.Pick && t.Target == seat; if (!choose && !pick) return;
            if (trick != (t.Count, t.Phase)) { trick = (t.Count, t.Phase); trickAt = choose ? Range(ChooseMin, ChooseMax) : Range(PickMin, PickMax); } if (t.Clock < trickAt) return;
            if (pick) { var his = game.Hands(t.From).Hand; if (his.Count > 0) game.Pick(seat, his[random.Next(his.Count)].Id); return; }
            var others = game.Seats.Where(s => s != seat).ToList(); int least = others.Min(s => game.Hands(s).Hand.Count); if (random.NextDouble() < Leader) others.RemoveAll(s => game.Hands(s).Hand.Count > least); game.Choose(seat, others[random.Next(others.Count)]);
        }
        /// <summary>有人打了贴牌：有同数字的就抢着贴一张。</summary>
        void Stick(CardTrick t)
        {
            if (trick != (t.Count, t.Phase)) { trick = (t.Count, t.Phase); hands.ToPlay = null; trickAt = random.NextDouble() < StickOdds ? Range(StickMin, StickMax) : 99; }
            var m = game.Hands(seat); if (t.Clock < trickAt || hands.ToPlay != null || m.Frozen || m.Hiding != null) return; hands.ToPlay = m.Hand.FirstOrDefault(c => game.Fits(seat, c)); if (hands.ToPlay == null) trickAt = 99;
        }
        void Slap()
        {
            hands.ToPlay = null; var b = game.Bell; if (bell != b.Count) { bell = b.Count; slapAt = random.NextDouble() < Doze ? 99 : Range(SlapMin, SlapMax); }
            if (b.Phase == BellPhase.Slap && b.Clock >= slapAt) game.SlapFor(seat, (int)(slapAt * 1000));
        }
    }
}
