using System;
using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>抓人各步的时间，秒。想调快慢只改这里。</summary>
    public static class SheriffTiming
    {
        /// <summary>哨声和“抓住了”停多久。这段时间里大家的手已经收回原位。</summary>
        public const float ShoutSeconds = 1.15f;
        /// <summary>警长最多想多久，到时间没指人就算没抓到，不罚。制作人 2026-12-24 定的 5 秒。</summary>
        public const float PointSeconds = 5f;
        /// <summary>对错亮多久，然后大家恢复行动。</summary>
        public const float VerdictSeconds = 2.4f;
        /// <summary>抓对以后把警徽别到新警长胸口上，整个动作多久。这时大家还定着。</summary>
        public const float PassSeconds = 2.3f;
        /// <summary>指错以后多久把指人的手放下，好两手托牌，接罚摸的那张。</summary>
        public const float WrongHandDown = 0.45f;
        /// <summary>没抓对，恢复行动后多久才能再吹哨。</summary>
        public const float CooldownSeconds = 2f;
    }

    public enum SheriffPhase
    {
        Watching,   // 平时：警长盯着看
        Shout,      // 吹哨，“抓住了”，所有人的手收回原位
        Pointing,   // 大家定住，警长指人
        Verdict,    // 亮出对错
        Passing     // 抓对了：老警长拿起自己的警徽，别到新警长胸口上
    }
    public enum SheriffVerdict { None, Right, Wrong, NoOne }

    /// <summary>
    /// 警长抓人的规则，不含画面。
    /// 吹哨那一刻先记下谁正在藏牌，再让所有人收手；警长随后指人，拿当时记下的来判。
    /// 正在藏牌：夹着牌抽烟或摸下巴，从按下那一刻起，到牌掉下去藏好或退回手里为止。空手做同样的动作不算。
    /// 警长自己不能藏牌，轮到他时照常出牌，制作人 2026-12-24 定的。
    /// </summary>
    public sealed class SheriffGame
    {
        readonly SortedDictionary<int, HandsModel> seats; readonly Dictionary<int, int> hiding = new Dictionary<int, int>(); float clock;

        public int Sheriff { get; private set; }
        public SheriffPhase Phase { get; private set; }
        /// <summary>警长正指着谁，-1 是还没指。所有人都看得到他的手，但这时还不算数。</summary>
        public int Aim { get; private set; } = -1;
        /// <summary>最后指认的是谁，-1 是没指。</summary>
        public int Target { get; private set; } = -1;
        public SheriffVerdict Verdict { get; private set; }
        /// <summary>还要等多久才能再吹哨。</summary>
        public float Cooldown { get; private set; }
        /// <summary>抓对以后警徽交给被抓的人，制作人 2026-12-24 定的。指错和没指人都不换。</summary>
        public bool PassBadge = true;
        /// <summary>指错以后罚警长摸几张，制作人 2026-12-24 定的 1 张。没指人不罚。0 是不罚。</summary>
        public int FineCards = 1;
        /// <summary>罚的牌从这里摸。没有牌堆就不罚。</summary>
        public readonly DrawPile Pile;
        /// <summary>还没开打或已经打完，不能吹哨。</summary>
        public bool Closed;
        /// <summary>这一次真的罚摸了几张。牌堆空了是 0。</summary>
        public int Fined { get; private set; }
        /// <summary>抓对时，被抓的那张牌的编号，它已经回到被抓的人手里。没抓对是 0。</summary>
        public int Returned { get; private set; }
        /// <summary>这一步还剩多少，1 到 0。</summary>
        public float Left => Phase == SheriffPhase.Watching ? 1 : Math.Max(0, 1 - clock / Length(Phase));
        /// <summary>进入这一步多久了。</summary>
        public float Clock => clock;
        public IEnumerable<int> Seats => seats.Keys;
        public event Action<SheriffPhase> Changed;

        // ---- 联机时用 ----
        public enum Wish { Blow = 10, Aim = 11, Accuse = 12 }
        /// <summary>这份是客人那边的：照房主说的来；自己是警长时，吹哨和指人都去问房主。</summary>
        public readonly bool Follows; public Action<Wish, int> Ask;

        public SheriffGame(IDictionary<int, HandsModel> hands, int sheriff, DrawPile pile = null, bool follows = false)
        {
            Follows = follows;
            Pile = pile;
            seats = new SortedDictionary<int, HandsModel>(hands); if (!seats.ContainsKey(sheriff)) throw new ArgumentException("没有这个座位：" + sheriff); Sheriff = sheriff; foreach (var s in seats) { int seat = s.Key; s.Value.MayHide = () => seat != Sheriff; }
        }

        static float Length(SheriffPhase p) => p == SheriffPhase.Shout ? SheriffTiming.ShoutSeconds : p == SheriffPhase.Pointing ? SheriffTiming.PointSeconds : p == SheriffPhase.Verdict ? SheriffTiming.VerdictSeconds : p == SheriffPhase.Passing ? SheriffTiming.PassSeconds : float.MaxValue;
        public HandsModel Hands(int seat) => seats[seat];
        public bool CanBlow(int seat) => !Closed && seat == Sheriff && Phase == SheriffPhase.Watching && Cooldown <= 0 && !seats[seat].Frozen;   // 抢铃时大家都定着，不能吹
        public bool CanAccuse(int seat) => seat != Sheriff && seats.ContainsKey(seat);

        /// <summary>吹哨。先取证，再让所有人收手，顺序不能反。late：警长的画面比房主慢多少秒，刚藏完不超过这么久的也算，因为他看到的时候还在藏。</summary>
        public bool Blow(int seat, double late = 0)
        {
            if (!CanBlow(seat)) return false; if (Follows) { Ask?.Invoke(Wish.Blow, 0); return true; } hiding.Clear(); Fined = Returned = 0;
            foreach (var s in seats) { if (s.Key == Sheriff) continue; var c = s.Value.Hiding ?? (late > 0 ? s.Value.Unhide(late) : null); if (c != null) hiding[s.Key] = c.Id; else if (late > 0 && s.Value.Now - s.Value.LastHiding <= late) hiding[s.Key] = s.Value.LastHid.Id; }   // 还在藏的，收手时牌自己回到手里；刚藏完的拿出来
            foreach (var h in seats.Values) h.Freeze(h.Now);
            Go(SheriffPhase.Shout); return true;
        }

        /// <summary>警长的手指向谁，还可以改。-1 是放下手。</summary>
        public void AimAt(int seat) { if (Phase != SheriffPhase.Pointing) return; seat = CanAccuse(seat) ? seat : -1; if (Follows && Aim != seat) Ask?.Invoke(Wish.Aim, seat); Aim = seat; }

        /// <summary>就是他。指了就不能改。</summary>
        public bool Accuse(int seat)
        {
            if (Phase != SheriffPhase.Pointing || !CanAccuse(seat)) return false; if (Follows) { Ask?.Invoke(Wish.Accuse, seat); return true; }
            Aim = Target = seat; Verdict = hiding.TryGetValue(seat, out int held) ? SheriffVerdict.Right : SheriffVerdict.Wrong; Returned = held;
            if (Verdict == SheriffVerdict.Wrong && Pile != null) while (Fined < FineCards && seats[Sheriff].Draw(Pile) != null) Fined++;
            Go(SheriffPhase.Verdict); return true;
        }

        /// <summary>换人当警长，只能在平时换。</summary>
        public bool Appoint(int seat) { if (Phase != SheriffPhase.Watching || !seats.ContainsKey(seat)) return false; Sheriff = seat; Cooldown = 0; return true; }

        public void Step(float dt)
        {
            if (Phase == SheriffPhase.Watching) { Cooldown = Math.Max(0, Cooldown - dt); return; }
            clock += dt; if (clock < Length(Phase) || Follows) return;
            switch (Phase)
            {
                case SheriffPhase.Shout: Go(SheriffPhase.Pointing); break;
                case SheriffPhase.Pointing: Aim = Target = -1; Verdict = SheriffVerdict.NoOne; Go(SheriffPhase.Verdict); break;
                case SheriffPhase.Verdict when Verdict == SheriffVerdict.Right && PassBadge: Aim = -1; Go(SheriffPhase.Passing); break;
                case SheriffPhase.Verdict: case SheriffPhase.Passing:
                    bool right = Verdict == SheriffVerdict.Right; if (Phase == SheriffPhase.Passing) Sheriff = Target;
                    Cooldown = right ? 0 : SheriffTiming.CooldownSeconds; Aim = Target = -1; Verdict = SheriffVerdict.None; Returned = 0; hiding.Clear();
                    foreach (var h in seats.Values) h.Thaw(); Go(SheriffPhase.Watching); break;
            }
        }
        void Go(SheriffPhase p) { Phase = p; clock = 0; Changed?.Invoke(p); }

        // ================= 联机 =================
        public (int, int, int, int, int, int, bool) Mark => (Sheriff, (int)Phase, Aim, Target, (int)Verdict, Fined, Cooldown > 0);
        public void Write(WireWriter w) => w.Seat(Sheriff).Byte((int)Phase).Seat(Aim).Seat(Target).Byte((int)Verdict).Byte(Fined).Byte(Returned).Float(Cooldown).Float(clock);
        /// <summary>me：这台电脑坐的是谁。自己正在指人时，指着谁以自己的为准，免得手来回抖。</summary>
        public void Read(WireReader r, int me)
        {
            int sheriff = r.Seat(); var phase = (SheriffPhase)r.Pick((int)SheriffPhase.Passing); int aim = r.Seat(), target = r.Seat(); if (!seats.ContainsKey(sheriff) || (aim >= 0 && !seats.ContainsKey(aim)) || (target >= 0 && !seats.ContainsKey(target))) throw new WireException("没有这个座位");
            bool mine = Sheriff == me && Phase == SheriffPhase.Pointing && phase == SheriffPhase.Pointing; if (!mine) Aim = aim; Sheriff = sheriff; Target = target; Verdict = (SheriffVerdict)r.Pick((int)SheriffVerdict.NoOne); Fined = r.Byte(); Returned = r.Byte(); Cooldown = r.Float(); clock = r.Float();
            if (phase != Phase) { Phase = phase; Changed?.Invoke(phase); }
        }
    }

    /// <summary>
    /// 陪练当警长：盯着大家的手，看到像在藏牌的，过一会儿吹哨，再指人。会看漏，也会看错。
    /// </summary>
    public sealed class SheriffBot
    {
        // ---- 可调：眼力和节奏 ----
        /// <summary>真在藏牌时看出来的机会：正盯着他、眼睛在别处；空手演戏时被骗的机会；指人时没记错的机会。</summary>
        const double Notice = 0.78, Glimpse = 0.42, Fooled = 0.08, Sure = 0.88;
        /// <summary>盯着一个人看多久再换，秒。</summary>
        const double StareMin = 1.3, StareMax = 3.4;
        /// <summary>看出来以后多久才按哨；两次吹哨至少隔多久；想多久才指。秒。</summary>
        /// <summary>手离开牌扇多久才看得出来。规则上一按下就算，但陪练也得先看见。</summary>
        const float SeeAfter = 0.35f;
        /// <summary>手抬到几成才看得出来。松手收回的那半秒里，只要还抬着就照样看得到。</summary>
        const float SeeRaised = 0.1f;
        const double ReactMin = 0.20, ReactMax = 0.90, RestMin = 5, RestMax = 12, ThinkMin = 0.9, ThinkMax = 1.9, HoldArm = 0.8;

        readonly SheriffGame game; readonly Random random; readonly Dictionary<int, double> seen = new Dictionary<int, double>();
        double now, blowAt = -1, restUntil, pointAt = -1, stareUntil; int suspect = -1, pick = -1; readonly Random eyes;
        /// <summary>这会儿正盯着几号座位，-1 是没在盯谁。他的头和眼睛真的朝着那个人，大家都看得到。</summary>
        public int Eye { get; private set; } = -1;

        public SheriffBot(SheriffGame g, int seed) { game = g; random = new Random(seed); eyes = new Random(seed * 31 + 7); restUntil = Range(RestMin * .5, RestMax * .5); }
        double Range(double a, double b) => a + (b - a) * random.NextDouble();

        /// <summary>只在警长是陪练时调用。</summary>
        public void Tick(float dt)
        {
            now += dt;
            if (game.Phase == SheriffPhase.Watching) { pointAt = -1; Watch(); return; }
            blowAt = -1; restUntil = now + Range(RestMin, RestMax); if (game.Phase != SheriffPhase.Pointing) return;
            if (pointAt < 0)
            {
                var others = game.Seats.Where(game.CanAccuse).ToList(); pick = game.CanAccuse(suspect) && random.NextDouble() < Sure ? suspect : others[random.Next(others.Count)];
                pointAt = now + Range(ThinkMin, ThinkMax); suspect = -1;
            }
            Eye = pick; if (now >= pointAt) game.AimAt(pick);
            if (now >= pointAt + HoldArm) game.Accuse(pick);   // 手先指过去停一下，大家看清楚了再算数
        }

        /// <summary>眼睛换个人盯。看出有人藏牌以后就一直盯着他。</summary>
        void Stare()
        {
            if (blowAt >= 0 && suspect >= 0) { Eye = suspect; return; } if (Eye != game.Sheriff && Eye >= 0 && now < stareUntil) return;
            var others = game.Seats.Where(s => s != game.Sheriff && s != Eye).ToList(); if (others.Count == 0) return; Eye = others[eyes.Next(others.Count)]; stareUntil = now + StareMin + (StareMax - StareMin) * eyes.NextDouble();
        }

        void Watch()
        {
            Stare();
            foreach (int s in game.Seats)
            {
                if (s == game.Sheriff) continue; var m = game.Hands(s);
                if (m.Paw.Action == HandAction.None || m.Phase == HandPhase.Settled || m.Now - m.Paw.Start < SeeAfter || m.Progress < SeeRaised || seen.TryGetValue(s, out var at) && at == m.Paw.Start) continue; seen[s] = m.Paw.Start;   // 每个动作只判断一次
                if (blowAt < 0 && now >= restUntil && random.NextDouble() < (m.IsCatchable ? s == Eye ? Notice : Glimpse : Fooled)) { blowAt = now + Range(ReactMin, ReactMax); suspect = s; }
            }
            if (blowAt >= 0 && now >= blowAt) { blowAt = -1; game.Blow(game.Sheriff); }
        }
    }
}
