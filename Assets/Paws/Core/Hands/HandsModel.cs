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

    public enum HandOpKind { Press, Release, ReleaseShift, Cancel, Touch, Drag, End }

    /// <summary>本人做的一次操作。联机时发给房主，在他那边的同一双手上照样做一遍。</summary>
    public readonly struct HandOp
    {
        /// <summary>Flag：带着牌、拖到了桌上。Discard：被打断。At：在自己的钟上是几点。</summary>
        public readonly HandOpKind Kind; public readonly HandSide Side; public readonly HandAction Action; public readonly bool Flag, Discard; public readonly int Card; public readonly double At;
        public HandOp(HandOpKind kind, double at, HandSide side = HandSide.Left, HandAction action = HandAction.None, bool flag = false, bool discard = false, int card = 0) { Kind = kind; At = at; Side = side; Action = action; Flag = flag; Discard = discard; Card = card; }
        public void Write(WireWriter w) => w.Byte((int)Kind).Byte((int)Side | (int)Action << 1 | (Flag ? 16 : 0) | (Discard ? 32 : 0)).Byte(Card).Double(At);
        public static HandOp Read(WireReader r)
        {
            var k = (HandOpKind)r.Pick((int)HandOpKind.End); int b = r.Byte(), a = b >> 1 & 7, card = r.Byte(); if (a > (int)HandAction.TouchNape) throw new WireException("没有这个动作"); return new HandOp(k, r.Double(), (HandSide)(b & 1), (HandAction)a, (b & 16) != 0, (b & 32) != 0, card);
        }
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
        int smokes, emptyActs, returned, given;

        public double Now { get; private set; }
        /// <summary>还属于自己的牌，包括正夹在手里做动作的那一张。</summary>
        public IReadOnlyList<CardItem> Hand => hand;
        public IReadOnlyList<CardItem> Hidden => hidden;
        public IReadOnlyList<CardItem> Played => played;
        public int Total => dealt.Length + drawn.Count - returned - given;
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

        // ---- 联机时用 ----
        /// <summary>本人每做一次操作就报一次，好发给房主。</summary>
        public Action<HandOp> Did;
        /// <summary>这是别人的手，在客人的电脑上照着演：牌藏没藏好等房主说，不自己算。</summary>
        public bool Follower;
        /// <summary>每变一次加一。没变就不用再发。</summary>
        public int Revision { get; private set; }
        /// <summary>最近一次正在藏牌是什么时候。警长的画面比房主慢一点点，吹哨时用它把这点时间补回来。</summary>
        public double LastHiding { get; private set; } = double.MinValue; CardItem lastHid;
        /// <summary>最近一次藏的是哪张。</summary>
        public CardItem LastHid => lastHid;
        int inside;   // 正在一次操作里面，里面再调用别的操作不另外报
        void Say(in HandOp op) { if (Did != null && inside == 0) Did(op); }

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
            foreach (var h in hands) h.Clear(); Revision++; LastHiding = double.MinValue;
            Selected = Touch = Flight = null; Dragging = DropReady = false; Carrying = null; Pocket = 0; smokes = emptyActs = returned = given = 0; Generation++;
            Notify("点击手牌选中，拖到桌面出牌。按住 Shift 加动作键带牌", FirstNoticeSeconds);
        }

        /// <summary>从牌堆摸一张，放在牌扇最右边。被警长叫停时也能摸。牌堆空了返回 null。</summary>
        public CardItem Draw(DrawPile pile) { var c = pile.Take(); if (c == null) return null; source = pile; drawn.Add(c); hand.Add(c); Revision++; return c; }

        /// <summary>这张牌还归这双手：在手里、藏好了，或者自己打在桌上的。</summary>
        public bool Has(CardItem c) => hand.Contains(c) || hidden.Contains(c) || played.Contains(c);
        /// <summary>抽牌：手里这张被别人抽走。盖过的章不带走。</summary>
        public bool Give(CardItem c) { if (!hand.Remove(c)) return false; if (!drawn.Remove(c)) given++; if (Selected == c) Selected = null; c.Stamped = false; Revision++; return true; }
        /// <summary>抽牌：从别人手里抽来一张，放在牌扇最右边。</summary>
        public void Receive(CardItem c) { drawn.Add(c); hand.Add(c); Revision++; }
        /// <summary>给手里这张私账盖章。</summary>
        public void Stamp(CardItem c) { c.Stamped = true; Revision++; }

        /// <summary>桌上的弃牌收回去重洗时，把自己打出的那张交出去。</summary>
        public bool GiveBack(CardItem c) { if (!played.Remove(c)) return false; returned++; Revision++; return true; }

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
            Step(now); Say(new HandOp(HandOpKind.Press, Now, side, action, carry)); if (action == HandAction.None || Frozen) return false;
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
            if (carry) Carrying = side; else if (!resume) emptyActs++; if (hides) { LastHiding = Now; lastHid = card; }
            Revision++; noticeUntil = 0; return true;
        }

        bool PressSmoke(HandSide side)
        {
            var h = this[side]; var other = this[Other(side)];
            if (IsBusy(side) || Carrying == side) return No(Name(side) + "手正忙，请用另一只手");
            if (IsSmoking(side) && !h.Stop.HasValue) return false;
            if (IsSmoking(other.Side) && !other.Stop.HasValue) return No("先松开 " + SmokeKey(other.Side) + "，再换手抽烟");
            float from = IsSmoking(side) ? Progress(side) : 0;
            h.Clear(); h.Action = HandAction.Smoke; h.Start = Now; h.From = from; if (from <= 0) smokes++;
            Revision++; noticeUntil = 0; return true;
        }

        /// <summary>松开动作键。只对正在做这个动作的手有效。</summary>
        public void Release(HandSide side, HandAction action, double now) { Step(now); Say(new HandOp(HandOpKind.Release, Now, side, action)); if (this[side].Action == action) Let(side); }
        /// <summary>松开 Shift：带着牌的手把牌带回来。</summary>
        public void ReleaseShift(double now) { ShiftHeld = false; Step(now); Say(new HandOp(HandOpKind.ReleaseShift, Now)); if (Carrying.HasValue) Let(Carrying.Value); }
        /// <summary>菜单打开、窗口失去焦点：放开所有按住的动作，拖着的牌退回。</summary>
        public void CancelAll(double now) { ShiftHeld = false; Step(now); Say(new HandOp(HandOpKind.Cancel, Now)); inside++; EndTouch(false, now, true); inside--; Let(HandSide.Left); Let(HandSide.Right); }

        /// <summary>警长吹哨后定住：手收回原位，拖着的牌退回，不能再动，直到 Thaw。已经藏好和打出的牌不受影响。</summary>
        public bool Frozen { get; private set; }
        public void Freeze(double now) { CancelAll(now); if (!Frozen) Revision++; Frozen = true; }
        public void Thaw() { if (Frozen) Revision++; Frozen = false; }

        /// <summary>哨声往回补的那一点点时间里，牌正好藏完了：退回手里，当作没藏成。返回退回的那张，没有就是 null。</summary>
        public CardItem Unhide(double late) { var c = lastHid; if (c == null || Now - LastHiding > late || !hidden.Remove(c)) return null; hand.Add(c); if (Selected == null) Selected = c; Revision++; return c; }
        /// <summary>正在藏的是哪一张，没在藏是 null。</summary>
        public CardItem Hiding => IsCatchable(HandSide.Left) ? this[HandSide.Left].Card : IsCatchable(HandSide.Right) ? this[HandSide.Right].Card : null;

        void Let(HandSide side) { var h = this[side]; if (h.Action != HandAction.None && !h.Stop.HasValue) { h.Stop = Now; Revision++; } }

        // ================= 鼠标：点击选牌，上拖出牌 =================

        /// <summary>在一张牌上按下鼠标。prefer 是鼠标那一侧的手，它忙就换另一只。</summary>
        public bool BeginTouch(int cardId, HandSide prefer, double now)
        {
            Step(now); Say(new HandOp(HandOpKind.Touch, Now, prefer, card: cardId)); if (Frozen || Touch != null || Flight != null) return false;
            var card = hand.Find(c => c.Id == cardId); if (card == null) return false;
            if (Carrying.HasValue) return No("先等拿牌的手完成动作");
            HandSide? free = Free(prefer) ? prefer : Free(Other(prefer)) ? Other(prefer) : (HandSide?)null;
            if (!free.HasValue) return No("两只手都在忙，等一只手空出来");
            Touch = card; TouchSide = free.Value; Dragging = false; Revision++; return true;
        }
        bool Free(HandSide s) => !IsBusy(s) && !IsSmoking(s) && Carrying != s;
        bool TouchedBy(HandSide s) => (Touch != null && TouchSide == s) || (Flight != null && FlightSide == s);

        /// <summary>按住的牌开始拖动。</summary>
        public void BeginDrag(double now) { Step(now); if (Touch == null || Dragging) return; Say(new HandOp(HandOpKind.Drag, Now)); Revision++; Dragging = true; DragStart = Now; Selected = Touch; noticeUntil = 0; }

        /// <summary>松开鼠标。没拖动就是点选；拖到桌面 (play) 就打出，否则退回原位。discard 表示被打断。</summary>
        public void EndTouch(bool play, double now, bool discard = false)
        {
            Step(now); if (Touch == null) return; Say(new HandOp(HandOpKind.End, Now, flag: play, discard: discard)); Revision++; var card = Touch; var side = TouchSide; bool dragged = Dragging;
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
                if (IsCatchable(h.Side)) { LastHiding = Now; lastHid = h.Card; }
                if (!Follower && h.Hides && !h.Settled && !h.Stop.HasValue && Now - h.Start >= HandTiming.ActionSeconds - 1e-6) Hide(h);
                if (h.Action != HandAction.None && h.Stop.HasValue && Progress(h.Side) <= 0) { if (Carrying == h.Side) Carrying = null; h.Clear(); }
            }
            bool both = IsAway(HandSide.Left) && IsAway(HandSide.Right);
            Pocket = both ? Math.Min(1, Pocket + dt / PocketInSeconds) : Math.Max(0, Pocket - dt / PocketOutSeconds);
        }

        void Hide(HandState h)
        {
            var card = h.Card; h.Settled = true; h.Card = null; Carrying = null; Revision++;
            hand.Remove(card); hidden.Add(card); if (Selected == card) Selected = null;
            Notify(Name(h.Side) + "手藏好了 " + card.Face.DisplayName + "，另一只手继续原动作");
        }

        // ================= 联机：照样做一遍、存一份、照着恢复 =================

        /// <summary>照样做一遍别人做过的操作。</summary>
        public void Do(in HandOp op)
        {
            inside++;
            try
            {
                switch (op.Kind)
                {
                    case HandOpKind.Press: Press(op.Side, op.Action, op.Flag, op.At); break; case HandOpKind.Release: Release(op.Side, op.Action, op.At); break;
                    case HandOpKind.ReleaseShift: { bool held = ShiftHeld; ReleaseShift(op.At); ShiftHeld = held; break; } case HandOpKind.Cancel: { bool held = ShiftHeld; CancelAll(op.At); ShiftHeld = held; break; }
                    case HandOpKind.Touch: BeginTouch(op.Card, op.Side, op.At); break; case HandOpKind.Drag: BeginDrag(op.At); break; default: EndTouch(op.Flag, op.At, op.Discard); break;
                }
            }
            finally { inside--; }
        }

        static int IdOf(CardItem c) => c != null ? c.Id : 0;
        /// <summary>此刻的全部状态。owner：是不是给本人的。给别人的那份没有手牌的牌面，也不说选中了哪张。</summary>
        public void Write(WireWriter w, bool owner)
        {
            w.Double(Now).Byte((Frozen ? 1 : 0) | (Dragging ? 2 : 0) | (FlightPlay ? 4 : 0) | (int)TouchSide << 3 | (int)FlightSide << 4).Byte(Carrying.HasValue ? (int)Carrying.Value + 1 : 0).Double(DragStart).Double(FlightStart);
            w.Ids(hand, owner).Ids(hidden, owner).Ids(played, true).Ids(drawn, false).Short(smokes).Short(emptyActs).Short(returned).Short(given).Byte(IdOf(Touch)).Byte(IdOf(Flight)).Byte(owner ? IdOf(Selected) : 0);
            foreach (var h in hands) { w.Byte((int)h.Action | (h.Playing ? 8 : 0) | (h.Carry ? 16 : 0) | (h.Hides ? 32 : 0) | (h.Settled ? 64 : 0) | (h.Stop.HasValue ? 128 : 0)).Byte(IdOf(h.Card)).Double(h.Start).Float(h.From); if (h.Stop.HasValue) w.Double(h.Stop.Value); }
        }

        /// <summary>
        /// 照房主发来的恢复。本人的：钟也拨到房主那份的时刻，之后把还没得到回音的操作再做一遍（见 TableGuest）。
        /// 别人的：自己的钟不动，把里面的时刻都换算过来。
        /// </summary>
        public void Read(WireReader r, CardBook book, bool owner)
        {
            CardItem Card() { int id = r.Byte(); return id == 0 ? null : book.Get(id); }
            double at = r.Double(), shift = owner ? 0 : Now - at; if (owner) Now = at; int b = r.Byte(), c = r.Pick(2); Frozen = (b & 1) != 0; Dragging = (b & 2) != 0; FlightPlay = (b & 4) != 0; TouchSide = (HandSide)(b >> 3 & 1); FlightSide = (HandSide)(b >> 4 & 1); Carrying = c == 0 ? (HandSide?)null : (HandSide)(c - 1);
            DragStart = r.Double() + shift; FlightStart = r.Double() + shift; book.Read(r, owner, hand); book.Read(r, owner, hidden); book.Read(r, true, played); book.Read(r, false, drawn); smokes = r.Short(); emptyActs = r.Short(); returned = r.Short(); given = r.Short(); Touch = Card(); Flight = Card(); Selected = Card();
            foreach (var h in hands)
            {
                int f = r.Byte(); if ((f & 7) > (int)HandAction.TouchNape) throw new WireException("没有这个动作"); h.Action = (HandAction)(f & 7); h.Playing = (f & 8) != 0; h.Carry = (f & 16) != 0; h.Hides = (f & 32) != 0; h.Settled = (f & 64) != 0;
                h.Card = Card(); h.Start = r.Double() + shift; h.From = r.Float(); h.Stop = (f & 128) != 0 ? r.Double() + shift : (double?)null;
            }
            if (Dragging && Touch == null) Dragging = false; Revision++;
        }

        /// <summary>本人收到房主那份：先恢复，再把房主还没看到的操作补上，最后回到现在。对得上的话，和原来一模一样，画面不会跳。</summary>
        public void Catch(WireReader r, CardBook book, IEnumerable<HandOp> since)
        {
            double was = Now; float pocket = Pocket; string text = notice; double until = noticeUntil; Read(r, book, true);
            foreach (var op in since) Do(op); Step(was); Pocket = pocket; notice = text; noticeUntil = until;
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
            if (Selected != null) { string what = Selected.Stamped ? "盖过章了，能当普通牌打" : CardCatalog.Effect(Selected.Face.Kind); return "已选 " + Selected.Face.DisplayName + "　·　" + (what != "" ? what : "拖到桌面出牌，按住 Shift 加动作键带牌"); }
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
