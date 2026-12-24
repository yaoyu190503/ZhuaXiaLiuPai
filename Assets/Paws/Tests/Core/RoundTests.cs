using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests
{
    public class RoundTests
    {
        const float Dt = 1f / 30f;
        sealed class Desk
        {
            public readonly RoundGame G; public readonly DrawPile Pile; public readonly Dictionary<int, HandsModel> Hands; public readonly Dictionary<int, HandsPerformer> Performers = new Dictionary<int, HandsPerformer>(); public readonly Dictionary<int, RoundBot> Bots = new Dictionary<int, RoundBot>(); public readonly SheriffGame Sheriff; public readonly SheriffBot Catcher; public double Now;
            public Desk(int seats, int seed, bool bots = false)
            {
                var deck = CardCatalog.BuildDeck(); var r = new System.Random(seed); deck = deck.OrderBy(_ => r.Next()).ToList(); Hands = Enumerable.Range(0, seats).ToDictionary(i => i, i => new HandsModel(deck.GetRange(i * 7, 7))); Pile = new DrawPile(deck.Skip(seats * 7));
                G = new RoundGame(Hands, Pile, seed); Sheriff = new SheriffGame(Hands, 0, Pile) { Closed = true }; Catcher = new SheriffBot(Sheriff, seed); G.Changed += p => { if (p == RoundPhase.Reveal) Sheriff.Appoint(G.Sheriff); Sheriff.Closed = p != RoundPhase.Play; };
                if (bots) foreach (var h in Hands) { Performers[h.Key] = new HandsPerformer(h.Value, seed + h.Key * 7); Bots[h.Key] = new RoundBot(G, h.Key, Performers[h.Key], seed + h.Key * 31); }
            }
            public void Run(float seconds)
            {
                for (float t = 0; t < seconds && G.Phase != RoundPhase.Over; t += Dt)
                {
                    Now += Dt; if (Bots.Count > 0) Catcher.Tick(Dt); Sheriff.Step(Dt); if (Sheriff.Phase == SheriffPhase.Watching) { foreach (var b in Bots) b.Value.Tick(Dt, b.Key == Sheriff.Sheriff); G.Step(Dt); }
                    foreach (var h in Hands) if (Performers.TryGetValue(h.Key, out var p)) p.Tick(Now); else h.Value.Step(Now);
                }
            }
            public void Open() { foreach (int s in G.Seats) Assert.IsTrue(G.TakeAnyRole(s)); Run(RoundTiming.RevealSeconds + RoundTiming.DealSeconds + .2f); Assert.AreEqual(RoundPhase.Play, G.Phase); }
            /// <summary>用鼠标那一套打一张，返回有没有打出去。</summary>
            public bool Drag(int seat, CardItem c) { var h = Hands[seat]; int before = h.Played.Count; if (!h.BeginTouch(c.Id, HandSide.Right, Now)) return false; h.BeginDrag(Now); h.EndTouch(true, Now); bool did = h.Played.Count > before; Run(.5f); return did; }
            public int Cards => Pile.Count + Hands.Values.Sum(h => h.Total);
        }

        [Test] public void Roles_OneSheriff_AndTheyGoFirst([Values(4, 5, 6)] int seats)
        {
            var firsts = new HashSet<int>();
            for (int seed = 0; seed < 60; seed++)
            {
                var d = new Desk(seats, seed); Assert.AreEqual(seats, d.G.RoleCount); Assert.AreEqual(1, Enumerable.Range(0, seats).Count(d.G.IsSheriffCard), "只有一张警长"); Assert.AreEqual(-1, d.G.Sheriff);
                Assert.IsTrue(d.G.TakeRole(2, 1)); Assert.IsFalse(d.G.TakeRole(0, 1), "拿走的不能再抽"); Assert.IsFalse(d.G.TakeRole(2, 0), "一人只抽一张"); Assert.IsFalse(d.Hands[2].BeginTouch(d.Hands[2].Hand[0].Id, HandSide.Right, 0), "开打以前不能动牌"); Assert.IsFalse(d.Sheriff.Blow(d.Sheriff.Sheriff), "开打以前不能吹哨");
                foreach (int s in d.G.Seats) if (s != 2) d.G.TakeAnyRole(s);
                Assert.AreEqual(RoundPhase.Reveal, d.G.Phase); Assert.IsTrue(d.G.IsSheriffCard(d.G.SlotOf(d.G.Sheriff))); d.Run(RoundTiming.RevealSeconds + RoundTiming.DealSeconds + .2f);
                Assert.AreEqual(RoundPhase.Play, d.G.Phase); Assert.AreEqual(d.G.Sheriff, d.G.Turn, "警长先出"); Assert.AreEqual(d.G.Sheriff, d.Sheriff.Sheriff); firsts.Add(d.G.Turn);
            }
            Assert.AreEqual(seats, firsts.Count, "每个座位都有机会抽到警长");
        }
        [Test] public void Roles_NobodyPicks_TimeoutPicksForThem() { var d = new Desk(4, 3); d.Run(RoundTiming.RoleSeconds + .1f); Assert.AreEqual(RoundPhase.Reveal, d.G.Phase); }

        [Test] public void Numbers_MustBeBeside()
        {
            string Next(int n) => string.Concat(Enumerable.Range(1, 5).Where(x => RoundGame.Beside(n, x))); Assert.AreEqual("25", Next(1)); Assert.AreEqual("13", Next(2)); Assert.AreEqual("24", Next(3)); Assert.AreEqual("35", Next(4)); Assert.AreEqual("14", Next(5));
        }
        [Test] public void Play_OnlyMyTurn_OnlyBesideNumbers_Clockwise()
        {
            int wrong = 0, order = 0;
            for (int seed = 0; seed < 30; seed++)
            {
                var d = new Desk(4, seed); d.Open(); int first = d.G.Turn, other = d.G.After(first); var card = d.Hands[first].Hand[3];
                Assert.IsFalse(d.Drag(other, d.Hands[other].Hand[0]), "没轮到不能出"); StringAssert.Contains("还没轮到", d.Hands[other].TopText()); Assert.AreEqual(7, d.Hands[other].Hand.Count);
                Assert.IsTrue(d.Drag(first, card), "第一张随便出"); Assert.AreEqual((first + 1) % 4, d.G.Turn, "顺时针，座位号加一"); order++; Assert.AreEqual(card.Face.Number, d.G.Number); Assert.AreSame(card, d.G.Table.Last());
                var bad = d.Hands[other].Hand.FirstOrDefault(c => !RoundGame.Beside(card.Face.Number, c.Face.Number)); if (bad != null) { wrong++; Assert.IsFalse(d.Drag(other, bad)); StringAssert.Contains("只能接", d.Hands[other].TopText()); Assert.AreEqual(other, d.G.Turn); Assert.AreEqual(7, d.Hands[other].Hand.Count); }
                var good = d.Hands[other].Hand.FirstOrDefault(c => RoundGame.Beside(card.Face.Number, c.Face.Number)); if (good != null) { Assert.IsFalse(d.G.Draw(other), "有能出的不能摸"); Assert.IsTrue(d.Drag(other, good)); Assert.AreEqual((other + 1) % 4, d.G.Turn); }
            }
            Assert.Greater(wrong, 10); Assert.AreEqual(30, order);
        }
        [Test] public void NoMatch_DrawsOne_AndPasses()
        {
            int seen = 0;
            for (int seed = 0; seed < 400 && seen < 5; seed++)
            {
                var d = new Desk(4, seed); d.Open(); int first = d.G.Turn, next = d.G.After(first);
                foreach (var c in d.Hands[first].Hand.ToList()) { if (d.Hands[next].Hand.Any(x => RoundGame.Beside(c.Face.Number, x.Face.Number))) continue; seen++; Assert.IsTrue(d.Drag(first, c)); int pile = d.Pile.Count; Assert.IsTrue(d.G.Draw(next)); Assert.AreEqual(8, d.Hands[next].Hand.Count); Assert.AreEqual(pile - 1, d.Pile.Count); Assert.AreEqual(d.G.After(next), d.G.Turn); Assert.AreEqual(c.Face.Number, d.G.Number, "数字还是桌上那张"); Assert.AreEqual(80, d.Cards); break; }
            }
            Assert.AreEqual(5, seen);
        }
        [Test] public void Timeout_PlaysOrDrawsForThem()
        {
            var d = new Desk(4, 8); d.Open(); int first = d.G.Turn; d.Hands[first].Press(HandSide.Left, HandAction.LowerHand, false, d.Now); d.Hands[first].Press(HandSide.Right, HandAction.TouchNape, false, d.Now); d.Run(RoundTiming.TurnSeconds + .6f); Assert.AreEqual(1, d.Hands[first].Played.Count, "两手都占着也能代出"); Assert.AreEqual(d.G.After(first), d.G.Turn);
            for (int i = 0; i < 8; i++) d.Run(RoundTiming.TurnSeconds + .6f); Assert.GreaterOrEqual(d.G.Turns, 9); Assert.AreEqual(80, d.Cards);
        }
        [Test] public void Whistle_StopsTheTurn()
        {
            var d = new Desk(4, 5); d.Open(); float left = d.G.Left; Assert.IsTrue(d.Sheriff.Blow(d.Sheriff.Sheriff)); d.Run(1); Assert.AreEqual(left, d.G.Left, 1e-5f, "吹哨以后回合钟停住"); Assert.IsFalse(d.Drag(d.G.Turn, d.Hands[d.G.Turn].Hand[0])); Assert.IsNotNull(d.G.WhyNotDraw(d.G.Turn));
            d.Run(SheriffTiming.ShoutSeconds + SheriffTiming.PointSeconds + SheriffTiming.VerdictSeconds); Assert.IsTrue(d.Drag(d.G.Turn, d.Hands[d.G.Turn].Hand[0]));
        }

        /// <summary>全是陪练，从抽身份打到有人赢，连打很多局。</summary>
        [Test] public void WholeGames_AlwaysEnd_FollowTheRules([Values(4, 5, 6)] int seats)
        {
            var lengths = new List<double>(); var winners = new HashSet<int>(); int drew = 0, hid = 0, caught = 0, shuffles = 0, free = 0, blows = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var d = new Desk(seats, seed, true); int last = 0, turn = -1, before = -1; string broken = null; d.G.TurnBegan += s => { if (turn >= 0 && s != d.G.After(turn)) broken = "顺序乱了"; turn = s; before = d.G.Number; if (d.G.Turns > 1 && d.G.Number == 0) free++; };
                d.G.Played += (s, c) => { if (s != turn) broken = "没轮到的人出了牌"; if (before > 0 && !RoundGame.Beside(before, c.Face.Number)) broken = before + " 后面接了 " + c.Face.Number; last = c.Face.Number; }; d.G.Drew += (s, c) => { drew++; if (d.Hands[s].Hand.Any(x => x != c && before > 0 && RoundGame.Beside(before, x.Face.Number))) broken = "有能出的却摸了牌"; }; d.G.Reshuffled += () => shuffles++;
                d.Sheriff.Changed += p => { if (p == SheriffPhase.Shout) blows++; if (p == SheriffPhase.Verdict && d.Sheriff.Verdict == SheriffVerdict.Right) caught++; };
                for (int i = 0; i < 60 * 20 && d.G.Phase != RoundPhase.Over; i++) { d.Run(1); Assert.AreEqual(80, d.Cards, "牌数变了，种子 " + seed); }
                Assert.AreEqual(RoundPhase.Over, d.G.Phase, "20 分钟还没打完，种子 " + seed); Assert.IsNull(broken, "种子 " + seed); Assert.AreEqual(0, d.Hands[d.G.Winner].Hand.Count); Assert.IsTrue(d.Hands.Where(h => h.Key != d.G.Winner).All(h => h.Value.Hand.Count > 0), "只有一个人先出完");
                Assert.IsFalse(d.Sheriff.Blow(d.Sheriff.Sheriff), "打完了不能再吹哨"); lengths.Add(d.Now); winners.Add(d.G.Winner); hid += d.Hands.Values.Sum(h => h.Hidden.Count);
            }
            lengths.Sort(); TestContext.WriteLine($"{seats} 人：中间一局 {lengths[20]:F0} 秒，最短 {lengths[0]:F0}，最长 {lengths[39]:F0}；每局摸 {drew / 40f:F1}、藏 {hid / 40f:F1}、吹哨 {blows / 40f:F1}、抓对 {caught / 40f:F1}；重洗 {shuffles}，自由出 {free}"); UnityEngine.Debug.Log(TestContext.CurrentContext.Test.Name + $" 中间一局 {lengths[20]:F0} 秒，最短 {lengths[0]:F0}，最长 {lengths[39]:F0}；每局摸 {drew / 40f:F1}、藏 {hid / 40f:F1}、吹哨 {blows / 40f:F1}、抓对 {caught / 40f:F1}；重洗共 {shuffles}，自由出共 {free}");
            Assert.AreEqual(seats, winners.Count, "每个座位都赢过");
        }
        [Test] public void Reshuffle_KeepsTopCard_AndHiddenCardsStayOut()
        {
            var d = new Desk(4, 2); d.Open(); while (d.Pile.Count > 0) d.Pile.Take(); int gone = 80 - d.Cards; var played = new List<CardItem>();
            for (int i = 0; i < 40 && played.Count < 6; i++) { int s = d.G.Turn; var c = d.Hands[s].Hand.FirstOrDefault(x => d.G.Fits(x.Face.Number)); if (c != null) { Assert.IsTrue(d.Drag(s, c)); played.Add(c); } else break; }
            Assert.Greater(played.Count, 1); int turn = d.G.Turn; int guard = 0; bool did = false; d.G.Reshuffled += () => did = true;
            while (!did && guard++ < 60) { int s = d.G.Turn; var c = d.Hands[s].Hand.FirstOrDefault(x => d.G.Fits(x.Face.Number)); if (c != null) { if (d.Hands[s].Hand.Count == 1) break; d.Drag(s, c); } else d.G.Draw(s); }
            Assert.IsTrue(did); Assert.AreEqual(1, d.G.Table.Count, "最上面那张留在桌上"); Assert.AreEqual(80 - gone, d.Cards, "一张不多一张不少"); Assert.IsFalse(d.Pile.Cards.Any(c => d.Hands.Values.Any(h => h.Hand.Contains(c) || h.Played.Contains(c) || h.Hidden.Contains(c))));
        }
    }
}
