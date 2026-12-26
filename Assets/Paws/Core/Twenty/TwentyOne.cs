using System;
using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>
    /// 二十一点怎么打，只在房主的电脑上算。
    /// 每人和庄家比：谁近 21 点谁赢，超过就输。头两张就 21 点是黑杰克，赔一倍半；庄家不到 17 点必须要牌，到了 17 点必须停。
    /// 可以加倍（再押一份，只拿一张）、两张同点时分成两手（一次，分 A 各补一张）、庄家亮着 A 时买保险（押一半，庄家真是黑杰克就赔两倍）。
    /// 随时能坐下、随时能走：走的时候还没打完的那手自动停牌，赢了照样算他的。打满五手看一次名次。
    /// </summary>
    public sealed class TwentyOne
    {
        // ---- 可调，单位秒 ----
        /// <summary>发一张牌、庄家动一下、一手打完到下一手之间，各隔多久。</summary>
        const float DealGap = .40f, HouseGap = .85f, HandGap = .55f;
        /// <summary>第一个人好了以后，其他人还有多久下注；每次决定、答复保险有多久；赔完钱看多久；名次看多久。</summary>
        public const float BetWait = 15, MoveWait = 20, InsureWait = 10, PayShow = 4.6f, ReportWait = 20;
        const int Decks = 4, Low = 60, FirstBet = 500;   // 几副牌混在一起；剩不到这么多张就换一靴；刚坐下时先替他摆多少

        readonly Func<int, SeatPlayer> who; readonly Func<int, int> below; readonly List<int> shoe = new List<int>(); readonly Queue<(int Chair, int Hand)> due = new Queue<(int, int)>(); float pause; int hole = -1; bool timed;
        public readonly TwentyTable Table = new TwentyTable();
        /// <summary>桌面变过几次。变了就要发给大家。</summary>
        public int Changes { get; private set; }
        /// <summary>要跟大家说的话：中文原句，和要填的名字。</summary>
        public event Action<string, string> Said;

        /// <summary>who 按连接号找人；below(n) 给 0 到 n-1 的随机数，不填就用系统的。</summary>
        public TwentyOne(Func<int, SeatPlayer> who, Func<int, int> below = null) { this.who = who; this.below = below ?? TableDeal.Below; }

        void Changed() => Changes++;
        IEnumerable<int> Seated { get { for (int i = 0; i < TwentyTable.Chairs; i++) if (!Table.Seats[i].Empty && !Table.Seats[i].Gone) yield return i; } }

        // ================= 坐下、起身 =================
        public bool Sit(int peer, int chair)
        {
            if (who(peer) == null || chair < 0 || chair >= TwentyTable.Chairs) return false; var s = Table.Seats[chair]; if (s.Peer == peer) { if (s.Gone) { s.Gone = false; Changed(); } return true; } if (!s.Empty || Table.ChairOf(peer) >= 0) return false;
            if (Chips.Broke(who(peer))) return false; for (int i = 0; i < TwentyTable.Chairs; i++) if (Table.Seats[i].Peer == peer) return false;   // 他刚离开的那手还没打完，先等等
            s.Free(); s.Peer = peer; if (Table.Phase == TwentyPhase.Idle) Open(); else if (Table.Phase == TwentyPhase.Bets) Purse(chair); if (!timed && Seated.Any(i => Table.Seats[i].Ready) && Table.Phase is TwentyPhase.Bets or TwentyPhase.Report) Wait(BetWait); Changed(); return true;
        }
        /// <summary>没坐下的都请到空着的吧凳上。</summary>
        public void SeatAll(IEnumerable<int> peers) { foreach (int p in peers.ToList()) if (Table.ChairOf(p) < 0) { var x = who(p); if (x != null && Chips.Broke(x)) { Said?.Invoke(BrokeNote, x.Name); continue; } foreach (int c in new[] { 2, 3, 1, 4, 0, 5 }) if (Sit(p, c)) break; } }
        /// <summary>起身。手里有没打完的牌就替他停在这里，打完再清。</summary>
        public void Rise(int peer)
        {
            int c = Table.ChairOf(peer); if (c < 0) return; var s = Table.Seats[c]; if (s.Playing && Table.Phase != TwentyPhase.Report) { s.Gone = true; if (Table.Phase == TwentyPhase.Insurance) s.Asked = true; } else { s.Free(); } Changed(); if (!Table.Anyone && !Table.Seats.Any(x => x.Playing)) Shut();
        }
        /// <summary>人已经不在房间里了：没打完的注退给他，位子马上空出来。要在从名单里拿掉他之前叫。</summary>
        public void Leave(int peer)
        {
            for (int i = 0; i < TwentyTable.Chairs; i++) if (Table.Seats[i].Peer == peer) { Refund(i); Table.Seats[i].Free(); if (Table.Turn == i) { due.Clear(); Table.Busy = false; pause = HandGap; NextHand(); } Changed(); } if (!Table.Anyone && !Table.Seats.Any(x => x.Playing)) Shut();
        }
        void Refund(int chair) { var s = Table.Seats[chair]; var p = who(s.Peer); if (p != null && Table.Phase != TwentyPhase.Pay && Table.Phase != TwentyPhase.Report) p.Chips += s.Staked; }
        /// <summary>收桌：大家要去打别的了。没打完的退还，位子都空出来。</summary>
        public void Close() { for (int i = 0; i < TwentyTable.Chairs; i++) if (!Table.Seats[i].Empty) { Refund(i); Table.Seats[i].Free(); } Shut(); }
        void Shut() { foreach (var s in Table.Seats) s.Free(); Table.House.Clear(); hole = -1; due.Clear(); Table.Busy = false; Table.Turn = -1; Table.TurnHand = Table.Played = 0; Table.Phase = TwentyPhase.Idle; Table.Left = 0; timed = false; pause = 0; Changed(); }

        // ================= 客人说要做什么 =================
        public bool Do(int peer, TwentyAct act, int n = 0)
        {
            if (act == TwentyAct.Sit) return Sit(peer, n); var p = who(peer); if (p == null || !Table.Can(peer, act, p.Chips)) return false; int chair = Table.ChairOf(peer); var s = Table.Seats[chair]; var h = Table.Turn == chair ? Table.Now : null;
            switch (act)
            {
                case TwentyAct.Rise: Rise(peer); return true;
                case TwentyAct.Bet: s.Bet = Math.Max(0, Math.Min(n, p.Chips)) / Chips.Least * Chips.Least; s.Ready = false; break;
                case TwentyAct.Ready: s.Ready = true; if (!timed && Table.Phase != TwentyPhase.Pay) Wait(Table.Phase == TwentyPhase.Bets ? BetWait : ReportWait); break;
                case TwentyAct.Hit: due.Enqueue((chair, Table.TurnHand)); Table.Busy = true; break;
                case TwentyAct.Stand: h.Done = true; pause = HandGap * .5f; break;
                case TwentyAct.Double: p.Chips -= h.Bet; h.Bet *= 2; h.Doubled = true; due.Enqueue((chair, Table.TurnHand)); Table.Busy = true; pause = DealGap; break;
                case TwentyAct.Split: p.Chips -= h.Bet; var b = new TwentyHand { Bet = h.Bet }; b.Cards.Add(h.Cards[1]); h.Cards.RemoveAt(1); s.Hands.Add(b); due.Enqueue((chair, 0)); due.Enqueue((chair, 1)); Table.Busy = true; pause = DealGap * 1.6f; break;
                case TwentyAct.Insure: s.Insured = s.Hands[0].Bet / 2; p.Chips -= s.Insured; s.Asked = true; break;
                case TwentyAct.NoInsure: s.Asked = true; break;
            }
            Changed(); return true;
        }
        /// <summary>开始数时间。桌上只有一个人时不催。</summary>
        void Wait(float seconds) { bool alone = Seated.Count() < 2; Table.Left = alone ? 0 : seconds; timed = !alone; }
        bool Late => timed && Table.Left <= 0;

        // ================= 往前走 =================
        public void Tick(float dt)
        {
            if (Table.Left > 0) Table.Left = Math.Max(0, Table.Left - dt); if (pause > 0 && (pause -= dt) > 0) return; pause = 0; var t = Table;
            switch (t.Phase)
            {
                case TwentyPhase.Idle: if (t.Anyone) Open(); break;
                case TwentyPhase.Bets:
                    if (!t.Anyone) Shut(); else if (Seated.All(i => t.Seats[i].Ready)) Deal(); else if (Late) { if (Seated.Any(i => t.Seats[i].Ready)) Deal(); else { timed = false; Changed(); } } break;
                case TwentyPhase.Deal: if (due.Count > 0) Draw(); else Dealt(); break;
                case TwentyPhase.Insurance: if (Late || t.Seats.All(s => !s.Playing || s.Asked || s.Gone)) Peek(); break;
                case TwentyPhase.Turns: Turns(); break;
                case TwentyPhase.House: House(); break;
                case TwentyPhase.Pay: if (t.Left <= 0 || Seated.All(i => t.Seats[i].Ready || !t.Seats[i].Playing)) Next(); break;
                case TwentyPhase.Report: if (!t.Anyone) Shut(); else if (Late || Seated.All(i => t.Seats[i].Ready)) { t.Played = 0; foreach (int i in Seated) t.Seats[i].Net = 0; Open(); } break;
            }
        }

        /// <summary>开始收注。上一手押多少先替他摆好，要按“好了”才算数；第一次输光，酒店先借一笔；借过了还输光，就先下桌。</summary>
        void Open()
        {
            var t = Table; t.Phase = TwentyPhase.Bets; t.Turn = -1; t.TurnHand = 0; t.House.Clear(); hole = -1; t.Left = 0; timed = false; foreach (var s in t.Seats) { if (s.Gone) s.Free(); s.Clear(); s.Won = 0; } foreach (int i in Seated.ToList()) Purse(i); if (!t.Anyone) Shut(); else Changed();
        }
        const string BrokeNote = /*zh*/"{0} 的筹码用完了，酒店只借一次。等朋友送一点再来";
        /// <summary>他刚送出去一些筹码：摆着的注别比手里的还多。</summary>
        public void Trim(int peer) { var s = Table.Phase == TwentyPhase.Bets ? Table.Of(peer) : null; if (s == null || s.Ready) return; int most = who(peer).Chips / Chips.Least * Chips.Least; if (s.Bet > most) { s.Bet = most; Changed(); } }
        void Purse(int chair)
        {
            var s = Table.Seats[chair]; var p = who(s.Peer); if (p == null) return; if (Chips.Broke(p)) { s.Free(); Said?.Invoke(BrokeNote, p.Name); return; } if (p.Chips < Chips.Least) { p.Chips += Chips.Loan; p.Debt += Chips.Loan; Said?.Invoke(/*zh*/"{0} 的筹码输光了，酒店先借 2000，一晚只借这一次", p.Name); }
            s.Bet = Math.Min(s.Bet > 0 ? s.Bet : FirstBet, p.Chips / Chips.Least * Chips.Least);
        }

        void Deal()
        {
            var t = Table; if (shoe.Count < Low) { shoe.Clear(); for (int d = 0; d < Decks; d++) for (int c = 0; c < 52; c++) shoe.Add(c); for (int i = shoe.Count - 1; i > 0; i--) { int j = below(i + 1); (shoe[i], shoe[j]) = (shoe[j], shoe[i]); } t.Shoe++; }
            var on = Seated.Where(i => t.Seats[i].Ready).ToList(); foreach (int i in on) { var s = t.Seats[i]; who(s.Peer).Chips -= s.Bet; s.Hands.Add(new TwentyHand { Bet = s.Bet }); }
            foreach (int round in new[] { 0, 1 }) { foreach (int i in on) due.Enqueue((i, 0)); due.Enqueue((-1, round)); } t.Phase = TwentyPhase.Deal; t.Left = 0; timed = false; t.Busy = true; pause = DealGap; Changed();
        }
        int Take() { int c = shoe[shoe.Count - 1]; shoe.RemoveAt(shoe.Count - 1); return c; }
        void Draw()
        {
            var (chair, hand) = due.Dequeue(); pause = DealGap; if (chair < 0) { int c = Take(); if (hand == 1) { hole = c; c = Poker.Hidden; } Table.House.Add(c); } else if (hand < Table.Seats[chair].Hands.Count) Table.Seats[chair].Hands[hand].Cards.Add(Take()); if (due.Count == 0) Table.Busy = false; Changed();
        }
        void Dealt()
        {
            var t = Table; if (Poker.Rank(t.House[0]) == 0) { t.Phase = TwentyPhase.Insurance; foreach (var s in t.Seats) s.Asked = false; Wait(InsureWait); Changed(); } else Peek();
        }
        /// <summary>庄家亮着 A 或 10 点时先看一眼扣着的那张：真是黑杰克就直接翻开。</summary>
        void Peek()
        {
            var t = Table; timed = false; t.Left = 0; if (Poker.Total(new[] { t.House[0], hole }) == 21) { t.Phase = TwentyPhase.House; pause = HouseGap; Changed(); return; }
            foreach (var s in t.Seats) { s.Won = -s.Insured; s.Insured = 0; if (s.Natural) s.Hands[0].Done = true; } t.Phase = TwentyPhase.Turns; t.Turn = -1; pause = HandGap; NextHand(); Changed();   // 不是黑杰克，保险就收走了
        }

        void Turns()
        {
            var t = Table; var h = t.Now; if (due.Count > 0) { var to = due.Peek(); Draw(); After(t.Seats[to.Chair], to.Hand); return; } if (h == null || h.Done) { NextHand(); Changed(); return; }
            if (t.Seats[t.Turn].Gone || Late) { h.Done = true; pause = HandGap * .5f; Changed(); }
        }
        /// <summary>刚拿到一张：爆了、满 21 点、加倍的、分开的 A，都不能再要了。</summary>
        void After(TwentySeat s, int hand)
        {
            var h = s.Hands[hand]; bool aces = s.Hands.Count == 2 && Poker.Rank(h.Cards[0]) == 0; if (h.Total >= 21 || h.Doubled || aces) { h.Done = true; pause = HandGap + .25f; } else if (due.Count == 0) Wait(MoveWait);
        }
        /// <summary>轮到下一手。都打完了就轮到庄家。</summary>
        void NextHand()
        {
            var t = Table; if (t.Phase != TwentyPhase.Turns) return; int c = Math.Max(0, t.Turn), k = t.Turn < 0 ? 0 : t.TurnHand; for (; c < TwentyTable.Chairs; c++, k = 0) for (; k < t.Seats[c].Hands.Count; k++) if (!t.Seats[c].Hands[k].Done) { t.Turn = c; t.TurnHand = k; Wait(MoveWait); return; }
            t.Turn = -1; t.TurnHand = 0; t.Left = 0; timed = false; t.Phase = TwentyPhase.House; pause = HouseGap;
        }

        void House()
        {
            var t = Table; pause = HouseGap; if (t.HouseHides) { t.House[1] = hole; Changed(); return; }
            bool live = t.Seats.Any(s => s.Hands.Any(h => !h.Bust) && !s.Natural); if (live && t.HouseTotal < 17) { t.House.Add(Take()); Changed(); return; } Pay();   // 软 17 点也停；大家都爆了、或者都是黑杰克，就不用再要了
        }
        void Pay()
        {
            var t = Table; int house = t.HouseTotal; bool natural = t.House.Count == 2 && house == 21;
            for (int i = 0; i < TwentyTable.Chairs; i++)
            {
                var s = t.Seats[i]; if (!s.Playing) continue; int back = natural ? s.Insured * 3 : 0, staked = s.Staked;
                foreach (var h in s.Hands)
                {
                    int n = h.Total; h.Result = n > 21 ? TwentyResult.Bust : s.Natural ? natural ? TwentyResult.Push : TwentyResult.Blackjack : natural ? TwentyResult.Lose : house > 21 || n > house ? TwentyResult.Win : n == house ? TwentyResult.Push : TwentyResult.Lose;
                    back += h.Result == TwentyResult.Blackjack ? h.Bet * 5 / 2 : h.Result == TwentyResult.Win ? h.Bet * 2 : h.Result == TwentyResult.Push ? h.Bet : 0;
                }
                var p = who(s.Peer); if (p != null) p.Chips += back; s.Won += back - staked; s.Net += s.Won; s.Ready = false;
            }
            t.Phase = TwentyPhase.Pay; t.Played++; t.Left = PayShow; timed = false; pause = .8f; Changed();
        }
        void Next()
        {
            var t = Table; foreach (var s in t.Seats) if (s.Gone) s.Free(); if (!t.Anyone) { Shut(); return; } if (t.Played < TwentyTable.Hands) { Open(); return; }
            foreach (var s in t.Seats) { s.Clear(); s.Won = 0; } t.House.Clear(); t.Phase = TwentyPhase.Report; t.Left = 0; timed = false; Changed();
        }
    }
}
