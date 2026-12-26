using System;
using System.Collections.Generic;
using System.Linq;
using Paws.Core;

namespace Paws.Games.Sample
{
    /// <summary>裁判：三手牌，每手先各放 100，发一张暗牌，轮流决定跟不跟，最后比大小。</summary>
    public sealed class SampleGame : IPartyGame
    {
        // ---- 可调：打几手、每次放多少；发牌、每人想、看结果各多少秒 ----
        public const int Hands = 3, Stake = 100; public const float DealSeconds = 1.6f, TurnSeconds = 15, ShowSeconds = 4.5f, LastSeconds = 3f;
        public const int Stay = 1, Fold = 2;

        readonly SampleTable t = new SampleTable(); readonly IReadOnlyList<SeatPlayer> people; readonly Func<int, int> below;
        public IPartyTable Table => t; public int Changes { get; private set; } public bool Over { get; private set; } public event Action<string, string> Said;

        public SampleGame(IReadOnlyList<SeatPlayer> people, Func<int, int> below) { this.people = people; this.below = below; foreach (var p in people) t.Seats.Add(new SampleSeat { Peer = p.Peer }); Deal(); }
        SeatPlayer Who(SampleSeat s) => people.First(p => p.Peer == s.Peer);
        /// <summary>从手边推 n 个上桌，不够就有多少推多少。</summary>
        void Push(SampleSeat s, int n) { var p = Who(s); n = Math.Min(n, p.Chips); p.Chips -= n; s.Bet += n; }
        void Go(SamplePhase phase, float seconds) { t.Phase = phase; t.Left = seconds; Changes++; }

        void Deal()
        {
            foreach (var s in t.Seats) { s.Card = SampleSeat.None; s.Won = 0; s.Folded = false; } t.Turn = -1; var play = t.Seats.Where(s => !s.Gone && Who(s).Chips > 0).ToList(); if (t.Hand == Hands || play.Count < 2) { Go(SamplePhase.Done, LastSeconds); return; }
            t.Hand++; var deck = Enumerable.Range(0, 52).ToList(); foreach (var s in play) { int i = below(deck.Count); s.Card = deck[i]; deck.RemoveAt(i); Push(s, Stake); } Go(SamplePhase.Deal, DealSeconds);
        }
        /// <summary>轮到下一个还没放弃的。转了一圈，或者只剩一个人，就翻牌。</summary>
        void Next()
        {
            int i = t.Turn + 1; while (i < t.Seats.Count && !t.Seats[i].In) i++; if (i >= t.Seats.Count || t.Seats.Count(s => s.In) < 2) { Pay(); return; } t.Turn = i; Go(SamplePhase.Turns, TurnSeconds);
        }
        /// <summary>A 最大，2 最小。</summary>
        public static int Worth(int card) => Poker.Rank(card) == 0 ? 13 : Poker.Rank(card);
        void Pay()
        {
            t.Turn = -1; var left = t.Seats.Where(s => s.In).ToList(); int pot = t.Pot; foreach (var s in t.Seats) { s.Won = -s.Bet; s.Bet = 0; } if (left.Count > 0)
            {
                int best = left.Max(s => Worth(s.Card)); var win = left.Where(s => Worth(s.Card) == best).ToList(); for (int i = 0; i < win.Count; i++) { int n = pot / win.Count + (i < pot % win.Count ? 1 : 0); win[i].Won += n; Who(win[i]).Chips += n; } if (win.Count == 1) Said?.Invoke(/*zh*/"{0} 赢了这一手", Who(win[0]).Name);
            }
            Go(SamplePhase.Show, ShowSeconds);
        }

        public bool Do(int peer, int act, int n = 0)
        {
            if (t.Phase != SamplePhase.Turns || t.TurnPeer != peer || act != Stay && act != Fold) return false; var s = t.Of(peer); if (act == Fold) s.Folded = true; else Push(s, Stake); Next(); return true;
        }
        public void Leave(int peer)
        {   // 走了就算放弃，押下去的留在桌上
            var s = t.Of(peer); if (s == null || s.Gone) return; bool turn = t.TurnPeer == peer; s.Gone = true; Changes++; if (t.Phase >= SamplePhase.Show) return; s.Folded = true; if (turn) Next(); else if (t.Seats.Count(x => x.In) < 2) Pay();
        }
        public void Close() { if (Over) return; foreach (var s in t.Seats) { Who(s).Chips += s.Bet; s.Bet = 0; } t.Turn = -1; Go(SamplePhase.Done, 0); Over = true; }
        public void Tick(float dt)
        {
            if (Over || (t.Left -= dt) > 0) return; t.Left = 0; switch (t.Phase) { case SamplePhase.Deal: Next(); break; case SamplePhase.Turns: Do(t.TurnPeer, Fold); break; case SamplePhase.Show: Deal(); break; default: Over = true; Changes++; break; }
        }
    }
}
