using System;
using System.Collections.Generic;
using System.Linq;
using Paws.Core;

namespace Paws.Games.Holdem
{
    public sealed class HoldemGame : IPartyGame
    {
        public const int Hands = 5, SB = 50, BB = 100;
        public const int Match = 1, Fold = 2, RaiseTo = 3, Smoke = 4;
        public const float SmokeSeconds = 3.4f;
        public const float Seconds = 15f;
        readonly HoldemTable t = new HoldemTable();
        readonly Dictionary<int, SeatPlayer> people;
        readonly Func<int, int> below;
        readonly List<int> deck = new List<int>();
        public IPartyTable Table => t;
        public int Changes { get; private set; }
        public bool Over { get; private set; }
        public event Action<string, string> Said;

        public HoldemGame(IReadOnlyList<SeatPlayer> list, Func<int, int> below)
        {
            this.below = below;
            people = list.ToDictionary(x => x.Peer);
            foreach (var p in list) t.Seats.Add(new Player { Peer = p.Peer, Stack = p.Chips });
            Deal();
        }

        void Go(Phase stage, float delay, int turn = -1)
        {
            t.Stage = stage;
            t.Turn = turn;
            t.Left = delay;
            Changes++;
        }

        int Next(int after, Func<Player, bool> test)
        {
            for (int n = 1; n <= t.Seats.Count; n++)
            {
                int i = (after + n) % t.Seats.Count;
                if (test(t.Seats[i])) return i;
            }
            return -1;
        }

        int Draw()
        {
            int i = below(deck.Count), c = deck[i];
            deck.RemoveAt(i);
            return c;
        }

        void Pay(Player p, int amount)
        {
            p.Stack -= amount;
            people[p.Peer].Chips = p.Stack;
            p.Total += amount;
            p.Bet += amount;
        }

        void Deal()
        {
            var ready = t.Seats.Where(s => !s.Gone && s.Stack > 0).ToList();
            if (t.Hand >= Hands || ready.Count < 2) { Go(Phase.End, 1.5f); return; }
            t.Hand++;
            t.Paid = 0;
            t.Board.Clear();
            deck.Clear();
            deck.AddRange(Enumerable.Range(0, 52));
            foreach (var s in t.Seats)
            {
                s.Dealt = ready.Contains(s);
                s.Acted = s.Fold = false;
                s.Net = 0;
                s.A = s.B = Poker.Hidden;
            }
            int After(int i) => Next(i, p => p.Dealt);
            if (t.Hand == 1) t.Button = t.Seats.IndexOf(ready[below(ready.Count)]);
            else if (ready.Count == 2) t.Button = After(After(t.Big));
            else t.Button = After(t.Button);
            t.Small = ready.Count == 2 ? t.Button : After(t.Button);
            t.Big = After(t.Small);
            int seat = t.Button;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < ready.Count; i++)
                {
                    seat = After(seat);
                    if (pass == 0) t.Seats[seat].A = Draw();
                    else t.Seats[seat].B = Draw();
                }
            Pay(t.Seats[t.Small], Math.Min(SB, t.Seats[t.Small].Stack));
            Pay(t.Seats[t.Big], Math.Min(BB, t.Seats[t.Big].Stack));
            t.Price = t.Increment = BB;
            Go(Phase.Deal, 1.6f);
        }

        public bool Do(int peer, int act, int n = 0)
        {
            if (act == Smoke)
            {
                var who = t.Of(peer);
                if (n != 0 || Over || t.Stage == Phase.End || who == null || who.Gone || who.SmokeWait > 0) return false;
                who.SmokeWait = SmokeSeconds;
                who.Smokes = (who.Smokes + 1) & 255;
                Changes++;
                return true;
            }
            if (t.Stage != Phase.Act || t.Actor != peer || act != RaiseTo && n != 0) return false;
            var p = t.Seats[t.Turn];
            switch (act)
            {
                case Match:
                    Pay(p, t.Call(p));
                    break;
                case Fold:
                    p.Fold = true;
                    break;
                case RaiseTo:
                    if (!t.CanRaise(p) || n <= t.Price || n > p.Max || n < t.Minimum && n != p.Max) return false;
                    t.Increment = Math.Max(t.Increment, n - t.Price);
                    t.Price = n;
                    Pay(p, n - p.Bet);
                    break;
                default: return false;
            }
            p.Acted = true;
            Advance(t.Turn);
            return true;
        }

        void Advance(int after)
        {
            if (t.Seats.Count(s => s.Live) <= 1) { Settle(); return; }
            bool solo = t.Seats.Count(s => s.Able) < 2;
            if (solo) t.Price = t.Seats.Max(s => s.Bet);
            int i = Next(after, s => s.Able && (s.Bet < t.Price || !solo && !s.Acted));
            if (i >= 0) { Go(Phase.Act, Seconds, i); return; }

            if (t.Board.Count == 5) { Settle(); return; }
            ReturnExcess();
            // 只有到翻牌的这一刻才从裁判的牌堆取牌。
            Draw();
            int add = t.Board.Count == 0 ? 3 : 1;
            for (int k = 0; k < add; k++) t.Board.Add(Draw());
            foreach (var s in t.Seats) { s.Bet = 0; s.Acted = false; }
            t.Price = 0;
            t.Increment = BB;
            Go(Phase.Reveal, solo ? 1.65f : 1.05f);
        }

        // 没人跟到的部分原路退回。中途离开视作弃牌，已付的不退。
        void ReturnExcess()
        {
            var leader = t.Seats.OrderByDescending(s => s.Bet).First();
            if (!leader.Live) return;
            int extra = leader.Bet - t.Seats.Where(s => s != leader).Max(s => s.Bet);
            if (extra > 0) Pay(leader, -extra);
        }

        // 按投入的分界点逐层分池。弃牌只出钱，不参与比牌。
        // 某一层的人全部离桌时，死钱并回下方最近的有效池。
        void Settle()
        {
            var live = t.Seats.Where(x => x.Live).ToList();
            if (live.Count == 0) { Close(); return; }
            ReturnExcess();
            var scores = live.ToDictionary(s => s, s => live.Count == 1 ? 0 : HandValue.Score(s.A, s.B, t.Board));
            var won = t.Seats.ToDictionary(s => s, s => 0);
            t.Paid = t.Pot;
            int last = 0;
            // 只有仍有资格比牌的人才能分出边池，不能因弃牌者投入不同而多分几次零头。
            int highest = live.Max(x => x.Total);
            foreach (int cap in live.Select(x => x.Total).Distinct().OrderBy(x => x))
            {
                int amount = t.Seats.Sum(x => Math.Max(0, (cap == highest ? x.Total : Math.Min(x.Total, cap)) - last));
                last = cap;
                var eligible = live.Where(x => x.Total >= cap).ToList();
                int best = eligible.Max(x => scores[x]);
                var winners = eligible.Where(x => scores[x] == best)
                    .OrderBy(x => (t.Seats.IndexOf(x) - t.Button + t.Seats.Count - 1) % t.Seats.Count).ToList();
                for (int k = 0; k < winners.Count; k++)
                    won[winners[k]] += amount / winners.Count + (k < amount % winners.Count ? 1 : 0);
            }
            foreach (var s in t.Seats)
            {
                s.Net = won[s] - s.Total;
                s.Stack += won[s];
                people[s.Peer].Chips = s.Stack;
                s.Bet = s.Total = 0;
            }
            Go(Phase.Show, live.Count == 1 ? 3.2f : 6f);
            var profits = live.Where(s => s.Net > 0).ToList();
            if (profits.Count == 1) Said?.Invoke(/*zh*/"{0} 赢下底池", people[profits[0].Peer].Name);
        }

        public void Tick(float dt)
        {
            foreach (var s in t.Seats) if (s.SmokeWait > 0) s.SmokeWait -= dt;
            if (Over || (t.Left -= dt) > 0) return;
            switch (t.Stage)
            {
                case Phase.Deal: Advance(t.Big); break;
                case Phase.Reveal: Advance(t.Button); break;
                case Phase.Act: Do(t.Actor, t.Call(t.Seats[t.Turn]) == 0 ? Match : Fold); break;
                case Phase.Show: Deal(); break;
                case Phase.End: t.Left = 0; Over = true; Changes++; break;
            }
        }

        public void Leave(int peer)
        {
            var s = t.Of(peer);
            if (s == null || s.Gone || Over) return;
            s.Gone = true;
            Changes++;
            if (!s.Live || t.Stage >= Phase.Show) return;
            s.Fold = true;
            if (t.Seats.Count(x => x.Live) <= 1) { Settle(); return; }
            if (t.Stage != Phase.Act) return;
            if (t.Actor == peer) Advance(t.Turn);
            else if (t.Seats.Count(x => x.Able) == 1)
            {
                t.Price = t.Seats.Max(x => x.Bet);
                if (t.Call(t.Seats[t.Turn]) == 0) Advance(t.Turn);
            }
        }

        public void Close()
        {
            if (Over) return;
            foreach (var s in t.Seats)
            {
                s.Stack += s.Total;
                people[s.Peer].Chips = s.Stack;
                s.Bet = s.Total = 0;
            }
            Go(Phase.End, 0);
            Over = true;
        }
    }
}
