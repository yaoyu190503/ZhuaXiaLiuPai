using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.Core
{
    /// <summary>十以内的加减法，和大堂里互相揍人的把关。</summary>
    public class SumsTests
    {
        [Test] public void Next_AlwaysFine_NeverTwiceInARow_BothKinds()
        {
            var r = new Random(7); Sum last = default; var answers = new HashSet<int>(); int minus = 0; const int n = 6000; for (int i = 0; i < n; i++)
            {
                var s = Sum.Next(r, last); Assert.IsTrue(s.Fine, s.ToString()); Assert.IsTrue(s.A > 0 && s.B > 0, "不出加 0 减 0：" + s); Assert.IsFalse(s.A == last.A && s.B == last.B && s.Minus == last.Minus, "和上一道一样"); Assert.AreEqual(s.Minus ? s.A - s.B : s.A + s.B, s.Answer); answers.Add(s.Answer); if (s.Minus) minus++; last = s;
            }
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 11), answers); Assert.That(minus, Is.InRange(n * .4, n * .6)); Assert.AreEqual("3 + 5", new Sum(3, 5, false).ToString()); Assert.IsFalse(new Sum(3, 5, true).Fine); Assert.IsFalse(new Sum(6, 5, false).Fine); Assert.IsFalse(new Sum(-1, 5, false).Fine);
        }
        [Test] public void Pay_HasALimit() { var p = new SumPay(); int ok = 0; for (int i = 0; i < 100; i++) if (p.Take(1, 5)) ok++; Assert.AreEqual(SumPay.Burst, ok); Assert.IsTrue(p.Take(2, 5), "各算各的"); Assert.IsFalse(p.Take(1, 5 + SumPay.Quick * .5)); Assert.IsTrue(p.Take(1, 5 + SumPay.Quick * 1.6)); ok = 0; for (double t = 100; t < 130; t += .5) if (p.Take(1, t)) ok++; Assert.AreEqual(60, ok, "正常速度一题都不漏"); }
        [Test] public void Scuffle_GapAndHittingBack()
        {
            var s = new Scuffle(new Random(3)); Assert.IsFalse(s.Throw(1, 1, false, 0)); Assert.IsTrue(s.Throw(1, 2, false, 0)); Assert.IsFalse(s.Throw(1, 3, false, Scuffle.Gap * .5)); Assert.IsTrue(s.Throw(2, 1, false, .1), "各算各的"); Assert.IsFalse(s.Due(99, out _, out _), "真人不会自动还手");
            int back = 0; const int n = 400; for (int i = 0; i < n; i++) { double t = 100 + i * 5; Assert.IsTrue(s.Throw(1, 9, true, t)); Assert.IsFalse(s.Due(t + Scuffle.BackSoon * .9, out _, out _)); if (s.Due(t + Scuffle.BackLate + .01, out int from, out int to)) { back++; Assert.AreEqual((9, 1), (from, to)); } } Assert.That(back, Is.InRange(n * .5, n * .8)); s.Throw(1, 9, true, 9999); s.Clear(); Assert.IsFalse(s.Due(1e9, out _, out _));
        }
    }
}
