using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.Hands
{
    /// <summary>右手的规则：W、A 空手，S、D 藏牌；1.5 秒脱手，2 秒藏好；怎么乱按牌都不多不少。</summary>
    public class HandsModelTests
    {
        const HandAction Smoke = HandAction.Smoke, Chin = HandAction.TouchChin;

        static HandsModel New(int n = 7) => new HandsModel(CardCatalog.BuildDeck().Take(n), 0);
        static void Pick(HandsModel m, int index, double t) { Assert.IsTrue(m.BeginTouch(m.Hand[index].Id, t)); m.EndTouch(false, t); }
        static void Play(HandsModel m, int index, double t) { Assert.IsTrue(m.BeginTouch(m.Hand[index].Id, t), m.TopText()); m.BeginDrag(t); m.EndTouch(true, t + .1); }
        /// <summary>牌既不少也不多；夹着的、正往下掉的那张还算在手里，而且最多只有一张。</summary>
        static void Check(HandsModel m)
        {
            var all = m.Hand.Concat(m.Hidden).Concat(m.Played).Select(c => c.Id).ToList(); Assert.AreEqual(m.Total, all.Count); Assert.AreEqual(m.Total, all.Distinct().Count());
            Assert.IsFalse(m.Paw.Card != null && m.Falling != null, "手里夹着一张，又掉着一张"); if (m.Hiding != null) Assert.IsTrue(m.Hand.Contains(m.Hiding)); if (m.Paw.Card != null) Assert.IsTrue(m.Paw.Carry); Assert.IsFalse(m.Dragging && m.Paw.Card != null, "一只手拿了两张");
        }

        [Test] public void Hiding_LetsGoAtOneAndAHalf_AndIsDoneAtTwo([Values(Smoke, Chin)] HandAction a)
        {
            var m = New(); Pick(m, 2, 0); var card = m.Selected; Assert.IsTrue(m.Press(a, true, 0)); Assert.AreSame(card, m.Paw.Card); Assert.AreSame(card, m.Hiding, "一按下就算在藏"); Assert.AreEqual(HandPhase.Exposed, m.Phase);
            m.Step(1.49); Assert.AreSame(card, m.Paw.Card); Assert.IsNull(m.Falling); m.Step(1.5); Assert.IsNull(m.Paw.Card, "脱手了"); Assert.AreSame(card, m.Falling); Assert.AreEqual(a, m.FallFrom); Assert.IsTrue(m.IsCatchable, "掉的时候也抓得到"); Assert.AreEqual(7, m.Hand.Count);
            m.Step(1.99); Assert.AreEqual(0, m.Hidden.Count); m.Step(2.0); Assert.AreSame(card, m.Hidden.Single()); Assert.IsFalse(m.IsCatchable); Assert.AreEqual(HandPhase.Settled, m.Phase); Assert.AreEqual(1, m.Meter);
            m.Release(a, true, 2.5); Assert.AreEqual(HandPhase.Returning, m.Phase); m.Step(2.99); Assert.AreEqual(HandPhase.Returning, m.Phase); m.Step(3.01); Assert.AreEqual(HandPhase.Holding, m.Phase); Check(m);
        }
        [Test] public void LettingGo_BeforeTheDrop_BringsItBack()
        {
            var m = New(); Pick(m, 0, 0); m.Press(Chin, true, 0); m.Release(Chin, true, 1.45); m.Step(1.94); Assert.IsTrue(m.IsCatchable, "牌还没回到牌扇"); Assert.IsNull(m.Falling, "松了手就不会再掉"); m.Step(1.96); Assert.IsFalse(m.IsCatchable); m.Step(4); Assert.AreEqual(7, m.Hand.Count); Assert.IsNotNull(m.Selected); Check(m);
        }
        [Test] public void LettingGo_AfterTheDrop_StillHides()
        {
            var m = New(); Pick(m, 0, 0); m.Press(Smoke, true, 0); m.Release(Smoke, true, 1.55); m.Step(1.8); Assert.IsTrue(m.IsBusy, "手还在回来"); Assert.IsNotNull(m.Falling); Assert.IsFalse(m.BeginTouch(m.Hand[3].Id, 1.8), "掉完再拿下一张"); m.Step(2.01); Assert.AreEqual(1, m.Hidden.Count); m.Step(2.06); Assert.IsFalse(m.IsBusy); Check(m);
        }
        [Test] public void Punch_LandsOnce_AndTouchesNoCard()
        {
            var m = New(); var hits = new List<int>(); m.Landed += hits.Add; Pick(m, 1, 0); Assert.IsTrue(m.Punch(3, 1)); Assert.IsTrue(m.IsBusy); Assert.IsFalse(m.IsCatchable); Assert.AreEqual("揍人", m.PhaseText); m.Step(1 + HandTiming.PunchHit - .02); Assert.AreEqual(0, hits.Count); m.Step(1 + HandTiming.PunchHit); m.Step(1.5); CollectionAssert.AreEqual(new[] { 3 }, hits);
            Assert.IsFalse(m.Press(Chin, true, 1.5), "手还没回来"); m.Step(1 + HandTiming.PunchSeconds + .01); Assert.IsFalse(m.IsBusy); Assert.AreEqual(-1, m.Paw.Target); Assert.AreEqual(7, m.Hand.Count); Assert.IsTrue(m.Punch(2, 3)); m.Step(9); CollectionAssert.AreEqual(new[] { 3, 2 }, hits, "一步跨过去也只报一次"); Check(m);
        }
        [Test] public void Punch_WaitsForTheHand()
        {
            var m = New(); m.Press(Smoke, false, 0); m.Step(.5); Assert.IsFalse(m.Punch(1, .5), "先放下烟"); m.Step(.7); Assert.IsTrue(m.Punch(1, .7)); m.Step(2); Pick(m, 0, 2); m.Press(Chin, true, 2); Assert.IsFalse(m.Punch(1, 2.5)); Assert.IsNotNull(m.Paw.Card); m.Step(2.7); Assert.IsNotNull(m.Paw.Card, "藏牌没被打断"); m.Step(5); m.Release(Chin, true, 5); m.Step(6);
            m.Freeze(6); Assert.IsFalse(m.Punch(1, 6)); m.Thaw(); Assert.IsTrue(m.Punch(1, 6.5)); m.Freeze(6.6); m.Step(9); Assert.IsFalse(m.IsBusy); Check(m);
        }
        [Test] public void EmptyHanded_IsNeverHiding([Values(Smoke, Chin)] HandAction a) { var m = New(); Pick(m, 1, 0); Assert.IsTrue(m.Press(a, false, 0)); m.Step(1.6); Assert.IsFalse(m.IsCatchable); m.Step(9); Assert.AreEqual(0, m.Hidden.Count); m.Release(a, false, 9); m.Step(9.6); Assert.IsFalse(m.IsBusy); Assert.AreEqual(7, m.Hand.Count); Check(m); }

        [Test] public void LastCard_CannotHide_ButCanBePlayed()
        {
            var m = New(1); Pick(m, 0, 0); Assert.IsFalse(m.Press(Smoke, true, 0)); Assert.AreEqual("末张不能藏，请把它拖到桌面打出", m.TopText()); Assert.IsTrue(m.Press(Chin, false, 1)); m.Release(Chin, false, 2); m.Step(3);
            Play(m, 0, 3); m.Step(8); Assert.AreEqual(1, m.Played.Count); Assert.AreEqual("练习结束，按 R 重置", m.TopText()); Check(m);
        }
        [Test] public void Sheriff_CannotHide()
        {
            var m = New(); bool law = true; m.MayHide = () => !law; Pick(m, 0, 0); foreach (var a in new[] { Smoke, Chin }) { Assert.IsFalse(m.Press(a, true, 0)); StringAssert.Contains("警长不能藏牌", m.TopText()); }
            Assert.IsNull(m.Hiding); Assert.IsTrue(m.Press(Smoke, false, 1), "空手抽烟可以"); m.Release(Smoke, false, 2); m.Step(3); law = false; Assert.IsTrue(m.Press(Smoke, true, 3), "交出警徽以后又能藏"); Check(m);
        }
        [Test] public void NeedsASelectedCard() { var m = New(); Assert.IsFalse(m.Press(Chin, true, 0)); Assert.AreEqual("先点一张牌，再按 D", m.TopText()); }

        [Test] public void OtherKeys_DoNotRestart()
        {
            var m = New(); Pick(m, 0, 0); m.Press(Smoke, false, 0); m.Step(.5); Assert.IsFalse(m.Press(Chin, false, .5)); Assert.AreEqual("先松开 W", m.TopText()); Assert.IsFalse(m.Press(Smoke, true, .6), "空手抽烟到一半不能变出一张牌"); m.Release(Smoke, true, .6); Assert.IsNull(m.Paw.Stop, "松开的是别的键"); Assert.IsFalse(m.Press(Smoke, false, .7)); Assert.AreEqual(0, m.Paw.Start); Assert.IsNull(m.Hiding);
        }
        [Test] public void ReleaseTakesHalfASecond_AndCanBeCaughtAllTheWay()
        {
            var m = New(); Pick(m, 0, 0); m.Press(Chin, true, 0); m.Release(Chin, true, 1); m.Step(1.25); float mid = m.Progress; Assert.AreEqual(.25f, mid, 1e-3); var card = m.Paw.Card; Assert.IsTrue(m.IsCatchable); Assert.AreEqual("还没放回去，小心", m.TipText); Assert.IsFalse(m.Press(Chin, false, 1.25), "换成空手要等手回来"); Assert.IsFalse(m.Punch(1, 1.25), "揍人也要等"); Assert.IsFalse(m.BeginTouch(m.Hand[3].Id, 1.25), "出牌也要等"); Assert.AreEqual(mid, m.Progress, 1e-3, "这些都不能让手收得更快");
            Assert.IsTrue(m.Press(Chin, true, 1.25)); Assert.AreEqual(mid, m.Progress, 1e-3); Assert.AreSame(card, m.Paw.Card); m.Step(2.74); Assert.IsNull(m.Falling, "接着做也要重新等满 1.5 秒"); m.Step(2.76); Assert.IsNotNull(m.Falling); m.Step(3.26); Assert.AreEqual(1, m.Hidden.Count); Check(m);
        }
        /// <summary>抬起牌马上松手：不管按得多短，都要半秒才算放回去。</summary>
        [Test] public void QuickTap_StaysCatchableForHalfASecond([Values(Smoke, Chin)] HandAction a, [Values(0, .02, .3, 1.49)] double held)
        {
            var m = New(); Pick(m, 1, 0); var c = m.Selected; m.Press(a, true, 0); m.Release(a, true, held); float last = 1; for (double t = held; t < held + .49; t += .01) { m.Step(t); Assert.AreSame(c, m.Hiding, "松手后 " + (t - held) + " 秒"); Assert.LessOrEqual(m.Progress, last + 1e-4f); last = m.Progress; } m.Step(held + .51); Assert.IsNull(m.Hiding); Assert.IsFalse(m.IsBusy); Assert.AreEqual(7, m.Hand.Count); Assert.AreEqual(0, m.Hidden.Count); Check(m);
        }
        /// <summary>空手的动作收得一样慢，看收手快慢分不出真假。</summary>
        [Test] public void EmptyHand_ComesBackJustAsSlowly([Values(.3, 1.2)] double held)
        {
            float[] Back(bool carry) { var m = New(); Pick(m, 1, 0); m.Press(Smoke, carry, 0); m.Release(Smoke, carry, held); return Enumerable.Range(0, 55).Select(i => { m.Step(held + i * .01); return m.Progress; }).ToArray(); } CollectionAssert.AreEqual(Back(true), Back(false));
        }
        /// <summary>空着的手要出牌、要揍人时快收，不用干等半秒；从现在的位置接着收，不会跳。</summary>
        [Test] public void EmptyHand_HurriesWhenNeeded([Values(true, false)] bool punch, [Values(true, false)] bool letGo)
        {
            var m = New(); m.Press(Smoke, false, 0); m.Step(1); if (letGo) { m.Release(Smoke, false, 1); m.Step(1.2); } double t = m.Now; float was = Math.Min(m.Progress, .75f); if (punch) Assert.IsFalse(m.Punch(1, t)); else { Assert.IsTrue(m.BeginTouch(m.Hand[2].Id, t)); m.BeginDrag(t); Assert.IsFalse(m.Dragging); } Assert.AreEqual(was, m.Progress, 1e-3); m.Step(t + .04); Assert.IsTrue(m.IsBusy); Assert.Greater(m.Progress, 0); m.Step(t + HandTiming.RushSeconds + .01); Assert.IsFalse(m.IsBusy);
            if (punch) Assert.IsTrue(m.Punch(1, m.Now)); else { m.BeginDrag(m.Now); Assert.IsTrue(m.Dragging); m.EndTouch(true, m.Now); Assert.AreEqual(1, m.Played.Count); } Check(m);
        }

        [Test] public void Drag_PlaysOrReturns()
        {
            var m = New(); var c = m.Hand[3]; m.BeginTouch(c.Id, 0); m.BeginDrag(0); m.EndTouch(false, .2); Assert.AreEqual(7, m.Hand.Count); Assert.AreSame(c, m.Selected); Assert.IsFalse(m.BeginTouch(c.Id, .3), "牌还在飞回来");
            m.Step(1); m.BeginTouch(c.Id, 1); m.BeginDrag(1); m.EndTouch(true, 1.2); Assert.AreEqual(6, m.Hand.Count); Assert.AreSame(c, m.Played[0]); Assert.AreEqual("出牌", m.PhaseText); Assert.IsFalse(m.Press(Chin, false, 1.5)); m.Step(2.3); Assert.IsTrue(m.Press(Chin, false, 2.3)); Check(m);
        }
        /// <summary>抽着烟也能点牌、拖牌：真的拖起来时烟先放下，不用自己松键。</summary>
        [Test] public void Dragging_PutsTheCigaretteDownFirst()
        {
            var m = New(); m.Press(Smoke, false, 0); m.Step(3); Pick(m, 2, 3); Assert.IsFalse(m.Paw.Stop.HasValue, "点选不用手"); Assert.IsTrue(m.BeginTouch(m.Hand[4].Id, 3.1)); m.BeginDrag(3.1); Assert.IsFalse(m.Dragging); Assert.IsTrue(m.Paw.Stop.HasValue);
            m.BeginDrag(3.15); Assert.IsFalse(m.Dragging); m.BeginDrag(3.25); Assert.IsTrue(m.Dragging); Assert.IsFalse(m.IsSmoking); m.EndTouch(true, 3.5); Assert.AreEqual(1, m.Played.Count); Check(m);
        }
        [Test] public void HoldingACard_BlocksPickingAnother() { var m = New(); Pick(m, 0, 0); m.Press(Smoke, true, 0); Assert.IsFalse(m.BeginTouch(m.Hand[3].Id, .4)); Assert.AreEqual("先等手里这张牌放好", m.TopText()); m.Step(2.1); Assert.IsTrue(m.BeginTouch(m.Hand[3].Id, 2.1), "藏好以后，手还举着也能点下一张"); Check(m); }
        [Test] public void ClickOnlySelects() { var m = New(); int g = m.Hand[5].Id; m.BeginTouch(g, 0); m.EndTouch(false, .1); Assert.AreEqual(g, m.Selected.Id); Assert.AreEqual(7, m.Hand.Count); Assert.IsNull(m.Flight); }

        [Test] public void MashingOneKey_LosesNothing()
        {
            var m = New(); Pick(m, 0, 0); double t = 0; for (int i = 0; i < 400; i++) { t += .017 + (i % 7) * .02; m.Press(Smoke, true, t); t += .013 + (i % 5) * .03; m.Release(Smoke, true, t); Check(m); }
            m.Step(t + 1); Assert.AreEqual(7, m.Hand.Count); Assert.IsNull(m.Hiding);
        }
        [Test] public void Freeze_CatchesTheCardInMidAir() { var m = New(); Pick(m, 0, 0); var c = m.Selected; m.Press(Smoke, true, 0); m.Step(1.8); Assert.IsNotNull(m.Falling); m.Freeze(1.8); Assert.IsNull(m.Hiding); m.Step(3); Assert.IsTrue(m.Hand.Contains(c)); Assert.AreEqual(0, m.Hidden.Count); Assert.IsFalse(m.Press(Smoke, false, 3)); m.Thaw(); Assert.IsTrue(m.Press(Smoke, false, 3)); Check(m); }
        [Test] public void OpeningTheMenu_DoesNotSaveAFallingCard() { var m = New(); Pick(m, 0, 0); m.Press(Smoke, true, 0); m.CancelAll(1.7); m.Step(2.1); Assert.AreEqual(1, m.Hidden.Count); Check(m); }
        [Test] public void CancelAll_LetsGoOfEverything() { var m = New(); m.BeginTouch(m.Hand[0].Id, 1); m.BeginDrag(1); m.CancelAll(1.5); m.Step(2); Assert.IsNull(m.Touch); m.Press(Smoke, false, 2); m.CancelAll(3); m.Step(3.6); Assert.AreEqual(HandPhase.Holding, m.Phase); Assert.AreEqual(7, m.Hand.Count); Check(m); }

        [Test] public void Reset_GivesEverythingBack()
        {
            var m = New(); Play(m, 0, 0); m.Step(2); Pick(m, 0, 2); m.Press(Chin, true, 2); m.Step(3.7); Assert.IsNotNull(m.Falling); m.Reset(3.7);
            Assert.AreEqual(7, m.Hand.Count); Assert.AreEqual(0, m.Hidden.Count + m.Played.Count); Assert.AreEqual(HandPhase.Holding, m.Phase); Assert.IsNull(m.Selected); Assert.IsNull(m.Hiding); Check(m);
        }
        [Test] public void Stats_CountTheActs() { var m = New(); m.Press(Chin, false, 0); m.Release(Chin, false, 1); m.Press(Chin, false, 1.05); m.Release(Chin, false, 2); m.Step(3); m.Press(Smoke, false, 3); m.Release(Smoke, false, 4); m.Step(5); Play(m, 0, 5); m.Step(7); var s = m.Stats(); Assert.AreEqual(1, s.EmptyActs, "接着做不另算"); Assert.AreEqual(1, s.Smokes); Assert.AreEqual(1, s.Played); Assert.AreEqual(6, s.Remaining); }

        [Test] public void FrameRate_DoesNotChangeTheResult()
        {
            HandsModel Run(double dt, double off) { var m = New(); Pick(m, 0, 0); m.Press(Smoke, true, .1); for (double t = .3; t < off; t += dt) m.Step(t); m.Release(Smoke, true, off); m.Step(4); return m; }
            foreach (double dt in new[] { .005, .1, .9 }) { Assert.AreEqual(0, Run(dt, 1.58).Hidden.Count); Assert.AreEqual(1, Run(dt, 1.62).Hidden.Count); }
        }

        [Test] public void RandomMash_KeepsEveryCard([Values(1, 2, 3, 4)] int seed)
        {
            var r = new Random(seed); var m = New(); var pile = new DrawPile(CardCatalog.BuildDeck().Skip(7)); double t = 0; int fell = 0;
            for (int i = 0; i < 6000; i++)
            {
                t += r.NextDouble() * r.NextDouble() * 1.6; var a = (HandAction)r.Next(1, 3); bool carry = r.Next(2) == 0;
                switch (r.Next(10))
                {
                    case 0: case 1: case 2: m.Press(a, carry, t); break;
                    case 3: case 4: m.Release(a, carry, t); break;
                    case 5: if (m.Hand.Count > 0) m.BeginTouch(m.Hand[r.Next(m.Hand.Count)].Id, t); break;
                    case 6: m.BeginDrag(t); break;
                    case 7: m.EndTouch(r.Next(2) == 0, t, r.Next(5) == 0); break;
                    case 8: if (r.Next(4) == 0) { m.Freeze(t); m.Thaw(); } else m.Step(t); break;
                    default: if (r.Next(60) == 0) { m.Reset(t); Assert.AreEqual(7, m.Hand.Count); Assert.AreEqual(83, pile.Count, "摸来的都还回去"); } else if (r.Next(25) == 0) { int n = m.Hand.Count; Assert.AreSame(m.Draw(pile), m.Hand[n]); } else if (r.Next(12) == 0) m.CancelAll(t); break;
                }
                Check(m); if (m.Falling != null) fell++; Assert.AreEqual(90, m.Total + pile.Count); Assert.That(m.Progress, Is.InRange(0f, 1f)); Assert.That(m.Meter, Is.InRange(0f, 1f)); _ = m.PhaseText + m.TipText + m.TopText();
                if (m.Hand.Count == 0 && m.Hidden.Count > 0 && m.Played.Count == 0) Assert.Fail("把最后一张也藏了");
            }
            Assert.Greater(fell, 20);
        }

        [Test] public void Performer_ActsWithoutLosingCards()
        {
            var m = New(); var p = new HandsPerformer(m, 7); var seen = new HashSet<string>(); int hidden = 0;
            for (double t = 0; t < 240; t += .05) { p.Tick(t); Check(m); hidden = Math.Max(hidden, m.Hidden.Count); seen.Add(m.Paw.Action + "/" + m.Paw.Carry); Assert.GreaterOrEqual(m.Hand.Count, 1); }
            Assert.Greater(hidden, 1); Assert.AreEqual(5, seen.Count, string.Join(" ", seen)); m.Reset(m.Now); m.MayHide = () => false; for (double t = 240; t < 400; t += .05) { p.Tick(t); Assert.IsNull(m.Hiding, "警长不藏牌"); }
        }
    }
}
