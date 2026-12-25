using System;

namespace Paws.Core
{
    /// <summary>
    /// 替其他座位随机按键：抽烟、摸下巴，有时夹着一张牌做。
    /// 它只会按 HandsModel 上本人能按的那些键，所以表演和真人用的是同一套规则。
    /// </summary>
    public sealed class HandsPerformer
    {
        // ---- 可调：节奏（秒）和概率 ----
        const double QuickMin = 0.25, QuickMax = 0.7, IdleMin = 0.7, IdleMax = 3.4, FullMin = 2.1, FullMax = 3.6, SmokeMin = 4.5, SmokeMax = 9.5, RefillWait = 3.0;
        const double CarryChance = 0.42, FullChance = 0.58;
        /// <summary>手里剩这么多张就把牌收回来重新表演。</summary>
        const int RefillAt = 2;
        /// <summary>被警长叫停以后，恢复行动时隔多久再动手。</summary>
        const double ThawMin = 0.5, ThawMax = 3.0;

        /// <summary>做动作时夹着牌的机会。练习里多演几次给人看；正式开局要小得多，不然几十秒就把牌藏光了。</summary>
        public double CarryOdds = CarryChance;
        /// <summary>要藏就先藏这些，例如平民手里打不出去的私账。没有就随便拿。</summary>
        public Func<CardItem, bool> Unwanted;
        /// <summary>牌快没了就收回来重新表演。正式开局要关掉。</summary>
        public bool Refills = true;
        /// <summary>轮到自己时要打出的牌，由 RoundBot 给。打出去以后自己变回 null。</summary>
        public CardItem ToPlay;
        /// <summary>可以揍谁，没给就不揍人。</summary>
        public int[] Foes;
        /// <summary>这一局的赢家，由 RoundBot 给。有了赢家就是自由活动，大家一直揍来揍去，赢家挨得最多。没打完是 -1。</summary>
        public int Winner = -1;
        /// <summary>自由活动：头一拳等多久，两拳之间歇多久，去揍赢家的机会。</summary>
        const double RiotFirst = 1.5, RiotMin = 0.35, RiotMax = 1.5, OnWinner = 0.45;
        /// <summary>自查时打开：陪练不动手，免得镜头忽然一晃，鼠标点偏。</summary>
        public static bool Peace;
        /// <summary>被揍以后还手的机会、隔多久还手；没事自己想揍人的机会（每做完一个动作算一次）。</summary>
        const double Revenge = 0.65, RevengeMin = 0.7, RevengeMax = 2.0, Whim = 0.03;
        /// <summary>打牌时先把牌从牌扇里抽出来，举多久再甩到桌上。</summary>
        public const double PullSeconds = 0.42;

        readonly HandsModel model; readonly Random random;
        double next, refill = -1, grudgeAt, riotAt = -1; int grudge = -1; HandAction holding; bool carrying;

        public HandsPerformer(HandsModel m, int seed) { model = m; random = new Random(seed); next = m.Now + Range(0.3, IdleMax); }
        double Range(double a, double b) => a + (b - a) * random.NextDouble();

        /// <summary>挨了一拳，多半会打回去。</summary>
        public void HitBy(int seat) { if (!Peace && Foes != null && random.NextDouble() < Revenge) { grudge = seat; grudgeAt = model.Now + Range(RevengeMin, RevengeMax); } }

        public void Tick(double now)
        {
            model.Step(now);
            if (model.Frozen) { holding = HandAction.None; next = now + Range(ThawMin, ThawMax); return; }
            if (ToPlay != null) { PlayOut(now); return; }
            if (model.Dragging) model.EndTouch(false, now);   // 刚抽出来，却被别人抢先贴了：放回去
            if (Winner >= 0 && !Peace && Foes != null && Foes.Length > 0)
            {
                if (riotAt < 0) riotAt = now + Range(RiotMin, RiotFirst);
                if (grudge < 0 && now >= riotAt) { grudge = Array.IndexOf(Foes, Winner) >= 0 && random.NextDouble() < OnWinner ? Winner : Foes[random.Next(Foes.Length)]; grudgeAt = now; riotAt = now + HandTiming.PunchSeconds + Range(RiotMin, RiotMax); }
            }
            if (grudge >= 0 && now >= grudgeAt && model.Hiding == null)
            {
                if (holding != HandAction.None) LetGo(now); if (model.IsBusy) return; model.Punch(grudge, now); grudge = -1; next = now + Range(1.2, 1.2 + IdleMax); return;
            }
            if (Refills && model.Hand.Count <= RefillAt && holding == HandAction.None && !model.IsBusy)
            {
                if (refill < 0) refill = now + RefillWait; else if (now >= refill) { model.Reset(now); refill = -1; }
            }
            if (now < next) return; if (holding != HandAction.None) { LetGo(now); next = now + Range(IdleMin, IdleMax); if (!Peace && Foes != null && Foes.Length > 0 && random.NextDouble() < Whim) { grudge = Foes[random.Next(Foes.Length)]; grudgeAt = now + .3; } return; }
            var action = random.Next(2) == 0 ? HandAction.Smoke : HandAction.TouchChin; bool carry = model.CanHide && model.Hiding == null && model.Hand.Count > 1 && random.NextDouble() < CarryOdds;
            if (carry) { var c = Take(); if (model.BeginTouch(c.Id, now)) model.EndTouch(false, now); else carry = false; }
            if (!model.Press(action, carry && model.Selected != null, now)) { next = now + Range(0.2, 0.8); return; }
            holding = action; carrying = model.Paw.Carry; next = now + Hold(action, carrying);
        }
        void LetGo(double now) { model.Release(holding, carrying, now); holding = HandAction.None; }

        CardItem Take()
        {
            if (Unwanted != null) foreach (var c in model.Hand) if (Unwanted(c)) return c; return model.Hand[random.Next(model.Hand.Count)];
        }

        /// <summary>先空出手，再抽牌，停一下，甩到桌上。</summary>
        void PlayOut(double now)
        {
            if (!Has(ToPlay)) { ToPlay = null; return; }
            if (model.Dragging) { if (now - model.DragStart >= PullSeconds) { model.EndTouch(true, now); ToPlay = null; next = Math.Max(next, now + Range(IdleMin, IdleMax)); } return; }
            if (holding != HandAction.None) LetGo(now); if (!model.IsBusy && model.Hiding == null && model.BeginTouch(ToPlay.Id, now)) model.BeginDrag(now);
        }
        bool Has(CardItem c) { foreach (var x in model.Hand) if (x == c) return true; return false; }

        /// <summary>夹着牌时，有时做到一半又放回去，有时做满；空手抽烟会多抽一会儿。</summary>
        double Hold(HandAction a, bool carry)
        {
            if (a == HandAction.Smoke && !carry && random.NextDouble() < .5) return Range(SmokeMin, SmokeMax);
            double r = random.NextDouble(); return r < FullChance ? Range(FullMin, FullMax) : r < 0.85 ? Range(QuickMax, 1.9) : Range(QuickMin, QuickMax);
        }
    }
}
