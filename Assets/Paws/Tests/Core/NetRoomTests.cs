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
        [TearDown] public void Down() { foreach (var s in open) s.Leave(); open.Clear(); NetPipe.Lag = NetPipe.Jitter = 0; NetRoomService.OnlyThisPc = false; }
        NetRoomService New() { var s = new NetRoomService(); open.Add(s); return s; }
        bool Until(Func<bool> done, double seconds = 4) { double end = NetPipe.Clock + seconds, last = NetPipe.Clock; while (NetPipe.Clock < end) { double now = NetPipe.Clock; foreach (var s in open.ToList()) s.Tick((float)(now - last)); last = now; if (done()) return true; Thread.Sleep(1); } return false; }
        NetRoomService Host(int seats = 4) { var h = New(); RoomReply got = null; h.Create("房主", "fox", seats, RoomAccess.Code, r => got = r); Assert.IsTrue(got.Ok, got.Reason); return h; }
        RoomReply Enter(NetRoomService s, string code, string name = "阿珍", string animal = "otter", AnimalLook look = null) { RoomReply got = null; s.Join(code, name, animal, r => got = r, look); Assert.IsTrue(Until(() => got != null, 8), "总有个回音"); return got; }
        NetRoomService Friend(NetRoomService h, string name = "阿珍", string animal = "otter") { var g = New(); Assert.IsTrue(Enter(g, h.Room.Code, name, animal).Ok); return g; }
        void Ready(params NetRoomService[] all) { foreach (var s in all) Assert.IsTrue(s.SetReady(true).Ok); Assert.IsTrue(Until(() => all.All(s => s.Room.AllReady))); }

        [Test] public void FriendJoinsByCode_EveryoneSeesTheSameRoom()
        {
            var h = Host(); Assert.IsTrue(h.Room.IAmHost); Assert.AreEqual(RoomError.None, RoomCode.Check(h.Room.Code)); var notes = new List<string>(); h.Notice += notes.Add; var look = new AnimalLook { Eyes = 1.2f, Hat = "cap" }; var g = New(); Assert.IsTrue(Enter(g, h.Room.Code.ToLower().Insert(3, "-"), "阿珍", "otter", look).Ok);
            Assert.AreEqual(2, h.Room.Players.Count); Assert.AreEqual(2, g.Room.Players.Count); Assert.IsFalse(g.Room.IAmHost); Assert.AreEqual("阿珍", g.Room.Me.Name); Assert.AreEqual(1, g.Room.Me.Seat); Assert.IsTrue(h.Room.Me.IsHost); Assert.AreEqual(1.2f, h.Room.At(1).Look.Eyes, .01f); CollectionAssert.Contains(notes, "阿珍 坐下了");
            Assert.IsTrue(g.MoveTo(3).Ok); Assert.IsTrue(Until(() => h.Room.At(3) != null && g.Room.At(3) != null)); Assert.AreEqual("阿珍", h.Room.At(3).Name); Assert.IsTrue(g.ChangeProfile("小满", "cat").Ok); Assert.IsTrue(Until(() => h.Room.At(3).Name == "小满" && h.Room.At(3).AnimalId == "cat"));
            Assert.AreEqual(RoomError.NotHost, g.StartCountdown().Error); Assert.AreEqual(RoomError.SeatTaken, g.MoveTo(0).Error); Assert.AreEqual(RoomError.NotHost, g.Kick(0).Error);
        }
        [Test] public void TypedAddress_WorksToo() { var h = Host(); var g = New(); Assert.IsTrue(Enter(g, "127.0.0.1:" + h.Port).Ok); }
        [Test] public void TwoPeopleStart_ComputersFillIn_NobodySeesOthersCards()
        {
            var h = Host(5); var g = Friend(h); TableSession a = null, b = null; h.Started += s => a = s; g.Started += s => b = s; Assert.AreEqual(RoomError.NotAllReady, h.StartCountdown().Error); Ready(h, g); Assert.IsTrue(h.StartCountdown().Ok); Assert.IsTrue(Until(() => g.Room.Phase == RoomPhase.Countdown)); Assert.IsTrue(Until(() => a != null && b != null, 6));
            Assert.AreEqual(5, a.Players.Count); Assert.AreEqual(3, a.Players.Count(p => p.Bot)); Assert.AreEqual((0, 1), (a.LocalSeat, b.LocalSeat)); Assert.IsTrue(a.Online && !a.Follows && b.Follows); CollectionAssert.AreEqual(a.Players.Select(p => p.Name + p.AnimalId + p.Bot), b.Players.Select(p => p.Name + p.AnimalId + p.Bot)); Assert.AreEqual(5, a.Players.Select(p => p.AnimalId).Distinct().Count());
            Assert.AreNotEqual(a.Seed, b.Seed, "洗牌的种子不给别人"); CollectionAssert.AreEqual(a.Deal.Hands[1].Select(c => c.Face.ArtName), b.Deal.Hands[1].Select(c => c.Face.ArtName)); Assert.IsTrue(b.Deal.Hands[0].All(c => !c.Known)); Assert.AreEqual(90 - 5 * 7, b.Deal.Pile.Count); Assert.IsTrue(b.FullRound);
        }
        /// <summary>电脑补位开着：一个人也能开，走不联机的那条路；打完房间还在，朋友还能进来。</summary>
        [Test] public void OneIsEnoughWithBots_NotWithout()
        {
            var h = Host(5); TableSession a = null; h.Started += s => a = s; Assert.IsTrue(h.SetBots(false).Ok); Assert.AreEqual(RoomError.NotEnoughPlayers, h.StartCountdown().Error); Assert.IsTrue(h.SetBots(true).Ok); Assert.IsTrue(h.SetPlace("train").Ok); Assert.IsTrue(h.StartCountdown().Ok); Assert.IsTrue(Until(() => a != null, 2)); Assert.IsFalse(a.Online); Assert.AreEqual(5, a.Players.Count); Assert.AreEqual("train", a.Place);
            Assert.AreEqual(RoomError.AlreadyStarted, Enter(New(), h.Room.Code).Error); h.ReturnToLobby(); Assert.AreEqual(2, Friend(h).Room.Players.Count);
        }
        /// <summary>房主改电脑补位和场景，客人马上看到；关着补位时空椅子撤走，两边座位号一样。</summary>
        [Test] public void BotsAndPlace_ReachGuests_NoBotsClosesRanks()
        {
            var h = Host(6); var g = new[] { Friend(h, "一一"), Friend(h, "二二"), Friend(h, "三三") }; Assert.IsTrue(g[2].MoveTo(5).Ok); Assert.IsTrue(Until(() => h.Room.At(5) != null)); Assert.AreEqual(RoomError.NotHost, g[0].SetBots(false).Error); Assert.AreEqual(RoomError.NotHost, g[0].SetPlace("hotel").Error); h.SetBots(false); h.SetPlace("hotel"); Assert.IsTrue(Until(() => g.All(x => !x.Room.Bots && x.Room.Place == "hotel")));
            var got = new Dictionary<NetRoomService, TableSession>(); foreach (var s in g.Append(h)) s.Started += t => got[s] = t; foreach (var s in g) s.SetReady(true); Assert.IsTrue(Until(() => h.Room.GuestsReady)); Assert.IsTrue(h.StartCountdown().Ok); Assert.IsTrue(Until(() => got.Count == 4, 6)); Assert.IsTrue(got.Values.All(t => t.SeatCount == 4 && t.Place == "hotel" && !t.Players.Any(p => p.Bot))); Assert.AreEqual(3, got[g[2]].LocalSeat); Assert.IsTrue(Until(() => g[2].Room.Me.Seat == 3 && g[2].Room.SeatCount == 4)); h.ReturnToLobby(); Assert.IsTrue(Until(() => g.All(x => x.Room.SeatCount == 6 && x.Room.Phase == RoomPhase.Lobby)));
        }
        [Test] public void Full_Started_AndWrongCodes()
        {
            var h = Host(); var g = new[] { Friend(h, "一一"), Friend(h, "二二"), Friend(h, "三三") }; Assert.AreEqual(RoomError.Full, Enter(New(), h.Room.Code).Error); Assert.IsTrue(h.Kick(2).Ok); var all = new[] { h, g[0], g[2] }; Ready(all); h.StartCountdown(); Assert.IsTrue(Until(() => all.All(s => s.Room.Phase == RoomPhase.InGame), 6)); var late = New(); Assert.AreEqual(RoomError.AlreadyStarted, Enter(late, h.Room.Code).Error); Assert.IsNull(late.Room);
            Assert.AreEqual(RoomError.CodeEmpty, Enter(late, "").Error); Assert.AreEqual(RoomError.CodeTooShort, Enter(late, "PAW").Error); Assert.AreEqual(RoomError.CodeBadFormat, Enter(late, "PAWS2!").Error); string free = RoomDoor.Encode(IPAddress.Loopback, h.Port + 1); Assert.AreEqual(RoomError.Unreachable, Enter(late, free).Error); Assert.IsFalse(late.Busy);
        }
        [Test] public void Kicked_IsTold() { var h = Host(); var g = Friend(h); string why = null; g.Lost += w => why = w; Assert.IsTrue(h.Kick(1).Ok); Assert.IsTrue(Until(() => why != null)); StringAssert.Contains("请出去", why); Assert.IsNull(g.Room); Assert.AreEqual(1, h.Room.Players.Count); }
        [Test] public void HostLeaves_GuestsAreTold() { var h = Host(); var g = Friend(h); string why = null; g.Lost += w => why = w; h.Leave(); Assert.IsTrue(Until(() => why != null)); StringAssert.Contains("房主走了", why); Assert.IsNull(g.Room); }
        [Test] public void GuestLeaves_SeatIsFree_CountdownStops() { var h = Host(); var g = Friend(h); Ready(h, g); h.StartCountdown(); Assert.IsTrue(Until(() => g.Room.Phase == RoomPhase.Countdown)); g.Leave(); Assert.IsTrue(Until(() => h.Room.Players.Count == 1)); Assert.AreEqual(RoomPhase.Lobby, h.Room.Phase); }
        [Test] public void Cancel_WhileConnecting() { var g = New(); RoomReply got = null; g.Join("10.255.255.1", "阿珍", "otter", r => got = r); Assert.IsTrue(g.Busy); g.CancelPending(); Assert.AreEqual(RoomError.Cancelled, got.Error); Assert.IsFalse(g.Busy); }
        [Test] public void PlayingAgain_KeepsTheRoom()
        {
            var h = Host(); var g = Friend(h); int starts = 0; h.Started += _ => starts++; g.Started += s => { starts++; g.Ready(); }; int closed = 0; g.Got += (_, k, __) => { if (k == 0) closed++; };
            for (int round = 1; round <= 2; round++) { Ready(h, g); h.StartCountdown(); Assert.IsTrue(Until(() => starts == round * 2, 6)); Assert.IsTrue(Until(() => h.Here.Count == 1)); g.ReturnToLobby(); Assert.AreEqual(RoomPhase.InGame, g.Room.Phase); h.ReturnToLobby(); Assert.IsTrue(Until(() => g.Room.Phase == RoomPhase.Lobby && closed == round)); Assert.IsFalse(g.Room.Me.Ready); }
        }
        [Test] public void LeavingMidGame_HandsTheSeatOver() { var h = Host(); var g = Friend(h); g.Started += s => g.Ready(); int left = -1; h.Left += s => left = s; Ready(h, g); h.StartCountdown(); Assert.IsTrue(Until(() => h.Here.Count == 1, 6)); g.Leave(); Assert.IsTrue(Until(() => left == 1)); Assert.AreEqual(0, h.Here.Count); }
        [Test] public void Voice_GoesToEveryoneElse_SeatCannotBeFaked()
        {
            var h = Host(); var a = Friend(h, "一一"); var b = Friend(h, "二二"); a.Started += s => a.Ready(); b.Started += s => b.Ready(); Ready(h, a, b); h.StartCountdown(); Assert.IsTrue(Until(() => h.Here.Count == 2, 6)); Assert.IsTrue(Until(() => a.FastVoice && b.FastVoice), "快路通了");
            var heard = new Dictionary<string, List<int>> { ["h"] = new List<int>(), ["a"] = new List<int>(), ["b"] = new List<int>() }; h.Voice += (p, n) => heard["h"].Add(p[1]); a.Voice += (p, n) => heard["a"].Add(p[1]); b.Voice += (p, n) => heard["b"].Add(p[1]); var pack = new byte[VoiceCodec.Size]; new VoiceCodec().Encode(new float[VoiceFormat.Frame], 0, 1, pack); pack[1] = 0;
            for (int i = 0; i < 10; i++) { a.SendVoice(pack, pack.Length); h.SendVoice(pack, pack.Length); Until(() => false, .01); } Until(() => heard["b"].Count >= 20); Assert.GreaterOrEqual(heard["h"].Count, 9); Assert.IsTrue(heard["h"].All(s => s == 1), "写着房主的座位也没用"); Assert.GreaterOrEqual(heard["b"].Count(s => s == 1), 9); Assert.GreaterOrEqual(heard["b"].Count(s => s == 0), 9); Assert.IsTrue(heard["a"].All(s => s == 0), "听不到自己");
        }
        [Test] public void Strangers_DoNotBreakTheTable()
        {
            var h = Host(); var g = Friend(h); foreach (var junk in new[] { new byte[] { 71, 69, 84, 32, 47, 13, 10 }, new byte[] { 0, 0, 0 }, new byte[] { 255, 255, 1, 2 }, new byte[] { 5, 0, 1, 1, 2, 3, 4 }, new byte[] { 1, 0, 7 } }) { using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)) { s.Connect(IPAddress.Loopback, h.Port); s.Send(junk); Until(() => false, .03); } } Assert.IsTrue(Until(() => h.Room.Players.Count == 2)); Assert.IsTrue(g.SetReady(true).Ok); Assert.IsTrue(Until(() => h.Room.At(1).Ready));
        }
        [Test] public void OldVersion_IsRefusedKindly()
        {
            var h = Host(); using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)) { s.Connect(IPAddress.Loopback, h.Port); var p = new NetPipe(s); p.Send(1, new WireWriter().Int(0x50415753).Short(NetRoomService.Version + 1).Text("旧版").Text("fox").Look(null)); p.Flush(); int why = -1; Until(() => { p.Poll((k, r) => { if (k == 33) why = r.Byte(); }); return why >= 0; }); Assert.AreEqual((int)RoomError.VersionMismatch, why); } Assert.AreEqual(1, h.Room.Players.Count);
        }
        [Test] public void SecondRoomOnOnePc_TakesTheNextPort() { var a = Host(); var b = Host(); Assert.AreNotEqual(a.Port, b.Port); Assert.AreNotEqual(a.Room.Code, b.Room.Code); Assert.IsTrue(Enter(New(), b.Room.Code).Ok); Assert.AreEqual(1, a.Room.Players.Count); }
        [Test] public void SlowNetwork_StillWorks() { NetPipe.Lag = .12f; NetPipe.Jitter = .08f; var h = Host(); var g = Friend(h); Assert.IsTrue(Until(() => g.Ping > 150, 4), "量得出延迟：" + g.Ping); Ready(h, g); }
    }
}
