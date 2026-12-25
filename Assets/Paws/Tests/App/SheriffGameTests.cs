using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.App
{
    /// <summary>抓人规则：什么时候吹哨算数、所有人收手、指人判对错。只测逻辑，不建画面。</summary>
    public class SheriffGameTests
    {
        const HandAction Smoke = HandAction.Smoke, Chin = HandAction.TouchChin; const float Dt = 1f / 60;
        Dictionary<int, HandsModel> hands; SheriffGame g; DrawPile pile;

        [SetUp] public void Up() { var deck = CardCatalog.BuildDeck(); hands = Enumerable.Range(0, 4).ToDictionary(i => i, i => new HandsModel(deck.GetRange(i * 7, 7))); pile = new DrawPile(deck.Skip(28)); g = new SheriffGame(hands, 0, pile) { PassBadge = false }; }
        void EveryCardOnce() => Assert.AreEqual(90, hands.Values.SelectMany(h => h.Hand.Concat(h.Hidden).Concat(h.Played)).Concat(pile.Cards).Select(c => c.Id).Distinct().Count(), "90 张牌，一张不多一张不少");
        void Run(float s) { for (int i = 0; i < (int)System.Math.Round(s / Dt); i++) { g.Step(Dt); foreach (var h in hands.Values) h.Step(h.Now + Dt); } }
        static void Carry(HandsModel m, HandAction a = Chin) { Assert.IsTrue(m.BeginTouch(m.Hand[2].Id, m.Now)); m.EndTouch(false, m.Now); Assert.IsTrue(m.Press(a, true, m.Now), m.TopText()); }
        void ToPointing() { Run(SheriffTiming.ShoutSeconds + .05f); Assert.AreEqual(SheriffPhase.Pointing, g.Phase); }
        SheriffVerdict Judge(int seat) { Assert.IsTrue(g.Blow(0)); ToPointing(); Assert.IsTrue(g.Accuse(seat)); return g.Verdict; }

        // 一按下就算，藏好以后才算不了
        [TestCase(Smoke, 0, SheriffVerdict.Right)] [TestCase(Chin, .05f, SheriffVerdict.Right)] [TestCase(Chin, 1.3f, SheriffVerdict.Right)] [TestCase(Smoke, 1.7f, SheriffVerdict.Right)]
        [TestCase(Chin, 1.93f, SheriffVerdict.Right)] [TestCase(Smoke, 2.1f, SheriffVerdict.Wrong)]
        public void CountsFromThePress_UntilHidden(HandAction a, float at, SheriffVerdict want) { Carry(hands[2], a); Run(at); Assert.AreEqual(want, Judge(2)); Assert.AreEqual(at > 2 ? 1 : 0, hands[2].Hidden.Count); }

        /// <summary>抬起牌马上松手，半秒内吹哨都抓得到，牌回到他手里；过了半秒就晚了。</summary>
        [Test] public void LettingGo_IsStillCaught_ForHalfASecond([Values(.05f, .8f, 1.4f)] float held, [Values(.05f, .25f, .45f, .55f)] float after)
        {
            var m = hands[2]; Carry(m); Run(held); m.Release(Chin, true, m.Now); Run(after); Assert.AreEqual(after < .5f ? SheriffVerdict.Right : SheriffVerdict.Wrong, Judge(2)); Assert.AreEqual(7, m.Hand.Count); Assert.AreEqual(0, m.Hidden.Count); EveryCardOnce();
        }

        /// <summary>抓对了，那张牌要回到他自己手里。联机时哨声往回补一点，刚藏完的也要收回来。</summary>
        [TestCase(1f, 0, SheriffVerdict.Right)] [TestCase(2.1f, .35, SheriffVerdict.Right)] [TestCase(2.1f, 0, SheriffVerdict.Wrong)] [TestCase(2.6f, .35, SheriffVerdict.Wrong)]
        public void Caught_CardGoesBackToTheirHand(float at, double late, SheriffVerdict want)
        {
            var m = hands[2]; int id = m.Hand[2].Id; Carry(m); Run(at); Assert.IsTrue(g.Blow(0, late)); ToPointing(); g.Accuse(2); Assert.AreEqual(want, g.Verdict); bool back = want == SheriffVerdict.Right; Assert.AreEqual(back ? id : 0, g.Returned); Assert.AreEqual(back, m.Hand.Any(c => c.Id == id)); Assert.AreEqual(back ? 7 : 6, m.Hand.Count); Assert.AreEqual(back ? 0 : 1, m.Hidden.Count); EveryCardOnce();
            Run(SheriffTiming.VerdictSeconds + SheriffTiming.PassSeconds + .1f); Assert.AreEqual(0, g.Returned); Assert.AreEqual(back ? 7 : 6, m.Hand.Count);
        }

        [Test] public void EmptyHands_AreInnocent()
        {
            hands[1].Press(Chin, false, 0); Run(1.2f); Assert.AreEqual(SheriffVerdict.Wrong, Judge(1)); Run(5); hands[3].Press(Smoke, false, hands[3].Now); Run(3); Assert.AreEqual(SheriffVerdict.Wrong, Judge(3));
        }
        [Test] public void PointingAtSomeoneElse_IsWrong_EvenWhenAnotherWasHiding() { Carry(hands[2]); Run(1); Assert.AreEqual(SheriffVerdict.Wrong, Judge(1)); }
        [Test] public void TwoHidingAtOnce_EitherIsRight() { Carry(hands[2]); Carry(hands[3], Smoke); Run(1); Assert.AreEqual(SheriffVerdict.Right, Judge(3)); }

        [Test] public void Whistle_SendsEveryHandHome_AndHoldsThem()
        {
            Carry(hands[2]); hands[0].Press(Smoke, false, 0); hands[1].Press(Chin, false, 0); hands[3].BeginTouch(hands[3].Hand[0].Id, 0); hands[3].BeginDrag(0); Run(1);
            Assert.IsTrue(g.Blow(0)); Run(.6f);
            foreach (var h in hands.Values)
            {
                Assert.IsTrue(h.Frozen); Assert.AreEqual(7, h.Hand.Count, "牌都还在手里"); Assert.IsNull(h.Touch); Assert.IsNull(h.Flight); Assert.IsNull(h.Hiding);
                Assert.AreEqual(HandPhase.Holding, h.Phase); foreach (var a in new[] { Smoke, Chin }) Assert.IsFalse(h.Press(a, false, h.Now), "定住时不能动");
                Assert.IsFalse(h.BeginTouch(h.Hand[0].Id, h.Now));
            }
            Run(SheriffTiming.ShoutSeconds); g.Accuse(1); Run(SheriffTiming.VerdictSeconds + .05f); Assert.AreEqual(SheriffPhase.Watching, g.Phase); Assert.IsTrue(hands[1].Press(Chin, false, hands[1].Now), "判完以后又能动");
        }
        [Test] public void AlreadyHiddenAndPlayedCards_StayWhereTheyAre()
        {
            var m = hands[2]; Carry(m); Run(2.1f); m.Release(Chin, true, m.Now); Run(.6f); m.BeginTouch(m.Hand[0].Id, m.Now); m.BeginDrag(m.Now); m.EndTouch(true, m.Now); g.Blow(0); Run(.5f); Assert.AreEqual(1, m.Hidden.Count); Assert.AreEqual(1, m.Played.Count); Assert.AreEqual(5, m.Hand.Count);
        }

        [Test] public void OnlyTheSheriff_OnlyOnce_AndOnlyWhilePointing()
        {
            Assert.IsFalse(g.Blow(1)); Assert.IsFalse(g.Accuse(1)); Assert.IsTrue(g.Blow(0)); Assert.IsFalse(g.Blow(0)); Assert.IsFalse(g.Accuse(1), "哨声还没完，不能指"); ToPointing(); Assert.IsFalse(g.Accuse(0), "不能指自己"); Assert.IsFalse(g.Accuse(9)); Assert.IsFalse(g.Appoint(1));
            g.AimAt(2); Assert.AreEqual(2, g.Aim); g.AimAt(0); Assert.AreEqual(-1, g.Aim); Assert.IsTrue(g.Accuse(1)); Assert.IsFalse(g.Accuse(2), "指了就不能改"); Assert.AreEqual(1, g.Target);
        }
        [Test] public void Wrong_WaitsTwoSeconds_RightDoesNot()
        {
            Assert.AreEqual(SheriffVerdict.Wrong, Judge(1)); Run(SheriffTiming.VerdictSeconds + .05f); Assert.IsFalse(g.CanBlow(0)); Run(1.8f); Assert.IsFalse(g.CanBlow(0)); Run(.3f); Assert.IsTrue(g.CanBlow(0));
            Carry(hands[2]); Run(1); Assert.AreEqual(SheriffVerdict.Right, Judge(2)); Run(SheriffTiming.VerdictSeconds + .05f); Assert.IsTrue(g.CanBlow(0)); Assert.AreEqual(7, hands[2].Hand.Count, "牌退回手里");
        }
        [Test] public void Wrong_DrawsOne_AndKeepsTheBadge()
        {
            g.PassBadge = true; var top = pile.Cards.Last(); Judge(1); Assert.AreEqual(1, g.Fined); Assert.AreSame(top, hands[0].Hand.Last()); Assert.AreEqual(8, hands[0].Hand.Count); Assert.AreEqual(61, pile.Count); Assert.IsTrue(hands.Where(h => h.Key != 0).All(h => h.Value.Hand.Count == 7)); EveryCardOnce();
            Run(5); Assert.AreEqual(0, g.Sheriff); Assert.IsTrue(hands[0].BeginTouch(top.Id, hands[0].Now), "摸来的牌能照常用"); hands[0].BeginDrag(hands[0].Now); hands[0].EndTouch(true, hands[0].Now); Assert.AreEqual(7, hands[0].Hand.Count); EveryCardOnce();
        }
        [Test] public void RightOrNobody_DrawsNothing()
        {
            Carry(hands[2]); Run(1); Judge(2); Assert.AreEqual(0, g.Fined); Run(5); g.Blow(0); Run(SheriffTiming.ShoutSeconds + SheriffTiming.PointSeconds + .1f); Assert.AreEqual(SheriffVerdict.NoOne, g.Verdict); Assert.AreEqual(0, g.Fined); Assert.AreEqual(7, hands[0].Hand.Count); Assert.AreEqual(62, pile.Count);
        }
        [Test] public void EmptyPile_OrFineOff_DrawsNothing() { g.FineCards = 0; Judge(1); Assert.AreEqual(62, pile.Count); Run(5); g.FineCards = 1; while (pile.Take() != null) { } Assert.AreEqual(SheriffVerdict.Wrong, Judge(1)); Assert.AreEqual(0, g.Fined); Assert.AreEqual(7, hands[0].Hand.Count); }
        /// <summary>抓对以后先别警徽，别好了才换警长、大家才能动。指错和没指人没有这一步。</summary>
        [Test] public void Passing_ComesBeforeTheNewSheriff()
        {
            g.PassBadge = true; var seen = new List<SheriffPhase>(); g.Changed += seen.Add; Carry(hands[2]); Run(1); Judge(2); Run(SheriffTiming.VerdictSeconds + .05f); Assert.AreEqual(SheriffPhase.Passing, g.Phase); Assert.AreEqual(0, g.Sheriff); Assert.AreEqual(2, g.Target); Assert.AreEqual(-1, g.Aim, "手已经放下了"); foreach (var h in hands.Values) Assert.IsTrue(h.Frozen); Assert.IsFalse(g.CanBlow(0)); Assert.IsFalse(g.CanBlow(2)); Assert.IsFalse(g.Appoint(1), "别到一半不能换人");
            Run(SheriffTiming.PassSeconds); Assert.AreEqual(SheriffPhase.Watching, g.Phase); Assert.AreEqual(2, g.Sheriff); Assert.AreEqual(-1, g.Target); foreach (var h in hands.Values) Assert.IsFalse(h.Frozen); CollectionAssert.AreEqual(new[] { SheriffPhase.Shout, SheriffPhase.Pointing, SheriffPhase.Verdict, SheriffPhase.Passing, SheriffPhase.Watching }, seen); EveryCardOnce();
        }
        [Test] public void NobodyPointed_RunsOut() { g.Blow(0); ToPointing(); g.AimAt(1); Run(SheriffTiming.PointSeconds + .05f); Assert.AreEqual(SheriffVerdict.NoOne, g.Verdict); Assert.AreEqual(-1, g.Target); Run(SheriffTiming.VerdictSeconds + .05f); Assert.IsFalse(hands[1].Frozen); Assert.IsFalse(g.CanBlow(0)); }
        [Test] public void Badge_StaysUnlessPassingIsOn([Values(false, true)] bool pass)
        {
            g.PassBadge = pass; Judge(1); Run(5); Assert.AreEqual(0, g.Sheriff, "指错了不换人"); Carry(hands[2]); Run(1); Judge(2); Run(SheriffTiming.VerdictSeconds + (pass ? SheriffTiming.PassSeconds : 0) + .05f); Assert.AreEqual(pass ? 2 : 0, g.Sheriff); Assert.AreEqual(pass, g.CanBlow(2));
        }
        [Test] public void OldEvidence_DoesNotLeakIntoTheNextWhistle() { Carry(hands[2]); Run(1); Judge(2); Run(4); Assert.AreEqual(SheriffVerdict.Wrong, Judge(2)); }

        /// <summary>陪练当警长，和一桌陪练玩 20 分钟：会抓对也会抓错，从不卡住，也不会指自己。</summary>
        [Test] public void BotSheriff_PlaysOn([Values(false, true)] bool pass)
        {
            g.PassBadge = pass; var held = new HashSet<int>(); g.Appoint(1); var bot = new SheriffBot(g, 5); var cast = hands.Values.Select((h, i) => new HandsPerformer(h, i * 7919 + 17)).ToList(); int right = 0, wrong = 0, blown = 0; float since = 0, longest = 0; int most = 0;
            g.Changed += p => { if (p == SheriffPhase.Shout) { blown++; longest = System.Math.Max(longest, since); since = 0; } if (p == SheriffPhase.Verdict) { Assert.AreNotEqual(g.Sheriff, g.Target); Assert.AreNotEqual(SheriffVerdict.NoOne, g.Verdict); if (g.Verdict == SheriffVerdict.Right) right++; else wrong++; } };
            const float dt = 1f / 30; for (int i = 0; i < 20 * 60 * 30; i++) { bot.Tick(dt); g.Step(dt); since += dt; held.Add(g.Sheriff); foreach (var c in cast) { var m = hands[cast.IndexOf(c)]; c.Tick(m.Now + dt); Assert.AreEqual(m.Total, m.Hand.Count + m.Hidden.Count + m.Played.Count); most = System.Math.Max(most, m.Hand.Count); } if (i % 300 == 0) EveryCardOnce(); }
            UnityEngine.Debug.Log($"PAWS 陪练警长 20 分钟：吹哨 {blown} 次，对 {right} 错 {wrong}，最长隔 {longest:F0} 秒，手里最多 {most} 张，牌堆剩 {pile.Count}"); Assert.Greater(right, 10); Assert.Greater(wrong, 5); Assert.Less(longest, 90); Assert.AreEqual(pass ? 4 : 1, held.Count, "警徽转过几个人");
        }
    }
}
