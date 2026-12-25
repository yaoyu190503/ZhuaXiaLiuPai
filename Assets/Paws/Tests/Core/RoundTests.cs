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
                G = new RoundGame(Hands, Pile, seed); Sheriff = new SheriffGame(Hands, 0, Pile) { Closed = true }; G.SheriffNow = () => Sheriff.Sheriff; Catcher = new SheriffBot(Sheriff, seed); G.Changed += p => { if (p == RoundPhase.Reveal) Sheriff.Appoint(G.Sheriff); Sheriff.Closed = p != RoundPhase.Play; };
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
            public bool Drag(int seat, CardItem c) { var h = Hands[seat]; int before = h.Played.Count; if (!h.BeginTouch(c.Id, Now)) return false; h.BeginDrag(Now); h.EndTouch(true, Now); bool did = h.Played.Count > before; Run(.5f); while (G.Busy != null) Run(.1f); return did; }
            /// <summary>只留下这几张，其余塞给别人。一张不多一张不少。</summary>
            public void Keep(int seat, params CardItem[] keep) { foreach (var c in Hands[seat].Hand.ToList()) if (!keep.Contains(c)) { Hands[seat].Give(c); Hands[(seat + 2) % Hands.Count].Receive(c); } }
            public int Cards => Pile.Count + Hands.Values.Sum(h => h.Total);
        }

        [Test] public void Roles_OneSheriff_AndTheyGoFirst([Values(4, 5, 6)] int seats)
        {
            var firsts = new HashSet<int>();
            for (int seed = 0; seed < 60; seed++)
            {
                var d = new Desk(seats, seed); Assert.AreEqual(seats, d.G.RoleCount); Assert.AreEqual(1, Enumerable.Range(0, seats).Count(d.G.IsSheriffCard), "只有一张警长"); Assert.AreEqual(-1, d.G.Sheriff);
                Assert.IsTrue(d.G.TakeRole(2, 1)); Assert.IsFalse(d.G.TakeRole(0, 1), "拿走的不能再抽"); Assert.IsFalse(d.G.TakeRole(2, 0), "一人只抽一张"); Assert.IsFalse(d.Hands[2].BeginTouch(d.Hands[2].Hand[0].Id, 0), "开打以前不能动牌"); Assert.IsFalse(d.Sheriff.Blow(d.Sheriff.Sheriff), "开打以前不能吹哨");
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
                var d = new Desk(4, seed); d.Open(); int first = d.G.Turn, other = d.G.After(first); var card = d.Hands[first].Hand.First(c => c.Face.Kind == CardKind.Normal);
                Assert.IsFalse(d.Drag(other, d.Hands[other].Hand[0]), "没轮到不能出"); StringAssert.Contains("还没轮到", d.Hands[other].TopText()); Assert.AreEqual(7, d.Hands[other].Hand.Count);
                Assert.IsTrue(d.Drag(first, card), "第一张随便出"); Assert.AreEqual((first + 1) % 4, d.G.Turn, "顺时针，座位号加一"); order++; Assert.AreEqual(card.Face.Number, d.G.Number); Assert.AreSame(card, d.G.Table.Last());
                var bad = d.Hands[other].Hand.FirstOrDefault(c => c.Face.Kind != CardKind.Ledger && !RoundGame.Beside(card.Face.Number, c.Face.Number)); if (bad != null) { wrong++; Assert.IsFalse(d.Drag(other, bad)); StringAssert.Contains("只能接", d.Hands[other].TopText()); Assert.AreEqual(other, d.G.Turn); Assert.AreEqual(7, d.Hands[other].Hand.Count); }
                var good = d.Hands[other].Hand.FirstOrDefault(c => d.G.Fits(other, c)); if (good != null) { Assert.IsFalse(d.G.Draw(other), "有能出的不能摸"); Assert.IsTrue(d.Drag(other, good)); Assert.AreEqual((other + 1) % 4, d.G.Turn); }
            }
            Assert.Greater(wrong, 10); Assert.AreEqual(30, order);
        }
        [Test] public void NoMatch_DrawsOne_AndPasses()
        {
            int seen = 0;
            for (int seed = 0; seed < 400 && seen < 5; seed++)
            {
                var d = new Desk(4, seed); d.Open(); int first = d.G.Turn, next = d.G.After(first);
                foreach (var c in d.Hands[first].Hand.ToList()) { if (c.Face.Kind != CardKind.Normal || d.Hands[next].Hand.Any(x => RoundGame.Beside(c.Face.Number, x.Face.Number))) continue; seen++; Assert.IsTrue(d.Drag(first, c)); int pile = d.Pile.Count; Assert.IsTrue(d.G.Draw(next)); Assert.AreEqual(8, d.Hands[next].Hand.Count); Assert.AreEqual(pile - 1, d.Pile.Count); Assert.AreEqual(d.G.After(next), d.G.Turn); Assert.AreEqual(c.Face.Number, d.G.Number, "数字还是桌上那张"); Assert.AreEqual(90, d.Cards); break; }
            }
            Assert.AreEqual(5, seen);
        }
        [Test] public void Timeout_PlaysOrDrawsForThem()
        {
            var d = new Desk(4, 8); d.Open(); int first = d.G.Turn; d.Hands[first].Press(HandAction.Smoke, false, d.Now); d.Run(RoundTiming.TurnSeconds + .6f); Assert.AreEqual(1, d.Hands[first].Played.Count, "手占着也能代出"); Assert.AreEqual(d.G.After(first), d.G.Turn);
            for (int i = 0; i < 8; i++) d.Run(RoundTiming.TurnSeconds + .6f); Assert.GreaterOrEqual(d.G.Turns, 9); Assert.AreEqual(90, d.Cards);
        }
        /// <summary>警长只能老实出牌：夹着牌抽烟、摸下巴都不行；警徽交出去以后，新警长不行，老警长可以。</summary>
        [Test] public void Sheriff_CannotDropCards()
        {
            var d = new Desk(4, 8); d.Open(); int law = d.Sheriff.Sheriff; bool Try(int s, HandAction a) { var h = d.Hands[s]; h.BeginTouch(h.Hand[0].Id, h.Now); h.EndTouch(false, h.Now); bool ok = h.Press(a, true, h.Now); h.Release(a, true, h.Now); d.Run(.4f); return ok; }
            foreach (var a in new[] { HandAction.Smoke, HandAction.TouchChin }) for (int s = 0; s < 4; s++) Assert.AreEqual(s != law, Try(s, a), s + " " + a); int next = (law + 1) % 4; d.Sheriff.Appoint(next); Assert.IsFalse(Try(next, HandAction.Smoke)); Assert.IsTrue(Try(law, HandAction.Smoke)); Assert.AreEqual(90, d.Cards);
        }
        [Test] public void Whistle_StopsTheTurn()
        {
            var d = new Desk(4, 5); d.Open(); float left = d.G.Left; Assert.IsTrue(d.Sheriff.Blow(d.Sheriff.Sheriff)); d.Run(1); Assert.AreEqual(left, d.G.Left, 1e-5f, "吹哨以后回合钟停住"); Assert.IsFalse(d.Drag(d.G.Turn, d.Hands[d.G.Turn].Hand[0])); Assert.IsNotNull(d.G.WhyNotDraw(d.G.Turn));
            d.Run(SheriffTiming.ShoutSeconds + SheriffTiming.PointSeconds + SheriffTiming.VerdictSeconds); Assert.IsTrue(d.Drag(d.G.Turn, d.Hands[d.G.Turn].Hand[0]));
        }

        /// <summary>全是陪练，从抽身份打到有人赢，连打很多局。</summary>
        [Test] public void WholeGames_AlwaysEnd_FollowTheRules([Values(4, 5, 6)] int seats)
        {
            var lengths = new List<double>(); var winners = new HashSet<int>(); int drew = 0, fined = 0, rings = 0, hid = 0, caught = 0, shuffles = 0, free = 0, blows = 0, extra = 0, taken = 0, stamped = 0, stuck = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var d = new Desk(seats, seed, true); int last = 0, turn = -1, before = -1; string broken = null; d.G.TurnBegan += s => { if (turn >= 0 && s != d.G.After(turn)) broken = "顺序乱了"; turn = s; before = d.G.Number; if (d.G.Turns > 1 && d.G.Number == 0) free++; };
                d.G.Played += (s, c) => { if (d.G.Sticker >= 0) { stuck++; if (s != d.G.Sticker || c.Face.Number != last) broken = "贴错了"; turn = s; } else if (s != turn) broken = "没轮到的人出了牌"; if (d.G.Sticker < 0 && before > 0 && !RoundGame.Beside(before, c.Face.Number)) broken = before + " 后面接了 " + c.Face.Number; last = c.Face.Number; if (c.Face.Kind == CardKind.Ledger) { if (c.Stamped) stamped++; else if (s != d.Sheriff.Sheriff) broken = "平民打出了私账"; } }; d.G.Drew += (s, c) => { if (d.G.Bell.On) { fined++; if (s != d.G.Bell.Ranking().Last() && d.G.Bell.Ranking().Count(x => d.G.Bell.TimeOf(x) < 0) < 2) broken = "罚错了人"; return; } if (d.G.Trick.On) { extra++; if (s == d.G.Trick.From) broken = "加单发给了自己"; return; } drew++; if (d.Hands[s].Hand.Any(x => x != c && before > 0 && RoundGame.Beside(before, x.Face.Number) && d.G.MayPlay(s, x))) broken = "有能出的却摸了牌"; }; d.G.Reshuffled += () => shuffles++;
                d.G.Bell.Changed += p => { if (p == BellPhase.Slap) rings++; }; d.G.Trick.Changed += p => { if (p == TrickPhase.Show) taken++; };
                d.Sheriff.Changed += p => { if (p == SheriffPhase.Shout) blows++; if (p == SheriffPhase.Verdict && d.Sheriff.Verdict == SheriffVerdict.Right) caught++; };
                for (int i = 0; i < 60 * 30 && d.G.Phase != RoundPhase.Over; i++) { d.Run(1); Assert.AreEqual(90, d.Cards, "牌数变了，种子 " + seed); }
                Assert.AreEqual(RoundPhase.Over, d.G.Phase, "30 分钟还没打完，种子 " + seed); Assert.IsNull(broken, "种子 " + seed); Assert.AreEqual(0, d.Hands[d.G.Winner].Hand.Count); Assert.IsTrue(d.Hands.Where(h => h.Key != d.G.Winner).All(h => h.Value.Hand.Count > 0), "只有一个人先出完");
                Assert.IsFalse(d.Sheriff.Blow(d.Sheriff.Sheriff), "打完了不能再吹哨"); lengths.Add(d.Now); winners.Add(d.G.Winner); hid += d.Hands.Values.Sum(h => h.Hidden.Count);
            }
            lengths.Sort(); TestContext.WriteLine($"{seats} 人：中间一局 {lengths[20]:F0} 秒，最短 {lengths[0]:F0}，最长 {lengths[39]:F0}；每局摸 {drew / 40f:F1}、藏 {hid / 40f:F1}、吹哨 {blows / 40f:F1}、抓对 {caught / 40f:F1}；重洗 {shuffles}，自由出 {free}"); UnityEngine.Debug.Log(TestContext.CurrentContext.Test.Name + $" 中间一局 {lengths[20]:F0} 秒，最短 {lengths[0]:F0}，最长 {lengths[39]:F0}；每局摸 {drew / 40f:F1}、藏 {hid / 40f:F1}、吹哨 {blows / 40f:F1}、抓对 {caught / 40f:F1}、响铃 {rings / 40f:F1}、最慢罚摸 {fined / 40f:F1}、加单摸 {extra / 40f:F1}、抽走 {taken / 40f:F1}、盖章打出 {stamped / 40f:F1}、贴上 {stuck / 40f:F1}；重洗共 {shuffles}，自由出共 {free}");
            Assert.AreEqual(seats, winners.Count, "每个座位都赢过"); Assert.Greater(rings, 40); Assert.Greater(fined, rings * .9f); Assert.Greater(extra, 40); Assert.Greater(taken, 20); Assert.Greater(stuck, 40);
        }

        // ================= 响铃 =================
        /// <summary>开好一桌，第一位手里有响铃牌，已经打出来了。</summary>
        static Desk Rung(out int first, out CardItem card, int seats = 4)
        {
            for (int seed = 0; ; seed++) { var d = new Desk(seats, seed); d.Open(); int s = d.G.Turn; var c = d.Hands[s].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Bell); if (c == null) continue; first = s; card = c; Assert.IsTrue(d.Hands[s].PlayNow(c, d.Now)); d.Run(.4f); Assert.AreEqual(BellPhase.Ready, d.G.Bell.Phase); return d; }
        }
        static void Ring(Desk d) { while (d.G.Bell.Phase == BellPhase.Ready) d.Run(Dt); Assert.AreEqual(BellPhase.Slap, d.G.Bell.Phase); }

        [Test] public void Bell_SlowestDrawsOne_ThenNextTurn([Values(0, 1, 2, 3)] int slow)
        {
            var d = Rung(out int first, out var card); Assert.AreEqual(first, d.G.Turn, "抢完才轮到下一位"); Assert.AreEqual(first, d.G.Bell.From); int next = d.G.After(first); foreach (var h in d.Hands.Values) Assert.IsTrue(h.Frozen, "手先收回来"); Assert.IsFalse(d.Sheriff.Blow(d.Sheriff.Sheriff), "抢铃时不能吹哨");
            Assert.AreEqual("先抢铃", d.G.WhyNotDraw(next)); Assert.AreEqual("先抢铃", d.G.WhyNot(next, d.Hands[next].Hand[0])); Ring(d); var had = d.Hands.ToDictionary(h => h.Key, h => h.Value.Hand.Count); int pile = d.Pile.Count;
            foreach (int s in d.G.Seats) if (s != slow) Assert.AreEqual(1, System.Math.Sign(d.G.Slap(s))); d.Run(.3f); Assert.AreEqual(BellPhase.Slap, d.G.Bell.Phase, "还差一个人"); Assert.Greater(d.G.Slap(slow), 250); Assert.AreEqual(-1, d.G.Slap(slow), "只算第一下"); d.Run(Dt * 2);
            Assert.AreEqual(BellPhase.Result, d.G.Bell.Phase, "都拍了就马上判"); Assert.AreEqual(slow, d.G.Bell.Loser); Assert.IsTrue(d.G.Bell.Fined); Assert.AreEqual(slow, d.G.Bell.Ranking().Last()); foreach (int s in d.G.Seats) Assert.AreEqual(had[s] + (s == slow ? 1 : 0), d.Hands[s].Hand.Count); Assert.AreEqual(pile - 1, d.Pile.Count); Assert.AreEqual(90, d.Cards);
            d.Run(BellTiming.ResultSeconds + .1f); Assert.IsFalse(d.G.Bell.On); Assert.AreEqual(next, d.G.Turn, "接着轮到出牌那位的左手边"); Assert.AreEqual(card.Face.Number, d.G.Number); foreach (var h in d.Hands.Values) Assert.IsFalse(h.Frozen);
        }
        [Test] public void Bell_TooEarly_DoesNotCount_AndCostsTime()
        {
            var d = Rung(out _, out _); Assert.AreEqual(-1, d.G.Slap(0)); while (d.G.Bell.Phase == BellPhase.Ready) { d.G.Slap(0); d.Run(Dt); } Assert.AreEqual(-1, d.G.Slap(0), "一直乱按，铃响了也要等一下"); Assert.IsTrue(d.G.Bell.TooEarly); d.Run(BellTiming.EarlyLock + .05f); int ms = d.G.Slap(0); Assert.Greater(ms, 400); Assert.AreEqual(ms, d.G.Bell.TimeOf(0));
        }
        [Test] public void Bell_WaitIsDifferentEveryTime() { var waits = new HashSet<int>(); for (int seed = 0; seed < 60; seed++) { var d = new Desk(4, seed); d.Open(); var c = d.Hands[d.G.Turn].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Bell); if (c == null) continue; d.Hands[d.G.Turn].PlayNow(c, d.Now); d.Run(.4f); Assert.That(d.G.Bell.Wait, Is.InRange(BellTiming.WaitMin, BellTiming.WaitMax)); waits.Add((int)(d.G.Bell.Wait * 20)); } Assert.Greater(waits.Count, 8); }
        [Test] public void Bell_NobodySlaps_NoFine() { var d = Rung(out int first, out _); Ring(d); int pile = d.Pile.Count; d.Run(BellTiming.SlapSeconds + .1f); Assert.AreEqual(BellPhase.Result, d.G.Bell.Phase); Assert.AreEqual(-1, d.G.Bell.Loser); Assert.AreEqual(pile, d.Pile.Count); d.Run(BellTiming.ResultSeconds + .1f); Assert.AreEqual(d.G.After(first), d.G.Turn); }
        [Test] public void Bell_SomeForgot_OneOfThemPays() { var losers = new HashSet<int>(); for (int seed = 0; losers.Count < 2 && seed < 400; seed++) { var d = new Desk(4, seed); d.Open(); var c = d.Hands[d.G.Turn].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Bell); if (c == null) continue; d.Hands[d.G.Turn].PlayNow(c, d.Now); d.Run(.4f); Ring(d); d.G.Slap(0); d.G.Slap(3); d.Run(BellTiming.SlapSeconds + .1f); losers.Add(d.G.Bell.Loser); } CollectionAssert.AreEquivalent(new[] { 1, 2 }, losers); }
        [Test] public void Bell_AsLastCard_JustWins()
        {
            for (int seed = 0; ; seed++)
            {
                var d = new Desk(4, seed); d.Open(); int s = d.G.Turn; var h = d.Hands[s]; var bell = h.Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Bell); if (bell == null) continue;
                while (h.Hand.Count > 1) { var c = h.Hand.First(x => x != bell); h.Give(c); d.Hands[(s + 1) % 4].Receive(c); }
                if (d.G.Turn != s) continue; Assert.IsTrue(h.PlayNow(bell, d.Now)); d.Run(.4f); Assert.AreEqual(RoundPhase.Over, d.G.Phase); Assert.IsFalse(d.G.Bell.On, "已经赢了，不用再抢"); Assert.AreEqual(s, d.G.Winner); return;
            }
        }
        // ================= 加单、抽牌、私账 =================
        /// <summary>开好一桌，第一位手里有这种牌，已经打出来了。</summary>
        static Desk Dealt(CardKind kind, out int first, out CardItem card, int seats = 4, int from = 0)
        {
            for (int seed = from; ; seed++) { var d = new Desk(seats, seed); d.Open(); int s = d.G.Turn; var c = d.Hands[s].Hand.FirstOrDefault(x => x.Face.Kind == kind); if (c == null) continue; first = s; card = c; Assert.IsTrue(d.Hands[s].PlayNow(c, d.Now)); return d; }
        }
        [Test] public void Extra_EveryoneElseDrawsOne_InOrder([Values(4, 5, 6)] int seats)
        {
            var d = Dealt(CardKind.Extra, out int first, out var card, seats); Assert.AreEqual(TrickPhase.Extra, d.G.Trick.Phase); var got = new List<int>(); d.G.Drew += (s, c) => got.Add(s); var had = d.Hands.ToDictionary(h => h.Key, h => h.Value.Hand.Count); int next = d.G.After(first);
            d.Run(.3f); Assert.AreEqual(0, got.Count, "牌先落桌再发"); Assert.AreEqual("先等大家摸完", d.G.WhyNot(next, d.Hands[next].Hand[0])); Assert.AreEqual("先等大家摸完", d.G.WhyNotDraw(next)); Assert.IsFalse(d.Hands[next].Frozen, "发牌时手还能动，能藏牌");
            while (d.G.Trick.On) d.Run(Dt); CollectionAssert.AreEqual(Enumerable.Range(1, seats - 1).Select(i => (first + i) % seats), got, "从左手边那位开始，一人一张"); foreach (int s in d.G.Seats) Assert.AreEqual(had[s] + (s == first ? 0 : 1), d.Hands[s].Hand.Count);
            Assert.AreEqual(next, d.G.Turn); Assert.AreEqual(card.Face.Number, d.G.Number); Assert.AreEqual(90, d.Cards);
        }
        [Test] public void Extra_WhistleInTheMiddle_ThenGoesOn()
        {
            var d = Dealt(CardKind.Extra, out int first, out _); while (d.G.Trick.Given < 1) d.Run(Dt); Assert.IsTrue(d.Sheriff.Blow(d.Sheriff.Sheriff), "发牌时照样能抓人"); d.Run(2); Assert.AreEqual(1, d.G.Trick.Given, "先停住"); d.Run(SheriffTiming.PointSeconds + SheriffTiming.VerdictSeconds + 4); Assert.IsFalse(d.G.Trick.On); Assert.AreEqual(3, d.G.Trick.Given); Assert.AreEqual(d.G.After(first), d.G.Turn); Assert.AreEqual(90, d.Cards);
        }
        [Test] public void Draw_ChosenOneTakesACard([Values(1, 2, 3)] int step)
        {
            var d = Dealt(CardKind.Draw, out int first, out var card); int target = (first + step) % 4, else_ = (first + (step == 1 ? 2 : 1)) % 4; Assert.AreEqual(TrickPhase.Choose, d.G.Trick.Phase); foreach (var h in d.Hands.Values) Assert.IsTrue(h.Frozen); Assert.IsFalse(d.Sheriff.Blow(d.Sheriff.Sheriff)); Assert.AreEqual("先等抽牌抽完", d.G.WhyNotDraw(d.G.After(first)));
            Assert.IsFalse(d.G.Choose(first, target), "手还没收好"); d.Run(TrickTiming.Settle + .1f); Assert.IsFalse(d.G.Choose(first, first), "不能选自己"); Assert.IsFalse(d.G.Choose(target, else_), "只有出牌的人能选"); Assert.IsFalse(d.G.Choose(first, 9)); Assert.IsTrue(d.G.Choose(first, target)); Assert.AreEqual(target, d.G.Trick.Target);
            var c = d.Hands[first].Hand[2]; int mine = d.Hands[first].Hand.Count, his = d.Hands[target].Hand.Count; Assert.IsFalse(d.G.Pick(first, c.Id)); Assert.IsFalse(d.G.Pick(else_, c.Id)); Assert.IsFalse(d.G.Pick(target, d.Hands[target].Hand[0].Id), "只能抽出牌那位的"); Assert.IsTrue(d.G.Pick(target, c.Id)); Assert.IsFalse(d.G.Pick(target, d.Hands[first].Hand[0].Id), "只抽一张");
            Assert.AreEqual(mine - 1, d.Hands[first].Hand.Count); Assert.AreEqual(his + 1, d.Hands[target].Hand.Count); Assert.AreSame(c, d.Hands[target].Hand.Last()); Assert.AreEqual(TrickPhase.Show, d.G.Trick.Phase); Assert.AreEqual(90, d.Cards); Assert.AreEqual(1, d.Hands[first].Stats().Played, "被抽走的不算打出");
            d.Run(TrickTiming.ShowSeconds + .1f); Assert.IsFalse(d.G.Trick.On); Assert.AreEqual(d.G.After(first), d.G.Turn); foreach (var h in d.Hands.Values) Assert.IsFalse(h.Frozen); Assert.AreEqual(card.Face.Number, d.G.Number);
        }
        /// <summary>联机时客人这边刚抽走最后一张、房主还没回话：手里空了也不能再伸手去抽，以前会报错。</summary>
        [Test] public void Draw_BotFindsAnEmptyHand_JustWaits()
        {
            var d = Dealt(CardKind.Draw, out int first, out _); int target = d.G.After(first); d.Run(TrickTiming.Settle + .1f); Assert.IsTrue(d.G.Choose(first, target)); d.Run(.1f); Assert.AreEqual(TrickPhase.Pick, d.G.Trick.Phase); foreach (var c in d.Hands[first].Hand.ToList()) d.Hands[first].Give(c);
            var bot = new RoundBot(d.G, target, new HandsPerformer(d.Hands[target], 1), 1); d.Run(3); Assert.AreEqual(TrickPhase.Pick, d.G.Trick.Phase); Assert.DoesNotThrow(() => { for (int i = 0; i < 100; i++) bot.Tick(.05f, false); });
        }
        [Test] public void Draw_NobodyDecides_TimePicksForThem() { var d = Dealt(CardKind.Draw, out int first, out _); int had = d.Hands[first].Hand.Count; d.Run(TrickTiming.ChooseSeconds + .1f); Assert.AreEqual(TrickPhase.Pick, d.G.Trick.Phase); Assert.AreNotEqual(first, d.G.Trick.Target); d.Run(TrickTiming.PickSeconds + .1f); Assert.AreEqual(TrickPhase.Show, d.G.Trick.Phase); Assert.AreEqual(had - 1, d.Hands[first].Hand.Count); d.Run(TrickTiming.ShowSeconds + .1f); Assert.AreEqual(d.G.After(first), d.G.Turn); }
        [Test] public void Draw_TakesTheLastCard_ThenGiverWins()
        {
            for (int seed = 0; ; seed++)
            {
                var d = new Desk(4, seed); d.Open(); int s = d.G.Turn; var c = d.Hands[s].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Draw); if (c == null) continue; var other = d.Hands[s].Hand.First(x => x != c); d.Keep(s, c, other); Assert.IsTrue(d.Hands[s].PlayNow(c, d.Now)); d.Run(.6f);
                Assert.IsTrue(d.G.Choose(s, d.G.After(s))); Assert.IsTrue(d.G.Pick(d.G.After(s), other.Id)); Assert.AreEqual(RoundPhase.Play, d.G.Phase, "先让大家看清楚"); d.Run(TrickTiming.ShowSeconds + .1f); Assert.AreEqual(RoundPhase.Over, d.G.Phase); Assert.AreEqual(s, d.G.Winner); Assert.AreEqual(90, d.Cards); return;
            }
        }
        [Test] public void SpecialCard_AsTheLastOne_JustWins([Values(CardKind.Extra, CardKind.Draw, CardKind.Ledger, CardKind.Stick)] CardKind kind)
        {
            for (int seed = 0; ; seed++) { var d = new Desk(4, seed); d.Open(); int s = d.G.Turn; var c = d.Hands[s].Hand.FirstOrDefault(x => x.Face.Kind == kind); if (c == null) continue; d.Keep(s, c); Assert.IsTrue(d.Hands[s].PlayNow(c, d.Now)); d.Run(.2f); Assert.AreEqual(RoundPhase.Over, d.G.Phase); Assert.AreEqual(s, d.G.Winner); Assert.IsFalse(d.G.Trick.On); return; }
        }
        [Test] public void Ledger_OnlyTheSheriffPlaysIt_AndTheBadgeMoves()
        {
            for (int seed = 0; ; seed++)
            {
                var d = new Desk(4, seed); d.Open(); int boss = d.G.Turn, s = d.G.After(boss); var c = d.Hands[s].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Ledger); var open = c == null ? null : d.Hands[boss].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Normal && RoundGame.Beside(x.Face.Number, c.Face.Number)); if (open == null) continue;
                Assert.IsTrue(d.Drag(boss, open)); Assert.AreEqual(s, d.G.Turn); Assert.IsFalse(d.G.Fits(s, c)); StringAssert.Contains("只有警长", d.G.WhyNot(s, c)); Assert.IsFalse(d.Drag(s, c)); Assert.AreEqual(s, d.G.Turn); Assert.IsTrue(d.Hands[s].Hand.Contains(c), "退回手里");
                d.Sheriff.Appoint(s); Assert.IsTrue(d.G.Fits(s, c), "接过警徽就能打了"); Assert.IsTrue(d.Drag(s, c)); Assert.AreSame(c, d.G.Table.Last()); return;
            }
        }
        [Test] public void Ledger_TheLastOne_GetsStampedWhenDrawing()
        {
            for (int seed = 0; ; seed++)
            {
                var d = new Desk(4, seed); d.Open(); int boss = d.G.Turn, s = d.G.After(boss); var c = d.Hands[s].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Ledger); var spare = d.Hands[s].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Ledger && x != c); var open = d.Hands[boss].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Normal); if (c == null || spare == null || open == null) continue;
                d.Keep(s, c, spare); Assert.IsTrue(d.Drag(boss, open)); Assert.IsFalse(d.G.NeedsStamp(s), "还有两张，得先藏掉一张"); d.Hands[s].Give(spare); d.Hands[boss].Receive(spare); Assert.IsTrue(d.G.NeedsStamp(s)); Assert.IsFalse(d.G.CanPlay(s)); Assert.IsNull(d.G.WhyNotDraw(s));
                Assert.IsTrue(d.G.Draw(s)); Assert.AreEqual(2, d.Hands[s].Hand.Count, "先摸 1 张"); Assert.IsTrue(c.Stamped); Assert.IsTrue(d.G.MayPlay(s, c), "盖章以后平民也能打"); Assert.IsFalse(d.G.NeedsStamp(s)); Assert.AreEqual(d.G.After(s), d.G.Turn); d.Hands[s].Give(c); Assert.IsFalse(c.Stamped, "离开这双手，章就不算了"); d.Hands[boss].Receive(c); Assert.AreEqual(90, d.Cards); return;
            }
        }
        [Test] public void Ledger_TimeUp_StampsByItself()
        {
            for (int seed = 0; ; seed++) { var d = new Desk(4, seed); d.Open(); int boss = d.G.Turn, s = d.G.After(boss); var c = d.Hands[s].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Ledger); var open = d.Hands[boss].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Normal); if (c == null || open == null) continue; d.Keep(s, c); Assert.IsTrue(d.Drag(boss, open)); d.Run(RoundTiming.TurnSeconds + .5f); Assert.IsTrue(c.Stamped); Assert.AreEqual(2, d.Hands[s].Hand.Count); return; }
        }
        // ================= 贴牌 =================
        /// <summary>第一位打出贴牌，往后数 step 位的手里有一张同数字、是 kind 这种的，返回那张。</summary>
        static Desk Sticky(CardKind kind, int step, out int first, out int seat, out CardItem same, int from = 0)
        {
            for (int seed = from; ; seed++)
            {
                var d = new Desk(4, seed); d.Open(); first = d.G.Turn; seat = (first + step) % 4; int who = seat; same = null; foreach (var c in d.Hands[first].Hand.Where(x => x.Face.Kind == CardKind.Stick).ToList()) { same = d.Hands[who].Hand.FirstOrDefault(x => x != c && x.Face.Kind == kind && x.Face.Number == c.Face.Number); if (same == null) continue; Assert.IsTrue(d.Hands[first].PlayNow(c, d.Now)); d.Run(1.1f); Assert.IsTrue(d.G.Sticking); return d; }
            }
        }
        [Test] public void Stick_AnyoneAddsTheSameNumber_ThenOnFromThem([Values(0, 1, 2, 3)] int step)
        {
            var d = Sticky(CardKind.Normal, step, out int first, out int seat, out var same); int n = same.Face.Number; Assert.AreEqual("先等贴牌", d.G.WhyNotDraw(first)); Assert.AreEqual("贴 " + n, d.G.Wanted); foreach (var h in d.Hands.Values) Assert.IsFalse(h.Frozen, "手能动，才贴得了");
            foreach (var h in d.Hands) foreach (var c in h.Value.Hand) Assert.AreEqual(c.Face.Number == n && (c.Face.Kind != CardKind.Ledger || h.Key == d.Sheriff.Sheriff), d.G.WhyNot(h.Key, c) == null, "只有同数字的能贴，私账还是只有警长能打"); var other = d.Hands[seat].Hand.FirstOrDefault(c => c.Face.Number != n); if (other != null) { Assert.IsFalse(d.Hands[seat].PlayNow(other, d.Now)); StringAssert.Contains("只能贴 " + n, d.G.WhyNot(seat, other)); }
            int turns = d.G.Turns; Assert.IsTrue(d.G.CanPlay(seat)); Assert.IsTrue(d.Hands[seat].PlayNow(same, d.Now)); Assert.IsFalse(d.G.Trick.On); Assert.AreEqual(seat, d.G.Sticker); Assert.AreEqual((seat + 1) % 4, d.G.Turn, "从贴的人下家接着出"); Assert.AreEqual(turns + 1, d.G.Turns); Assert.AreEqual(n, d.G.Number); Assert.AreSame(same, d.G.Table.Last()); Assert.AreEqual(90, d.Cards);
            foreach (var h in d.Hands) { var late = h.Value.Hand.FirstOrDefault(c => c.Face.Number == n); if (late != null) Assert.IsNotNull(d.G.WhyNot(h.Key, late), "先到先得，只贴一张"); }
            var go = d.Hands[d.G.Turn].Hand.FirstOrDefault(c => d.G.Fits(d.G.Turn, c) && c.Face.Kind == CardKind.Normal); if (go != null) { d.Run(1.1f); Assert.IsTrue(d.Drag(d.G.Turn, go)); Assert.AreEqual(-1, d.G.Sticker, "这张不是贴的"); Assert.AreEqual((seat + 2) % 4, d.G.Turn); }
        }
        [Test] public void Stick_NobodyDoes_WaitsTheSameTime()
        {
            var d = Dealt(CardKind.Stick, out int first, out var card); d.Run(TrickTiming.StickSeconds - .3f); Assert.IsTrue(d.G.Sticking, "没人有也等满，免得让人猜到"); Assert.That(d.G.Trick.Left, Is.InRange(.01f, .15f)); d.Run(.4f); Assert.IsFalse(d.G.Trick.On); Assert.AreEqual(d.G.After(first), d.G.Turn); Assert.AreEqual(-1, d.G.Sticker); Assert.AreEqual(card.Face.Number, d.G.Number);
        }
        [Test] public void Stick_SpecialCardsStillDoTheirThing([Values(CardKind.Bell, CardKind.Stick)] CardKind kind)
        {
            var d = Sticky(kind, 2, out _, out int seat, out var same); int count = d.G.Trick.Count; Assert.IsTrue(d.Hands[seat].PlayNow(same, d.Now)); Assert.AreEqual(seat, d.G.Sticker);
            if (kind == CardKind.Bell) { Assert.IsTrue(d.G.Bell.On); Assert.IsFalse(d.G.Trick.On); } else { Assert.IsTrue(d.G.Sticking, "贴上的又是贴牌，再等一轮"); Assert.AreEqual(count + 1, d.G.Trick.Count); Assert.AreEqual(seat, d.G.Trick.From); Assert.Less(d.G.Trick.Clock, .1f); }
            while (d.G.Busy != null) d.Run(.1f); Assert.AreEqual((seat + 1) % 4, d.G.Turn); Assert.AreEqual(90, d.Cards);
        }
        [Test] public void Stick_WithTheLastCard_Wins()
        {
            var d = Sticky(CardKind.Normal, 1, out _, out int seat, out var same); d.Keep(seat, same); Assert.IsTrue(d.Hands[seat].PlayNow(same, d.Now)); Assert.AreEqual(RoundPhase.Over, d.G.Phase); Assert.AreEqual(seat, d.G.Winner); Assert.IsFalse(d.G.Trick.On);
        }
        [Test] public void Stick_WhistleStopsTheClock()
        {
            var d = Sticky(CardKind.Normal, 2, out _, out int seat, out var same); float left = d.G.Trick.Left; Assert.IsTrue(d.Sheriff.Blow(d.Sheriff.Sheriff)); d.Run(2); Assert.AreEqual(left, d.G.Trick.Left); Assert.IsFalse(d.Hands[seat].PlayNow(same, d.Now), "抓人时谁都不能动"); while (d.Sheriff.Phase != SheriffPhase.Watching) d.Run(.1f); d.Run(.3f); Assert.IsTrue(d.G.Sticking); Assert.IsTrue(d.Hands[seat].PlayNow(same, d.Now), "抓完接着贴");
        }
        [Test] public void Bots_StickOften_NotAlwaysTheSameOne()
        {
            int asked = 0, stuck = 0, self = 0; for (int seed = 1; seed <= 30; seed++) { var d = new Desk(5, seed, true); d.G.Trick.Changed += p => { if (p == TrickPhase.Stick) asked++; }; d.G.Played += (s, c) => { if (d.G.Sticker < 0) return; stuck++; if (d.G.Trick.From == s) self++; }; for (int i = 0; i < 900 && d.G.Phase != RoundPhase.Over; i++) d.Run(1); Assert.AreEqual(RoundPhase.Over, d.G.Phase); Assert.AreEqual(90, d.Cards); }
            UnityEngine.Debug.Log($"30 局打出 {asked} 张贴牌，贴上 {stuck} 张，其中自己贴自己 {self}"); Assert.Greater(asked, 20); Assert.Greater(stuck, asked * .35f); Assert.Less(stuck, asked); Assert.Less(self, stuck * .7f);
        }

        [Test] public void Bots_HideTheirLedgersFirst()
        {
            int ledgers = 0, all = 0; for (int seed = 1; seed <= 30; seed++) { var d = new Desk(5, seed, true); for (int i = 0; i < 900 && d.G.Phase != RoundPhase.Over; i++) d.Run(1); foreach (var h in d.Hands.Values) { all += h.Hidden.Count; ledgers += h.Hidden.Count(c => c.Face.Kind == CardKind.Ledger); } } UnityEngine.Debug.Log($"30 局藏了 {all} 张，其中私账 {ledgers}"); Assert.Greater(ledgers, all * .4f);
        }

        [Test] public void Reshuffle_KeepsTopCard_AndHiddenCardsStayOut()
        {
            var d = new Desk(4, 2); d.Open(); while (d.Pile.Count > 0) d.Pile.Take(); int gone = 90 - d.Cards; var played = new List<CardItem>();
            for (int i = 0; i < 40 && played.Count < 6; i++) { int s = d.G.Turn; var c = d.Hands[s].Hand.FirstOrDefault(x => d.G.Fits(s, x) && x.Face.Kind == CardKind.Normal); if (c != null) { Assert.IsTrue(d.Drag(s, c)); played.Add(c); } else break; }
            Assert.Greater(played.Count, 1); int turn = d.G.Turn; int guard = 0; bool did = false; d.G.Reshuffled += () => did = true;
            while (!did && guard++ < 60) { int s = d.G.Turn; var c = d.Hands[s].Hand.FirstOrDefault(x => d.G.Fits(s, x)); if (c != null) { if (d.Hands[s].Hand.Count == 1) break; d.Drag(s, c); } else d.G.Draw(s); }
            Assert.IsTrue(did); Assert.AreEqual(1, d.G.Table.Count, "最上面那张留在桌上"); Assert.AreEqual(90 - gone, d.Cards, "一张不多一张不少"); Assert.IsFalse(d.Pile.Cards.Any(c => d.Hands.Values.Any(h => h.Hand.Contains(c) || h.Played.Contains(c) || h.Hidden.Contains(c))));
        }

        /// <summary>打完以后 5 秒自由活动：手能动、能揍人，牌一张都不能动，到时间才算完。</summary>
        [Test] public void Party_HandsFree_CardsLocked_FiveSeconds()
        {
            for (int seed = 0; ; seed++)
            {
                var d = new Desk(4, seed); d.Open(); int s = d.G.Turn, o = d.G.After(s); var c = d.Hands[s].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Normal); if (c == null) continue; d.Keep(s, c); var h = d.Hands[o]; h.BeginTouch(h.Hand[0].Id, d.Now); h.EndTouch(false, d.Now); Assert.IsTrue(h.Press(HandAction.Smoke, true, d.Now), "别人正藏着牌"); var mid = h.Hiding; Assert.IsNotNull(mid);
                Assert.IsTrue(d.Hands[s].PlayNow(c, d.Now)); Assert.AreEqual(RoundPhase.Over, d.G.Phase); Assert.IsFalse(d.G.Closed); Assert.AreEqual(90, d.Cards); Assert.IsTrue(d.Hands.Values.All(x => !x.Frozen && !x.CanHide)); h.Release(HandAction.Smoke, true, d.Now);
                void Go(float sec) { for (float t = 0; t < sec; t += Dt) { d.Now += Dt; d.Sheriff.Step(Dt); d.G.Step(Dt); foreach (var x in d.Hands.Values) x.Step(d.Now); } }
                Go(.9f); Assert.IsNull(h.Hiding); CollectionAssert.Contains(h.Hand, mid, "藏到一半的牌回手里"); Assert.AreEqual(0, h.Hidden.Count); int had = h.Hand.Count, table = d.G.Table.Count; Assert.IsFalse(h.Press(HandAction.TouchChin, true, d.Now), "不能再藏牌"); foreach (var x in h.Hand.ToList()) { if (h.BeginTouch(x.Id, d.Now)) { h.BeginDrag(d.Now); h.EndTouch(true, d.Now); } } Assert.IsFalse(d.G.Draw(o)); Assert.AreEqual(had, h.Hand.Count, "牌不能动"); Assert.AreEqual(table, d.G.Table.Count); Assert.IsFalse(d.Sheriff.Blow(d.Sheriff.Sheriff), "不能再吹哨");
                Go(.5f); Assert.IsTrue(h.Press(HandAction.Smoke, false, d.Now), "能抽烟"); Go(1); Assert.IsTrue(h.IsSmoking); h.Release(HandAction.Smoke, false, d.Now); Go(.6f); Assert.IsTrue(h.Punch(s, d.Now), "能揍人"); Assert.IsTrue(d.Hands[s].Punch(o, d.Now), "赢家也能揍回来"); Go(.9f); Assert.IsFalse(d.G.Closed, "还没到 5 秒"); Go(1.2f); Assert.IsTrue(d.G.Closed); Assert.AreEqual(90, d.Cards); return;
            }
        }
        [TearDown] public void Calm() => HandsPerformer.Peace = false;
        /// <summary>陪练会趁机起哄，赢家挨得最多；关掉的话就老实坐着。</summary>
        [Test] public void Party_BotsBrawl_WinnerGetsMost([Values(4, 6)] int seats)
        {
            var got = new int[seats]; int onWinner = 0, all = 0, games = 0; for (int seed = 1; seed <= 12; seed++)
            {
                var d = new Desk(seats, seed, true); for (int i = 0; i < 900 && d.G.Phase != RoundPhase.Over; i++) d.Run(1); if (d.G.Phase != RoundPhase.Over) continue; games++; foreach (var p in d.Performers) p.Value.Foes = d.G.Seats.Where(x => x != p.Key).ToArray(); HandsPerformer.Peace = seed == 12; int now = 0; var was = d.Hands.ToDictionary(h => h.Key, h => h.Value.Paw.Punching); int cards = d.Cards, table = d.G.Table.Count;
                for (float t = 0; !d.G.Closed; t += Dt) { Assert.Less(t, 5.2f); d.Now += Dt; foreach (var b in d.Bots) b.Value.Tick(Dt, b.Key == d.Sheriff.Sheriff); d.G.Step(Dt); foreach (var h in d.Hands) { d.Performers[h.Key].Tick(d.Now); bool p = h.Value.Paw.Punching; if (p && !was[h.Key]) { now++; if (h.Value.Paw.Target == d.G.Winner) onWinner++; } was[h.Key] = p; } }
                Assert.AreEqual(cards, d.Cards); Assert.AreEqual(table, d.G.Table.Count, "自由活动时没人动牌"); if (seed == 12) Assert.AreEqual(0, now, "关掉就不动手"); else { Assert.Greater(now, seats, "要闹起来"); all += now; }
            }
            HandsPerformer.Peace = false; Assert.Greater(games, 9); UnityEngine.Debug.Log($"{seats} 人 {games} 局打了 {all} 拳，{onWinner} 拳打赢家"); Assert.Greater(onWinner, 1.5f * (all - onWinner) / (seats - 1), "赢家挨的，比别人平均挨的多一半以上");
        }
    }
}
