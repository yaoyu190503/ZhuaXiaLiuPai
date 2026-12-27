using System.Collections.Generic;
using System.Linq;
using Paws.Core;

namespace Paws.Games.Lastbell
{
    public enum Phase { Deal, Play, Ring, Catch, Result, End }
    public enum Trick { Number, Reverse, Skip, Two, Service, Change, Rush }
    public sealed class Seat
    {
        public int Peer, Bet, Net, Smokes;
        public bool Gone, Playing;
        public readonly List<int> Cards = new List<int>();
        public bool Live => !Gone && Playing;
        internal float SmokeWait;
    }

    public sealed class LastbellTable : IPartyTable
    {
        public const int Change=36, Rush=37, Faces=38, DeckSize=94;
        public static Trick Type(int c) => c==Rush ? Trick.Rush : c==Change ? Trick.Change :
            c%9<5 ? Trick.Number : (Trick)(c%9-4);
        public static int Copies(int c) => c==Rush ? 2 : c==Change ? 4 : c%9<5 ? 3 : c%9==8 ? 1 : 2;
        public int Direction=1, Selected, Bypass=-1;
        public int Active => Top>=Change ? Selected : Colour(Top);
        public static bool Wild(int c) => c==Change || c==Rush;
        public readonly List<Seat> Seats = new List<Seat>();
        public Phase Phase;
        public int Round, Top, Turn = -1, Winner = -1, Moves;
        public float Left { get; set; }
        public Seat Of(int peer) => Seats.Find(s => s.Peer == peer);
        public int Actor => Turn < 0 ? -1 : Seats[Turn].Peer;
        public int Pot => Seats.Sum(s => s.Bet);
        public int OnTable(int peer) => Of(peer)?.Bet ?? 0;
        public static int Colour(int card) => card / 9;
        public static int Number(int card) => card % 9 + 1;
        public bool Fits(int card) => card >= 0 && card < Faces &&
            (Wild(card) || Colour(card)==Active || !Wild(Top) && Number(card)==Number(Top));

        // 换色必须和所出牌一起发，避免联机等待第二次操作或暴露手牌。
        public static int Paint(int card,int suit) => card + Faces*(suit+1);
        public static int Decode(int n) => n%Faces;
        public int BestSuit(Seat s)
        {
            int best=0, peak=-1;
            for(int i=0;i<4;i++)
            {
                int count=s.Cards.Count(c=>Colour(c)==i);
                if (count>peak) { best=i; peak=count; }
            }
            return best;
        }

        // 优先留下同色选择多的局面，不读取别人的手牌。
        public int Choice(Seat who)
        {
            if (who==null || !who.Live) return -1;
            int best = -1, score = int.MinValue;
            bool danger=Seats.Any(x=>x!=who && x.Live && x.Cards.Count==1);
            foreach (int c in who.Cards)
            {
                if (!Fits(c)) continue;
                int value = who.Cards.Count(x => Colour(c) == Colour(x)) * 2
                          + who.Cards.Count(x => Number(c) == Number(x));
                var trick=Type(c);
                if (Wild(c)) value-=6;
                if (trick==Trick.Service || trick==Trick.Rush || trick==Trick.Two) value+=danger ? 16 : 2;
                if (trick==Trick.Skip || trick==Trick.Reverse && Seats.Count(x=>x.Live)==2) value+=danger ? 7 : 1;
                if (value > score) { score = value; best = c; }
            }
            return Wild(best) ? Paint(best,BestSuit(who)) : best;
        }

        public void Write(WireWriter w, int viewer)
        {
            w.Byte((int)Phase).Byte(Round).Byte(Top).Seat(Turn).Seat(Winner).Int(Moves)
                .Bool(Direction<0).Byte(Selected).Seat(Bypass).Byte(Seats.Count);
            foreach (var s in Seats)
            {
                w.Short(s.Peer).Bool(s.Playing).Bool(s.Gone).Byte(s.Smokes).Byte(s.Bet).Int(s.Net).Byte(s.Cards.Count);
                foreach (int c in s.Cards) w.Byte(viewer == s.Peer ? c : Poker.Hidden);
            }
        }

        public static LastbellTable Read(WireReader r)
        {
            void Check(bool ok) { if (!ok) throw new WireException("Invalid Lastbell data"); }
            var t = new LastbellTable {
                Phase = (Phase)r.Pick((int)Phase.End), Round = r.Pick(LastbellGame.Rounds),
                Top = r.Pick(Faces-1), Turn = r.Seat(), Winner = r.Seat(), Moves = r.Int(),
                Direction=r.Pick(1)==1 ? -1 : 1, Selected=r.Pick(3), Bypass=r.Seat()
            };
            int n = r.Pick(6), left = DeckSize - 1;
            Check(n >= 2 && t.Turn < n && t.Winner < n && t.Bypass<n && t.Moves >= 0);
            Check((t.Turn >= 0) == (t.Phase == Phase.Play || t.Phase == Phase.Ring || t.Phase == Phase.Catch));
            var counts = new int[Faces];
            counts[t.Top]++;
            for (int i=0; i<n; i++)
            {
                var s = new Seat { Peer=r.Short(), Playing=r.Pick(1)==1, Gone=r.Pick(1)==1,
                    Smokes=r.Byte(), Bet=r.Pick(LastbellGame.Fee), Net=r.Int() };
                int len = r.Pick(left);
                Check(t.Of(s.Peer)==null && s.Net>=-LastbellGame.Fee && s.Net<=5*LastbellGame.Fee);
                left -= len;
                for (int j=0; j<len; j++)
                {
                    int c=r.Byte();
                    Check(c == Poker.Hidden || c<Faces && ++counts[c]<=Copies(c));
                    s.Cards.Add(c);
                }
                t.Seats.Add(s);
            }
            if (t.Turn>=0) Check(t.Seats[t.Turn].Live && t.Seats[t.Turn].Cards.Count>0);
            if (t.Phase==Phase.Ring || t.Phase==Phase.Catch) Check(t.Seats[t.Turn].Cards.Count==1);
            return t;
        }
    }
}
