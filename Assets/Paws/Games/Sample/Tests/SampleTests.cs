using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Games.Sample.Tests
{
    /// <summary>只查这个游戏自己的规矩。筹码守恒、有人走了、联机读写这些通用的，插口的测试会对每个小游戏都查一遍，不用再写。</summary>
    public class SampleTests
    {
        static List<SeatPlayer> People(int n) => Enumerable.Range(0, n).Select(i => new SeatPlayer { Seat = i, Peer = i * 7 + 1, Name = "P" + i }).ToList();
        /// <summary>按次序发这几张：below 给的是“剩下的牌里第几张”。</summary>
        static SampleGame Deal(List<SeatPlayer> p, params int[] cards)
        {
            var deck = Enumerable.Range(0, 52).ToList(); var q = new Queue<int>(); foreach (int c in cards) { q.Enqueue(deck.IndexOf(c)); deck.Remove(c); } return new SampleGame(p, n => q.Count > 0 ? q.Dequeue() : 0);
        }
        static void Run(SampleGame g, float s) { for (float t = 0; t < s; t += .05f) g.Tick(.05f); }
        static SampleTable T(SampleGame g) => (SampleTable)g.Table;

        [Test] public void HighCard_TakesThePot()
        {
            var p = People(3); var g = Deal(p, 5, 0, 12); Assert.AreEqual(300, T(g).Pot); Run(g, SampleGame.DealSeconds + .1f); foreach (var x in p) Assert.IsTrue(g.Do(x.Peer, SampleGame.Stay)); Assert.AreEqual(SamplePhase.Show, T(g).Phase); CollectionAssert.AreEqual(new[] { 9800, 10400, 9800 }, p.Select(x => x.Chips));
        }
        [Test] public void SameRank_SplitsIt()
        {
            var p = People(3); var g = Deal(p, 5, 18, 1); Run(g, SampleGame.DealSeconds + .1f); foreach (var x in p) g.Do(x.Peer, SampleGame.Stay); CollectionAssert.AreEqual(new[] { 10100, 10100, 9800 }, p.Select(x => x.Chips));
        }
        [Test] public void EveryoneElseFolds_NoCardsShown()
        {
            var p = People(3); var g = Deal(p, 5, 18, 1); Run(g, SampleGame.DealSeconds + .1f); g.Do(1, SampleGame.Fold); g.Do(8, SampleGame.Fold); CollectionAssert.AreEqual(new[] { 9900, 9900, 10200 }, p.Select(x => x.Chips)); var w = new WireWriter(); T(g).Write(w, 1); var seen = SampleTable.Read(new WireReader(w.ToArray())); Assert.AreEqual(5, seen.Of(1).Card); Assert.AreEqual(Poker.Hidden, seen.Of(15).Card);
        }
        [Test] public void TooSlow_Folds_ThreeHandsAndDone()
        {
            var p = People(2); var g = Deal(p); Run(g, SampleGame.DealSeconds + SampleGame.TurnSeconds + .2f); Assert.IsTrue(T(g).Of(1).Folded); Run(g, 80); Assert.IsTrue(g.Over); Assert.AreEqual(SampleGame.Hands, T(g).Hand); CollectionAssert.AreEqual(new[] { 9700, 10300 }, p.Select(x => x.Chips));
        }
        [Test] public void NothingLeft_SitsOut()
        {
            var p = People(3); p[1].Chips = 0; var g = Deal(p, 5, 18); Assert.AreEqual(SampleSeat.None, T(g).Of(8).Card); p = People(2); p[0].Chips = 40; g = Deal(p, 5, 18); Assert.AreEqual(140, T(g).Pot); p = People(2); p[0].Chips = 0; g = Deal(p); Assert.AreEqual(SamplePhase.Done, T(g).Phase);
        }
    }
}
