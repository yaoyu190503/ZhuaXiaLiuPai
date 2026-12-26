using System;
using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>这一手打到哪一步：没人、下注、发牌、问保险、轮流要牌、庄家要牌、赔钱、打完五手看名次。</summary>
    public enum TwentyPhase { Idle, Bets, Deal, Insurance, Turns, House, Pay, Report }
    /// <summary>客人能做的事。Bet 带着押多少；Ready 是“好了”：押好了、看完了、再打五手，都是它。</summary>
    public enum TwentyAct { Sit, Rise, Bet, Ready, Hit, Stand, Double, Split, Insure, NoInsure }
    public enum TwentyResult { None, Lose, Bust, Push, Win, Blackjack }

    /// <summary>筹码的数目都在这里。最小注 100，黑杰克赔一倍半、保险押一半，除下来都是整的。</summary>
    public static class Chips
    {
        /// <summary>进大堂每人领多少；最少押多少；输光了酒店借多少，一晚只借一次；爪下留牌打完，每剩一张牌付给赢家多少。</summary>
        public const int Start = 10000, Least = 100, Loan = 2000, PerCard = 100;
        /// <summary>押不起最小的注，酒店也借过了（账上欠着就是借过）。只能等朋友送，或者去赢一局爪下留牌。</summary>
        public static bool Broke(SeatPlayer p) => p.Chips < Least && p.Debt > 0;
        public static readonly int[] Kinds = { 100, 500, 1000, 5000 };
        /// <summary>12,300 这样写。英语、德语也是三位一撇，只是撇的样子不同。</summary>
        public static string Say(int n) => (n < 0 ? "-" : "") + Math.Abs((long)n).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', Lang.Now == Lang.German ? '.' : ',');
        /// <summary>带正负号的输赢。</summary>
        public static string Net(int n) => (n > 0 ? "+" : "") + Say(n);
    }

    /// <summary>扑克牌：0 到 51，每 13 张一种花色，从 A 到 K。255 是扣着的，不告诉你是几。</summary>
    public static class Poker
    {
        public const int Hidden = 255;
        /// <summary>0 是 A，12 是 K。</summary>
        public static int Rank(int card) => card % 13;
        public static int Suit(int card) => card / 13;
        /// <summary>算几点，A 先当 1。</summary>
        public static int Points(int card) => Math.Min(10, Rank(card) + 1);
        /// <summary>一手牌几点。有 A 时能当 11 就当 11，soft 说的就是这种，还能退回去当 1。</summary>
        public static int Total(IEnumerable<int> cards, out bool soft)
        {
            int n = 0; bool ace = false; foreach (int c in cards) if (c != Hidden) { n += Points(c); ace |= Rank(c) == 0; } soft = ace && n + 10 <= 21; return soft ? n + 10 : n;
        }
        public static int Total(IEnumerable<int> cards) => Total(cards, out _);
    }

    /// <summary>一手牌。分牌以后一个人有两手。</summary>
    public sealed class TwentyHand
    {
        public readonly List<int> Cards = new List<int>(); public int Bet; public bool Doubled, Done; public TwentyResult Result;
        public int Total => Poker.Total(Cards); public bool Bust => Total > 21;
    }

    /// <summary>一个位子。Peer 是谁坐着（SeatPlayer.Peer），-1 是空的。</summary>
    public sealed class TwentySeat
    {
        public int Peer = -1, Bet, Insured, Won, Net;
        /// <summary>Ready：按了“好了”。Asked：保险已经答复了。Gone：人已经起身，这手牌替他打完。</summary>
        public bool Ready, Asked, Gone; public readonly List<TwentyHand> Hands = new List<TwentyHand>();
        public bool Empty => Peer < 0; public bool Playing => Hands.Count > 0;
        /// <summary>头两张就是 21 点。分出来的不算。</summary>
        public bool Natural => Hands.Count == 1 && Hands[0].Cards.Count == 2 && Hands[0].Total == 21;
        /// <summary>桌上现在押着多少，保险也算。</summary>
        public int Staked { get { int n = Insured; foreach (var h in Hands) n += h.Bet; return n; } }
        public void Clear() { Hands.Clear(); Insured = 0; Ready = Asked = false; }
        public void Free() { Clear(); Peer = -1; Bet = Won = Net = 0; Gone = false; }
    }

    /// <summary>二十一点的桌面：谁坐哪里、押了多少、摊开了哪些牌。房主算好以后整份发给大家，扣着的牌只说有一张。界面只看它。</summary>
    public sealed class TwentyTable
    {
        public const int Chairs = 6, Hands = 5;
        public TwentyPhase Phase; public float Left;
        /// <summary>这一轮打完几手了，打满 Hands 手看一次名次。Shoe 是换过几次牌靴。</summary>
        public int Played, Shoe; public int Turn = -1, TurnHand;
        /// <summary>正在发牌，先别按。</summary>
        public bool Busy; public readonly List<int> House = new List<int>(); public readonly TwentySeat[] Seats = new TwentySeat[Chairs];
        public TwentyTable() { for (int i = 0; i < Chairs; i++) Seats[i] = new TwentySeat(); }

        public TwentySeat Of(int peer) { int i = ChairOf(peer); return i < 0 ? null : Seats[i]; }
        public int ChairOf(int peer) { for (int i = 0; i < Chairs; i++) if (Seats[i].Peer == peer && !Seats[i].Gone) return i; return -1; }
        public bool Anyone => Seats.Any(s => !s.Empty && !s.Gone);
        public TwentyHand Now => Turn >= 0 && TurnHand < Seats[Turn].Hands.Count ? Seats[Turn].Hands[TurnHand] : null;
        /// <summary>庄家摊开的牌几点。</summary>
        public int HouseTotal => Poker.Total(House);
        public bool HouseHides => House.Contains(Poker.Hidden);

        /// <summary>他有多少筹码正押着、不能送人：按了好了就是那一注，还没按也要留够最小的一注。发了牌以后，押的已经不在他手边了。</summary>
        public int Held(int peer) { var s = Phase == TwentyPhase.Bets ? Of(peer) : null; return s == null ? 0 : s.Ready ? s.Bet : Chips.Least; }

        /// <summary>他有多少筹码已经推上桌、还没分出输赢：不在手边了，可也还没输。结了账、没在打，就是 0。</summary>
        public int OnTable(int peer) => Phase is TwentyPhase.Deal or TwentyPhase.Insurance or TwentyPhase.Turns or TwentyPhase.House ? Seats.Where(s => s.Peer == peer).Sum(s => s.Staked) : 0;

        /// <summary>这个人现在能不能做这件事。chips 是他手边还有多少筹码。</summary>
        public bool Can(int peer, TwentyAct act, int chips)
        {
            int at = ChairOf(peer); if (at < 0) return act == TwentyAct.Sit; var s = Seats[at]; var h = Turn == at ? Now : null; bool mine = Phase == TwentyPhase.Turns && !Busy && h != null && !h.Done;
            switch (act)
            {
                case TwentyAct.Rise: return true;
                case TwentyAct.Bet: return Phase == TwentyPhase.Bets && chips >= Chips.Least;
                case TwentyAct.Ready: return !s.Ready && (Phase == TwentyPhase.Bets ? s.Bet >= Chips.Least && s.Bet <= chips : Phase == TwentyPhase.Pay || Phase == TwentyPhase.Report);
                case TwentyAct.Hit: case TwentyAct.Stand: return mine;
                case TwentyAct.Double: return mine && h.Cards.Count == 2 && chips >= h.Bet;
                case TwentyAct.Split: return mine && s.Hands.Count == 1 && h.Cards.Count == 2 && Poker.Points(h.Cards[0]) == Poker.Points(h.Cards[1]) && chips >= h.Bet;
                case TwentyAct.Insure: return Phase == TwentyPhase.Insurance && s.Playing && !s.Asked && chips >= s.Hands[0].Bet / 2;
                case TwentyAct.NoInsure: return Phase == TwentyPhase.Insurance && s.Playing && !s.Asked;
                default: return false;
            }
        }
        /// <summary>打完五手的名次：赢得多的在前面。</summary>
        public List<TwentySeat> Ranking() => Seats.Where(s => !s.Empty && !s.Gone).OrderByDescending(s => s.Net).ToList();

        // ================= 写成字节，读回来 =================
        /// <summary>people 是房间里的人，顺便把各人的筹码也说一遍。</summary>
        public void Write(WireWriter w, IReadOnlyList<SeatPlayer> people)
        {
            w.Byte((int)Phase).Float(Left).Byte(Played).Byte(Shoe & 255).Seat(Turn).Byte(TurnHand).Bool(Busy); Cards(w, House);
            foreach (var s in Seats) { w.Bool(!s.Empty); if (s.Empty) continue; w.Short(s.Peer).Byte((s.Ready ? 1 : 0) | (s.Asked ? 2 : 0) | (s.Gone ? 4 : 0)).Int(s.Bet).Int(s.Insured).Int(s.Won).Int(s.Net).Byte(s.Hands.Count); foreach (var h in s.Hands) { w.Int(h.Bet).Byte((h.Doubled ? 1 : 0) | (h.Done ? 2 : 0)).Byte((int)h.Result); Cards(w, h.Cards); } }
            w.Byte(people.Count); foreach (var p in people) w.Short(p.Peer).Int(p.Chips).Int(p.Debt);
        }
        static void Cards(WireWriter w, List<int> l) { w.Byte(l.Count); foreach (int c in l) w.Byte(c); }
        static void Cards(WireReader r, List<int> l) { for (int i = r.Pick(30); i > 0; i--) { int c = r.Byte(); if (c > 51 && c != Poker.Hidden) throw new WireException("没有这张扑克牌"); l.Add(c); } }
        /// <summary>purse 收到每个人的筹码和欠账。</summary>
        public static TwentyTable Read(WireReader r, Action<int, int, int> purse)
        {
            var t = new TwentyTable { Phase = (TwentyPhase)r.Pick((int)TwentyPhase.Report), Left = r.Float(), Played = r.Byte(), Shoe = r.Byte(), Turn = r.Seat(), TurnHand = r.Byte(), Busy = r.Bool() }; if (t.Turn >= Chairs) throw new WireException("没有这个位子"); Cards(r, t.House);
            foreach (var s in t.Seats)
            {
                if (!r.Bool()) continue; s.Peer = r.Short(); int f = r.Byte(); s.Ready = (f & 1) != 0; s.Asked = (f & 2) != 0; s.Gone = (f & 4) != 0; s.Bet = r.Int(); s.Insured = r.Int(); s.Won = r.Int(); s.Net = r.Int();
                for (int i = r.Pick(2); i > 0; i--) { var h = new TwentyHand { Bet = r.Int() }; f = r.Byte(); h.Doubled = (f & 1) != 0; h.Done = (f & 2) != 0; h.Result = (TwentyResult)r.Pick((int)TwentyResult.Blackjack); Cards(r, h.Cards); s.Hands.Add(h); }
            }
            for (int i = r.Byte(); i > 0; i--) { int peer = r.Short(), chips = r.Int(), debt = r.Int(); purse?.Invoke(peer, chips, debt); } return t;
        }
    }
}
