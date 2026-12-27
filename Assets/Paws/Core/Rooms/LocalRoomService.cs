using System;
using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>本机假房间：虚拟玩家陆续进来，在大堂里站着。不联网，自动检查和截图用。</summary>
    public sealed class LocalRoomService : IRoomService
    {
        // ---- 可调的数值，单位秒 ----
        const float CreateDelay = 0.35f, JoinDelay = 0.9f;                 // 假装在等回音
        const float FirstArrival = 0.8f, FastGap = 1.3f, SlowGap = 4.0f;   // 前 4 人来得快，后面来得慢
        const float RefillGap = 6.0f;                                      // 有人被请走后，多久来新的
        const float HostCallsAfter = 4f;                                   // 房主是虚拟玩家时，人够了多久他来叫大家坐下

        /// <summary>演示用的固定房间码，列在加入页上。</summary>
        public static (string Code, string What)[] DemoCodes => new[]
        {
            ("PAWS22", Lang.T("可以加入")), ("FULL66", Lang.T("已经坐满")), ("BUSY44", Lang.T("正在对局")), ("MATE55", Lang.T("仅限邀请")), ("NULL99", Lang.T("不存在")), ("PAW", Lang.T("太短")), ("PAWS2!", Lang.T("格式不对"))
        };

        static readonly string[] Friends = { "阿珍", "老周", "小满", "柚子", "林十七", "阿凯", "豆豆", "Momo", "大胖", "南瓜粥", "晚风", "小雨", "Kiki", "三土", "阿黎" };

        readonly Random rng; readonly List<string> gone = new List<string>();
        float arrivalIn, hostCallsIn = HostCallsAfter, pendingIn; int peers; double clock; WalkSpot mine; bool walking; Action pending; Action<RoomReply> pendingDone; int fillTo;

        public LocalRoomService(int seed = 0) { rng = seed == 0 ? new Random() : new Random(seed); }

        public RoomState Room { get; private set; }
        public bool Busy => pending != null;
        public bool IsOnline => false; public int Ping => 0;
        public event Action Changed; public event Action<string> Notice; public event Action<TableSession> Started; public event Action<string> Lost { add { } remove { } }
        public void FindDoors() { }

        // ---- 建房、加入、离开 ----
        public void Create(string name, string animalId, int seatCount, RoomAccess access, Action<RoomReply> done, AnimalLook look = null)
        {
            Wait(CreateDelay, done, () =>
            {
                Room = new RoomState { Code = RoomCode.New(rng), Access = access, SeatCount = Math.Max(RoomState.MinPlayers, Math.Min(RoomState.MaxPlayers, seatCount)) };
                Room.Players.Add(new SeatPlayer { Seat = 0, Name = name, AnimalId = animalId, Look = AnimalLook.Clean(look), IsLocal = true, IsHost = true });
                fillTo = Room.SeatCount; arrivalIn = FirstArrival; return RoomError.None;
            });
        }

        public void Join(string code, string name, string animalId, Action<RoomReply> done, AnimalLook look = null)
        {
            code = RoomCode.Normalize(code); var bad = RoomCode.Check(code);
            if (bad != RoomError.None) { done?.Invoke(new RoomReply(bad)); return; }
            Wait(JoinDelay, done, () =>
            {
                switch (code)
                {
                    case "PAWS22": break;
                    case "FULL66": return RoomError.Full;
                    case "BUSY44": return RoomError.AlreadyStarted;
                    case "MATE55": return RoomError.InviteOnly;
                    default: return RoomError.NotFound;
                }
                Room = new RoomState { Code = code, Access = RoomAccess.Code, SeatCount = 6 };
                for (int i = 0; i < 3; i++) AddFriend(i, i == 0);
                Room.Players.Add(new SeatPlayer { Seat = Room.FirstEmptySeat(), Name = name, AnimalId = animalId, Look = AnimalLook.Clean(look), IsLocal = true, Peer = ++peers });
                fillTo = 5; arrivalIn = SlowGap; return RoomError.None;
            });
        }

        void Wait(float delay, Action<RoomReply> done, Func<RoomError> work)
        {
            Leave(); pendingIn = delay; pendingDone = done;
            pending = () => { var e = work(); pending = null; pendingDone = null; Changed?.Invoke(); done?.Invoke(new RoomReply(e)); };
        }

        public void CancelPending()
        {
            if (pending == null) return; var d = pendingDone; pending = null; pendingDone = null; d?.Invoke(new RoomReply(RoomError.Cancelled));
        }

        public void Leave()
        {
            CancelPending(); gone.Clear(); walking = false; peers = 0; Fold(); hostCallsIn = HostCallsAfter; if (game != null) { game.Close(); Show(); } if (Room == null) return; Room = null; Changed?.Invoke();
        }

        // ---- 房间里的操作 ----
        RoomReply Do(Func<RoomState, RoomReply> f, string notice = null)
        {
            if (Room == null) return new RoomReply(RoomError.NotInRoom);
            bool counting = Room.Phase == RoomPhase.Countdown; var r = f(Room);
            if (r.Ok) { if (notice != null) Notice?.Invoke(notice); if (counting && Room.Phase == RoomPhase.Lobby) Notice?.Invoke(Lang.T("倒计时停了")); Changed?.Invoke(); }
            return r;
        }

        public RoomReply Call(string game, string place, int seats, bool bots) => Do(r => r.Call(r.Me, game, place, seats, bots));
        public RoomReply Hold() => Do(r => r.Hold(r.Me));
        public RoomReply MoveTo(int seat) => Do(r => r.Move(r.Me, seat), Lang.F("你换到了 {0} 号座", seat + 1));
        public RoomReply ChangeProfile(string name, string animalId, AnimalLook look = null) => Do(r => r.ChangeProfile(r.Me, name, animalId, look));
        public RoomReply ReturnToLobby() => Do(r => { Fold(); r.ResetForNextRound(); arrivalIn = SlowGap; hostCallsIn = HostCallsAfter; return RoomReply.Fine; });

        public RoomReply Kick(int seat)
        {
            var p = Room?.At(seat); string name = p != null ? Room.DisplayName(p) : "";
            return Do(r => { var a = r.Kick(r.Me, seat); if (a.Ok) { Game.Leave(p.Peer); gone.Add(p.Name); arrivalIn = RefillGap; } return a; }, Lang.F("{0} 被请出去了", name));
        }

        public RoomReply Give(int peer, int n)
        {
            var to = Room?.Players.FirstOrDefault(p => p.Peer == peer); if (Room == null) return new RoomReply(RoomError.NotInRoom);
            var a = Do(r => r.Give(r.Me, peer, n, Game.Table.Held(r.Me.Peer)), Lang.F(/*zh*/"{0} 送给 {1} {2} 筹码", Room.DisplayName(Room.Me), to != null ? Room.DisplayName(to) : "", n)); if (a.Ok) { Game.Trim(Room.Me.Peer); Show(); } return a;
        }

        public bool Solve(Sum s, int answer) { if (Room == null || !Room.Earn(Room.Me, s, answer)) return false; Changed?.Invoke(); return true; }
        // ---- 揍人：虚拟玩家和电脑都会还手 ----
        readonly Scuffle scuffle = new Scuffle(new Random(5)); public event Action<int, int> Punched;
        public void Punch(int peer) { if (Room?.Me != null) scuffle.Throw(Room.Me.Peer, peer, true, clock); }
        void Return() { while (scuffle.Due(clock, out int from, out int to)) if (Room != null) Punched?.Invoke(from, to); }

        // ---- 大堂里走动：自己走到哪记到哪；虚拟玩家绕着自己的小圈子慢慢踱步 ----
        public void Walk(WalkSpot me) { mine = me; walking = true; }
        public bool Where(int peer, out WalkSpot at, out double time)
        {
            time = clock; at = mine; var p = Room?.Players.FirstOrDefault(x => x.Peer == peer); if (p == null) return false; if (p.IsLocal) return walking; int stool = Game.Table.ChairOf(peer); if (stool >= 0) { double g = (166 - 152 * stool / 5.0) * Math.PI / 180; at = new WalkSpot(0, 0, WalkSpot.Turn((float)(90 + Math.Atan2(-1.42 * Math.Cos(g), .14 - 1.2 * Math.Sin(g)) * 180 / Math.PI + 16 * Math.Sin(clock * .7 + peer))), 12, stool + 1); return true; } double a = clock * .9 + peer * 2; var c = Stroll[peer % Stroll.Length];
            at = new WalkSpot(c.X + (float)Math.Cos(a) * .55f, c.Z + (float)Math.Sin(a) * .55f, WalkSpot.Turn((float)(-a * 180 / Math.PI)), 0); return true;
        }
        static readonly WalkSpot[] Stroll = { new WalkSpot(4.6f, -2.8f, 0), new WalkSpot(-.6f, -1.9f, 0), new WalkSpot(3.6f, -.6f, 0), new WalkSpot(-1.4f, 2.6f, 0), new WalkSpot(2.6f, 2.0f, 0), new WalkSpot(.2f, 3.8f, 0) };

        // ---- 二十一点。虚拟玩家坐下以后自己会打：不到 15 点就要牌 ----
        TwentyOne game; int seen; float thinks; TwentyOne Game { get { if (game != null) return game; game = new TwentyOne(id => Room?.Players.FirstOrDefault(p => p.Peer == id), n => rng.Next(n)); game.Said += (zh, name) => Notice?.Invoke(Lang.F(zh, name)); return game; } }
        public TwentyTable Twenty => Game.Table; public event Action Dealt;
        public void Play(TwentyAct act, int n = 0) { if (Room?.Me != null) { Game.Do(Room.Me.Peer, act, n); Show(); } }
        /// <summary>截图和测试用：让某个虚拟玩家坐下。</summary>
        public void SeatFriend(int peer, int chair) { Game.Sit(peer, chair); Show(); }
        void Show() { if (seen == Game.Changes) return; seen = Game.Changes; Dealt?.Invoke(); }
        void Friends21(float dt)
        {
            if ((thinks -= dt) > 0) return; thinks = .7f; var t = Game.Table; foreach (var s in t.Seats)
            {
                if (s.Empty || s.Gone || s.Peer == Room.Me?.Peer) continue; if (t.Phase == TwentyPhase.Insurance && !s.Asked) Game.Do(s.Peer, TwentyAct.NoInsure); else if (t.Phase != TwentyPhase.Turns && !s.Ready) Game.Do(s.Peer, TwentyAct.Ready); else if (t.Phase == TwentyPhase.Turns && t.Now != null && t.Seats[t.Turn] == s && !t.Busy) Game.Do(s.Peer, t.Now.Total < 15 ? TwentyAct.Hit : TwentyAct.Stand);
            }
        }

        // ---- 接进来的小游戏：虚拟玩家和补位的电脑一样，由规则里的 Think 替他们想 ----
        PartyHost party; int dealt = -1; public PartyState Party { get; private set; } public event Action PartyMoved; public PartyHost PartyHost => party;
        public bool PartyOpen => party != null;
        public void PartyReady() { if (party != null && Room?.Me != null) { party.Arrive(Room.Me.Peer); Deal(); } }
        public void PlayParty(int act, int n = 0) { if (party != null && Room?.Me != null) { party.Do(Room.Me.Peer, act, n); Deal(); } }
        public void CloseParty() { if (party != null) { party.Close(); Deal(); } }
        void Fold() { party = null; dealt = -1; if (Party == null) return; Party = null; PartyMoved?.Invoke(); }
        void Deal() { if (party == null || dealt == party.Changes) return; dealt = party.Changes; Party = party.See(Room.Me.Peer); PartyMoved?.Invoke(); }
        void Begin(PartyRules rules, TableSession s)
        {
            party = new PartyHost(rules, s.Players, id => Room?.Players.FirstOrDefault(p => p.Peer == id), n => rng.Next(n), p => !p.IsLocal); party.Said += (zh, name) => Notice?.Invoke(Lang.F(zh, name ?? "")); dealt = -1; Deal(); Started?.Invoke(s);
        }

        // ---- 时间推进 ----
        public void Tick(float dt)
        {
            clock += dt; Return(); if (pending != null && (pendingIn -= dt) <= 0) { pending(); return; }
            if (Room != null && party != null) { party.Tick(dt); Party?.Pass(dt); Deal(); if (party.Finished) ReturnToLobby(); return; } if (Room == null || Room.Phase == RoomPhase.InGame) return; Friends21(dt); Game.Tick(dt); Show();
            if (Room.Phase == RoomPhase.Countdown)
            {
                if ((Room.CountdownLeft -= dt) > 0) return;
                if (Room.Game == GameCatalog.Blackjack) { Room.StopCountdown(); Game.SeatAll(Room.Players.Select(p => p.Peer)); Show(); Changed?.Invoke(); return; } Game.Close(); Show();
                Room.CountdownLeft = 0; Room.Phase = RoomPhase.InGame; Changed?.Invoke(); var s = Room.ToSession(rng.Next(1, int.MaxValue)); if (s.Game != "") { Begin(PartyGames.Find(s.Game), s); return; } s.Settle = (winner, left) => { var b = Room?.PayUp(winner, left); Changed?.Invoke(); return b; }; Started?.Invoke(s); return;
            }
            bool dirty = false;
            if (Room.Players.Count < fillTo && (arrivalIn -= dt) <= 0)
            {
                var p = AddFriend(Room.FirstEmptySeat(), false); arrivalIn = Room.Players.Count < RoomState.MinPlayers ? FastGap : SlowGap;
                Notice?.Invoke(Lang.F("{0} 进来了", Room.DisplayName(p))); dirty = true;
            }
            // 房主是虚拟玩家时，由他来叫
            if (!Room.IAmHost && Room.Players.Count >= RoomState.MinPlayers && (hostCallsIn -= dt) <= 0) { hostCallsIn = HostCallsAfter; Room.Call(Room.Players.First(p => p.IsHost), GameCatalog.Paws, PlaceCatalog.Diner, Room.SeatCount, true); dirty = true; }
            if (dirty) Changed?.Invoke();
        }

        SeatPlayer AddFriend(int seat, bool host)
        {
            var free = Friends.Where(n => !gone.Contains(n) && !Room.Players.Any(p => !p.IsLocal && p.Name == n)).ToList(); if (free.Count == 0) free.AddRange(Friends);
            var f = new SeatPlayer { Seat = seat, Name = free[rng.Next(free.Count)], AnimalId = PickAnimal(Room.Players.Select(p => p.AnimalId), rng), IsHost = host, Peer = host ? 0 : ++peers };
            Room.Players.Add(f); return f;
        }
        /// <summary>给陪练挑一只桌上还没有的动物；全都有人用了才会重复。真人想和别人选同一只不受影响。</summary>
        public static string PickAnimal(IEnumerable<string> taken, Random rng)
        {
            var used = new HashSet<string>(taken); var ready = AnimalCatalog.All.Where(a => a.ModelReady).ToList();
            var free = ready.Where(a => !used.Contains(a.Id)).ToList(); if (free.Count == 0) free = ready;
            return free[rng.Next(free.Count)].Id;
        }
    }
}
