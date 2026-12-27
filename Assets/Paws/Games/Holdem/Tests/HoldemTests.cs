using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;
using static Paws.Games.Holdem.HoldemGame;

namespace Paws.Games.Holdem.Tests
{
    public sealed class HoldemTests
    {
        HoldemGame game;
        List<SeatPlayer> list;
        HoldemTable T => (HoldemTable)game.Table;
        void Start(params int[] stacks)
        {
            list = stacks.Select((v,i) => new SeatPlayer { Seat=i, Peer=3+i*8, Name="P", Chips=v }).ToList();
            game = new HoldemGame(list, _ => 0);
        }
        void Step() => game.Tick(T.Left+.1f);
        void Play(int act = Match, int n = 0)
        {
            Assert.True(game.Do(T.Actor, act, n), $"actor {T.Actor} action {act} target {n}");
        }
        void Finish()
        {
            for (int i=0; i<80 && T.Stage!=Phase.Show; i++)
                if (T.Stage==Phase.Act) Play(); else Step();
            Assert.AreEqual(Phase.Show,T.Stage);
        }
        static int[] Cards(string sequence) => sequence.Split(' ').Select(c =>
            "shdc".IndexOf(c[1])*13+"A23456789TJQK".IndexOf(c[0])).ToArray();
        static int Score(string sequence)
        {
            var c = Cards(sequence);
            return HandValue.Score(c[0],c[1],c.Skip(2).ToArray());
        }
        // 与显式枚举 21 种选五组合的结果交叉核对。
        /// <summary>接进来以后顶掉“还在筹备”的那一格，能开局，也只有这一份。</summary>
        [Test] public void TakesTheReservedPlaceInTheCatalog()
        {
            var g=GameCatalog.All.Single(x=>x.Id==GameCatalog.Holdem);
            Assert.IsInstanceOf<HoldemRules>(g.Rules);
            Assert.IsTrue(g.Ready);
        }
        [Test] public void SmokeDoesNotTakeATurnOrExposeCards()
        {
            Start(2000,2000,2000);
            Step();
            int actor=T.Actor, peer=T.Seats.First(s=>s.Peer!=actor).Peer, pot=T.Pot;
            float left=T.Left;
            Assert.False(game.Do(-1,Smoke));
            Assert.False(game.Do(peer,Smoke,1));
            Assert.True(game.Do(peer,Smoke));
            Assert.False(game.Do(peer,Smoke));
            Assert.True(game.Do(actor,Smoke));
            Assert.AreEqual(1, See(actor).Of(peer).Smokes);
            Assert.AreEqual(Poker.Hidden, See(actor).Of(peer).A);
            Assert.AreEqual(left,T.Left);
            Assert.AreEqual(actor,T.Actor);
            Assert.AreEqual(pot,T.Pot);
            game.Tick(SmokeSeconds);
            Assert.True(game.Do(peer,Smoke));
            Play();
            game.Leave(peer);
            game.Tick(SmokeSeconds);
            Assert.False(game.Do(peer,Smoke));
        }

        [Test] public void SevenCardsMatchBestFive()
        {
            var rng = new System.Random(101);
            int[] cards = Enumerable.Range(0,52).ToArray();
            for (int hand=0; hand<5000; hand++)
            {
                for (int i=0; i<7; i++)
                {
                    int j=rng.Next(i,52);
                    (cards[i],cards[j])=(cards[j],cards[i]);
                }
                int best = 0;
                for (int a=0; a<6; a++)
                    for (int b=a+1; b<7; b++)
                    {
                        var five = cards.Take(7).Where((_,i)=>i!=a && i!=b).ToArray();
                        best = System.Math.Max(best,HandValue.Score(five[0],five[1],five.Skip(2).ToArray()));
                    }
                Assert.AreEqual(best, HandValue.Score(cards[0],cards[1],cards.Skip(2).Take(5).ToArray()));
            }
        }

        [Test] public void AllRanksInOrder()
        {
            string[] hands = {
                "As Qh 8h 7d 3c 2s Js", "As Ah 8h 7d 3c 2s Js", "As Ah Jh Jd 3c 2s Ks",
                "As Ah Ad 7d 3c 2s Js", "As 2h 3h 4d 5c 2s Js", "As Qs 8s 7d 3c 2s Js",
                "As Ah Ad Ks Kh Kc Js", "As Ah Ad Ac Kh Kc Js", "As 2s 3s 4s 5s 2h Js"
            };
            for (int i=0; i<hands.Length;i++) Assert.AreEqual(i,HandValue.Kind(Score(hands[i])));
            Assert.Greater(Score("As Ks Qs Js Ts 9s 8s"),Score(hands[8]));
            Assert.Greater(Score("2s 3s 4d 5h 6h 6s 7c"),Score(hands[4]));
            Assert.Greater(Score(hands[6]),Score("As Ah Ad Qs Qh Qc Js"));
            Assert.Greater(Score("As Ah Kh Kc Qh Qc Js"),Score("As Ah Kh Kc Jh Jc Ts"));
            Assert.Greater(Score("As Ah Kh Qc Jh 7c 3s"),Score("Ac Ad Kc Qd Th 7c 3s"));
            Assert.AreEqual(Score("As Ah Ks Qs Js Ts 9s"),Score("As 2c Ks Qs Js Ts 3d"));
        }

        [Test] public void BlindsOptionAndRotation()
        {
            Start(500,500,500); Step();
            Assert.AreEqual(3,T.Actor);
            Play(); Play();
            Assert.AreEqual(19,T.Actor);
            Assert.AreEqual(0,T.Call(T.Of(19)));
            Play(RaiseTo,250);
            Assert.AreEqual(400,T.Minimum);
            Play(Fold); Play(Fold);
            Assert.AreEqual(700,list[2].Chips);
            Step();
            Assert.AreEqual(1,T.Button);
            Assert.AreEqual(2,T.Small);
            Assert.AreEqual(0,T.Big);
        }

        [Test] public void HeadsUpAndTimeout()
        {
            Start(500,0,500); Step();
            Assert.False(T.Of(11).Dealt);
            Assert.AreEqual(3,T.Actor);
            Assert.AreEqual(50,T.Of(3).Bet);
            Assert.AreEqual(15,T.Left);
            Play(); Step();
            Assert.AreEqual(Phase.Reveal,T.Stage);
            Step();
            Assert.AreEqual(19,T.Actor);
            Step();
            Assert.False(T.Of(19).Fold);
            Assert.AreEqual(3,T.Actor);
            Finish(); Step(); Step();
            Assert.AreEqual(19,T.Actor);
            Step();
            Assert.True(T.Of(19).Fold);
            Assert.AreEqual(Phase.Show,T.Stage);
        }

        [Test] public void IncompleteRaiseAndCumulativeReopening()
        {
            Start(1000,150,1000,1000); Step();
            Play(); Play(); Play(RaiseTo,150); Play();
            Assert.False(game.Do(T.Actor,RaiseTo,250));
            Assert.False(game.Do(T.Actor,Match,-1));
            Assert.AreEqual(150,T.Price); Play(); Play();
            Start(1000,150,200,1000); Step();
            Play(); Play(); Play(RaiseTo,150); Play(RaiseTo,200);
            Assert.True(T.CanRaise(T.Of(T.Actor)));
            Assert.False(game.Do(T.Actor,RaiseTo,299));
            Play(RaiseTo,300);
        }

        [Test] public void MultipleAllInsAndUnmatchedExcess()
        {
            Start(100,300,700,1200); Step();
            Play(RaiseTo,1200); Play(); Play(); Play();
            SetCards("As Ah Ks Kh Qs Qh Js Jh","2s 4h 6d 8c 9s");
            CollectionAssert.AreEqual(new[]{400,600,800,500},list.Select(p => p.Chips));
            CollectionAssert.AreEqual(new[]{300,300,100,-700},T.Seats.Select(p=>p.Net));
        }

        void SetCards(string holes,string board)
        {
            int[] cards = Cards(holes);
            for (int i=0;i<T.Seats.Count;i++) {T.Seats[i].A=cards[2*i]; T.Seats[i].B=cards[2*i+1];}
            T.Board.Clear(); T.Board.AddRange(Cards(board));
            Finish();
        }

        [Test] public void BoardPlaysAndOddChipStartsLeftOfButton()
        {
            Start(500,500,500); Step();
            Play(RaiseTo,201); Play(); Play(); Step();
            Play(); Play(RaiseTo,100); Play(); Play(Fold);
            SetCards("2h 3d Ah Ad 5h 6d","Ts Js Qs Ks As");
            Assert.AreEqual(1500,list.Sum(p => p.Chips));
            CollectionAssert.AreEqual(new[]{600,299,601},list.Select(p=>p.Chips));
        }

        [Test] public void ShortBlindsZeroStackAndClose()
        {
            Start(30,8,0); Step(); Finish();
            Assert.AreEqual(38,list.Sum(x=>x.Chips));
            Start(0,200); Step();
            Assert.True(game.Over);
            Start(10,300,400); Step(); Play(); game.Close();
            CollectionAssert.AreEqual(new[]{10,300,400},list.Select(p=>p.Chips));
            Assert.AreEqual(0,T.Pot);
        }

        [Test] public void FoldedContributionsDoNotSplitOddChipsTwice()
        {
            Start(500,500,500,500,500); Step();
            Play(RaiseTo,201); Play(); Play(); Play(); Play();
            Step(); Play(RaiseTo,101); Play(); Play(); Play(); Play(Fold);
            Step(); Play(); Play(); Play(RaiseTo,100); Play(); Play(Fold); Play(Fold);
            SetCards("2h 3d Ah Ad 5h 6d 2d 3h 8h 9h","Ts Js Qs Ks As");
            CollectionAssert.AreEqual(new[]{299,198,198,903,902},list.Select(p => p.Chips));
        }

        [Test] public void UncalledRaiseIsNotPartOfThePot()
        {
            Start(1000,250); Step();
            Play(RaiseTo,1000); Play();
            Assert.AreEqual(500,T.Pot);
            Assert.AreEqual(750,list[0].Chips);
            Finish();
            Assert.AreEqual(1250,list.Sum(x=>x.Chips));
        }

        [Test] public void DepartureLeavesChipsAndDoesNotResetClock()
        {
            Start(300,300,300); Step();
            game.Tick(4);
            game.Leave(11);
            Assert.AreEqual(11,T.Left);
            Assert.AreEqual(50,T.OnTable(11));
            game.Leave(3);
            Assert.AreEqual(350,list[2].Chips);
            Assert.AreEqual(Phase.Show,T.Stage);
            Step(); Step(); Assert.True(game.Over);
        }

        [Test] public void AllInStressTest()
        {
            for (int seed=0; seed<200; seed++)
            {
                var dice = new System.Random(seed);
                var players=Enumerable.Range(0,2+seed%5).Select(i=>new SeatPlayer { Peer=i, Chips=dice.Next(1,4001) }).ToList();
                game = new HoldemGame(players,dice.Next);
                int total = T.Seats.Sum(s=>s.Stack+s.Total);
                for (int step=0;step<500 && !game.Over; step++)
                {
                    if (T.Stage!=Phase.Act) Step();
                    else
                    {
                        var p=T.Of(T.Actor);
                        int choice=dice.Next(10);
                        if (choice==0) game.Leave(p.Peer);
                        else if (choice<3) Play(Fold);
                        else if (choice<6 && T.CanRaise(p)) Play(RaiseTo,choice==3?p.Max:System.Math.Min(p.Max,T.Minimum));
                        else Play();
                    }
                    Assert.AreEqual(total,T.Seats.Sum(s=>s.Stack+s.Total));
                    Assert.True(T.Seats.All(s=>s.Stack>=0 && s.Total>=s.Bet && s.Bet>=0));
                }
                Assert.True(game.Over);
                Assert.AreEqual(0,T.Pot);
            }
        }

        [Test] public void NoCallerNoReveal()
        {
            Start(300,300,300); Step(); Play(Fold); Play(Fold);
            Assert.AreEqual(0,T.Board.Count);
            Assert.AreEqual(Poker.Hidden,See(3).Of(19).A);
            Assert.AreEqual(350,list[2].Chips);
        }

        byte[] Bytes(int peer) { var w=new WireWriter(); T.Write(w,peer); return w.ToArray(); }
        HoldemTable See(int peer) => HoldemTable.Read(new WireReader(Bytes(peer)));

        [Test] public void EverySeatAndStreetHidesBothCardsAndUndealtBoard()
        {
            Start(5000,5000,5000,5000,5000,0);
            var streets = new HashSet<int>();
            var stages = new HashSet<Phase>();
            for (int step=0;step<300 && !game.Over;step++)
            {
                stages.Add(T.Stage); streets.Add(T.Board.Count);
                foreach (int viewer in list.Select(p=>p.Peer).Append(999))
                {
                    var copy = See(viewer);
                    CollectionAssert.AreEqual(T.Board,copy.Board);
                    Assert.AreEqual(20+T.Board.Count+25*T.Seats.Count,Bytes(viewer).Length);
                    foreach (var s in T.Seats)
                    {
                        bool visible=s.Dealt && (s.Peer==viewer || T.Stage==Phase.Show && s.Live);
                        var other=copy.Of(s.Peer);
                        Assert.AreEqual(visible?s.A:Poker.Hidden,other.A);
                        Assert.AreEqual(visible?s.B:Poker.Hidden,other.B);
                        if (visible) continue;
                        var before=Bytes(viewer);
                        int a=s.A,b=s.B; s.A=37;s.B=45;
                        CollectionAssert.AreEqual(before,Bytes(viewer));
                        s.A=a;s.B=b;
                    }
                }
                if (T.Stage==Phase.Act) Play(T.Actor==3?Fold:Match); else Step();
            }
            Assert.True(game.Over);
            Assert.AreEqual(5,T.Hand);
            CollectionAssert.AreEquivalent(new[]{0,3,4,5},streets);
            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(Phase)),stages);
        }
    }
}
