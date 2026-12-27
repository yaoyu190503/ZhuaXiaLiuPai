using System;

namespace Paws.Core
{
    /// <summary>一道十以内的加减法。出题、算对没有都在这里；房主发筹码前自己再算一遍。</summary>
    public readonly struct Sum
    {
        public readonly int A, B; public readonly bool Minus;
        public Sum(int a, int b, bool minus) { A = a; B = b; Minus = minus; }
        public int Answer => Minus ? A - B : A + B;
        /// <summary>是不是一道正经的题：每个数、算出来的数都在 0 到 10 里。</summary>
        public bool Fine => A >= 0 && B >= 0 && A <= Most && B <= Most && Answer >= 0 && Answer <= Most;
        public const int Most = 10;
        /// <summary>题目，减号用真正的减号，和数字一样宽。</summary>
        public override string ToString() => A + (Minus ? " − " : " + ") + B;

        /// <summary>出一道新的，不和上一道一样。加法减法各一半，不出加 0 减 0 这种白送的。</summary>
        public static Sum Next(Random r, Sum last)
        {
            while (true) { bool minus = r.Next(2) == 0; int a = r.Next(1, minus ? Most + 1 : Most), b = r.Next(1, minus ? a + 1 : Most - a + 1); if (a != last.A || b != last.B || minus != last.Minus) return new Sum(a, b, minus); }
        }
    }

    /// <summary>算题赚筹码：答对一题给多少。一个人答得再快也有个限度，免得写个程序来刷。</summary>
    public sealed class SumPay
    {
        /// <summary>答对一题赚几个筹码；平均最快多久一题（秒）；网络一顿，攒在一起到的最多认几题。</summary>
        public const int Each = 1, Burst = 6; public const double Quick = .35;
        readonly System.Collections.Generic.Dictionary<int, (double Left, double At)> all = new System.Collections.Generic.Dictionary<int, (double, double)>();
        /// <summary>这一题认不认。now 是房主这边的钟，秒。</summary>
        public bool Take(int peer, double now)
        {
            double left = all.TryGetValue(peer, out var x) ? Math.Min(Burst, x.Left + (now - x.At) / Quick) : Burst; bool ok = left >= 1; all[peer] = (ok ? left - 1 : left, now); return ok;
        }
    }
}
