using System.Collections.Generic;
using System.Linq;
using Paws.Core;

namespace Paws.Games.Sample
{
    /// <summary>发牌、轮流决定、翻牌、分钱、全打完。</summary>
    public enum SamplePhase { Deal, Turns, Show, Done }

    /// <summary>一个人面前的东西。</summary>
    public sealed class SampleSeat
    {
        public int Peer;
        /// <summary>这一手的牌。没参加是 None；别人的、还没翻开的是 Poker.Hidden。</summary>
        public int Card = None; public const int None = 254;
        /// <summary>这一手推上桌多少；翻牌以后赢了多少，输了是负的。</summary>
        public int Bet, Won; public bool Folded, Gone;
        /// <summary>这一手还没放弃。</summary>
        public bool In => Card != None && !Folded;
    }

    /// <summary>桌面。裁判手里的是全的；发给每个人的，是 Write 写出来再 Read 回去的一份，别人的暗牌只剩“有一张”。</summary>
    public sealed class SampleTable : IPartyTable
    {
        public SamplePhase Phase; public int Hand, Turn = -1; public readonly List<SampleSeat> Seats = new List<SampleSeat>(); public float Left { get; set; }
        public SampleSeat Of(int peer) => Seats.FirstOrDefault(s => s.Peer == peer);
        /// <summary>轮到谁，没有就是 -1。</summary>
        public int TurnPeer => Turn >= 0 ? Seats[Turn].Peer : -1;
        public int Pot => Seats.Sum(s => s.Bet);
        public int OnTable(int peer) => Of(peer)?.Bet ?? 0;

        public void Write(WireWriter w, int viewer)
        {
            w.Byte((int)Phase).Byte(Hand).Seat(Turn).Byte(Seats.Count); bool open = Phase >= SamplePhase.Show && Seats.Count(s => s.In) > 1;   // 只剩一个人没放弃，就不用亮牌
            foreach (var s in Seats) w.Short(s.Peer).Byte(s.Card == SampleSeat.None || s.Peer == viewer || open && s.In ? s.Card : Poker.Hidden).Int(s.Bet).Int(s.Won).Bool(s.Folded).Bool(s.Gone);
        }
        public static SampleTable Read(WireReader r)
        {
            var t = new SampleTable { Phase = (SamplePhase)r.Pick((int)SamplePhase.Done), Hand = r.Byte(), Turn = r.Seat() }; int n = r.Pick(RoomState.MaxPlayers); if (t.Turn >= n) throw new WireException("没有这个人");
            for (int i = 0; i < n; i++) { var s = new SampleSeat { Peer = r.Short(), Card = r.Byte(), Bet = r.Int(), Won = r.Int(), Folded = r.Bool(), Gone = r.Bool() }; if (s.Card >= 52 && s.Card < SampleSeat.None) throw new WireException("没有这张牌"); t.Seats.Add(s); } return t;
        }
    }
}
