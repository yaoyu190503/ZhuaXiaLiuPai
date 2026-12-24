using System;

namespace Paws.Core
{
    /// <summary>
    /// 替其他座位随机按键：空手和带牌动作、抽烟，两只手各有各的节奏。
    /// 它只会按 HandsModel 上本人能按的那些键，所以表演和真人用的是同一套规则。
    /// </summary>
    public sealed class HandsPerformer
    {
        // ---- 可调：节奏（秒）和概率 ----
        const double QuickMin = 0.25, QuickMax = 0.7, IdleMin = 0.7, IdleMax = 4.2, FullMin = 2.1, FullMax = 3.6, SmokeMin = 4.5, SmokeMax = 9.5, RefillWait = 3.0;
        const double CarryChance = 0.42, FullChance = 0.58;
        /// <summary>手里剩这么多张就把牌收回来重新表演。</summary>
        const int RefillAt = 2;
        /// <summary>被警长叫停以后，恢复行动时隔多久再动手。</summary>
        const double ThawMin = 0.5, ThawMax = 3.0;
        static readonly double[] weights = { 0.24, 0.20, 0.28, 0.28 };   // 抽烟、摸下巴、垂手、摸后颈

        /// <summary>做动作时带着牌的机会。练习里多演几次给人看；正式开局要小得多，不然几十秒就把牌藏光了。</summary>
        public double CarryOdds = CarryChance;
        /// <summary>要藏就先藏这些，例如平民手里打不出去的私账。没有就随便拿。</summary>
        public Func<CardItem, bool> Unwanted;
        /// <summary>牌快没了就收回来重新表演。正式开局要关掉。</summary>
        public bool Refills = true;
        /// <summary>轮到自己时要打出的牌，由 RoundBot 给。打出去以后自己变回 null。</summary>
        public CardItem ToPlay;
        /// <summary>打牌时先把牌从牌扇里抽出来，举多久再甩到桌上。</summary>
        public const double PullSeconds = 0.42;

        readonly HandsModel model; readonly Random random;
        readonly double[] next = new double[2]; readonly HandAction[] holding = new HandAction[2];
        double refill = -1;

        public HandsPerformer(HandsModel m, int seed) { model = m; random = new Random(seed); for (int i = 0; i < 2; i++) next[i] = m.Now + Range(0.3, IdleMax); }
        double Range(double a, double b) => a + (b - a) * random.NextDouble();

        public void Tick(double now)
        {
            model.Step(now);
            if (model.Frozen) { for (int i = 0; i < 2; i++) { holding[i] = HandAction.None; next[i] = now + Range(ThawMin, ThawMax); } return; }
            if (ToPlay != null) { PlayOut(now); return; }
            if (Refills && model.Hand.Count <= RefillAt && holding[0] == HandAction.None && holding[1] == HandAction.None && !model.IsBusy(HandSide.Left) && !model.IsBusy(HandSide.Right))
            {
                if (refill < 0) refill = now + RefillWait; else if (now >= refill) { model.Reset(now); refill = -1; }
            }
            for (int i = 0; i < 2; i++)
            {
                if (now < next[i]) continue; var side = (HandSide)i;
                if (holding[i] != HandAction.None) { model.Release(side, holding[i], now); holding[i] = HandAction.None; next[i] = now + Range(IdleMin, IdleMax); continue; }
                var action = Pick(); bool carry = action != HandAction.Smoke && !model.Carrying.HasValue && model.Hand.Count > 1 && random.NextDouble() < CarryOdds;
                if (carry) { var c = Take(); if (model.BeginTouch(c.Id, side, now)) model.EndTouch(false, now); else carry = false; }
                if (!model.Press(side, action, carry && model.Selected != null, now)) { next[i] = now + Range(0.2, 0.8); continue; }
                holding[i] = action; next[i] = now + Hold(action);
            }
        }

        CardItem Take()
        {
            if (Unwanted != null) foreach (var c in model.Hand) if (Unwanted(c)) return c; return model.Hand[random.Next(model.Hand.Count)];
        }

        /// <summary>先空出手，再抽牌，停一下，甩到桌上。</summary>
        void PlayOut(double now)
        {
            if (!Has(ToPlay)) { ToPlay = null; return; }
            if (model.Dragging) { if (now - model.DragStart >= PullSeconds) { model.EndTouch(true, now); ToPlay = null; for (int i = 0; i < 2; i++) next[i] = Math.Max(next[i], now + Range(IdleMin, IdleMax)); } return; }
            for (int i = 0; i < 2; i++) if (holding[i] != HandAction.None) { model.Release((HandSide)i, holding[i], now); holding[i] = HandAction.None; }
            if (model.BeginTouch(ToPlay.Id, random.Next(2) == 0 ? HandSide.Left : HandSide.Right, now)) model.BeginDrag(now);
        }
        bool Has(CardItem c) { foreach (var x in model.Hand) if (x == c) return true; return false; }

        double Hold(HandAction a)
        {
            if (a == HandAction.Smoke) return Range(SmokeMin, SmokeMax);
            double r = random.NextDouble();
            return r < FullChance ? Range(FullMin, FullMax) : r < 0.85 ? Range(QuickMax, 1.9) : Range(QuickMin, QuickMax);
        }
        HandAction Pick()
        {
            double r = random.NextDouble(); for (int i = 0; i < 4; i++) { r -= weights[i]; if (r < 0) return (HandAction)(i + 1); }
            return HandAction.TouchNape;
        }
    }
}
