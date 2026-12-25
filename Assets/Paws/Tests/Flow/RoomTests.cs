using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.Flow
{
    public class NicknameTests
    {
        [TestCase("阿珍", 2)] [TestCase("🦊🐾", 2)] [TestCase("👨‍👩‍👧‍👦a", 2)] [TestCase("👍🏽👍", 2)] [TestCase("🇨🇳🇯🇵", 2)] [TestCase("e\u0301a\u0308", 2)] [TestCase("❤️x", 2)] [TestCase("한국", 2)]
        public void Counts_WhatPlayersSee(string s, int n) { Assert.AreEqual(n, Nickname.Count(s)); Assert.IsTrue(Nickname.Check(s).Ok); Assert.AreEqual(s, Nickname.Check(s).Name); }

        [TestCase("阿\u0000\n\t珍\u200B\u202E", "阿珍")] [TestCase("  小   满  ", "小 满")] [TestCase("a\u200Db", "ab")]
        public void Clean_RemovesInvisible(string raw, string want) => Assert.AreEqual(want, Nickname.Clean(raw));

        // 半个 emoji 不能写进特性参数，单独测
        [Test] public void Clean_DropsHalfEmoji() => Assert.AreEqual("阿珍", Nickname.Clean("\uD83E阿珍\uDD8A"));

        [TestCase(null)] [TestCase("")] [TestCase("   ")] [TestCase("\u200B\u0007\u3164")]
        public void Empty_GetsDefault(string raw) { var c = Nickname.Check(raw); Assert.IsTrue(c.Ok && c.UsedDefault); Assert.AreEqual(Nickname.Default, c.Name); }

        [Test] public void Length_Limits()
        {
            Assert.AreEqual(NicknameError.TooShort, Nickname.Check("猫").Error); Assert.IsTrue(Nickname.Check(new string('猫', 12)).Ok);
            Assert.AreEqual(NicknameError.TooLong, Nickname.Check(new string('猫', 13)).Error); Assert.IsTrue(Nickname.Check(string.Concat(Enumerable.Repeat("👩‍🍳", 12))).Ok);
        }
    }

    public class RoomTests
    {
        LocalRoomService s; TableSession started; readonly List<string> notes = new List<string>();
        [SetUp] public void Up() { started = null; notes.Clear(); s = new LocalRoomService(5); s.Started += t => started = t; s.Notice += notes.Add; }
        void Run(float sec) { for (float t = 0; t < sec; t += .05f) s.Tick(.05f); }
        RoomError Join(string code) { RoomReply r = null; s.Join(code, "我", "fox", x => r = x); Run(1.5f); Assert.IsNotNull(r, "没有回音"); if (!r.Ok) { Assert.IsNotEmpty(r.Reason); Assert.IsNotEmpty(r.NextStep); Assert.IsNull(s.Room); } return r.Error; }
        void Host(int seats = 6) { s.Create("我", "fox", seats, RoomAccess.Code, null, bots: false); Run(.5f); Assert.IsNotNull(s.Room); }
        void HostReady(int seats = 6) { Host(seats); Run(40); s.SetReady(true); Assert.IsTrue(s.Room.AllReady); }

        [TestCase("", RoomError.CodeEmpty)] [TestCase("PAW", RoomError.CodeTooShort)] [TestCase("PAWS2222", RoomError.CodeTooLong)] [TestCase("PAWS2!", RoomError.CodeBadFormat)] [TestCase("PAWS10", RoomError.CodeBadFormat)] [TestCase("房间码二二", RoomError.CodeBadFormat)]
        [TestCase("NULL99", RoomError.NotFound)] [TestCase("FULL66", RoomError.Full)] [TestCase("BUSY44", RoomError.AlreadyStarted)] [TestCase("MATE55", RoomError.InviteOnly)] [TestCase(" paws-22 ", RoomError.None)] [TestCase("ｐａｗｓ２２", RoomError.None)]
        public void Join_EveryOutcome(string code, RoomError want) => Assert.AreEqual(want, Join(code));

        [Test] public void DemoCodes_CoverWhatTheySay() { foreach (var d in LocalRoomService.DemoCodes) { bool ok = Join(d.Code) == RoomError.None; Assert.AreEqual(d.What == "可以加入", ok, d.Code); s.Leave(); } }
        [Test] public void Join_CanBeCancelled() { RoomReply r = null; s.Join("PAWS22", "我", "fox", x => r = x); Assert.IsTrue(s.Busy); s.CancelPending(); Assert.AreEqual(RoomError.Cancelled, r.Error); Run(2); Assert.IsNull(s.Room); }

        [TestCase(4)] [TestCase(5)] [TestCase(6)] public void Host_FriendsArriveAndStart(int seats)
        {
            HostReady(seats); Assert.AreEqual(seats, s.Room.Players.Count); Assert.IsTrue(s.StartCountdown().Ok); Run(2.8f); Assert.IsNull(started); Run(.4f);
            Assert.IsNotNull(started); Assert.AreEqual(seats, started.SeatCount); Assert.AreEqual(seats, started.Players.Count); CollectionAssert.AreEqual(Enumerable.Range(0, seats), started.Players.Select(p => p.Seat));
            Assert.IsTrue(started.Players[started.LocalSeat].IsLocal); Assert.IsTrue(started.Players.All(p => AnimalCatalog.Find(p.AnimalId).ModelReady));
        }

        [Test] public void Start_NeedsFourAndAllReady()
        {
            Host(); s.SetReady(true); Assert.AreEqual(RoomError.NotEnoughPlayers, s.StartCountdown().Error);
            Run(40); s.Room.At(2).Ready = false; Assert.AreEqual(RoomError.NotAllReady, s.StartCountdown().Error); s.Room.At(2).Ready = true; s.SetReady(false); Assert.IsTrue(s.StartCountdown().Ok, "房主点开局就算准备好了"); Assert.IsTrue(s.Room.AllReady);
        }

        /// <summary>电脑补位开着：一个人也能开，空位由电脑坐，座位不动，不用数三下。</summary>
        [TestCase(4)] [TestCase(5)] [TestCase(6)] public void Bots_OnePersonIsEnough(int seats)
        {
            s.Create("我", "fox", seats, RoomAccess.Code, null, null, "hotel"); Run(.4f); s.MoveTo(2); Assert.IsTrue(s.StartCountdown().Ok); Run(1); Assert.IsNotNull(started); Assert.AreEqual(seats, started.Players.Count); Assert.AreEqual(2, started.LocalSeat); Assert.AreEqual(seats - 1, started.Players.Count(p => p.Bot)); Assert.AreEqual(seats, started.Players.Select(p => p.AnimalId).Distinct().Count()); Assert.AreEqual("hotel", started.Place);
        }
        /// <summary>电脑补位关着：空椅子撤走，坐紧了再开；打完椅子摆回来。</summary>
        [Test] public void NoBots_EmptyChairsGoAway()
        {
            HostReady(6); s.Kick(1); s.Kick(3); s.SetReady(true); Assert.IsTrue(s.StartCountdown().Ok); Run(3.2f); Assert.AreEqual(4, started.SeatCount); CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, started.Players.Select(p => p.Seat)); Assert.IsFalse(started.Players.Any(p => p.Bot)); CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, s.Room.Players.Select(p => p.Seat).OrderBy(x => x), "房间里的座位和牌桌上一样"); Assert.IsTrue(s.ReturnToLobby().Ok); Assert.AreEqual(6, s.Room.SeatCount);
        }
        [Test] public void BotsAndPlace_HostOnly_InLobbyOnly()
        {
            Join("PAWS22"); Assert.AreEqual(RoomError.NotHost, s.SetBots(true).Error); Assert.AreEqual(RoomError.NotHost, s.SetPlace("train").Error); Assert.AreEqual("diner", s.Room.Place);
            HostReady(); s.StartCountdown(); Assert.IsTrue(s.SetBots(true).Ok); Assert.AreEqual(RoomPhase.Lobby, s.Room.Phase, "换规则要重新数"); Assert.IsTrue(notes.Contains("电脑补位打开了")); Assert.IsTrue(s.SetPlace("月球").Ok); Assert.AreEqual("diner", s.Room.Place); s.StartCountdown(); Run(3.2f); Assert.AreEqual(RoomError.WrongPhase, s.SetBots(false).Error); Assert.AreEqual(RoomError.WrongPhase, s.SetPlace("train").Error);
        }

        [Test] public void Countdown_StopsOnUnready_Move_Kick_Leave()
        {
            HostReady(); void Go() { s.SetReady(true); Assert.IsTrue(s.StartCountdown().Ok); Run(1); Assert.AreEqual(RoomPhase.Countdown, s.Room.Phase); }
            Go(); s.SetReady(false); Assert.AreEqual(RoomPhase.Lobby, s.Room.Phase); Assert.IsTrue(notes.Contains("倒计时停了"));
            Go(); Assert.IsTrue(s.Kick(5).Ok); Assert.AreEqual(RoomPhase.Lobby, s.Room.Phase);
            Go(); Assert.IsTrue(s.MoveTo(5).Ok); Assert.AreEqual(RoomPhase.Lobby, s.Room.Phase); Assert.IsFalse(s.Room.Me.Ready);
            Go(); s.CancelCountdown(); Run(5); Assert.IsNull(started); Go(); s.Leave(); Run(5); Assert.IsNull(started);
        }

        [Test] public void Move_OnlyToEmptySeat_OnlyClearsMine()
        {
            HostReady(); s.Kick(3); var others = s.Room.Players.Where(p => !p.IsLocal).ToList(); Assert.AreEqual(RoomError.SeatTaken, s.MoveTo(1).Error); Assert.AreEqual(RoomError.SeatInvalid, s.MoveTo(6).Error); Assert.IsTrue(s.Room.Me.Ready);
            Assert.IsTrue(s.MoveTo(3).Ok); Assert.AreEqual(3, s.Room.Me.Seat); Assert.IsFalse(s.Room.Me.Ready); Assert.IsTrue(others.All(p => p.Ready));
        }

        [Test] public void Kick_HostOnly_NotSelf()
        {
            Join("PAWS22"); Assert.IsFalse(s.Room.IAmHost); int n = s.Room.Players.Count; Assert.AreEqual(RoomError.NotHost, s.Kick(1).Error); Assert.AreEqual(n, s.Room.Players.Count);
            Host(); Run(4); Assert.AreEqual(RoomError.CannotKickSelf, s.Kick(0).Error); string who = s.Room.At(1).Name; Assert.IsTrue(s.Kick(1).Ok); Assert.IsNull(s.Room.At(1)); Run(40); Assert.IsFalse(s.Room.Players.Any(p => p.Name == who));
        }

        [Test] public void Guest_FriendHostStarts() { Join("PAWS22"); Run(20); Assert.IsNull(started); Assert.AreEqual(RoomError.NotHost, s.StartCountdown().Error); s.SetReady(true); Run(6); Assert.IsNotNull(started); }

        [Test] public void PlayAgain_KeepsRoom_ClearsReady()
        {
            HostReady(); s.StartCountdown(); Run(3.2f); var names = s.Room.Players.Select(p => p.Name + p.Seat + p.AnimalId).ToList(); string code = s.Room.Code;
            Assert.AreEqual(RoomError.WrongPhase, s.MoveTo(1).Error); Assert.IsTrue(s.ReturnToLobby().Ok); Assert.AreEqual(RoomPhase.Lobby, s.Room.Phase); Assert.IsTrue(s.Room.Players.All(p => !p.Ready));
            Assert.AreEqual(code, s.Room.Code); CollectionAssert.AreEqual(names, s.Room.Players.Select(p => p.Name + p.Seat + p.AnimalId)); started = null; Run(10); s.SetReady(true); Assert.IsTrue(s.StartCountdown().Ok); Run(3.2f); Assert.IsNotNull(started);
        }

        [Test] public void SameNames_GetSeatNumbers()
        {
            Host(); Run(3); string n = s.Room.At(1).Name; s.ChangeProfile(n, "fox"); Assert.AreEqual(n + "·1", s.Room.DisplayName(s.Room.Me)); Assert.AreEqual(n + "·2", s.Room.DisplayName(s.Room.At(1)));
        }

        [Test] public void Look_ChangeKeepsReady_AndIsCleaned() { Host(); s.SetReady(true); s.ChangeProfile("我", "fox", new AnimalLook { Hat = "crown", Neck = "??" }); Assert.IsTrue(s.Room.Me.Ready); Assert.AreEqual("crown", s.Room.Me.Look.Hat); Assert.AreEqual("", s.Room.Me.Look.Neck); s.ChangeProfile("新名字", "fox"); Assert.AreEqual("crown", s.Room.Me.Look.Hat); }
        [Test] public void Profile_AnimalChangeClearsReady_RenameDoesNot() { Host(); s.SetReady(true); s.ChangeProfile("新名字", "fox"); Assert.IsTrue(s.Room.Me.Ready); s.ChangeProfile("新名字", "otter"); Assert.IsFalse(s.Room.Me.Ready); }

        [Test] public void 陪练不和桌上的人撞动物()
        {
            var rng = new System.Random(7);
            for (int round = 0; round < 50; round++)
            {
                var taken = new System.Collections.Generic.List<string> { "fox" };
                for (int i = 0; i < 5; i++) taken.Add(LocalRoomService.PickAnimal(taken, rng));
                CollectionAssert.AllItemsAreUnique(taken);
            }
        }
    }
}
