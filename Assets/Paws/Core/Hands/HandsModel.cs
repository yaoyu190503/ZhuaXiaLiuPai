using System;
using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>一只手此刻的记录。只有 HandsModel 能改它，画面和界面只读。</summary>
    public sealed class HandState
    {
        public readonly HandSide Side;
        /// <summary>None 表示手里没有动作，正托着牌扇。</summary>
        public HandAction Action { get; internal set; }
        /// <summary>true：正在把牌放到桌子中央。</summary>
        public bool Playing { get; internal set; }
        /// <summary>这次动作的开始时刻、从多少进度接着做。</summary>
        public double Start { get; internal set; }
        public float From { get; internal set; }
        /// <summary>松手时刻。没松手是 null。</summary>
        public double? Stop { get; internal set; }
        /// <summary>带着牌做动作。</summary>
        public bool Carry { get; internal set; }
        /// <summary>带着牌，而且满 2 秒会藏起来。摸下巴带牌时是 false。</summary>
        public bool Hides { get; internal set; }
        /// <summary>牌已经藏好。</summary>
        public bool Settled { get; internal set; }
        /// <summary>夹在这只手里的牌。藏好或退回以后是 null。</summary>
        public CardItem Card { get; internal set; }
        internal HandState(HandSide side) { Side = side; }
        internal void Clear() { Action = HandAction.None; Playing = Carry = Hides = Settled = false; Start = 0; From = 0; Stop = null; Card = null; }
    }

    /// <summary>
    /// 一位玩家的双手和手牌。纯逻辑：不碰画面，时间（秒）由外面传进来。
    /// 规则照《双手操作试玩》网页 0.10。左右手各记各的时间，互不影响。
    /// 任何操作之后，手里 + 藏好 + 打出 的张数都不变，只有摸牌会多一张。
    /// </summary>
    public sealed class HandsModel
    {
        // ---- 只属于规则的时间，单位秒 ----
        /// <summary>松手出牌后，这只手过多久才空出来。</summary>
        public const float PlayHandSeconds = 1.37f;
        /// <summary>打出的牌飞多久、退回的牌飞多久。这段时间不能再拿别的牌。</summary>
        public const float PlayFlightSeconds = 0.235f, BackFlightSeconds = 0.385f;
        /// <summary>余牌滑进胸袋、从胸袋托回来各要多久。</summary>
        public const float PocketInSeconds = 0.160f, PocketOutSeconds = 0.085f;
        const float NoticeSeconds = 1.7f, FirstNoticeSeconds = 5f, Slice = 1f / 60f;

        readonly CardItem[] dealt; readonly List<CardItem> drawn = new List<CardItem>(); DrawPile source;
        readonly List<CardItem> hand = new List<CardItem>(), hidden = new List<CardItem>(), played = new List<CardItem>();
        readonly HandState[] hands = { new HandState(HandSide.Left), new HandState(HandSide.Right) };
        string notice = ""; double noticeUntil;
        int smokes, emptyActs, returned;

        public double Now { get; private set; }
        /// <summary>还属于自己的牌，包括正夹在手里做动作的那一张。</summary>
        public IReadOnlyList<CardItem> Hand => hand;
        public IReadOnlyList<CardItem> Hidden => hidden;
        public IReadOnlyList<CardItem> Played => played;
        public int Total => dealt.Length + drawn.Count - returned;
        /// <summary>选中的牌，只有本人知道。</summary>
        public CardItem Selected { get; private set; }
        /// <summary>哪只手正夹着牌。没有是 null。</summary>
        public HandSide? Carrying { get; private set; }
        /// <summary>余牌进胸袋的程度，0 在手里，1 在胸袋里。</summary>
        public float Pocket { get; private set; }
        /// <summary>每次重置加一，画面靠它知道要整个重来。</summary>
        public int Generation { get; private set; }
        /// <summary>画面告诉逻辑：鼠标是否已拖到桌面上方，只影响提示文字。</summary>
        public bool DropReady;
        /// <summary>按着 Shift，只影响提示文字。</summary>
        public bool ShiftHeld;

        // ---- 正式开局时由 RoundGame 接上 ----
        /// <summary>这张牌现在能不能打。返回不能的原因，能打就是 null。没接就是练习，随时能打。</summary>
        public Func<CardItem, string> Rule;
        /// <summary>打出了一张。</summary>
        public event Action<CardItem> PlayedOut;

        // ---- 鼠标拿牌 ----
        public CardItem Touch { get; private set; }
        public HandSide TouchSide { get; private set; }
        /// <summary>按下后已经拖动。</summary>
        public bool Dragging { get; private set; }
        public double DragStart { get; private set; }
        public CardItem Flight { get; private set; }
        public HandSide FlightSide { get; private set; }
        public double FlightStart { get; private set; }
        public bool FlightPlay { get; private set; }

        public HandsModel(IEnumerable<CardItem> cards, double now = 0)
        {
            dealt = new List<CardItem>(cards).ToArray();
            var ids = new HashSet<int>(); foreach (var c in dealt) if (!ids.Add(c.Id)) throw new ArgumentException("牌的编号重复：" + c.Id);
            Now = now; Reset(now);
        }

        public HandState this[HandSide side] => hands[(int)side];
        static HandSide Other(HandSide s) => s == HandSide.Left ? HandSide.Right : HandSide.Left;

        public void Reset(double now)
        {
            Now = Math.Max(Now, now);
            foreach (var c in drawn) source.Return(c); drawn.Clear();   // 摸来的还给牌堆，不然牌会越来越多
            hand.Clear(); hand.AddRange(dealt); hidden.Clear(); played.Clear();
            foreach (var h in hands) h.Clear();
            Selected = Touch = Flight = null; Dragging = DropReady = false; Carrying = null; Pocket = 0; smokes = emptyActs = returned = 0; Generation++;
            Notify("点击手牌选中，拖到桌面出牌。按住 Shift 加动作键带牌", FirstNoticeSeconds);
        }

        /// <summary>从牌堆摸一张，放在牌扇最右边。被警长叫停时也能摸。牌堆空了返回 null。</summary>
        public CardItem Draw(DrawPile pile) { var c = pile.Take(); if (c == null) return null; source = pile; drawn.Add(c); hand.Add(c); return c; }

        /// <summary>桌上的弃牌收回去重洗时，把自己打出的那张交出去。</summary>
        public bool GiveBack(CardItem c) { if (!played.Remove(c)) return false; returned++; return true; }

        // ================= 随时能问的状态 =================

        /// <summary>动作进度：0 在牌扇，1 到位。按住 2 秒走完，松手 0.12 秒退回，中途再按从当前位置接着走。</summary>
        public float Progress(HandSide side)
        {
            var h = this[side]; if (h.Action == HandAction.None) return 0;
            double age = Now - h.Start, end = h.Stop.HasValue ? h.Stop.Value - h.Start : age;
            return Mix(h.From, 1, Clamp(end / HandTiming.ActionSeconds)) * (1 - Clamp((age - end) / HandTiming.ReturnSeconds));
        }
        /// <summary>从按下到现在（松手后停在松手那一刻）过了多久。</summary>
        public float HeldSeconds(HandSide side) { var h = this[side]; return h.Action == HandAction.None && !h.Playing ? 0 : (float)((h.Stop ?? Now) - h.Start); }
        public bool IsSmoking(HandSide side) => this[side].Action == HandAction.Smoke;
        /// <summary>正忙：做动作、收手或出牌中。抽烟不算忙。</summary>
        public bool IsBusy(HandSide side)
        {
            var h = this[side]; if (h.Playing) return Now - h.Start < PlayHandSeconds;
            return h.Action != HandAction.None && h.Action != HandAction.Smoke && (!h.Stop.HasValue || Progress(side) > 0);
        }
        /// <summary>手已经离开牌扇、而且没在往回收。</summary>
        public bool IsAway(HandSide side)
        {
            var h = this[side]; if (h.Stop.HasValue) return false;
            return h.Action != HandAction.None || IsBusy(side) || (Dragging && TouchSide == side) || (Flight != null && FlightSide == side);
        }
        /// <summary>正在藏牌：从按下 Shift 加藏牌动作那一刻起，到牌藏好或退回牌扇为止，制作人 2026-12-24 定的。警长吹哨时按它取证。</summary>
        public bool IsCatchable(HandSide side) { var h = this[side]; return h.Hides && !h.Settled && Carrying == side; }

        public HandPhase Phase(HandSide side)
        {
            var h = this[side];
            if (h.Playing) return IsBusy(side) ? HandPhase.Returning : HandPhase.Holding;
            if (h.Action == HandAction.None) return HandPhase.Holding;
            if (h.Stop.HasValue) return HandPhase.Returning;
            if (h.Action == HandAction.Smoke) return HandPhase.Smoking;
            return Now - h.Start < HandTiming.ActionSeconds ? HandPhase.Exposed : HandPhase.Settled;
        }

        public TableResult Stats() => new TableResult { Played = played.Count + returned, Hidden = hidden.Count, Remaining = hand.Count, Smokes = smokes, EmptyActs = emptyActs };

        // ================= 按键 =================

        /// <summary>按下动作键。carry 表示同时按着 Shift。返回 false 表示没有开始，原因写在提示里。</summary>
        public bool Press(HandSide side, HandAction action, bool carry, double now)
        {
            Step(now); if (action == HandAction.None || Frozen) return false;
            if (TouchedBy(side)) return false;
            if (action == HandAction.Smoke) return PressSmoke(side);
            var h = this[side]; bool hides = carry && action != HandAction.TouchChin;
            bool resume = h.Action == action && h.Stop.HasValue && h.Carry == carry && (!carry || Carrying == side);
            if (IsBusy(side) && !resume) return false;
            if (IsSmoking(side)) return No(Name(side) + "手" + (h.Stop.HasValue ? "正在放下烟" : "正在抽烟，松开 " + SmokeKey(side) + " 放下"));
            if (carry)
            {
                if (Touch != null || Flight != null || (Carrying.HasValue && !resume)) return No("一张牌只能由一只手拿着，另一只手可空手做动作");
                if (Selected == null) return No("先点击一张牌，再按 Shift 加动作键");
                if (hand.Count == 1 && hides) return No("末张不能藏，请把它拖到桌面打出");
            }
            float from = resume ? Progress(side) : 0; var card = !carry ? null : resume ? h.Card : Selected;
            h.Clear(); h.Action = action; h.Start = Now; h.From = from; h.Carry = carry; h.Hides = hides; h.Card = card;
            if (carry) Carrying = side; else if (!resume) emptyActs++;
            noticeUntil = 0; return true;
        }

        bool PressSmoke(HandSide side)
        {
            var h = this[side]; var other = this[Other(side)];
            if (IsBusy(side) || Carrying == side) return No(Name(side) + "手正忙，请用另一只手");
            if (IsSmoking(side) && !h.Stop.HasValue) return false;
            if (IsSmoking(other.Side) && !other.Stop.HasValue) return No("先松开 " + SmokeKey(other.Side) + "，再换手抽烟");
            float from = IsSmoking(side) ? Progress(side) : 0;
            h.Clear(); h.Action = HandAction.Smoke; h.Start = Now; h.From = from; if (from <= 0) smokes++;
            noticeUntil = 0; return true;
        }

        /// <summary>松开动作键。只对正在做这个动作的手有效。</summary>
        public void Release(HandSide side, HandAction action, double now) { Step(now); if (this[side].Action == action) Let(side); }
        /// <summary>松开 Shift：带着牌的手把牌带回来。</summary>
        public void ReleaseShift(double now) { ShiftHeld = false; Step(now); if (Carrying.HasValue) Let(Carrying.Value); }
        /// <summary>菜单打开、窗口失去焦点：放开所有按住的动作，拖着的牌退回。</summary>
        public void CancelAll(double now) { ShiftHeld = false; Step(now); EndTouch(false, now, true); Let(HandSide.Left); Let(HandSide.Right); }

        /// <summary>警长吹哨后定住：手收回原位，拖着的牌退回，不能再动，直到 Thaw。已经藏好和打出的牌不受影响。</summary>
        public bool Frozen { get; private set; }
        public void Freeze(double now) { CancelAll(now); Frozen = true; }
        public void Thaw() => Frozen = false;

        void Let(HandSide side) { var h = this[side]; if (h.Action != HandAction.None && !h.Stop.HasValue) h.Stop = Now; }

        // ================= 鼠标：点击选牌，上拖出牌 =================

        /// <summary>在一张牌上按下鼠标。prefer 是鼠标那一侧的手，它忙就换另一只。</summary>
        public bool BeginTouch(int cardId, HandSide prefer, double now)
        {
            Step(now); if (Frozen || Touch != null || Flight != null) return false;
            var card = hand.Find(c => c.Id == cardId); if (card == null) return false;
            if (Carrying.HasValue) return No("先等拿牌的手完成动作");
            HandSide? free = Free(prefer) ? prefer : Free(Other(prefer)) ? Other(prefer) : (HandSide?)null;
            if (!free.HasValue) return No("两只手都在忙，等一只手空出来");
            Touch = card; TouchSide = free.Value; Dragging = false; return true;
        }
        bool Free(HandSide s) => !IsBusy(s) && !IsSmoking(s) && Carrying != s;
        bool TouchedBy(HandSide s) => (Touch != null && TouchSide == s) || (Flight != null && FlightSide == s);

        /// <summary>按住的牌开始拖动。</summary>
        public void BeginDrag(double now) { Step(now); if (Touch == null || Dragging) return; Dragging = true; DragStart = Now; Selected = Touch; noticeUntil = 0; }

        /// <summary>松开鼠标。没拖动就是点选；拖到桌面 (play) 就打出，否则退回原位。discard 表示被打断。</summary>
        public void EndTouch(bool play, double now, bool discard = false)
        {
            Step(now); if (Touch == null) return; var card = Touch; var side = TouchSide; bool dragged = Dragging;
            Touch = null; Dragging = DropReady = false;
            if (!dragged) { if (!discard) { Selected = card; noticeUntil = 0; } return; }
            string why = play && !discard ? Rule?.Invoke(card) : null; Flight = card; FlightSide = side; FlightStart = Now; FlightPlay = play && !discard && why == null;
            if (FlightPlay)
            {
                hand.Remove(card); played.Add(card); Selected = null;
                var h = this[side]; h.Clear(); h.Playing = true; h.Start = Now; Notify("打出了 " + card.Face.DisplayName); PlayedOut?.Invoke(card);
            }
            else { Selected = card; Notify(why ?? "牌已退回，仍选中 " + card.Face.DisplayName, why != null ? 2.6f : NoticeSeconds); }
        }

        /// <summary>不经过鼠标，直接打出一张。手没空或规则不让就返回 false。时间到了代出时用。</summary>
        public bool PlayNow(CardItem card, double now)
        {
            Step(now); if (Rule?.Invoke(card) != null || !BeginTouch(card.Id, HandSide.Right, now)) return false;
            BeginDrag(now); EndTouch(true, now); return true;
        }

        // ================= 时间推进 =================

        /// <summary>推进到 now。时间只会往前走，跳得再远也按小段推进，结果和帧率无关。</summary>
        public void Step(double now)
        {
            while (Now < now) { double before = Now; Now = Math.Min(now, Now + Slice); Tick((float)(Now - before)); }
        }

        void Tick(float dt)
        {
            if (Flight != null && Now - FlightStart >= (FlightPlay ? PlayFlightSeconds : BackFlightSeconds)) Flight = null;
            foreach (var h in hands)
            {
                if (h.Playing) { if (!IsBusy(h.Side)) h.Clear(); continue; }
                if (h.Hides && !h.Settled && !h.Stop.HasValue && Now - h.Start >= HandTiming.ActionSeconds - 1e-6) Hide(h);
                if (h.Action != HandAction.None && h.Stop.HasValue && Progress(h.Side) <= 0) { if (Carrying == h.Side) Carrying = null; h.Clear(); }
            }
            bool both = IsAway(HandSide.Left) && IsAway(HandSide.Right);
            Pocket = both ? Math.Min(1, Pocket + dt / PocketInSeconds) : Math.Max(0, Pocket - dt / PocketOutSeconds);
        }

        void Hide(HandState h)
        {
            var card = h.Card; h.Settled = true; h.Card = null; Carrying = null;
            hand.Remove(card); hidden.Add(card); if (Selected == card) Selected = null;
            Notify(Name(h.Side) + "手藏好了 " + card.Face.DisplayName + "，另一只手继续原动作");
        }

        // ================= 给本人看的文字，照搬网页 =================

        static readonly string[] keysLeft = { "W", "A", "S", "D" }, keysRight = { "↑", "←", "↓", "→" };
        public static string Name(HandSide s) => s == HandSide.Left ? "左" : "右";
        public static string Key(HandSide s, HandAction a) => a == HandAction.None ? "" : (s == HandSide.Left ? keysLeft : keysRight)[(int)a - 1];
        static string SmokeKey(HandSide s) => Key(s, HandAction.Smoke);
        public static string ActionName(HandAction a)
        {
            switch (a) { case HandAction.Smoke: return "抽烟"; case HandAction.TouchChin: return "摸下巴"; case HandAction.LowerHand: return "垂手"; case HandAction.TouchNape: return "摸后颈"; default: return ""; }
        }

        bool No(string text) { Notify(text); return false; }
        void Notify(string text, float seconds = NoticeSeconds) { notice = text; noticeUntil = Now + seconds; }

        /// <summary>这只手现在在干什么。</summary>
        public string PhaseText(HandSide side)
        {
            var h = this[side];
            if (h.Action == HandAction.Smoke) return h.Stop.HasValue ? "放下烟" : Progress(side) < 1 ? "举烟" : "抽烟";
            if (!IsBusy(side)) return "托牌";
            if (h.Playing) return "正常出牌";
            if (h.Stop.HasValue) return "收手";
            if (h.Settled) return "已藏好";
            return (h.Hides ? "藏牌" : h.Carry ? "持牌佯动" : "空手演") + " · " + ActionName(h.Action);
        }

        /// <summary>这只手的小提示。</summary>
        public string TipText(HandSide side)
        {
            var h = this[side];
            if (h.Action == HandAction.Smoke) return h.Stop.HasValue ? "正在放下烟" : "松开 " + SmokeKey(side) + " 放下，另一只手可操作";
            if (IsBusy(side)) return h.Playing ? "已正常出牌" : h.Stop.HasValue ? "正在回位" : h.Settled ? "松开动作键收手" : h.Hides ? "按满 2 秒藏牌，松开取消" : h.Carry ? "按住带牌，松开归位" : "按住做动作，松开收手";
            if (ShiftHeld) return Selected != null ? "带牌 " + Selected.Face.DisplayName + "　·　摸下巴只演不藏" : "先点击一张牌";
            return "按住做动作　·　加 Shift 带牌";
        }

        /// <summary>有话要说：开头几秒的操作说明、按错了、藏好了、打出或退回、正在拖牌、牌都出完了。其余时间中间那行可以淡出。</summary>
        public bool HasNews => Dragging || Now < noticeUntil || hand.Count == 0;

        /// <summary>中间一行提示。</summary>
        public string TopText()
        {
            if (Dragging) return Rule?.Invoke(Touch) ?? (DropReady ? "松开鼠标，正常打出 " + Touch.Face.DisplayName : "继续向上拖，进入桌面再松手");
            if (Now < noticeUntil) return notice;
            if (hand.Count == 0) return Rule != null ? "你的牌出完了" : "练习结束，按 R 重置";
            if (IsBusy(HandSide.Left) || IsBusy(HandSide.Right)) return "左手 " + PhaseText(HandSide.Left) + "　/　右手 " + PhaseText(HandSide.Right);
            if (Selected != null) return "已选 " + Selected.Face.DisplayName + "　·　拖到桌面出牌，按住 Shift 加动作键带牌";
            return "点击一张牌选中，或直接向上拖动出牌";
        }

        /// <summary>进度条长度。要藏的牌按按住的时间走，其余按手的位置走。</summary>
        public float Meter(HandSide side)
        {
            var h = this[side]; if (h.Action == HandAction.None) return 0;
            return h.Hides && !h.Stop.HasValue ? Clamp(HeldSeconds(side) / HandTiming.ActionSeconds) : Progress(side);
        }

        static float Clamp(double v) => v < 0 ? 0 : v > 1 ? 1 : (float)v;
        static float Mix(float a, float b, float t) => a + (b - a) * t;
    }
}
