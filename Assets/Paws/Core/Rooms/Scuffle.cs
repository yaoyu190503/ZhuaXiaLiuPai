using System;
using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>
    /// 大堂、二十一点和小游戏里互相揍人，房主这边把关：不能揍自己，一个人两拳之间要隔一会儿；揍了电脑，它多半会还手。
    /// 只是好玩，不碰牌，也不碰筹码。《爪下留牌》牌桌上的那一套跟着双手走，不归这里。
    /// </summary>
    public sealed class Scuffle
    {
        // ---- 可调，秒 ----
        /// <summary>两拳之间至少隔多久，比一拳的动作短一点，网络挤一下也不会漏；电脑有几成会还手，隔多久还。</summary>
        public const double Gap = .6, Odds = .65, BackSoon = .9, BackLate = 1.9;
        readonly Dictionary<int, double> last = new Dictionary<int, double>(); readonly List<(double At, int From, int To)> back = new List<(double, int, int)>(); readonly Random rng;
        public Scuffle(Random r = null) { rng = r ?? new Random(); }
        /// <summary>from 要揍 to，准不准。bot 是说 to 由电脑管。</summary>
        public bool Throw(int from, int to, bool bot, double now)
        {
            if (from == to || last.TryGetValue(from, out double t) && now - t < Gap) return false; last[from] = now; if (bot && rng.NextDouble() < Odds) back.Add((now + BackSoon + rng.NextDouble() * (BackLate - BackSoon), to, from)); return true;
        }
        /// <summary>到时候该还手的，一次拿一个。</summary>
        public bool Due(double now, out int from, out int to)
        {
            for (int i = 0; i < back.Count; i++) { var b = back[i]; if (now < b.At) continue; back.RemoveAt(i); from = b.From; to = b.To; return true; } from = to = 0; return false;
        }
        public void Clear() { back.Clear(); last.Clear(); }
    }
}
