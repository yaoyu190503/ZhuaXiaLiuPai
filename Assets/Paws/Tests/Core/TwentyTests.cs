using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.Core
{
    /// <summary>二十一点的规矩和筹码。</summary>
    public class TwentyTests
    {
        const int A = 0, J = 10, Q = 11, K = 12; static int C(int rank, int suit = 0) => suit * 13 + rank; static int N(int points, int suit = 0) => C(points - 1, suit);
        List<SeatPlayer> people; TwentyOne g; TwentyTable T => g.Table; readonly List<string> said = new List<string>();
        /// <summary>按 order 的顺序发牌。洗牌时把想要的牌换到最上面，用的还是正常的洗牌。</summary>
        void Open(int count, params int[] order)
        {
            people = Enumerable.Range(0, count).Select(i => new SeatPlayer { Peer = i, Seat = i, Name = "P" + i }).ToList(); said.Clear();
            var pack = new List<int>(); for (int d = 0; d < 4; d++) for (int c = 0; c < 52; c++) pack.Add(c); int left = pack.Count; Func<int, int> below = null;
            if (order.Length > 0) { int k = 0; below = n => { int j = n - 1; if (k < order.Length) { int want = order[k++]; for (j = 0; pack[j] != want; j++) { } } (pack[n - 1], pack[j]) = (pack[j], pack[n - 1]); return j; }; } else { var r = new Random(7); below = n => r.Next(n); }
            g = new TwentyOne(p => people.FirstOrDefault(x => x.Peer == p), below); g.Said += (zh, name) => said.Add(name);
        }
        void Go(TwentyPhase to, float most = 60) { for (float t = 0; t < most && T.Phase != to; t += .05f) g.Tick(.05f); Assert.AreEqual(to, T.Phase, "走到了 " + T.Phase); }
        void Free() { for (int i = 0; i < 200 && (T.Busy || T.Now != null && T.Now.Done); i++) g.Tick(.05f); }
        void Bet(int peer, int n) { Assert.IsTrue(g.Do(peer, TwentyAct.Bet, n)); Assert.IsTrue(g.Do(peer, TwentyAct.Ready)); }
        void Do(int peer, TwentyAct a, int n = 0) { Free(); Assert.IsTrue(g.Do(peer, a, n), a + " 不让做，在 " + T.Phase); }

        [Test] public void Totals()
        {
            Assert.AreEqual(21, Poker.Total(new[] { C(A), C(K) }, out bool soft)); Assert.IsTrue(soft); Assert.AreEqual(12, Poker.Total(new[] { C(A), C(A, 1) })); Assert.AreEqual(17, Poker.Total(new[] { C(A), N(6) }, out soft)); Assert.IsTrue(soft); Assert.AreEqual(17, Poker.Total(new[] { C(A), N(6), C(Q) }, out soft)); Assert.IsFalse(soft); Assert.AreEqual(10, Poker.Total(new[] { C(J), Poker.Hidden })); Assert.AreEqual(26, Poker.Total(new[] { C(J), C(Q), N(6) }));
        }
        [Test] public void Everyone_StartsWithTenThousand() { Assert.AreEqual(10000, new SeatPlayer().Chips); Assert.AreEqual(0, new SeatPlayer().Debt); }

        [Test] public void Win_Pays_One()
        {   // 我 10+9，庄家 10+8
            Open(1, C(K), N(10, 1), N(9), N(8)); g.Sit(0, 2); Bet(0, 1000); Go(TwentyPhase.Turns); Assert.AreEqual(9000, people[0].Chips); Assert.IsTrue(T.HouseHides); Assert.AreEqual(10, T.HouseTotal, "扣着的那张不算"); Do(0, TwentyAct.Stand); Go(TwentyPhase.Pay); Assert.AreEqual(TwentyResult.Win, T.Seats[2].Hands[0].Result); Assert.AreEqual(11000, people[0].Chips); Assert.AreEqual(1000, T.Seats[2].Won);
        }
        [Test] public void Natural_Pays_OneAndAHalf_WithoutAsking() { Open(1, C(A), N(7), C(K), N(10)); g.Sit(0, 0); Bet(0, 500); Go(TwentyPhase.Pay); Assert.AreEqual(TwentyResult.Blackjack, T.Seats[0].Hands[0].Result); Assert.AreEqual(10750, people[0].Chips); Assert.AreEqual(2, T.House.Count, "都是黑杰克，庄家不用再要"); }
        [Test] public void Bust_LosesAtOnce_AndHouseStopsDrawing() { Open(1, C(K), N(6), N(6), N(10), C(Q)); g.Sit(0, 0); Bet(0, 100); Go(TwentyPhase.Turns); Do(0, TwentyAct.Hit); Go(TwentyPhase.Pay); Assert.AreEqual(TwentyResult.Bust, T.Seats[0].Hands[0].Result); Assert.AreEqual(9900, people[0].Chips); Assert.AreEqual(2, T.House.Count); Assert.IsFalse(T.HouseHides); }
        [Test] public void House_DrawsTo17_AndStandsOnSoft17() { Open(1, C(K), N(6), N(10, 1), C(A)); g.Sit(0, 0); Bet(0, 100); Go(TwentyPhase.Turns); Do(0, TwentyAct.Stand); Go(TwentyPhase.Pay); Assert.AreEqual(2, T.House.Count); Assert.AreEqual(17, T.HouseTotal); Open(1, C(K), N(6), N(10, 1), N(10, 2), N(5)); g.Sit(0, 0); Bet(0, 100); Go(TwentyPhase.Turns); Do(0, TwentyAct.Stand); Go(TwentyPhase.Pay); Assert.AreEqual(3, T.House.Count); Assert.AreEqual(21, T.HouseTotal); Assert.AreEqual(9900, people[0].Chips); }
        [Test] public void Push_GivesTheBetBack() { Open(1, C(K), N(10, 1), N(8), N(8, 1)); g.Sit(0, 0); Bet(0, 700); Go(TwentyPhase.Turns); Do(0, TwentyAct.Stand); Go(TwentyPhase.Pay); Assert.AreEqual(TwentyResult.Push, T.Seats[0].Hands[0].Result); Assert.AreEqual(10000, people[0].Chips); }

        [Test] public void Double_OneCardOnly_TwiceTheMoney()
        {   // 6+5 加倍来个 10，庄家 10+9
            Open(1, N(6), N(10), N(5), N(9), C(K)); g.Sit(0, 0); Bet(0, 1000); Go(TwentyPhase.Turns); Do(0, TwentyAct.Double); Assert.AreEqual(8000, people[0].Chips); Go(TwentyPhase.Pay); var h = T.Seats[0].Hands[0]; Assert.AreEqual(3, h.Cards.Count); Assert.IsTrue(h.Doubled); Assert.AreEqual(12000, people[0].Chips);
        }
        [Test] public void Split_PlaysTwoHands_AndCannotSplitAgain()
        {   // 8+8 分牌，各补一张：8+3 加倍拿 K，8+10 停；庄家 10+7
            Open(1, N(8), N(10), N(8, 1), N(7), N(3), N(10, 1), C(K)); g.Sit(0, 0); Bet(0, 500); Go(TwentyPhase.Turns); Do(0, TwentyAct.Split); Free(); Assert.AreEqual(2, T.Seats[0].Hands.Count); Assert.AreEqual(9000, people[0].Chips); Assert.IsFalse(T.Can(0, TwentyAct.Split, 9000)); Do(0, TwentyAct.Double); Free(); Assert.AreEqual(1, T.TurnHand); Do(0, TwentyAct.Stand); Go(TwentyPhase.Pay); Assert.AreEqual(1500, T.Seats[0].Won); Assert.AreEqual(11500, people[0].Chips);
        }
        [Test] public void SplitAces_OneCardEach_NotANatural() { Open(1, C(A), N(10), C(A, 1), N(9), C(K), N(5)); g.Sit(0, 0); Bet(0, 100); Go(TwentyPhase.Turns); Do(0, TwentyAct.Split); Go(TwentyPhase.Pay); Assert.AreEqual(TwentyResult.Win, T.Seats[0].Hands[0].Result, "分出来的 21 点只赔一倍"); Assert.AreEqual(2, T.Seats[0].Hands[1].Cards.Count); Assert.AreEqual(TwentyResult.Lose, T.Seats[0].Hands[1].Result); Assert.AreEqual(10000, people[0].Chips); }
        [Test] public void Insurance_SavesTheBet_WhenHouseIsNatural() { Open(1, C(K), C(A), N(9), C(Q)); g.Sit(0, 0); Bet(0, 1000); Go(TwentyPhase.Insurance); Do(0, TwentyAct.Insure); Assert.AreEqual(8500, people[0].Chips); Go(TwentyPhase.Pay); Assert.AreEqual(TwentyResult.Lose, T.Seats[0].Hands[0].Result); Assert.AreEqual(10000, people[0].Chips); Assert.AreEqual(0, T.Seats[0].Won); }
        [Test] public void Insurance_IsLost_Otherwise() { Open(1, C(K), C(A), N(9), N(7)); g.Sit(0, 0); Bet(0, 1000); Go(TwentyPhase.Insurance); Do(0, TwentyAct.Insure); Go(TwentyPhase.Turns); Do(0, TwentyAct.Stand); Go(TwentyPhase.Pay); Assert.AreEqual(10500, people[0].Chips); Assert.AreEqual(500, T.Seats[0].Won); Assert.AreEqual(500, T.Seats[0].Net); }
        [Test] public void House_Natural_EndsAtOnce_NaturalPushes() { Open(2, C(A), C(K), C(K, 1), N(10), C(J), C(A, 1)); g.Sit(0, 0); g.Sit(1, 1); Bet(0, 100); Bet(1, 100); Go(TwentyPhase.Pay); Assert.AreEqual(-1, T.Turn); Assert.AreEqual(TwentyResult.Lose, T.Seats[1].Hands[0].Result); Assert.AreEqual(9900, people[1].Chips); }

        [Test] public void Bets_AreWholeHundreds_AndNeverMoreThanYouHave()
        {
            Open(1); g.Sit(0, 0); Assert.AreEqual(500, T.Seats[0].Bet, "先摆好一份"); g.Do(0, TwentyAct.Bet, 1234); Assert.AreEqual(1200, T.Seats[0].Bet); g.Do(0, TwentyAct.Bet, 999999); Assert.AreEqual(10000, T.Seats[0].Bet); g.Do(0, TwentyAct.Bet, -5); Assert.AreEqual(0, T.Seats[0].Bet); Assert.IsFalse(g.Do(0, TwentyAct.Ready), "没押不能开始"); Assert.IsFalse(g.Do(0, TwentyAct.Hit));
        }
        [Test] public void AllIn_AndBroke_BorrowsTwoThousand()
        {
            Open(1, C(K), N(10), N(6), N(9), C(Q)); g.Sit(0, 0); Bet(0, 10000); Go(TwentyPhase.Turns); Assert.IsFalse(T.Can(0, TwentyAct.Double, people[0].Chips), "没钱不能加倍"); Do(0, TwentyAct.Hit); Go(TwentyPhase.Pay); Assert.AreEqual(0, people[0].Chips); Go(TwentyPhase.Bets); Assert.AreEqual(2000, people[0].Chips); Assert.AreEqual(2000, people[0].Debt); Assert.AreEqual(0, people[0].Worth); Assert.AreEqual(2000, T.Seats[0].Bet, "上一手的一万押不起了，按手里有的来"); CollectionAssert.AreEqual(new[] { "P0" }, said); Assert.AreEqual(-10000, T.Seats[0].Net);
        }
        /// <summary>酒店一晚只借一次。借过又输光：请下桌，坐不回来，桌子不卡；朋友送一点就能再坐。</summary>
        [Test] public void SecondTimeBroke_LeavesTheTable_FriendsCanHelp()
        {
            Open(1, C(K), N(10), N(6), N(9), C(Q)); people[0].Chips = 2000; people[0].Debt = 2000; Assert.IsFalse(Chips.Broke(people[0])); g.Sit(0, 0); Bet(0, 2000); Go(TwentyPhase.Turns); Do(0, TwentyAct.Hit); Go(TwentyPhase.Pay); Assert.IsTrue(Chips.Broke(people[0])); Go(TwentyPhase.Idle); Assert.AreEqual(-1, T.ChairOf(0)); Assert.AreEqual((0, 2000), (people[0].Chips, people[0].Debt), "没有再借"); CollectionAssert.AreEqual(new[] { "P0" }, said);
            Assert.IsFalse(g.Do(0, TwentyAct.Sit, 2)); g.SeatAll(new[] { 0 }); Assert.AreEqual(TwentyPhase.Idle, T.Phase); Assert.AreEqual(2, said.Count, "叫大家来玩时也说一声为什么没坐下"); people[0].Chips = 100; Assert.IsTrue(g.Do(0, TwentyAct.Sit, 2)); Assert.AreEqual(100, T.Seats[2].Bet); Assert.AreEqual(2000, people[0].Debt);
        }
        /// <summary>一桌两个人，一个下了桌，另一个照样接着打。</summary>
        [Test] public void OneIsBroke_TheOtherGoesOn()
        {
            Open(2); people[0].Chips = 100; people[0].Debt = 2000; g.Sit(0, 0); g.Sit(1, 3); int hands = 0; for (int i = 0; i < 40 && T.ChairOf(0) >= 0; i++) { hands++; Go(TwentyPhase.Bets); if (T.ChairOf(0) < 0) break; Bet(0, people[0].Chips); Bet(1, 100); for (int k = 0; k < 4000 && T.Phase != TwentyPhase.Pay; k++) { g.Tick(.05f); foreach (int p in new[] { 0, 1 }) if (T.Can(p, TwentyAct.NoInsure, 0)) g.Do(p, TwentyAct.NoInsure); else if (T.Can(p, TwentyAct.Stand, 0)) g.Do(p, TwentyAct.Stand); } for (int k = 0; k < 4000 && T.Phase is TwentyPhase.Pay or TwentyPhase.Report; k++) { g.Tick(.05f); if (T.Phase == TwentyPhase.Report) foreach (int p in new[] { 0, 1 }) g.Do(p, TwentyAct.Ready); } }
            Assert.AreEqual(-1, T.ChairOf(0), "每次都全押，打到底总会输光，打了 " + hands + " 手"); Assert.AreEqual(2000, people[0].Debt); Assert.AreEqual(3, T.ChairOf(1)); Go(TwentyPhase.Bets); Bet(1, 100); Go(TwentyPhase.Deal);
        }
        /// <summary>押着的筹码不能送人；没按好了时要留够最小的一注，摆着的注跟着变少。</summary>
        [Test] public void Held_WhileBetting()
        {
            Open(2); g.Sit(0, 0); g.Sit(1, 1); Assert.AreEqual(100, T.Held(0)); Assert.AreEqual(0, T.Held(9)); g.Do(0, TwentyAct.Bet, 3000); Assert.AreEqual(100, T.Held(0)); people[0].Chips = 450; g.Trim(0); Assert.AreEqual(400, T.Seats[0].Bet); Assert.IsTrue(g.Do(0, TwentyAct.Ready)); Assert.AreEqual(400, T.Held(0)); Bet(1, 100); Go(TwentyPhase.Deal); Assert.AreEqual(50, people[0].Chips); Assert.AreEqual(0, T.Held(0), "已经押出去了，剩下的随便送");
        }
        [Test] public void FiveHands_ThenRanking_ThenAgain()
        {
            Open(2); g.Sit(0, 1); g.Sit(1, 4); for (int n = 0; n < 5; n++) { Go(TwentyPhase.Bets); Assert.AreEqual(n, T.Played); Bet(0, 100); Bet(1, 200); for (int i = 0; i < 4000 && T.Phase != TwentyPhase.Pay; i++) { g.Tick(.05f); foreach (int p in new[] { 0, 1 }) { g.Do(p, TwentyAct.NoInsure); g.Do(p, TwentyAct.Stand); } } Assert.AreEqual(TwentyPhase.Pay, T.Phase); }
            Go(TwentyPhase.Report); Assert.AreEqual(5, T.Played); var rank = T.Ranking(); Assert.AreEqual(2, rank.Count); Assert.GreaterOrEqual(rank[0].Net, rank[1].Net); foreach (var p in people) Assert.AreEqual(p.Chips - 10000, T.Of(p.Peer).Net); g.Do(0, TwentyAct.Ready); g.Do(1, TwentyAct.Ready); Go(TwentyPhase.Bets); Assert.AreEqual(0, T.Played); Assert.AreEqual(0, T.Seats[1].Net);
        }

        [Test] public void Leaving_MidHand_StandsForYou_AndStillPays()
        {   // 两个人，0 号拿 20 点走掉；庄家 10+7
            Open(2, C(K), N(5), N(10), C(Q), N(6), N(7)); g.Sit(0, 0); g.Sit(1, 1); Bet(0, 1000); Bet(1, 100); Go(TwentyPhase.Turns); g.Do(0, TwentyAct.Rise); Assert.AreEqual(-1, T.ChairOf(0)); Assert.IsFalse(g.Sit(0, 5), "那手还没打完，不能换个位子再来一份"); Free(); for (int i = 0; i < 40 && T.Turn != 1; i++) g.Tick(.05f); Do(1, TwentyAct.Stand); Go(TwentyPhase.Pay); Assert.AreEqual(11000, people[0].Chips); Go(TwentyPhase.Bets); Assert.IsTrue(T.Seats[0].Empty); Assert.IsTrue(g.Sit(0, 5));
        }
        [Test] public void Dropping_RefundsTheBet() { Open(2, C(K), N(5), N(10), N(9), N(6), N(7)); g.Sit(0, 0); g.Sit(1, 1); Bet(0, 1000); Bet(1, 100); Go(TwentyPhase.Turns); g.Leave(0); Assert.AreEqual(10000, people[0].Chips); Assert.IsTrue(T.Seats[0].Empty); Assert.AreEqual(1, T.Turn); }
        [Test] public void Close_RefundsEveryone_AndEmptiesTheTable() { Open(2, C(K), N(5), N(10), N(9), N(6), N(7)); g.Sit(0, 0); g.Sit(1, 1); Bet(0, 1000); Bet(1, 100); Go(TwentyPhase.Turns); g.Close(); Assert.AreEqual(TwentyPhase.Idle, T.Phase); Assert.IsFalse(T.Anyone); foreach (var p in people) Assert.AreEqual(10000, p.Chips); }
        [Test] public void LastOneLeaves_TableGoesQuiet() { Open(1); g.Sit(0, 0); g.Do(0, TwentyAct.Rise); Assert.AreEqual(TwentyPhase.Idle, T.Phase); g.Tick(1); Assert.AreEqual(TwentyPhase.Idle, T.Phase); }
        [Test] public void SlowOnes_AreNotWaitedForForever()
        {
            Open(2); g.Sit(0, 0); g.Sit(1, 1); Bet(0, 100); Go(TwentyPhase.Deal, TwentyOne.BetWait + 1); Assert.IsFalse(T.Seats[1].Playing, "没按好了的这手不算他"); for (int i = 0; i < 2000 && T.Phase != TwentyPhase.Pay; i++) g.Tick(.05f); Assert.AreEqual(TwentyPhase.Pay, T.Phase, "一直不动就当他停牌");
        }
        [Test] public void Alone_NobodyHurriesYou() { Open(1, C(K), N(10), N(6), N(9)); g.Sit(0, 0); Bet(0, 100); Go(TwentyPhase.Turns); for (int i = 0; i < 2000; i++) g.Tick(.05f); Assert.AreEqual(TwentyPhase.Turns, T.Phase); Assert.AreEqual(0, T.Left); }
        [Test] public void Stools_OnePersonEach() { Open(6); Assert.IsTrue(g.Sit(0, 3)); Assert.IsFalse(g.Sit(1, 3)); Assert.IsFalse(g.Sit(0, 4), "先起来再换"); Assert.IsFalse(g.Sit(1, 6)); Assert.IsFalse(g.Sit(9, 1), "不在房间里"); g.SeatAll(people.Select(p => p.Peer)); Assert.AreEqual(6, T.Seats.Count(s => !s.Empty)); Assert.AreEqual(6, T.Seats.Select(s => s.Peer).Distinct().Count()); }

        [Test] public void Snapshot_RoundTrips_AndHidesTheHole()
        {
            Open(2, C(K), N(8), N(10, 1), N(9), N(8, 1), N(7)); people[1].Debt = 2000; g.Sit(0, 0); g.Sit(1, 5); Bet(0, 1000); Bet(1, 300); Go(TwentyPhase.Turns); Do(0, TwentyAct.Stand); for (int i = 0; i < 40 && T.Turn != 5; i++) g.Tick(.05f); Do(1, TwentyAct.Split); Free(); var w = new WireWriter(); T.Write(w, people); CollectionAssert.Contains(T.House, Poker.Hidden); var purse = new Dictionary<int, (int, int)>(); var r = new WireReader(w.ToArray()); var t = TwentyTable.Read(r, (p, c, d) => purse[p] = (c, d)); Assert.AreEqual(0, r.Left);
            Assert.AreEqual(T.Phase, t.Phase); Assert.AreEqual(5, t.Turn); CollectionAssert.AreEqual(T.House, t.House); Assert.AreEqual(2, t.Seats[5].Hands.Count); CollectionAssert.AreEqual(T.Seats[5].Hands[1].Cards, t.Seats[5].Hands[1].Cards); Assert.AreEqual(1000, t.Seats[0].Staked); Assert.AreEqual((9400, 2000), purse[1]); Assert.IsTrue(t.Seats[2].Empty); Assert.AreEqual(5, t.ChairOf(1));
            var bad = w.ToArray(); bad[0] = 99; Assert.Throws<WireException>(() => TwentyTable.Read(new WireReader(bad), null)); Assert.Throws<WireException>(() => TwentyTable.Read(new WireReader(bad.Take(9).ToArray()), null));
        }
        /// <summary>乱打几千手：钱永远对得上，不会卡住，庄家不到 17 不停、过了 17 不要。</summary>
        /// <summary>推上桌的注还不算输：手边加桌上，从押注到庄家亮牌都不变，结账那一下正好变这一手的输赢。积分板照它写。</summary>
        [Test] public void OnTable_UntilPaid()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                Open(2); var r = new Random(seed); g = new TwentyOne(p => people.FirstOrDefault(x => x.Peer == p), n => r.Next(n)); g.Sit(0, 0); g.Sit(1, 1); int Has(int i) => people[i].Chips + T.OnTable(i); Assert.AreEqual(0, T.OnTable(0)); g.Do(0, TwentyAct.Bet, 3000); Assert.AreEqual(10000, Has(0), "还没押定"); g.Do(0, TwentyAct.Ready); Bet(1, 100); Go(TwentyPhase.Deal); Assert.AreEqual(3000, T.OnTable(0)); Assert.AreEqual(7000, people[0].Chips); Assert.AreEqual(0, T.OnTable(9));
                for (int i = 0; i < 4000 && T.Phase != TwentyPhase.Pay; i++) { Assert.AreEqual(10000, Has(0)); Assert.AreEqual(10000, Has(1)); foreach (int p in new[] { 0, 1 }) if (!g.Do(p, TwentyAct.NoInsure) && !g.Do(p, TwentyAct.Double)) g.Do(p, TwentyAct.Stand); g.Tick(.1f); }
                Assert.AreEqual(TwentyPhase.Pay, T.Phase); Assert.AreEqual(10000 + T.Seats[0].Won, Has(0)); Assert.AreEqual(people[0].Chips, Has(0)); Assert.AreEqual(10000 + T.Seats[1].Won, Has(1));
            }
        }
        [Test] public void ThousandsOfHands_MoneyAddsUp()
        {
            Open(6); var r = new Random(5); int hands = 0; int[] before = new int[6]; for (int step = 0; step < 400000 && hands < 2000; step++)
            {
                var was = T.Phase; g.Tick(.3f); foreach (var x in people) { Assert.LessOrEqual(x.Debt, Chips.Loan, "只借一次"); if (Chips.Broke(x) && T.ChairOf(x.Peer) < 0) x.Chips += 10000; } int p = r.Next(6), chips = people[p].Chips; int total = people.Sum(x => x.Worth) + T.Seats.Sum(s => T.Phase == TwentyPhase.Pay ? 0 : s.Staked); Assert.GreaterOrEqual(people.Min(x => x.Chips), 0);
                if (was != TwentyPhase.Pay && T.Phase == TwentyPhase.Pay) { hands++; int h = T.HouseTotal; if (T.Seats.Any(s => s.Hands.Any(x => !x.Bust) && !s.Natural)) { Assert.GreaterOrEqual(h, 17); if (T.House.Count > 2) Assert.Less(Poker.Total(T.House.Take(T.House.Count - 1)), 17); } }
                switch (r.Next(14)) { case 0: g.Do(p, TwentyAct.Sit, r.Next(6)); break; case 1: if (r.Next(12) == 0) g.Do(p, TwentyAct.Rise); break; case 2: g.Do(p, TwentyAct.Bet, r.Next(20) * 100); break; case 3: case 4: case 5: g.Do(p, TwentyAct.Ready); break; case 6: g.Do(p, TwentyAct.Double); break; case 7: g.Do(p, TwentyAct.Split); break; case 8: g.Do(p, r.Next(2) == 0 ? TwentyAct.Insure : TwentyAct.NoInsure); break; case 9: case 10: g.Do(p, TwentyAct.Stand); break; default: if (T.Now != null && T.Now.Total < 16) g.Do(p, TwentyAct.Hit); break; }
                if (T.Phase != TwentyPhase.Pay && was == T.Phase) Assert.AreEqual(total, people.Sum(x => x.Worth) + T.Seats.Sum(s => s.Staked), "桌上和手边加起来不能变");
            }
            Assert.GreaterOrEqual(hands, 2000);
        }
    }
}
