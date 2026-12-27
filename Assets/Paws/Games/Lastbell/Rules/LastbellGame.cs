using System;
using System.Collections.Generic;
using System.Linq;
using Paws.Core;

namespace Paws.Games.Lastbell
{
    public sealed class LastbellGame : IPartyGame
    {
        public const int Play = 1, Draw = 2, Ring = 3, Catch = 4, Smoke = 5;
        public const int Fee = 200, Rounds = 3;
        public const float SmokeSeconds = 3.4f;
        readonly LastbellTable t = new LastbellTable();
        readonly List<int> pack = new List<int>(), used = new List<int>();
        readonly Dictionary<int,SeatPlayer> people;
        readonly Func<int,int> below;
        int lead;
        public IPartyTable Table => t;
        public bool Over { get; private set; }
        public int Changes { get; private set; }
        public event Action<string,string> Said;

        public LastbellGame(IReadOnlyList<SeatPlayer> list, Func<int,int> random)
        {
            below = random;
            people = list.ToDictionary(p=>p.Peer);
            foreach (var p in list) t.Seats.Add(new Seat { Peer=p.Peer });
            lead = below(list.Count);
            Deal();
        }

        void Stage(Phase phase, float seconds, int turn=-1)
        {
            t.Phase=phase;
            t.Left=seconds;
            t.Turn=turn;
            Changes++;
        }

        // 无放回抽取。只把已经打出的旧牌洗回去，牌架上那张不进牌堆。
        int Take()
        {
            if (pack.Count==0)
            {
                pack.AddRange(used);
                used.Clear();
            }
            int i=below(pack.Count);
            int card=pack[i];
            pack[i]=pack[pack.Count-1];
            pack.RemoveAt(pack.Count-1);
            return card;
        }
        void Give(Seat who, int count)
        {
            while (count-- > 0 && pack.Count+used.Count>0) who.Cards.Add(Take());
            who.Cards.Sort();
        }
        void Deal()
        {
            if (t.Round==Rounds || t.Seats.Count(s=>!s.Gone && people[s.Peer].Chips>0)<2)
            {
                Stage(Phase.End,1.3f);
                return;
            }
            pack.Clear();
            used.Clear();
            for (int c=0;c<LastbellTable.Faces;c++)
                for(int k=0;k<LastbellTable.Copies(c);k++) pack.Add(c);
            t.Direction=1;
            t.Selected=0;
            t.Bypass=-1;
            // 先从普通牌中选起始牌，桌面不会无故产生惩罚。
            int first=below(20);
            t.Top=first/5*9+first%5;
            pack.Remove(t.Top);
            t.Round++;
            t.Winner=-1;
            t.Moves=0;
            foreach (var s in t.Seats)
            {
                s.Cards.Clear();
                s.Net=0;
                var p=people[s.Peer];
                s.Playing=!s.Gone && p.Chips>0;
                if (!s.Playing) continue;
                s.Bet=Math.Min(p.Chips,Fee);
                p.Chips-=s.Bet;
                Give(s,7);
            }
            Stage(Phase.Deal,1.45f);
        }
        int Neighbour(int after)
        {
            int n=t.Seats.Count;
            for (int k=1;k<=n;k++)
            {
                int i=(after+k*t.Direction+n)%n;
                if (t.Seats[i].Live) return i;
            }
            return -1;
        }
        void Next(int after)
        {
            int i=Neighbour(after);
            if (i>=0 && i==t.Bypass) i=Neighbour(i);
            t.Bypass=-1;
            if (i<0) Close(); else Stage(Phase.Play,12,i);
        }

        // 牌的效果先落地，再开敲铃窗口。跳过的是具体座位，掉线不会误跳第二人。
        void Apply(int card, int suit)
        {
            var trick=LastbellTable.Type(card);
            t.Selected=suit;
            t.Bypass=-1;
            int next=Neighbour(t.Turn);
            switch (trick)
            {
                case Trick.Reverse:
                    t.Direction=-t.Direction;
                    if (t.Seats.Count(s=>s.Live)==2) t.Bypass=next;
                    break;
                case Trick.Skip: t.Bypass=next; break;
                case Trick.Two:
                    Give(t.Seats[next],2);
                    t.Bypass=next;
                    break;
                case Trick.Service:
                    foreach (var other in t.Seats)
                        if (other.Live && other.Peer!=t.Actor) Give(other,1);
                    break;
                case Trick.Rush:
                    // 两桌客人分摊加急单。对面只有一人时，由该人独自收四张。
                    int second=Neighbour(next);
                    Give(t.Seats[next],2);
                    Give(t.Seats[second==t.Turn ? next : second],2);
                    break;
            }
        }

        void Win(Seat winner)
        {
            int total=t.Pot;
            t.Bypass=-1;
            t.Winner=t.Seats.IndexOf(winner);
            foreach(var s in t.Seats)
            {
                s.Net=(s==winner ? total : 0)-s.Bet;
                s.Bet=0;
            }
            people[winner.Peer].Chips+=total;
            Stage(Phase.Result,4);
            Said?.Invoke(/*zh*/"{0} 赢下本轮",people[winner.Peer].Name);
        }

        public bool Do(int peer, int act, int n=0)
        {
            if (Over || t.Phase==Phase.End || act!=Play && n!=0) return false;
            var s=t.Of(peer);
            if (s==null || s.Gone) return false;
            if (act==Smoke)
            {
                if (s.SmokeWait>0) return false;
                s.Smokes=(s.Smokes+1)&255;
                s.SmokeWait=SmokeSeconds;
                Changes++;
                return true;
            }
            if (!s.Live) return false;
            if (t.Phase==Phase.Catch && act==Catch && peer!=t.Actor)
            {
                var missed=t.Seats[t.Turn];
                Give(missed,2);
                Said?.Invoke(/*zh*/"{0} 漏敲铃，补两张",people[missed.Peer].Name);
                Next(t.Turn);
                return true;
            }
            if (t.Actor!=peer) return false;
            if (t.Phase==Phase.Ring && act==Ring)
            {
                Said?.Invoke(/*zh*/"{0} 敲响了铃",people[peer].Name);
                Next(t.Turn);
                return true;
            }
            if (t.Phase!=Phase.Play) return false;
            if (act==Play)
            {
                if (n<0 || n>=5*LastbellTable.Faces) return false;
                int card=LastbellTable.Decode(n), suit=n/LastbellTable.Faces-1;
                if (LastbellTable.Wild(card)!=(suit>=0) || !t.Fits(card) || !s.Cards.Remove(card)) return false;
                used.Add(t.Top);
                t.Top=card;
                t.Moves++;
                Apply(card,Math.Max(0,suit));
                if (s.Cards.Count==0) Win(s);
                else if (s.Cards.Count==1) Stage(Phase.Ring,3,t.Turn);
                else Next(t.Turn);
                return true;
            }
            if (act!=Draw || s.Cards.Any(t.Fits)) return false;
            Give(s,1);
            t.Moves++;
            Next(t.Turn);
            return true;
        }

        public void Tick(float dt)
        {
            if (Over) return;
            foreach (var s in t.Seats) if (s.SmokeWait>0) s.SmokeWait-=dt;
            t.Left=Math.Max(0,t.Left-dt);
            if (t.Left>0) return;
            switch (t.Phase)
            {
                case Phase.Deal:
                    Next(lead-1);
                    lead=(t.Turn+1)%t.Seats.Count;
                    break;
                case Phase.Play:
                    int c=t.Choice(t.Seats[t.Turn]);
                    if (c<0) Do(t.Actor,Draw); else Do(t.Actor,Play,c);
                    break;
                case Phase.Ring: Stage(Phase.Catch,2.6f,t.Turn); break;
                case Phase.Catch: Next(t.Turn); break;
                case Phase.Result: Deal(); break;
                case Phase.End: Over=true; Changes++; break;
            }
        }

        public void Leave(int peer)
        {
            var s=t.Of(peer);
            if (Over || s==null || s.Gone) return;
            s.Gone=true;
            Changes++;
            if (!s.Playing || t.Phase==Phase.End || t.Phase==Phase.Result) return;
            used.AddRange(s.Cards);
            s.Cards.Clear();
            var alive=t.Seats.Where(x=>x.Live).ToList();
            if (alive.Count==1) Win(alive[0]);
            else if (t.Actor==peer) Next(t.Turn);
        }
        public void Close()
        {
            if (Over) return;
            foreach(var s in t.Seats)
            {
                people[s.Peer].Chips+=s.Bet;
                s.Bet=0;
            }
            Stage(Phase.End,0);
            Over=true;
        }
    }
}
