using System;
using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>
    /// 规则里没有、但大家看得到的样子：头转向哪边，牌拖到了哪里。每秒发二十几次，错过一次也不要紧。
    /// 位置都是座位坐标：X 往他的右手，Y 往上，Z 往桌子中央。
    /// </summary>
    public struct SeatPose
    {
        /// <summary>这个座位是真人。</summary>
        public bool Person;
        /// <summary>他正看着哪个方向，度：Yaw 往他的右手边是正，Pitch 往下是正。Eyes 是 false 时还不知道。真人是鼠标指着的地方，电脑是它眼睛盯着的地方。</summary>
        public bool Eyes; public float Yaw, Pitch;
        public bool Drag; public float X, Y, Z, Qx, Qy, Qz, Qw;
        static int Clip(float v, float scale) => (int)Math.Round(Math.Max(-32000, Math.Min(32000, v * scale)));
        public void Write(WireWriter w) { w.Byte((Person ? 1 : 0) | (Drag ? 2 : 0) | (Eyes ? 4 : 0)).Short(Clip(Yaw, 100)).Short(Clip(Pitch, 100)); if (Drag) w.Short(Clip(X, 5000)).Short(Clip(Y, 5000)).Short(Clip(Z, 5000)).Short(Clip(Qx, 30000)).Short(Clip(Qy, 30000)).Short(Clip(Qz, 30000)).Short(Clip(Qw, 30000)); }
        public static SeatPose Read(WireReader r)
        {
            float S(float scale) => (short)r.Short() / scale; int b = r.Byte(); var p = new SeatPose { Person = (b & 1) != 0, Drag = (b & 2) != 0, Eyes = (b & 4) != 0, Yaw = S(100), Pitch = S(100) }; if (p.Drag) { p.X = S(5000); p.Y = S(5000); p.Z = S(5000); p.Qx = S(30000); p.Qy = S(30000); p.Qz = S(30000); p.Qw = S(30000); } return p;
        }
    }

    /// <summary>发送的节奏，秒。</summary>
    public static class TableTiming
    {
        public const double PoseEvery = 1 / 25.0, ClockEvery = 1;
        /// <summary>开局时最多等朋友摆多久牌桌。</summary>
        public const double WaitSeconds = 25;
        /// <summary>客人的钟这么久没消息，就先替他往下走，免得一个人卡住全桌都等着。</summary>
        public const double StallSeconds = .6;
        /// <summary>警长在客人那边时，吹哨最多往回补多少秒。</summary>
        public const double LateMost = .35;
    }

    /// <summary>
    /// 房主这一头。真正的牌局在这里：客人按了什么，就在他那双手上照样做一遍；谁变了，就发给大家。
    /// 每位客人的手都走他自己的钟，按住了多少秒以他那边为准，网络快慢不影响藏没藏成。
    /// </summary>
    public sealed class TableHost
    {
        sealed class Friend { public double Clock, Quiet; public int Done; public bool Owes; }

        readonly ITableWire wire; readonly SortedDictionary<int, HandsModel> hands; readonly RoundGame round; readonly SheriffGame sheriff; readonly WireWriter w = new WireWriter();
        readonly Dictionary<int, Friend> friends = new Dictionary<int, Friend>(); readonly HashSet<int> fresh = new HashSet<int>(); readonly Dictionary<int, int> sent = new Dictionary<int, int>(); readonly List<(int, bool)> drew = new List<(int, bool)>(); bool shuffled; object roundMark, sheriffMark; bool wasWaiting; double poseIn, clockIn, waited; bool begun;

        /// <summary>每个座位的样子。房主自己和电脑的由画面填，客人的由客人发来。</summary>
        public readonly SeatPose[] Poses = new SeatPose[RoomState.MaxPlayers];
        /// <summary>有客人走了，他的座位该由电脑接手。</summary>
        public event Action<int> Vacated;
        /// <summary>还在等朋友摆好牌桌，先别开始。</summary>
        public bool Waiting => !begun;
        /// <summary>还没摆好牌桌的座位。</summary>
        public IEnumerable<int> Missing => friends.Keys.Where(s => !wire.Here.Contains(s));

        public TableHost(ITableWire link, IDictionary<int, HandsModel> models, IEnumerable<int> people, RoundGame game, SheriffGame law)
        {
            wire = link; hands = new SortedDictionary<int, HandsModel>(models); round = game; sheriff = law; foreach (int s in people) { friends[s] = new Friend(); Poses[s].Person = true; } foreach (var h in hands) sent[h.Key] = -1;
            if (round != null) { round.Relabel = true; round.Bell.Grace = BellTiming.Grace; round.Drew += (seat, c) => drew.Add((seat, c != null)); round.Reshuffled += () => { shuffled = true; w.Clear().Byte(round.LastReshuffled.Count); foreach (int id in round.LastReshuffled) w.Byte(id); foreach (int g in wire.Here) if (!fresh.Contains(g)) wire.Send(g, TableMsg.Forget, w); }; }   // 编号一换就马上说，排在后面的牌才不会认错
            foreach (int s in wire.Here) fresh.Add(s); wire.Got += Got; wire.Arrived += Arrived; wire.Left += Left;
        }
        public void Dispose() { wire.Got -= Got; wire.Arrived -= Arrived; wire.Left -= Left; }

        void Arrived(int seat) => fresh.Add(seat);
        void Left(int seat) { fresh.Remove(seat); if (!friends.Remove(seat)) return; Poses[seat] = default; hands[seat].CancelAll(hands[seat].Now); Vacated?.Invoke(seat); }

        void Got(int seat, TableMsg kind, WireReader r)
        {
            if (!friends.TryGetValue(seat, out var f)) return; var m = hands[seat];
            switch (kind)
            {
                case TableMsg.Hands:
                    int n = r.Byte(); for (int i = 0; i < n; i++) { int order = r.Int(); var op = HandOp.Read(r); if (op.At > m.Now + 60) throw new WireException("时间不对"); m.Do(op); f.Done = order; f.Clock = Math.Max(f.Clock, op.At); } f.Owes = true; f.Quiet = 0; break;
                case TableMsg.Pose: double at = r.Double(); if (at > m.Now + 60) throw new WireException("时间不对"); if (at < m.Now - .1) f.Owes = true; f.Clock = Math.Max(f.Clock, at); f.Quiet = 0; Poses[seat] = SeatPose.Read(r); Poses[seat].Person = true; break;
                case TableMsg.Ask: int what = r.Byte(), arg = r.Int(); Ask(seat, m, what, arg); break;
            }
        }
        void Ask(int seat, HandsModel m, int what, int arg)
        {
            switch (what)
            {
                case (int)RoundGame.Wish.Take: if (begun) round?.TakeRole(seat, arg); break;
                case (int)RoundGame.Wish.Draw: if (sheriff.Phase == SheriffPhase.Watching && m.Touch == null && m.Hiding == null) round?.Draw(seat); break;
                case (int)RoundGame.Wish.Slap: round?.Bell.Report(seat, arg); break;
                case (int)RoundGame.Wish.Choose: round?.Choose(seat, arg); break;
                case (int)RoundGame.Wish.Pick: round?.Pick(seat, arg); break;
                case (int)SheriffGame.Wish.Blow: sheriff.Blow(seat, TableTiming.LateMost); break;
                case (int)SheriffGame.Wish.Aim: if (seat == sheriff.Sheriff) sheriff.AimAt(arg); break;
                case (int)SheriffGame.Wish.Accuse: if (seat == sheriff.Sheriff) sheriff.Accuse(arg); break;
            }
        }

        /// <summary>这双手这一帧该走到几点。客人的跟着他自己的钟，留一点点余地，画面才顺。</summary>
        public double Clock(int seat, float dt)
        {
            double now = hands[seat].Now; if (!friends.TryGetValue(seat, out var f)) return now + dt;
            f.Quiet += dt; if (f.Quiet > TableTiming.StallSeconds) { f.Clock = Math.Max(f.Clock, now) + dt; return now + dt; }
            double gap = f.Clock - .04 - now; return Math.Max(now, Math.Min(f.Clock, now + dt + gap * Math.Min(1, dt * 8)));
        }

        /// <summary>每帧最后调用一次：等人、发变化。</summary>
        public void Tick(float dt)
        {
            if (!begun) { waited += dt; begun = !Missing.Any() || waited > TableTiming.WaitSeconds; }
            foreach (var h in hands)
            {
                bool all = sent[h.Key] != h.Value.Revision; sent[h.Key] = h.Value.Revision; friends.TryGetValue(h.Key, out var owner);
                foreach (int g in wire.Here) { bool mine = g == h.Key; if (all || fresh.Contains(g) || (mine && owner != null && owner.Owes)) { w.Clear().Byte(h.Key).Int(mine && owner != null ? owner.Done : 0); h.Value.Write(w, mine); wire.Send(g, TableMsg.Seat, w); } } if (owner != null) owner.Owes = false;
            }
            bool tick = (clockIn -= dt) <= 0; if (tick) clockIn = TableTiming.ClockEvery;
            if (round != null) { object mark = round.Mark; bool news = tick || !mark.Equals(roundMark) || wasWaiting != Waiting || drew.Count > 0 || shuffled; roundMark = mark; wasWaiting = Waiting; foreach (int g in wire.Here) if (news || fresh.Contains(g)) { w.Clear(); round.Write(w, Waiting, drew, shuffled); wire.Send(g, TableMsg.Round, w); } drew.Clear(); shuffled = false; }
            { object mark = sheriff.Mark; bool news = tick || !mark.Equals(sheriffMark); sheriffMark = mark; foreach (int g in wire.Here) if (news || fresh.Contains(g)) { w.Clear(); sheriff.Write(w); wire.Send(g, TableMsg.Sheriff, w); } }
            fresh.Clear(); if ((poseIn -= dt) > 0) return; poseIn = Math.Max(0, poseIn + TableTiming.PoseEvery);
            foreach (int g in wire.Here) { w.Clear().Byte(hands.Count - 1); foreach (int s in hands.Keys) if (s != g) { w.Byte(s); Poses[s].Write(w); } wire.Send(g, TableMsg.Poses, w); }
        }
    }

    /// <summary>
    /// 客人这一头。自己的手马上就动，同时把操作发给房主；房主的回音到了再对一遍。
    /// 别人的手、轮到谁、谁是警长，都照房主说的演。
    /// </summary>
    public sealed class TableGuest
    {
        readonly ITableWire wire; readonly SortedDictionary<int, HandsModel> hands; readonly RoundGame round; readonly SheriffGame sheriff; readonly CardBook book; readonly int me; readonly WireWriter w = new WireWriter();
        readonly List<(int Order, HandOp Op)> waiting = new List<(int, HandOp)>(); int order, told; double poseIn;

        public readonly SeatPose[] Poses = new SeatPose[RoomState.MaxPlayers];
        /// <summary>自己的样子，由画面填，发给房主。</summary>
        public SeatPose Mine;
        /// <summary>收到过房主的第一份牌局了。</summary>
        public bool Synced { get; private set; }
        /// <summary>房主把这一局收了。</summary>
        public event Action Closed;
        /// <summary>还没得到回音的操作有几个，检查用。</summary>
        public int Unanswered => waiting.Count;

        public TableGuest(ITableWire link, IDictionary<int, HandsModel> models, int seat, RoundGame game, SheriffGame law, CardBook cards)
        {
            wire = link; hands = new SortedDictionary<int, HandsModel>(models); me = seat; round = game; sheriff = law; book = cards; foreach (var h in hands) h.Value.Follower = h.Key != me;
            hands[me].Did = op => waiting.Add((++order, op)); if (round != null) round.Ask = (what, arg) => Ask((int)what, arg); sheriff.Ask = (what, arg) => Ask((int)what, arg); wire.Got += Got; wire.Ready();
        }
        public void Dispose() { wire.Got -= Got; hands[me].Did = null; }

        void Ask(int what, int arg) { SendMoves(); wire.Send(0, TableMsg.Ask, w.Clear().Byte(what).Int(arg)); }   // 先把前面的操作发出去，房主看到的先后才对

        void Got(int seat, TableMsg kind, WireReader r)
        {
            switch (kind)
            {
                case 0: Closed?.Invoke(); break;
                case TableMsg.Seat:
                    int s = r.Byte(), done = r.Int(); if (!hands.TryGetValue(s, out var m)) throw new WireException("没有这个座位"); if (s != me) { m.Read(r, book, false); break; }
                    waiting.RemoveAll(x => x.Order <= done); m.Catch(r, book, waiting.Select(x => x.Op)); break;
                case TableMsg.Round: if (round != null) round.Read(r, book); Synced = true; break;
                case TableMsg.Sheriff: sheriff.Read(r, me); break;
                case TableMsg.Forget: { int n = r.Byte(); for (int i = 0; i < n; i++) book.Forget(r.Byte()); break; }
                case TableMsg.Poses: { int n = r.Byte(); for (int i = 0; i < n; i++) { int at = r.Byte(); var p = SeatPose.Read(r); if (at < Poses.Length) Poses[at] = p; } break; }
            }
        }

        void SendMoves()
        {
            while (true) { int from = waiting.FindIndex(x => x.Order > told); if (from < 0) return; int n = Math.Min(200, waiting.Count - from); w.Clear().Byte(n); for (int i = 0; i < n; i++) { w.Int(waiting[from + i].Order); waiting[from + i].Op.Write(w); } told = waiting[from + n - 1].Order; wire.Send(0, TableMsg.Hands, w); }
        }
        /// <summary>每帧最后调用一次。</summary>
        public void Tick(float dt)
        {
            SendMoves(); if ((poseIn -= dt) > 0) return; poseIn = Math.Max(0, poseIn + TableTiming.PoseEvery); Mine.Person = true; Mine.Write(w.Clear().Double(hands[me].Now)); wire.Send(0, TableMsg.Pose, w);
        }
    }
}
