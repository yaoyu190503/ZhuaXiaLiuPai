using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.Hands
{
    public class HandsModelTests
    {
        const HandSide L = HandSide.Left, R = HandSide.Right;
        const HandAction Smoke = HandAction.Smoke, Chin = HandAction.TouchChin, Low = HandAction.LowerHand, Nape = HandAction.TouchNape;

        static HandsModel New(int n = 7) => new HandsModel(CardCatalog.BuildDeck().Take(n), 0);
        static void Pick(HandsModel m, int index, double t) { Assert.IsTrue(m.BeginTouch(m.Hand[index].Id, L, t)); m.EndTouch(false, t); }
        static void Play(HandsModel m, int index, double t) { Assert.IsTrue(m.BeginTouch(m.Hand[index].Id, R, t), m.TopText()); m.BeginDrag(t); m.EndTouch(true, t + .1); }
        /// <summary>牌既不少也不多，而且正夹着的牌一定还算在手里。</summary>
        static void Check(HandsModel m)
        {
            var all = m.Hand.Concat(m.Hidden).Concat(m.Played).Select(c => c.Id).ToList();
            Assert.AreEqual(m.Total, all.Count); Assert.AreEqual(m.Total, all.Distinct().Count());
            Assert.IsFalse(m[L].Card != null && m[R].Card != null, "两只手都夹着牌");
            foreach (var s in new[] { L, R }) if (m[s].Card != null) { Assert.IsTrue(m.Hand.Contains(m[s].Card)); Assert.AreEqual(s, m.Carrying); }
            if (m.Carrying.HasValue) Assert.IsNotNull(m[m.Carrying.Value].Card);
            Assert.IsFalse(m.IsSmoking(L) && !m[L].Stop.HasValue && m.IsSmoking(R) && !m[R].Stop.HasValue, "同时有两支烟");
        }

        [Test] public void TwoHands_KeepTheirOwnClocks()
        {
            var m = New(); Pick(m, 2, 0); var card = m.Selected;
            Assert.IsTrue(m.Press(R, Nape, true, 1)); m.Step(1.5); float before = m.Progress(R);
            Assert.IsTrue(m.Press(L, Low, false, 1.5)); Assert.AreEqual(before, m.Progress(R), 1e-6); Assert.AreEqual(1.0, m[R].Start, 1e-9); Assert.AreSame(card, m[R].Card);
            m.Step(2.0); Assert.AreEqual(.5f, m.Progress(R), 1e-4); Assert.AreEqual(.25f, m.Progress(L), 1e-4);
            m.Release(L, Low, 2.2); m.Step(2.5); Assert.AreEqual(HandPhase.Holding, m.Phase(L)); Assert.AreEqual(.75f, m.Progress(R), 1e-4);
            m.Step(3.0); Assert.AreEqual(1, m.Hidden.Count); Assert.AreSame(card, m.Hidden[0]); Check(m);
        }

        [Test] public void Phases_FollowTheClock()
        {
            var m = New(); Pick(m, 0, 0); m.Press(L, Low, true, 0);
            Assert.AreEqual(HandPhase.Exposed, m.Phase(L)); Assert.IsTrue(m.IsCatchable(L), "一按下就算在藏牌"); m.Step(.3); Assert.IsTrue(m.IsCatchable(L)); Assert.IsFalse(m.IsCatchable(R));
            m.Step(1.99); Assert.AreEqual(HandPhase.Exposed, m.Phase(L)); Assert.AreEqual(0, m.Hidden.Count);
            m.Step(2.0); Assert.AreEqual(HandPhase.Settled, m.Phase(L)); Assert.IsFalse(m.IsCatchable(L)); Assert.AreEqual(1, m.Hidden.Count);
            m.Release(L, Low, 2.5); Assert.AreEqual(HandPhase.Returning, m.Phase(L)); m.Step(2.63); Assert.AreEqual(HandPhase.Holding, m.Phase(L)); Check(m);
        }

        [Test] public void LettingGoEarly_StillCounts_UntilTheCardIsBack()
        {
            var m = New(); Pick(m, 0, 0); m.Press(R, Nape, true, 0); m.Release(R, Nape, .8); m.Step(.88); Assert.IsTrue(m.IsCatchable(R), "牌还没回到牌扇"); m.Step(1); Assert.IsFalse(m.IsCatchable(R)); Assert.AreEqual(7, m.Hand.Count);
            m.Press(R, Chin, true, 2); m.Press(L, Nape, false, 2); m.Step(3); Assert.IsFalse(m.IsCatchable(R) || m.IsCatchable(L), "摸下巴带牌和空手演不算"); Check(m);
        }

        [Test] public void HidesOnlyAfterTwoFullSeconds([Values(HandAction.LowerHand, HandAction.TouchNape)] HandAction a)
        {
            var m = New(); Pick(m, 3, 0); m.Press(R, a, true, 0); m.Release(R, a, 1.98); m.Step(3); Assert.AreEqual(7, m.Hand.Count); Assert.AreEqual(0, m.Hidden.Count); Assert.IsNull(m.Carrying);
            Assert.IsNotNull(m.Selected); m.Press(R, a, true, 4); m.Release(R, a, 6.01); Assert.AreEqual(6, m.Hand.Count); Assert.AreEqual(1, m.Hidden.Count); Assert.IsNull(m.Selected); Check(m);
        }

        [Test] public void Chin_NeverHides() { var m = New(); Pick(m, 1, 0); Assert.IsTrue(m.Press(L, Chin, true, 0)); m.Step(9); Assert.AreEqual(0, m.Hidden.Count); Assert.IsNotNull(m[L].Card); m.Release(L, Chin, 9); m.Step(9.2); Assert.AreEqual(7, m.Hand.Count); Check(m); }

        [Test] public void LastCard_CannotHide_ButCanActOrPlay()
        {
            var m = New(1); Pick(m, 0, 0);
            Assert.IsFalse(m.Press(L, Low, true, 0)); Assert.AreEqual("末张不能藏，请把它拖到桌面打出", m.TopText()); Assert.IsFalse(m.Press(R, Nape, true, 0));
            Assert.IsTrue(m.Press(L, Chin, true, 0)); m.Release(L, Chin, 1); m.Step(2); Assert.IsTrue(m.Press(L, Low, false, 2)); m.Release(L, Low, 3); m.Step(4);
            Play(m, 0, 4); m.Step(8); Assert.AreEqual(0, m.Hand.Count); Assert.AreEqual(1, m.Played.Count); Assert.AreEqual("练习结束，按 R 重置", m.TopText()); Check(m);
        }

        [Test] public void OneCard_OnlyInOneHand()
        {
            var m = New(); Pick(m, 0, 0); m.Press(L, Nape, true, 0); Assert.IsFalse(m.Press(R, Low, true, .3)); Assert.AreEqual("一张牌只能由一只手拿着，另一只手可空手做动作", m.TopText());
            Assert.IsFalse(m.BeginTouch(m.Hand[3].Id, R, .4)); Assert.IsTrue(m.Press(R, Low, false, .5)); Check(m);
        }

        [Test] public void NeedsASelectedCard() { var m = New(); Assert.IsFalse(m.Press(R, Low, true, 0)); Assert.AreEqual("先点击一张牌，再按 Shift 加动作键", m.TopText()); }

        [Test] public void SameHand_IsNotRestartedByOtherKeys()
        {
            var m = New(); m.Press(L, Low, false, 0); m.Step(.5); Assert.IsFalse(m.Press(L, Nape, false, .5)); m.Release(L, Nape, .6); Assert.IsNull(m[L].Stop); Assert.AreEqual(Low, m[L].Action);
            Assert.IsFalse(m.Press(L, Low, false, .7)); Assert.AreEqual(0, m[L].Start);
        }

        [Test] public void ReleaseTakes120ms_AndCanBeCaughtHalfway()
        {
            var m = New(); Pick(m, 0, 0); m.Press(R, Low, true, 0); m.Release(R, Low, 1); m.Step(1.06); float mid = m.Progress(R); Assert.AreEqual(.25f, mid, 1e-3); var card = m[R].Card;
            Assert.IsTrue(m.Press(R, Low, true, 1.06)); Assert.AreEqual(mid, m.Progress(R), 1e-3); Assert.AreSame(card, m[R].Card);
            m.Step(2.06); Assert.AreEqual(.625f, m.Progress(R), 1e-3); m.Step(3.05); Assert.AreEqual(0, m.Hidden.Count); m.Step(3.07); Assert.AreEqual(1, m.Hidden.Count); Check(m);
        }

        [Test] public void Halfway_DifferentActionOrDifferentCarry_Waits() { var m = New(); Pick(m, 0, 0); m.Press(R, Low, true, 0); m.Release(R, Low, 1); Assert.IsFalse(m.Press(R, Low, false, 1.05)); Assert.IsFalse(m.Press(R, Nape, true, 1.06)); m.Step(1.13); Assert.IsTrue(m.Press(R, Nape, false, 1.13)); Check(m); }

        [Test] public void OnlyOneCigarette()
        {
            var m = New(); Assert.IsTrue(m.Press(L, Smoke, false, 0)); m.Step(3); Assert.AreEqual(HandPhase.Smoking, m.Phase(L)); Assert.AreEqual("抽烟", m.PhaseText(L));
            Assert.IsFalse(m.Press(R, Smoke, false, 3)); Assert.AreEqual("先松开 W，再换手抽烟", m.TopText());
            Assert.IsFalse(m.Press(L, Low, false, 3)); Assert.AreEqual("左手正在抽烟，松开 W 放下", m.TopText());
            m.Release(L, Smoke, 4); Assert.IsTrue(m.Press(R, Smoke, false, 4.05)); m.Step(4.2); Assert.IsFalse(m.IsSmoking(L)); Assert.IsTrue(m.IsSmoking(R)); Assert.AreEqual(2, m.Stats().Smokes);
            m.Press(L, Low, false, 5); m.Press(L, Smoke, false, 5.1); Assert.AreEqual("左手正忙，请用另一只手", m.TopText()); Check(m);
        }

        [Test] public void SmokingHand_DoesNotDisturbTheOther()
        {
            var m = New(); Pick(m, 4, 0); m.Press(L, Smoke, false, 0); m.Step(2.5); m.Press(R, Low, true, 2.5); m.Release(L, Smoke, 3.5); m.Step(3.7); m.Press(L, Smoke, false, 3.7); m.Step(4.5); Assert.AreEqual(1, m.Hidden.Count); Check(m);
        }

        [Test] public void Pocket_FillsTheMomentTheSecondHandPicksUp()
        {
            var m = New(); Pick(m, 0, 0); m.Press(L, Smoke, false, 0); m.Step(3); Assert.AreEqual(0, m.Pocket);
            m.Press(R, Nape, true, 3); m.Step(3.08); Assert.Greater(m.Pocket, .4f); m.Step(3.17); Assert.AreEqual(1, m.Pocket);
            m.Release(R, Nape, 4); m.Step(4.04); Assert.Less(m.Pocket, .6f); m.Step(4.1); Assert.AreEqual(0, m.Pocket);
            m.Press(R, Low, false, 5); m.Step(5.2); Assert.AreEqual(1, m.Pocket); m.Release(L, Smoke, 5.2); m.Step(5.3); Assert.AreEqual(0, m.Pocket, "左手回来就接住");
        }

        [Test] public void Pocket_AlsoWhenDraggingWhileSmoking() { var m = New(); m.Press(R, Smoke, false, 0); m.Step(1); Assert.IsTrue(m.BeginTouch(m.Hand[0].Id, R, 1)); Assert.AreEqual(L, m.TouchSide); m.BeginDrag(1); m.Step(1.2); Assert.AreEqual(1, m.Pocket); m.EndTouch(false, 1.3); m.Step(2); Assert.AreEqual(0, m.Pocket); Check(m); }

        [Test] public void Drag_PlaysOrReturns()
        {
            var m = New(); var c = m.Hand[3]; m.BeginTouch(c.Id, R, 0); m.BeginDrag(0); m.EndTouch(false, .2); Assert.AreEqual(7, m.Hand.Count); Assert.AreSame(c, m.Selected); Assert.IsFalse(m.BeginTouch(c.Id, R, .3), "牌还在飞回来");
            m.Step(1); m.BeginTouch(c.Id, R, 1); m.BeginDrag(1); m.EndTouch(true, 1.2); Assert.AreEqual(6, m.Hand.Count); Assert.AreSame(c, m.Played[0]); Assert.AreEqual("正常出牌", m.PhaseText(R));
            Assert.IsFalse(m.Press(R, Low, false, 1.5)); Assert.IsTrue(m.Press(L, Low, false, 1.5)); m.Step(2.6); Assert.IsTrue(m.Press(R, Low, false, 2.6)); Check(m);
        }

        [Test] public void ClickOnlySelects() { var m = New(); int g = m.Hand[5].Id; m.BeginTouch(g, L, 0); m.EndTouch(false, .1); Assert.AreEqual(g, m.Selected.Id); Assert.AreEqual(7, m.Hand.Count); Assert.IsNull(m.Flight); }

        [Test] public void MashingOneKey_LosesNothing()
        {
            var m = New(); Pick(m, 0, 0); double t = 0;
            for (int i = 0; i < 400; i++) { t += .017 + (i % 7) * .02; m.Press(R, Nape, true, t); t += .013 + (i % 5) * .03; m.Release(R, Nape, t); Check(m); }
            m.Step(t + 1); Assert.AreEqual(7, m.Hand.Count); Assert.IsNull(m.Carrying);
        }

        [Test] public void ReleasingShift_BringsTheCardBack() { var m = New(); Pick(m, 0, 0); m.Press(L, Smoke, false, 0); m.Press(R, Low, true, 1); m.ReleaseShift(2); m.Step(2.2); Assert.AreEqual(HandAction.None, m[R].Action); Assert.IsTrue(m.IsSmoking(L)); Assert.AreEqual(7, m.Hand.Count); Check(m); }

        [Test] public void CancelAll_LetsGoOfEverything() { var m = New(); m.Press(L, Smoke, false, 0); m.BeginTouch(m.Hand[0].Id, R, 1); m.BeginDrag(1); m.CancelAll(1.5); m.Step(2); Assert.AreEqual(HandPhase.Holding, m.Phase(L)); Assert.IsNull(m.Touch); Assert.AreEqual(7, m.Hand.Count); Check(m); }

        [Test] public void Reset_GivesEverythingBack()
        {
            var m = New(); Play(m, 0, 0); m.Step(2); Pick(m, 0, 2); m.Press(L, Low, true, 2); m.Step(4.5); m.Press(R, Smoke, false, 4.5); m.Step(5); m.Reset(5);
            Assert.AreEqual(7, m.Hand.Count); Assert.AreEqual(0, m.Hidden.Count + m.Played.Count); Assert.AreEqual(HandPhase.Holding, m.Phase(L)); Assert.AreEqual(HandPhase.Holding, m.Phase(R)); Assert.AreEqual(0, m.Pocket); Assert.IsNull(m.Selected); Check(m);
        }

        [Test] public void Stats_CountTheActs() { var m = New(); m.Press(L, Low, false, 0); m.Release(L, Low, 1); m.Press(L, Low, false, 1.05); m.Release(L, Low, 2); m.Step(3); Play(m, 0, 3); m.Step(5); var s = m.Stats(); Assert.AreEqual(1, s.EmptyActs, "接着做不另算"); Assert.AreEqual(1, s.Played); Assert.AreEqual(6, s.Remaining); }

        [Test] public void FrameRate_DoesNotChangeTheResult()
        {
            HandsModel Run(double dt) { var m = New(); Pick(m, 0, 0); m.Press(R, Low, true, .1); m.Press(L, Smoke, false, .3); for (double t = .3; t < 2.6; t += dt) m.Step(t); m.Release(R, Low, 2.6); m.Step(4); return m; }
            foreach (double dt in new[] { .005, .1, .9 }) { var m = Run(dt); Assert.AreEqual(1, m.Hidden.Count); Assert.AreEqual(1, m.Progress(L), 1e-4); Assert.AreEqual(0, m.Pocket); }
        }

        [Test] public void RandomMash_KeepsEveryCard([Values(1, 2, 3, 4)] int seed)
        {
            var r = new Random(seed); var m = New(); var pile = new DrawPile(CardCatalog.BuildDeck().Skip(7)); double t = 0; var sides = new[] { L, R };
            for (int i = 0; i < 6000; i++)
            {
                t += r.NextDouble() * r.NextDouble() * 1.6; var s = sides[r.Next(2)]; var a = (HandAction)r.Next(1, 5);
                switch (r.Next(10))
                {
                    case 0: case 1: case 2: m.Press(s, a, r.Next(2) == 0, t); break;
                    case 3: case 4: m.Release(s, a, t); break;
                    case 5: if (m.Hand.Count > 0) m.BeginTouch(m.Hand[r.Next(m.Hand.Count)].Id, s, t); break;
                    case 6: m.BeginDrag(t); break;
                    case 7: m.EndTouch(r.Next(2) == 0, t, r.Next(5) == 0); break;
                    case 8: if (r.Next(4) == 0) m.ReleaseShift(t); else m.Step(t); break;
                    default: if (r.Next(60) == 0) { m.Reset(t); Assert.AreEqual(7, m.Hand.Count); Assert.AreEqual(73, pile.Count, "摸来的都还回去"); } else if (r.Next(25) == 0) { int n = m.Hand.Count; Assert.AreSame(m.Draw(pile), m.Hand[n]); } else if (r.Next(12) == 0) m.CancelAll(t); break;
                }
                Check(m); Assert.AreEqual(80, m.Total + pile.Count); foreach (var x in sides) { Assert.That(m.Progress(x), Is.InRange(0f, 1f)); m.PhaseText(x); m.TipText(x); m.Meter(x); } m.TopText();
                if (m.Hand.Count == 0 && m.Hidden.Count > 0 && m.Played.Count == 0) Assert.Fail("把最后一张也藏了");
            }
        }

        [Test] public void Performer_ActsOnBothHandsWithoutLosingCards()
        {
            var m = New(); var p = new HandsPerformer(m, 7); var seen = new HashSet<string>(); int hidden = 0;
            for (double t = 0; t < 240; t += .05) { p.Tick(t); Check(m); hidden = Math.Max(hidden, m.Hidden.Count); foreach (var s in new[] { L, R }) seen.Add(s + "/" + m[s].Action + "/" + m[s].Carry); Assert.GreaterOrEqual(m.Hand.Count, 1); }
            Assert.Greater(hidden, 1); Assert.AreEqual(16, seen.Count, string.Join(" ", seen));
        }
    }
}
