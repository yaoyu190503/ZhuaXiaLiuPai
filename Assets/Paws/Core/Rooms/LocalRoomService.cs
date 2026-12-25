using System;
using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    /// <summary>本机假房间：虚拟玩家陆续坐下、自己点准备。不联网。</summary>
    public sealed class LocalRoomService : IRoomService
    {
        // ---- 可调的数值，单位秒 ----
        const float CreateDelay = 0.35f, JoinDelay = 0.9f;                 // 假装在等回音
        const float FirstArrival = 0.8f, FastGap = 1.3f, SlowGap = 4.0f;   // 前 4 人来得快，后面来得慢
        const float RefillGap = 6.0f;                                      // 有人被请走后，多久来新的
        const float ReadyMin = 1.2f, ReadyMax = 3.6f, HostStartDelay = 1.2f;

        /// <summary>演示用的固定房间码，列在加入页上。</summary>
        public static (string Code, string What)[] DemoCodes => new[]
        {
            ("PAWS22", Lang.T("可以加入")), ("FULL66", Lang.T("已经坐满")), ("BUSY44", Lang.T("正在对局")), ("MATE55", Lang.T("仅限邀请")), ("NULL99", Lang.T("不存在")), ("PAW", Lang.T("太短")), ("PAWS2!", Lang.T("格式不对"))
        };

        static readonly string[] Friends = { "阿珍", "老周", "小满", "柚子", "林十七", "阿凯", "豆豆", "Momo", "大胖", "南瓜粥", "晚风", "小雨", "Kiki", "三土", "阿黎" };

        readonly Random rng; readonly Dictionary<SeatPlayer, float> readyIn = new Dictionary<SeatPlayer, float>(); readonly List<string> gone = new List<string>();
        float arrivalIn, hostStartIn, pendingIn; Action pending; Action<RoomReply> pendingDone; int fillTo;

        public LocalRoomService(int seed = 0) { rng = seed == 0 ? new Random() : new Random(seed); }

        public RoomState Room { get; private set; }
        public bool Busy => pending != null;
        public bool IsOnline => false;
        public event Action Changed; public event Action<string> Notice; public event Action<TableSession> Started; public event Action<string> Lost { add { } remove { } }
        public void FindDoors() { }

        // ---- 建房、加入、离开 ----
        public void Create(string name, string animalId, int seatCount, RoomAccess access, Action<RoomReply> done, AnimalLook look = null, string place = "", bool bots = true)
        {
            Wait(CreateDelay, done, () =>
            {
                Room = new RoomState { Bots = bots, Place = PlaceCatalog.Clean(place), Code = RoomCode.New(rng), Access = access, SeatCount = Math.Max(RoomState.MinPlayers, Math.Min(RoomState.MaxPlayers, seatCount)) };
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
                Room.Players.Add(new SeatPlayer { Seat = Room.FirstEmptySeat(), Name = name, AnimalId = animalId, Look = AnimalLook.Clean(look), IsLocal = true });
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
            CancelPending(); gone.Clear(); readyIn.Clear(); if (Room == null) return; Room = null; Changed?.Invoke();
        }

        // ---- 房间里的操作 ----
        RoomReply Do(Func<RoomState, RoomReply> f, string notice = null)
        {
            if (Room == null) return new RoomReply(RoomError.NotInRoom);
            bool counting = Room.Phase == RoomPhase.Countdown; var r = f(Room);
            if (r.Ok) { if (notice != null) Notice?.Invoke(notice); if (counting && Room.Phase == RoomPhase.Lobby) Notice?.Invoke(Lang.T("倒计时停了")); Changed?.Invoke(); }
            return r;
        }

        public RoomReply SetReady(bool ready) => Do(r => r.SetReady(r.Me, ready), ready ? Lang.T("你准备好了") : Lang.T("你取消了准备"));
        public RoomReply MoveTo(int seat) => Do(r => r.Move(r.Me, seat), Lang.F("你换到了 {0} 号座", seat + 1));
        public RoomReply ChangeProfile(string name, string animalId, AnimalLook look = null) => Do(r => r.ChangeProfile(r.Me, name, animalId, look));
        public RoomReply SetBots(bool on) => Do(r => r.SetBots(r.Me, on), on ? Lang.T("电脑补位打开了") : Lang.T("电脑补位关掉了"));
        public RoomReply SetPlace(string id) => Do(r => r.SetPlace(r.Me, id));
        public RoomReply CancelCountdown() => Do(r => { if (!r.IAmHost) return new RoomReply(RoomError.NotHost); r.StopCountdown(); return RoomReply.Fine; });
        public RoomReply ReturnToLobby() => Do(r => { r.ResetForNextRound(); foreach (var p in r.Players) if (!p.IsLocal) ReadyLater(p); arrivalIn = SlowGap; return RoomReply.Fine; });

        public RoomReply Kick(int seat)
        {
            var p = Room?.At(seat); string name = p != null ? Room.DisplayName(p) : "";
            return Do(r => { var a = r.Kick(r.Me, seat); if (a.Ok) { gone.Add(p.Name); readyIn.Remove(p); arrivalIn = RefillGap; } return a; }, Lang.F("{0} 被请出去了", name));
        }

        public RoomReply StartCountdown() => Do(r => r.IAmHost ? r.Begin() : new RoomReply(RoomError.NotHost));

        // ---- 时间推进 ----
        public void Tick(float dt)
        {
            if (pending != null && (pendingIn -= dt) <= 0) { pending(); return; }
            if (Room == null || Room.Phase == RoomPhase.InGame) return;
            if (Room.Phase == RoomPhase.Countdown)
            {
                if ((Room.CountdownLeft -= dt) > 0) return;
                Room.CountdownLeft = 0; Room.Phase = RoomPhase.InGame; Changed?.Invoke(); Started?.Invoke(Room.ToSession(rng.Next(1, int.MaxValue))); return;
            }
            bool dirty = false;
            if (Room.Players.Count < fillTo && (arrivalIn -= dt) <= 0)
            {
                var p = AddFriend(Room.FirstEmptySeat(), false); arrivalIn = Room.Players.Count < RoomState.MinPlayers ? FastGap : SlowGap;
                Notice?.Invoke(Lang.F("{0} 坐下了", Room.DisplayName(p))); dirty = true;
            }
            foreach (var p in readyIn.Keys.ToList())
                if ((readyIn[p] -= dt) <= 0) { readyIn.Remove(p); p.Ready = true; Notice?.Invoke(Lang.F("{0} 准备好了", Room.DisplayName(p))); dirty = true; }
            // 房主是虚拟玩家时，由他来开局
            if (!Room.IAmHost && Room.AllReady && Room.CanStart().Ok) { if ((hostStartIn -= dt) <= 0) { Room.Begin(); dirty = true; } } else hostStartIn = HostStartDelay;
            if (dirty) Changed?.Invoke();
        }

        SeatPlayer AddFriend(int seat, bool host)
        {
            var free = Friends.Where(n => !gone.Contains(n) && !Room.Players.Any(p => !p.IsLocal && p.Name == n)).ToList(); if (free.Count == 0) free.AddRange(Friends);
            var f = new SeatPlayer { Seat = seat, Name = free[rng.Next(free.Count)], AnimalId = PickAnimal(Room.Players.Select(p => p.AnimalId), rng), IsHost = host };
            Room.Players.Add(f); ReadyLater(f); return f;
        }
        /// <summary>给陪练挑一只桌上还没有的动物；全都有人用了才会重复。真人想和别人选同一只不受影响。</summary>
        public static string PickAnimal(IEnumerable<string> taken, Random rng)
        {
            var used = new HashSet<string>(taken); var ready = AnimalCatalog.All.Where(a => a.ModelReady).ToList();
            var free = ready.Where(a => !used.Contains(a.Id)).ToList(); if (free.Count == 0) free = ready;
            return free[rng.Next(free.Count)].Id;
        }
        void ReadyLater(SeatPlayer p) => readyIn[p] = ReadyMin + (float)rng.NextDouble() * (ReadyMax - ReadyMin);
    }
}
