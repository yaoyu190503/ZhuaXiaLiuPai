using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace Paws.Core
{
    /// <summary>
    /// 真的联机房间。开房的那台电脑就是房主，朋友直接连过来，中间没有服务器。
    /// 房间里的事都由房主说了算，客人只是提出来；改完以后房主把整间房发给大家。
    /// 电脑补位开着时，空座位由电脑坐，一个人也能开。
    /// 语音走 UDP（快，丢了就丢了），走不通时改走 TCP。
    /// </summary>
    public sealed class NetRoomService : IRoomService, ITableWire
    {
        // ---- 可调，单位秒 ----
        const double ConnectSeconds = 6, HelloSeconds = 6, PingEvery = 1, SilentSeconds = 25, PokeEvery = .5, KeepPoke = 5, WalkEvery = 1 / 15.0, WalkStill = .5;
        const int PokeTries = 12;
        /// <summary>这么久没有某人的消息，就当他不在大堂里。</summary>
        public const double WalkGone = 4;
        /// <summary>两边的数字不一样就不能一起玩。改了消息格式或规则就加一。</summary>
        public const int Version = 17;
        const int Magic = 0x50415753;
        /// <summary>自动检查时只在这台电脑里连，不惊动防火墙。</summary>
        public static bool OnlyThisPc;

        enum M { Hello = 1, Call, Hold, Move, Profile, AtTable, Bye, Ping, Pong, Voice, Walk, Act, Give, PartyAct, Punch, Solve, Welcome = 32, Refuse, Room, Note, Start, Closed, Kicked, Walks, Twenty, PartyStart, PartyDeal, Punched }

        sealed class Guest { public NetPipe Pipe; public int Id; public bool In, Seated; public double Since, NextPing; public long Token; public EndPoint Udp; }

        readonly Random rng = new Random(); readonly List<Guest> guests = new List<Guest>(); readonly WireWriter w = new WireWriter(); readonly HashSet<int> here = new HashSet<int>(); readonly byte[] small = new byte[2048];
        Socket door, fast; NetPipe host; int port, nextId = 1, myId, pokes; long myToken; bool fastOk; double nextPoke, nextPing;
        // 正在加入
        Socket dialing; IAsyncResult dial; double until; Action<RoomReply> joinDone; string joinName, joinAnimal, joinCode; AnimalLook joinLook; bool greeted; Action later;

        public RoomState Room { get; private set; }
        public bool Busy => joinDone != null || later != null;
        public bool IsOnline => true;
        public bool IsHost => door != null;
        public int Ping => host?.Ping ?? 0;
        /// <summary>语音走的是不是快路，检查用。</summary>
        public bool FastVoice => IsHost ? guests.Any(g => g.In && g.Udp != null) : fastOk;
        /// <summary>房主开的端口，没开是 0。</summary>
        public int Port => IsHost ? port : 0;
        public event Action Changed; public event Action<string> Notice; public event Action<TableSession> Started; public event Action<string> Lost;
        public event Action<int, TableMsg, WireReader> Got; public event Action<int> Arrived, Left; public event Action<byte[], int> Voice;
        public IReadOnlyCollection<int> Here => here;
        public bool Ended { get; private set; }

        // ================= 开房 =================
        public void Create(string name, string animalId, int seatCount, RoomAccess access, Action<RoomReply> done, AnimalLook look = null)
        {
            Leave(); if (!Open()) { done?.Invoke(new RoomReply(RoomError.PortBusy)); return; }
            Room = new RoomState { Access = RoomAccess.Code, SeatCount = Math.Max(RoomState.MinPlayers, Math.Min(RoomState.MaxPlayers, seatCount)) }; FindDoors();
            NewGame(); Room.Players.Add(new SeatPlayer { Seat = 0, Name = name, AnimalId = animalId, Look = AnimalLook.Clean(look), IsLocal = true, IsHost = true }); Changed?.Invoke(); done?.Invoke(RoomReply.Fine);
        }
        bool Open()
        {
            for (int i = 0; i < RoomDoor.Ports; i++)
            {
                Socket a = null, b = null; var at = new IPEndPoint(OnlyThisPc ? IPAddress.Loopback : IPAddress.Any, RoomDoor.BasePort + i);
                try
                {
                    a = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { ExclusiveAddressUse = true, Blocking = false }; a.Bind(at); a.Listen(8);
                    b = Udp(); b.Bind(at); door = a; fast = b; port = at.Port; return true;
                }
                catch (SocketException) { a?.Close(); b?.Close(); }
            }
            return false;
        }
        static Socket Udp()
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false }; try { s.IOControl(-1744830452, new byte[] { 0 }, null); } catch (Exception) { }   // 对方没开口时，Windows 会让下一次接收报错，关掉这个毛病
            return s;
        }
        /// <summary>看看这台电脑现在有哪些网络。候场时换了 Wi-Fi 或刚打开虚拟局域网，再看一次就有了。</summary>
        public void FindDoors()
        {
            if (Room == null || !IsHost) return; Room.Doors.Clear(); Room.Doors.AddRange(OnlyThisPc ? new List<RoomDoor> { new RoomDoor { Address = "127.0.0.1:" + port, Code = RoomDoor.Encode(IPAddress.Loopback, port) } } : RoomDoor.Here(port)); Room.Code = Room.Doors.Count > 0 ? Room.Doors[0].Code : "";
        }

        // ================= 加入 =================
        public void Join(string code, string name, string animalId, Action<RoomReply> done, AnimalLook look = null)
        {
            Leave(); IPAddress ip; int to; string clean = RoomCode.Normalize(code);
            if (!RoomDoor.Parse(code, out ip, out to)) { var bad = RoomCode.Check(clean); if (bad == RoomError.None && !RoomDoor.Decode(clean, out ip, out to)) bad = RoomError.NotFound; if (bad != RoomError.None) { done?.Invoke(new RoomReply(bad)); return; } joinCode = clean; } else joinCode = "";
            joinDone = done; joinName = name; joinAnimal = animalId; joinLook = AnimalLook.Clean(look); greeted = false; until = NetPipe.Clock + ConnectSeconds;
            try { dialing = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp); dial = dialing.BeginConnect(new IPEndPoint(ip, to), null, null); } catch (SocketException) { GiveUp(RoomError.Unreachable); }
        }
        void GiveUp(RoomError why) { var d = joinDone; joinDone = null; DropDial(); CloseHost(); Room = null; d?.Invoke(new RoomReply(why)); }
        void DropDial() { if (dialing != null) { try { dialing.Close(); } catch (Exception) { } dialing = null; } dial = null; }
        public void CancelPending() { if (joinDone != null) GiveUp(RoomError.Cancelled); }

        void Dial()
        {
            if (dialing != null)
            {
                if (!dial.IsCompleted) { if (NetPipe.Clock > until) GiveUp(RoomError.Unreachable); return; }
                var s = dialing; try { s.EndConnect(dial); } catch (Exception e) when (e is SocketException || e is ObjectDisposedException) { GiveUp(RoomError.Unreachable); return; }
                dialing = null; dial = null; host = new NetPipe(s); until = NetPipe.Clock + HelloSeconds; w.Clear().Int(Magic).Short(Version).Int(PartyGames.Stamp).Text(joinName).Text(joinAnimal).Look(joinLook); host.Send((int)M.Hello, w); greeted = true;
            }
            else if (greeted && NetPipe.Clock > until) GiveUp(RoomError.Unreachable);
        }

        // ================= 离开 =================
        public void Leave()
        {
            CancelPending(); bool had = Room != null;
            if (host != null) { host.Send((int)M.Bye); host.Flush(); CloseHost(); }
            foreach (var g in guests) { g.Pipe.Send((int)M.Bye); g.Pipe.Flush(); g.Pipe.Close(); } guests.Clear(); here.Clear(); walks.Clear(); if (door != null) { door.Close(); door = null; } if (fast != null) { fast.Close(); fast = null; }
            Room = null; Ended = false; later = null; Fold(); FoldParty(); if (had) Changed?.Invoke();
        }
        void CloseHost() { host?.Close(); host = null; if (door == null && fast != null) { fast.Close(); fast = null; } fastOk = false; greeted = false; walks.Clear(); }
        /// <summary>客人：和房主断开了。</summary>
        void Gone(string why) { if (joinDone != null) { GiveUp(RoomError.Unreachable); return; } CloseHost(); Fold(); FoldParty(); if (Room == null) return; Room = null; Changed?.Invoke(); Lost?.Invoke(why); }

        // ================= 房间里的操作 =================
        /// <summary>房主直接改；客人先按自己看到的检查一遍，再请房主改。</summary>
        RoomReply Do(Func<RoomState, SeatPlayer, RoomReply> rule, string mine, string theirs, M kind, Action<WireWriter> body, string extra = "")
        {
            if (Room?.Me == null) return new RoomReply(RoomError.NotInRoom);
            if (!IsHost) { var copy = Room.Copy(); var ok = rule(copy, copy.Me); if (!ok.Ok) return ok; w.Clear(); body(w); host?.Send((int)kind, w); if (mine != null) Notice?.Invoke(mine); return ok; }
            return Apply(Room.Me, rule, mine, theirs, extra);
        }
        RoomReply Apply(SeatPlayer who, Func<RoomState, SeatPlayer, RoomReply> rule, string mine, string theirs, string extra = "")
        {
            var r = rule(Room, who); if (!r.Ok) return r; string name = Room.DisplayName(who);
            if (theirs != null) Tell(theirs, who, mine, name, extra); Share(); return r;
        }
        /// <summary>
        /// 跟大家说一句。except 那位看到的是另一句（房主自己）或者不说（客人自己已经说过了）。
        /// 发的是中文原句和要填的名字，各自的电脑翻成自己的语言。
        /// </summary>
        void Tell(string zh, SeatPlayer except = null, string instead = null, params string[] with)
        {
            foreach (var g in guests) if (g.In && (except == null || g.Id != except.Peer)) { w.Clear().Text(zh).Byte(with.Length); foreach (string s in with) w.Text(s); g.Pipe.Send((int)M.Note, w); } bool me = except != null && except.IsLocal; if (!me) Hear(zh, with); else if (instead != null) Notice?.Invoke(instead);
        }
        void Hear(string zh, string[] with) { for (int i = 0; i < with.Length; i++) if (with[i].Length > 1 && with[i][0] == BotMark) with[i] = Lang.F("陪练{0}", with[i].Substring(1)); string s = Lang.Heard(zh, with); if (s != null) Notice?.Invoke(s); }
        void Share()
        {
            foreach (var g in guests) if (g.In) { w.Clear().Text(Room.Game).Text(Room.Place).Byte(Room.Chairs).Bool(Room.Bots).Short(Room.Caller).Byte(Room.SeatCount).Byte((int)Room.Phase).Float(Room.CountdownLeft).Short(g.Id).Byte(Room.Players.Count); foreach (var p in Room.Players) w.Player(p); g.Pipe.Send((int)M.Room, w); }
            Changed?.Invoke();
        }

        const string MovedNote = /*zh*/"{0} 换到了 {1} 号座";
        const string CallNote = /*zh*/"{0} 叫大家坐下", HoldNote = /*zh*/"{0} 请大家等一下";
        public RoomReply Call(string game, string place, int seats, bool bots) => Do((r, me) => r.Call(me, game, place, seats, bots), null, CallNote, M.Call, b => b.Text(game).Text(place).Byte(seats).Bool(bots));
        public RoomReply Hold() => Do((r, me) => r.Hold(me), null, HoldNote, M.Hold, b => { });
        public RoomReply MoveTo(int seat) => Do((r, me) => r.Move(me, seat), Lang.F("你换到了 {0} 号座", seat + 1), MovedNote, M.Move, b => b.Byte(seat), (seat + 1).ToString());
        public RoomReply ChangeProfile(string name, string animalId, AnimalLook look = null) => Do((r, me) => r.ChangeProfile(me, name, animalId, look), null, null, M.Profile, b => b.Text(name).Text(animalId).Look(look ?? Room.Me.Look));
        public RoomReply Kick(int seat)
        {
            if (Room == null) return new RoomReply(RoomError.NotInRoom); var p = Room.At(seat); string name = p != null ? Room.DisplayName(p) : ""; bool counting = Room.Phase == RoomPhase.Countdown; if (p != null && !p.IsLocal) game?.Leave(p.Peer); var r = Room.Kick(Room.Me, seat); if (!r.Ok) return r; Pocket(p);
            var g = guests.FirstOrDefault(x => x.Id == p.Peer); if (g != null) { g.In = false; walks.Remove(g.Id); g.Pipe.Send((int)M.Kicked); g.Pipe.Flush(); g.Pipe.Close(); guests.Remove(g); } Tell(/*zh*/"{0} 被请出去了", null, null, name); Stopped(counting); Share(); return r;
        }
        /// <summary>送筹码。客人先按自己看到的算一遍够不够，再请房主改。</summary>
        public RoomReply Give(int peer, int n)
        {
            if (Room?.Me == null) return new RoomReply(RoomError.NotInRoom); if (IsHost) return Give(Room.Me, peer, n); var copy = Room.Copy(); var ok = copy.Give(copy.Me, peer, n, Twenty.Held(myId)); if (ok.Ok) host?.Send((int)M.Give, w.Clear().Short(peer).Int(n)); return ok;
        }
        RoomReply Give(SeatPlayer from, int peer, int n)
        {
            var r = Room.Give(from, peer, n, game.Table.Held(from.Peer)); if (!r.Ok) return r; Tell(/*zh*/"{0} 送给 {1} {2} 筹码", null, null, Room.DisplayName(from), Room.DisplayName(Room.Players.First(p => p.Peer == peer)), n.ToString()); game.Trim(from.Peer); Share(); Deal21(); return r;
        }
        /// <summary>算题赚筹码。客人先自己算一遍，对了再请房主加。</summary>
        public bool Solve(Sum s, int answer)
        {
            if (Room?.Me == null) return false; if (IsHost) return Solve(Room.Me, s, answer); if (Room.Phase == RoomPhase.InGame || !s.Fine || s.Answer != answer) return false; host?.Send((int)M.Solve, w.Clear().Byte(s.A).Byte(s.B).Bool(s.Minus).Byte(answer)); return true;
        }
        readonly SumPay sums = new SumPay(); bool Solve(SeatPlayer who, Sum s, int answer) { if (!s.Fine || s.Answer != answer || !sums.Take(who.Peer, NetPipe.Clock) || !Room.Earn(who, s, answer)) return false; Share(); return true; }
        /// <summary>打完算筹码：只有房主算，算完马上让大家都看到。</summary>
        RoundBill PayUp(int winner, List<(int Seat, int Cards)> left) { if (Room == null) return null; var b = Room.PayUp(winner, left); Share(); return b; }
        /// <summary>房主收了这一局，大家回大堂。客人自己先回来也行，等房主。</summary>
        public RoomReply ReturnToLobby()
        {
            if (Room == null) return new RoomReply(RoomError.NotInRoom); if (!IsHost || Room.Phase != RoomPhase.InGame) return RoomReply.Fine;
            foreach (var g in guests) { g.Seated = false; if (g.In) g.Pipe.Send((int)M.Closed); } here.Clear(); FoldParty(); Room.ResetForNextRound(); Share(); return RoomReply.Fine;
        }

        // ================= 开局 =================
        void Begin()
        {
            if (Room.Game == GameCatalog.Blackjack) { Room.StopCountdown(); game.SeatAll(Room.Players.Select(p => p.Peer)); Share(); return; } game.Close(); Deal21();   // 二十一点就在大堂里打：把大家请到吧凳上就行
            Room.CountdownLeft = 0; Room.Phase = RoomPhase.InGame; here.Clear(); foreach (var g in guests) g.Seated = false; var s = Room.ToSession(TableDeal.Below(int.MaxValue - 1) + 1, rng); if (s.Game != "") { Begin(PartyGames.Find(s.Game), s); return; } s.Settle = PayUp; Share();
            if (Room.Players.Count == 1) { Started?.Invoke(s); return; }   // 只有房主自己：和电脑玩，走不联机的那条路，不用等谁
            s.Deal = TableDeal.Shuffle(s.SeatCount); s.Wire = this; int looks = rng.Next(1, int.MaxValue);
            foreach (var g in guests)
            {
                if (!g.In) continue; int seat = s.Players.First(p => !p.Bot && p.Peer == g.Id).Seat; w.Clear().Byte(s.SeatCount).Byte(seat).Int(looks).Bool(s.PassBadge).Byte(s.FineCards).Text(s.Place); foreach (var p in s.Players) w.Player(p); s.Deal.Write(w, seat); g.Pipe.Send((int)M.Start, w);   // 真正的种子不发，发的是另一个只管好看的数
            }
            Flush(); Started?.Invoke(s);
        }
        void Begin(WireReader r)
        {
            var s = new TableSession { SeatCount = r.Byte(), LocalSeat = r.Byte(), Seed = r.Int(), PassBadge = r.Bool(), FineCards = r.Byte(), Place = PlaceCatalog.Settle(r.Text(), 0), FullRound = true, Wire = this }; if (s.SeatCount < RoomState.MinPlayers || s.SeatCount > RoomState.MaxPlayers || s.LocalSeat >= s.SeatCount) throw new WireException("人数不对");
            for (int i = 0; i < s.SeatCount; i++) { var p = r.Player(); p.IsLocal = p.Seat == s.LocalSeat; s.Players.Add(p); } s.Deal = TableDeal.Read(r, s.LocalSeat); if (s.Players.Select(p => p.Seat).Distinct().Count() != s.SeatCount || s.Players.Any(p => !s.Deal.Hands.ContainsKey(p.Seat))) throw new WireException("座位不对");
            NameBots(s); Ended = false; Started?.Invoke(s);
        }

        // ================= 牌桌上的消息 =================
        SeatPlayer PlayerOf(Guest g) => Room?.Players.FirstOrDefault(p => p.Peer == g.Id && !p.IsLocal);
        Guest At(int seat) { var p = Room?.At(seat); return p == null || p.IsLocal ? null : guests.FirstOrDefault(g => g.Id == p.Peer); }
        public void Send(int seat, TableMsg kind, WireWriter body) { if (IsHost) At(seat)?.Pipe.Send((int)kind, body); else host?.Send((int)kind, body); }
        public void Ready() { host?.Send((int)M.AtTable); host?.Flush(); }
        public void Flush() { host?.Flush(); foreach (var g in guests) g.Pipe.Flush(); }

        // ================= 大堂里走动 =================
        // 各人把自己的位置告诉房主，房主攒在一起发给大家。丢一两次没关系，下一次马上就来
        sealed class Steps { public WalkSpot At, Sent; public double Time; }   // Sent 是上次发出去的。动没动要跟它比：跟上一帧比的话，画面越流畅每帧挪得越少，慢慢动就一直不发
        readonly Dictionary<int, Steps> walks = new Dictionary<int, Steps>(); double nextWalk, nextStill; bool moved;
        public void Walk(WalkSpot me) { if (Room?.Me != null) Put(IsHost ? 0 : myId, me); }
        void Put(int peer, WalkSpot at) { if (!walks.TryGetValue(peer, out var s)) { s = walks[peer] = new Steps(); moved = true; } else if (!s.Sent.Same(at) || NetPipe.Clock - s.Time > WalkGone) moved = true; s.At = at; s.Time = NetPipe.Clock; }
        public bool Where(int peer, out WalkSpot at, out double time) { bool ok = walks.TryGetValue(peer, out var s) && NetPipe.Clock - s.Time < WalkGone; at = ok ? s.At : default; time = ok ? s.Time : 0; return ok; }
        void SendWalks()
        {
            double now = NetPipe.Clock; if (Room == null || walks.Count == 0 || now < nextWalk || !moved && now < nextStill) return; nextWalk = now + WalkEvery; nextStill = now + WalkStill; moved = false; foreach (var k in walks.Values) k.Sent = k.At;
            if (!IsHost) { if (walks.TryGetValue(myId, out var mine) && now - mine.Time < WalkStill) host?.Send((int)M.Walk, w.Clear().Spot(mine.At)); return; }
            var all = walks.Where(k => now - k.Value.Time < WalkGone).ToList(); foreach (var g in guests) if (g.In && all.Any(k => k.Key != g.Id)) { w.Clear().Byte(all.Count(k => k.Key != g.Id)); foreach (var k in all) if (k.Key != g.Id) w.Short(k.Key).Spot(k.Value.At); g.Pipe.Send((int)M.Walks, w); }
        }

        // ================= 二十一点 =================
        // 规则只在房主这里算。桌面一有变化就整份发给每位客人；扣着的牌只说有一张，不说是几
        TwentyOne game; TwentyTable shown = new TwentyTable(); int sent; readonly Dictionary<string, (int Chips, int Debt)> pockets = new Dictionary<string, (int, int)>();
        public TwentyTable Twenty => game != null ? game.Table : shown; public event Action Dealt;
        void NewGame() { game = new TwentyOne(id => Room?.Players.FirstOrDefault(p => p.Peer == id)); game.Said += (zh, name) => Tell(zh, null, null, name); sent = 0; pockets.Clear(); }
        void Fold() { bool had = Twenty.Phase != TwentyPhase.Idle; game = null; shown = new TwentyTable(); if (had) Dealt?.Invoke(); }
        /// <summary>记住这个人还剩多少筹码，今晚再回来接着用。</summary>
        void Pocket(SeatPlayer p) => pockets[p.Name] = (p.Chips, p.Debt);
        public void Play(TwentyAct act, int n = 0) { if (Room?.Me == null) return; if (IsHost) { game.Do(Room.Me.Peer, act, n); Deal21(); } else host?.Send((int)M.Act, w.Clear().Byte((int)act).Int(n)); }
        void Deal21() { if (game == null || sent == game.Changes) return; sent = game.Changes; foreach (var g in guests) if (g.In) Deal21(g); Dealt?.Invoke(); }
        void Deal21(Guest g) { w.Clear(); game.Table.Write(w, Room.Players); g.Pipe.Send((int)M.Twenty, w); }

        // ================= 接进来的小游戏 =================
        // 裁判只在房主这里。桌面一有变化就给每位客人各写一份，只写他该看见的；房主自己看的也是这样写出来再读回来的
        PartyHost party; PartyRules rules; int dealt; List<SeatPlayer> table = new List<SeatPlayer>();
        public PartyState Party { get; private set; } public event Action PartyMoved; public PartyHost PartyHost => party;
        public bool PartyOpen => rules != null;
        public void PartyReady() { if (party == null) { if (rules != null) Ready(); } else { party.Arrive(0); DealParty(); } }
        public void PlayParty(int act, int n = 0) { if (party != null) { party.Do(0, act, n); DealParty(); } else if (rules != null) host?.Send((int)M.PartyAct, w.Clear().Int(act).Int(n)); }
        public void CloseParty() { if (party != null) { party.Close(); DealParty(); } }
        void FoldParty() { scuffle.Clear(); party = null; rules = null; if (Party == null) return; Party = null; PartyMoved?.Invoke(); }
        void DealParty()
        {
            if (party == null || dealt == party.Changes) return; dealt = party.Changes; foreach (var g in guests) if (g.In) { party.Write(w, g.Id); g.Pipe.Send((int)M.PartyDeal, w); } Party = party.See(0); PartyMoved?.Invoke();
        }
        void Begin(PartyRules game, TableSession s)
        {
            rules = game; table = s.Players; if (Room.Players.Count > 1) s.Wire = this; Share(); int looks = rng.Next(1, int.MaxValue);
            foreach (var g in guests) if (g.In) { w.Clear().Text(s.Game).Byte(s.SeatCount).Byte(s.Players.First(p => !p.Bot && p.Peer == g.Id).Seat).Int(looks).Text(s.Place); foreach (var p in s.Players) w.Player(p); g.Pipe.Send((int)M.PartyStart, w); }
            party = new PartyHost(game, s.Players, id => Room?.Players.FirstOrDefault(p => p.Peer == id)); party.Said += SayParty; dealt = -1; DealParty(); Flush(); Started?.Invoke(s);
        }
        /// <summary>陪练的名字每台电脑用自己的语言写，所以只传是第几个。</summary>
        const char BotMark = '\u0001';
        void SayParty(string zh, string name) { name = name ?? ""; int n = 0; foreach (var p in table.OrderBy(p => p.Seat)) if (p.Bot) { n++; if (p.Name == name) { name = BotMark + n.ToString(); break; } } Tell(zh, null, null, name); }
        void BeginParty(WireReader r)
        {
            rules = PartyGames.Find(r.Text()); if (rules == null) throw new WireException("没有这个小游戏"); var s = new TableSession { Game = rules.Id, SeatCount = r.Byte(), LocalSeat = r.Byte(), Seed = r.Int(), Place = PlaceCatalog.Settle(r.Text(), 0), FullRound = true, Wire = this }; if (s.SeatCount < 1 || s.SeatCount > RoomState.MaxPlayers || s.LocalSeat >= s.SeatCount) throw new WireException("人数不对");
            for (int i = 0; i < s.SeatCount; i++) { var p = r.Player(); p.IsLocal = p.Seat == s.LocalSeat; s.Players.Add(p); } if (s.Players.Select(p => p.Seat).Distinct().Count() != s.SeatCount || s.Players.Any(p => p.Seat >= s.SeatCount)) throw new WireException("座位不对"); NameBots(s); Ended = false; Started?.Invoke(s);
        }
        /// <summary>陪练的名字用自己这边的语言。</summary>
        static void NameBots(TableSession s) { int n = 0; foreach (var p in s.Players.OrderBy(p => p.Seat)) if (p.Bot) p.Name = Lang.F("陪练{0}", ++n); }

        // ================= 互相揍人 =================
        readonly Scuffle scuffle = new Scuffle(); public event Action<int, int> Punched;
        public void Punch(int peer) { if (Room?.Me == null) return; if (IsHost) Strike(Room.Me.Peer, peer); else host?.Send((int)M.Punch, w.Clear().Short(peer)); }
        /// <summary>房主把关：两个人都得在，《爪下留牌》牌桌上有自己的一套。准了就告诉别的人，出拳的那位自己已经在演了。</summary>
        void Strike(int from, int to)
        {
            if (Room.Phase == RoomPhase.InGame && party == null) return; var bot = party != null ? table.FirstOrDefault(p => p.Bot && p.Peer == to) : null; if (bot == null && Room.Players.All(p => p.Peer != to)) return; if (scuffle.Throw(from, to, bot != null, NetPipe.Clock)) Struck(from, to);
        }
        void Struck(int from, int to) { foreach (var g in guests) if (g.In && g.Id != from) g.Pipe.Send((int)M.Punched, w.Clear().Short(from).Short(to)); if (from != Room.Me.Peer) Punched?.Invoke(from, to); }

        // ================= 语音 =================
        public void SendVoice(byte[] packet, int length) { if (IsHost) Spread(packet, length, null); else if (host != null) { if (!(fastOk && Shoot(packet, length, null, myToken))) host.Send((int)M.Voice, w.Clear().Bytes(packet, 0, length)); } }
        void Spread(byte[] packet, int length, Guest except) { foreach (var g in guests) if (g.In && Listens(g) && g != except && !(g.Udp != null && Shoot(packet, length, g.Udp, g.Token))) g.Pipe.Send((int)M.Voice, w.Clear().Bytes(packet, 0, length)); }
        /// <summary>坐在桌边的，和在大堂里的，都听得到说话。正在进牌桌的那几秒先不发。</summary>
        bool Listens(Guest g) => g.Seated || Room != null && Room.Phase != RoomPhase.InGame;
        void Heard(Guest from, byte[] packet, int length)
        {
            if (length != VoiceCodec.Size) return; if (from != null) { var p = PlayerOf(from); if (p == null || !Listens(from)) return; packet[1] = (byte)p.Seat; Spread(packet, length, from); }   // 座位由房主填，冒充不了别人
            Voice?.Invoke(packet, length);
        }
        // UDP 的一包：暗号（8 字节）、1 是打招呼 2 是说话、内容
        bool Shoot(byte[] body, int length, EndPoint to, long token)
        {
            if (fast == null) return false; var b = new byte[length + 9]; for (int i = 0; i < 8; i++) b[i] = (byte)(token >> i * 8); b[8] = (byte)(body == null ? 1 : 2); if (body != null) Array.Copy(body, 0, b, 9, length);
            try { if (to != null) fast.SendTo(b, to); else fast.Send(b); return true; } catch (Exception e) when (e is SocketException || e is ObjectDisposedException) { return false; }
        }
        void PollFast()
        {
            for (int k = 0; k < 400 && fast != null; k++)
            {
                int n; EndPoint from = new IPEndPoint(IPAddress.Any, 0); try { if (fast.Available == 0) return; n = IsHost ? fast.ReceiveFrom(small, ref from) : fast.Receive(small); } catch (SocketException) { continue; } catch (ObjectDisposedException) { return; }
                if (n < 9) continue; long token = 0; for (int i = 0; i < 8; i++) token |= (long)small[i] << i * 8; var body = new byte[n - 9]; Array.Copy(small, 9, body, 0, n - 9);
                if (IsHost) { var g = guests.FirstOrDefault(x => x.In && x.Token == token); if (g == null) continue; g.Udp = from; if (small[8] == 1) Shoot(null, 0, from, token); else Heard(g, body, body.Length); }
                else if (token == myToken) { if (small[8] == 1) fastOk = true; else Heard(null, body, body.Length); }
            }
        }
        void Poke()
        {
            if (IsHost || host == null || fast == null || Room == null || NetPipe.Clock < nextPoke) return; if (!fastOk && pokes >= PokeTries) return; pokes++; nextPoke = NetPipe.Clock + (fastOk ? KeepPoke : PokeEvery); Shoot(null, 0, null, myToken);
        }

        // ================= 每一帧 =================
        public void Tick(float dt)
        {
            if (joinDone != null) Dial();
            if (door != null) { Welcome(); for (int i = guests.Count - 1; i >= 0; i--) if (i < guests.Count) Serve(guests[i]); }
            if (host != null) { var h = host; h.Poll(FromHost); if (host == h) { if (h.Dead) Gone(Lang.T("和房主断开了")); else { if (NetPipe.Clock - h.Heard > SilentSeconds) Gone(Lang.T("房主那边很久没有回音")); else Beat(h, ref nextPing); } } }
            PollFast(); Poke();
            if (Room != null && Room.Phase == RoomPhase.Countdown && (Room.CountdownLeft -= dt) <= 0) { if (IsHost) Begin(); else Room.CountdownLeft = 0; }
            if (Room != null && Room.Phase != RoomPhase.InGame) { if (IsHost) { game.Tick(dt); Deal21(); } else if (shown.Left > 0) shown.Left = Math.Max(0, shown.Left - dt); }
            if (IsHost && Room != null) while (scuffle.Due(NetPipe.Clock, out int hits, out int gets)) if (party != null && Room.Players.Any(p => p.Peer == gets)) Struck(hits, gets);
            Party?.Pass(dt); if (party != null) { party.Tick(dt); DealParty(); if (party.Finished) ReturnToLobby(); }
            SendWalks(); Flush();
        }
        void Beat(NetPipe p, ref double next) { if (NetPipe.Clock < next) return; next = NetPipe.Clock + PingEvery; p.Send((int)M.Ping, w.Clear().Int((int)(NetPipe.Clock * 1000))); }

        void Welcome()
        {
            while (door != null) { Socket s; try { s = door.Accept(); } catch (SocketException) { break; } catch (ObjectDisposedException) { break; } if (guests.Count >= 16) { s.Close(); continue; } guests.Add(new Guest { Pipe = new NetPipe(s), Id = nextId++, Since = NetPipe.Clock }); }
        }
        void Serve(Guest g)
        {
            g.Pipe.Poll((k, r) => FromGuest(g, k, r)); if (!guests.Contains(g)) return;
            bool silent = NetPipe.Clock - g.Pipe.Heard > SilentSeconds || (!g.In && NetPipe.Clock - g.Since > HelloSeconds); if (g.Pipe.Dead || silent) { Drop(g, silent); return; }
            if (g.In) Beat(g.Pipe, ref g.NextPing);
        }
        void Drop(Guest g, bool silent)
        {
            guests.Remove(g); g.Pipe.Close(); var p = PlayerOf(g); if (!g.In || p == null || Room == null) return; string name = Room.DisplayName(p); int seat = p.Seat; bool playing = Room.Phase == RoomPhase.InGame, counting = Room.Phase == RoomPhase.Countdown;
            game.Leave(p.Peer); bool cards = playing && party == null; party?.Leave(p.Peer); Pocket(p); Room.Remove(p); here.Remove(seat); walks.Remove(g.Id); DealParty(); Tell(silent ? cards ? /*zh*/"{0} 很久没有回音，先离开了，电脑接着打" : /*zh*/"{0} 很久没有回音，先离开了" : cards ? /*zh*/"{0} 离开了，电脑接着打" : /*zh*/"{0} 离开了", null, null, name); if (playing) Left?.Invoke(seat); Stopped(counting); Share();
        }

        /// <summary>有人进来或走了，正在数的就得重新叫。</summary>
        void Stopped(bool counting) { if (counting && Room.Phase == RoomPhase.Lobby) Tell(/*zh*/"倒计时停了"); }
        void Refuse(Guest g, RoomError why) { g.Pipe.Send((int)M.Refuse, w.Clear().Byte((int)why)); g.Pipe.Flush(); g.Pipe.Close(); guests.Remove(g); }

        void FromGuest(Guest g, int kind, WireReader r)
        {
            if (!g.In)
            {
                if (kind != (int)M.Hello || r.Int() != Magic) throw new WireException("不是我们的游戏"); if (r.Short() != Version || r.Int() != PartyGames.Stamp) { Refuse(g, RoomError.VersionMismatch); return; } string name = r.Name(), animal = r.Animal(); var look = r.Look();
                if (Room == null || Room.Phase == RoomPhase.InGame) { Refuse(g, RoomError.AlreadyStarted); return; } int seat = Room.FirstEmptySeat(); if (seat < 0) { Refuse(g, RoomError.Full); return; }
                g.In = true; g.Token = (long)TableDeal.Below(int.MaxValue) << 32 | (uint)TableDeal.Below(int.MaxValue); g.Pipe.Send((int)M.Welcome, w.Clear().Short(g.Id).Long(g.Token)); var p = new SeatPlayer { Seat = seat, Name = name, AnimalId = animal, Look = look, Peer = g.Id }; if (pockets.TryGetValue(name, out var left) && Room.Players.All(x => x.Name != name)) { pockets.Remove(name); p.Chips = left.Chips; p.Debt = left.Debt; } bool counting = Room.Phase == RoomPhase.Countdown; Room.Players.Add(p); Room.StopCountdown(); Tell(/*zh*/"{0} 进来了", p, null, Room.DisplayName(p)); Stopped(counting); Share(); Deal21(g); return;
            }
            var who = PlayerOf(g); if (who == null) return;
            if (kind >= (int)TableMsg.Hands) { if (g.Seated && kind <= (int)TableMsg.Pose) Got?.Invoke(who.Seat, (TableMsg)kind, r); return; }
            switch ((M)kind)
            {
                case M.Call: string game = r.Text(), place = r.Text(); int chairs = r.Byte(); bool bots = r.Bool(); Apply(who, (x, p) => x.Call(p, game, place, chairs, bots), null, CallNote); break;
                case M.Hold: Apply(who, (x, p) => x.Hold(p), null, HoldNote); break;
                case M.Walk: Put(g.Id, r.Spot()); break;
                case M.Act: var act = (TwentyAct)r.Pick((int)TwentyAct.NoInsure); int much = r.Int(); if (Room.Phase != RoomPhase.InGame) { this.game.Do(who.Peer, act, much); Deal21(); } break;
                case M.PartyAct: int does = r.Int(), some = r.Int(); if (party != null) { party.Do(g.Id, does, some); DealParty(); } break;
                case M.Give: int peer = r.Short(); int many = r.Int(); Give(who, peer, many); break;
                case M.Solve: var sum = new Sum(r.Byte(), r.Byte(), r.Bool()); Solve(who, sum, r.Byte()); break;
                case M.Punch: Strike(who.Peer, r.Short()); break;
                case M.Move: int seat = r.Byte(); Apply(who, (x, p) => x.Move(p, seat), null, MovedNote, (seat + 1).ToString()); break;
                case M.Profile: string name = r.Name(), animal = r.Animal(); var look = r.Look(); Apply(who, (x, p) => x.ChangeProfile(p, name, animal, look), null, null); break;
                case M.AtTable: if (Room.Phase == RoomPhase.InGame && !g.Seated) { g.Seated = true; here.Add(who.Seat); Arrived?.Invoke(who.Seat); if (party != null) { party.Arrive(g.Id); DealParty(); } } break;
                case M.Bye: Drop(g, false); break;
                case M.Ping: g.Pipe.Send((int)M.Pong, w.Clear().Int(r.Int())); break;
                case M.Pong: g.Pipe.Measured(r.Int() / 1000.0); break;
                case M.Voice: var b = r.Bytes(r.Left); Heard(g, b, b.Length); break;
                default: throw new WireException("不认识的消息 " + kind);
            }
        }

        void FromHost(int kind, WireReader r)
        {
            if (Room == null && joinDone == null) return;
            if (kind >= (int)TableMsg.Seat) { if (Room != null && !Ended) Got?.Invoke(-1, (TableMsg)kind, r); return; }
            switch ((M)kind)
            {
                case M.Refuse: GiveUp((RoomError)r.Pick((int)RoomError.Last)); break;
                case M.Welcome: myId = r.Short(); myToken = r.Long(); fastOk = false; pokes = 0; nextPoke = 0; try { fast = Udp(); fast.Connect(host.Socket.RemoteEndPoint); } catch (SocketException) { fast = null; } break;
                case M.Room:
                    var s = new RoomState { Game = GameCatalog.Find(r.Text()).Id, Place = PlaceCatalog.Clean(r.Text()), Chairs = r.Byte(), Bots = r.Bool(), Caller = r.Short(), Code = joinCode, SeatCount = r.Byte(), Phase = (RoomPhase)r.Pick(2), CountdownLeft = r.Float() }; int me = r.Short(), n = r.Byte(); for (int i = 0; i < n; i++) { var p = r.Player(); p.IsLocal = p.Peer == me && !p.IsHost; s.Players.Add(p); } if (s.Me == null) throw new WireException("房间里没有我");
                    Room = s; if (joinDone != null) { var d = joinDone; joinDone = null; Changed?.Invoke(); d(RoomReply.Fine); } else Changed?.Invoke(); break;
                case M.Note: string zh = r.Text(); var with = new string[r.Pick(4)]; for (int i = 0; i < with.Length; i++) with[i] = r.Text(); Hear(zh, with); break;
                case M.Start: Begin(r); break;
                case M.PartyStart: BeginParty(r); break;
                case M.PartyDeal: if (rules == null) break; Party = PartyState.Read(r, rules); if (Party.Unread != null) PartyHost.Log("小游戏 " + rules.Id + "：房主发来的桌面读不出来：" + Party.Unread); foreach (var u in Party.Purses) { var p = Room?.Players.FirstOrDefault(x => x.Peer == u.Peer); if (p != null) p.Chips = u.Chips; } PartyMoved?.Invoke(); break;
                case M.Closed: Ended = true; FoldParty(); Got?.Invoke(-1, 0, null); break;
                case M.Kicked: CloseHost(); Fold(); FoldParty(); Room = null; Changed?.Invoke(); Lost?.Invoke(Lang.T("房主把你请出去了")); break;
                case M.Bye: Gone(Lang.T("房主走了，这桌散了")); break;
                case M.Ping: host.Send((int)M.Pong, w.Clear().Int(r.Int())); break;
                case M.Pong: host.Measured(r.Int() / 1000.0); break;
                case M.Voice: var b = r.Bytes(r.Left); Heard(null, b, b.Length); break;
                case M.Twenty: shown = TwentyTable.Read(r, (id, chips, debt) => { var p = Room?.Players.FirstOrDefault(x => x.Peer == id); if (p != null) { p.Chips = chips; p.Debt = debt; } }); Dealt?.Invoke(); break;
                case M.Punched: int puncher = r.Short(); Punched?.Invoke(puncher, r.Short()); break;
                case M.Walks: for (int i = r.Byte(); i > 0; i--) { int peer = r.Short(); var at = r.Spot(); if (peer != myId) Put(peer, at); } break;
            }
        }
    }
}
