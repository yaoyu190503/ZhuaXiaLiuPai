using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;
using static Paws.Games.Lastbell.LastbellGame;

namespace Paws.Games.Lastbell.Tests
{
    public sealed class LastbellTests
    {
        List<SeatPlayer> list;
        LastbellGame g;
        LastbellTable T => (LastbellTable)g.Table;
        void Start(params int[] chips)
        {
            list=chips.Select((n,i)=>new SeatPlayer { Peer=4+i*3, Seat=i, Chips=n, Name="P"+i }).ToList();
            g=new LastbellGame(list,_=>0);
        }
        void Step() => g.Tick(T.Left+.01f);
        void Set(params int[] cards)
        {
            Step();
            T.Top=1;
            var hand=T.Of(T.Actor).Cards;
            hand.Clear();
            hand.AddRange(cards);
        }
        /// <summary>38 种牌面各有自己的一格，谁也不占牌背那一格；规则真的把这副牌交了出去。</summary>
        [Test] public void EveryCardHasItsOwnPicture()
        {
            var sheet=LastbellRules.Sheet;
            var cells=Enumerable.Range(0,38).Select(sheet.Cell).ToList();
            Assert.AreEqual(38,cells.Distinct().Count());
            Assert.True(cells.All(c=>c>=0 && c<sheet.Columns*sheet.Rows && c!=sheet.Back));
            Assert.AreEqual(sheet.Back,sheet.Cell(Poker.Hidden));
            Assert.AreSame(sheet,new LastbellRules().Cards);
        }
        static byte[] Bytes(LastbellTable t,int peer)
        {
            var w=new WireWriter();
            t.Write(w,peer);
            return w.ToArray();
        }
        [Test] public void PackAndFirstCard()
        {
            Assert.AreEqual(LastbellTable.DeckSize,Enumerable.Range(0,LastbellTable.Faces).Sum(LastbellTable.Copies));
            for(int i=0;i<80;i++)
            {
                Start(900,900,900);
                g=new LastbellGame(list,new System.Random(i).Next);
                Assert.AreEqual(Trick.Number,LastbellTable.Type(T.Top));
            }
        }
        [TestCase(5)] [TestCase(6)] [TestCase(7)]
        public void DuelGetsAnotherTurn(int card)
        {
            Start(500,500);
            Set(card,1,2);
            Assert.True(g.Do(4,Play,card));
            Assert.AreEqual(4,T.Actor);
            Assert.AreEqual(card==7 ? 9 : 7,T.Of(7).Cards.Count);
            Assert.AreEqual(card==5 ? -1 : 1,T.Direction);
        }
        [Test] public void ReverseTwiceBySymbolAndSkipInReverseOrder()
        {
            Start(500,500,500,500);
            Set(5,1,2);
            Assert.True(g.Do(4,Play,5));
            Assert.AreEqual(13,T.Actor);
            Assert.False(T.Fits(15));
            T.Of(13).Cards.Add(14);
            Assert.True(g.Do(13,Play,14));
            Assert.AreEqual(4,T.Actor);
            T.Of(4).Cards.AddRange(new[]{5,6});
            Assert.True(g.Do(4,Play,5));
            T.Of(13).Cards.Add(6);
            Assert.True(g.Do(13,Play,6));
            Assert.AreEqual(7,T.Actor);
            Assert.AreEqual(-1,T.Direction);
        }
        [Test] public void TwoAppliedOnceThroughMissedBell()
        {
            Start(500,500,500);
            Set(7,2);
            Assert.True(g.Do(4,Play,7));
            Assert.AreEqual(9,T.Of(7).Cards.Count);
            Assert.AreEqual(Phase.Ring,T.Phase);
            Step();
            Assert.True(g.Do(7,Catch));
            Assert.AreEqual(10,T.Actor);
            Assert.AreEqual(9,T.Of(7).Cards.Count);
            Assert.AreEqual(3,T.Of(4).Cards.Count);
        }
        [Test] public void SkippedPlayerLeavesDuringBell()
        {
            Start(500,500,500,500);
            Set(6,2);
            Assert.True(g.Do(4,Play,6));
            g.Leave(7);
            Assert.True(g.Do(4,Ring));
            Assert.AreEqual(10,T.Actor);
        }
        [Test] public void ServiceExcludesDealerAndSpectators()
        {
            Start(500,500,0,500,500);
            Set(8,3,4);
            Assert.True(g.Do(4,Play,8));
            CollectionAssert.AreEqual(new[]{2,8,0,8,8},T.Seats.Select(s=>s.Cards.Count));
            Assert.AreEqual(7,T.Actor);
        }
        [Test] public void WildNeedsOneOfFourColoursAndRejectsPackingNormalCards()
        {
            Start(500,500,500);
            Set(36,1,2);
            Assert.False(g.Do(4,Play,36));
            Assert.False(g.Do(4,Play,LastbellTable.Paint(36,4)));
            Assert.False(g.Do(4,Play,LastbellTable.Paint(1,2)));
            Assert.False(g.Do(4,Play,int.MaxValue));
            Assert.True(g.Do(4,Play,LastbellTable.Paint(36,2)));
            Assert.AreEqual(2,T.Active);
            Assert.True(T.Fits(18));
            Assert.False(T.Fits(0));
            Assert.True(T.Fits(37));
            Assert.AreEqual(7,T.Actor);
        }
        [TestCase(2)] [TestCase(3)] [TestCase(6)]
        public void RushSharesFourInOrderAndDoesNotSkip(int count)
        {
            Start(Enumerable.Repeat(500,count).ToArray());
            Set(37,1,2);
            T.Direction=-1;
            Assert.True(g.Do(4,Play,LastbellTable.Paint(37,3)));
            Assert.AreEqual(3,T.Active);
            Assert.AreEqual(count-1,T.Turn);
            Assert.AreEqual(count==2 ? 11 : 9,T.Seats[count-1].Cards.Count);
            if(count>2) Assert.AreEqual(9,T.Seats[count-2].Cards.Count);
            Assert.AreEqual(7*(count-1)+4,T.Seats.Skip(1).Sum(s=>s.Cards.Count));
        }
        [Test] public void SevenCardsAndNoPhantomChips()
        {
            Start(1100,200,50,0);
            Assert.AreEqual(450,T.Pot);
            CollectionAssert.AreEqual(new[]{7,7,7,0},T.Seats.Select(s=>s.Cards.Count));
            Assert.AreEqual(900,list[0].Chips);
            Assert.False(g.Do(4,Play,0));
            Assert.False(g.Do(13,Ring));
            Assert.AreEqual(0,T.OnTable(13));
            g.Close();
            CollectionAssert.AreEqual(new[]{1100,200,50,0},list.Select(s=>s.Chips));
            Assert.Zero(T.Pot);
        }
        [Test] public void PlayByNumberOrColourOnly()
        {
            Start(500,500);
            Set(4,10,9);
            Assert.True(T.Fits(4));
            Assert.True(T.Fits(10));
            Assert.False(T.Fits(9));
            Assert.False(g.Do(4,Draw));
            Assert.False(g.Do(4,Play,9));
            Assert.False(g.Do(4,Play,19));
            Assert.False(g.Do(7,Play,4));
            Assert.True(g.Do(4,Play,10));
            Assert.AreEqual(10,T.Top);
            Assert.AreEqual(7,T.Actor);
        }
        [Test] public void DrawOneAndPass()
        {
            Start(500,500);
            Set(9,11);
            Assert.True(g.Do(4,Draw));
            Assert.AreEqual(3,T.Of(4).Cards.Count);
            Assert.AreEqual(7,T.Actor);
            Assert.False(g.Do(4,Draw));
        }
        [Test] public void TimeoutPlaysOrDraws()
        {
            Start(500,500);
            Set(9,11);
            Step();
            Assert.AreEqual(3,T.Of(4).Cards.Count);
            T.Of(7).Cards.Clear();
            T.Of(7).Cards.AddRange(new[]{2,3,7});
            Step();
            Assert.AreEqual(2,T.Of(7).Cards.Count);
        }
        [Test] public void RingAndSmokeAreIndependent()
        {
            Start(500,500);
            Set(5,2);
            Assert.True(g.Do(4,Play,2));
            Assert.AreEqual(Phase.Ring,T.Phase);
            var left=T.Left;
            Assert.True(g.Do(7,Smoke));
            Assert.False(g.Do(7,Smoke));
            Assert.AreEqual(left,T.Left);
            Assert.False(g.Do(7,Catch));
            Assert.False(g.Do(7,Ring));
            Assert.True(g.Do(4,Ring));
            Assert.False(g.Do(7,Catch));
            Assert.AreEqual(7,T.Actor);
            Assert.AreEqual(1,T.Of(4).Cards.Count);
            Assert.AreEqual(400,T.Pot);
            g.Tick(SmokeSeconds);
            Assert.True(g.Do(7,Smoke));
        }
        [Test] public void OnlyOneCatchAndTwoPenaltyCards()
        {
            Start(500,500,500,0);
            Set(5,2);
            Assert.True(g.Do(4,Play,2));
            Step();
            Assert.AreEqual(Phase.Catch,T.Phase);
            Assert.False(g.Do(4,Ring));
            Assert.False(g.Do(4,Catch));
            Assert.False(g.Do(13,Catch));
            Assert.True(g.Do(10,Catch));
            Assert.False(g.Do(7,Catch));
            Assert.AreEqual(3,T.Of(4).Cards.Count);
            Assert.AreEqual(7,T.Actor);
        }
        [Test] public void UnnoticedMissIsSafe()
        {
            Start(500,500);
            Set(5,2);
            g.Do(4,Play,2);
            Step();
            Step();
            Assert.AreEqual(7,T.Actor);
            Assert.AreEqual(1,T.Of(4).Cards.Count);
            Assert.False(g.Do(7,Catch));
        }
        [Test] public void ShortStackPaysOnlyWhatItHas()
        {
            Start(1000,27,800,0);
            Set(1);
            Assert.True(g.Do(4,Play,1));
            CollectionAssert.AreEqual(new[]{1227,0,600,0},list.Select(p=>p.Chips));
            Assert.AreEqual(227,T.Of(4).Net);
            Assert.AreEqual(-27,T.Of(7).Net);
            Step();
            Assert.False(T.Of(7).Live);
            Assert.AreEqual(2,T.Round);
            g.Close();
            CollectionAssert.AreEqual(new[]{1227,0,600,0},list.Select(p=>p.Chips));
        }
        [Test] public void LeavingDoesNotBlockTheBell()
        {
            Start(500,500,500);
            Set(3,2);
            g.Do(4,Play,2);
            g.Leave(4);
            Assert.AreEqual(7,T.Actor);
            Assert.False(g.Do(4,Smoke));
            Assert.AreEqual(600,T.Pot);
            g.Leave(10);
            Assert.AreEqual(900,list[1].Chips);
            Step(); Step();
            Assert.True(g.Over);
        }
        [Test] public void ThreeRoundsAllPhasesEveryViewerOnlyOwnHand()
        {
            var phases=new HashSet<Phase>();
            var rules=new LastbellRules();
            for(int i=1;i<=12;i++)
            {
                var players=Enumerable.Range(0,2+i%5).Select(n=>new SeatPlayer { Peer=n+7, Seat=n, Chips=2000 }).ToList();
                g=new LastbellGame(players,new System.Random(i).Next);
                for(int k=0;k<2000 && !g.Over;k++)
                {
                    phases.Add(T.Phase);
                    Assert.AreEqual(players.Count*2000,players.Sum(p=>p.Chips)+T.Pot);
                    foreach(var viewer in players.Select(p=>p.Peer).Append(999))
                    {
                        byte[] bytes=Bytes(T,viewer);
                        Assert.AreEqual(13+11*players.Count+T.Seats.Sum(s=>s.Cards.Count),bytes.Length);
                        var copy=LastbellTable.Read(new WireReader(bytes));
                        Assert.AreEqual(T.Direction,copy.Direction);
                        Assert.AreEqual(T.Active,copy.Active);
                        Assert.AreEqual(T.Bypass,copy.Bypass);
                        foreach(var p in T.Seats)
                        {
                            var visible=copy.Of(p.Peer).Cards;
                            Assert.AreEqual(p.Cards.Count,visible.Count);
                            if (viewer==p.Peer) CollectionAssert.AreEqual(p.Cards,visible);
                            else Assert.True(visible.All(c=>c==Poker.Hidden));
                        }
                    }
                    var move=rules.Think(T,T.Actor);
                    if (move.HasValue) Assert.True(g.Do(T.Actor,move.Value.Act,move.Value.N));
                    else Step();
                }
                Assert.True(g.Over);
                Assert.AreEqual(3,T.Round);
                Assert.AreEqual(0,T.Pot);
            }
            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(Phase)),phases);
        }
    }
}
