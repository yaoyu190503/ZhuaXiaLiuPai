using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    public enum RoomPhase { Lobby, Countdown, InGame }
    public enum RoomAccess { Code, InviteOnly }

    public enum RoomError
    {
        None, CodeEmpty, CodeTooShort, CodeTooLong, CodeBadFormat, NotFound, Full, AlreadyStarted, InviteOnly, Cancelled,
        NotInRoom, NotHost, SeatTaken, SeatInvalid, CannotKickSelf, NotEnoughPlayers, NotAllReady, WrongPhase,
        PortBusy, Unreachable, VersionMismatch, Last = VersionMismatch
    }

    /// <summary>一次请求的结果。失败时说明原因，并告诉玩家下一步能做什么。</summary>
    public sealed class RoomReply
    {
        public readonly RoomError Error; public RoomReply(RoomError e) { Error = e; }
        public bool Ok => Error == RoomError.None;
        public static readonly RoomReply Fine = new RoomReply(RoomError.None);

        public string Reason
        {
            get
            {
                switch (Error)
                {
                    case RoomError.None: return "";
                    case RoomError.CodeEmpty: return Lang.T("还没有输入房间码");
                    case RoomError.CodeTooShort: return Lang.F("房间码太短，应该是 {0} 位", RoomCode.Length);
                    case RoomError.CodeTooLong: return Lang.F("房间码太长，应该是 {0} 位", RoomCode.Length);
                    case RoomError.CodeBadFormat: return Lang.T("房间码只有字母和数字，没有 I、O、0、1");
                    case RoomError.NotFound: return Lang.T("没找到这张桌子");
                    case RoomError.Full: return Lang.T("这张桌子已经坐满了");
                    case RoomError.AlreadyStarted: return Lang.T("这桌正在对局");
                    case RoomError.InviteOnly: return Lang.T("这桌只接受房主邀请");
                    case RoomError.Cancelled: return Lang.T("已取消加入");
                    case RoomError.NotInRoom: return Lang.T("你已经不在房间里了");
                    case RoomError.NotHost: return Lang.T("只有房主可以这样做");
                    case RoomError.SeatTaken: return Lang.T("这个座位有人了");
                    case RoomError.SeatInvalid: return Lang.T("没有这个座位");
                    case RoomError.CannotKickSelf: return Lang.T("不能把自己请出去");
                    case RoomError.NotEnoughPlayers: return Lang.T("人还不够，开不了局");
                    case RoomError.NotAllReady: return Lang.T("还有人没准备好");
                    case RoomError.PortBusy: return Lang.T("开不了桌，网络端口被占了");
                    case RoomError.Unreachable: return Lang.T("连不上房主的电脑");
                    case RoomError.VersionMismatch: return Lang.T("你和房主的游戏版本不一样");
                    default: return Lang.T("现在不能这样做");
                }
            }
        }

        public string NextStep
        {
            get
            {
                switch (Error)
                {
                    case RoomError.CodeEmpty: return Lang.T("把朋友发来的房间码填进来，也可以直接粘贴。");
                    case RoomError.CodeTooShort: case RoomError.CodeTooLong: case RoomError.CodeBadFormat: return Lang.T("对照朋友发来的房间码，改好再试一次。");
                    case RoomError.NotFound: return Lang.T("可能输错了，也可能房主已经离开。检查一遍，或者自己开一桌。");
                    case RoomError.Full: return Lang.T("等有人离开再试，或者自己开一桌。");
                    case RoomError.AlreadyStarted: return Lang.T("等这一局结束再试，或者自己开一桌。");
                    case RoomError.InviteOnly: return Lang.T("请房主发邀请给你，或者自己开一桌。");
                    case RoomError.Cancelled: return Lang.T("房间码还留着，随时可以再加入。");
                    case RoomError.PortBusy: return Lang.T("把多开的游戏关掉，再开一次。");
                    case RoomError.Unreachable: return Lang.T("先对一遍房间码，再问问房主是不是还开着桌。同一个 Wi-Fi 也连不上，多半是房主的 Windows 防火墙没点“允许”；不在一起的话，两边要先连上同一个虚拟局域网。");
                    case RoomError.VersionMismatch: return Lang.T("请房主把最新的游戏发给你，换上再试。");
                    default: return "";
                }
            }
        }
        /// <summary>改房间码没用，适合直接去开一桌。</summary>
        public bool SuggestCreate => Error == RoomError.NotFound || Error == RoomError.Full || Error == RoomError.AlreadyStarted || Error == RoomError.InviteOnly;
    }

    /// <summary>房间里的全部状态和规则。界面只读，改动都经过 IRoomService。</summary>
    public sealed class RoomState
    {
        public const int MinPlayers = 4, MaxPlayers = 6; public const float CountdownSeconds = 3f;

        /// <summary>联机：至少几个真人；空座位开局时由电脑补上。</summary>
        public const int MinPeople = 2; public bool Bots;
        /// <summary>联机时朋友从哪里进来，只有房主那边有。</summary>
        public readonly List<RoomDoor> Doors = new List<RoomDoor>();
        public int Needed => Bots ? MinPeople : MinPlayers;

        public string Code = ""; public RoomAccess Access; public int SeatCount = MaxPlayers; public RoomPhase Phase; public float CountdownLeft;
        public readonly List<SeatPlayer> Players = new List<SeatPlayer>();

        public SeatPlayer Me => Players.FirstOrDefault(p => p.IsLocal);
        public SeatPlayer At(int seat) => Players.FirstOrDefault(p => p.Seat == seat);
        public bool IAmHost => Me != null && Me.IsHost;
        public bool AllReady => Players.Count > 0 && Players.All(p => p.Ready);
        public int FirstEmptySeat() { for (int i = 0; i < SeatCount; i++) if (At(i) == null) return i; return -1; }

        /// <summary>重名时加座号区分，例如“阿珍·3”。会发给别的电脑，所以不带文字。</summary>
        public string DisplayName(SeatPlayer p) => Players.Any(o => o != p && o.Name == p.Name) ? p.Name + "·" + (p.Seat + 1) : p.Name;

        public RoomReply CanStart()
        {
            if (Phase != RoomPhase.Lobby) return new RoomReply(RoomError.WrongPhase);
            if (Players.Count < Needed) return new RoomReply(RoomError.NotEnoughPlayers);
            return AllReady ? RoomReply.Fine : new RoomReply(RoomError.NotAllReady);
        }

        public RoomReply SetReady(SeatPlayer p, bool ready)
        {
            if (p == null) return new RoomReply(RoomError.NotInRoom);
            if (Phase == RoomPhase.InGame) return new RoomReply(RoomError.WrongPhase);
            p.Ready = ready; if (!ready) StopCountdown(); return RoomReply.Fine;
        }

        /// <summary>换座只取消本人的准备。</summary>
        public RoomReply Move(SeatPlayer p, int seat)
        {
            if (p == null) return new RoomReply(RoomError.NotInRoom);
            if (Phase == RoomPhase.InGame) return new RoomReply(RoomError.WrongPhase);
            if (seat < 0 || seat >= SeatCount) return new RoomReply(RoomError.SeatInvalid);
            var there = At(seat); if (there == p) return RoomReply.Fine; if (there != null) return new RoomReply(RoomError.SeatTaken);
            p.Seat = seat; return SetReady(p, false);
        }

        /// <summary>换动物会取消本人的准备，只改名或打扮不会。</summary>
        public RoomReply ChangeProfile(SeatPlayer p, string name, string animalId, AnimalLook look = null)
        {
            if (p == null) return new RoomReply(RoomError.NotInRoom);
            if (Phase == RoomPhase.InGame) return new RoomReply(RoomError.WrongPhase);
            bool swap = p.AnimalId != animalId; p.Name = name; p.AnimalId = animalId; if (look != null) p.Look = AnimalLook.Clean(look); return swap ? SetReady(p, false) : RoomReply.Fine;
        }

        public RoomReply Kick(SeatPlayer by, int seat)
        {
            if (by == null) return new RoomReply(RoomError.NotInRoom);
            if (!by.IsHost) return new RoomReply(RoomError.NotHost);
            if (Phase == RoomPhase.InGame) return new RoomReply(RoomError.WrongPhase);
            var p = At(seat); if (p == null) return new RoomReply(RoomError.SeatInvalid);
            if (p == by) return new RoomReply(RoomError.CannotKickSelf);
            Remove(p); return RoomReply.Fine;
        }

        public void Remove(SeatPlayer p) { Players.Remove(p); StopCountdown(); }
        public void StopCountdown() { if (Phase == RoomPhase.Countdown) { Phase = RoomPhase.Lobby; CountdownLeft = 0; } }

        /// <summary>再来一局：房间、座位、动物都留着，只清掉准备。</summary>
        public void ResetForNextRound() { Phase = RoomPhase.Lobby; CountdownLeft = 0; foreach (var p in Players) p.Ready = false; }

        /// <summary>抄一份，改了不影响原来的。</summary>
        public RoomState Copy() { var c = new RoomState { Bots = Bots, Code = Code, Access = Access, SeatCount = SeatCount, Phase = Phase, CountdownLeft = CountdownLeft }; foreach (var p in Players) c.Players.Add(p.Clone()); return c; }

        /// <summary>开局信息。本机假房间：空座位不上桌，座位按顺序收紧，几个人就是几人桌。联机：空座位由电脑坐，座位不动。</summary>
        public TableSession ToSession(int seed, System.Random rng = null)
        {
            if (Bots) return WithBots(seed, rng ?? new System.Random(seed));
            var s = new TableSession { SeatCount = Players.Count, Seed = seed, FullRound = true }; int i = 0;
            foreach (var p in Players.OrderBy(x => x.Seat))
            {
                var c = p.Clone(); c.Name = DisplayName(p); c.Seat = i++; if (c.IsLocal) s.LocalSeat = c.Seat; s.Players.Add(c);
            }
            return s;
        }
        TableSession WithBots(int seed, System.Random rng)
        {
            var s = new TableSession { SeatCount = SeatCount, Seed = seed, FullRound = true }; int n = 0;
            for (int i = 0; i < SeatCount; i++)
            {
                var p = At(i)?.Clone(); if (p != null) { p.Name = DisplayName(At(i)); if (p.IsLocal) s.LocalSeat = i; }
                else p = new SeatPlayer { Seat = i, Name = Lang.F("陪练{0}", ++n), Bot = true, Ready = true, AnimalId = LocalRoomService.PickAnimal(Players.Concat(s.Players).Select(x => x.AnimalId), rng) }; s.Players.Add(p);
            }
            return s;
        }
    }
}
