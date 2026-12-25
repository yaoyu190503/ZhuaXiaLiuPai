using System;
using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>右手此刻的记录。只有 HandsModel 能改它，画面和界面只读。</summary>
    public sealed class HandState
    {
        /// <summary>None 表示没有动作，正扶着牌扇。</summary>
        public HandAction Action { get; internal set; }
        /// <summary>true：正在把牌放到桌上。</summary>
        public bool Playing { get; internal set; }
        /// <summary>正在揍哪个座位，没在揍人是 -1。</summary>
        public int Target { get; internal set; } = -1;
        public bool Punching => Target >= 0;
        /// <summary>这次动作的开始时刻、从多少进度接着做。</summary>
        public double Start { get; internal set; }
        public float From { get; internal set; }
        /// <summary>松手时刻。没松手是 null。</summary>
        public double? Stop { get; internal set; }
        /// <summary>从什么时候起改成快收。只有空手要出牌、要揍人时才有。</summary>
        public double? Rush { get; internal set; }
        /// <summary>这次动作是夹着牌开始的，也就是在藏牌。</summary>
        public bool Carry { get; internal set; }
        /// <summary>夹在手里的牌。脱手以后是 null。</summary>
        public CardItem Card { get; internal set; }
        internal HandState() { }
        internal void Clear() { Action = HandAction.None; Playing = Carry = false; Target = -1; Start = 0; From = 0; Stop = Rush = null; Card = null; }
    }

    public enum HandOpKind { Press, Release, Cancel, Touch, Drag, End, Punch }

    /// <summary>本人做的一次操作。联机时发给房主，在他那边的同一双手上照样做一遍。</summary>
    public readonly struct HandOp
    {
        /// <summary>Flag：夹着牌、拖到了桌上。Discard：被打断。揍人时 Card 放的是揍哪个座位。At：在自己的钟上是几点。</summary>
        public readonly HandOpKind Kind; public readonly HandAction Action; public readonly bool Flag, Discard; public readonly int Card; public readonly double At;
        public HandOp(HandOpKind kind, double at, HandAction action = HandAction.None, bool flag = false, bool discard = false, int card = 0) { Kind = kind; At = at; Action = action; Flag = flag; Discard = discard; Card = card; }
        public void Write(WireWriter w) => w.Byte((int)Kind).Byte((int)Action | (Flag ? 16 : 0) | (Discard ? 32 : 0)).Byte(Card).Double(At);
        public static HandOp Read(WireReader r)
        {
            var k = (HandOpKind)r.Pick((int)HandOpKind.Punch); int b = r.Byte(), a = b & 15, card = r.Byte(); if (a > (int)HandAction.TouchChin) throw new WireException("没有这个动作"); return new HandOp(k, r.Double(), (HandAction)a, (b & 16) != 0, (b & 32) != 0, card);
        }
    }

    /// <summary>
    /// 一位玩家的手和手牌。纯逻辑：不碰画面，时间（秒）由外面传进来。
    /// 左手一直拿着牌扇；右手抽烟、摸下巴、藏牌、出牌、揍人。制作人 2026-12-24 定的，不再照试玩网页。
    /// 任何操作之后，手里 + 藏好 + 打出 的张数都不变，只有摸牌会多一张。
    /// </summary>
    public sealed class HandsModel
    {
        // ---- 只属于规则的时间，单位秒 ----
        /// <summary>松手出牌后，这只手过多久才空出来。</summary>
        public const float PlayHandSeconds = 1.0f;
        /// <summary>打出的牌飞多久、退回的牌飞多久。这段时间不能再拿别的牌。</summary>
        public const float PlayFlightSeconds = 0.235f, BackFlightSeconds = 0.385f;
        const float NoticeSeconds = 1.7f, FirstNoticeSeconds = 5f, Slice = 1f / 60f;

        readonly CardItem[] dealt; readonly List<CardItem> drawn = new List<CardItem>(); DrawPile source;
        readonly List<CardItem> hand = new List<CardItem>(), hidden = new List<CardItem>(), played = new List<CardItem>();
        string notice = ""; double noticeUntil;
        int smokes, emptyActs, returned, given;

        public double Now { get; private set; }
        /// <summary>右手。</summary>
        public readonly HandState Paw = new HandState();
        /// <summary>还属于自己的牌，包括正夹在右手里、正往下掉的那一张。</summary>
        public IReadOnlyList<CardItem> Hand => hand;
        public IReadOnlyList<CardItem> Hidden => hidden;
        public IReadOnlyList<CardItem> Played => played;
        public int Total => dealt.Length + drawn.Count - returned - given;
        /// <summary>选中的牌，只有本人知道。</summary>
        public CardItem Selected { get; private set; }
        /// <summary>已经脱手、正往下掉的牌，什么时候开始掉的，从哪个动作掉下来的。</summary>
        public CardItem Falling { get; private set; }
        public double FallStart { get; private set; }
        public HandAction FallFrom { get; private set; }
        /// <summary>正在藏的那张：从按下藏牌键起，到牌掉下去藏好、或者退回牌扇为止，制作人 2026-12-24 定的。没在藏是 null。警长吹哨时按它取证。</summary>
        public CardItem Hiding => Paw.Card ?? Falling;
        /// <summary>每次重置加一，画面靠它知道要整个重来。</summary>
        public int Generation { get; private set; }
        /// <summary>画面告诉逻辑：鼠标是否已拖到桌面上方，只影响提示文字。</summary>
        public bool DropReady;

        // ---- 正式开局时由 RoundGame 接上 ----
        /// <summary>这张牌现在能不能打。返回不能的原因，能打就是 null。没接就是练习，随时能打。</summary>
        public Func<CardItem, string> Rule;
        /// <summary>现在能不能藏牌。警长不能。没接就是都能。</summary>
        public Func<bool> MayHide;
        public bool CanHide => !Ended && (MayHide == null || MayHide());
        /// <summary>这一局打完了：牌都不能再动，人随便活动。由 RoundGame 说。</summary>
        public bool Ended;
        /// <summary>打出了一张。</summary>
        public event Action<CardItem> PlayedOut;
        /// <summary>一拳打到了哪个座位。联机对账时会把最近几步重做一遍，所以同一拳只报一次。</summary>
        public event Action<int> Landed; double landed = double.MinValue;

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
        /// <summary>按下后已经拖动。</summary>
        public bool Dragging { get; private set; }
        public double DragStart { get; private set; }
        public CardItem Flight { get; private set; }
        public double FlightStart { get; private set; }
        public bool FlightPlay { get; private set; }

        public HandsModel(IEnumerable<CardItem> cards, double now = 0)
        {
            dealt = new List<CardItem>(cards).ToArray();
            var ids = new HashSet<int>(); foreach (var c in dealt) if (!ids.Add(c.Id)) throw new ArgumentException("牌的编号重复：" + c.Id);
            Now = now; Reset(now);
        }

        public void Reset(double now)
        {
            Now = Math.Max(Now, now);
            foreach (var c in drawn) source.Return(c); drawn.Clear();   // 摸来的还给牌堆，不然牌会越来越多
            hand.Clear(); hand.AddRange(dealt); hidden.Clear(); played.Clear();
            Paw.Clear(); Revision++; LastHiding = double.MinValue;
            Selected = Touch = Flight = Falling = null; Dragging = DropReady = false; smokes = emptyActs = returned = given = 0; Generation++;
            Notify(Lang.T("点一张牌选中，拖到桌面出牌；按住 S 或 D 把它藏起来"), FirstNoticeSeconds);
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

        /// <summary>动作进度：0 在牌扇，1 满 2 秒。手在 DropAt 就到位，后面是牌往下掉的时间。松手半秒退回，中途再按从当前位置接着走。</summary>
        public float Progress
        {
            get
            {
                if (Paw.Action == HandAction.None) return 0; if (!Paw.Stop.HasValue) return Raised;
                return Math.Min(Raised, HandTiming.DropAt / HandTiming.ActionSeconds) * (1 - Back);   // 手在 DropAt 就到顶了，从那里往回算，一松开就看得到手在动
            }
        }
        /// <summary>松手以前抬到了几成。</summary>
        float Raised => Mix(Paw.From, 1, Clamp(((Paw.Stop ?? Now) - Paw.Start) / HandTiming.ActionSeconds));
        /// <summary>松手以后收回了几成，只看过了多久，和手抬得多高没关系。所以点一下就松开，也要收满半秒。</summary>
        float Back => !Paw.Stop.HasValue ? 0 : Clamp(((Paw.Rush ?? Now) - Paw.Stop.Value) / HandTiming.ReturnSeconds + (Paw.Rush.HasValue ? (Now - Paw.Rush.Value) / HandTiming.RushSeconds : 0));
        /// <summary>从按下到现在（松手后停在松手那一刻）过了多久。</summary>
        public float HeldSeconds => Paw.Action == HandAction.None && !Paw.Playing ? 0 : (float)((Paw.Stop ?? Now) - Paw.Start);
        public bool IsSmoking => Paw.Action == HandAction.Smoke;
        /// <summary>右手没空：做动作、收手或出牌中。</summary>
        public bool IsBusy => Paw.Playing ? Now - Paw.Start < PlayHandSeconds : Paw.Punching ? Now - Paw.Start < HandTiming.PunchSeconds : Paw.Action != HandAction.None;
        /// <summary>右手正在回来，马上就有空。</summary>
        public bool IsReturning => Paw.Playing || Paw.Punching || Paw.Stop.HasValue;
        public bool IsCatchable => Hiding != null;
        /// <summary>空着的手在做动作或慢慢收回，这时要出牌、要揍人，可以让它快收。</summary>
        public bool CanRush => Paw.Action != HandAction.None && Hiding == null && !Paw.Rush.HasValue;

        public HandPhase Phase => IsReturning ? (IsBusy ? HandPhase.Returning : HandPhase.Holding) : Paw.Action == HandAction.None ? HandPhase.Holding : Now - Paw.Start < HandTiming.ActionSeconds ? HandPhase.Exposed : HandPhase.Settled;

        public TableResult Stats() => new TableResult { Played = played.Count + returned, Hidden = hidden.Count, Remaining = hand.Count, Smokes = smokes, EmptyActs = emptyActs };

        // ================= 按键 =================

        /// <summary>按下动作键。carry：夹着选中的牌做，也就是藏牌。返回 false 表示没有开始，原因写在提示里。</summary>
        public bool Press(HandAction action, bool carry, double now)
        {
            Step(now); Say(new HandOp(HandOpKind.Press, Now, action, carry)); if (action == HandAction.None || Frozen || Touch != null || Flight != null) return false;
            var h = Paw; bool resume = h.Action == action && h.Stop.HasValue && h.Carry == carry && (!carry || h.Card != null);
            if (IsBusy && !resume) return IsReturning ? false : No(Lang.F("先松开 {0}", Key(h.Action, h.Carry)));
            if (carry && !resume)
            {
                if (!CanHide) return No(Ended ? Lang.T("这一局打完了，牌不用藏了") : Lang.T("警长不能藏牌，轮到你时照常出牌")); if (Falling != null) return No(Lang.T("上一张还在往下掉"));
                if (Selected == null) return No(Lang.F("先点一张牌，再按 {0}", Key(action, true))); if (hand.Count == 1) return No(Lang.T("末张不能藏，请把它拖到桌面打出"));
            }
            float from = resume ? Progress : 0; var card = !carry ? null : resume ? h.Card : Selected; h.Clear(); h.Action = action; h.Start = Now; h.From = from; h.Carry = carry; h.Card = card;
            if (!resume) { if (action == HandAction.Smoke) smokes++; else if (!carry) emptyActs++; } if (carry) { LastHiding = Now; lastHid = card; }
            Revision++; noticeUntil = 0; return true;
        }

        /// <summary>
        /// 揍一位玩家。只是好玩，不碰牌，也不影响输赢。手在抽烟、摸下巴就先放下，返回 false，手空了再叫一次。
        /// 夹着牌、拖着牌、被叫停时不能揍。
        /// </summary>
        public bool Punch(int target, double now)
        {
            Step(now); Say(new HandOp(HandOpKind.Punch, Now, card: target)); if (Frozen || Touch != null || Flight != null || target < 0) return false;
            if (Hiding != null) return No(Lang.T("先等手里这张牌放好")); if (IsBusy) { Hurry(); return false; } Paw.Clear(); Paw.Target = target; Paw.Start = Now; Revision++; noticeUntil = 0; return true;
        }

        /// <summary>松开动作键。只对正在做的这个动作有效。牌已经脱手的话，照样掉下去藏好。</summary>
        public void Release(HandAction action, bool carry, double now) { Step(now); Say(new HandOp(HandOpKind.Release, Now, action, carry)); if (Paw.Action == action && Paw.Carry == carry) Let(); }
        /// <summary>菜单打开、窗口失去焦点：放开按住的动作，拖着的牌退回。</summary>
        public void CancelAll(double now) { Step(now); Say(new HandOp(HandOpKind.Cancel, Now)); inside++; EndTouch(false, now, true); inside--; Let(); }

        /// <summary>警长吹哨后定住：手收回原位，拖着的和正往下掉的牌退回，不能再动，直到 Thaw。已经藏好和打出的牌不受影响。</summary>
        public bool Frozen { get; private set; }
        public void Freeze(double now) { CancelAll(now); Falling = null; if (!Frozen) Revision++; Frozen = true; }
        public void Thaw() { if (Frozen) Revision++; Frozen = false; }

        /// <summary>哨声往回补的那一点点时间里，牌正好藏完了：退回手里，当作没藏成。返回退回的那张，没有就是 null。</summary>
        public CardItem Unhide(double late) { var c = lastHid; if (c == null || Now - LastHiding > late || !hidden.Remove(c)) return null; hand.Add(c); if (Selected == null) Selected = c; Revision++; return c; }
        void Let() { if (Paw.Action != HandAction.None && !Paw.Stop.HasValue) { Paw.Stop = Now; Revision++; } }

        /// <summary>空手快收。已经在慢慢收的，从现在的位置接着快收。</summary>
        void Hurry() { if (!CanRush) return; Let(); Paw.Rush = Now; Revision++; }

        // ================= 鼠标：点击选牌，上拖出牌 =================

        /// <summary>在一张牌上按下鼠标。右手在抽烟、摸下巴时也能点选，真的拖起来才要用到手。</summary>
        public bool BeginTouch(int cardId, double now)
        {
            Step(now); Say(new HandOp(HandOpKind.Touch, Now, card: cardId)); if (Frozen || Touch != null || Flight != null) return false;
            var card = hand.Find(c => c.Id == cardId); if (card == null) return false; if (Hiding != null) return No(Lang.T("先等手里这张牌放好"));
            Touch = card; Dragging = false; Revision++; return true;
        }

        /// <summary>按住的牌开始拖动。右手正忙就先放下手里的动作，等手回来，下一帧再叫一次。</summary>
        public void BeginDrag(double now)
        {
            Step(now); if (Touch == null || Dragging) return; if (IsBusy) { if (CanRush) { Say(new HandOp(HandOpKind.Drag, Now)); Hurry(); } return; }
            Say(new HandOp(HandOpKind.Drag, Now)); Revision++; Dragging = true; DragStart = Now; Selected = Touch; noticeUntil = 0;
        }

        /// <summary>松开鼠标。没拖动就是点选；拖到桌面 (play) 就打出，否则退回原位。discard 表示被打断。</summary>
        public void EndTouch(bool play, double now, bool discard = false)
        {
            Step(now); if (Touch == null) return; Say(new HandOp(HandOpKind.End, Now, flag: play, discard: discard)); Revision++; var card = Touch; bool dragged = Dragging;
            Touch = null; Dragging = DropReady = false;
            if (!dragged) { if (!discard) { Selected = card; noticeUntil = 0; } return; }
            string why = play && !discard ? Rule?.Invoke(card) : null; Flight = card; FlightStart = Now; FlightPlay = play && !discard && why == null;
            if (FlightPlay)
            {
                hand.Remove(card); played.Add(card); Selected = null;
                Paw.Clear(); Paw.Playing = true; Paw.Start = Now; Notify(Lang.F("打出了 {0}", card.Face.DisplayName)); PlayedOut?.Invoke(card);
            }
            else { Selected = card; Notify(why ?? Lang.F("牌已退回，仍选中 {0}", card.Face.DisplayName), why != null ? 2.6f : NoticeSeconds); }
        }

        /// <summary>不经过鼠标，直接打出一张。手没空或规则不让就返回 false。时间到了代出时用。</summary>
        public bool PlayNow(CardItem card, double now)
        {
            Step(now); if (IsBusy || Rule?.Invoke(card) != null || !BeginTouch(card.Id, now)) return false;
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
            if (Hiding != null) { LastHiding = Now; lastHid = Hiding; } var h = Paw;
            if (!Follower && h.Card != null && !h.Stop.HasValue && Now - h.Start >= HandTiming.DropAt - 1e-6) { Falling = h.Card; FallFrom = h.Action; FallStart = h.Start + HandTiming.DropAt; h.Card = null; Revision++; }
            if (!Follower && Falling != null && Now - FallStart >= HandTiming.DropSeconds - 1e-6) Hide();
            if (h.Punching && Now - h.Start >= HandTiming.PunchHit - 1e-6 && Math.Abs(h.Start - landed) > HandTiming.PunchHit) { landed = h.Start; Landed?.Invoke(h.Target); }
            if (h.Playing || h.Punching ? !IsBusy : Back >= 1) h.Clear();
        }

        void Hide()
        {
            var card = Falling; Falling = null; Revision++; hand.Remove(card); hidden.Add(card); if (Selected == card) Selected = null; Notify(Lang.F("藏好了 {0}", card.Face.DisplayName));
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
                    case HandOpKind.Press: Press(op.Action, op.Flag, op.At); break; case HandOpKind.Release: Release(op.Action, op.Flag, op.At); break; case HandOpKind.Cancel: CancelAll(op.At); break;
                    case HandOpKind.Touch: BeginTouch(op.Card, op.At); break; case HandOpKind.Drag: BeginDrag(op.At); break; case HandOpKind.Punch: Punch(op.Card, op.At); break; default: EndTouch(op.Flag, op.At, op.Discard); break;
                }
            }
            finally { inside--; }
        }

        static int IdOf(CardItem c) => c != null ? c.Id : 0;
        /// <summary>此刻的全部状态。owner：是不是给本人的。给别人的那份没有手牌的牌面，也不说选中了哪张。</summary>
        public void Write(WireWriter w, bool owner)
        {
            w.Double(Now).Byte((Frozen ? 1 : 0) | (Dragging ? 2 : 0) | (FlightPlay ? 4 : 0) | (int)FallFrom << 4).Double(DragStart).Double(FlightStart).Double(FallStart);
            w.Ids(hand, owner).Ids(hidden, owner).Ids(played, true).Ids(drawn, false).Short(smokes).Short(emptyActs).Short(returned).Short(given).Byte(IdOf(Touch)).Byte(IdOf(Flight)).Byte(IdOf(Falling)).Byte(owner ? IdOf(Selected) : 0);
            var h = Paw; w.Byte((int)h.Action | (h.Playing ? 8 : 0) | (h.Carry ? 16 : 0) | (h.Rush.HasValue ? 32 : 0) | (h.Punching ? 64 : 0) | (h.Stop.HasValue ? 128 : 0)).Byte(IdOf(h.Card)).Double(h.Start).Float(h.From); if (h.Stop.HasValue) w.Double(h.Stop.Value); if (h.Rush.HasValue) w.Double(h.Rush.Value); if (h.Punching) w.Byte(h.Target);
        }

        /// <summary>
        /// 照房主发来的恢复。本人的：钟也拨到房主那份的时刻，之后把还没得到回音的操作再做一遍（见 TableGuest）。
        /// 别人的：自己的钟不动，把里面的时刻都换算过来。
        /// </summary>
        public void Read(WireReader r, CardBook book, bool owner)
        {
            CardItem Card() { int id = r.Byte(); return id == 0 ? null : book.Get(id); }
            double at = r.Double(), shift = owner ? 0 : Now - at; if (owner) Now = at; int b = r.Byte(); if (b >> 4 > (int)HandAction.TouchChin) throw new WireException("没有这个动作"); Frozen = (b & 1) != 0; Dragging = (b & 2) != 0; FlightPlay = (b & 4) != 0; FallFrom = (HandAction)(b >> 4);
            DragStart = r.Double() + shift; FlightStart = r.Double() + shift; FallStart = r.Double() + shift; book.Read(r, owner, hand); book.Read(r, owner, hidden); book.Read(r, true, played); book.Read(r, false, drawn); smokes = r.Short(); emptyActs = r.Short(); returned = r.Short(); given = r.Short(); Touch = Card(); Flight = Card(); Falling = Card(); Selected = Card();
            var h = Paw; int f = r.Byte(); if ((f & 7) > (int)HandAction.TouchChin) throw new WireException("没有这个动作"); h.Action = (HandAction)(f & 7); h.Playing = (f & 8) != 0; h.Carry = (f & 16) != 0;
            h.Card = Card(); h.Start = r.Double() + shift; h.From = r.Float(); h.Stop = (f & 128) != 0 ? r.Double() + shift : (double?)null; h.Rush = (f & 32) != 0 ? r.Double() + shift : (double?)null; h.Target = (f & 64) != 0 ? r.Byte() : -1;
            if (Dragging && Touch == null) Dragging = false; Revision++;
        }

        /// <summary>本人收到房主那份：先恢复，再把房主还没看到的操作补上，最后回到现在。对得上的话，和原来一模一样，画面不会跳。</summary>
        public void Catch(WireReader r, CardBook book, IEnumerable<HandOp> since)
        {
            double was = Now; string text = notice; double until = noticeUntil; Read(r, book, true);
            foreach (var op in since) Do(op); Step(was); notice = text; noticeUntil = until;
        }

        // ================= 给本人看的文字 =================

        /// <summary>键位：W 抽烟、A 摸下巴是空手；下面的 S、D 是夹着牌做同样的动作。</summary>
        public static string Key(HandAction a, bool carry) => a == HandAction.Smoke ? carry ? "S" : "W" : a == HandAction.TouchChin ? carry ? "D" : "A" : "";
        public static string ActionName(HandAction a) => a == HandAction.Smoke ? Lang.T("抽烟") : a == HandAction.TouchChin ? Lang.T("摸下巴") : "";

        /// <summary>在提示那一行说一句。</summary>
        public void Tell(string text) => Notify(text, 2.2f);
        bool No(string text) { Notify(text); return false; }
        void Notify(string text, float seconds = NoticeSeconds) { notice = text; noticeUntil = Now + seconds; }

        /// <summary>右手现在在干什么。</summary>
        public string PhaseText
        {
            get
            {
                var h = Paw; if (Falling != null) return Lang.T("牌滑下去了"); if (!IsBusy) return Lang.T("空着"); if (h.Playing) return Lang.T("出牌"); if (h.Punching) return Lang.T("揍人"); if (h.Stop.HasValue) return Lang.T("收手");
                return h.Card != null ? h.Action == HandAction.Smoke ? Lang.T("夹着牌抽烟") : Lang.T("夹着牌摸下巴") : h.Carry ? Lang.T("藏好了") : ActionName(h.Action);
            }
        }

        /// <summary>按键面板上的小提示。</summary>
        public string TipText
        {
            get
            {
                var h = Paw; if (Falling != null) return Lang.T("再等半秒"); if (IsBusy) return IsReturning ? h.Card != null ? Lang.T("还没放回去，小心") : Lang.T("正在回位") : h.Card != null ? Lang.T("按满 2 秒，松开取消") : Lang.T("松开收手");
                return Ended ? Lang.T("按住做动作") : !CanHide ? Lang.T("警长不能藏牌") : Selected != null ? Lang.F("按住 S 或 D 藏{0}", Selected.Face.DisplayName) : Lang.T("按住做动作");
            }
        }

        /// <summary>有话要说：开头几秒的操作说明、按错了、藏好了、打出或退回、正在拖牌、牌都出完了。其余时间中间那行可以淡出。</summary>
        public bool HasNews => Dragging || Now < noticeUntil || hand.Count == 0;

        /// <summary>中间一行提示。</summary>
        public string TopText()
        {
            if (Dragging) return Rule?.Invoke(Touch) ?? (DropReady ? Lang.F("松开鼠标，正常打出 {0}", Touch.Face.DisplayName) : Lang.T("继续向上拖，进入桌面再松手"));
            if (Now < noticeUntil) return notice;
            if (hand.Count == 0) return Rule != null ? Lang.T("你的牌出完了") : Lang.T("练习结束，按 R 重置");
            if (IsBusy) return PhaseText;
            if (Selected != null) { string what = Selected.Stamped ? Lang.T("盖过章了，能当普通牌打") : CardCatalog.Effect(Selected.Face.Kind); return Lang.F("已选 {0}　·　{1}", Selected.Face.DisplayName, what != "" ? what : CanHide ? Lang.T("拖到桌面出牌，按住 S 或 D 藏起来") : Lang.T("拖到桌面出牌")); }
            return Lang.T("点一张牌选中，或直接向上拖动出牌");
        }

        /// <summary>进度条长度：离藏好还有多久。空手时也一样走，免得旁边的人从屏幕上看出来。</summary>
        public float Meter => Falling != null ? Clamp((Now - FallStart + HandTiming.DropAt) / HandTiming.ActionSeconds) : Paw.Action == HandAction.None ? 0 : Paw.Stop.HasValue ? Raised * (1 - Back) : Clamp(HeldSeconds / HandTiming.ActionSeconds);

        static float Clamp(double v) => v < 0 ? 0 : v > 1 ? 1 : (float)v;
        static float Mix(float a, float b, float t) => a + (b - a) * t;
    }
}
