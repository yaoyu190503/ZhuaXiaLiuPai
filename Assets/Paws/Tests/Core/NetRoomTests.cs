using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.Core
{
    /// <summary>真的开网络连接，只在这台电脑里连自己，不惊动防火墙。</summary>
    public class NetRoomTests
    {
        readonly List<NetRoomService> open = new List<NetRoomService>();
        [SetUp] public void Up() => NetRoomService.OnlyThisPc = true;
        [TearDown] public void Down() { foreach (var s in open) s.Leave(); open.Clear(); NetPipe.Lag = NetPipe.Jitter = 0; NetRoomService.OnlyThisPc = false; PartyGames.Samples = false; PartyHost.Log = _ => { }; }
        NetRoomService New() { var s = new NetRoomService(); open.Add(s); return s; }
        bool Until(Func<bool> done, double seconds = 4) { double end = NetPipe.Clock + seconds, last = NetPipe.Clock; while (NetPipe.Clock < end) { double now = NetPipe.Clock; foreach (var s in open.ToList()) s.Tick((float)(now - last)); last = now; if (done()) return true; Thread.Sleep(1); } return false; }
        NetRoomService Host(int seats = 4) { var h = New(); RoomReply got = null; h.Create("房主", "fox", seats, RoomAccess.Code, r => got = r); Assert.IsTrue(got.Ok, got.Reason); return h; }
        RoomReply Enter(NetRoomService s, string code, string name = "阿珍", string animal = "otter", AnimalLook look = null) { RoomReply got = null; s.Join(code, name, animal, r => got = r, look); Assert.IsTrue(Until(() => got != null, 8), "总有个回音"); return got; }
        NetRoomService Friend(NetRoomService h, string name = "阿珍", string animal = "otter") { var g = New(); Assert.IsTrue(Enter(g, h.Room.Code, name, animal).Ok); return g; }
        /// <summary>叫大家坐下，等到每个人都看见在数。</summary>
        void Call(NetRoomService by, int seats = 4, bool bots = true, string place = "diner") { var r = by.Call(GameCatalog.Paws, place, seats, bots); Assert.IsTrue(r.Ok, r.Reason); Assert.IsTrue(Until(() => open.Where(s => s.Room != null).All(s => s.Room.Phase != RoomPhase.Lobby))); }

        [Test] public void FriendJoinsByCode_EveryoneSeesTheSameRoom()
        {
            var h = Host(); Assert.IsTrue(h.Room.IAmHost); Assert.AreEqual(RoomError.None, RoomCode.Check(h.Room.Code)); var notes = new List<string>(); h.Notice += notes.Add; var look = new AnimalLook { Eyes = 1.2f, Hat = "cap" }; var g = New(); Assert.IsTrue(Enter(g, h.Room.Code.ToLower().Insert(3, "-"), "阿珍", "otter", look).Ok);
            Assert.AreEqual(2, h.Room.Players.Count); Assert.AreEqual(2, g.Room.Players.Count); Assert.IsFalse(g.Room.IAmHost); Assert.AreEqual("阿珍", g.Room.Me.Name); Assert.AreEqual(1, g.Room.Me.Seat); Assert.IsTrue(h.Room.Me.IsHost); Assert.AreEqual(1.2f, h.Room.At(1).Look.Eyes, .01f); CollectionAssert.Contains(notes, "阿珍 进来了");
            Assert.IsTrue(g.MoveTo(3).Ok); Assert.IsTrue(Until(() => h.Room.At(3) != null && g.Room.At(3) != null)); Assert.AreEqual("阿珍", h.Room.At(3).Name); Assert.IsTrue(g.ChangeProfile("小满", "cat").Ok); Assert.IsTrue(Until(() => h.Room.At(3).Name == "小满" && h.Room.At(3).AnimalId == "cat"));
            Assert.AreEqual(RoomError.WrongPhase, g.Hold().Error); Assert.AreEqual(RoomError.SeatTaken, g.MoveTo(0).Error); Assert.AreEqual(RoomError.NotHost, g.Kick(0).Error);
        }
        /// <summary>画面越流畅，一帧挪得越少。慢慢转头、跳到最高点附近，每帧差不到一厘米，朋友那边也得一直收得到，不能一顿一顿。</summary>
        [Test] public void Walk_TinyStepsEveryFrame_StillReachFriends([Values(0, 1, 2)] int what)
        {
            var h = Host(); var g = Friend(h); float v = 0; double t = 0, seen = 0, gap = 0, last = 0; int news = 0; WalkSpot At() => what == 0 ? new WalkSpot(1 + v * .001f, 0, 0) : what == 1 ? new WalkSpot(0, 0, v * .02f) : new WalkSpot(0, 0, 0, 0, 0, v * .0006f);
            bool Go(double sec, Func<bool> done) => Until(() => { h.Walk(At()); return done(); }, sec); Assert.IsTrue(Go(2, () => g.Where(0, out _, out _))); double start = last = NetPipe.Clock, end = start + 1;
            Go(2, () => { v = (float)(NetPipe.Clock - start) * 600; if (g.Where(0, out _, out t) && t != seen) { seen = t; news++; gap = Math.Max(gap, t - last); last = t; } return NetPipe.Clock > end; }); Assert.That(news, Is.InRange(9, 18)); Assert.Less(gap, .2, "中间断了一截");
        }
        /// <summary>落了地要马上说，不然朋友看到他脚离地悬着。</summary>
        [Test] public void Walk_LandingCountsAsMoving() { Assert.IsFalse(new WalkSpot(0, 0, 0, 0, 0, .006f).Same(new WalkSpot(0, 0, 0))); Assert.IsTrue(new WalkSpot(0, 0, 0, 0, 0, .2f).Same(new WalkSpot(0, 0, 0, 0, 0, .206f))); }
        /// <summary>揍人：谁揍谁，房主那边转给别人，出拳的人自己不再收一次；揍自己、揍不在的人都不算；连着打不会一拳接一拳。</summary>
        [Test] public void Punch_ReachesEveryoneElse()
        {
            var h = Host(6); var a = Friend(h, "一一"); var b = Friend(h, "二二"); int A = a.Room.Me.Peer, B = b.Room.Me.Peer; var got = new Dictionary<NetRoomService, List<(int, int)>>(); foreach (var s in open) { var l = got[s] = new List<(int, int)>(); s.Punched += (x, y) => l.Add((x, y)); }
            a.Punch(B); Assert.IsTrue(Until(() => got[h].Count == 1 && got[b].Count == 1)); Assert.AreEqual((A, B), got[b][0]); a.Punch(B); a.Punch(A); h.Punch(77); Until(() => false, .3); Assert.AreEqual(1, got[b].Count, "太快了"); h.Punch(A); Assert.IsTrue(Until(() => got[a].Count == 1 && got[b].Count == 2)); Assert.AreEqual((0, A), got[a][0]); Assert.AreEqual(1, got[h].Count, "自己出的拳不报给自己"); Assert.AreEqual(1, a.Room.Players.Count(p => p.Chips != Chips.Start) + 1);
        }
        /// <summary>算题：客人答对了，房主再算一遍才发筹码，大家看到的数一样；答错的、乱编的题都不算；答得太快也有个限度。</summary>
        [Test] public void Solve_HostPaysOnce()
        {
            var h = Host(4); var a = Friend(h, "一一"); int A = a.Room.Me.Peer; int Has(NetRoomService s) => s.Room.Players.First(p => p.Peer == A).Chips; var sum = new Sum(3, 5, false); Assert.IsTrue(a.Solve(sum, 8)); Assert.IsTrue(Until(() => Has(h) == Chips.Start + SumPay.Each && Has(a) == Has(h))); Assert.IsFalse(a.Solve(sum, 7)); Assert.IsFalse(a.Solve(new Sum(9, 9, false), 18)); Assert.IsFalse(h.Solve(sum, 9)); Assert.IsTrue(h.Solve(new Sum(9, 4, true), 5)); Assert.AreEqual(Chips.Start + SumPay.Each, h.Room.Me.Chips);
            for (int i = 0; i < 30; i++) a.Solve(sum, 8); Until(() => false, .4); Assert.LessOrEqual(Has(h), Chips.Start + SumPay.Each * (SumPay.Burst + 3)); int most = Has(h); Until(() => false, .5); Assert.AreEqual(most, Has(a));
        }
        [Test] public void TypedAddress_WorksToo() { var h = Host(); var g = New(); Assert.IsTrue(Enter(g, "127.0.0.1:" + h.Port).Ok); }
        [Test] public void TwoPeopleStart_ComputersFillIn_NobodySeesOthersCards()
        {
            var h = Host(5); var g = Friend(h); TableSession a = null, b = null; h.Started += s => a = s; g.Started += s => b = s; Call(h, 5); Assert.IsTrue(g.Room.CalledBy.IsHost); Assert.IsTrue(Until(() => a != null && b != null, 8));
            Assert.AreEqual(5, a.Players.Count); Assert.AreEqual(3, a.Players.Count(p => p.Bot)); Assert.AreEqual((0, 1), (a.LocalSeat, b.LocalSeat)); Assert.IsTrue(a.Online && !a.Follows && b.Follows); CollectionAssert.AreEqual(a.Players.Select(p => p.Name + p.AnimalId + p.Bot), b.Players.Select(p => p.Name + p.AnimalId + p.Bot)); Assert.AreEqual(5, a.Players.Select(p => p.AnimalId).Distinct().Count());
            Assert.AreNotEqual(a.Seed, b.Seed, "洗牌的种子不给别人"); CollectionAssert.AreEqual(a.Deal.Hands[1].Select(c => c.Face.ArtName), b.Deal.Hands[1].Select(c => c.Face.ArtName)); Assert.IsTrue(b.Deal.Hands[0].All(c => !c.Known)); Assert.AreEqual(90 - 5 * 7, b.Deal.Pile.Count); Assert.IsTrue(b.FullRound);
        }
        /// <summary>电脑补位开着：一个人也能开，走不联机的那条路；打完房间还在，朋友还能进来。</summary>
        [Test] public void OneIsEnoughWithBots_NotWithout()
        {
            var h = Host(5); TableSession a = null; h.Started += s => a = s; Assert.AreEqual(RoomError.NotEnoughPlayers, h.Call(GameCatalog.Paws, "train", 5, false).Error); Call(h, 5, true, "train"); Assert.IsTrue(Until(() => a != null, 2)); Assert.IsFalse(a.Online); Assert.AreEqual(5, a.Players.Count); Assert.AreEqual("train", a.Place);
            Assert.AreEqual(RoomError.AlreadyStarted, Enter(New(), h.Room.Code).Error); h.ReturnToLobby(); Assert.AreEqual(2, Friend(h).Room.Players.Count);
        }
        /// <summary>客人也能叫：大家看到是谁叫的、玩什么、在哪里；别人喊等一下就停；关着补位时空椅子撤走，两边座位号一样。</summary>
        [Test] public void GuestCalls_AnyoneHolds_NoBotsClosesRanks()
        {
            var h = Host(6); var g = new[] { Friend(h, "一一"), Friend(h, "二二"), Friend(h, "三三") }; Assert.IsTrue(g[2].MoveTo(5).Ok); Assert.IsTrue(Until(() => h.Room.At(5) != null)); var notes = new List<string>(); h.Notice += notes.Add; g[1].Notice += notes.Add;
            Call(g[0], 6, false, "hotel"); foreach (var s in g.Append(h)) { Assert.AreEqual("一一", s.Room.CalledBy.Name); Assert.AreEqual("hotel", s.Room.Place); Assert.IsFalse(s.Room.Bots); } Assert.IsTrue(g[0].Room.CalledBy.IsLocal); Assert.AreEqual(2, notes.Count(n => n == "一一 叫大家坐下"));
            Assert.IsTrue(g[1].Hold().Ok); Assert.IsTrue(Until(() => g.Append(h).All(s => s.Room.Phase == RoomPhase.Lobby))); CollectionAssert.Contains(notes, "二二 请大家等一下");
            var got = new Dictionary<NetRoomService, TableSession>(); foreach (var s in g.Append(h)) s.Started += t => got[s] = t; Call(g[2], 6, false, "hotel"); Assert.IsTrue(Until(() => got.Count == 4, 8)); Assert.IsTrue(got.Values.All(t => t.SeatCount == 4 && t.Place == "hotel" && !t.Players.Any(p => p.Bot))); Assert.AreEqual(3, got[g[2]].LocalSeat); Assert.IsTrue(Until(() => g[2].Room.Me.Seat == 3 && g[2].Room.SeatCount == 4)); h.ReturnToLobby(); Assert.IsTrue(Until(() => g.All(x => x.Room.SeatCount == 6 && x.Room.Phase == RoomPhase.Lobby)));
        }
        /// <summary>二十一点：客人坐下、下注、要牌都由房主算，三台电脑看到的桌面和筹码一样；扣着的牌谁也不知道。中途进来的看得到，断线再回来筹码还在。</summary>
        [Test] public void Twenty_SameTableEverywhere()
        {
            var h = Host(6); var a = Friend(h, "一一"); var b = Friend(h, "二二"); int A = a.Room.Me.Peer; Assert.IsTrue(h.Room.Players.All(p => p.Chips == Chips.Start)); bool All(Func<NetRoomService, bool> f, double s = 3) => Until(() => open.Where(x => x.Room != null).All(f), s); string Look(NetRoomService s) => s.Twenty.Phase + "|" + string.Join(",", s.Twenty.House) + "|" + string.Join(";", s.Twenty.Seats.Select(x => x.Peer + ":" + x.Bet + ":" + string.Join("/", x.Hands.Select(y => string.Join(",", y.Cards) + "=" + y.Bet)))) + "|" + string.Join(",", s.Room.Players.OrderBy(p => p.Peer).Select(p => p.Chips));
            int news = 0; b.Dealt += () => news++; a.Play(TwentyAct.Sit, 4); Assert.IsTrue(All(s => s.Twenty.ChairOf(A) == 4 && s.Twenty.Phase == TwentyPhase.Bets)); h.Play(TwentyAct.Sit, 4); Assert.AreEqual(-1, h.Twenty.ChairOf(0), "有人的位子坐不了"); h.Play(TwentyAct.Sit, 1); a.Play(TwentyAct.Bet, 1200); a.Play(TwentyAct.Ready); h.Play(TwentyAct.Ready); Assert.Greater(news, 0);
            Assert.IsTrue(All(s => s.Twenty.House.Count == 2, 6)); Assert.IsTrue(All(s => s.Twenty.HouseHides || s.Twenty.Phase >= TwentyPhase.House)); Assert.IsTrue(Until(() => Look(a) == Look(h) && Look(b) == Look(h))); Assert.AreEqual(8800, b.Room.Players.First(p => p.Peer == A).Chips);
            Assert.IsTrue(Until(() => { foreach (var s in new[] { a, h }) { int me = s.Room.Me.Peer; var t = s.Twenty; if (t.Can(me, TwentyAct.NoInsure, 0)) s.Play(TwentyAct.NoInsure); else if (t.Can(me, TwentyAct.Stand, 0)) s.Play(TwentyAct.Stand); } return open.All(s => s.Twenty.Phase == TwentyPhase.Pay); }, 25)); Assert.IsTrue(Until(() => Look(a) == Look(h) && Look(b) == Look(h))); Assert.IsFalse(b.Twenty.HouseHides); Assert.AreEqual(Chips.Start + b.Twenty.Seats[4].Won, b.Room.Players.First(p => p.Peer == A).Chips);
            int kept = h.Room.Players.First(p => p.Peer == A).Chips; a.Leave(); Assert.IsTrue(Until(() => h.Room.Players.Count == 2 && b.Room.Players.Count == 2)); Assert.IsTrue(Until(() => b.Twenty.Seats[4].Empty)); var again = Friend(h, "一一"); Assert.IsTrue(Until(() => again.Room.Me.Chips == kept && again.Twenty.Seats[1].Peer == 0), "回来接着用原来的筹码，也看得到正在打的桌子");
        }
        /// <summary>送筹码：客人送、房主送，三台电脑看到的数一样；坐在桌边押着的不能送；送多了、送给自己都不行。</summary>
        [Test] public void Give_EveryoneSeesIt()
        {
            var h = Host(6); var a = Friend(h, "一一"); var b = Friend(h, "二二"); int A = a.Room.Me.Peer, B = b.Room.Me.Peer; Assert.IsTrue(Until(() => open.All(s => s.Room.Players.Count == 3))); var heard = new List<string>(); h.Notice += heard.Add; int Has(NetRoomService s, int peer) => s.Room.Players.First(p => p.Peer == peer).Chips; bool All(int x, int y, int z) => Until(() => open.All(s => (Has(s, 0), Has(s, A), Has(s, B)) == (x, y, z)));
            Assert.IsTrue(a.Give(B, 1000).Ok); Assert.IsTrue(All(10000, 9000, 11000)); CollectionAssert.Contains(heard, "一一 送给 二二 1000 筹码"); Assert.IsTrue(h.Give(A, 5000).Ok); Assert.IsTrue(All(5000, 14000, 11000)); Assert.IsTrue(b.Give(0, 500).Ok); Assert.IsTrue(All(5500, 14000, 10500));
            Assert.AreEqual(RoomError.ChipsShort, a.Give(B, 14001).Error); Assert.AreEqual(RoomError.PlayerGone, a.Give(A, 100).Error); Assert.AreEqual(RoomError.ChipsShort, h.Give(A, -100).Error); a.Play(TwentyAct.Sit, 0); b.Play(TwentyAct.Sit, 1); Assert.IsTrue(Until(() => open.All(s => s.Twenty.ChairOf(A) == 0 && s.Twenty.ChairOf(B) == 1))); a.Play(TwentyAct.Bet, 13000); a.Play(TwentyAct.Ready); Assert.IsTrue(Until(() => a.Twenty.Seats[0].Ready)); Assert.AreEqual(RoomError.ChipsShort, a.Give(B, 5000).Error, "押着一万三，只剩一千能送"); Assert.IsTrue(a.Give(B, 1000).Ok); Assert.IsTrue(All(5500, 13000, 11500));
        }
        /// <summary>打完爪下留牌：房主算一次账，三台电脑的筹码都对；中途走的那位由酒店付；回到大堂筹码还是那些。</summary>
        [Test] public void Settle_ReachesEveryone_AndStays()
        {
            var h = Host(5); var a = Friend(h, "一一"); var b = Friend(h, "二二"); int A = a.Room.Me.Peer; Assert.IsTrue(Until(() => open.All(s => s.Room.Players.Count == 3))); TableSession sh = null, sa = null; h.Started += s => sh = s; a.Started += s => { sa = s; a.Ready(); }; b.Started += s => b.Ready(); Call(h, 5); Assert.IsTrue(Until(() => sh != null && sa != null && h.Here.Count == 2, 8)); Assert.IsNotNull(sh.Settle); Assert.IsNull(sa.Settle, "客人不算账，等着看");
            Assert.AreEqual(RoomError.WrongPhase, a.Give(0, 100).Error); b.Leave(); Assert.IsTrue(Until(() => open.Where(s => s.Room != null).All(s => s.Room.Players.Count == 2))); int seatA = h.Room.Players.First(p => p.Peer == A).Seat, seatH = h.Room.Me.Seat; var bill = sh.Settle(seatA, Enumerable.Range(0, 5).Where(s => s != seatA).Select(s => (s, s == seatH ? 7 : 2)).ToList()); Assert.AreEqual(700 + 3 * 200, bill.Total);
            Assert.IsTrue(Until(() => a.Room.Me.Chips == 11300 && a.Room.At(seatH).Chips == 9300)); h.ReturnToLobby(); Assert.IsTrue(Until(() => a.Room.Phase == RoomPhase.Lobby)); Assert.AreEqual((9300, 11300), (h.Room.Me.Chips, h.Room.At(seatA).Chips)); var again = Friend(h, "二二"); Assert.AreEqual(10000, again.Room.Me.Chips, "走的人自己没付");
        }
        /// <summary>只有房主和电脑打，也算筹码。</summary>
        [Test] public void Settle_AloneWithBots() { var h = Host(4); TableSession s = null; h.Started += x => s = x; Call(h, 4); Assert.IsTrue(Until(() => s != null, 2)); s.Settle(0, new List<(int, int)> { (1, 3), (2, 1), (3, 6) }); Assert.AreEqual(11000, h.Room.Me.Chips); s.Settle(2, new List<(int, int)> { (0, 4), (1, 3), (3, 6) }); Assert.AreEqual(10600, h.Room.Me.Chips); }
        /// <summary>叫大家玩二十一点：数完都坐上吧凳，房间还开着，别人还能进来。叫去打爪下留牌时，桌上没打完的注都退回来。</summary>
        [Test] public void Twenty_CalledTogether_ThenCardsElsewhere()
        {
            var h = Host(6); var a = Friend(h, "一一"); TableSession got = null; h.Started += s => got = s; Assert.IsTrue(a.Call(GameCatalog.Blackjack, "hotel", 6, true).Ok); Assert.IsTrue(Until(() => a.Twenty.ChairOf(a.Room.Me.Peer) >= 0 && a.Twenty.ChairOf(0) >= 0 && a.Room.Phase == RoomPhase.Lobby, 8)); Assert.IsNull(got); Assert.AreEqual(3, Friend(h, "二二").Room.Players.Count);
            h.Play(TwentyAct.Ready); a.Play(TwentyAct.Ready); Assert.IsTrue(Until(() => a.Twenty.Phase == TwentyPhase.Deal, 6)); Assert.IsTrue(h.Room.Players.Count(p => p.Chips < Chips.Start) == 2); int paid = 0; Call(h, 4); Assert.IsTrue(Until(() => { paid = Math.Max(paid, h.Twenty.Played); return got != null; }, 8)); if (paid == 0) Assert.IsTrue(h.Room.Players.All(p => p.Worth == Chips.Start), "没打完的注要原样退回"); else TestContext.WriteLine("数秒的时候庄家正好是黑杰克，这手已经付过了"); Assert.AreEqual(TwentyPhase.Idle, h.Twenty.Phase); Assert.IsTrue(Until(() => a.Twenty.Phase == TwentyPhase.Idle));
        }
        /// <summary>接进来的小游戏：三台电脑看到的桌面和筹码一样，别人的牌发过来就是扣着的；客人按的由房主算；走了一位照样打完；收桌一起回大堂，输赢留着。</summary>
        [Test] public void Party_SameTableEverywhere_BackToTheHall()
        {
            PartyGames.Samples = true; var logs = new List<string>(); PartyHost.Log = logs.Add; var h = Host(6); var a = Friend(h, "一一"); var b = Friend(h, "二二"); int A = a.Room.Me.Peer, B = b.Room.Me.Peer; var got = new Dictionary<NetRoomService, TableSession>(); var said = new List<string>(); foreach (var s in open) { var x = s; x.Started += t => got[x] = t; x.Notice += n => said.Add(x.Room.Me.Name + "：" + n); }
            bool All(Func<NetRoomService, bool> f, double sec = 4) => Until(() => open.Where(x => x.Room != null).All(f), sec); string Look(NetRoomService s) => s.Party == null ? "" : s.Party.Stage + "|" + s.Party.Table?.GetType().Name + "|" + string.Join(",", s.Party.Purses.Select(p => p.Peer + ":" + p.Chips + ":" + p.OnTable + ":" + p.Net + ":" + p.Gone)); byte[] Table(NetRoomService s, int viewer) { var w = new WireWriter(); s.Party.Table.Write(w, viewer); return w.ToArray(); }
            Assert.IsTrue(a.Call("sample", "train", 5, true).Ok); Assert.IsTrue(All(s => got.ContainsKey(s) && s.Party != null, 9)); Assert.IsTrue(got.Values.All(t => t.Game == "sample" && t.Place == "train" && t.SeatCount == 5 && t.Players.Count(p => p.Bot) == 2)); Assert.AreEqual(1, got.Values.Select(t => string.Join(",", t.Players.OrderBy(p => p.Seat).Select(p => p.Peer + p.Name + p.AnimalId))).Distinct().Count()); Assert.IsNotNull(got[a].Wire, "说话要用");
            h.PartyReady(); a.PartyReady(); Until(() => false, .3); Assert.AreEqual(PartyStage.Wait, a.Party.Stage, "还差一位"); b.PartyReady(); Assert.IsTrue(All(s => s.Party.Stage == PartyStage.Play)); Assert.IsTrue(Until(() => Look(a) == Look(h) && Look(b) == Look(h))); CollectionAssert.AreEqual(Table(h, 999), Table(a, 999)); CollectionAssert.AreNotEqual(Table(h, 0), Table(a, 0), "客人手里没有房主那张牌");
            Assert.AreEqual(9900, a.Room.Players.First(p => p.Peer == A).Chips); Assert.IsTrue(Until(() => { foreach (var s in open) s.PlayParty(1); return h.Party.Purses.Take(3).All(p => p.OnTable == 200) || h.Party.Purses.All(p => p.OnTable == 0); }, 25), Look(h)); a.PlayParty(int.MinValue, int.MaxValue); Assert.IsTrue(Until(() => h.Party.Purses.All(p => p.OnTable == 0) && Look(a) == Look(h) && Look(b) == Look(h), 25), Look(h) + "\n" + Look(a)); Assert.AreEqual(3 * Chips.Start + 2 * Chips.Start, h.Party.Purses.Sum(p => p.Chips));
            b.Leave(); Assert.IsTrue(Until(() => h.Party.Purses.First(p => p.Peer == B).Gone && a.Party.Purses.First(p => p.Peer == B).Gone)); CollectionAssert.Contains(said, "一一：二二 离开了"); a.CloseParty(); Assert.IsTrue(h.Party.Stage == PartyStage.Play, "只有房主能收桌"); h.CloseParty(); Assert.IsTrue(Until(() => h.Party == null && a.Party == null && h.Room.Phase == RoomPhase.Lobby && a.Room.Phase == RoomPhase.Lobby)); Assert.AreEqual(h.Room.Players.First(p => p.Peer == A).Chips, a.Room.Me.Chips); CollectionAssert.IsEmpty(logs);
            got.Clear(); Call(h, 4); Assert.IsTrue(Until(() => got.Count == 2, 8)); Assert.AreEqual("", got[a].Game); Assert.IsNull(a.Party);
        }
        /// <summary>一个人和电脑玩小游戏：不用等谁，断不了线；打完看完名次自己回大堂。</summary>
        [Test] public void Party_AloneWithComputers() { PartyGames.Samples = true; var h = Host(4); TableSession s = null; h.Started += x => s = x; Assert.IsTrue(h.Call("sample", "hotel", 3, true).Ok); Assert.IsTrue(Until(() => s != null, 3)); Assert.IsNull(s.Wire); h.PartyReady(); for (int i = 0; i < 4000 && h.Party != null; i++) h.Tick(.05f); Assert.IsNull(h.Party); Assert.AreEqual(RoomPhase.Lobby, h.Room.Phase); Assert.AreEqual(Chips.Start - 300, h.Room.Me.Chips); }
        /// <summary>插着的小游戏不一样，进不来。</summary>
        [Test] public void Party_DifferentGames_CannotJoin()
        {
            var h = Host(); using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)) { s.Connect(IPAddress.Loopback, h.Port); var p = new NetPipe(s); p.Send(1, new WireWriter().Int(0x50415753).Short(NetRoomService.Version).Int(PartyGames.Stamp + 1).Text("少一个").Text("fox").Look(null)); p.Flush(); int why = -1; Until(() => { p.Poll((k, r) => { if (why < 0) why = r.Byte(); }); return why >= 0; }); Assert.AreEqual((int)RoomError.VersionMismatch, why); }
        }
        /// <summary>大堂里走动：各人说自己在哪，其他人都看得到；不说了就过几秒消失；走了马上消失。</summary>
        [Test] public void Walking_EveryoneSeesEveryone()
        {
            var h = Host(6); var a = Friend(h, "一一"); var b = Friend(h, "二二"); int A = a.Room.Me.Peer, B = b.Room.Me.Peer; Assert.AreNotEqual(A, B); Assert.AreNotEqual(0, A); Assert.IsFalse(h.Where(A, out _, out _), "还没走进大堂");
            var at = new Dictionary<NetRoomService, WalkSpot> { [h] = new WalkSpot(1.25f, -2.5f, 170, 12), [a] = new WalkSpot(-3.75f, 4, -170, -30, 9), [b] = new WalkSpot(0, 0, 0) }; bool See(NetRoomService who, NetRoomService whom, int peer) => who.Where(peer, out var s, out _) && s.Same(at[whom]);
            bool Walk(Func<bool> done, double sec = 3) => Until(() => { foreach (var k in at) k.Key.Walk(k.Value); return done(); }, sec);
            Assert.IsTrue(Walk(() => See(h, a, A) && See(h, b, B) && See(a, h, 0) && See(a, b, B) && See(b, h, 0) && See(b, a, A))); at[a] = new WalkSpot(-3, 3.5f, 90, 5, 0, .31f, true); Assert.IsTrue(Walk(() => See(h, a, A) && See(b, a, A), .6), "一挪动，不到半秒大家就看到");
            double t0 = 0, t1 = 0; int news = 0; double end = NetPipe.Clock + 1; Walk(() => { at[a] = new WalkSpot(at[a].X + .002f, at[a].Z, at[a].Yaw + 1); if (b.Where(A, out _, out t1) && t1 != t0) { news++; t0 = t1; } return NetPipe.Clock > end; }, 2); Assert.That(news, Is.InRange(9, 17), "一秒十来次就够，不多发");
            at.Remove(b); Assert.IsTrue(Walk(() => !h.Where(B, out _, out _) && !a.Where(B, out _, out _), NetRoomService.WalkGone * 2 + 1.5), "不再说自己在哪，过几秒就看不到了"); a.Leave(); at.Remove(a); Assert.IsTrue(Walk(() => !h.Where(A, out _, out _) && h.Room.Players.Count == 2));
        }
        [Test] public void WalkSpot_FitsInNineBytes()
        {
            foreach (var s in new[] { new WalkSpot(7.99f, -5.99f, 179.9f, 70, 25), new WalkSpot(1, 2, 3, 4, 0, .42f, true), new WalkSpot(1, 2, 3, 4, 7, 0, true), new WalkSpot(1, 2, 3, 4, 0, .07f), new WalkSpot(-.01f, .01f, -540, -72), new WalkSpot(1e9f, -1e9f, 1e6f, 1e9f, 0, 1e6f), new WalkSpot(1e9f, 0, 0, 0, 0, -1e6f) }) { var w = new WireWriter().Spot(s); Assert.AreEqual(9, w.Count); var r = new WireReader(w.ToArray()).Spot(); if (Math.Abs(s.X) < 100) Assert.IsTrue(r.Same(s), $"{r.X} {r.Z} {r.Yaw} {r.Pitch}"); Assert.That(Math.Abs(r.X), Is.LessThan(301)); Assert.That(r.High, Is.InRange(0, 1.28f)); }
        }
        [Test] public void Full_Started_AndWrongCodes()
        {
            var h = Host(); var g = new[] { Friend(h, "一一"), Friend(h, "二二"), Friend(h, "三三") }; Assert.AreEqual(RoomError.Full, Enter(New(), h.Room.Code).Error); Assert.IsTrue(h.Kick(2).Ok); var all = new[] { h, g[0], g[2] }; Assert.IsTrue(Until(() => all.All(s => s.Room.Players.Count == 3))); Call(h); Assert.IsTrue(Until(() => all.All(s => s.Room.Phase == RoomPhase.InGame), 8)); var late = New(); Assert.AreEqual(RoomError.AlreadyStarted, Enter(late, h.Room.Code).Error); Assert.IsNull(late.Room);
            Assert.AreEqual(RoomError.CodeEmpty, Enter(late, "").Error); Assert.AreEqual(RoomError.CodeTooShort, Enter(late, "PAW").Error); Assert.AreEqual(RoomError.CodeBadFormat, Enter(late, "PAWS2!").Error); string free = RoomDoor.Encode(IPAddress.Loopback, h.Port + 1); Assert.AreEqual(RoomError.Unreachable, Enter(late, free).Error); Assert.IsFalse(late.Busy);
        }
        [Test] public void Kicked_IsTold() { var h = Host(); var g = Friend(h); string why = null; g.Lost += w => why = w; Assert.IsTrue(h.Kick(1).Ok); Assert.IsTrue(Until(() => why != null)); StringAssert.Contains("请出去", why); Assert.IsNull(g.Room); Assert.AreEqual(1, h.Room.Players.Count); }
        [Test] public void HostLeaves_GuestsAreTold() { var h = Host(); var g = Friend(h); string why = null; g.Lost += w => why = w; h.Leave(); Assert.IsTrue(Until(() => why != null)); StringAssert.Contains("房主走了", why); Assert.IsNull(g.Room); }
        [Test] public void GuestLeaves_SeatIsFree_CountdownStops() { var h = Host(); var g = Friend(h); var notes = new List<string>(); h.Notice += notes.Add; Call(h); g.Leave(); Assert.IsTrue(Until(() => h.Room.Players.Count == 1)); Assert.AreEqual(RoomPhase.Lobby, h.Room.Phase); CollectionAssert.Contains(notes, "倒计时停了"); }
        [Test] public void Cancel_WhileConnecting() { var g = New(); RoomReply got = null; g.Join("10.255.255.1", "阿珍", "otter", r => got = r); Assert.IsTrue(g.Busy); g.CancelPending(); Assert.AreEqual(RoomError.Cancelled, got.Error); Assert.IsFalse(g.Busy); }
        [Test] public void PlayingAgain_KeepsTheRoom()
        {
            var h = Host(); var g = Friend(h); int starts = 0; h.Started += _ => starts++; g.Started += s => { starts++; g.Ready(); }; int closed = 0; g.Got += (_, k, __) => { if (k == 0) closed++; };
            for (int round = 1; round <= 2; round++) { Call(round == 1 ? h : g); Assert.IsTrue(Until(() => starts == round * 2, 8)); Assert.IsTrue(Until(() => h.Here.Count == 1)); g.ReturnToLobby(); Assert.AreEqual(RoomPhase.InGame, g.Room.Phase); h.ReturnToLobby(); Assert.IsTrue(Until(() => g.Room.Phase == RoomPhase.Lobby && closed == round)); }
        }
        [Test] public void LeavingMidGame_HandsTheSeatOver() { var h = Host(); var g = Friend(h); g.Started += s => g.Ready(); int left = -1; h.Left += s => left = s; Call(h); Assert.IsTrue(Until(() => h.Here.Count == 1, 8)); g.Leave(); Assert.IsTrue(Until(() => left == 1)); Assert.AreEqual(0, h.Here.Count); }
        [TestCase(true)] [TestCase(false)] public void Voice_GoesToEveryoneElse_SeatCannotBeFaked(bool atTable)
        {
            var h = Host(); var a = Friend(h, "一一"); var b = Friend(h, "二二"); a.Started += s => a.Ready(); b.Started += s => b.Ready(); if (atTable) { Assert.IsTrue(Until(() => a.Room.Players.Count == 3)); Call(h); Assert.IsTrue(Until(() => h.Here.Count == 2, 8)); } Assert.IsTrue(Until(() => a.FastVoice && b.FastVoice), "快路通了");
            var heard = new Dictionary<string, List<int>> { ["h"] = new List<int>(), ["a"] = new List<int>(), ["b"] = new List<int>() }; h.Voice += (p, n) => heard["h"].Add(p[1]); a.Voice += (p, n) => heard["a"].Add(p[1]); b.Voice += (p, n) => heard["b"].Add(p[1]); var pack = new byte[VoiceCodec.Size]; new VoiceCodec().Encode(new float[VoiceFormat.Frame], 0, 1, pack); pack[1] = 0;
            for (int i = 0; i < 10; i++) { a.SendVoice(pack, pack.Length); h.SendVoice(pack, pack.Length); Until(() => false, .01); } Until(() => heard["b"].Count >= 20); Assert.GreaterOrEqual(heard["h"].Count, 9); Assert.IsTrue(heard["h"].All(s => s == 1), "写着房主的座位也没用"); Assert.GreaterOrEqual(heard["b"].Count(s => s == 1), 9); Assert.GreaterOrEqual(heard["b"].Count(s => s == 0), 9); Assert.IsTrue(heard["a"].All(s => s == 0), "听不到自己");
        }
        [Test] public void Strangers_DoNotBreakTheTable()
        {
            var h = Host(); var g = Friend(h); foreach (var junk in new[] { new byte[] { 71, 69, 84, 32, 47, 13, 10 }, new byte[] { 0, 0, 0 }, new byte[] { 255, 255, 1, 2 }, new byte[] { 5, 0, 1, 1, 2, 3, 4 }, new byte[] { 1, 0, 7 } }) { using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)) { s.Connect(IPAddress.Loopback, h.Port); s.Send(junk); Until(() => false, .03); } } Assert.IsTrue(Until(() => h.Room.Players.Count == 2)); Assert.IsTrue(g.MoveTo(3).Ok); Assert.IsTrue(Until(() => h.Room.At(3) != null));
        }
        [Test] public void OldVersion_IsRefusedKindly()
        {
            var h = Host(); using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)) { s.Connect(IPAddress.Loopback, h.Port); var p = new NetPipe(s); p.Send(1, new WireWriter().Int(0x50415753).Short(NetRoomService.Version + 1).Text("旧版").Text("fox").Look(null)); p.Flush(); int why = -1; Until(() => { p.Poll((k, r) => { if (k == 33) why = r.Byte(); }); return why >= 0; }); Assert.AreEqual((int)RoomError.VersionMismatch, why); } Assert.AreEqual(1, h.Room.Players.Count);
        }
        [Test] public void SecondRoomOnOnePc_TakesTheNextPort() { var a = Host(); var b = Host(); Assert.AreNotEqual(a.Port, b.Port); Assert.AreNotEqual(a.Room.Code, b.Room.Code); Assert.IsTrue(Enter(New(), b.Room.Code).Ok); Assert.AreEqual(1, a.Room.Players.Count); }
        [Test] public void SlowNetwork_StillWorks() { NetPipe.Lag = .12f; NetPipe.Jitter = .08f; var h = Host(); var g = Friend(h); Assert.IsTrue(Until(() => g.Ping > 150, 4), "量得出延迟：" + g.Ping); Call(g); }
    }
}
