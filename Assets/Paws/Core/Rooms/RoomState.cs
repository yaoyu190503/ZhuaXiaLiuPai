using System;
using System.Collections.Generic;
using System.Linq;

namespace Paws.Core
{
    public enum RoomPhase { Lobby, Countdown, InGame }
    public enum RoomAccess { Code, InviteOnly }

    public enum RoomError
    {
        None, CodeEmpty, CodeTooShort, CodeTooLong, CodeBadFormat, NotFound, Full, AlreadyStarted, InviteOnly, Cancelled,
        NotInRoom, NotHost, SeatTaken, SeatInvalid, CannotKickSelf, NotEnoughPlayers, TooManyPlayers, GameNotReady, WrongPhase,
        PortBusy, Unreachable, VersionMismatch, ChipsShort, PlayerGone, Last = PlayerGone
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
                    case RoomError.NotFound: return Lang.T("没找到这个房间");
                    case RoomError.Full: return Lang.T("这个房间已经满了");
                    case RoomError.AlreadyStarted: return Lang.T("这桌正在对局");
                    case RoomError.InviteOnly: return Lang.T("这桌只接受房主邀请");
                    case RoomError.Cancelled: return Lang.T("已取消加入");
                    case RoomError.NotInRoom: return Lang.T("你已经不在房间里了");
                    case RoomError.NotHost: return Lang.T("只有房主可以这样做");
                    case RoomError.SeatTaken: return Lang.T("这个座位有人了");
                    case RoomError.SeatInvalid: return Lang.T("没有这个座位");
                    case RoomError.CannotKickSelf: return Lang.T("不能把自己请出去");
                    case RoomError.NotEnoughPlayers: return Lang.T("人还不够，开不了局");
                    case RoomError.TooManyPlayers: return Lang.T("座位不够这么多人坐");
                    case RoomError.GameNotReady: return Lang.T("这个游戏还在筹备");
                    case RoomError.ChipsShort: return Lang.T("手里没有这么多筹码"); case RoomError.PlayerGone: return Lang.T("对方已经不在房间里了");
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

    /// <summary>
    /// 房间里的全部状态和规则。界面只读，改动都经过 IRoomService。
    /// 平时大家在大堂里走；谁都可以叫大家坐下（Call），数几秒一起入座，数的时候谁都可以喊等一下（Hold）；打完一起回大堂。
    /// </summary>
    public sealed class RoomState
    {
        public const int MinPlayers = 4, MaxPlayers = 6; public const float CallSeconds = 5f, SoloSeconds = .8f;

        // ---- 这一次叫的是什么，叫的人定 ----
        /// <summary>玩什么，见 GameCatalog；在哪里打，见 PlaceCatalog；桌边摆几把椅子；谁叫的（SeatPlayer.Peer）。</summary>
        public string Game = GameCatalog.Paws, Place = PlaceCatalog.Diner; public int Chairs = MaxPlayers, Caller;
        /// <summary>空椅子由电脑坐，一个人也能开。关着时要够人数，空椅子撤走。</summary>
        public bool Bots = true;
        public SeatPlayer CalledBy => Players.FirstOrDefault(p => p.Peer == Caller);
        /// <summary>联机时朋友从哪里进来，只有房主那边有。</summary>
        public readonly List<RoomDoor> Doors = new List<RoomDoor>();

        public string Code = ""; public RoomAccess Access; public int SeatCount = MaxPlayers; int before; public RoomPhase Phase; public float CountdownLeft;
        public readonly List<SeatPlayer> Players = new List<SeatPlayer>();

        public SeatPlayer Me => Players.FirstOrDefault(p => p.IsLocal);
        public SeatPlayer At(int seat) => Players.FirstOrDefault(p => p.Seat == seat);
        public bool IAmHost => Me != null && Me.IsHost;
        public int FirstEmptySeat() { for (int i = 0; i < SeatCount; i++) if (At(i) == null) return i; return -1; }

        /// <summary>重名时加座号区分，例如“阿珍·3”。会发给别的电脑，所以不带文字。</summary>
        public string DisplayName(SeatPlayer p) => Players.Any(o => o != p && o.Name == p.Name) ? p.Name + "·" + (p.Seat + 1) : p.Name;

        /// <summary>现在能不能叫大家坐下玩这个。</summary>
        public RoomReply CanCall(string game, int seats, bool bots)
        {
            var g = GameCatalog.Find(game); if (Phase != RoomPhase.Lobby) return new RoomReply(RoomError.WrongPhase); if (!g.Ready) return new RoomReply(RoomError.GameNotReady);
            if (seats < g.Min || seats > g.Max) return new RoomReply(RoomError.SeatInvalid); if (Players.Count > seats) return new RoomReply(RoomError.TooManyPlayers); return bots || Players.Count >= g.Min ? RoomReply.Fine : new RoomReply(RoomError.NotEnoughPlayers);
        }
        /// <summary>叫大家坐下。只有自己一个人时不用等谁，马上坐。</summary>
        public RoomReply Call(SeatPlayer by, string game, string place, int seats, bool bots)
        {
            if (by == null) return new RoomReply(RoomError.NotInRoom); var ok = CanCall(game, seats, bots); if (!ok.Ok) return ok;
            Game = GameCatalog.Find(game).Id; Place = PlaceCatalog.Clean(place); Chairs = seats; Bots = bots; Caller = by.Peer; Phase = RoomPhase.Countdown; CountdownLeft = Players.Count > 1 ? CallSeconds : SoloSeconds; return ok;
        }
        /// <summary>等一下，还没好。</summary>
        public RoomReply Hold(SeatPlayer by) { if (by == null) return new RoomReply(RoomError.NotInRoom); if (Phase != RoomPhase.Countdown) return new RoomReply(RoomError.WrongPhase); StopCountdown(); return RoomReply.Fine; }

        /// <summary>换个座位号，坐上桌就按这个顺序。</summary>
        public RoomReply Move(SeatPlayer p, int seat)
        {
            if (p == null) return new RoomReply(RoomError.NotInRoom);
            if (Phase == RoomPhase.InGame) return new RoomReply(RoomError.WrongPhase);
            if (seat < 0 || seat >= SeatCount) return new RoomReply(RoomError.SeatInvalid);
            var there = At(seat); if (there == p) return RoomReply.Fine; if (there != null) return new RoomReply(RoomError.SeatTaken);
            p.Seat = seat; return RoomReply.Fine;
        }

        public RoomReply ChangeProfile(SeatPlayer p, string name, string animalId, AnimalLook look = null)
        {
            if (p == null) return new RoomReply(RoomError.NotInRoom);
            if (Phase == RoomPhase.InGame) return new RoomReply(RoomError.WrongPhase);
            p.Name = name; p.AnimalId = animalId; if (look != null) p.Look = AnimalLook.Clean(look); return RoomReply.Fine;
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

        // ---- 筹码：这个房间里，哪张桌上都用同一份 ----
        /// <summary>送筹码给朋友，送出去就是他的，不用还。held 是正押在二十一点桌上的，不能送。</summary>
        public RoomReply Give(SeatPlayer from, int to, int n, int held)
        {
            if (from == null) return new RoomReply(RoomError.NotInRoom); if (Phase == RoomPhase.InGame) return new RoomReply(RoomError.WrongPhase);
            var p = Players.FirstOrDefault(x => x.Peer == to); if (p == null || p == from) return new RoomReply(RoomError.PlayerGone); if (n <= 0 || n > from.Chips - held) return new RoomReply(RoomError.ChipsShort);
            from.Chips -= n; p.Chips += n; return RoomReply.Fine;
        }
        /// <summary>算对一道题，赚一点筹码。正在牌桌上时不行，那时筹码归牌桌管。</summary>
        public bool Earn(SeatPlayer who, Sum s, int answer) { if (who == null || Phase == RoomPhase.InGame || !s.Fine || s.Answer != answer) return false; who.Chips += SumPay.Each; return true; }
        /// <summary>一局爪下留牌打完，每个没出完的人按剩几张牌付给赢家。这个座位上找不到真人（电脑，或者中途走了），就由酒店出。</summary>
        public RoundBill PayUp(int winner, IEnumerable<(int Seat, int Cards)> left)
        {
            var to = At(winner); var bill = new RoundBill { ToHotel = to == null };
            foreach (var (seat, cards) in left)
            {
                if (seat == winner) continue; var p = At(seat); var l = new RoundBill.Line { Seat = seat, Cards = cards, Hotel = p == null }; l.Paid = p == null ? l.Due : Math.Min(l.Due, Math.Max(0, p.Chips)); if (p != null) p.Chips -= l.Paid; if (to != null) to.Chips += l.Paid; bill.Lines.Add(l);
            }
            return bill;
        }

        public void Remove(SeatPlayer p) { Players.Remove(p); StopCountdown(); }
        public void StopCountdown() { if (Phase == RoomPhase.Countdown) { Phase = RoomPhase.Lobby; CountdownLeft = 0; } }

        /// <summary>打完了：房间、座位、动物都留着，椅子摆回来。</summary>
        public void ResetForNextRound() { if (before > 0) { SeatCount = before; before = 0; } Phase = RoomPhase.Lobby; CountdownLeft = 0; }

        /// <summary>抄一份，改了不影响原来的。</summary>
        public RoomState Copy() { var c = new RoomState { Game = Game, Place = Place, Chairs = Chairs, Caller = Caller, Bots = Bots, Code = Code, Access = Access, SeatCount = SeatCount, Phase = Phase, CountdownLeft = CountdownLeft }; foreach (var p in Players) c.Players.Add(p.Clone()); return c; }

        /// <summary>桌边只摆 want 把椅子。座位号太大的坐不下，就按顺序坐紧。</summary>
        void Settle(int want) { if (Players.Any(p => p.Seat >= want)) { int i = 0; foreach (var p in Players.OrderBy(x => x.Seat).ToList()) p.Seat = i++; } if (want != SeatCount) { before = SeatCount; SeatCount = want; } }

        /// <summary>开局信息。电脑补位时空椅子由电脑坐；不补位时有几个人就摆几把。</summary>
        public TableSession ToSession(int seed, Random rng = null)
        {
            var names = Players.ToDictionary(p => p, DisplayName); Settle(Bots ? Math.Max(Chairs, Players.Count) : Players.Count); rng = rng ?? new Random(seed);
            var s = new TableSession { SeatCount = SeatCount, Seed = seed, FullRound = true, Place = PlaceCatalog.Settle(Place, seed), Game = PartyGames.Find(Game)?.Id ?? "" }; int n = 0;
            for (int i = 0; i < SeatCount; i++)
            {
                var p = At(i)?.Clone(); if (p != null) { p.Name = names[At(i)]; if (p.IsLocal) s.LocalSeat = i; }
                else p = new SeatPlayer { Seat = i, Name = Lang.F("陪练{0}", ++n), Bot = true, Peer = PartyHost.BotPeer + i, AnimalId = LocalRoomService.PickAnimal(Players.Concat(s.Players).Select(x => x.AnimalId), rng) }; s.Players.Add(p);
            }
            return s;
        }
    }
}
