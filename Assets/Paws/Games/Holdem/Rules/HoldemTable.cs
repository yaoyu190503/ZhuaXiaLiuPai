using System.Collections.Generic;
using System.Linq;
using Paws.Core;

namespace Paws.Games.Holdem
{
    public enum Phase { Deal, Act, Reveal, Show, End }

    public sealed class Player
    {
        public int Peer, A = Poker.Hidden, B = Poker.Hidden;
        public bool Dealt, Fold, Gone, Acted;
        public int Smokes;
        internal float SmokeWait;
        public int Stack, Bet, Total, Net;
        public bool Live => Dealt && !Fold;
        public bool Able => Live && Stack > 0;
        public int Max => Stack + Bet;
    }

    public sealed class HoldemTable : IPartyTable
    {
        public Phase Stage;
        public int Hand, Button = -1, Small = -1, Big = -1, Turn = -1;
        public int Price, Increment, Paid;
        public float Left { get; set; }
        public readonly List<Player> Seats = new List<Player>();
        public readonly List<int> Board = new List<int>();
        public Player Of(int peer) => Seats.Find(x => x.Peer == peer);
        public int Actor => Turn < 0 ? -1 : Seats[Turn].Peer;
        public int OnTable(int peer) => Of(peer)?.Total ?? 0;
        public int Pot => Seats.Sum(x => x.Total);
        public bool Open => Stage == Phase.Show && Seats.Count(x => x.Live) > 1;
        public int Call(Player who) => System.Math.Min(who.Stack, System.Math.Max(0, Price - who.Bet));
        public int Minimum => Price + Increment;

        // 短码全押不足一次加注时，已行动的人要等累计涨幅足够，才可再次加注。
        public bool CanRaise(Player p) => p.Able && p.Max > Price &&
            (!p.Acted || Price - p.Bet >= Increment) && Seats.Any(x => x != p && x.Able && x.Max > Price);

        public void Write(WireWriter w, int viewer)
        {
            w.Byte((int)Stage).Byte(Hand).Seat(Button).Seat(Small).Seat(Big).Seat(Turn)
                .Int(Price).Int(Increment).Int(Paid).Byte(Board.Count);
            foreach (int c in Board) w.Byte(c);
            bool showdown = Open;
            w.Byte(Seats.Count);
            foreach (var s in Seats)
            {
                bool see = s.Dealt && (s.Peer == viewer || showdown && s.Live);
                w.Short(s.Peer).Bool(s.Dealt).Bool(s.Fold).Bool(s.Gone).Bool(s.Acted).Byte(s.Smokes)
                    .Byte(see ? s.A : Poker.Hidden).Byte(see ? s.B : Poker.Hidden)
                    .Int(s.Stack).Int(s.Bet).Int(s.Total).Int(s.Net);
            }
        }

        public static HoldemTable Read(WireReader r)
        {
            void Check(bool ok) { if (!ok) throw new WireException("Invalid holdem table"); }
            int Amount() { int n = r.Int(); Check(n >= 0); return n; }
            bool Flag() => r.Pick(1) != 0;
            var t = new HoldemTable {
                Stage = (Phase)r.Pick((int)Phase.End), Hand = r.Pick(HoldemGame.Hands),
                Button = r.Seat(), Small = r.Seat(), Big = r.Seat(), Turn = r.Seat(),
                Price = Amount(), Increment = Amount(), Paid = Amount()
            };
            var cards = new HashSet<int>();
            int count = r.Pick(5);
            Check(count == 0 || count >= 3);
            for (int i = 0; i < count; i++)
            {
                int c = r.Pick(51);
                Check(cards.Add(c));
                t.Board.Add(c);
            }
            int size = r.Pick(6);
            Check(size >= 2 && t.Button < size && t.Small < size && t.Big < size && t.Turn < size);
            Check((t.Turn >= 0) == (t.Stage == Phase.Act));
            for (int i = 0; i < size; i++)
            {
                var s = new Player { Peer = r.Short(), Dealt = Flag(), Fold = Flag(), Gone = Flag(), Acted = Flag(), Smokes = r.Byte(),
                    A = r.Byte(), B = r.Byte(), Stack = Amount(), Bet = Amount(), Total = Amount(), Net = r.Int() };
                Check(t.Of(s.Peer) == null && s.Bet <= s.Total && (long)s.Stack + s.Total <= int.MaxValue);
                if (s.A == Poker.Hidden) Check(s.B == Poker.Hidden);
                else Check(s.Dealt && s.A < 52 && s.B < 52 && cards.Add(s.A) && cards.Add(s.B));
                t.Seats.Add(s);
            }
            Check(!t.Open || count == 5 && t.Seats.All(s => !s.Live || s.A != Poker.Hidden));
            Check(t.Turn < 0 || t.Seats[t.Turn].Able);
            return t;
        }
    }
}
